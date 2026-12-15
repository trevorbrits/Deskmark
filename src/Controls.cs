using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;

namespace Deskmark
{
    sealed partial class Shell
    {
        static readonly string[] PairNames={"Overlap","Stacked","Side by side","Maximized","Centered"};
        static readonly string[] PositionNames={"Keep relative size and position","Upper overlap","Lower overlap",
            "Top half","Bottom half","Left half","Right half","Center","Maximize"};
        static readonly string[] LayerNames={"Keep order","Bring to front","Send to back"};
        List<Display> destinations;

        Button WindowTool(string symbol,string description,Action action)
        {
            var label=new TextBlock { Text=symbol, FontSize=14, FontFamily=new FontFamily("Segoe MDL2 Assets"),
                Foreground=Ink(currentTheme.Muted),FontWeight=FontWeights.Normal };
            var button=new Button { Style=(Style)View.Resources["Plain"],Content=label,Width=32,Height=30,
                ToolTip=description,Padding=new Thickness(0) };
            AutomationProperties.SetName(button,description);
            button.Click+=(s,e)=>{ e.Handled=true; action(); };
            return button;
        }

        void ChangeLayer(Slot w,Layer layer)
        {
            var target=w.Copy();
            if(target.State==Mode.Minimized && layer==Layer.Front)
                target.State=target.RestoreMax?Mode.Maximized:Mode.Normal;
            ChangeWindow(w,target,layer);
        }

        void ChangeWindow(Slot w,Slot target,Layer layer)
        {
            if(saved==null) {
                Place(target,layer);
                return;
            }
            int index=saved.Windows.IndexOf(w);
            if(index<0) return;
            saved.Windows[index]=target;
            if(excluded.Remove(w)) excluded.Add(target);
            Media.Reorder(saved,target,layer);
            saved.Displays=DestinationsForEdit().Where(d=>saved.Windows.Any(s=>s.Device==d.Key)).ToList();
            if(scope!=null && scope.Key!=target.Device) scope=null;
            saved.Saved=DateTime.UtcNow.Ticks;
            Render();
            Persist("Updated “"+saved.Name+"”. Restore the layout to apply the changes.");
        }

        List<Display> DestinationsForEdit()
        {
            var list=Showing.Displays.ToList();
            foreach(var d in live.Displays)
                if(!list.Any(old=>old.Key==d.Key || Planner.Identity(old)==Planner.Identity(d))) list.Add(d);
            return list;
        }

        static string MonitorText(Display d)
        {
            return d.Label+"    ·    "+d.Bounds.W+" × "+d.Bounds.H+(d.Primary?"    ·    Primary":"");
        }

        void MoveDialog(Slot w)
        {
            destinations=DestinationsForEdit();
            var from=Showing.Displays.First(d=>d.Key==w.Device);
            var monitor=Get<ComboBox>("TargetMonitor");
            var position=Get<ComboBox>("PairStyle");
            var order=Get<ComboBox>("LayerChoice");
            Prompt("Move "+Name(w),saved==null ? "Choose where to put this window." :
                "Edit this window in “"+saved.Name+"”. Restore the layout to move it.",saved==null?"Move window":"Save changes",null,name=>{
                if(monitor.SelectedIndex<0 || position.SelectedIndex<0 || order.SelectedIndex<0) return "Choose a monitor, position and order.";
                var target=Media.PositionAt(w,from,destinations[monitor.SelectedIndex],(Position)position.SelectedIndex);
                ChangeWindow(w,target,(Layer)order.SelectedIndex);
                return null;
            });
            Show(Get<Grid>("PairPreview"),false);
            Show(Get<StackPanel>("LayerOptions"),true);
            monitor.ItemsSource=destinations.Select(MonitorText).ToArray();
            monitor.SelectedIndex=destinations.IndexOf(from);
            Label("PositionTitle").Text="Position";
            position.ItemsSource=PositionNames;
            position.SelectedIndex=0;
            order.ItemsSource=LayerNames;
            order.SelectedIndex=1;
            Show(Get<StackPanel>("Placement"),true);
        }

