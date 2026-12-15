using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Threading;
using System.Web.Script.Serialization;

namespace Deskmark
{
    public sealed class GameRule
    {
        public string File, LayoutId;
        public bool ReturnOnExit=true;
        public uint SteamId;
        public string SteamName,SteamFolder;

        [ScriptIgnore] public string Key { get { return SteamId==0?File:"steam:"+SteamId; } }
        [ScriptIgnore] public string Title { get { return SteamId==0?Path.GetFileNameWithoutExtension(File):SteamName; } }

        internal bool Owns(string path)
        {
            if(string.IsNullOrEmpty(path)) return false;
            if(SteamId==0) return string.Equals(path,File,StringComparison.OrdinalIgnoreCase);
            return !string.IsNullOrEmpty(SteamFolder) &&
                path.StartsWith(SteamFolder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
        }
    }

    // Require two consecutive observations. A launcher can briefly replace its main window.
    sealed class GameWatch
    {
        readonly HashSet<string> paused=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string pending;
        int missed;
        public void Suppress(string file) { if(file!=null) paused.Add(file); }

        public GameRule Next(IEnumerable<GameRule> rules,HashSet<string> running,string active,out bool ended)
        {
            paused.RemoveWhere(path=>!running.Contains(path));
            ended=false;
            if(active!=null) {
                missed=running.Contains(active)?0:missed+1;
                ended=missed>=2;
                pending=null;
                return null;
            }
            missed=0;
            var candidate=rules.FirstOrDefault(r=>running.Contains(r.Key) && !paused.Contains(r.Key));
            if(candidate==null) { pending=null; return null; }
            if(pending!=candidate.Key) { pending=candidate.Key; return null; }
            pending=null;
            return candidate;
        }

        public static HashSet<string> Running(IEnumerable<GameRule> rules,Func<IEnumerable<uint>,HashSet<uint>> steamStatus)
        {
            var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var installed=rules.Where(r=>r.SteamId!=0).ToList();
            if(installed.Count>0) {
                var playing=steamStatus(installed.Select(r=>r.SteamId));
                foreach(var game in installed.Where(g=>playing.Contains(g.SteamId))) found.Add(game.Key);
            }
            var files=rules.Where(r=>r.SteamId==0).Select(r=>r.File);
            foreach(var file in files.Distinct(StringComparer.OrdinalIgnoreCase)) {
                try {
                    var name=Path.GetFileNameWithoutExtension(file);
                    if(string.IsNullOrWhiteSpace(name)) continue;
                    foreach(var process in Process.GetProcessesByName(name)) using(process) {
                        if(string.Equals(QuickApp.ImagePath(new Slot {Pid=process.Id}),file,StringComparison.OrdinalIgnoreCase))
                            found.Add(file);
                    }
                } catch(ArgumentException) { }
                  catch(InvalidOperationException) { }
                  catch(System.ComponentModel.Win32Exception) { }
            }
            return found;
        }
    }

    sealed partial class Host
    {
        sealed class Session
        {
            public GameRule Rule;
            public string Name;
            public bool Return;
            public Layout Before;
        }
        readonly DispatcherTimer gameTimer=new DispatcherTimer { Interval=TimeSpan.FromSeconds(2) };
        readonly GameWatch watch=new GameWatch();
        internal Func<IEnumerable<uint>,HashSet<uint>> SteamActivity=SteamLibrary.Running;
        Session session;

        void UpdateGaming()
        {
            UI.GameStatus(session==null?null:session.Name);
            gameTimer.IsEnabled=!disposed && tray!=null && (session!=null?session.Rule!=null:
                library.DetectGames && library.Games.Count>0);
        }

        internal void CheckGames()
        {
            if(disposed || launching || UI.DialogOpen || checkResult!=null) return;
            var active=session==null?null:session.Rule;
            if(session!=null && active==null) return;
            var running=GameWatch.Running(active==null?library.Games.AsEnumerable():new [] {active},SteamActivity);
            bool ended;
            var rule=watch.Next(library.Games,running,active==null?null:active.Key,out ended);
            if(ended) EndGame(false);
            else if(rule!=null && library.DetectGames) {
                var layout=library.Layouts.FirstOrDefault(l=>l.Id==rule.LayoutId);
                if(layout==null || !BeginGame(layout,rule)) watch.Suppress(rule.Key);
            }
        }

        bool BeginGame(Layout layout,GameRule rule)
        {
            if(disposed || session!=null || UI.DialogOpen || launching || !library.Layouts.Contains(layout)) return false;
            Finish();
            if(rule!=null && rule.SteamId!=0 && !Directory.Exists(rule.SteamFolder)) {
                var moved=SteamLibrary.Scan().FirstOrDefault(g=>g.Id==rule.SteamId);
                if(moved!=null) rule.SteamFolder=moved.Folder;
            }
            var next=new Session {Name=layout.Name,Rule=rule,Return=rule==null || rule.ReturnOnExit};
            session=next;
            Apply(layout,layout.Windows,false,false,gaming:true);
            if(next.Before==null) session=null;
            UpdateGaming();
            return session!=null;
        }

        bool EndGame(bool manual)
        {
            if(session==null || UI.DialogOpen || launching) return false;
            Finish();
            var old=session;
            session=null;
            if(manual && old.Rule!=null) watch.Suppress(old.Rule.Key);
            UpdateGaming();
            if(old.Return) Apply(old.Before,old.Before.Windows,false,true,gaming:true);
            else UI.Status("Gaming mode ended. Windows left in place.");
            return true;
        }

        bool ToggleGame(Layout layout)
        {
            return session==null?BeginGame(layout,null):EndGame(true);
        }
    }
}
