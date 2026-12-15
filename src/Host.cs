using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Deskmark
{
    sealed partial class Host : IDisposable
    {
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly string command="\""+Assembly.GetExecutingAssembly().Location+"\" --tray";
        readonly Library library;
        readonly string path;
        readonly DispatcherTimer settle=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(500) };
        readonly DispatcherTimer verify=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(550) };
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly RecoveryTimer recovery=new RecoveryTimer();
        Forms.NotifyIcon tray;
        System.Drawing.Icon icon;
        IntPtr handle;
        bool exiting,disposed,tipShown;
        Layout undo,previous;
        Slot undoAnchor;
        string undoSetup;
        Action checkResult;
        public Shell UI { get; private set; }

        public Host(Library lib,string file)
        {
            library=lib;
            path=file;
            UI=new Shell(lib,Desktop.Capture());
            UI.Save=Save;
            UI.Refresh=Refresh;
            UI.Restore=(layout,slots)=>RestoreWithApps(layout,slots,false);
            UI.Place=PlaceOne;
            UI.Launch=QuickLaunch;
            UI.LaunchApp=QuickLaunch;
            UI.UndoLast=Undo;
            UI.Write=()=>library.Save(path);
            UI.LibraryChanged=Bind;
            UI.ToggleGame=ToggleGame;
            gameTimer.Tick+=delegate { CheckGames(); };
            UI.StartsAtLogin=delegate {
                using(var key=Registry.CurrentUser.OpenSubKey(RunKey))
                    return key!=null && (key.GetValue("Deskmark") as string)==command;
            };
            UI.SetStartup=enabled=>{
                using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
                    if(enabled) key.SetValue("Deskmark",command);
                    else key.DeleteValue("Deskmark",false);
                }
            };
            settle.Tick+=delegate { Recover(); };
            verify.Tick+=delegate { Finish(false); };
        }

        public void Start(bool background)
        {
            var view=UI.View;
            handle=new WindowInteropHelper(view).EnsureHandle();
            UI.Shortcuts.Attach(handle);
            HwndSource.FromHwnd(handle).AddHook(Messages);
            view.Activated+=delegate { if(!UI.DialogOpen && checkResult==null) Refresh(); };
            view.Closing+=(s,e)=>{
                if(exiting || disposed) return;
                e.Cancel=true;
                UI.HideToTray();
                if(!tipShown) {
                    tipShown=true;
                    Notify("Deskmark is in the system tray. Right-click its icon to switch layouts or exit.");
                }
            };
            icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            tray=new Forms.NotifyIcon { Icon=icon, Text="Deskmark",Visible=true };
            tray.MouseClick+=(s,e)=>{ if(e.Button==Forms.MouseButtons.Left) Show(); };
            Bind();
            UI.Render();
            if(background) Signal();
            else Show();
        }

        void Show()
        {
            if(disposed) return;
            UI.View.Show();
            if(UI.View.WindowState==WindowState.Minimized) UI.View.WindowState=WindowState.Normal;
            UI.View.Activate();
        }

        void Notify(string text)
        {
            if(tray!=null) tray.ShowBalloonTip(2600,"Deskmark",text,Forms.ToolTipIcon.Info);
        }

        void Refresh()
        {
            if(!disposed && !UI.DialogOpen) UI.SetLive(Desktop.Capture());
        }

        void Bind()
        {
            if(tray==null) return;
            UI.Shortcuts.Sync();
            UpdateGaming();
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Open Deskmark",null,delegate { Show(); });
            menu.Items.Add("Open YouTube",null,delegate { QuickLaunch(MediaApp.YouTube); });
            menu.Items.Add("Open Discord",null,delegate { QuickLaunch(MediaApp.Discord); });
            foreach(var app in library.Apps)
                menu.Items.Add("Open "+app.Name.Replace("&","&&"),null,delegate { QuickLaunch(app); });
            if(library.Layouts.Count>0) menu.Items.Add(new Forms.ToolStripSeparator());
            foreach(var l in library.Layouts) {
                int i=l.Shortcut;
                var item=new Forms.ToolStripMenuItem(l.Name.Replace("&","&&"));
                if(UI.Shortcuts.Active(i)==l) item.ShortcutKeyDisplayString=Chord.Name(i);
                item.Click+=delegate { Switch(l); };
                menu.Items.Add(item);
            }
            menu.Items.Add(new Forms.ToolStripSeparator());
            var back=menu.Items.Add("Undo restore",null,delegate { Undo(); });
            var game=menu.Items.Add("Gaming mode…",null,delegate {
                if(session!=null) EndGame(true);
                else { Show(); if(!UI.DialogOpen) UI.GamingDialog(); }
            });
            var auto=menu.Items.Add("Auto-restore",null,delegate {
                library.Auto=!library.Auto;
                Save();
                UI.Render();
            }) as Forms.ToolStripMenuItem;
            menu.Opening+=delegate {
                back.Enabled=undo!=null && !UI.DialogOpen;
                game.Text=session==null?"Gaming mode…":"End gaming mode";
                game.Enabled=!UI.DialogOpen && !launching;
                auto.Checked=library.Auto;
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit Deskmark",null,delegate {
                exiting=true;
                if(Application.Current!=null) Application.Current.Shutdown();
            });
            if(library.DarkMode) new TrayColors(Theme.Find(library.ThemeName,true)).Apply(menu);
            var old=tray.ContextMenuStrip;
            tray.ContextMenuStrip=menu;
            if(old!=null) UI.View.Dispatcher.BeginInvoke(new Action(old.Dispose));
        }

        void Switch(Layout layout)
        {
            if(UI.DialogOpen) { Show(); return; }
            UI.Open(layout);
            RestoreWithApps(layout,layout.Windows,false);
        }

        void Save()
        {
            CancelRecovery();
            try { library.Save(path); }
            catch(Exception ex) {
                UI.Status("Could not save layouts. "+ex.Message,true);
                if(!UI.View.IsVisible) Notify("Could not save changes. Check the layout folder.");
            }
            Bind();
        }

        IntPtr Messages(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)
        {
            const int Power=0x218,DisplayChange=0x7e,HotKey=0x312;
            if(msg==DisplayChange || (msg==Power && (w.ToInt64()==18 || w.ToInt64()==7))) Signal();
            if(msg==Program.ShowMessage && msg!=0) UI.View.Dispatcher.BeginInvoke(new Action(Show));
            if(msg==HotKey) {
                handled=true;
                int id=unchecked((int)w.ToInt64());
                var layout=UI.Shortcuts.Active(id);
                if(layout!=null) UI.View.Dispatcher.BeginInvoke(new Action(()=>{
                    if(disposed || UI.Shortcuts.Active(id)!=layout) return;
                    if(!UI.RecordShortcut(id)) Switch(layout);
                }));
            }
            return IntPtr.Zero;
        }

        void Signal()
        {
            recovery.Signal(clock.ElapsedMilliseconds);
            settle.Start();
        }

        void CancelRecovery()
        {
            recovery.Cancel();
            settle.Stop();
        }

        void Recover()
        {
            if(session!=null) { CancelRecovery(); return; }
            if(UI.DialogOpen) return;
            var screens=Desktop.Displays();
            var key=string.Join(";",screens.Select(d=>d.Key+","+d.Id+","+d.Work.X+","+d.Work.Y+","+d.Work.W+","+d.Work.H));
            if(!recovery.Ready(clock.ElapsedMilliseconds,key)) return;
            settle.Stop();
            var preferred=library.Preferred(screens);
            if(!library.Auto || preferred==null) { Refresh(); return; }
            RestoreWithApps(preferred,preferred.Windows,true);
        }

        void Undo()
        {
            if(UI.DialogOpen) return;
            Finish();
            if(undo!=null) Apply(undo,undo.Windows,false,true);
        }

        void Finish(bool force=true)
        {
            verify.Stop();
            var callback=checkResult;
            if(callback!=null) callback();
            if(force && verify.IsEnabled && callback!=null) { verify.Stop(); callback(); }
            if(!verify.IsEnabled) checkResult=null;
        }

        static bool Arrived(Move move,Layout live)
        {
            var actual=live.Windows.FirstOrDefault(w=>Planner.SameWindow(move.Current,w));
            if(actual==null || actual.Device!=move.To.Key || actual.State!=move.Target.State) return false;
            if(actual.State!=Mode.Normal) return true;
            var wanted=Planner.Project(move.Target.Rect,move.From,move.To);
            var r=actual.Rect;
            return Math.Abs(wanted.X-r.X)<=3 && Math.Abs(wanted.Y-r.Y)<=3 &&
                Math.Abs(wanted.W-r.W)<=3 && Math.Abs(wanted.H-r.H)<=3;
        }

        void PlaceOne(Slot target,Layer layer)
        {
            Finish();
            CancelRecovery();
            var live=Desktop.Capture();
            var current=live.Windows.FirstOrDefault(s=>Planner.SameWindow(target,s));
            var screen=live.Displays.FirstOrDefault(d=>d.Key==target.Device);
            if(current==null || screen==null) {
                UI.Status("The window or monitor changed. Refresh and try again.",true);
                return;
            }
            var pending=new Layout {Name=Media.Kind(target)==MediaApp.None?target.App:Media.Kind(target).ToString(),
                Displays=new List<Display>{screen},Windows=new List<Slot>{target}};
            Apply(pending,pending.Windows,false,false,layer,live);
        }

        void Apply(Layout layout,List<Slot> slots,bool automatic,bool reversing,Layer layer=Layer.Keep,Layout direct=null,bool gaming=false)
        {
            Finish();
            CancelRecovery();
            var now=direct??Desktop.Capture();
            if(automatic && library.Preferred(now.Displays)!=layout) { Signal(); return; }
            var plan=RestorePlan.Make(layout,slots,now,reversing);
            if(gaming && !reversing && session.Rule!=null)
                plan.Moves.RemoveAll(m=>session.Rule.Owns(QuickApp.ImagePath(m.Current)));
            int refused=plan.Moves.RemoveAll(m=>!Desktop.Place(m.Current,m.Target,m.From,m.To));
            if(plan.Moves.Count==0) {
                string why=refused>0?"Windows blocked the move.":plan.MissingDisplay>0?
                    "Saved monitors are disconnected.":"No matching open windows. Open your apps first.";
                UI.Status(why,true);
                if(!automatic && !UI.View.IsVisible) Notify(why);
                return;
            }
            string setup=Planner.Setup(now.Displays);
            var prior=library.Preferred(now.Displays);
            if(gaming && !reversing) {
                session.Before=plan.Before(now);
                session.Before.Name="Previous windows";
            }
            if(!gaming && !reversing) {
                undo=plan.Before(now);
                undoAnchor=direct==null?null:now.Windows.TakeWhile(w=>w!=undo.Windows[0]).LastOrDefault(w=>w.State!=Mode.Minimized);
                previous=prior;
                undoSetup=setup;
            }
            if(!gaming) UI.CanUndo(!reversing);
            if(direct!=null) Desktop.Order(plan.Moves[0].Current,layer,null,true);
            UI.Status(reversing?"Undoing restore…":"Restoring “"+layout.Name+"”…");
            bool retried=false;
            checkResult=delegate {
                var after=Desktop.Capture();
                // Some browser windows resize themselves on the first DPI change.
                if(!retried && !disposed) {
                    retried=true;
                    bool sent=false;
                    foreach(var m in plan.Moves.Where(m=>!Arrived(m,after))) {
                        var found=after.Windows.FirstOrDefault(w=>Planner.SameWindow(m.Current,w));
                        if(found!=null && after.Displays.Any(d=>d.Key==m.To.Key && d.Work.Equals(m.To.Work)))
                            sent|=Desktop.Place(found,m.Target,m.From,m.To);
                    }
                    if(sent) { verify.Start(); return; }
                }
                bool orderOk=true;
                var front=plan.Moves.Where(m=>m.Target.State!=Mode.Minimized &&
                    after.Windows.Any(w=>Planner.SameWindow(w,m.Current))).ToList();
                if(direct!=null && front.Count>0) {
                    var top=after.Windows.FirstOrDefault(w=>w.Device==front[0].To.Key && w.State!=Mode.Minimized);
                    if(layer!=Layer.Front || top==null || top.Handle!=front[0].Current.Handle)
                        orderOk=Desktop.Order(front[0].Current,layer,null,false,layer==Layer.Front?top:null);
                }
                else if(!gaming && reversing && undoAnchor!=null && front.Count==1)
                    orderOk=Desktop.Order(front[0].Current,Layer.Front,undoAnchor);
                else {
                    // EnumWindows and saved slots both run from front to back.
                    Slot above=gaming && !reversing && session!=null && session.Rule!=null?
                        after.Windows.FirstOrDefault(w=>session.Rule.Owns(QuickApp.ImagePath(w))):null;
                    foreach(var m in front) {
                        var top=above==null ? after.Windows.FirstOrDefault(w=>w.Device==m.To.Key && w.State!=Mode.Minimized) : null;
                        orderOk&=Desktop.Order(m.Current,Layer.Front,above,false,top);
                        above=m.Current;
                    }
                }
                if(front.Count>0) after=Desktop.Capture();
                var ranks=front.Select(m=>after.Windows.FindIndex(w=>Planner.SameWindow(m.Current,w))).ToList();
                if(ranks.Any(i=>i<0) || !ranks.SequenceEqual(ranks.OrderBy(i=>i))) orderOk=false;
                if(direct!=null && ranks.Count==1 && ranks[0]>=0) {
                    var w=after.Windows[ranks[0]];
                    var others=after.Windows.Where(s=>s.Device==w.Device && s.State!=Mode.Minimized).ToList();
                    if(layer==Layer.Front && others.FirstOrDefault()!=w) orderOk=false;
                    if(layer==Layer.Back && others.LastOrDefault()!=w) orderOk=false;
                }
                int placed=plan.Moves.Count(m=>Arrived(m,after));
                int failed=refused+plan.Moves.Count-placed;
                bool changed=false;
                if(gaming) {
                    // Game sessions have their own snapshot, independent of Undo and wake recovery.
                } else if(reversing) {
                    if(placed>0 && setup==undoSetup && prior!=previous) {
                        if(previous!=null && library.Layouts.Contains(previous)) library.Remember(previous,now.Displays);
                        else library.Last.Remove(setup);
                        changed=true;
                    }
                    undo=null;
                }
                else if(placed>0 && !automatic && slots.Count==layout.Windows.Count &&
                    plan.MissingDisplay==0 && library.Layouts.Contains(layout) && prior!=layout) {
                    library.Remember(layout,now.Displays);
                    changed=true;
                }
                UI.SetLive(after);
                string summary=(reversing?"Undo":(automatic?"Auto-restored ":"Restored ")+layout.Name)+
                    "   ·   "+placed+" of "+slots.Count+" placed";
                if(gaming) summary=(reversing?"Gaming mode ended":"Gaming mode · "+layout.Name)+"   ·   "+placed+" windows placed";
                if(plan.MissingWindow>0) summary+="   ·   "+plan.MissingWindow+" unmatched";
                if(plan.MissingDisplay>0) summary+="   ·   "+plan.MissingDisplay+" disconnected";
                if(failed>0) summary+="   ·   "+failed+" unconfirmed";
                if(direct!=null && placed==1) summary=layout.Name+" placed on "+plan.Moves[0].To.Label+
                    (!orderOk?".":layer==Layer.Front?" in front.":layer==Layer.Back?" at the back.":".");
                if(!orderOk) summary+="   ·   Window order restricted";
                UI.Status(summary,placed!=slots.Count || !orderOk);
                if(!UI.View.IsVisible && (!automatic || failed>0)) Notify(summary);
                if(changed) Save();
            };
            verify.Start();
        }

        public void Dispose()
        {
            if(disposed) return;
            Finish();
            disposed=true;
            gameTimer.Stop();
            if(deck!=null) deck.Dispose();
            CancelRecovery();
            UI.Shortcuts.Detach();
            if(tray!=null) {
                if(tray.ContextMenuStrip!=null) tray.ContextMenuStrip.Dispose();
                tray.Visible=false;
                tray.Dispose();
                icon.Dispose();
            }
            if(!exiting && handle!=IntPtr.Zero && HwndSource.FromHwnd(handle)!=null) UI.View.Close();
        }
    }
}
