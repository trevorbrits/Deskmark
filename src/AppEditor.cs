using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Deskmark
{
    sealed partial class Shell
    {
        public Action<QuickApp> LaunchApp=delegate {};
        QuickApp editingApp;
        readonly Dictionary<string,ImageSource> appIcons=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);

        FrameworkElement AppIcon(QuickApp app)
        {
            ImageSource source;
            if(!appIcons.TryGetValue(app.File,out source)) {
                try {
                    if(QuickApp.IsExecutable(app.File)) {
                        using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(app.File)) {
                            if(icon!=null) {
                                source=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                                source.Freeze();
                            }
                        }
                    }
                } catch(Exception) { } // An unavailable icon must not hide the edit button.
                appIcons[app.File]=source;
            }
            if(source!=null) return new Image {Source=source,Width=21,Height=21};
            var text=Text(app.Name.Substring(0,1).ToUpperInvariant(),12,currentTheme.Deep,true);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            return new Border {Width=21, Height=21,Background=Ink(currentTheme.Selected),CornerRadius=new CornerRadius(5),Child=text};
        }

        void AppButtons()
        {
            var panel=Get<StackPanel>("CustomApps");
            panel.Children.Clear();
            foreach(var app in library.Apps) {
                var row=new DockPanel();
                var edit=WindowTool("\uE712","Edit "+app.Name,()=>EditApp(app));
                edit.Margin=new Thickness(0,0,2,0);
                AddDocked(row,edit,Dock.Right,32);
                var body=new DockPanel();
                var icon=AppIcon(app);
                icon.Margin=new Thickness(0,0,10,0);
                body.Children.Add(icon);
                body.Children.Add(Text(app.Name,14,currentTheme.Body,true));
                var open=Option(false,body);
                open.Padding=new Thickness(11,6,0,6);
                var display=Media.Destination(live.Displays,app.Monitor);
                string placement=app.LaunchOnly?"Open without moving":display==null?"Monitor disconnected":
                    display.Label+"   ·   "+PositionNames[(int)app.Position];
                open.ToolTip=app.Name+"   ·   "+placement+"\n"+app.File;
                AutomationProperties.SetName(open,"Open "+app.Name);
                open.Click+=delegate { LaunchApp(app); };
                row.Children.Add(open);
                panel.Children.Add(row);
            }
        }

        void WireApps()
        {
            Get<TextBox>("AppName").TextChanged+=delegate { Label("Problem").Text=""; };
            Get<TextBox>("AppPath").TextChanged+=delegate { Label("Problem").Text=""; };
            Btn("AddApp").Click+=delegate { EditApp(null); };
            Btn("RemoveApp").Click+=delegate {
                var app=editingApp;
                if(app==null) return;
                Prompt("Remove from Quick launch","Remove “"+app.Name+"” from Deskmark? The application will stay installed.",
                    "Remove",null,unused=>ChangeApp(app,null));
            };
            Btn("BrowseApp").Click+=delegate {
                var picker=new OpenFileDialog { Title="Choose an application",Filter="Applications (*.exe, *.lnk)|*.exe;*.lnk",
                    CheckFileExists=true,DereferenceLinks=true,Multiselect=false };
                try {
                    if(picker.ShowDialog(View)==true) {
                        Get<ComboBox>("RunningApps").SelectedIndex=0;
                        FillApp(picker.FileName,null);
                    }
                } catch(Exception ex) { Label("Problem").Text=ex.Message; }
            };
            Get<ComboBox>("AppMonitor").SelectionChanged+=delegate {
                var box=Get<ComboBox>("AppMonitor");
                bool place=box.SelectedIndex>=0 && box.SelectedIndex<box.Items.Count-1;
                Get<ComboBox>("AppPosition").IsEnabled=place;
                Check("ReuseApp").IsEnabled=place;
            };
        }

        void FillApp(string file,string friendly)
        {
            var path=Get<TextBox>("AppPath");
            var name=Get<TextBox>("AppName");
            if(string.IsNullOrWhiteSpace(name.Text) || (editingApp==null && path.Text!=file))
                name.Text=friendly??Path.GetFileNameWithoutExtension(file);
            path.Text=file;
            path.CaretIndex=path.Text.Length;
            Label("Problem").Text="";
        }

        void EditApp(QuickApp existing)
        {
            editingApp=existing;
            var app=existing??new QuickApp();
            var path=Get<TextBox>("AppPath");
            var name=Get<TextBox>("AppName");
            var monitor=Get<ComboBox>("AppMonitor");
            var position=Get<ComboBox>("AppPosition");
            var ids=new List<string> {""};
            var labels=new List<string> {"Leftmost monitor"};
            foreach(var d in live.Displays) { ids.Add(Planner.Identity(d)); labels.Add(MonitorText(d)); }
            if(!ids.Contains(app.Monitor)) { ids.Add(app.Monitor); labels.Add("Saved monitor (disconnected)"); }
            labels.Add("Open without moving");
            Prompt(existing==null?"Add to Quick launch":"Edit application",
                "Choose a running app or browse for its program file.",existing==null?"Add app":"Save changes",null,unused=>{
                    string file=path.Text.Trim().Trim('"'), title=name.Text.Trim();
                    if(!QuickApp.IsExecutable(file)) return "Choose an existing .exe file on this PC.";
                    if(title=="") title=Path.GetFileNameWithoutExtension(file);
                    if(title.Length>40) return "Use a display name of 40 characters or less.";
                    if(new [] {"YouTube","Discord"}.Concat(library.Apps.Where(a=>a!=existing).Select(a=>a.Name))
                        .Contains(title,StringComparer.OrdinalIgnoreCase)) return "Choose a different name. This one is already in Quick launch.";
                    if(monitor.SelectedIndex<0 || position.SelectedIndex<0) return "Choose a monitor and position.";
                    bool only=monitor.SelectedIndex==ids.Count;
                    return ChangeApp(existing,new QuickApp {Name=title,File=Path.GetFullPath(file),LaunchOnly=only,
                        Id=existing==null?Guid.NewGuid().ToString("N"):existing.Id,
                        Monitor=only?"":ids[monitor.SelectedIndex],Position=(Position)position.SelectedIndex,
                        Reuse=Check("ReuseApp").IsChecked==true});
                });
            path.Text=app.File??"";
            path.CaretIndex=path.Text.Length;
            name.Text=app.Name??"";
            monitor.ItemsSource=labels;
            monitor.SelectedIndex=app.LaunchOnly?ids.Count:ids.IndexOf(app.Monitor);
            position.ItemsSource=PositionNames;
            position.SelectedIndex=(int)app.Position;
            Check("ReuseApp").IsChecked=app.Reuse;
            RunningChoices(Get<ComboBox>("RunningApps"),FillApp);
            Show(Get<StackPanel>("AppEditor"),true);
            Show(Btn("RemoveApp"),existing!=null);
            if(existing==null) Get<ComboBox>("RunningApps").Focus();
            else name.Focus();
        }

        void RunningChoices(ComboBox running,Action<string,string> fill)
        {
            running.Items.Clear();
            running.Items.Add("Choose an open app…");
            running.SelectedIndex=0;
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var w in live.Windows.GroupBy(w=>w.Pid).Select(g=>g.First()).OrderBy(w=>w.App)) {
                var file=QuickApp.ImagePath(w);
                if(!QuickApp.IsExecutable(file) || !paths.Add(file)) continue;
                string label=Path.GetFileNameWithoutExtension(file);
                var item=new ComboBoxItem { Content=label,ToolTip=file };
                item.Selected+=delegate { fill(file,label); };
                running.Items.Add(item);
            }
        }

        string ChangeApp(QuickApp existing,QuickApp replacement)
        {
            var apps=library.Apps;
            var updated=apps.ToList();
            if(existing==null) updated.Add(replacement);
            else if(replacement==null) updated.Remove(existing);
            else updated[updated.IndexOf(existing)]=replacement;
            library.Apps=updated;
            try { Write(); }
            catch(Exception ex) {
                library.Apps=apps;
                return "Could not save Quick launch. "+ex.Message;
            }
            if(existing!=null) appIcons.Remove(existing.File);
            LibraryChanged();
            AppButtons();
            if(existing==null) Get<ScrollViewer>("LaunchScroll").ScrollToEnd();
            Status(replacement==null?"Removed "+existing.Name+" from Quick launch.":replacement.Name+" saved in Quick launch.");
            return null;
        }
    }
}
