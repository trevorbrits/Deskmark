using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Deskmark
{
    sealed partial class Shell
    {
        internal Func<List<SteamGame>> ReadSteam=SteamLibrary.Scan;
        List<SteamGame> steamGames;
        bool steamMode;
        int steamRequest;
        uint preferredGame;

        void WireSteam()
        {
            Btn("SteamTab").Click+=delegate { ChooseSource(true); };
            Btn("FileTab").Click+=delegate { ChooseSource(false); };
            Btn("SteamRefresh").Click+=delegate { ScanSteam(); };
            var search=Get<TextBox>("SteamSearch");
            var list=Get<ListBox>("SteamList");
            search.TextChanged+=delegate {
                Show(Label("SteamPlaceholder"),search.Text.Length==0);
                if(steamMode && steamGames!=null) FilterSteam();
            };
            search.PreviewKeyDown+=(s,e)=>{
                if(e.Key!=Key.Down || list.Items.Count==0) return;
                if(list.SelectedIndex<0) list.SelectedIndex=0;
                list.ScrollIntoView(list.SelectedItem);
                list.UpdateLayout();
                var item=list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex) as ListBoxItem;
                if(item!=null) item.Focus();
                e.Handled=true;
            };
            list.SelectionChanged+=delegate {
                if(!steamMode) return;
                var chosen=list.SelectedItem as SteamGame;
                Btn("Confirm").IsEnabled=chosen!=null;
                if(chosen!=null) {
                    preferredGame=chosen.Id;
                    Label("Problem").Text="";
                }
            };
        }

        void PrepareSteam(GameRule existing)
        {
            steamMode=false;
            steamGames=null;
            preferredGame=existing==null?0:existing.SteamId;
            Get<ListBox>("SteamList").ItemsSource=null;
            Get<TextBox>("SteamSearch").Clear();
            ChooseSource(existing==null || existing.SteamId!=0);
        }

        void ChooseSource(bool steam)
        {
            steamMode=steam;
            Show(Get<StackPanel>("SteamPicker"),steam);
            Show(Get<StackPanel>("FilePicker"),!steam);
            foreach(string name in new [] {"SteamTab","FileTab"}) {
                bool selected=steam==(name=="SteamTab");
                Btn(name).Background=Ink(selected?currentTheme.Selected:currentTheme.Card);
                Btn(name).Foreground=Ink(selected?currentTheme.Deep:currentTheme.Body);
                Btn(name).BorderBrush=Ink(selected?currentTheme.Accent:currentTheme.Line);
            }
            Label("Problem").Text="";
            Label("Detail").Text=steam?"Choose an installed game and its layout.":"Choose a running game or browse for its .exe file.";
            if(!steam) {
                steamRequest++;
                Btn("Confirm").IsEnabled=true;
                Get<ComboBox>("GameRunning").Focus();
                return;
            }
            if(steamGames==null) ScanSteam();
            else FilterSteam();
            Get<TextBox>("SteamSearch").Focus();
        }

        void ScanSteam()
        {
            int request=++steamRequest;
            steamGames=null;
            Get<ListBox>("SteamList").ItemsSource=null;
            Btn("Confirm").IsEnabled=false;
            Btn("SteamRefresh").IsEnabled=false;
            Label("SteamCount").Text="";
            Label("SteamEmpty").Text="Reading Steam libraries…";
            Show(Label("SteamEmpty"),true);
            // A sleeping or disconnected library drive must not block the editor.
            Task.Run(ReadSteam).ContinueWith(task=>{
                var result=task.Status==TaskStatus.RanToCompletion?task.Result:null;
                if(task.IsFaulted) System.Diagnostics.Trace.WriteLine(task.Exception.GetBaseException().Message);
                if(View.Dispatcher.HasShutdownStarted) return;
                View.Dispatcher.BeginInvoke(new Action(()=>{
                    if(request!=steamRequest || !steamMode || !DialogOpen ||
                        Get<StackPanel>("GameEditor").Visibility!=Visibility.Visible) return;
                    Btn("SteamRefresh").IsEnabled=true;
                    steamGames=result??new List<SteamGame>();
                    if(editingGame!=null && editingGame.SteamId!=0 && !steamGames.Any(g=>g.Id==editingGame.SteamId))
                        steamGames.Insert(0,new SteamGame {Id=editingGame.SteamId,Name=editingGame.SteamName,
                            Folder=editingGame.SteamFolder,Offline=true});
                    FilterSteam();
                }));
            });
        }

        void FilterSteam()
        {
            string query=Get<TextBox>("SteamSearch").Text.Trim();
            var list=Get<ListBox>("SteamList");
            var matches=steamGames.Where(g=>g.Name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0 ||
                g.Id.ToString()==query).ToList();
            list.ItemsSource=matches;
            var selected=matches.FirstOrDefault(g=>g.Id==preferredGame);
            if(selected==null && query.Length>0 && matches.Count==1) selected=matches[0];
            list.SelectedItem=selected;
            if(matches.Count>0) list.ScrollIntoView(selected??matches[0]);
            Btn("Confirm").IsEnabled=selected!=null;
            Show(Label("SteamEmpty"),matches.Count==0);
            Label("SteamEmpty").Text=steamGames.Count==0?
                "No installed Steam games found. Connect your library drive and refresh, or choose App or file.":"No games match your search.";
            int total=steamGames.Count(g=>!g.Offline);
            Label("SteamCount").Text=selected!=null && selected.Offline?"Saved game · Drive or installation unavailable":
                query.Length>0?matches.Count+(matches.Count==1?" match":" matches"):total+" installed";
        }
    }
}
