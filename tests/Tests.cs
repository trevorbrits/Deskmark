using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Deskmark
{
    static partial class Tests
    {
        static int failures, count;
        static void Check(bool ok, string name)
        {
            ++count;
            if (!ok) { ++failures; Console.WriteLine("FAIL " + name); }
        }

        static Display Screen(string key, string id, int x, int y, int width, int height)
        {
            return new Display { Key=key, Id=id, Bounds=new Box(x,y,width,height+40),
                Work=new Box(x,y,width,height), Primary=x==0 && y==0 };
        }

        static Slot App(long h, string title)
        {
            return new Slot { App="Editor", Class="EditMain", Title=title, Handle=h,
                Device="DISPLAY1", Pid=81, Start=25, Rect=new Box(20,40,600,400) };
        }

        static Layout Sample()
        {
            var l = new Layout { Name="Projects", Id="abc" };
            l.Displays.Add(Screen("DISPLAY1","main",0,0,2000,1000));
            l.Displays.Add(Screen("DISPLAY2","left",-1200,-250,1200,1800));
            l.Windows.Add(App(7,"Draft"));
            l.Windows.Add(App(8,"Notes"));
            l.Windows[1].Device="DISPLAY2";
            l.Windows[1].Rect=new Box(-1100,-100,800,500);
            return l;
        }

        static void MatchWindows()
        {
            var saved=Sample().Windows;
            var live=new List<Slot> { App(8,"Draft"),App(7,"Other") };
            var pairs=Planner.Match(saved,live);
            Check(pairs.Count==2 && pairs[saved[1]].Handle==8 && pairs[saved[0]].Handle==7,
                "reserve live handles before matching changed titles");
            live=new List<Slot> { App(14,"Notes"),App(15,"Reopened") };
            pairs=Planner.Match(saved,live);
            Check(pairs.Count==2 && pairs[saved[0]].Handle==15 && pairs[saved[1]].Handle==14,
                "reopened windows match by title before unique remainder");
            live.RemoveAt(0);
            Check(Planner.Match(saved,live).Count==0,"do not guess which of two missing documents is open");
            live[0].Handle=7; live[0].Start=90;
            Check(Planner.Match(saved,live).Count==0,"stale process and handle reuse");
            live[0].Title="Notes"; live[0].App="Other";
            Check(Planner.Match(saved,live).Count==0,"different executable, same title");
            live[0].App="Editor";
            Check(Planner.Match(saved,live).Count==1,"never assign one live window twice");
        }

        static void Screens()
        {
            var a=Sample();
            var b=new List<Display> { Screen("DISPLAY2","main",0,0,1000,500),
                Screen("DISPLAY1","left",1000,0,1200,1800) };
            var map=Planner.Map(a.Displays,b);
            Check(map.Count==2 && map["DISPLAY1"]==b[0] && map["DISPLAY2"]==b[1],
                "hardware identity survives swapped display numbers");
            Check(Planner.Project(a.Windows[1].Rect,a.Displays[1],b[1]).Equals(new Box(1100,150,800,500)),
                "negative origin and repositioned portrait monitor");
            Check(Planner.Project(a.Windows[0].Rect,a.Displays[0],b[0]).Equals(new Box(10,20,300,200)),
                "scale to changed working area");
            var snap=new Box(-8,0,1016,1008);
            Check(Planner.Project(snap,a.Displays[0],a.Displays[0]).Equals(snap),"preserve invisible snap borders");
            b[1].Id="different";
            Check(Planner.Map(a.Displays,b).Count==1,"do not send missing screens to a reused display number");
            var pick=a.Select(new [] {a.Windows[1]});
            Check(pick.Displays.Count==1 && pick.Displays[0].Key=="DISPLAY2" && pick.Windows.Count==1 &&
                  a.Windows.Count==2,"saving one monitor leaves the source intact");
        }

        static void Recovery()
        {
            var lib=new Library();
            var a=Sample();
            var b=Sample(); b.Id="def"; b.Name="Writing";
            lib.Layouts.AddRange(new [] {a,b});
            var one=a.Displays.Take(1).ToList();
            var two=a.Displays.AsEnumerable().Reverse().ToList();
            lib.Remember(a,one);
            lib.Remember(b,two);
            Check(lib.Preferred(one)==a && lib.Preferred(a.Displays)==b,"independent preferences by monitor set, order independent");
            lib.Remember(a,a.Displays);
            Check(lib.Preferred(two)==a,"last applied layout wins");
            var other=new [] { Screen("DISPLAY1","third",0,0,2000,1000) }.ToList();
            Check(lib.Preferred(other)==null,"unknown dock has no preference");
            lib.Forget(a);
            Check(lib.Layouts.Count==1 && lib.Preferred(two)==null && lib.Preferred(one)==null,"delete clears recovery references");
            var wake=new RecoveryTimer();
            Check(!wake.Ready(10000,"a"),"startup alone never triggers a move");
            wake.Signal(10000);
            Check(!wake.Ready(11000,"a") && !wake.Ready(13500,"b") && !wake.Ready(14500,"b"),"wait through changing hardware");
            wake.Signal(15000);
            Check(!wake.Ready(16000,"b") && wake.Ready(24000,"b") && !wake.Ready(34000,"b"),"recover only once after a burst");
            wake.Signal(35000); wake.Cancel();
            Check(!wake.Ready(45000,"b"),"manual action cancels queued recovery");
        }

        static void Storage()
        {
            var path=Path.GetFullPath("build/library-test.json");
            foreach (var file in new [] {path,path+".bak"}) if (File.Exists(file)) File.Delete(file);
            var lib=new Library(); var a=Sample(); lib.Layouts.Add(a); lib.Remember(a,a.Displays);
            a.Windows[0].Title="Résumé \u2014 \u4e2d\u6587";
            a.Windows[0].Start=638699081527364231L;
            lib.Save(path);
            var back=Library.Load(path);
            Check(back.Preferred(a.Displays)!=null && back.Layouts[0].Windows[0].Start==638699081527364231L &&
                back.Layouts[0].Windows[0].Title==a.Windows[0].Title,"round-trip unicode, identity and auto recovery");
            lib.Auto=false; lib.Save(path);
            Check(!Library.Load(path).Auto,"replacing settings persists");
            File.WriteAllText(path,"{ broken");
            Check(Library.Load(path).Preferred(a.Displays)!=null,"recover previous complete file after corruption");
            foreach(var bad in Directory.GetFiles(Path.GetDirectoryName(path),"library-test.json.*.bad")) File.Delete(bad);
        }

        [STAThread]
        public static int Main(string[] args)
        {
            if(args.Contains("steamcheck")) {
                var games=SteamLibrary.Scan();
                Console.WriteLine("{0} installed entries on {1} drives, {2} unique IDs.",games.Count,
                    games.Select(g=>g.Drive).Distinct().Count(),games.Select(g=>g.Id).Distinct().Count());
                foreach(var drive in games.GroupBy(g=>g.Drive)) Console.WriteLine("{0} {1} entries",drive.Key,drive.Count());
                Console.WriteLine("{0} currently running",SteamLibrary.Running(games.Select(g=>g.Id)).Count);
                return 0;
            }
            if(args.Contains("checkkeys")) {
                Console.WriteLine("Ctrl+Alt+1 Windows error = {0}, Ctrl+Alt+2 Windows error = {1}",Probe(3,0x31),Probe(3,0x32));
                Console.WriteLine("Ctrl+Alt+Y Windows error = {0}, Ctrl+Alt+D Windows error = {1}",Probe(3,'Y'),Probe(3,'D'));
                return 0;
            }
            if(args.Contains("shortcuttest")) { NativeShortcuts(); Console.WriteLine("{0} checks, {1} failed",count,failures); return failures; }
            if(args.Contains("probe")) { System.Windows.Forms.Application.Run(new TestForm()); return 0; }
            try {
                MatchWindows(); Screens(); Recovery(); Storage(); Actions(); MediaTests();
                ShortcutTests(); ShortcutUI();
                CustomizationUI();
                DarkModeUI();
                GamingUI(args.Contains("desktop"));
                SteamTests();
                if(args.Contains("desktop")) NativeShortcuts();
                if(args.Contains("desktop")) NativeQuickLaunch();
                RunNative(args.Contains("desktop"));
                RunUI(args.Contains("desktop"));
            } catch(Exception ex) { Console.WriteLine(ex); return 2; }
            Console.WriteLine("{0} checks, {1} failed",count,failures);
            return failures==0 ? 0 : 1;
        }
        static partial void RunNative(bool desktop);
        static partial void RunUI(bool desktop);
    }
}
