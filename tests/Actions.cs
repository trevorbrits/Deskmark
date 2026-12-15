using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Deskmark
{
    static partial class Tests
    {
        static void Actions()
        {
            var saved=Sample();
            var live=Sample();
            live.Windows.Reverse();
            live.Windows[0].Title="New notes";
            live.Windows[0].Rect=new Box(300,300,640,300);
            live.Windows[0].Device="DISPLAY1";
            var picked=saved.Windows.Skip(1);
            var action=RestorePlan.Make(saved,picked,live,false);
            Check(action.Moves.Count==1 && action.Moves[0].To.Key=="DISPLAY2" &&
                action.Moves[0].Current.Title=="New notes","selected monitor only, even after a window moved");
            var undo=action.Before(live);
            Check(undo.Windows.Count==1 && undo.Windows[0].Rect.X==300 && undo.Displays.Count==1 &&
                undo.Displays[0].Key=="DISPLAY1","undo tracks live source, ignores untouched windows");
            live.Windows[0].Handle=42;
            Check(RestorePlan.Make(saved,picked,live,true).Moves.Count==0,"undo never touches replacement windows");
            live.Displays.RemoveAt(1);
            var missing=RestorePlan.Make(saved,saved.Windows,live,false);
            Check(missing.Moves.Count==1 && missing.MissingDisplay==1,"unplugged screens skip only their windows");
            live=Sample();
            live.Windows.RemoveAt(1);
            Check(RestorePlan.Make(saved,saved.Windows,live,false).MissingWindow==1,"report closed windows");
            var library=new Library();
            var layout=library.Create("  Art  ",Sample(),Sample().Windows.Take(1));
            Check(layout!=null && layout.Name=="Art" && layout.Shortcut==1 && layout.Id!=null &&
                library.Preferred(Sample().Displays)==layout,"new layout remembers full connected setup with one selected monitor");
            var next=library.Create("Mail",live,live.Windows);
            library.Forget(layout);
            var third=library.Create("Calls",live,live.Windows);
            Check(next.Shortcut==2 && third.Shortcut==1,"deleting one layout keeps existing shortcuts stable");
            Check(library.NameProblem(" MAIL ",null)!=null && library.NameProblem("Mail",next)==null &&
                library.NameProblem(" ",null)!=null,"validate names before saving");
            library.Update(next,live,live.Windows);
            Check(next.Shortcut==2 && library.Preferred(live.Displays)==next &&
                next.Windows.Count==1,"update replaces saved contents and becomes the recovery choice");
        }
    }
}
