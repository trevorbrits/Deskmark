using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Deskmark
{
    sealed partial class Shell
    {
        Layout editingShortcut;
        bool settingKeys;
        int draftShortcut;

        Button ShortcutLink(Layout layout)
        {
            var error=Shortcuts.ErrorFor(layout);
            string caption=layout.Shortcut==0?"Set shortcut":Chord.Name(layout.Shortcut);
            if(error!=null) caption+=error.Contains("already registered")?" · In use":" · Unavailable";
            else if(!library.Hotkeys && layout.Shortcut!=0) caption+=" · Off";
            var text=Text(caption,12,error!=null?currentTheme.Warning:currentTheme.Muted);
            var button=new Button { Style=(Style)View.Resources["Plain"],Content=text,
                HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(0,2,0,1),
                ToolTip=error??"Edit shortcut for "+layout.Name };
            AutomationProperties.SetName(button,"Edit shortcut for "+layout.Name+" ("+caption+")");
            button.MouseEnter+=delegate { text.TextDecorations=TextDecorations.Underline; };
            button.MouseLeave+=delegate { text.TextDecorations=null; };
            button.Click+=(s,e)=>{ e.Handled=true; EditShortcut(layout); };
            return button;
        }

        void WireShortcuts()
        {
            var combo=Get<ComboBox>("ShortcutKey");
            combo.ItemsSource=Chord.Names.ToList();
            combo.SelectionChanged+=delegate { ReadKeys(); };
            foreach(var name in new [] {"UseCtrl","UseAlt","UseShift"}) Check(name).Click+=delegate { ReadKeys(); };
            Btn("ClearShortcut").Click+=delegate { RecordShortcut(0); Btn("Recorder").Focus(); };
            Btn("CheckShortcut").Click+=delegate { ReadKeys(); };
            Btn("Recorder").Click+=delegate { Btn("Recorder").Focus(); };
            Btn("EditShortcut").Click+=delegate { if(saved!=null) EditShortcut(saved); };
            Get<Grid>("Frame").SizeChanged+=delegate {
                Show(Label("ShortcutButtonText"),Get<Grid>("Frame").ActualWidth>=960);
            };
        }

        void EditShortcut(Layout layout)
        {
            editingShortcut=layout;
            Prompt("Layout shortcut","Press a shortcut for “"+layout.Name+"”. Use Ctrl or Alt with a key, or a function key on its own.",
                "Save shortcut",null,unused=>{
                    var error=Shortcuts.Change(layout,draftShortcut);
                    if(error!=null) { KeyStatus(error); return error; }
                    LibraryChanged();
                    Sidebar();
                    Status(draftShortcut==0?"Shortcut removed from “"+layout.Name+"”.":
                        "Saved "+Chord.Name(draftShortcut)+" for “"+layout.Name+"”."+
                        (!library.Hotkeys?" Shortcuts are off in Settings.":""));
                    return null;
                });
            Show(Get<StackPanel>("ShortcutPanel"),true);
            RecordShortcut(layout.Shortcut);
            Btn("Recorder").Focus();
        }

        void KeyStatus(string problem)
        {
            Label("Problem").Text=problem??"";
            Label("KeyStatus").Foreground=Ink(problem!=null?currentTheme.Warning:currentTheme.Success);
            Label("KeyStatus").Text=problem!=null?"Unavailable":draftShortcut==0?"No shortcut assigned":
                !library.Hotkeys?"Shortcuts off in Settings":draftShortcut==editingShortcut.Shortcut &&
                Shortcuts.Active(draftShortcut)==editingShortcut?"Current shortcut":"Available";
            Btn("ClearShortcut").IsEnabled=draftShortcut!=0;
            Btn("Confirm").IsEnabled=problem==null;
            Show(Btn("CheckShortcut"),problem!=null);
        }

        void ReadKeys()
        {
            if(settingKeys || editingShortcut==null) return;
            int mods=(Check("UseCtrl").IsChecked==true?2:0)|(Check("UseAlt").IsChecked==true?1:0)|
                (Check("UseShift").IsChecked==true?4:0);
            var key=Get<ComboBox>("ShortcutKey").SelectedValue;
            draftShortcut=key==null ? 0 : Chord.Of(mods,(int)key);
            Label("RecordedKeys").Text=Chord.Name(draftShortcut).Replace("+"," + ");
            KeyStatus(Shortcuts.Check(editingShortcut,draftShortcut));
        }

        public bool RecordShortcut(int id)
        {
            if(editingShortcut==null) return false;
            int mods=id==0?3:Chord.Modifiers(id);
            if(id!=0 && (id<0 || !Chord.Names.ContainsKey(Chord.Key(id)))) {
                KeyStatus(Chord.Invalid(id));
                return true;
            }
            settingKeys=true;
            Check("UseCtrl").IsChecked=(mods&2)!=0;
            Check("UseAlt").IsChecked=(mods&1)!=0;
            Check("UseShift").IsChecked=(mods&4)!=0;
            Get<ComboBox>("ShortcutKey").SelectedValue=id==0 ? null : (object)Chord.Key(id);
            settingKeys=false;
            ReadKeys();
            return true;
        }

        bool HandleShortcutKey(KeyEventArgs e)
        {
            if(editingShortcut==null) return false;
            var combo=Get<ComboBox>("ShortcutKey");
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            var mods=Keyboard.Modifiers;
            if(key==Key.Escape || key==Key.Tab || key==Key.LeftCtrl || key==Key.RightCtrl ||
               key==Key.LeftShift || key==Key.RightShift || key==Key.LeftAlt || key==Key.RightAlt ||
               key==Key.LWin || key==Key.RWin) return false;
            if(mods==ModifierKeys.None && (key==Key.Enter || key==Key.Space || combo.IsKeyboardFocusWithin))
                return false;
            if(e.IsRepeat) return true;
            return RecordShortcut(Chord.Of((int)mods,KeyInterop.VirtualKeyFromKey(key)));
        }
    }
}
