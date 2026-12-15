using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;

namespace Deskmark
{
    static partial class Tests
    {
        [DllImport("user32",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint vk);
        [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);

        static int Probe(uint modifiers,uint key)
        {
            if(!RegisterHotKey(IntPtr.Zero,20001,modifiers,key)) return Marshal.GetLastWin32Error();
            UnregisterHotKey(IntPtr.Zero,20001);
            return 0;
        }

        static void NativeShortcuts()
        {
            var lib=new Library();
            var sample=Sample();
            var a=lib.Create("Video",sample,sample.Windows);
            var b=lib.Create("Chat",sample,sample.Windows);
            a.Shortcut=Chord.Of(6,0x80);
            b.Shortcut=Chord.Of(7,0x81);
            var keys=new ShortcutManager(lib);
            var view=new Window();
            var handle=new System.Windows.Interop.WindowInteropHelper(view).EnsureHandle();
            bool reserved=RegisterHotKey(IntPtr.Zero,20002,7,0x82);
            try {
                keys.Attach(handle);
                Check(keys.Active(a.Shortcut)==a && keys.Active(b.Shortcut)==b,"independent custom Windows registrations");
                Check(Probe(6,0x80)==1409 && Probe(7,0x81)==1409,"Windows actually holds both combinations");
                int old=a.Shortcut, blocked=Chord.Of(7,0x82);
                Check(reserved && keys.Check(a,blocked)!=null && keys.Change(a,blocked)!=null &&
                    a.Shortcut==old && Probe(6,0x80)==1409,"native conflict preserves original working shortcut");
                Check(keys.Change(a,Chord.Of(7,0x83))==null && Probe(6,0x80)==0 && Probe(7,0x83)==1409 &&
                    Probe(7,0x81)==1409,"replacing one Windows shortcut leaves the other registered");
                keys.Write=delegate { throw new IOException("test write failure"); };
                Check(keys.Change(a,old)!=null && Probe(6,0x80)==0 && Probe(7,0x83)==1409,"release tentative key on disk failure");
                keys.Write=delegate {};
                Check(keys.Change(a,0)==null && Probe(7,0x83)==0,"clear releases registration");
                lib.Hotkeys=false; keys.Sync();
                Check(Probe(7,0x81)==0,"global pause releases keys");
                lib.Hotkeys=true; keys.Sync();
                Check(Probe(7,0x81)==1409 && keys.Active(b.Shortcut)==b,"re-enable remembers assignments");
            } finally {
                if(reserved) UnregisterHotKey(IntPtr.Zero,20002);
                keys.Detach(); view.Close();
            }
            Check(Probe(7,0x81)==0,"exit releases all registrations");
        }

        static void ShortcutTests()
        {
            var live=Sample();
            var lib=new Library();
            var a=lib.Create("Studio",live,live.Windows);
            var b=lib.Create("Focus",live,live.Windows);
            var keys=new ShortcutManager(lib);
            Check(Chord.Name(1)=="Ctrl+Alt+1" && Chord.Name(9)=="Ctrl+Alt+9" && Chord.Of(3,0x31)==1,
                "existing numbered assignments survive migration");
            int y=Chord.Of(3,'Y'), f=Chord.Of(6,0x77);
            Check(Chord.Name(y)=="Ctrl+Alt+Y" && Chord.Name(f)=="Ctrl+Shift+F8",
                "custom letters and function keys round-trip");
            Check(keys.Check(a,Chord.Of(3,0x32))!=null,"prevent a second layout using an existing default");
            Check(keys.Check(a,Chord.Of(0,'Q'))!=null && keys.Check(a,Chord.Of(4,'Q'))!=null,
                "avoid intercepting unmodified typing");
            Check(keys.Check(a,Chord.Of(3,0x7B))!=null && keys.Check(a,Chord.Of(1,0x73))!=null,
                "reserved F12 and close commands rejected");
            Check(keys.Check(a,Chord.Of(0,0x77))==null && keys.Check(a,Chord.Of(2,0x6A))==null,
                "function keys and numpad supported");
            Check(keys.Change(a,y)==null && a.Shortcut==y && b.Shortcut==2,"only change target layout");
            Check(keys.Change(b,y)!=null && b.Shortcut==2,"duplicate leaves previous assignment intact");
            keys.Write=delegate { throw new IOException("test write failure"); };
            Check(keys.Change(a,f)!=null && a.Shortcut==y,"save failure rolls back the shortcut");
            var file=Path.GetFullPath("build/shortcuts-test.json");
            keys.Write=()=>lib.Save(file);
            Check(keys.Change(b,f)==null && b.Shortcut==f,"second independent assignment");
            var more=Enumerable.Range(0,10).Select(i=>lib.Create("Extra "+i,live,live.Windows)).ToList();
            Check(more[0].Shortcut==1 && more[9].Shortcut==0,"custom layouts free numbered defaults");
            Check(keys.Change(more[9],Chord.Of(3,'M'))==null && more[9].Shortcut!=0,"allow custom shortcuts beyond nine layouts");
            Check(keys.Change(a,0)==null && a.Shortcut==0,"clear one shortcut");
            if(File.Exists(file)) {
                var read=Library.Load(file);
                Check(read.Layouts[0].Shortcut==0 && read.Layouts[1].Shortcut==f && read.Layouts[11].Shortcut==Chord.Of(3,'M'),
                    "persistence across restart");
            }
            Check(Chord.Error(1409).Contains("already") && Chord.Error(5).Contains("5") && !Chord.Error(5).Contains("already"),
                "distinguish conflicts from other Windows errors");
        }

        static void ShortcutUI()
        {
            var l=Example();
            var lib=new Library();
            var a=lib.Create("Video",l,l.Windows);
            var b=lib.Create("Chat",l,l.Windows);
            var shell=new Shell(lib,l);
            shell.Open(a);
            var view=shell.View;
            Func<string,Button> btn=name=>(Button)view.FindName(name);
            Check(btn("EditShortcut")!=null,"per-layout shortcut editor");
            if(btn("EditShortcut")==null) return;
            Click(btn("EditShortcut"));
            var key=(ComboBox)view.FindName("ShortcutKey");
            Check(shell.DialogOpen && (int)key.SelectedValue==49,"preselect saved keys");
            key.SelectedValue=50;
            Render(shell,"shortcut-conflict",960,690);
            Check(!btn("Confirm").IsEnabled && ((TextBlock)view.FindName("Problem")).Text.Contains("Chat"),
                "explain duplicate by layout name");
            Click(btn("Cancel"));
            Check(a.Shortcut==1 && b.Shortcut==2,"cancel leaves all bindings intact");
            Click(btn("EditShortcut"));
            key.SelectedValue=(int)'Y';
            Render(shell,"shortcut",960,690);
            Click(btn("Confirm"));
            Check(!shell.DialogOpen && Chord.Name(a.Shortcut)=="Ctrl+Alt+Y" && b.Shortcut==2,
                "save from manual key picker");
            Click(btn("EditShortcut"));
            Check(shell.RecordShortcut(Chord.Of(6,0x77)),"record in shortcut dialog only");
            Click(btn("Confirm"));
            Check(Chord.Name(a.Shortcut)=="Ctrl+Shift+F8" && !shell.RecordShortcut(1),"save recorded combination");
            Render(shell,"shortcut-saved",1060,750);
            Click(btn("EditShortcut"));
            Click(btn("ClearShortcut"));
            Click(btn("Confirm"));
            Check(a.Shortcut==0 && b.Shortcut==2,"remove via editor");
            var item=(Button)((StackPanel)view.FindName("Layouts")).Children[1];
            var content=(StackPanel)((DockPanel)item.Content).Children.Cast<UIElement>().Last();
            Click((Button)content.Children[1]);
            Check(shell.DialogOpen && (int)key.SelectedValue==50,"sidebar shortcut edits the clicked layout");
            Click(btn("Cancel"));
        }
    }
}
