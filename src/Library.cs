using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Deskmark
{
    public sealed class Library
    {
        public bool Auto=true;
        public List<Layout> Layouts=new List<Layout>();
        public Dictionary<string,string> Last=new Dictionary<string,string>();
        public bool Hotkeys=true;
        public bool Reopen=true;
        public string ThemeName=Theme.All[0].Name;
        public bool DarkMode;
        public List<QuickApp> Apps=new List<QuickApp>();
        public List<GameRule> Games=new List<GameRule>();
        public bool DetectGames=true;
        public string LaunchDisplay="";
        public PairStyle PairStyle=PairStyle.Overlap;
        public Layout Create(string name, Layout live, IEnumerable<Slot> selection)
        {
            var layout=new Layout { Name=name.Trim(), Id=Guid.NewGuid().ToString("N"),
                Shortcut=Enumerable.Range(1,9).FirstOrDefault(i=>Layouts.All(l=>l.Shortcut!=i)) };
            Update(layout,live,selection);
            Layouts.Add(layout);
            return layout;
        }

        public string NameProblem(string name,Layout except)
        {
            if(string.IsNullOrWhiteSpace(name)) return "Enter a layout name.";
            if(Layouts.Any(l=>l!=except && l.Name.Equals(name.Trim(),StringComparison.OrdinalIgnoreCase)))
                return "A layout with this name already exists.";
            return null;
        }

        public void Update(Layout layout, Layout live, IEnumerable<Slot> selection)
        {
            var snapshot=live.Select(selection);
            if(snapshot.Windows.Count==0) throw new InvalidOperationException("Select at least one open window.");
            layout.Displays=snapshot.Displays;
            layout.Windows=snapshot.Windows;
            layout.Saved=DateTime.UtcNow.Ticks;
            foreach(var key in Last.Where(p=>p.Value==layout.Id).Select(p=>p.Key).ToList()) Last.Remove(key);
            Remember(layout,live.Displays);
        }
        public Layout Preferred(List<Display> displays)
        {
            string id;
            if(!Last.TryGetValue(Planner.Setup(displays),out id)) return null;
            return Layouts.FirstOrDefault(l=>l.Id==id);
        }

        public void Remember(Layout l,List<Display> displays)
        {
            Last[Planner.Setup(displays)]=l.Id;
        }

        public void Forget(Layout l)
        {
            Layouts.Remove(l);
            Games.RemoveAll(rule=>rule.LayoutId==l.Id);
            foreach(var key in Last.Where(pair=>pair.Value==l.Id).Select(pair=>pair.Key).ToList())
                Last.Remove(key);
        }

        static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength=16*1024*1024 };
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp=path+".tmp";
            File.WriteAllText(temp,Serializer().Serialize(this));
            if(File.Exists(path)) File.Replace(temp,path,path+".bak");
            else File.Move(temp,path);
        }

        static Library Read(string path)
        {
            var lib=Serializer().Deserialize<Library>(File.ReadAllText(path));
            if(lib==null || lib.Last==null || lib.Layouts==null ||
                lib.Layouts.Any(l=>l==null || string.IsNullOrEmpty(l.Name) || string.IsNullOrEmpty(l.Id) ||
                    l.Displays==null || l.Windows==null || l.Displays.Any(d=>d==null || d.Key==null ||
                    d.Work.H<=0 || d.Work.W<=0 || d.Bounds.W<=0 || d.Bounds.H<=0) ||
                    l.Windows.Any(w=>w==null || w.App==null || w.Title==null || w.Rect.W<=0 || w.Rect.H<=0 ||
                    !l.Displays.Any(d=>d.Key==w.Device))))
                throw new InvalidDataException("Invalid layout data.");
            lib.ThemeName=Theme.Find(lib.ThemeName).Name;
            if(lib.Games==null) lib.Games=new List<GameRule>();
            lib.Games.RemoveAll(r=>r==null || !lib.Layouts.Any(l=>l.Id==r.LayoutId) ||
                (r.SteamId==0?string.IsNullOrWhiteSpace(r.File):
                string.IsNullOrWhiteSpace(r.SteamName) || string.IsNullOrWhiteSpace(r.SteamFolder)));
            if(lib.Apps==null) lib.Apps=new List<QuickApp>();
            lib.Apps.RemoveAll(a=>a==null || string.IsNullOrWhiteSpace(a.Name) || string.IsNullOrWhiteSpace(a.File));
            foreach(var app in lib.Apps) {
                if(string.IsNullOrEmpty(app.Id)) app.Id=QuickApp.LegacyId(app.File,app.Name);
                if(!Enum.IsDefined(typeof(Position),app.Position)) app.Position=Position.Center;
                if(app.Monitor==null) app.Monitor="";
            }
            return lib;
        }

        public static Library Load(string path)
        {
            if(!File.Exists(path) && !File.Exists(path+".bak")) return new Library();
            try { return Read(path); }
            catch(Exception ex) {
                if (!File.Exists(path+".bak")) throw new InvalidDataException("Cannot read "+path,ex);
                var backup=Read(path+".bak");
                if(File.Exists(path)) File.Move(path,path+"."+DateTime.UtcNow.Ticks+".bad");
                return backup;
            }
        }
    }
}
