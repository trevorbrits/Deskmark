using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Threading;

namespace Deskmark
{
    sealed class DeckServer : IDisposable
    {
        readonly string name;
        readonly Dispatcher dispatcher;
        readonly Func<string,DeckReply> handle;
        readonly PipeSecurity security=new PipeSecurity();
        volatile NamedPipeServerStream listening;
        volatile bool stopped;

        public DeckServer(string name,Func<string,DeckReply> handle)
        {
            this.name=name;
            this.handle=handle;
            dispatcher=Dispatcher.CurrentDispatcher;
            using(var user=WindowsIdentity.GetCurrent()) {
                security.SetAccessRuleProtection(true,false);
                security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),
                    PipeAccessRights.FullControl,AccessControlType.Deny));
                security.AddAccessRule(new PipeAccessRule(user.User,PipeAccessRights.FullControl,AccessControlType.Allow));
            }
            Task.Run((Func<Task>)Listen);
        }

        async Task Listen()
        {
            while(!stopped) {
                try {
                    using(var pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Message,
                        PipeOptions.Asynchronous,256,4096,security)) {
                        listening=pipe;
                        if(stopped) return;
                        await Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null);
                        using(var timeout=new Timer(_=>pipe.Dispose(),null,3000,Timeout.Infinite)) {
                            byte[] bytes=new byte[128];
                            int count=await pipe.ReadAsync(bytes,0,bytes.Length);
                            if(count==0 || !pipe.IsMessageComplete) continue;
                            var command=Encoding.UTF8.GetString(bytes,0,count);
                            var result=await dispatcher.InvokeAsync(()=>stopped || !pipe.IsConnected?new DeckReply():handle(command));
                            var message=new JavaScriptSerializer().Serialize(result)+"\n";
                            byte[] data=Encoding.UTF8.GetBytes(message);
                            await pipe.WriteAsync(data,0,data.Length);
                            pipe.WaitForPipeDrain();
                        }
                    }
                    continue;
                } catch(Exception) { /* A disconnected client must not stop the listener. */ }
                if(!stopped) await Task.Delay(300);
            }
        }

        public void Dispose()
        {
            stopped=true;
            var pipe=listening;
            if(pipe!=null) pipe.Dispose();
        }
    }

    sealed partial class Host
    {
        DeckServer deck;
        long deckContact=-60000;

        public void ConnectDeck()
        {
            deck=new DeckServer(DeckLink.PipeName(),DeckCommand);
            UI.DeckReady=()=>clock.ElapsedMilliseconds-deckContact<16000;
        }

        internal DeckReply DeckCommand(string request)
        {
            var reply=new DeckReply();
            if(disposed) return reply;
            deckContact=clock.ElapsedMilliseconds;
            if(request=="list") {
                reply.layouts=library.Layouts.Select(l=>new DeckItem {id=l.Id,name=l.Name}).ToArray();
                reply.apps=new [] {new DeckItem {id="youtube",name="YouTube"},new DeckItem {id="discord",name="Discord"}}
                    .Concat(library.Apps.Select(a=>new DeckItem {id=a.Id,name=a.Name})).ToArray();
                reply.ok=true;
            } else if(!UI.DialogOpen) {
                int split=request.IndexOf(':');
                string action=split<0?request:request.Substring(0,split);
                string id=split<0?"":request.Substring(split+1);
                var layout=library.Layouts.FirstOrDefault(l=>l.Id==id);
                if(action=="layout" && layout!=null) { Switch(layout); reply.ok=true; }
                else if(action=="game" && (layout!=null || session!=null)) reply.ok=ToggleGame(layout);
                else if(request=="undo" && undo!=null && !launching) { Undo(); reply.ok=true; }
                else if(action=="launch" && id!="") {
                    var app=library.Apps.FirstOrDefault(a=>a.Id==id);
                    if(app!=null) { QuickLaunch(app); reply.ok=true; }
                    else if(id=="youtube" || id=="discord") {
                        QuickLaunch(id=="youtube"?MediaApp.YouTube:MediaApp.Discord);
                        reply.ok=true;
                    }
                }
            }
            reply.active=session!=null;
            return reply;
        }
    }
}
