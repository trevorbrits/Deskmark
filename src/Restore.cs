using System;
using System.Linq;
using System.Collections.Generic;

namespace Deskmark
{
    sealed class Move
    {
        public Slot Current { get; set; }
        public Slot Target { get; set; }
        public Display From { get; set; }
        public Display To { get; set; }
    }
    sealed class RestorePlan
    {
        public List<Move> Moves=new List<Move>();
        public int MissingDisplay { get; private set; }
        public int MissingWindow { get; private set; }
        public static RestorePlan Make(Layout saved,IEnumerable<Slot> selection,Layout live,bool undo)
        {
            var plan=new RestorePlan();
            var map=Planner.Map(saved.Displays,live.Displays);
            var matches=Planner.Match(saved.Windows,live.Windows);
            var selected=new HashSet<Slot>(selection);
            foreach(var target in saved.Windows.Where(selected.Contains)) {
                Slot current;
                Display to;
                if(!map.TryGetValue(target.Device,out to)) { plan.MissingDisplay++; continue; }
                if(!matches.TryGetValue(target,out current) || (undo && !Planner.SameWindow(target,current))) {
                    plan.MissingWindow++;
                    continue;
                }
                plan.Moves.Add(new Move { Current=current, Target=target,
                    From=saved.Displays.First(d=>d.Key==target.Device), To=to });
            }
            return plan;
        }

        public Layout Before(Layout live) { return live.Select(live.Windows.Where(w=>Moves.Any(m=>m.Current==w))); }
    }
}
