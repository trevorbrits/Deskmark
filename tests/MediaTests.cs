using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace Deskmark
{
    static partial class Tests
    {
        static Slot Browser(long h,string title)
        {
            var s=App(h,title);
            s.App="chrome"; s.Class="Chrome_WidgetWin_1";
            return s;
        }

        static void MediaTests()
        {
            var l=Example();
            var left=l.Displays[1];
            Check(Media.Destination(l.Displays,"")==left,"left monitor by origin, independent of Windows numbers");
            Check(Media.Destination(l.Displays,"bar")==l.Displays[2],"custom launch monitor by persistent identity");
            Check(Media.Destination(l.Displays,"absent")==null,"do not redirect a disconnected custom destination");
            Slot yt=Media.Quick(left,MediaApp.YouTube,PairStyle.Overlap), dc=Media.Quick(left,MediaApp.Discord,PairStyle.Overlap);
            Check(yt.Device=="DISPLAY2" && yt.Rect.X>=-1440 && yt.Rect.X+yt.Rect.W<=0 && yt.Rect.W>1150 &&
                dc.Rect.Y+dc.Rect.H<=1859 && yt.Rect.Y<dc.Rect.Y &&
                yt.Rect.Y+yt.Rect.H>dc.Rect.Y && yt.Rect.Y+yt.Rect.H<dc.Rect.Y+dc.Rect.H,
                "offset portrait overlap leaves part of each window visible");
            var upper=Media.Quick(left,MediaApp.YouTube,PairStyle.Stacked);
            var lower=Media.Quick(left,MediaApp.Discord,PairStyle.Stacked);
            Check(upper.Rect.Equals(new Box(-1440,-641,1440,1250)) && lower.Rect.Equals(new Box(-1440,609,1440,1250)),"stacked uses available height");
            Check(Media.Quick(left,MediaApp.Discord,PairStyle.SideBySide).Rect.Equals(new Box(-720,-641,720,2500)),"side-by-side uses the right half");
            Check(Media.Quick(left,MediaApp.YouTube,PairStyle.Maximized).State==Mode.Maximized,"maximized launcher");
            Check(Media.Quick(left,MediaApp.YouTube,PairStyle.Centered).Rect.H>=1500,"centered preset fills most of the work area");
            var other=Media.PositionAt(l.Windows[0],l.Displays[0],left,Position.Bottom);
            Check(other.Device=="DISPLAY2" && other.Rect.Y==609 && l.Windows[0].Device=="DISPLAY1" &&
                other.Handle==l.Windows[0].Handle,"moving a draft keeps original window identity and source unchanged");

            var youtube=Browser(41,"Recent upload - YouTube - Google Chrome");
            var chat=App(7,"Channel"); chat.App="Discord";
            var personal=Browser(14,"Other site - Google Chrome");
            var video=Browser(22,"New video - YouTube");
            Check(Media.Kind(youtube)==MediaApp.YouTube && Media.Kind(chat)==MediaApp.Discord &&
                Media.Kind(App(1,"YouTube"))==MediaApp.None && Media.Kind(personal)==MediaApp.None,
                "detect YouTube and Discord without confusing other apps");
            var open=new List<Slot> {personal,video,chat};
            Check(Media.Existing(MediaApp.Discord,open)==chat && Media.Existing(MediaApp.YouTube,open)==video,
                "reuse a dedicated video or chat window");
            Check(Media.Existing(MediaApp.YouTube,new List<Slot>{personal,youtube})==null,"quick launch will not move multi-tab Chrome windows");
            var changed=Browser(41,"Different site - Google Chrome");
            Check(Planner.Match(new List<Slot>{youtube},new List<Slot>{changed}).Count==0,
                "do not treat an unrelated active browser tab as a restored video");
            Check(Media.Kind(Browser(33,"Episode - YouTube - Profile 2 - Google Chrome"))==MediaApp.YouTube,
                "recognize a YouTube tab with a browser profile suffix");
            Check(Media.Kind(Browser(33,"YouTube tips - Google Search - Google Chrome"))==MediaApp.None,
                "do not recognize generic YouTube search results as the player");
            var saved=Sample(); saved.Windows=new List<Slot> {youtube,chat};
            var now=Sample(); now.Windows=new List<Slot>{personal};
            var needs=Media.Needed(saved,saved.Windows,now);
            Check(needs.SequenceEqual(new [] {MediaApp.YouTube,MediaApp.Discord}),"launch only missing supported applications");
            Check(Planner.Match(saved.Windows,now.Windows).Count==0,"do not take unrelated Chrome windows for a video slot");
            now.Windows.Add(video);
            Check(Media.Needed(saved,saved.Windows,now).SequenceEqual(new [] {MediaApp.Discord}),"do not duplicate existing videos");
            now.Windows.Add(chat);
            var second=Browser(45,"Another - YouTube - Google Chrome");
            saved.Windows.Add(second);
            Check(Media.Needed(saved,saved.Windows,now).SequenceEqual(new [] {MediaApp.YouTube}),"two video slots with only one video open");
            now.Windows.Add(Browser(32,"YouTube"));
            Check(Planner.Match(saved.Windows,now.Windows).Count==3,"two YouTube slots matched once each even after title changes");
            now.Windows.Clear();
            now.Displays.RemoveAt(0);
            Check(Media.Needed(saved,saved.Windows,now).Count==0,"do not open on disconnected monitors");
            now.Displays=saved.Displays;
            Check(Media.Needed(saved,new List<Slot>{chat},now).SequenceEqual(new [] {MediaApp.Discord}),"partial restores open only selected applications");

            var s=Sample();
            var first=s.Windows.First(); var last=s.Windows.Last();
            Media.Reorder(s,last,Layer.Front);
            Check(s.Windows[0]==last && s.Windows.Count==2,"bring to front records z-order");
            Media.Reorder(s,last,Layer.Back);
            Check(s.Windows[0]==first && s.Windows.Count==2,"send to back");
            var reverse=Sample(); reverse.Windows.Reverse();
            var plan=RestorePlan.Make(s,s.Windows,reverse,false);
            Check(plan.Before(reverse).Windows[0].Handle==8,"undo retains live stacking order");
            var lib=new Library { Reopen=false, LaunchDisplay="left", PairStyle=PairStyle.Stacked };
            lib.Layouts.Add(s);
            string path=Path.GetFullPath("build/media-test.json");
            lib.Save(path);
            var again=Library.Load(path);
            Check(!again.Reopen && again.PairStyle==PairStyle.Stacked && again.LaunchDisplay=="left" &&
                again.Layouts[0].Windows[0].Handle==7,"save launch preferences and layer order");
        }
    }
}
