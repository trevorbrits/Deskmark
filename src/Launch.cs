using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Deskmark
{
    static class Launcher
    {
        public static ProcessStartInfo Command(MediaApp app)
        {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if(app==MediaApp.Discord) {
                foreach(string name in new [] {"Discord","DiscordPTB","DiscordCanary"}) {
                    string update=Path.Combine(local,name,"Update.exe");
                    if(File.Exists(update)) return new ProcessStartInfo(update,"--processStart "+name+".exe") { UseShellExecute=false };
                }
                using(var key=Registry.ClassesRoot.OpenSubKey("discord"))
                    if(key!=null) return new ProcessStartInfo("discord://-/channels/@me") { UseShellExecute=true };
                throw new InvalidOperationException("Install the Discord desktop app to launch it here.");
            }
            if(app!=MediaApp.YouTube) throw new ArgumentException("Unknown app.");
            string[] browsers={@"Google\Chrome\Application\chrome.exe",@"Microsoft\Edge\Application\msedge.exe"};
            using(var pref=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice"))
                if(pref!=null && Convert.ToString(pref.GetValue("ProgId")).StartsWith("MSEdge",StringComparison.OrdinalIgnoreCase))
                    Array.Reverse(browsers);
            foreach(var browser in browsers) {
                foreach(var root in new [] {Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),local}) {
                    if(string.IsNullOrEmpty(root)) continue;
                    string path=Path.Combine(root,browser);
                    if(File.Exists(path))
                        return new ProcessStartInfo(path,"--app=https://www.youtube.com/") { UseShellExecute=false };
                }
            }
            throw new InvalidOperationException("YouTube needs Chrome or Edge for a separate window.");
        }
    }

    sealed partial class Host
    {
        readonly Queue<Func<Task>> requests=new Queue<Func<Task>>();
        bool launching;
        Slot quickVideo;

        // Queue two fast clicks so the app requested last ends up in front even if it starts first.
        async void RunLaunch(Func<Task> request)
        {
            if(disposed) return;
            if(UI.DialogOpen) { Show(); return; }
            requests.Enqueue(request);
            if(launching) return;
            launching=true;
            try {
                while(requests.Count>0 && !disposed) {
                    var next=requests.Dequeue();
                    try {
                        Finish();
                        CancelRecovery();
                        await next();
                    } catch(Exception ex) {
                        if(!disposed) ReportLaunch(ex.Message);
                    }
                }
            } finally { launching=false; }
        }

        void ReportLaunch(string text)
        {
            UI.Status(text,true);
            if(!UI.View.IsVisible) Notify(text);
        }

        async Task<Slot> StartApp(MediaApp app,Layout before)
        {
            UI.Status("Opening "+app+"…");
            using(Process.Start(Launcher.Command(app))) {}
            var wait=Stopwatch.StartNew();
            while(wait.ElapsedMilliseconds<18000 && !disposed) {
                await Task.Delay(300);
                if(disposed) return null;
                var windows=Desktop.Capture().Windows;
                // Chrome can pass the launch to an existing browser process. Only accept a new
                // window of the requested kind, never assume the process returned by Start owns it.
                var found=windows.FirstOrDefault(w=>Media.Kind(w)==app &&
                    !before.Windows.Any(old=>old.Handle==w.Handle && old.Pid==w.Pid));
                if(found==null) continue;
                if(app==MediaApp.YouTube) quickVideo=found;
                await Task.Delay(360);
                return found;
            }
            if(!disposed) throw new TimeoutException("Could not find the new "+app+" window. Wait for it to load and try again.");
            return null;
        }

        void QuickLaunch(MediaApp app)
        {
            RunLaunch(async delegate {
                var now=Desktop.Capture();
                var d=Media.Destination(now.Displays,library.LaunchDisplay);
                if(d==null) { ReportLaunch("Launch monitor disconnected. Choose a monitor in Quick launch."); return; }
                var found=app==MediaApp.YouTube && quickVideo!=null ?
                    now.Windows.FirstOrDefault(w=>Planner.SameWindow(quickVideo,w) && Media.Kind(w)==app) : null;
                found=found??Media.Existing(app,now.Windows)??await StartApp(app,now);
                if(disposed || found==null) return;
                var live=Desktop.Capture();
                var monitor=Media.Destination(live.Displays,Planner.Identity(d));
                if(monitor==null) { ReportLaunch("The launch monitor was disconnected."); return; }
                var box=Media.Quick(monitor,app,library.PairStyle);
                var target=found.Copy();
                target.Device=monitor.Key;
                target.Rect=box.Rect;
                target.State=box.State;
                target.RestoreMax=false;
                UI.Open(null);
                UI.SetLive(live);
                PlaceOne(target,Layer.Front);
            });
        }

        void QuickLaunch(QuickApp app)
        {
            RunLaunch(async delegate {
                var command=app.Command();
                if(app.LaunchOnly) {
                    using(Process.Start(command)) {}
                    UI.Status("Opened "+app.Name+".");
                    return;
                }
                var before=Desktop.Capture();
                var destination=Media.Destination(before.Displays,app.Monitor);
                if(destination==null) {
                    ReportLaunch("Monitor disconnected. Choose a different monitor for "+app.Name+" in Quick launch.");
                    return;
                }
                var live=before;
                var found=app.Reuse?app.Find(live.Windows):null;
                if(found==null) {
                    UI.Status("Opening "+app.Name+"…");
                    int pid;
                    using(var process=Process.Start(command)) pid=process.Id;
                    var timer=Stopwatch.StartNew();
                    while(!disposed && timer.ElapsedMilliseconds<14000) {
                        await Task.Delay(300);
                        if(disposed) return;
                        live=Desktop.Capture();
                        found=app.Find(live.Windows,before.Windows,pid);
                        if(found!=null) break;
                    }
                    if(disposed) return;
                    if(found==null) {
                        ReportLaunch(app.Find(live.Windows)!=null?
                            app.Name+" didn’t open a new window. Enable “Reuse an open window” to place it.":
                            "Couldn’t match a window for "+app.Name+". Choose the running app or use “Open without moving”.");
                        return;
                    }
                }
                var to=Media.Destination(live.Displays,Planner.Identity(destination));
                if(to==null) { ReportLaunch("The launch monitor was disconnected."); return; }
                var from=live.Displays.First(d=>d.Key==found.Device);
                var target=Media.PositionAt(found,from,to,app.Position);
                UI.Open(null);
                UI.SetLive(live);
                PlaceOne(target,Layer.Front);
            });
        }

        void RestoreWithApps(Layout layout,List<Slot> slots,bool automatic)
        {
            RunLaunch(async delegate {
                string error=null;
                if(library.Reopen) {
                    var live=Desktop.Capture();
                    var missing=Media.Needed(layout,slots,live);
                    var failed=new HashSet<MediaApp>();
                    foreach(var app in missing) {
                        if(disposed) return;
                        live=Desktop.Capture();
                        if(automatic && (library.Preferred(live.Displays)!=layout || !library.Auto)) return;
                        if(failed.Contains(app) || !Media.Needed(layout,slots,live).Contains(app)) continue;
                        try { await StartApp(app,live); }
                        catch(Exception ex) { failed.Add(app); error=ex.Message; }
                    }
                }
                if(disposed || (automatic && !library.Auto)) return;
                Apply(layout,slots,automatic,false);
                if(error!=null) ReportLaunch(error);
            });
        }
    }
}
