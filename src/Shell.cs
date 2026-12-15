using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Deskmark
{
    sealed partial class Shell
    {
        public readonly ShortcutManager Shortcuts;
        public Action Write=delegate {}, LibraryChanged=delegate {};
        public Window View { get; private set; }
        public Action<Layout,List<Slot>> Restore=delegate {};
        public Action<Slot,Layer> Place=delegate {};
        public Action<MediaApp> Launch=delegate {};
        public Action Save=delegate {}, UndoLast=delegate {}, Refresh=delegate {};
        public Action<bool> SetStartup=delegate {};
        public Func<bool> StartsAtLogin=()=>false;
        public bool DialogOpen { get { return Get<Border>("Shade").Visibility==Visibility.Visible; } }
        public void HideToTray()
        {
            if(DialogOpen) Dismiss();
            View.Hide();
        }
        readonly Library library;
        Layout live, saved;
        Display scope;
        readonly HashSet<Slot> excluded=new HashSet<Slot>();
        Func<string,string> accept;
        Layout Showing { get { return saved??live; } }
        List<Slot> Visible { get { return Showing.Windows.Where(s=>scope==null || scope.Key==s.Device).ToList(); } }
        List<Slot> Chosen { get { return Visible.Where(s=>!excluded.Contains(s)).ToList(); } }

        T Get<T>(string name) where T:FrameworkElement { return (T)View.FindName(name); }
        Button Btn(string name) { return Get<Button>(name); }
        CheckBox Check(string name) { return Get<CheckBox>(name); }
        TextBlock Label(string name) { return Get<TextBlock>(name); }
        static void Show(UIElement element,bool yes) { element.Visibility=yes ? Visibility.Visible : Visibility.Collapsed; }
        static string Quantity(int n,string unit) { return n+" "+unit+(n==1?"":"s"); }
        static string Info(Layout l) { return Quantity(l.Displays.Count,"monitor")+"   ·   "+Quantity(l.Windows.Count,"window"); }

        public Shell(Library library,Layout current)
        {
            this.library=library;
            Shortcuts=new ShortcutManager(library);
            Shortcuts.Write=()=>Write();
            live=current;
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))
                View=(Window)XamlReader.Load(stream);
            ApplyTheme(Theme.Find(library.ThemeName,library.DarkMode));
            WireThemes();
            Btn("Close").Click+=delegate { View.Close(); };
            Btn("Minimize").Click+=delegate { View.WindowState=WindowState.Minimized; };
            Btn("Maximize").Click+=delegate {
                View.WindowState=View.WindowState==WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            };
            View.StateChanged+=delegate {
                bool maximized=View.WindowState==WindowState.Maximized;
                Get<Grid>("Frame").Margin=new Thickness(maximized?7:0);
                Btn("Maximize").Content=maximized?"\uE923":"\uE922";
            };
            Btn("Primary").Click+=delegate { Act(); };
            Btn("Current").Click+=delegate { Open(null); Refresh(); };
            Btn("More").Click+=delegate { Manage(); };
            Btn("Refresh").Click+=delegate { Refresh(); };
            Btn("Undo").Click+=delegate { UndoLast(); };
            Btn("Cancel").Click+=delegate { Dismiss(); };
            Btn("Confirm").Click+=delegate { Confirm(); };
            Btn("Settings").Click+=delegate { Settings(); };
            WireShortcuts();
            WireApps();
            WireGaming();
            Btn("LaunchOptions").Click+=delegate { LaunchSettings(); };
            Btn("Destination").Click+=delegate { LaunchSettings(); };
            Btn("YouTube").Click+=delegate { Launch(MediaApp.YouTube); };
            Btn("Discord").Click+=delegate { Launch(MediaApp.Discord); };
            Get<ComboBox>("TargetMonitor").SelectionChanged+=delegate { DrawPair(); };
            Get<ComboBox>("PairStyle").SelectionChanged+=delegate { DrawPair(); };
            Check("Auto").Click+=delegate {
                library.Auto=Check("Auto").IsChecked==true;
                Persist(library.Auto?"Auto-restore enabled.":"Auto-restore paused.");
            };
            Check("All").Click+=delegate {
                bool take=Check("All").IsChecked==true;
                foreach(var w in Visible) { if(take) excluded.Remove(w); else excluded.Add(w); }
                Rows();
            };
            Get<Canvas>("Map").SizeChanged+=delegate { DrawMap(); };
            Get<Grid>("Frame").SizeChanged+=(sender,e)=>{
                Get<ScrollViewer>("LaunchScroll").MaxHeight=Math.Max(110,Math.Round(e.NewSize.Height*.6-240));
                if((e.PreviousSize.Height<705)!=(e.NewSize.Height<705)) Monitors();
            };
            View.PreviewKeyDown+=delegate(object sender,KeyEventArgs e) {
                if(DialogOpen) {
                    if(new [] {"ShortcutKey","TargetMonitor","LayerChoice","PairStyle","RunningApps","AppMonitor","AppPosition","ManualLayout","GameRunning","GameLayout"}
                        .Any(n=>Get<ComboBox>(n).IsDropDownOpen)) return;
                    if(HandleShortcutKey(e)) { e.Handled=true; return; }
                    if((e.Key==Key.Enter || e.Key==Key.Space) && Keyboard.FocusedElement is Button &&
                        Keyboard.FocusedElement!=Btn("Recorder")) return;
                    if(e.Key==Key.Escape) Dismiss();
                    else if(e.Key==Key.Enter) Confirm();
                    else return;
                } else if(e.Key==Key.F5) Refresh();
                else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.Z) UndoLast();
                else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.S) { if(saved!=null) { Open(null); Refresh(); } Act(); }
                else return;
                e.Handled=true;
            };
            CanUndo(false);
            Open(null);
        }

        public void CanUndo(bool enabled) { Show(Btn("Undo"),enabled); }

        public void Status(string text,bool warning=false)
        {
            Label("Status").Text=text;
            Label("Status").ToolTip=text;
            Get<System.Windows.Shapes.Ellipse>("Light").Fill=Ink(warning?"#D79027":"#18A47B");
        }

        public void SetLive(Layout current)
        {
            if(saved==null) {
                var skip=excluded.ToList();
                excluded.Clear();
                foreach(var w in current.Windows.Where(w=>skip.Any(s=>Planner.SameWindow(s,w)))) excluded.Add(w);
                if(scope!=null) {
                    var old=scope;
                    scope=current.Displays.FirstOrDefault(d=>d.Id==old.Id && (!string.IsNullOrEmpty(d.Id) || d.Key==old.Key));
                }
            }
            live=current;
            Render();
        }

        public void Open(Layout selected)
        {
            saved=selected;
            scope=null;
            excluded.Clear();
            Get<ScrollViewer>("WindowScroll").ScrollToTop();
            Render();
            Status(saved==null ? "Windows are listed front to back on each monitor. Use the arrows to change the order." :
                "Use the arrows to edit the saved order, then restore the layout.");
        }

        public void Render()
        {
            var l=Showing;
            Sidebar();
            Label("Heading").Text=saved==null ? "Current desktop" : l.Name;
            Label("Heading").ToolTip=Label("Heading").Text;
            Label("Subtitle").Text=Info(l)+(saved==null ? "" : "   ·   Saved "+new DateTime(l.Saved,DateTimeKind.Utc).ToLocalTime().ToString("MMM d, h:mm tt"));
            Show(Btn("More"),saved!=null);
            Show(Btn("EditShortcut"),saved!=null);
            Show(Btn("Refresh"),saved==null);
            Label("ActionIcon").Text=saved==null?"\uE74E":"\uE777";
            Monitors();
            Rows();
        }

        void Scope(Display d)
        {
            scope=d==scope?null:d;
            Get<ScrollViewer>("WindowScroll").ScrollToTop();
            Monitors();
            Rows();
            Status(scope==null ? "All monitors selected." : "Only windows on "+scope.Label+" are selected.");
        }

        void Selection()
        {
            int n=Chosen.Count, total=Visible.Count;
            Check("All").IsEnabled=total>0;
            Check("All").IsChecked=n==0 ? (bool?)false : (n==total ? (bool?)true : null);
            Label("Selected").Text=n+" of "+total+" selected";
            Label("ListTitle").Text=scope==null?"Windows":"Windows on "+scope.Label;
            Btn("Primary").IsEnabled=n!=0;
            Label("ActionLabel").Text=saved==null?"Save layout":(n==saved.Windows.Count?"Restore layout":"Restore selected");
            DrawMap();
        }

        void Act()
        {
            var selection=Chosen;
            if(selection.Count==0) return;
            if(saved!=null) { Restore(saved,selection); return; }
            var snap=live.Select(selection);
            Prompt("Save layout",Info(snap)+". Give this setup a name so you can switch back to it.", "Save layout","Layout "+(library.Layouts.Count+1),name=>{
                var error=library.NameProblem(name,null);
                if(error!=null) return error;
                var created=library.Create(name,live,selection);
                Open(created);
                Persist("Saved “"+created.Name+"”."+(library.Auto?" It will restore after wake or reconnect.":""));
                return null;
            });
        }

        void Persist(string message)
        {
            Status(message);
            Save();
            Sidebar();
        }

        void Manage()
        {
            if(saved==null) return;
            var menu=new ContextMenu { PlacementTarget=Btn("More"), Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom };
            foreach(var key in new [] {"Card","Line","Body","SelectedFill"}) menu.Resources[key]=View.Resources[key];
            menu.Style=(Style)View.Resources["LayoutMenu"];
            menu.Resources[typeof(MenuItem)]=View.Resources["LayoutCommand"];
            var rename=new MenuItem { Header="Rename layout" };
            var shortcut=new MenuItem { Header="Edit shortcut…" };
            shortcut.Click+=delegate { EditShortcut(saved); };
            rename.Click+=delegate {
                Prompt("Rename layout","Choose a new name for this setup.","Rename",saved.Name,name=>{
                    var error=library.NameProblem(name,saved);
                    if(error!=null) return error;
                    saved.Name=name.Trim(); Render(); Persist("Layout renamed.");
                    return null;
                });
            };
            var update=new MenuItem { Header="Update from current desktop…" };
            update.Click+=delegate {
                Refresh();
                var map=Planner.Map(saved.Displays,live.Displays);
                var windows=live.Windows.Where(w=>map.Values.Any(d=>d.Key==w.Device)).ToList();
                if(map.Count<saved.Displays.Count || windows.Count==0) {
                    Status("Connect the saved monitors and open your windows before updating.",true);
                    return;
                }
                Prompt("Update layout","Replace “"+saved.Name+"” with all "+Quantity(windows.Count,"open window")+
                    " on its saved monitors? This will replace any custom window selection.","Update",null,name=>{
                        library.Update(saved,live,windows);
                        Open(saved); Persist("Updated “"+saved.Name+"”.");
                        return null;
                    });
            };
            var remove=new MenuItem { Header="Delete layout",Foreground=Ink(currentTheme.Error),Margin=new Thickness(0,3,0,0) };
            remove.Click+=delegate {
                Prompt("Delete layout","Delete “"+saved.Name+"”? Your open windows will stay where they are.","Delete",null,name=>{
                    library.Forget(saved); Open(null); Persist("Layout deleted.");
                    return null;
                });
            };
            menu.Items.Add(shortcut); menu.Items.Add(rename); menu.Items.Add(update); menu.Items.Add(remove);
            menu.IsOpen=true;
        }

        void Settings()
        {
            Check("DarkMode").IsChecked=currentTheme.Dark;
            ThemeChoices();
            Check("Reopen").IsChecked=library.Reopen;
            Check("Hotkeys").IsChecked=library.Hotkeys;
            Check("Startup").IsChecked=StartsAtLogin();
            Prompt("Settings","Choose a theme to preview it across Deskmark.",
                "Done",null,name=>{
                    bool startup=Check("Startup").IsChecked==true;
                    bool originalStartup=StartsAtLogin(), reopen=library.Reopen, hotkeys=library.Hotkeys;
                    var originalTheme=library.ThemeName;
                    bool originalMode=library.DarkMode;
                    try {
                        if(startup!=originalStartup) SetStartup(startup);
                        library.Reopen=Check("Reopen").IsChecked==true;
                        library.Hotkeys=Check("Hotkeys").IsChecked==true;
                        library.ThemeName=currentTheme.Name;
                        library.DarkMode=currentTheme.Dark;
                        Write();
                    } catch(Exception ex) {
                        library.ThemeName=originalTheme;
                        library.DarkMode=originalMode;
                        library.Reopen=reopen;
                        library.Hotkeys=hotkeys;
                        if(startup!=originalStartup) {
                            try { SetStartup(originalStartup); }
                            catch(Exception) { return "Could not save settings. Check the sign-in startup setting."; }
                        }
                        return "Could not save settings. "+ex.Message;
                    }
                    LibraryChanged();
                    Sidebar();
                    Status("Preferences saved.");
                    return null;
                },true);
        }

        void Prompt(string title,string detail,string action,string initial,Func<string,string> onAccept,bool settings=false)
        {
            accept=onAccept;
            Get<ScrollViewer>("DialogScroll").ScrollToTop();
            Label("Prompt").Text=title;
            Label("Detail").Text=detail;
            Label("Problem").Text="";
            Btn("Confirm").Content=action;
            Btn("Confirm").IsEnabled=true;
            Show(Get<StackPanel>("ShortcutPanel"),false);
            Show(Get<StackPanel>("AppEditor"),false);
            Show(Get<StackPanel>("GamePanel"),false);
            Show(Get<StackPanel>("GameEditor"),false);
            Show(Get<StackPanel>("DeckPanel"),false);
            Show(Btn("RemoveGame"),false);
            Show(Btn("Cancel"),true);
            Show(Btn("RemoveApp"),false);
            if(action=="Delete" || action=="Remove") {
                Btn("Confirm").Background=Ink("#B22640");
                Btn("Confirm").Foreground=Brushes.White;
            } else {
                Btn("Confirm").ClearValue(Control.BackgroundProperty);
                Btn("Confirm").ClearValue(Control.ForegroundProperty);
            }
            Show(Get<Border>("Input"),initial!=null);
            Show(Get<StackPanel>("Placement"),false);
            Show(Get<StackPanel>("Preferences"),settings);
            Show(Get<Border>("Shade"),true);
            Get<Grid>("Page").IsEnabled=false;
            var input=Get<TextBox>("NameBox");
            input.Text=initial??"";
            if(initial!=null) { input.Focus(); input.SelectAll(); }
            else Btn("Cancel").Focus();
        }

        void Dismiss()
        {
            steamRequest++;
            Show(Get<Border>("Shade"),false);
            Get<Grid>("Page").IsEnabled=true;
            var committed=Theme.Find(library.ThemeName,library.DarkMode);
            if(currentTheme!=committed) { ApplyTheme(committed); Render(); }
            accept=null;
            editingApp=null;
            editingShortcut=null;
            Btn("Primary").Focus();
        }

        void Confirm()
        {
            if(accept==null || !Btn("Confirm").IsEnabled) return;
            string error=accept(Get<TextBox>("NameBox").Text);
            if(error!=null) {
                Label("Problem").Text=error;
                Get<ScrollViewer>("DialogScroll").ScrollToEnd();
            }
            else Dismiss();
        }
    }
}
