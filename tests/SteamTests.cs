using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;

namespace Deskmark
{
    static partial class Tests
    {
        static string VdfQuote(string text)
        {
            return "\""+text.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
        }

        static void InstallSample(string root,uint id,string name,string folder,int flags=4,bool installed=true)
        {
            string apps=Path.Combine(root,"steamapps");
            Directory.CreateDirectory(apps);
            if(installed) Directory.CreateDirectory(Path.Combine(apps,"common",folder));
            File.WriteAllText(Path.Combine(apps,"appmanifest_"+id+".acf"),
                "\"AppState\" {\"appid\" \""+id+"\" \"Name\" "+VdfQuote(name)+"\n\"installdir\" "+VdfQuote(folder)+
                " \"StateFlags\" \""+flags+"\" \"UserConfig\" { \"name\" \"Ignore this nested value\" } }");
        }

        static void SteamTests()
        {
            string root=Path.GetFullPath("build/sample steam");
            string second=Path.Combine(root,"Other Library"),third=Path.Combine(root,"Extra");
            InstallSample(root,101,"The Last Harbor","Harbor",6);
            InstallSample(root,102,"Tidal Circuit","Tidal");
            InstallSample(second,103,"Night Shift","Night");
            InstallSample(second,104,"Café \"Racer\"","Racer");
            InstallSample(third,105,"Echo Valley","Echo");
            InstallSample(third,102,"Duplicate","Duplicate");
            InstallSample(root,228980,"Steamworks Common Redistributables","Shared");
            InstallSample(root,200,"Uninstalled","Deleted",4,false);
            InstallSample(root,201,"Still downloading","downloading",2);
            InstallSample(root,202,"Unsafe","..",4,false);
            File.WriteAllText(Path.Combine(root,"steamapps","appmanifest_500.acf"),"\"AppState\" {\"appid\" \"500\"");
            File.WriteAllText(Path.Combine(root,"steamapps","libraryfolders.vdf"),
                "\"LibraryFolders\" { // old + modern entries\n \"0\" { \"path\" "+VdfQuote(root)+" } "+
                "\"1\" { \"path\" "+VdfQuote(second)+" \"apps\" {\"103\" \"1\"} } \"2\" "+VdfQuote(third)+
                " \"3\" { \"path\" "+VdfQuote(Path.Combine(root,"Absent"))+" } }");
            var catalog=SteamLibrary.Scan(new [] {root,root});
            Check(catalog.Count==5 && catalog.Select(g=>g.Id).Distinct().Count()==5,"scan modern and legacy Steam libraries, skip stale, malformed and duplicate entries");
            Check(catalog[0].Name=="Café \"Racer\"" && catalog[1].Name=="Echo Valley","preserve Unicode and escaped quotes, sort by title");
            Check(catalog.Single(g=>g.Id==103).Folder==Path.Combine(second,"steamapps","common","Night"),"game path comes from its own manifest library");

            var lib=new Library {DarkMode=true,ThemeName="Sky"};
            var live=Example();
            var first=lib.Create("Gaming",live,live.Windows);
            var secondLayout=lib.Create("Music and chat",live,live.Windows);
            lib.Games.Add(new GameRule {File=Path.GetFullPath("build/DeskmarkProbe.exe"),LayoutId=first.Id});
            var ui=new Shell(lib,live);
            string settings=Path.GetFullPath("build/steam-rules.json");
            ui.Write=()=>lib.Save(settings);
            ui.ReadSteam=()=>catalog.ToList();
            Func<string,Button> button=n=>(Button)ui.View.FindName(n);
            var list=(ListBox)ui.View.FindName("SteamList");
            var search=(TextBox)ui.View.FindName("SteamSearch");
            var layout=(ComboBox)ui.View.FindName("GameLayout");
            Action wait=()=>{
                for(int i=0;i<50 && !button("SteamRefresh").IsEnabled;i++) Pump(20);
                Check(button("SteamRefresh").IsEnabled,"Steam library finishes loading");
            };
            Action add=()=>{Click(button("Gaming")); Click(button("AddGame")); wait();};
            add();
            Check(list.Items.Count==5 && !button("Confirm").IsEnabled,"new rule requires a Steam game choice");
            search.Text="  nIGHt ";
            Check(list.Items.Count==1 && ((SteamGame)list.SelectedItem).Id==103,"Steam search ignores case and trims spaces");
            search.Text="no result";
            Check(list.Items.Count==0 && !button("Confirm").IsEnabled,"filtering out a selection prevents an accidental save");
            search.Clear();
            list.SelectedIndex=2;
            layout.SelectedIndex=1;
            ((CheckBox)ui.View.FindName("ReturnOnExit")).IsChecked=false;
            Render(ui,"steam",820,580);
            Click(button("Confirm"));
            var loaded=Library.Load(settings);
            var game=loaded.Games.Single(g=>g.SteamId==103);
            Check(game.Title=="Night Shift" && game.File==null && !game.ReturnOnExit && game.LayoutId==secondLayout.Id &&
                loaded.Games.Count==2 && loaded.Games[0].File==lib.Games[0].File,"save Steam game and existing executable rule together");
            Check(game.Owns(Path.Combine(game.SteamFolder,"bin","game.exe")) &&
                !game.Owns(game.SteamFolder+" Plus\\game.exe") && !game.Owns(null),"protect games in nested folders with a directory boundary");
            var games=new [] {game};
            var running=GameWatch.Running(games,ids=>new HashSet<uint> {103});
            var watch=new GameWatch();
            bool ended;
            watch.Next(games,running,null,out ended);
            Check(watch.Next(games,running,null,out ended)==game,"Steam ID starts its rule without finding an exe");
            var stopped=GameWatch.Running(games,ids=>new HashSet<uint> {104});
            watch.Next(games,stopped,game.Key,out ended);
            watch.Next(games,stopped,game.Key,out ended);
            Check(ended,"finishing the assigned Steam game ends the session even when a different game runs");
            add();
            search.Text="103";
            Click(button("Confirm"));
            Check(ui.DialogOpen && lib.Games.Count==2 && ((TextBlock)ui.View.FindName("Problem")).Text.Contains("already"),"duplicate Steam rule blocked");
            Click(button("Cancel"));
            Click(button("Gaming"));
            var panel=(Panel)ui.View.FindName("GameList");
            Click((Button)panel.Children[1]); wait();
            Check(((SteamGame)list.SelectedItem).Id==103 && layout.SelectedIndex==1,"editing reselects the same game and layout");
            ui.ReadSteam=()=>new List<SteamGame>();
            Click(button("SteamRefresh")); wait();
            Check(((SteamGame)list.SelectedItem).Offline,"offline edit preserves its existing selection");
            Click(button("Cancel"));
            add();
            Check(list.Items.Count==0 && !button("Confirm").IsEnabled,"unavailable library offers manual fallback");
            ui.ReadSteam=()=>catalog.ToList();
            Click(button("SteamRefresh")); wait();
            Check(list.Items.Count==5,"refresh picks up reconnected drives");
            Click(button("FileTab"));
            Check(button("Confirm").IsEnabled && ((System.Windows.FrameworkElement)ui.View.FindName("FilePicker")).Visibility==System.Windows.Visibility.Visible,
                "manual picker still available");
            Click(button("Cancel"));
        }
    }
}
