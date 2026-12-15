using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace Deskmark
{
    static partial class Tests
    {
        static void NativeQuickLaunch()
        {
            var path=Path.GetFullPath("build/DeskmarkProbe.exe");
            var app=new QuickApp {File=path,Name="Probe",Position=Position.Left};
            var destination=Media.Destination(Desktop.Displays(),"");
            var lib=new Library();
            lib.Apps.Add(app);
            Func<Slot[]> probes=()=>Desktop.Capture().Windows.Where(w=>w.Title=="Deskmark quick launch probe" &&
                string.Equals(QuickApp.ImagePath(w),path,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(probes().Length>0) throw new InvalidOperationException("Test helper already running.");
            using(var host=new Host(lib,Path.GetFullPath("build/probe-settings.json"))) {
                var view=host.UI.View;
                Action launch=delegate {
                    var panel=(Panel)view.FindName("CustomApps");
                    view.Dispatcher.BeginInvoke(new Action(()=>Click((Button)((Panel)panel.Children[0]).Children[1])));
                };
                try {
                    app.Monitor="disconnected";
                    launch(); Pump(300);
                    Check(probes().Length==0 && ((TextBlock)view.FindName("Status")).Text.Contains("disconnected"),
                        "unavailable monitor skips launch");
                    app.Monitor=Planner.Identity(destination);
                    launch();
                    for(int i=0;i<40 && probes().Length==0;i++) Pump(120);
                    Pump(1550);
                    var first=probes().SingleOrDefault();
                    Check(first!=null && first.Device==destination.Key &&
                        first.Rect.Equals(Media.PositionAt(first,destination,destination,Position.Left).Rect),
                        "launch a real executable on the selected monitor in the requested position");
                    if(first==null) return;
                    app.Position=Position.Right;
                    launch(); Pump(1050);
                    var reused=probes();
                    Check(reused.Length==1 && reused[0].Pid==first.Pid &&
                        reused[0].Rect.Equals(Media.PositionAt(first,destination,destination,Position.Right).Rect),
                        "reuse existing app and move to right half");
                    var wrong=new QuickApp {File=Path.Combine(Path.GetDirectoryName(path),"other","DeskmarkProbe.exe")};
                    Check(wrong.Find(reused.ToList())==null,"same filename in a different directory is never a match");
                    host.UI.Refresh();
                    Click((Button)view.FindName("AddApp"));
                    var combo=(ComboBox)view.FindName("RunningApps");
                    combo.SelectedItem=combo.Items.OfType<ComboBoxItem>().FirstOrDefault(i=>string.Equals((string)i.ToolTip,path,StringComparison.OrdinalIgnoreCase));
                    Check(string.Equals(((TextBox)view.FindName("AppPath")).Text,path,StringComparison.OrdinalIgnoreCase),
                        "running app picker fills the real executable path");
                    Click((Button)view.FindName("Cancel"));
                    app.Reuse=false; app.Position=Position.Top;
                    launch(); Pump(1950);
                    var many=probes();
                    Check(many.Length==2 && many.Any(w=>w.Pid==first.Pid && w.Rect.Equals(reused[0].Rect)) &&
                        many.Any(w=>w.Pid!=first.Pid && w.Rect.Equals(Media.PositionAt(first,destination,destination,Position.Top).Rect)),
                        "fresh launch moves only the newly opened window");
                    app.LaunchOnly=true;
                    app.Monitor="disconnected";
                    launch(); Pump(1000);
                    var untouched=probes().Where(w=>!many.Any(m=>m.Pid==w.Pid)).ToList();
                    Check(untouched.Count==1 && untouched[0].Rect.Equals(new Box(60,80,450,350)),
                        "open without moving keeps the new window at its own position");
                } finally {
                    foreach(var probe in probes()) PostMessage(new IntPtr(probe.Handle),0x10,IntPtr.Zero,IntPtr.Zero);
                    Pump(300);
                }
            }
        }

        static void DarkModeUI()
        {
            var live=Example();
            var lib=new Library {ThemeName="Sky"};
            var layout=lib.Create("Deep work",live,live.Windows);
            var shell=new Shell(lib,live);
            var view=shell.View;
            string path=Path.GetFullPath("build/dark-settings.json");
            shell.Write=()=>lib.Save(path);
            shell.Open(layout);
            Func<string,Button> button=n=>(Button)view.FindName(n);
            var frame=(Grid)view.FindName("Frame");
            var original=frame.Background.ToString();
            Click(button("Settings"));
            var dark=(CheckBox)view.FindName("DarkMode");
            Check(dark!=null && dark.IsChecked==false,"existing themes start in light mode");
            Check(button("ToggleDark")!=null,"sidebar has a mode toggle");
            if(dark==null || button("ToggleDark")==null) return;
            Action toggle=()=>{
                dark.IsChecked=dark.IsChecked!=true;
                dark.RaiseEvent(new System.Windows.RoutedEventArgs(CheckBox.ClickEvent));
            };
            toggle();
            var options=(Panel)view.FindName("Themes");
            var colors=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<5;i++) {
                Click((Button)options.Children[i]);
                Render(shell,"night"+i,820,580);
                var color=((System.Windows.Media.SolidColorBrush)frame.Background).Color;
                colors.Add(color.ToString());
                Check(color.R<65 && color.G<65 && color.B<65 && dark.IsChecked==true,
                    "dark background remains active when changing theme "+i);
            }
            Check(colors.Count==5,"distinct dark backgrounds for each theme");
            using(var tray=new System.Windows.Forms.ContextMenuStrip()) {
                var open=tray.Items.Add("Open Deskmark");
                new TrayColors(Theme.Find("Sky",true)).Apply(tray);
                Check(tray.BackColor.GetBrightness()<.25 && open.ForeColor.GetBrightness()>.8,"readable dark tray menu");
            }
            Click(button("Cancel"));
            Check(frame.Background.ToString()==original && lib.ThemeName=="Sky","cancel restores previous color and mode");
            Click(button("Settings")); toggle();
            Click((Button)options.Children[2]);
            shell.Write=delegate {throw new IOException("Unavailable");};
            Click(button("Confirm"));
            Check(shell.DialogOpen && lib.ThemeName=="Sky","failed dark mode save leaves preview editable");
            Click(button("Cancel"));
            Check(original==frame.Background.ToString(),"failed save leaves both preferences unchanged");
            shell.Write=()=>lib.Save(path);
            Click(button("Settings")); toggle();
            Click(button("Confirm"));
            Render(shell,"dark",1060,750);
            var back=Library.Load(path);
            var reopened=new Shell(back,live);
            Check(frame.Background.ToString()!=original && frame.Background.ToString()==((Grid)reopened.View.FindName("Frame")).Background.ToString()
                && back.ThemeName=="Sky" && back.Layouts.Single().Shortcut==layout.Shortcut,"dark mode survives restart without changing the layout");
            Click(button("Settings")); toggle(); shell.HideToTray();
            Check(frame.Background.ToString()!=original,"hide to tray discards unsaved light mode");
            Click(button("EditShortcut")); Render(shell,"dark-shortcut",850,600); Click(button("Cancel"));
            Click(button("AddApp")); Render(shell,"dark-app",820,580); Click(button("Cancel"));
            shell.Write=delegate {throw new IOException("Unavailable");};
            Click(button("ToggleDark"));
            Check(frame.Background.ToString()!=original,"quick toggle rolls back on failure");
            shell.Write=()=>lib.Save(path);
            Click(button("ToggleDark"));
            Check(frame.Background.ToString()==original && ((Grid)new Shell(Library.Load(path),live).View.FindName("Frame")).Background.ToString()==original,
                "sidebar toggle restores and saves the same light color");
        }

        static void CustomizationUI()
        {
            var live=Example();
            var lib=new Library();
            var layout=lib.Create("Studio",live,live.Windows);
            var shell=new Shell(lib,live);
            string path=Path.GetFullPath("build/custom-settings.json");
            shell.Write=()=>lib.Save(path);
            shell.Open(layout);
            var view=shell.View;
            Func<string,Button> button=n=>(Button)view.FindName(n);
            var frame=(Grid)view.FindName("Frame");
            var original=frame.Background.ToString();
            Click(button("Settings"));
            var themes=(Panel)view.FindName("Themes");
            Check(themes!=null && themes.Children.Count==5,"five theme choices in Settings");
            if(themes!=null) {
                var colors=new System.Collections.Generic.HashSet<string>();
                var accents=new System.Collections.Generic.HashSet<string>();
                for(int i=0;i<5;i++) {
                    Click((Button)themes.Children[i]);
                    Render(shell,"theme"+i,820,580);
                    colors.Add(frame.Background.ToString());
                    accents.Add(button("Primary").Background.ToString());
                }
                Check(colors.Count==5 && accents.Count==5,"full themes change background and action colors");
                Click(button("Cancel"));
                Check(original==frame.Background.ToString(),"discard preview on cancel");
                Click(button("Settings"));
                Click((Button)themes.Children[2]);
                shell.Write=delegate { throw new IOException("Unavailable"); };
                Click(button("Confirm"));
                Check(shell.DialogOpen && lib.ThemeName=="Lilac","failed save rolls back preferences");
                shell.Write=()=>lib.Save(path);
                Click(button("Confirm"));
                var back=Library.Load(path);
                Check(back.ThemeName=="Mint" && back.Layouts.Single().Shortcut==layout.Shortcut &&
                    back.Preferred(live.Displays)!=null,"saved theme preserves shortcuts and recovery");
                var reopened=new Shell(back,live);
                Check(((Grid)reopened.View.FindName("Frame")).Background.ToString()==frame.Background.ToString(),
                    "reopened window applies the saved background");
                Click(button("Settings"));
                Click((Button)themes.Children[3]);
                shell.HideToTray();
                Check(((Grid)reopened.View.FindName("Frame")).Background.ToString()==frame.Background.ToString(),
                    "hiding cancels theme preview");
            } else Click(button("Cancel"));
            Check(button("AddApp")!=null,"quick launch sidebar has Add app control");
            if(button("AddApp")==null) return;
            Click(button("AddApp"));
            var appName=(TextBox)view.FindName("AppName");
            var appPath=(TextBox)view.FindName("AppPath");
            var list=(Panel)view.FindName("CustomApps");
            appName.Text="Test";
            appPath.Text="missing.exe";
            Click(button("Confirm"));
            Check(shell.DialogOpen && list.Children.Count==0,"missing or relative executable cannot be added");
            Check(!QuickApp.IsExecutable(typeof(Tests).Assembly.Location+" /arg") &&
                !QuickApp.IsExecutable(Path.GetFullPath("build.ps1")),"reject script files and inline arguments");
            appPath.Text=typeof(Tests).Assembly.Location;
            appName.Text="Discord";
            Click(button("Confirm"));
            Check(shell.DialogOpen && list.Children.Count==0,"built-in names cannot be shadowed");
            appName.Text="Editor";
            ((ComboBox)view.FindName("AppMonitor")).SelectedIndex=2;
            ((ComboBox)view.FindName("AppPosition")).SelectedIndex=5;
            Render(shell,"addApp",820,580);
            Click(button("Confirm"));
            Check(!shell.DialogOpen && list.Children.Count==1,"custom app appears in sidebar");
            if(list.Children.Count==0) return;
            var saved=Library.Load(path);
            var app=saved.Apps.Single();
            Check(app.Name=="Editor" && app.Monitor=="side" && app.Position==Position.Left && app.Reuse &&
                app.Command().FileName==typeof(Tests).Assembly.Location && !app.Command().UseShellExecute &&
                app.Command().Arguments=="" && saved.ThemeName=="Mint","per-app options and executable persist");
            Func<int,Button> rowButton=index=>(Button)((Panel)list.Children[0]).Children[index];
            QuickApp requested=null;
            shell.LaunchApp=a=>requested=a;
            Click(rowButton(1));
            Check(requested==lib.Apps[0],"custom button dispatches only its own app");
            Render(shell,"custom",1060,750);
            Click(rowButton(0));
            var monitor=(ComboBox)view.FindName("AppMonitor");
            Check(appName.Text=="Editor" && monitor.SelectedIndex==2,"edit opens with the saved settings");
            appName.Text="Code editor";
            monitor.SelectedIndex=monitor.Items.Count-1;
            Check(!((CheckBox)view.FindName("ReuseApp")).IsEnabled,"launch only skips window handling");
            Render(shell,"editApp",820,580);
            Click(button("Confirm"));
            Check(Library.Load(path).Apps.Single().LaunchOnly && lib.Apps.Single().Name=="Code editor","edit in place");
            Click(rowButton(0));
            Click(button("RemoveApp"));
            Click(button("Cancel"));
            Check(lib.Apps.Count==1,"cancel removal");
            Click(rowButton(0));
            Click(button("RemoveApp"));
            shell.Write=delegate { throw new IOException("Unavailable"); };
            Click(button("Confirm"));
            Check(shell.DialogOpen && lib.Apps.Count==1,"failed write keeps shortcut");
            shell.Write=()=>lib.Save(path);
            Click(button("Confirm"));
            Check(!shell.DialogOpen && Library.Load(path).Apps.Count==0 && File.Exists(app.File) &&
                lib.Layouts.Single()==layout,"remove only the quick launch entry");
            File.WriteAllText(path,"{\"Hotkeys\":false}");
            var legacy=Library.Load(path);
            Check(!legacy.Hotkeys && legacy.ThemeName=="Lilac" && legacy.Apps.Count==0,"legacy files get defaults");
            File.WriteAllText(path,"{\"ThemeName\":\"unknown\",\"Apps\":[null,{}]}");
            Check(Library.Load(path).ThemeName=="Lilac" && Library.Load(path).Apps.Count==0,"unknown preferences fall back safely");
            for(int i=0;i<12;i++) lib.Apps.Add(new QuickApp {Name="Sample "+i,File=app.File});
            shell.Render();
            Render(shell,"manyApps",820,580);
            Check(((ScrollViewer)view.FindName("LaunchScroll")).ScrollableHeight>0 &&
                ((Panel)view.FindName("Layouts")).ActualHeight>40,"long launch list scrolls independently of the saved layouts");
            using(var host=new Host(new Library(),path)) {
                host.UI.LaunchApp(new QuickApp {File="missing.exe",Name="Missing",LaunchOnly=true});
                Check(((TextBlock)host.UI.View.FindName("Status")).Text.Contains("Missing"),"missing executable reports an actionable error");
            }
        }
    }
}
