using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Deskmark
{
    static class Desktop
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Rect
        {
            public int Left,Top,Right,Bottom;
            public Box Box { get { return new Box(Left,Top,Right-Left,Bottom-Top); } }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Placement
        {
            public int Size, Flags, Show, MinX, MinY, MaxX, MaxY;
            public Rect Normal;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct MonitorInfo
        {
            public int Size;
            public Rect Bounds, Work;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Key;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct DeviceInfo
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Path;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
        }

        delegate bool MonitorProc(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data);
        delegate bool WindowProc(IntPtr hwnd,IntPtr data);

        [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonitorProc callback,IntPtr data);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevices(string name,int index,ref DeviceInfo device,int flags);
        [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flags);
        [DllImport("user32")] static extern bool EnumWindows(WindowProc callback,IntPtr data);
        [DllImport("user32")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32")] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32")] static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        [DllImport("user32")] static extern IntPtr GetWindow(IntPtr hwnd,int command);
        [DllImport("user32")] static extern int GetWindowLongW(IntPtr hwnd,int index);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int capacity);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder text,int capacity);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
        [DllImport("user32")] static extern bool GetWindowPlacement(IntPtr hwnd,ref Placement placement);
        [DllImport("user32")] static extern bool SetWindowPlacement(IntPtr hwnd,ref Placement placement);
        [DllImport("user32")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr other,int x,int y,int width,int height,int flags);
        [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);

        static readonly int Self=Process.GetCurrentProcess().Id;
        static readonly HashSet<string> Ignore=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "Shell_TrayWnd","Shell_SecondaryTrayWnd","Progman","WorkerW","Windows.UI.Core.CoreWindow",
            "ApplicationManager_DesktopShellWindow","MultitaskingViewFrame","DV2ControlHost"
        };

        static MonitorInfo Monitor(IntPtr h)
        {
            var info=new MonitorInfo { Size=Marshal.SizeOf(typeof(MonitorInfo)) };
            GetMonitorInfo(h,ref info);
            return info;
        }

        public static List<Display> Displays()
        {
            var result=new List<Display>();
            EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr h,IntPtr dc,IntPtr r,IntPtr data) {
                var m=Monitor(h);
                if (string.IsNullOrEmpty(m.Key) || m.Work.Box.W<=0 || m.Work.Box.H<=0) return true;
                var device=new DeviceInfo { Size=Marshal.SizeOf(typeof(DeviceInfo)) };
                // The monitor interface path stays associated with the display when Windows renumbers it.
                for(int i=0;EnumDisplayDevices(m.Key,i,ref device,1);i++) {
                    if ((device.Flags&1)!=0) break;
                    device=new DeviceInfo { Size=Marshal.SizeOf(typeof(DeviceInfo)) };
                }
                result.Add(new Display { Key=m.Key, Id=device.Path, Bounds=m.Bounds.Box,
                    Work=m.Work.Box, Primary=(m.Flags&1)!=0 });
                return true;
            },IntPtr.Zero);
            return result.OrderBy(d=>d.Number.Length).ThenBy(d=>d.Number).ToList();
        }

        static string ClassName(IntPtr h)
        {
            var s=new StringBuilder(256);
            GetClassName(h,s,s.Capacity);
            var c=s.ToString();
            return c.StartsWith("HwndWrapper[",StringComparison.Ordinal) ? "HwndWrapper" : c;
        }

        static string Caption(IntPtr h)
        {
            var s=new StringBuilder(1024);
            GetWindowText(h,s,s.Capacity);
            return s.ToString().Trim();
        }

        static Slot Inspect(IntPtr h,List<Display> displays)
        {
            const int ToolWindow=0x80, AppWindow=0x40000, NoActivate=0x08000000;
            int pid,cloaked;
            if(!IsWindowVisible(h) || GetWindowThreadProcessId(h,out pid)==0 || pid==Self) return null;
            int style=GetWindowLongW(h,-20);
            if((style&(ToolWindow|NoActivate))!=0 ||
                ((style&AppWindow)==0 && GetWindow(h,4)!=IntPtr.Zero)) return null;
            if(DwmGetWindowAttribute(h,14,out cloaked,4)==0 && cloaked!=0) return null;
            var cls=ClassName(h);
            if(Ignore.Contains(cls) || cls=="") return null;
            var title=Caption(h);
            if(title.Length==0) return null;
            var placement=new Placement {Size=Marshal.SizeOf(typeof(Placement))};
            Rect rect;
            if(!GetWindowPlacement(h,ref placement) || !GetWindowRect(h,out rect)) return null;
            var device=Monitor(MonitorFromWindow(h,2)).Key;
            var display=displays.FirstOrDefault(d=>d.Key==device);
            if(display==null) return null;

            // A snapped window's actual bounds can differ from its unsnapped restore rectangle.
            var state=IsIconic(h) ? Mode.Minimized : IsZoomed(h) ? Mode.Maximized : Mode.Normal;
            Box box=rect.Box;
            if(state!=Mode.Normal) {
                box=placement.Normal.Box;
                box.X+=display.Work.X-display.Bounds.X;
                box.Y+=display.Work.Y-display.Bounds.Y;
            }
            if(box.W<1 || box.H<1) return null;
            string name;
            long start=0;
            using(var process=Process.GetProcessById(pid)) {
                name=process.ProcessName;
                try { start=process.StartTime.ToUniversalTime().Ticks; }
                catch(System.ComponentModel.Win32Exception) {}
            }
            return new Slot { Handle=h.ToInt64(),Pid=pid,Start=start,App=name,Class=cls,Title=title,
                Rect=box, Device=device, State=state, RestoreMax=(placement.Flags&2)!=0 };
        }

        public static Layout Capture()
        {
            var result=new Layout { Displays=Displays() };
            EnumWindows(delegate(IntPtr h,IntPtr data) {
                try {
                    var w=Inspect(h,result.Displays);
                    if(w!=null) result.Windows.Add(w);
                } catch(ArgumentException) { } // The process exited during enumeration.
                catch(InvalidOperationException) { }
                catch(System.ComponentModel.Win32Exception) { }
                return true;
            },IntPtr.Zero);
            return result;
        }

        public static bool Order(Slot window,Layer layer,Slot behind=null,bool focus=false,Slot above=null)
        {
            int pid;
            var h=new IntPtr(window.Handle);
            if(layer==Layer.Keep || IsIconic(h)) return true;
            if(GetWindowThreadProcessId(h,out pid)==0 || pid!=window.Pid || pid==Self ||
               ClassName(h)!=window.Class || !IsWindowVisible(h) || IsHungAppWindow(h)) return false;
            // Leave always-on-top windows in their own band.
            if((GetWindowLongW(h,-20)&8)!=0) return false;
            IntPtr anchor=layer==Layer.Back ? new IntPtr(1) : IntPtr.Zero;
            if(above!=null && above.Handle!=window.Handle) {
                // Insert directly above the foremost window on this monitor, even when
                // another display owns the active window.
                var other=new IntPtr(above.Handle);
                if(GetWindowThreadProcessId(other,out pid)!=0 && pid==above.Pid) {
                    var earlier=GetWindow(other,3);
                    if(earlier!=h && earlier!=IntPtr.Zero && (GetWindowLongW(earlier,-20)&8)==0)
                        anchor=earlier;
                }
            }
            if(behind!=null) {
                var previous=new IntPtr(behind.Handle);
                if(GetWindowThreadProcessId(previous,out pid)!=0 && pid==behind.Pid &&
                    IsWindowVisible(previous) && (GetWindowLongW(previous,-20)&8)==0) anchor=previous;
            }
            const int NoSize=1,NoMove=2,NoActivate=16,NoOwnerZOrder=512;
            bool ok=SetWindowPos(h,anchor,0,0,0,0,NoSize|NoMove|NoActivate|NoOwnerZOrder);
            if(focus && layer==Layer.Front && behind==null) SetForegroundWindow(h);
            return ok;
        }

        public static bool Place(Slot current,Slot target,Display from,Display to)
        {
            IntPtr h=new IntPtr(current.Handle);
            int pid;
            if(!IsWindowVisible(h) || GetWindowThreadProcessId(h,out pid)==0 || current.Pid!=pid ||
                current.Class!=ClassName(h) || pid==Self) return false;
            var box=Planner.Project(target.Rect,from,to);
            if(current.Device==to.Key && current.State==target.State && current.Rect.Equals(box)
                && current.RestoreMax==target.RestoreMax) return true;

            // Use workspace coordinates only for WINDOWPLACEMENT. Send screen coordinates to SetWindowPos.
            int left=box.X-to.Work.X+to.Bounds.X, top=box.Y-to.Work.Y+to.Bounds.Y;
            var p=new Placement {
                Size=Marshal.SizeOf(typeof(Placement)), MinX=-1, MinY=-1, MaxX=-1, MaxY=-1,
                Normal=new Rect { Left=left, Top=top, Right=left+box.W, Bottom=top+box.H },
                Flags=4, Show=4
            };
            const int NoZOrder=4, NoActivate=16, NoOwnerZOrder=512, Async=0x4000;
            const int MoveFlags=NoZOrder|NoActivate|NoOwnerZOrder|Async;
            if(target.State==Mode.Minimized) { p.Show=2; if(target.RestoreMax) p.Flags|=2; }
            if(target.State==Mode.Maximized) {
                // Move the restored window before maximizing. A maximized window can otherwise
                // stay attached to its old screen, even after its restore rectangle is changed.
                if(current.Device!=to.Key) {
                    if(current.State!=Mode.Normal && !ShowWindowAsync(h,9)) return false;
                    if(!SetWindowPos(h,IntPtr.Zero,box.X,box.Y,box.W,box.H,MoveFlags)) return false;
                }
                p.Show=3;
            }
            if(target.State!=Mode.Normal || current.State!=Mode.Normal)
                if(!SetWindowPlacement(h,ref p)) return false;
            return target.State!=Mode.Normal ||
                SetWindowPos(h,IntPtr.Zero,box.X,box.Y,box.W,box.H,MoveFlags);
        }
    }
}
