using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Deskmark
{
    static partial class Tests
    {
        static void GamingUI(bool desktop)
        {
            var live=Example();
            var library=new Library {DarkMode=true};
            var work=library.Create("Work",live,live.Windows);
            var play=library.Create("Game night",live,live.Windows);
            var ui=new Shell(library,live);
            ui.ReadSteam=()=>new List<SteamGame>();
            var path=Path.GetFullPath("build/games.json");
            ui.Write=()=>library.Save(path);
            Func<string,Button> button=n=>(Button)ui.View.FindName(n);
            Check(button("Gaming")!=null,"gaming mode is accessible from the sidebar");
            Check(button("Deck")!=null,"Stream Deck setup is accessible in Deskmark");
            if(button("Gaming")==null || button("Deck")==null) return;
            Click(button("Gaming"));
            Render(ui,"gaming",940,680);
            Click(button("AddGame"));
            Check(button("SteamTab")!=null && ui.View.FindName("SteamSearch")!=null && ui.View.FindName("SteamList")!=null,
                "Add game offers searchable Steam library");
            Click(button("FileTab"));
            var file=(TextBox)ui.View.FindName("GameFile");
            var layout=(ComboBox)ui.View.FindName("GameLayout");
            file.Text="unknown.exe";
            layout.SelectedIndex=1;
            Click(button("Confirm"));
            Check(ui.DialogOpen,"game picker rejects an unknown executable");
            file.Text=Path.GetFullPath("build/DeskmarkProbe.exe");
            Render(ui,"game-rule",820,580);
            Click(button("Confirm"));
            var loaded=Library.Load(path);
            Check(loaded.Games.Single().LayoutId==play.Id && loaded.Games[0].ReturnOnExit,"a rule references its layout by ID and defaults to restoring");
            loaded.Layouts[1].Name="Renamed";
            Check(loaded.Games.Single().LayoutId==loaded.Layouts[1].Id,"rename leaves rule attached");
            loaded.Forget(loaded.Layouts[1]);
            Check(loaded.Games.Count==0,"forgetting a layout drops associated rules");
            loaded=Library.Load(path);
            Check(loaded.Layouts.Count==2 && loaded.Layouts[0].Id==work.Id && loaded.Layouts[1].Id==play.Id &&
                File.ReadAllText(path).Contains("DeskmarkProbe.exe"),"game and selected layout persist together");
            if(ui.DialogOpen) Click(button("Cancel"));
            Click(button("Deck"));
            Render(ui,"deck",820,580);
            Check(ui.DialogOpen,"Stream Deck instructions open");
            Click(button("Cancel"));
            Click(button("Gaming"));
            Click(button("AddGame"));
            Click(button("FileTab"));
            file.Text=library.Games[0].File;
            Click(button("Confirm"));
            Check(ui.DialogOpen && library.Games.Count==1,"duplicate game rejected");
            Click(button("Cancel"));
            Click(button("Gaming"));
            var list=(Panel)ui.View.FindName("GameList");
            Render(ui,"gaming-list",820,580);
            Click((Button)list.Children[0]);
            Check(layout.SelectedIndex==1 && (string)layout.SelectedItem==play.Name,"edit game shows the correct layout name");
            layout.SelectedIndex=0;
            ((CheckBox)ui.View.FindName("ReturnOnExit")).IsChecked=false;
            Click(button("Confirm"));
            Check(library.Games.Single().LayoutId==work.Id && !Library.Load(path).Games[0].ReturnOnExit,"edit persists layout and return option");
            Click(button("Gaming"));
            Click((Button)list.Children[0]);
            Click(button("RemoveGame"));
            Click(button("Confirm"));
            Check(library.Games.Count==0 && library.Layouts.Count==2,"remove rule without deleting layouts");
            var rule=new GameRule {File="probe.exe"};
            var watch=new GameWatch();
            var running=new HashSet<string> {rule.File};
            var rules=new [] {rule};
            bool end;
            Check(watch.Next(rules,running,null,out end)==null && watch.Next(rules,running,null,out end)==rule,
                "wait for stable game start");
            watch.Suppress(rule.File);
            Check(watch.Next(rules,running,null,out end)==null && watch.Next(rules,running,null,out end)==null,"manual stop suppresses restart");
            running.Clear();
            watch.Next(rules,running,rule.File,out end);
            Check(!end,"ignore a momentary process gap");
            watch.Next(rules,running,rule.File,out end);
            Check(end,"two absent checks end the game");
            string pipeName="Deskmark.tests."+Guid.NewGuid().ToString("N");
            using(var host=new Host(library,path))
            using(var server=desktop?new DeckServer(pipeName,host.DeckCommand):null) {
                Func<string,DeckReply> send=command=>desktop?SendKey(pipeName,command):host.DeckCommand(command);
                var result=send("list");
                Check(result!=null && result.ok && result.layouts.Length==2 && result.apps.Length==2 && result.layouts[1].name==play.Name,
                    "plugin receives layout and app choices");
                var blocked=send("launch:unknown.exe");
                Check(blocked!=null && !blocked.ok && !host.DeckCommand("layout:stale").ok &&
                    !host.DeckCommand("undo").ok,"unknown actions, raw paths and stale IDs are rejected");
                Click((Button)host.UI.View.FindName("Gaming"));
                Check(!host.DeckCommand("layout:"+play.Id).ok,"Stream Deck leaves active editors alone");
            }
        }

        static DeckReply SendKey(string pipe,string command)
        {
            var task=Task.Run(()=>DeckLink.Request(pipe,command));
            for(int i=0;i<100 && !task.IsCompleted;i++) Pump(40);
            return task.IsCompleted?task.Result:null;
        }

        static void NativeGaming(Slot window)
        {
            var live=Desktop.Capture();
            var source=live.Displays.Single(d=>d.Key==window.Device);
            var to=Media.Destination(live.Displays,"");
            var library=new Library {Hotkeys=false,Auto=false,Reopen=false};
            var target=Media.PositionAt(window,source,to,Position.Center);
            var layout=library.Create("Game",live,new [] {target});
            var home=library.Create("Home",live,new [] {window});
            var gameFile=Path.GetFullPath("build/DeskmarkProbe.exe");
            library.Games.Add(new GameRule {File=gameFile,LayoutId=layout.Id});
            string pipe="Deskmark.tests."+Guid.NewGuid().ToString("N");
            using(var host=new Host(library,Path.GetFullPath("build/game-runtime.json")))
            using(var server=new DeckServer(pipe,host.DeckCommand)) {
                host.Start(true);
                Func<Slot> current=()=>Desktop.Capture().Windows.Single(w=>Planner.SameWindow(w,window));
                using(var child=Process.Start(new ProcessStartInfo(gameFile) {UseShellExecute=false})) {
                    try {
                        Pump(4850);
                        Check(host.DeckCommand("list").active && current().Rect.Equals(target.Rect),
                            "game process starts its assigned layout on a real monitor");
                        Check(Desktop.Capture().Windows.Any(w=>w.Pid==child.Id && w.Rect.Equals(new Box(60,80,450,350))),
                            "game window itself was not moved");
                    } finally {
                        if(!child.HasExited) { child.CloseMainWindow(); child.WaitForExit(2000); }
                    }
                }
                Pump(4650);
                Check(!host.DeckCommand("list").active && current().Rect.Equals(window.Rect) &&
                    library.Preferred(live.Displays)==home,"game exit returns original geometry and preserves wake layout");
                var first=SendKey(pipe,"game:"+layout.Id);
                Pump(900);
                Check(first!=null && first.ok && first.active && current().Rect.Equals(target.Rect),"gaming key starts a manual session");
                var second=SendKey(pipe,"game:"+layout.Id);
                Pump(900);
                Check(second!=null && second.ok && !second.active && current().Rect.Equals(window.Rect),"gaming key ends a manual session");
                var restored=SendKey(pipe,"layout:"+layout.Id);
                Pump(850);
                Check(restored!=null && restored.ok && current().Rect.Equals(target.Rect),"layout key works when hotkeys are disabled");
                var undo=SendKey(pipe,"undo");
                Pump(850);
                Check(undo!=null && undo.ok && current().Rect.Equals(window.Rect),"undo key restores the previous window");
                var simulated=new HashSet<uint> {103};
                host.SteamActivity=ids=>new HashSet<uint>(ids.Where(simulated.Contains));
                library.Games.Clear();
                library.Games.Add(new GameRule {SteamId=103,SteamName="Night Shift",LayoutId=layout.Id,
                    SteamFolder=Path.GetFullPath("build/sample steam/Other Library/steamapps/common/Night")});
                host.CheckGames(); host.CheckGames(); Pump(900);
                Check(host.DeckCommand("list").active && current().Rect.Equals(target.Rect),
                    "simulated Steam activity applies the chosen layout to a real window");
                simulated.Clear();
                host.CheckGames(); host.CheckGames(); Pump(900);
                Check(!host.DeckCommand("list").active && current().Rect.Equals(window.Rect),
                    "simulated Steam exit returns that window to its previous position");
            }
        }
    }
}
