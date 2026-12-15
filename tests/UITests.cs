using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Deskmark
{
    static partial class Tests
    {
        // Offscreen WPF controls don't have a running layout dispatcher between clicks.
        static void InvalidateTree(DependencyObject obj)
        {
            var element=obj as UIElement;
            if(element!=null) { element.InvalidateMeasure(); element.InvalidateArrange(); }
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++) InvalidateTree(VisualTreeHelper.GetChild(obj,i));
        }

        static void Render(Shell shell,string file,int width,int height)
        {
            var control=(FrameworkElement)shell.View.Content;
            var size=new Size(width,height);
            InvalidateTree(control);
            control.Measure(size);
            control.Arrange(new Rect(size));
            control.UpdateLayout();
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(control);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var f=File.Create("build/"+file+".png")) png.Save(f);
        }

        static Layout Example()
        {
            var l=new Layout();
            l.Displays.Add(Screen("DISPLAY1","big",0,0,2560,1380));
            l.Displays.Add(Screen("DISPLAY2","side",-1440,-641,1440,2500));
            l.Displays.Add(Screen("DISPLAY3","bar",0,1563,2560,672));
            l.Displays[0].Bounds.H=1440;
            l.Displays[1].Bounds.H=2560;
            l.Displays[2].Bounds.H=720;
            var windows=new [] {
                new Slot {App="Code",Title="Workspace — Visual Studio Code",Rect=new Box(0,0,1500,1380), Device="DISPLAY1"},
                new Slot {App="msedge",Title="Project notes — Microsoft Edge",Rect=new Box(1500,0,1060,1380), Device="DISPLAY1"},
                new Slot {App="Discord",Title="Friends — Discord",Rect=new Box(-1384,181,1356,1650), Device="DISPLAY2"},
                new Slot {App="chrome",Title="YouTube",Rect=new Box(-1412,-613,1356,1650), Device="DISPLAY2"},
                new Slot {App="Spotify",Title="Focus playlist",Rect=new Box(0,1563,1140,672), Device="DISPLAY3"},
                new Slot {App="explorer",Title="Project files",Rect=new Box(1140,1563,1420,672), Device="DISPLAY3"}
            };
            l.Windows.AddRange(windows);
            for(int i=0;i<windows.Length;i++) { windows[i].Handle=-1-i; windows[i].Class="example"; }
            return l;
        }

        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static Button ControlInRow(Panel rows,int row,int column)
        {
            var box=(CheckBox)rows.Children[row];
            var stack=(StackPanel)((DockPanel)box.Content).Children[0];
            return (Button)stack.Children[column];
        }
        static partial void RunUI(bool desktop)
        {
            var lib=new Library();
            var current=Example();
            string fileName=Path.GetFullPath("build/save-test.json");
            if(File.Exists(fileName)) File.Delete(fileName);
            using(var host=new Host(lib,fileName)) {
                Check(host.UI!=null && host.UI.View!=null,"host owns the main window");
                if(host.UI!=null) {
                    host.UI.Save();
                    Check(File.Exists(Path.GetFullPath("build/save-test.json")),"host persists changes");
                }
            }
            var shell=new Shell(lib,current);
            Check(shell.View!=null,"main window available");
            if(shell.View==null) return;
            var view=shell.View;
            Func<string,Button> button=name=>(Button)view.FindName(name);
            Func<string,Panel> panel=name=>(Panel)view.FindName(name);
            var primary=button("Primary");
            Render(shell,"current",1060,750);
            Check(panel("MonitorList").Children.Count==4 && panel("Rows").Children.Count==6,"monitor controls and window list");
            Check(button("YouTube")!=null && button("Discord")!=null,"one-click launchers");
            if(button("YouTube")!=null) {
                var presses=new List<MediaApp>();
                shell.Launch=app=>presses.Add(app);
                Click(button("YouTube")); Click(button("Discord"));
                Check(presses.SequenceEqual(new [] {MediaApp.YouTube,MediaApp.Discord}),"quick launch buttons send the right commands");
                Click(button("LaunchOptions"));
                Render(shell,"launch",920,650);
                var style=(ComboBox)view.FindName("PairStyle");
                Check(style.SelectedIndex==0,"overlapping by default");
                style.SelectedIndex=1;
                Click(button("Confirm"));
                Check(lib.PairStyle==PairStyle.Stacked,"layout style selection saved");
                Click(button("LaunchOptions")); style.SelectedIndex=0; Click(button("Confirm"));
            }
            Click((Button)panel("MonitorList").Children[2]);
            Check(panel("Rows").Children.Count==2,"scope to one monitor");
            Click(primary);
            Render(shell,"save",960,690);
            var nameBox=(TextBox)view.FindName("NameBox");
            nameBox.Text="  Studio  ";
            Click(button("Confirm"));
            var chosen=lib.Preferred(current.Displays);
            Check(chosen!=null && chosen.Windows.Count==2 && chosen.Displays[0].Key=="DISPLAY2" && chosen.Name=="Studio",
                "save dialog scopes to the portrait monitor");
            int restored=0;
            shell.Restore=(layout,windows)=> { if(layout==chosen) restored=windows.Count; };
            Click(primary);
            Check(restored==2,"saved layout requests restore");
            Click(ControlInRow(panel("Rows"),1,0));
            Check(chosen.Windows.First().Title=="YouTube" && restored==2 && current.Windows[2].App=="Discord",
                "saved layout front button reorders only the saved slots");
            Click(ControlInRow(panel("Rows"),0,1));
            Check(chosen.Windows.First().App=="Discord","saved window back button");
            Click(ControlInRow(panel("Rows"),0,2));
            Render(shell,"move",900,640);
            Check(shell.DialogOpen,"window controls expose placement choices");
            ((ComboBox)view.FindName("PairStyle")).SelectedIndex=3;
            Click(button("Confirm"));
            Check(chosen.Windows[0].Rect.H==1250 && current.Windows[2].Rect.H==1650,"edit saved position without mutating live data");
            Click(button("Current"));
            Click(primary);
            nameBox.Text="Deep work";
            Click(button("Confirm"));
            Click(button("Current"));
            Click(primary);
            nameBox.Text="Evening";
            Click(button("Confirm"));
            Render(shell,"saved",1060,750);
            var videoRow=(DockPanel)((CheckBox)panel("Rows").Children[3]).Content;
            var appLabel=(TextBlock)((DockPanel)videoRow.Children[3]).Children[1];
            Check(appLabel.Text=="YouTube","distinguish saved YouTube windows from ordinary Chrome windows");
            Check(lib.Layouts.Count==3 && lib.Layouts[1].Windows.Count==6,"current desktop resets scope");
            Click(button("Settings"));
            Render(shell,"settings",850,600);
            Click(button("Cancel"));
            Click(button("Current"));
            Render(shell,"compact",850,600);
            Check(panel("MonitorList").ActualHeight<170,"fit all three monitors even at minimum height");
            var rows=panel("Rows");
            var row=(CheckBox)rows.Children[0];
            Slot sent=null; Layer order=Layer.Keep;
            shell.Place=(slot,layer)=>{ sent=slot; order=layer; };
            Click(ControlInRow(rows,0,1));
            Check(sent!=null && sent.App=="Code" && order==Layer.Back && row.IsChecked==true,"live order button leaves selection alone");
            Click(ControlInRow(rows,0,2));
            ((ComboBox)view.FindName("TargetMonitor")).SelectedIndex=1;
            ((ComboBox)view.FindName("PairStyle")).SelectedIndex=2;
            Click(button("Confirm"));
            Check(order==Layer.Front && sent.Device=="DISPLAY2" && sent.Rect.Y==181,"send an open window to the lower overlapping position");
            row.IsChecked=false;
            Click(primary);
            nameBox.Text="One less";
            Click(button("Confirm"));
            Check(lib.Layouts.Last().Windows.Count==5,"unchecking a row excludes the window");
            var empty=new Shell(new Library(),new Layout {Displays=current.Displays});
            Check(!((Button)empty.View.FindName("Primary")).IsEnabled,"cannot save empty desktop");
            Render(empty,"empty",960,680);
        }
    }
}
