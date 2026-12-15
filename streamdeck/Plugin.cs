using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Deskmark;

namespace DeskmarkDeck
{
    sealed class Plugin
    {
        const string Prefix="io.github.trevorbrits.deskmark.";
        readonly ClientWebSocket socket=new ClientWebSocket();
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        readonly string pipe=DeckLink.PipeName();
        readonly Dictionary<string,Key> keys=new Dictionary<string,Key>();
        DeckReply catalog;

        sealed class Key
        {
            public string Kind,Id,Title;
            public string Caption(DeckReply data)
            {
                if(Kind=="undo") return "Undo";
                if(Kind=="game" && data!=null && data.active) return "End game";
                if(data==null) return "Offline";
                var items=Kind=="launch"?data.apps:data.layouts;
                var item=items==null?null:items.FirstOrDefault(i=>i.id==Id);
                if(item==null) return "Set up";
                var name=item.name.Trim();
                if(name.Length<=11) return name;
                // Keep the distinctive ending when layout names share a prefix.
                int split=name.LastIndexOf(" - ",StringComparison.Ordinal);
                string first=split>0?name.Substring(0,split):name.Substring(0,10);
                string last=split>0?name.Substring(split+3):name.Substring(10);
                if(first.Length>10) first=first.Substring(0,9)+"…";
                if(last.Length>11) last="…"+last.Substring(last.Length-10);
                return first.Trim()+"\n"+last.Trim();
            }
        }

        static string Field(Dictionary<string,object> value,string name)
        {
            object s;
            return value!=null && value.TryGetValue(name,out s)?s as string:null;
        }

        static Dictionary<string,object> Child(Dictionary<string,object> value,string name)
        {
            object child;
            return value!=null && value.TryGetValue(name,out child)?child as Dictionary<string,object>:null;
        }

        void Send(object value)
        {
            var data=Encoding.UTF8.GetBytes(json.Serialize(value));
            socket.SendAsync(new ArraySegment<byte>(data),WebSocketMessageType.Text,true,CancellationToken.None).GetAwaiter().GetResult();
        }

        void Titles()
        {
            foreach(var entry in keys) {
                string caption=entry.Value.Caption(catalog);
                if(entry.Value.Title==caption) continue;
                entry.Value.Title=caption;
                Send(new {@event="setTitle",context=entry.Key,payload=new {title=caption,target=0}});
            }
        }

        void Refresh()
        {
            catalog=DeckLink.Request(pipe,"list");
            Titles();
        }

        void Handle(string data)
        {
            var msg=json.Deserialize<Dictionary<string,object>>(data);
            var action=Field(msg,"action");
            var context=Field(msg,"context");
            var type=Field(msg,"event");
            if(string.IsNullOrEmpty(context) || action==null || !action.StartsWith(Prefix,StringComparison.Ordinal)) return;
            var kind=action.Substring(Prefix.Length);
            if(kind!="game" && kind!="launch" && kind!="undo" && kind!="layout") return;
            var payload=Child(msg,"payload");
            var id=Field(Child(payload,"settings"),"id")??"";
            if(type=="sendToPlugin" || type=="propertyInspectorDidAppear") {
                Refresh();
                Send(new {@event="sendToPropertyInspector",action,context,payload=catalog??new DeckReply()});
            } else if(type=="willAppear" || type=="didReceiveSettings") {
                keys[context]=new Key {Id=id,Kind=kind};
                if(catalog==null) Refresh();
                else Titles();
            } else if(type=="willDisappear") keys.Remove(context);
            else if(type=="keyDown") {
                var command=kind=="undo"?kind:kind+":"+id;
                var result=DeckLink.Request(pipe,command);
                bool ok=result!=null && result.ok;
                Send(new {@event=ok?"showOk":"showAlert",context});
                if(catalog!=null && result!=null) { catalog.active=result.active; Titles(); }
            }
        }

        async Task<string> Receive()
        {
            var chunk=new byte[8192];
            using(var bytes=new MemoryStream()) {
                while(bytes.Length<1024*1024) {
                    var part=await socket.ReceiveAsync(new ArraySegment<byte>(chunk),CancellationToken.None);
                    if(part.MessageType!=WebSocketMessageType.Text) return null;
                    bytes.Write(chunk,0,part.Count);
                    if(part.EndOfMessage) return Encoding.UTF8.GetString(bytes.ToArray());
                }
            }
            return null;
        }

        void Run(string[] args)
        {
            Func<string,string> param=key=>{int i=Array.IndexOf(args,key); return i<0?null:args.ElementAtOrDefault(i+1);};
            int port;
            string uuid=param("-pluginUUID"), registration=param("-registerEvent");
            if(!int.TryParse(param("-port"),out port) || string.IsNullOrEmpty(uuid) || registration!="registerPlugin") return;
            using(socket) {
                socket.Options.Proxy=null;
                socket.ConnectAsync(new Uri("ws://127.0.0.1:"+port),CancellationToken.None).GetAwaiter().GetResult();
                Send(new {@event=registration,uuid});
                Refresh();
                var timer=Task.Delay(6000);
                var incoming=Receive();
                while(socket.State==WebSocketState.Open) {
                    if(Task.WaitAny(incoming,timer)==1) {
                        Refresh();
                        timer=Task.Delay(6000);
                    } else {
                        string message=incoming.GetAwaiter().GetResult();
                        if(message==null) break;
                        Handle(message);
                        incoming=Receive();
                    }
                }
            }
        }

        [STAThread]
        static int Main(string[] args)
        {
            try { new Plugin().Run(args); return 0; }
            catch(WebSocketException) { return 1; }
            catch(IOException) { return 1; }
            catch(InvalidOperationException) { return 1; }
            catch(ArgumentException) { return 1; }
        }
    }
}
