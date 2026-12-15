using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Deskmark
{
    sealed class Theme
    {
        public readonly string Name, Paper, Rail, Canvas, Card, Selected, Accent, Deep, Body, Muted, Line;
        public readonly bool Dark;
        public string Warning { get { return Dark?"#FFBF80":"#944206"; } }
        public string Error { get { return Dark?"#FF9DAA":"#B22640"; } }
        public string Success { get { return Dark?"#72E6BF":"#137464"; } }

        Theme(string name,string paper,string rail,string canvas,string card,string selected,
            string accent,string deep,string body,string muted,string line,bool dark=false)
        {
            Dark=dark; Name=name; Paper=paper; Rail=rail; Canvas=canvas; Card=card; Selected=selected;
            Accent=accent; Deep=deep; Body=body; Muted=muted; Line=line;
        }

        public static readonly Theme[] All={
            new Theme("Lilac","#F6F4FF","#EBE8FC","#EDEBFB","#FDFCFF","#DAD5FF",
                "#5946D4","#41319D","#292544","#605C79","#D4CFEA"),
            new Theme("Sky","#EFF7FF","#DFEEFC","#E2EFFE","#F8FCFF","#C0E0FF",
                "#1566B4","#104A88","#18334F","#4A6580","#C2D9EE"),
            new Theme("Mint","#EFFAF4","#DDF2E8","#E1F4EC","#FAFFFC","#BDE9D8",
                "#08765F","#075A48","#16392F","#476B60","#BBDDD0"),
            new Theme("Rose","#FFF2F5","#FBE3EB","#FBE6EE","#FFFAFC","#F8CBDD",
                "#B02D62","#90224E","#462638","#7C5365","#EBC5D3"),
            new Theme("Honey","#FFF8E8","#FCECCD","#FBEFD7","#FFFCF5","#FBD99F",
                "#A94F0D","#843B0B","#402D1E","#745942","#E8D1AB")
        };
        static readonly Theme[] Night={
            new Theme("Lilac","#191828","#121221","#141325","#222137","#39345F",
                "#B4A5FF","#D5CCFF","#F3F1FF","#B9B6D5","#3E3C58",true),
            new Theme("Sky","#131E2D","#0D1623","#101A28","#1C2A3E","#223F60",
                "#83C3FF","#B8DEFF","#ECF5FF","#B0C6DD","#344961",true),
            new Theme("Mint","#122520","#0C1A18","#10201E","#19332F","#21483E",
                "#69DEBC","#ABF2DB","#E9FAF5","#ADD0C6","#33554F",true),
            new Theme("Rose","#281B26","#1D131C","#211721","#352433","#553047",
                "#FF99BE","#FFC2D9","#FFF0F6","#D7BACC","#593C50",true),
            new Theme("Honey","#252019","#1C1712","#201B15","#332C22","#523B21",
                "#FFC071","#FFE1B7","#FFF6E7","#D7C5AC","#554738",true)
        };

        public static Theme[] Options(bool dark) { return dark?Night:All; }
        public static Theme Find(string name,bool dark=false)
        {
            var choices=Options(dark);
            return choices.FirstOrDefault(t=>t.Name==name)??choices[0];
        }
    }

    sealed partial class Shell
    {
        Theme currentTheme;

        void ApplyTheme(Theme theme)
        {
            currentTheme=theme;
            var r=View.Resources;
            r["Paper"]=Ink(theme.Paper);
            r["Rail"]=Ink(theme.Rail);
            r["CanvasColor"]=Ink(theme.Canvas);
            r["Card"]=Ink(theme.Card);
            r["SelectedFill"]=Ink(theme.Selected);
            r["Accent"]=Ink(theme.Accent);
            r["Deep"]=Ink(theme.Deep);
            r["Body"]=Ink(theme.Body);
            r["Muted"]=Ink(theme.Muted);
            r["Line"]=Ink(theme.Line);
            r["OnAccent"]=Ink(theme.Dark?theme.Rail:"#FFFFFF");
            r["LogoTile"]=Ink(theme.Dark?"#FFFFFF":"#9EF0DB");
            r["Error"]=Ink(theme.Error);
            r["Hover"]=Ink(theme.Dark?"#14FFFFFF":"#0C29316D");
            r["Pressed"]=Ink(theme.Dark?"#24FFFFFF":"#1D192354");
            r["Overlay"]=Ink(theme.Dark?"#70040912":"#44202740");
            r["OffTrack"]=Ink(theme.Dark?"#596377":"#ABB2C3");
            Show(Get<FrameworkElement>("Moon"),!theme.Dark);
            Show(Get<FrameworkElement>("Sun"),theme.Dark);
            var toggle=Btn("ToggleDark");
            string hint=theme.Dark?"Switch to light mode":"Switch to dark mode";
            toggle.ToolTip=hint;
            AutomationProperties.SetName(toggle,hint);
        }

        void WireThemes()
        {
            Check("DarkMode").Click+=delegate {
                ApplyTheme(Theme.Find(currentTheme.Name,Check("DarkMode").IsChecked==true));
                ThemeChoices();
                Render();
            };
            Btn("ToggleDark").Click+=delegate {
                bool previous=library.DarkMode;
                library.DarkMode=!previous;
                try { Write(); }
                catch(Exception ex) {
                    library.DarkMode=previous;
                    Status("Could not save appearance. "+ex.Message,true);
                    return;
                }
                ApplyTheme(Theme.Find(library.ThemeName,library.DarkMode));
                LibraryChanged();
                Render();
                Status(currentTheme.Name+(currentTheme.Dark?" · Dark mode":" · Light mode"));
            };
        }

        void ThemeChoices()
        {
            var panel=Get<Panel>("Themes");
            panel.Children.Clear();
            foreach(var t in Theme.Options(currentTheme.Dark)) {
                var preview=new Grid { Height=32,Width=50,Background=Ink(t.Paper) };
                preview.Children.Add(new Border {Background=Ink(t.Selected),Width=15,HorizontalAlignment=HorizontalAlignment.Left});
                preview.Children.Add(new Border {Background=Ink(t.Accent),CornerRadius=new CornerRadius(2),Margin=new Thickness(20,6,5,18)});
                preview.Children.Add(new Border {Background=Ink(t.Line),CornerRadius=new CornerRadius(1),Margin=new Thickness(20,18,5,11)});
                preview.Children.Add(new Border {Background=Ink(t.Line),CornerRadius=new CornerRadius(1),Margin=new Thickness(20,24,14,5)});
                var label=Text(t.Name,12,t.Deep,true);
                label.HorizontalAlignment=HorizontalAlignment.Center;
                label.Margin=new Thickness(0,4,0,0);
                var button=new Button {Content=new StackPanel {Children={preview,label}}, Background=Ink(t.Card),
                    BorderThickness=new Thickness(2),Margin=new Thickness(2,0,2,0),Padding=new Thickness(1,6,1,5),
                    ToolTip="Preview "+t.Name};
                AutomationProperties.SetName(button,t.Name+" theme");
                button.Click+=delegate {
                    ApplyTheme(t);
                    UpdateThemeChoice();
                    Render();
                };
                panel.Children.Add(button);
            }
            UpdateThemeChoice();
        }

        void UpdateThemeChoice()
        {
            var panel=Get<Panel>("Themes");
            var choices=Theme.Options(currentTheme.Dark);
            for(int i=0;i<choices.Length;i++) {
                var button=(Button)panel.Children[i];
                bool selected=choices[i]==currentTheme;
                button.BorderBrush=Ink(selected?currentTheme.Accent:currentTheme.Line);
                AutomationProperties.SetItemStatus(button,selected?"Selected":"");
            }
            Label("ChosenTheme").Text=currentTheme.Name;
        }
    }
}
