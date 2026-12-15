using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace Deskmark
{
    public struct Box
    {
        public int X, Y, W, H;
        public Box(int x,int y,int w,int h) { X=x; Y=y; W=w; H=h; }
    }

    public sealed class Display
    {
        public string Key, Id;
        public Box Bounds, Work;
        public bool Primary;
        [ScriptIgnore] public string Number { get { return new string(Key.Where(char.IsDigit).ToArray()); } }
        [ScriptIgnore] public string Label { get { return "Monitor " + Number; } }
    }

    public enum Mode { Normal, Maximized, Minimized }
    public sealed class Slot
    {
        public string App, Class, Title, Device;
        public long Handle, Start;
        public int Pid;
        public Box Rect;
        public Mode State;
        public bool RestoreMax;
        public Slot Copy() { return (Slot)MemberwiseClone(); }
    }

    public sealed class Layout
    {
        public string Name, Id;
        public long Saved;
        public int Shortcut;
        public List<Display> Displays = new List<Display>();
        public List<Slot> Windows = new List<Slot>();

        public Layout Select(IEnumerable<Slot> slots)
        {
            var chosen = slots.ToList();
            return new Layout {
                Id=Id, Name=Name, Saved=Saved, Windows=chosen,
                Displays=Displays.Where(d => chosen.Any(w => w.Device==d.Key)).ToList()
            };
        }
    }
}
