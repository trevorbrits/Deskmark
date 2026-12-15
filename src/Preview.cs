using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;

namespace Deskmark
{
    sealed partial class Shell
    {
        static readonly Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
        static Brush Ink(string hex)
        {
            Brush ink;
            if(!colors.TryGetValue(hex,out ink)) {
                ink=(Brush)new BrushConverter().ConvertFromString(hex);
                ink.Freeze();
                colors.Add(hex,ink);
            }
            return ink;
        }
        static readonly string[] Strong={ "#5A4AD9","#0A877E","#C16B2C","#A44277","#2679BD" };
        static readonly string[] Pale={ "#ECEAFF","#DDF6F0","#FFF0DA","#F9E5F1","#E3F2FF" };
        static readonly string[] Mid={ "#BFB9F7","#8FDFCF","#F2C392","#E6A9CD","#98CEF7" };
        static readonly string[] NightEdge={ "#A99DFF","#5CDAC3","#FFB672","#F89AC9","#7FC5FF" };
        static readonly string[] NightPanel={ "#302C51","#183B3C","#442F25","#472739","#1F354F" };
        static readonly string[] NightTile={ "#524C86","#225E59","#704624","#6B3653","#2B5377" };
        int ColorIndex(Display d) { return Math.Max(0,Showing.Displays.IndexOf(d))%Strong.Length; }

