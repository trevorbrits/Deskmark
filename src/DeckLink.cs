using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Deskmark
{
    public sealed class DeckItem
    {
        public string id, name;
    }

    public sealed class DeckReply
    {
        public bool ok, active;
        public DeckItem[] layouts, apps;
    }

    // Shared by the desktop app and the Stream Deck plugin. No executable path or free-form
    // command crosses this boundary. Each connection carries one request and one JSON reply.
    static class DeckLink
    {
        public static string PipeName()
        {
            using(var user=WindowsIdentity.GetCurrent())
            using(var process=Process.GetCurrentProcess())
                return "Deskmark.Deck."+user.User.Value+"."+process.SessionId;
        }

        public static DeckReply Request(string name,string command)
        {
            try {
                using(var pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)) {
                    pipe.Connect(500);
                    using(var deadline=new Timer(_=>pipe.Dispose(),null,3000,Timeout.Infinite)) {
                        var bytes=Encoding.UTF8.GetBytes(command);
                        pipe.Write(bytes,0,bytes.Length);
                        using(var reader=new StreamReader(pipe,Encoding.UTF8)) {
                            var json=reader.ReadLine();
                            if(!string.IsNullOrEmpty(json)) return new JavaScriptSerializer().Deserialize<DeckReply>(json);
                        }
                    }
                }
            } catch(IOException) { }
              catch(TimeoutException) { }
              catch(UnauthorizedAccessException) { }
              catch(InvalidOperationException) { }
              catch(ArgumentException) { }
            return null;
        }
    }
}
