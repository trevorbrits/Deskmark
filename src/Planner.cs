using System;
using System.Linq;
using System.Collections.Generic;

namespace Deskmark
{
    static class Planner
    {
        static bool Compatible(Slot a,Slot b)
        {
            return string.Equals(a.App,b.App,StringComparison.OrdinalIgnoreCase) && a.Class==b.Class;
        }

        public static bool SameWindow(Slot a,Slot b)
        {
            return Compatible(a,b) && a.Handle==b.Handle && a.Pid==b.Pid &&
                (a.Start!=0 ? a.Start==b.Start : a.Title==b.Title);
        }

        // Reserve every strong match first so an earlier guess can't steal another slot's window.
        public static Dictionary<Slot,Slot> Match(List<Slot> saved,List<Slot> live)
        {
            var matches=new Dictionary<Slot,Slot>();
            var available=live.ToList();
            foreach (var rule in new Func<Slot,Slot,bool>[] {
                (a,b) => SameWindow(a,b) && (Media.Kind(a)!=MediaApp.YouTube || Media.Kind(b)==MediaApp.YouTube),
                (a,b) => Compatible(a,b) && a.Title==b.Title,
                (a,b) => Media.Kind(a)!=MediaApp.None && Media.Kind(a)==Media.Kind(b) && a.Device==b.Device,
                (a,b) => Compatible(a,b) && a.App!="ApplicationFrameHost" &&
                    Media.Kind(a)==MediaApp.None && Media.Kind(b)==MediaApp.None
            }) {
                foreach (var a in saved.Where(s=>!matches.ContainsKey(s))) {
                    var options=available.Where(b=>rule(a,b)).ToList();
                    if(options.Count!=1) continue;
                    var candidate=options[0];
                    if(saved.Any(s=>s!=a && !matches.ContainsKey(s) && rule(s,candidate))) continue;
                    matches[a]=candidate;
                    available.Remove(candidate);
                }
            }
            // Two browser app windows can have identical titles after a restart. Keep each
            // matched to a separate video slot and favor its saved screen, then z-order.
            foreach(var a in saved.Where(s=>!matches.ContainsKey(s) && Media.Kind(s)!=MediaApp.None)) {
                var candidate=available.Where(b=>Media.Kind(a)==Media.Kind(b))
                    .OrderByDescending(b=>b.Device==a.Device).FirstOrDefault();
                if(candidate==null) continue;
                matches[a]=candidate;
                available.Remove(candidate);
            }
            return matches;
        }

        public static string Identity(Display d)
        {
            return string.IsNullOrEmpty(d.Id) ? d.Key : d.Id;
        }

        public static string Setup(IEnumerable<Display> displays)
        {
            return string.Join("|",displays.Select(Identity).OrderBy(id=>id,StringComparer.Ordinal));
        }

        public static Dictionary<string,Display> Map(List<Display> saved,List<Display> live)
        {
            var result=new Dictionary<string,Display>();
            foreach(var d in saved) {
                var target=live.FirstOrDefault(t=>Identity(t)==Identity(d) && !result.ContainsValue(t));
                if(target!=null) result.Add(d.Key,target);
            }
            return result;
        }

        static int Scale(int length,int before,int after)
        {
            return (int)Math.Round((double)length*after/before);
        }

        public static Box Project(Box rect,Display from,Display to)
        {
            var a=from.Work;
            var b=to.Work;
            // Keep invisible resize borders and intentionally spanning windows on an unchanged desktop.
            if(a.Equals(b)) return rect;
            int w=Math.Max(1,Scale(rect.W,a.W,b.W)), h=Math.Max(1,Scale(rect.H,a.H,b.H));
            int x=b.X+Scale(rect.X-a.X,a.W,b.W), y=b.Y+Scale(rect.Y-a.Y,a.H,b.H);
            if (w>b.W+40) { x=b.X; w=b.W; }
            if (h>b.H+40) { y=b.Y; h=b.H; }
            if (x<b.X-32 || x+w>b.X+b.W+32) x=Math.Max(b.X,Math.Min(x,b.X+b.W-w));
            if (y<b.Y-32 || y+h>b.Y+b.H+32) y=Math.Max(b.Y,Math.Min(y,b.Y+b.H-h));
            return new Box(x,y,w,h);
        }
    }

    sealed class RecoveryTimer
    {
        long due;
        string last;
        public void Signal(long ms) { due=ms+5500; }
        public void Cancel() { due=0; last=null; }
        public bool Ready(long ms,string fingerprint)
        {
            if (due==0) return false;
            if (last!=null && last!=fingerprint) Signal(ms);
            last=fingerprint;
            if (ms<due || string.IsNullOrEmpty(last)) return false;
            Cancel();
            return true;
        }
    }
}