        static TextBlock Text(string content,double size,string color,bool bold=false)
        {
            return new TextBlock {Text=content,FontSize=size,Foreground=Ink(color),
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }

        static void AddDocked(DockPanel panel,FrameworkElement element,Dock side,double width)
        {
            element.Width=width;
            DockPanel.SetDock(element,side);
            panel.Children.Add(element);
        }

        Button Option(bool selected,object content)
        {
            return new Button { Padding=new Thickness(11,8,10,8), Margin=new Thickness(0,1,0,1),
                Style=(Style)View.Resources["Plain"], HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Content=content,Background=selected?Ink(currentTheme.Selected):Brushes.Transparent };
        }

        void Sidebar()
        {
            GameStatus(activeGame);
            AppButtons();
            var destination=Media.Destination(live.Displays,library.LaunchDisplay);
            var hint=destination==null?"Select a monitor":destination.Label+"   ·   "+PairNames[(int)library.PairStyle];
            Label("LaunchHint").Text=hint;
            Btn("Destination").ToolTip="Configure quick launch";
            Btn("YouTube").ToolTip="Open YouTube   ·   "+hint;
            Btn("Discord").ToolTip="Open Discord   ·   "+hint;
            Btn("Current").Background=saved==null?Ink(currentTheme.Selected):Brushes.Transparent;
            Btn("Current").Foreground=Ink(saved==null?currentTheme.Deep:currentTheme.Body);
            Check("Auto").IsChecked=library.Auto;
            var preferred=library.Preferred(live.Displays);
            Label("AutoInfo").Text=!library.Auto?"Paused":preferred==null?"Save a layout for this monitor setup.":"After wake or reconnect\n"+preferred.Name;
            Label("AutoInfo").ToolTip=Label("AutoInfo").Text;
            Label("Count").Text=library.Layouts.Count.ToString();
            Show(Label("NoLayouts"),library.Layouts.Count==0);
            var panel=Get<StackPanel>("Layouts");
            panel.Children.Clear();
            foreach(var l in library.Layouts) {
                bool selected=saved==l;
                var body=new DockPanel();
                var glyph=Text("\uE8A9",16,selected?currentTheme.Deep:currentTheme.Muted);
                glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");
                AddDocked(body,glyph,Dock.Left,28);
                if(l==preferred && library.Auto) {
                    var dot=new System.Windows.Shapes.Ellipse {Fill=Ink("#119C78"),Height=7,ToolTip="Auto-restore for this setup"};
                    AddDocked(body,dot,Dock.Right,7);
                }
                var stack=new StackPanel { Margin=new Thickness(0,0,4,0) };
                stack.Children.Add(Text(l.Name,14,selected?currentTheme.Deep:currentTheme.Body,true));
                stack.Children.Add(ShortcutLink(l));
                body.Children.Add(stack);
                var entry=Option(selected,body);
                entry.ToolTip=l.Name+"   ·   "+Info(l);
                entry.Click+=delegate { Open(l); };
                panel.Children.Add(entry);
            }
        }

        static Border Badge(Display d,int color,int size)
        {
            var text=Text(d.Number,size>22?13:11,"#FFFFFF",true);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            return new Border {Background=Ink(Strong[color]),CornerRadius=new CornerRadius(size>22?6:5),
                Child=text,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
        }

        void Monitors()
        {
            var panel=Get<StackPanel>("MonitorList");
            panel.Children.Clear();
            var line=new DockPanel();
            var symbol=Text("\uE7F4",16,scope==null?currentTheme.Deep:currentTheme.Muted);
            symbol.FontFamily=new FontFamily("Segoe MDL2 Assets");
            symbol.Margin=new Thickness(4,0,0,0);
            AddDocked(line,symbol,Dock.Left,33);
            line.Children.Add(Text("All monitors",14,scope==null?currentTheme.Deep:currentTheme.Body,true));
            var all=Option(scope==null,line);
            bool compact=Get<Grid>("Frame").ActualHeight<705;
            int padding=compact?5:10;
            all.Padding=new Thickness(10,padding,10,padding);
            all.Click+=delegate { Scope(null); };
            panel.Children.Add(all);
            var map=Planner.Map(Showing.Displays,live.Displays);
            foreach(var d in Showing.Displays) {
                var body=new DockPanel();
                var badge=Badge(d,ColorIndex(d),25);
                badge.Margin=new Thickness(0,0,11,0);
                DockPanel.SetDock(badge,Dock.Left); body.Children.Add(badge);
                var stack=new StackPanel();
                stack.Children.Add(Text(d.Label,13,currentTheme.Body,true));
                bool connected=map.ContainsKey(d.Key);
                stack.Children.Add(Text(connected ? d.Bounds.W+" × "+d.Bounds.H : "Disconnected",12,connected?currentTheme.Muted:currentTheme.Warning));
                body.Children.Add(stack);
                var button=Option(scope==d,body);
                if(compact) button.Padding=new Thickness(10,2,10,2);
                button.Click+=delegate { Scope(d); };
                button.ToolTip=Quantity(Showing.Windows.Count(s=>s.Device==d.Key),"window")+(d.Primary?"   ·   Primary display":"");
                panel.Children.Add(button);
            }
        }

        [DllImport("user32")] static extern IntPtr GetClassLongPtrW(IntPtr hwnd,int index);
        [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        readonly Dictionary<Slot,ImageSource> icons=new Dictionary<Slot,ImageSource>();

        FrameworkElement Icon(Slot w,int size)
        {
            var media=Media.Kind(w);
            if(media!=MediaApp.None) {
                bool video=media==MediaApp.YouTube;
                var mark=Text(video?"\u25B6":"D",size*.57,"#FFFFFF",true);
                mark.HorizontalAlignment=HorizontalAlignment.Center;
                if(video) mark.Margin=new Thickness(1,0,0,0);
                return new Border { Width=size, Height=video?size*.76:size,Background=Ink(video?"#E52637":"#5865F2"),
                    CornerRadius=new CornerRadius(5),Child=mark,VerticalAlignment=VerticalAlignment.Center };
            }
            ImageSource source;
            if(!icons.TryGetValue(w,out source)) {
                int pid;
                IntPtr h=new IntPtr(w.Handle);
                if(GetWindowThreadProcessId(h,out pid)!=0 && pid==w.Pid) {
                    var icon=GetClassLongPtrW(h,-14);
                    if(icon==IntPtr.Zero) icon=GetClassLongPtrW(h,-34);
                    if(icon!=IntPtr.Zero) {
                        try { source=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions()); }
                        catch(ArgumentException) { }
                        catch(COMException) { }
                    }
                }
                icons[w]=source;
            }
            if(source!=null) return new Image {Source=source,Height=size,Width=size};
            int index=w.App.Length==0 ? 0 : char.ToUpperInvariant(w.App[0])%Strong.Length;
            var text=Text(w.App.Length==0?"?":w.App.Substring(0,1).ToUpperInvariant(),size*0.58,currentTheme.Dark?NightEdge[index]:Strong[index],true);
            text.HorizontalAlignment=HorizontalAlignment.Center;
            return new Border {Width=size,Height=size,Background=Ink(currentTheme.Dark?NightPanel[index]:Pale[index]),CornerRadius=new CornerRadius(5),Child=text};
        }

        static string Name(Slot w)
        {
            if(Media.Kind(w)==MediaApp.YouTube) return "YouTube";
            switch(w.App.ToLowerInvariant()) {
                case "explorer":return "File Explorer";
                case "msedge":return "Edge";
                case "code":return "VS Code";
                case "outlook":case "olk":return "Outlook";
                case "applicationframehost":return "Windows app";
                case "windowsterminal":return "Terminal";
            }
            return w.App.Length>0 ? char.ToUpperInvariant(w.App[0])+w.App.Substring(1):"App";
        }

        void Rows()
        {
            icons.Clear();
            var rows=Get<StackPanel>("Rows");
            rows.Children.Clear();
            var list=Visible;
            Show(Label("NoWindows"),list.Count==0);
            Label("NoWindows").Text=scope==null?"Open an app window, then refresh to include it here.":"No windows on this monitor.";
            foreach(var w in list.OrderBy(s=>Showing.Displays.FindIndex(d=>d.Key==s.Device))) {
                var grid=new DockPanel();
                var controls=new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Center };
                controls.Children.Add(WindowTool("\uE74A","Bring to front",()=>ChangeLayer(w,Layer.Front)));
                controls.Children.Add(WindowTool("\uE74B","Send to back",()=>ChangeLayer(w,Layer.Back)));
                controls.Children.Add(WindowTool("\uE712","Move and resize",()=>MoveDialog(w)));
                AddDocked(grid,controls,Dock.Right,104);
                var size=Text(w.State==Mode.Normal ? w.Rect.W+" × "+w.Rect.H : w.State.ToString(),13,currentTheme.Muted);
                size.TextAlignment=TextAlignment.Center;
                AddDocked(grid,size,Dock.Right,94);
                var d=Showing.Displays.First(m=>m.Key==w.Device);
                AddDocked(grid,new Grid { Children={Badge(d,ColorIndex(d),20)} },Dock.Right,68);
                var app=new DockPanel();
                var icon=Icon(w,22); icon.Margin=new Thickness(0,0,9,0);
                app.Children.Add(icon);
                var name=Text(Name(w),13,currentTheme.Body,true); name.Margin=new Thickness(0,0,8,0);
                app.Children.Add(name);
                AddDocked(grid,app,Dock.Left,130);
                grid.Children.Add(Text(w.Title,13,currentTheme.Muted));
                var box=new CheckBox { Style=(Style)View.Resources["Row"], Content=grid, Padding=new Thickness(8,6,8,6),
                    IsChecked=!excluded.Contains(w),ToolTip=w.Title };
                box.Checked+=delegate { excluded.Remove(w); Selection(); };
                box.Unchecked+=delegate { excluded.Add(w); Selection(); };
                rows.Children.Add(box);
            }
            Selection();
        }

        static void Put(Canvas panel,FrameworkElement child,double x,double y)
        {
            Canvas.SetLeft(child,x); Canvas.SetTop(child,y);
            panel.Children.Add(child);
        }

        void DrawMap()
        {
            var panel=Get<Canvas>("Map");
            panel.Children.Clear();
            var displays=Showing.Displays;
            double width=panel.ActualWidth, height=panel.ActualHeight;
            if(displays.Count==0 || width<5 || height<5) return;
            int left=displays.Min(d=>d.Bounds.X), top=displays.Min(d=>d.Bounds.Y);
            int spanX=displays.Max(d=>d.Bounds.X+d.Bounds.W)-left;
            int spanY=displays.Max(d=>d.Bounds.Y+d.Bounds.H)-top;
            double scale=Math.Min(width/spanX,height/spanY);
            foreach(var d in displays) {
                var b=d.Bounds;
                double dw=Math.Max(10,b.W*scale-6), dh=Math.Max(10,b.H*scale-6);
                int color=ColorIndex(d);
                var screen=new Canvas { ClipToBounds=true };
                var panelColor=Ink(currentTheme.Dark?NightPanel[color]:Pale[color]);
                var edge=new Border { Background=panelColor, BorderBrush=Ink(currentTheme.Dark?NightEdge[color]:Strong[color]),
                    BorderThickness=new Thickness(scope==d?3:1.7),CornerRadius=new CornerRadius(7),Padding=new Thickness(3),
                    Child=screen,Width=dw,Height=dh,Cursor=Cursors.Hand,Opacity=scope==null || d==scope?1:.38,
                    ToolTip=d.Label+"   ·   "+b.W+" × "+b.H };
                edge.MouseLeftButtonUp+=delegate { Scope(d); };
                Put(panel,edge,(width-spanX*scale)/2+(b.X-left)*scale+3,(height-spanY*scale)/2+(b.Y-top)*scale+3);
                double sx=(dw-10)/d.Work.W,sy=(dh-10)/d.Work.H;
                if(sx<=0 || sy<=0) continue;
                foreach(var w in Showing.Windows.Where(w=>w.Device==d.Key && !excluded.Contains(w) && w.State!=Mode.Minimized).Reverse()) {
                    var r=w.State==Mode.Maximized?d.Work:w.Rect;
                    double x=Math.Max(0,(r.X-d.Work.X)*sx),y=Math.Max(0,(r.Y-d.Work.Y)*sy);
                    double ww=Math.Min(dw-10,(r.X+r.W-d.Work.X)*sx)-x-2, hh=Math.Min(dh-10,(r.Y+r.H-d.Work.Y)*sy)-y-2;
                    if(ww<6 || hh<6) continue;
                    var tile=new Border { Background=Ink(currentTheme.Dark?NightTile[color]:Mid[color]),Width=ww,Height=hh,CornerRadius=new CornerRadius(3),
                        BorderBrush=panelColor,BorderThickness=new Thickness(0.6),ToolTip=Name(w)+"   ·   "+w.Title };
                    var kind=Media.Kind(w);
                    if(kind!=MediaApp.None) {
                        tile.Background=Ink(kind==MediaApp.YouTube?(currentTheme.Dark?"#763846":"#FFCDD2"):(currentTheme.Dark?"#393E79":"#B6BCFA"));
                        tile.BorderBrush=Ink(kind==MediaApp.YouTube?"#F3818B":"#939AEF");
                    }
                    if(ww>25 && hh>22) {
                        var logo=Icon(w,Math.Min(20,(int)hh-5));
                        if(kind!=MediaApp.None && hh>58) {
                            logo.VerticalAlignment=r.Y+r.H/2<d.Work.Y+d.Work.H/2?VerticalAlignment.Top:VerticalAlignment.Bottom;
                            logo.Margin=new Thickness(0,12,0,12);
                        }
                        tile.Child=logo;
                    }
                    tile.ToolTip=Name(w)+"  ·  Click to bring to front. Right-click to move.";
                    tile.MouseLeftButtonUp+=(s,e)=>{ e.Handled=true; ChangeLayer(w,Layer.Front); };
                    tile.MouseRightButtonUp+=(s,e)=>{ e.Handled=true; MoveDialog(w); };
                    Put(screen,tile,x+1,y+1);
                }
                var badge=Badge(d,color,Math.Min(22,(int)Math.Max(14,dh-11)));
                badge.ToolTip="Select "+d.Label;
                Put(screen,badge,1,1);
            }
        }
    }
}