        void LaunchSettings()
        {
            destinations=live.Displays.ToList();
            var monitor=Get<ComboBox>("TargetMonitor");
            var position=Get<ComboBox>("PairStyle");
            Prompt("Quick launch","Choose where the YouTube and Discord buttons open their windows.","Save",null,name=>{
                if(monitor.SelectedIndex<0 || position.SelectedIndex<0) return "Choose a monitor and arrangement.";
                library.LaunchDisplay=monitor.SelectedIndex==0?"":Planner.Identity(destinations[monitor.SelectedIndex-1]);
                library.PairStyle=(PairStyle)position.SelectedIndex;
                Persist("Quick launch updated. Click YouTube or Discord to place its window.");
                return null;
            });
            Show(Get<StackPanel>("LayerOptions"),false);
            Show(Get<Grid>("PairPreview"),true);
            var left=Media.Destination(destinations,"");
            var options=new List<string> {"Leftmost monitor"+(left==null?"":"    ·    "+left.Label)};
            options.AddRange(destinations.Select(MonitorText));
            monitor.ItemsSource=options;
            monitor.SelectedIndex=string.IsNullOrEmpty(library.LaunchDisplay)?0:
                destinations.FindIndex(d=>Planner.Identity(d)==library.LaunchDisplay)+1;
            Label("PositionTitle").Text="Arrangement";
            position.ItemsSource=PairNames;
            position.SelectedIndex=(int)library.PairStyle;
            Show(Get<StackPanel>("Placement"),true);
            DrawPair();
        }

        void DrawPair()
        {
            if(destinations==null || Get<StackPanel>("Placement").Visibility!=Visibility.Visible ||
                Get<Grid>("PairPreview").Visibility!=Visibility.Visible) return;
            int index=Get<ComboBox>("TargetMonitor").SelectedIndex;
            int choice=Get<ComboBox>("PairStyle").SelectedIndex;
            if(index<0 || index>destinations.Count || choice<0 || choice>=PairNames.Length) return;
            var d=index==0?Media.Destination(destinations,""):destinations[index-1];
            if(d==null) return;
            var style=(PairStyle)choice;
            var canvas=Get<Canvas>("PairCanvas");
            canvas.Children.Clear();
            Label("PairHeading").Text=PairNames[choice];
            Label("PairDescription").Text=new [] {
                "The last app you click comes to the front. Both stay partly visible.",
                "YouTube on top, Discord below.",
                "YouTube on the left, Discord on the right.",
                "Each app fills the monitor when opened.",
                "Both windows share the same centered position."
            }[choice];
            var b=d.Work;
            double scale=Math.Min(116.0/b.W,102.0/b.H);
            double x=(122-b.W*scale)/2,y=(108-b.H*scale)/2;
            Put(canvas,new Border {Width=b.W*scale+4,Height=b.H*scale+4,Background=Ink(currentTheme.Card),
                BorderThickness=new Thickness(1),BorderBrush=Ink(currentTheme.Muted),CornerRadius=new CornerRadius(4)},x-2,y-2);
            foreach(var app in new [] {MediaApp.YouTube,MediaApp.Discord}) {
                var r=style==PairStyle.Maximized?d.Work:Media.Quick(d,app,style).Rect;
                bool video=app==MediaApp.YouTube;
                var label=Text(video?"Y":"D",11,"#FFFFFF",true);
                label.HorizontalAlignment=HorizontalAlignment.Center;
                label.VerticalAlignment=video?VerticalAlignment.Top:VerticalAlignment.Bottom;
                label.Margin=new Thickness(0,3,0,3);
                Put(canvas,new Border {Width=Math.Max(1,r.W*scale-1),Height=Math.Max(1,r.H*scale-1),
                    Background=Ink(video?"#ED525A":"#6765DC"),CornerRadius=new CornerRadius(3),Child=label},
                    x+(r.X-b.X)*scale,y+(r.Y-b.Y)*scale);
            }
        }
    }
}
