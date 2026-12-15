using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace Deskmark
{
    sealed class SteamGame
    {
        public uint Id { get; set; }
        public string Name { get; set; }
        public string Folder { get; set; }
        public bool Offline { get; set; }
        public string Drive { get { return Path.GetPathRoot(Folder).TrimEnd('\\').ToUpperInvariant(); } }
        public string Hint { get { return Name+"   ·   Steam "+Id+"\n"+Folder; } }
    }

    static class SteamLibrary
    {
        // Steam's text KeyValues files use nested objects and quoted strings. Parse by
        // scope so an app/depot field cannot be mistaken for a library or game path.
        sealed class Values : Dictionary<string,Values>
        {
            public string Text;
            public Values() : base(StringComparer.OrdinalIgnoreCase) {}
            public string Field(string key)
            {
                Values node;
                return TryGetValue(key,out node)?node.Text:null;
            }
        }

        sealed class Reader
        {
            readonly string text;
            int offset;
            public Reader(string text) { this.text=text; }

            char Peek()
            {
                while(offset<text.Length) {
                    char c=text[offset];
                    if(char.IsWhiteSpace(c)) { offset++; continue; }
                    if(c=='/' && offset+1<text.Length && text[offset+1]=='/') {
                        while(offset<text.Length && text[offset]!='\n') offset++;
                        continue;
                    }
                    return c;
                }
                throw new InvalidDataException();
            }

            string Quoted()
            {
                if(Peek()!='"') throw new InvalidDataException();
                offset++;
                var value=new StringBuilder();
                while(offset<text.Length) {
                    char c=text[offset++];
                    if(c=='"') return value.ToString();
                    if(c=='\\' && offset<text.Length && (text[offset]=='\\' || text[offset]=='"')) c=text[offset++];
                    value.Append(c);
                }
                throw new InvalidDataException();
            }

            Values Group(int depth)
            {
                if(depth>32 || Peek()!='{') throw new InvalidDataException();
                offset++;
                var group=new Values();
                while(Peek()!='}') {
                    var key=Quoted();
                    group[key]=Peek()=='{'?Group(depth+1):new Values {Text=Quoted()};
                }
                offset++;
                return group;
            }

            public Values Root(string key)
            {
                if(!string.Equals(Quoted(),key,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                return Group(0);
            }
        }

        static Values Read(string file,string root)
        {
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                if(stream.Length>8*1024*1024) throw new InvalidDataException();
                using(var reader=new StreamReader(stream,Encoding.UTF8))
                    return new Reader(reader.ReadToEnd()).Root(root);
            }
        }

        static bool LocalPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.Length>=3 && char.IsLetter(path[0]) && path[1]==':' &&
                (path[2]=='\\' || path[2]=='/');
        }

        // Ignore one missing drive, locked manifest or incomplete download independently.
        static void TryRead(Action read)
        {
            try { read(); }
            catch(IOException) { }
            catch(InvalidDataException) { }
            catch(UnauthorizedAccessException) { }
            catch(SecurityException) { }
            catch(ArgumentException) { }
            catch(NotSupportedException) { }
        }

        public static List<SteamGame> Scan()
        {
            var roots=new List<string>();
            TryRead(()=>roots.Add(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string));
            TryRead(()=>roots.Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam","InstallPath",null) as string));
            TryRead(()=>roots.Add(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam","InstallPath",null) as string));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
            return Scan(roots);
        }

        internal static List<SteamGame> Scan(IEnumerable<string> roots)
        {
            var libraries=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var root in roots.Where(LocalPath).Distinct(StringComparer.OrdinalIgnoreCase)) TryRead(()=>{
                string location=Path.GetFullPath(root.TrimEnd('\\','/')+"\\");
                if(!libraries.Add(location)) return;
                foreach(string sub in new [] {"steamapps","config"}) TryRead(()=>{
                    var entries=Read(Path.Combine(location,sub,"libraryfolders.vdf"),"libraryfolders");
                    foreach(var entry in entries) {
                        uint index;
                        if(!uint.TryParse(entry.Key,out index)) continue;
                        string path=entry.Value.Text??entry.Value.Field("path");
                        if(LocalPath(path)) TryRead(()=>libraries.Add(Path.GetFullPath(path.TrimEnd('\\','/')+"\\")));
                    }
                });
            });
            var games=new Dictionary<uint,SteamGame>();
            foreach(var library in libraries) TryRead(()=>{
                var apps=Path.Combine(library,"steamapps");
                foreach(var file in Directory.EnumerateFiles(apps,"appmanifest_*.acf")) TryRead(()=>{
                    var state=Read(file,"AppState");
                    uint id,flags;
                    if(!uint.TryParse(state.Field("appid"),NumberStyles.None,CultureInfo.InvariantCulture,out id) ||
                        id==0 || id==228980 || games.ContainsKey(id) ||
                        !string.Equals(Path.GetFileName(file),"appmanifest_"+id+".acf",StringComparison.OrdinalIgnoreCase)) return;
                    if(uint.TryParse(state.Field("StateFlags"),out flags) && (flags&4)==0) return;
                    string name=state.Field("name"), sub=state.Field("installdir");
                    if(string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(sub) ||
                        sub.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || sub=="." || sub=="..") return;
                    string folder=Path.GetFullPath(Path.Combine(apps,"common",sub));
                    if(Directory.Exists(folder)) games.Add(id,new SteamGame {Id=id,Name=name.Trim(),Folder=folder});
                });
            });
            return games.Values.OrderBy(g=>g.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(g=>g.Id).ToList();
        }

        public static HashSet<uint> Running(IEnumerable<uint> ids)
        {
            var running=new HashSet<uint>();
            var candidates=ids.Where(i=>i!=0).Distinct().ToArray();
            if(candidates.Length==0) return running;
            TryRead(()=>{
                using(var steam=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) {
                    if(steam==null) return;
                    string active=Convert.ToString(steam.GetValue("RunningAppID"),CultureInfo.InvariantCulture);
                    foreach(var id in candidates) TryRead(()=>{
                        string key=id.ToString(CultureInfo.InvariantCulture);
                        using(var app=steam.OpenSubKey(@"Apps\"+key)) {
                            if(active==key || (app!=null && object.Equals(app.GetValue("Running"),1))) running.Add(id);
                        }
                    });
                }
            });
            // A crashed client may leave Running set after it has exited.
            if(running.Count>0) {
                var clients=Process.GetProcessesByName("steam");
                if(clients.Length==0) running.Clear();
                foreach(var client in clients) client.Dispose();
            }
            return running;
        }
    }
}
