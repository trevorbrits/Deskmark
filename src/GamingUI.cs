using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Deskmark
{
    sealed partial class Shell
    {
        public Func<Layout,bool> ToggleGame=layout=>false;
        public Func<bool> DeckReady=()=>false;
        string activeGame;
        GameRule editingGame;

        public void GameStatus(string name)
        {
            activeGame=name;
            Label("GameBadge").Text=name==null?"Gaming mode":"Gaming · On";
            Btn("Gaming").ToolTip=name==null?"Set up gaming mode":"Playing · "+name;
            if(name==null) Btn("Gaming").ClearValue(Control.BackgroundProperty);
            else Btn("Gaming").Background=Ink(currentTheme.Selected);
        }

        void WireGaming()
        {
            WireSteam();
            Btn("Gaming").Click+=delegate { GamingDialog(); };
            Btn("AddGame").Click+=delegate { EditGame(null); };
            Btn("GameNow").Click+=delegate {
                var layout=library.Layouts.ElementAtOrDefault(Get<ComboBox>("ManualLayout").SelectedIndex);
                Dismiss();
                if(!ToggleGame(layout)) Status("Could not switch. Open matching windows and check your monitors.",true);
            };
            Get<TextBox>("GameFile").TextChanged+=delegate { Label("Problem").Text=""; };
            Check("DetectGames").Click+=delegate {
                bool previous=library.DetectGames;
                library.DetectGames=Check("DetectGames").IsChecked==true;
                try { Write(); }
                catch(Exception ex) {
                    Check("DetectGames").IsChecked=library.DetectGames=previous;
                    Label("Problem").Text=ex.Message;
                    return;
                }
                LibraryChanged();
            };
            Btn("BrowseGame").Click+=delegate {
                var picker=new OpenFileDialog {Title="Choose the game executable",Filter="Applications|*.exe;*.lnk",
                    CheckFileExists=true,DereferenceLinks=true};
                try {
                    if(picker.ShowDialog(View)==true) {
                        Get<ComboBox>("GameRunning").SelectedIndex=0;
                        Get<TextBox>("GameFile").Text=picker.FileName;
                    }
                } catch(Exception ex) { Label("Problem").Text=ex.Message; }
            };
            Btn("RemoveGame").Click+=delegate {
                var rule=editingGame;
                Prompt("Remove game","Stop watching this game? Your layout and the game will stay in place.",
                    "Remove",null,unused=>SaveGame(rule,null));
            };
            Btn("Deck").Click+=delegate {
                Prompt("Stream Deck","Control Deskmark from a key on your Elgato Stream Deck.","Done",null,unused=>null);
                bool ready=DeckReady();
                Label("DeckState").Text=ready?"Plugin connected":"Waiting for the plugin";
                Label("DeckHelp").Text=ready?"Restore layouts, toggle gaming mode, open Quick Launch apps or undo the last move.":
                    "Install the Deskmark .streamDeckPlugin package and open Stream Deck. Reopen this panel to check the connection.";
                Show(Get<StackPanel>("DeckPanel"),true);
                Show(Btn("Cancel"),false);
                Btn("Confirm").Focus();
            };
        }

        public void GamingDialog()
        {
            bool active=activeGame!=null, any=library.Layouts.Count>0;
            Prompt("Gaming mode",!active && !any?"Save a layout first to set up gaming mode.":
                "Arrange open windows for play. Starting manually lets you return to their previous positions when you finish.",
                "Done",null,unused=>null);
            var manual=Get<ComboBox>("ManualLayout");
            manual.ItemsSource=library.Layouts.Select(l=>l.Name).ToArray();
            manual.SelectedIndex=library.Layouts.IndexOf(saved??library.Layouts.FirstOrDefault());
            Show(manual,!active);
            Label("SessionLabel").Text=active?"Active · "+activeGame:"Start manually";
            Btn("GameNow").Content=active?"End gaming mode":"Start";
            Btn("GameNow").IsEnabled=active || any;
            Btn("AddGame").IsEnabled=any;
            Check("DetectGames").IsChecked=library.DetectGames;
            var panel=Get<StackPanel>("GameList");
            panel.Children.Clear();
            foreach(var rule in library.Games) {
                var l=library.Layouts.FirstOrDefault(item=>item.Id==rule.LayoutId);
                if(l==null) continue;
                var content=new DockPanel();
                var edit=Text("Edit",12,currentTheme.Deep,true);
                AddDocked(content,edit,Dock.Right,32);
                var labels=new StackPanel();
                labels.Children.Add(Text(rule.Title,14,currentTheme.Body,true));
                labels.Children.Add(Text((rule.SteamId==0?"":"Steam · ")+l.Name+" · "+(rule.ReturnOnExit?"Restore on exit":"Keep layout"),12,currentTheme.Muted));
                content.Children.Add(labels);
                var entry=Option(false,content);
                entry.ToolTip=rule.SteamId==0?rule.File:rule.SteamName+" · Steam "+rule.SteamId+"\n"+rule.SteamFolder;
                entry.Click+=delegate { EditGame(rule); };
                panel.Children.Add(entry);
            }
            Show(Label("NoGames"),panel.Children.Count==0);
            Show(Get<StackPanel>("GamePanel"),true);
            Show(Btn("Cancel"),false);
            Btn("Confirm").Focus();
        }

        void EditGame(GameRule existing)
        {
            editingGame=existing;
            var file=Get<TextBox>("GameFile");
            var layout=Get<ComboBox>("GameLayout");
            Prompt(existing==null?"Add game":"Edit game","Choose a game and its layout for play.",
                existing==null?"Add game":"Save",null,unused=>{
                    var choice=library.Layouts.ElementAtOrDefault(layout.SelectedIndex);
                    if(choice==null) return "Choose a layout.";
                    var next=new GameRule {LayoutId=choice.Id,ReturnOnExit=Check("ReturnOnExit").IsChecked==true};
                    if(steamMode) {
                        var game=Get<ListBox>("SteamList").SelectedItem as SteamGame;
                        if(game==null) return "Select an installed Steam game first.";
                        next.SteamId=game.Id;
                        next.SteamName=game.Name;
                        next.SteamFolder=game.Folder;
                    } else {
                        string path=file.Text.Trim().Trim('"');
                        if(!QuickApp.IsExecutable(path)) return "Choose an existing game .exe file.";
                        next.File=Path.GetFullPath(path);
                    }
                    if(library.Games.Any(g=>g!=existing && (string.Equals(g.Key,next.Key,StringComparison.OrdinalIgnoreCase) ||
                        g.Owns(next.File) || next.Owns(g.File))))
                        return "This game already has a layout. Edit it in Gaming mode.";
                    return SaveGame(existing,next);
                });
            file.Text=existing==null?"":existing.File??"";
            file.CaretIndex=file.Text.Length;
            RunningChoices(Get<ComboBox>("GameRunning"),(path,title)=>{file.Text=path; file.CaretIndex=path.Length;});
            layout.ItemsSource=library.Layouts.Select(l=>l.Name).ToArray();
            layout.SelectedIndex=existing==null?library.Layouts.IndexOf(saved??library.Layouts.FirstOrDefault()):
                library.Layouts.FindIndex(l=>l.Id==existing.LayoutId);
            Check("ReturnOnExit").IsChecked=existing==null || existing.ReturnOnExit;
            Show(Btn("RemoveGame"),existing!=null);
            Show(Get<StackPanel>("GameEditor"),true);
            PrepareSteam(existing);
        }

        string SaveGame(GameRule existing,GameRule next)
        {
            var previous=library.Games;
            var updated=previous.ToList();
            if(next==null) updated.Remove(existing);
            else if(existing==null) updated.Add(next);
            else updated[updated.IndexOf(existing)]=next;
            library.Games=updated;
            try { Write(); }
            catch(Exception ex) { library.Games=previous; return "Could not save game. "+ex.Message; }
            LibraryChanged();
            Status(next==null?"Game removed.":library.DetectGames?"Gaming layout saved.":"Gaming layout saved. Detection is paused.");
            return null;
        }
    }
}
