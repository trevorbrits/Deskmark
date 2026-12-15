using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using Forms=System.Windows.Forms;
using System.IO;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace Deskmark
{
    static partial class Tests
    {
        sealed class TestForm : Forms.Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            public TestForm()
            {
                Text="Deskmark placement probe";
                Opacity=0.01;
                ShowInTaskbar=true;
                StartPosition=Forms.FormStartPosition.Manual;
                Bounds=new System.Drawing.Rectangle(30,50,450,340);
                var timer=new Forms.Timer { Interval=65000 };
                timer.Tick+=delegate { Close(); };
                timer.Start();
            }
        }

        [DllImport("user32")] static extern bool PostMessage(IntPtr h,int message,IntPtr w,IntPtr l);
        [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h,int command);

        static int Rank(Slot s)
        {
            int i=0;
            var h=new IntPtr(s.Handle);
            while((h=GetWindow(h,3))!=IntPtr.Zero && i<1024) i++;
            return i;
        }

        static void Pump(int ms)
        {
            var frame=new DispatcherFrame();
            var stop=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(ms) };
            stop.Tick+=delegate { stop.Stop(); frame.Continue=false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }

        static void RuntimeCheck(Layout initial,List<Display> screens,Slot probe)
        {
            string path=Path.GetFullPath("build/runtime-test.json");
            var lib=new Library {DarkMode=true,ThemeName="Mint"};
            var fixture=lib.Create("Deskmark test",new Layout { Displays=screens },initial.Windows);
            fixture.Shortcut=9;
            var other=screens.FirstOrDefault(d=>d.Key!=probe.Device)??screens[0];
            var away=new Slot { Device=other.Key, Rect=new Box(other.Work.X+100,other.Work.Y+85,510,305) };
            Desktop.Place(probe,away,other,other);
            Pump(410);
            using(var host=new Host(lib,path)) {
                host.Start(false);
                var view=host.UI.View;
                Check(view.IsVisible,"host opens main window");
                Click((System.Windows.Controls.Button)view.FindName("AddApp"));
                var position=(System.Windows.Controls.ComboBox)view.FindName("AppPosition");
                Pump(120);
                position.IsDropDownOpen=true;
                Pump(150);
                var popup=(System.Windows.Controls.Primitives.Popup)position.Template.FindName("PART_Popup",position);
                Check(popup.IsOpen && popup.Child.IsVisible && popup.Child.RenderSize.Width>=position.ActualWidth-3 &&
                    position.ItemContainerGenerator.ContainerFromIndex(0)!=null,"themed position picker opens with choices");
                var choice=(System.Windows.Controls.ComboBoxItem)position.ItemContainerGenerator.ContainerFromIndex(0);
                Check(choice.Foreground.ToString()==view.Resources["Body"].ToString() &&
                    ((System.Windows.Controls.Border)popup.Child).Background.ToString()==view.Resources["Card"].ToString(),
                    "dark popup uses readable text on the matching card surface");
                position.IsDropDownOpen=false;
                Click((System.Windows.Controls.Button)view.FindName("Cancel"));
                Click((System.Windows.Controls.Button)view.FindName("Settings"));
                view.Close();
                Pump(200);
                Check(!view.IsVisible,"closing hides to tray");
                Check(!host.UI.DialogOpen,"a hidden modal cannot block wake recovery");
                var hwnd=new WindowInteropHelper(view).Handle;
                if(hwnd==IntPtr.Zero) { Check(false,"tray host keeps message window"); return; }
                PostMessage(hwnd,0x218,new IntPtr(18),IntPtr.Zero);
                PostMessage(hwnd,0x7e,IntPtr.Zero,IntPtr.Zero);
                Pump(1500);
                Check(Desktop.Capture().Windows.Single(w=>w.Pid==probe.Pid).Rect.Equals(away.Rect),
                    "power notification does not move windows immediately");
                Pump(6300);
                var after=Desktop.Capture().Windows.Single(w=>w.Pid==probe.Pid);
                Check(after.Rect.Equals(probe.Rect),"wake and display notification recover while in tray");
                host.UI.UndoLast();
                Pump(900);
                Check(Desktop.Capture().Windows.Single(w=>w.Pid==probe.Pid).Rect.Equals(away.Rect),
                    "one-click undo reverses automatic recovery");
                host.UI.Restore(fixture,fixture.Windows);
                Pump(900);
                Check(Desktop.Capture().Windows.Single(w=>w.Pid==probe.Pid).Rect.Equals(probe.Rect),
                    "manual restore through main window command");
                if(host.UI.Shortcuts.Active(9)==fixture) {
                    Desktop.Place(probe,away,other,other);
                    Pump(450);
                    PostMessage(hwnd,0x312,new IntPtr(9),IntPtr.Zero);
                    Pump(1000);
                    Check(Desktop.Capture().Windows.Single(w=>w.Pid==probe.Pid).Rect.Equals(probe.Rect),
                        "registered shortcut message restores its layout while hidden");
                } else Console.WriteLine("Ctrl+Alt+9 occupied, shortcut message check skipped.");
                PostMessage(hwnd,Program.ShowMessage,IntPtr.Zero,IntPtr.Zero);
                Pump(350);
                Check(view.IsVisible,"second launch brings back the window");
                var replacement=Chord.Of(7,0x83);
                Check(host.UI.Shortcuts.Change(fixture,replacement)==null && host.UI.Shortcuts.Active(9)==null,
                    "replace numbered binding on a live host");
                host.UI.Open(fixture);
                Click((System.Windows.Controls.Button)view.FindName("EditShortcut"));
                PostMessage(hwnd,0x312,new IntPtr(replacement),IntPtr.Zero);
                Pump(230);
                Check(host.UI.DialogOpen && ((System.Windows.Controls.TextBlock)view.FindName("RecordedKeys")).Text.Contains("F20"),
                    "registered shortcut in editor is captured instead of switching layout");
                Click((System.Windows.Controls.Button)view.FindName("Cancel"));
                view.Close();
                Desktop.Place(probe,away,other,other);
                Pump(470);
                PostMessage(hwnd,0x312,new IntPtr(replacement),IntPtr.Zero);
                Pump(1250);
                Check(Desktop.Capture().Windows.Single(w=>w.Pid==probe.Pid).Rect.Equals(probe.Rect),
                    "custom global shortcut message restores its assigned layout from the tray");
            }
        }

        static void CheckLayers(Slot probe,Display d)
        {
            using(var child=Process.Start(new ProcessStartInfo(typeof(Tests).Assembly.Location,"probe") { UseShellExecute=false,CreateNoWindow=true })) {
                try {
                    Slot second=null;
                    for(int i=0;i<50 && second==null;i++) {
                        Pump(100);
                        second=Desktop.Capture().Windows.SingleOrDefault(s=>s.Pid==child.Id);
                    }
                    Check(second!=null,"second test window appeared");
                    if(second==null) return;
                    using(var host=new Host(new Library(),Path.GetFullPath("build/layers.json"))) {
                        var video=Media.PositionAt(probe,d,d,Position.Upper);
                        var chat=Media.PositionAt(second,d,d,Position.Lower);
                        host.UI.Place(video,Layer.Front);
                        Pump(920);
                        host.UI.Place(chat,Layer.Front);
                        Pump(920);
                        Func<List<Slot>> read=()=>Desktop.Capture().Windows.Where(s=>s.Pid==probe.Pid || s.Pid==child.Id).ToList();
                        var pair=read();
                        Action<string> dump=step=>Console.WriteLine(step+" "+string.Join(" / ",read().Select(w=>
                            (w.Pid==probe.Pid?"video":"chat")+" #"+Rank(w)+" "+w.Rect.X+","+w.Rect.Y+" "+w.Rect.W+"x"+w.Rect.H))+
                            " "+((System.Windows.Controls.TextBlock)host.UI.View.FindName("Status")).Text);
                        dump("overlap");
                        Check(pair.Count==2 && pair[0].Pid==child.Id && pair[0].Rect.Equals(chat.Rect) &&
                            pair[1].Rect.Equals(video.Rect),"last placed window on top in portrait overlap");
                        host.UI.Place(video,Layer.Front);
                        Pump(920);
                        dump("front");
                        Check(read()[0].Pid==probe.Pid,"bring to front even without moving");
                        host.UI.Place(video,Layer.Back);
                        Pump(920);
                        dump("back");
                        Check(read()[0].Pid==child.Id,"send to back without moving");
                        var saved=new Layout { Name="Stack", Displays=new List<Display>{d},Windows=new List<Slot>{video,chat} };
                        host.UI.Restore(saved,saved.Windows);
                        Pump(1250);
                        dump("restore");
                        Check(read()[0].Pid==probe.Pid,"restore saved stacking order");
                        host.UI.UndoLast();
                        Pump(1250);
                        dump("undo");
                        Check(read()[0].Pid==child.Id,"undo restores previous stacking order");
                    }
                } finally {
                    if(!child.HasExited) { child.CloseMainWindow(); if(!child.WaitForExit(500)) child.Kill(); }
                }
            }
        }

        static partial void RunNative(bool desktop)
        {
            var screens=Desktop.Displays();
            Check(screens.Count>0 && screens.Count(d=>d.Primary)==1,"enumerate physical monitors");
            foreach(var d in screens)
                Console.WriteLine("Screen {0} at {1},{2} {3}x{4}, work {5}x{6}, identity {7}",d.Number,
                    d.Bounds.X,d.Bounds.Y,d.Bounds.W,d.Bounds.H,d.Work.W,d.Work.H,string.IsNullOrEmpty(d.Id)?"fallback":"available");
            Check(screens.Select(d=>d.Key).Distinct().Count()==screens.Count,"distinct screen names");
            var now=Desktop.Capture();
            Console.WriteLine("{0} eligible open windows",now.Windows.Count);
            Check(now.Windows.All(w=>screens.Any(d=>d.Key==w.Device) && w.Pid!=Process.GetCurrentProcess().Id &&
                w.Rect.W>0 && w.Rect.H>0),"capture includes only valid external windows");
            if(!desktop) return;
            var yt=Launcher.Command(MediaApp.YouTube);
            Check(File.Exists(yt.FileName) && yt.Arguments=="--app=https://www.youtube.com/","standalone YouTube window command");
            var discord=Launcher.Command(MediaApp.Discord);
            Check((File.Exists(discord.FileName) && discord.Arguments.Contains("Discord.exe")) ||
                discord.FileName.StartsWith("discord:"),"installed Discord launcher");

            using(var child=Process.Start(new ProcessStartInfo(typeof(Tests).Assembly.Location,"probe") { UseShellExecute=false, CreateNoWindow=true })) {
                try {
                    Slot probe=null;
                    for(int i=0;i<40 && probe==null;i++) {
                        Thread.Sleep(100);
                        probe=Desktop.Capture().Windows.SingleOrDefault(w=>w.Pid==child.Id && w.Title=="Deskmark placement probe");
                    }
                    Check(probe!=null,"capture the test window");
                    if(probe==null) return;
                    if(Environment.GetCommandLineArgs().Contains("layers")) {
                        CheckLayers(probe,Media.Destination(screens,""));
                        return;
                    }
                    var initial=Desktop.Capture().Select(new [] {probe});
                    var current=probe;
                    foreach(var d in screens.OrderBy(s=>s.Primary)) {
                        foreach(var mode in new [] {Mode.Normal,Mode.Maximized,Mode.Minimized,Mode.Normal}) {
                            var target=new Slot { Device=d.Key, Rect=new Box(d.Work.X+85,d.Work.Y+70,545,365), State=mode };
                            var applied=Desktop.Place(current,target,d,d);
                            Thread.Sleep(420);
                            current=Desktop.Capture().Windows.Single(w=>w.Pid==child.Id);
                            bool right=applied && current.Device==d.Key && current.State==mode;
                            if(mode==Mode.Normal) right &= current.Rect.Equals(target.Rect);
                            if(!right) Console.WriteLine("Got {0}, {1} at {2},{3} {4}x{5}",current.Device,current.State,current.Rect.X,current.Rect.Y,current.Rect.W,current.Rect.H);
                            Check(right,"place "+mode+" on "+d.Label);
                        }
                    }
                    foreach(var d in screens) {
                        var max=new Slot { Device=d.Key, Rect=new Box(d.Work.X+95,d.Work.Y+60,525,335), State=Mode.Maximized };
                        bool submitted=Desktop.Place(current,max,d,d);
                        Thread.Sleep(480);
                        current=Desktop.Capture().Windows.Single(w=>w.Pid==child.Id);
                        Console.WriteLine("Maximized move to {0}, submitted {1}, observed {2} {3} at {4},{5}",
                            d.Number,submitted,current.Device,current.State,current.Rect.X,current.Rect.Y);
                        Check(current.Device==d.Key && current.State==Mode.Maximized,"move maximized window to "+d.Label);
                    }
                    Check(Desktop.Place(current,probe,initial.Displays[0],initial.Displays[0]),"undo submitted");
                    Thread.Sleep(420);
                    var final=Desktop.Capture().Windows.Single(w=>w.Pid==child.Id);
                    Check(final.Rect.Equals(probe.Rect) && final.State==probe.State,"undo restores original position");
                    var fake=App(probe.Handle,"Different application");
                    Check(!Desktop.Place(fake,probe,initial.Displays[0],initial.Displays[0]),"refuse stale HWND");
                    NativeGaming(final);
                    RuntimeCheck(initial,screens,probe);
                    CheckLayers(probe,Media.Destination(screens,""));
                } finally {
                    if(!child.HasExited) { child.CloseMainWindow(); if(!child.WaitForExit(500)) child.Kill(); }
                }
            }
        }
    }
}
