using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Deskmark
{
    public enum PairStyle { Overlap,Stacked,SideBySide,Maximized,Centered }
    enum MediaApp { None,YouTube,Discord }
    public enum Position { Keep,Upper,Lower,Top,Bottom,Left,Right,Center,Maximize }
    enum Layer { Keep,Front,Back }

    static class Media
    {
        static readonly Regex VideoTitle=new Regex(@"(?:^| - |\)\s+)YouTube(?:$| - (?:.{1,64} - )?(?:Google Chrome|Microsoft Edge|Brave)| and \d+ more| – )",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

        public static MediaApp Kind(Slot w)
        {
            switch((w.App??"").ToLowerInvariant()) {
                case "discord": case "discordptb": case "discordcanary": return MediaApp.Discord;
                case "chrome": case "msedge": case "brave":
                    if(VideoTitle.IsMatch(w.Title??"")) return MediaApp.YouTube;
                    break;
            }
            return MediaApp.None;
        }

        public static Display Destination(List<Display> displays,string id)
        {
            if(!string.IsNullOrWhiteSpace(id)) return displays.FirstOrDefault(d=>Planner.Identity(d)==id);
            return displays.OrderBy(d=>d.Bounds.X).ThenByDescending(d=>d.Primary).FirstOrDefault();
        }

        public static Slot Quick(Display d,MediaApp app,PairStyle style)
        {
            bool first=app==MediaApp.YouTube;
            var mode=first?Position.Upper:Position.Lower;
            switch(style) {
                case PairStyle.Stacked: mode=first?Position.Top:Position.Bottom; break;
                case PairStyle.SideBySide: mode=first?Position.Left:Position.Right; break;
                case PairStyle.Centered: mode=Position.Center; break;
                case PairStyle.Maximized: mode=Position.Maximize; break;
            }
            return PositionAt(new Slot { App=app.ToString(),Title=app.ToString() },d,d,mode);
        }

        public static Slot PositionAt(Slot w,Display from,Display to,Position mode)
        {
            var slot=w.Copy();
            slot.Device=to.Key;
            slot.State=mode==Position.Maximize ? Mode.Maximized : Mode.Normal;
            slot.RestoreMax=false;
            var b=to.Work;
            int x=b.X,y=b.Y,width=b.W,height=b.H;
            int gap=Math.Min(32,Math.Min(width,height)/50);
            switch(mode) {
                case Position.Top: height=b.H/2; break;
                case Position.Bottom: y+=b.H/2; height-=b.H/2; break;
                case Position.Left: width=b.W/2; break;
                case Position.Right: x+=b.W/2; width-=b.W/2; break;
                case Position.Upper: case Position.Lower:
                    bool upper=mode==Position.Upper;
                    width-=gap*3;
                    height=b.H*66/100;
                    x+=upper?gap:gap*2;
                    y+=upper?gap:b.H-height-gap;
                    break;
                case Position.Center: case Position.Maximize:
                    width=b.W*4/5; height=b.H*4/5;
                    x+=(b.W-width)/2; y+=(b.H-height)/2;
                    break;
                default:
                    slot.Rect=Planner.Project(w.Rect,from,to);
                    slot.State=w.State==Mode.Minimized ? Mode.Normal : w.State;
                    return slot;
            }
            slot.Rect=new Box(x,y,width,height);
            return slot;
        }

        public static List<MediaApp> Needed(Layout saved,List<Slot> selected,Layout now)
        {
            var matches=Planner.Match(saved.Windows,now.Windows);
            var map=Planner.Map(saved.Displays,now.Displays);
            var missing=selected.Where(w=>map.ContainsKey(w.Device) && !matches.ContainsKey(w)).Select(Kind);
            return missing.Where(app=>app!=MediaApp.None && (app!=MediaApp.Discord ||
                !now.Windows.Any(w=>Kind(w)==MediaApp.Discord))).ToList();
        }

        public static Slot Existing(MediaApp app,List<Slot> windows)
        {
            if(app==MediaApp.None) return null;
            return windows.FirstOrDefault(w=>Kind(w)==app && (app==MediaApp.Discord ||
                (w.Title.IndexOf("Google Chrome",StringComparison.OrdinalIgnoreCase)<0 &&
                 w.Title.IndexOf("Microsoft Edge",StringComparison.OrdinalIgnoreCase)<0 &&
                 w.Title.IndexOf("Brave",StringComparison.OrdinalIgnoreCase)<0)));
        }

        public static void Reorder(Layout layout,Slot slot,Layer layer)
        {
            if(layer==Layer.Keep || !layout.Windows.Remove(slot)) return;
            if(layer==Layer.Front) layout.Windows.Insert(0,slot);
            else layout.Windows.Add(slot);
        }
    }
}
