using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Deskmark
{
    // Keep 1..9 as the on-disk IDs for the original Ctrl+Alt+number shortcuts.
    // All other bindings use the low byte for the virtual key and the next for modifiers.
    static class Chord
    {
        public static readonly Dictionary<int,string> Names=BuildNames();
        static Dictionary<int,string> BuildNames()
        {
            var result=new Dictionary<int,string>();
            for(int i='A';i<='Z';i++) result[i]=((char)i).ToString();
            for(int i='0';i<='9';i++) result[i]=((char)i).ToString();
            for(int i=1;i<=24;i++) if(i!=12) result[0x6f+i]="F"+i;
            result[32]="Space"; result[8]="Backspace"; result[13]="Enter";
            result[33]="Page Up"; result[34]="Page Down"; result[35]="End"; result[36]="Home";
            result[37]="Left"; result[38]="Up"; result[39]="Right"; result[40]="Down";
            result[45]="Insert"; result[46]="Delete";
            for(int i=0;i<10;i++) result[0x60+i]="Num "+i;
            result[106]="Num *"; result[107]="Num +"; result[109]="Num -";
            result[110]="Num ."; result[111]="Num /";
            result[186]=";"; result[187]="="; result[188]=","; result[189]="-";
            result[190]="."; result[191]="/"; result[192]="\u0060"; result[219]="[";
            result[220]="\\"; result[221]="]"; result[222]="'";
            return result;
        }

        static bool Numbered(int id) { return id>=1 && id<=9; }
        public static int Key(int id) { return Numbered(id)?'0'+id:id&255; }
        public static int Modifiers(int id) { return Numbered(id)?3:id>>8; }
        public static int Of(int modifiers,int vk)
        {
            if(modifiers==3 && vk>='1' && vk<='9') return vk-'0';
            if(vk<=0 || vk>255 || modifiers<0 || modifiers>7 || (modifiers==0 && vk<10)) return -1;
            return (modifiers<<8)|vk;
        }

        public static string Name(int id)
        {
            if(id==0) return "No shortcut";
            int mods=Modifiers(id);
            string label;
            if(!Names.TryGetValue(Key(id),out label)) return "Unsupported key";
            return ((mods&2)!=0?"Ctrl+":"")+((mods&1)!=0?"Alt+":"")+((mods&4)!=0?"Shift+":"")+label;
        }

        public static string Invalid(int id)
        {
            if(id==0) return null;
            int vk=Key(id),mods=Modifiers(id);
            if(vk==0x7B) return "F12 is reserved by Windows. Choose another key.";
            if(id<0 || mods>7 || !Names.ContainsKey(vk) || id!=Of(mods,vk))
                return "Choose a key from the list with Ctrl, Alt or Shift.";
            if((mods&3)==0 && !(vk>=0x70 && vk<=0x87))
                return "Include Ctrl or Alt, or use a function key.";
            if((mods==1 && vk==0x73) || (mods==3 && vk==46))
                return Name(id)+" is a system shortcut. Choose another combination.";
            if((mods==2 && (vk=='S' || vk=='Z')) || (mods==0 && vk==0x74))
                return Name(id)+" is already used inside Deskmark.";
            return null;
        }

        public static string Error(int error)
        {
            if(error==1409) return "This shortcut is already registered in Windows. Choose another combination.";
            return "Windows could not register this shortcut (error "+error+"). Try another combination.";
        }
    }

    sealed class ShortcutManager
    {
        [DllImport("user32",SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint vk);
        [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
        readonly Library library;
        readonly Dictionary<int,Layout> bound=new Dictionary<int,Layout>();
        readonly Dictionary<Layout,string> errors=new Dictionary<Layout,string>();
        IntPtr handle;
        public Action Write=delegate {};
        public ShortcutManager(Library lib) { library=lib; }

        public void Attach(IntPtr window) { handle=window; Sync(); }
        public void Detach()
        {
            foreach(int id in bound.Keys.ToList()) Release(id);
            handle=IntPtr.Zero;
            errors.Clear();
        }

        public Layout Active(int id)
        {
            Layout owner;
            return bound.TryGetValue(id,out owner)?owner:null;
        }

        public string ErrorFor(Layout layout)
        {
            string message;
            return errors.TryGetValue(layout,out message)?message:null;
        }

        string Validate(Layout layout,int id)
        {
            if(id==0) return null;
            string problem=Chord.Invalid(id);
            if(problem!=null) return problem;
            var other=library.Layouts.FirstOrDefault(l=>l!=layout && l.Shortcut==id);
            if(other!=null) return Chord.Name(id)+" is assigned to “"+other.Name+"”. Choose another combination.";
            return null;
        }

        string Register(Layout layout,int id)
        {
            const uint NoRepeat=0x4000;
            if(!RegisterHotKey(handle,id,NoRepeat|(uint)Chord.Modifiers(id),(uint)Chord.Key(id)))
                return Chord.Error(Marshal.GetLastWin32Error());
            bound.Add(id,layout);
            return null;
        }

        void Release(int id)
        {
            UnregisterHotKey(handle,id);
            bound.Remove(id);
        }

        public void Sync()
        {
            if(handle==IntPtr.Zero) return;
            foreach(var pair in bound.ToArray())
                if(!library.Hotkeys || pair.Value.Shortcut!=pair.Key || !library.Layouts.Contains(pair.Value))
                    Release(pair.Key);
            errors.Clear();
            if(!library.Hotkeys) return;
            foreach(var l in library.Layouts) {
                int id=l.Shortcut;
                if(id==0 || Active(id)==l) continue;
                var error=Validate(l,id)??Register(l,id);
                if(error!=null) errors[l]=error;
            }
        }

        // Do not drop the previous registration until both the replacement and the file save succeed.
        string Reserve(Layout layout,int id,out bool acquired)
        {
            acquired=false;
            string problem=Validate(layout,id);
            if(problem!=null || id==0 || !library.Hotkeys || handle==IntPtr.Zero || Active(id)==layout)
                return problem;
            problem=Register(layout,id);
            acquired=problem==null;
            return problem;
        }

        public string Check(Layout layout,int id)
        {
            bool acquired;
            var problem=Reserve(layout,id,out acquired);
            if(acquired) Release(id);
            return problem;
        }

        public string Change(Layout layout,int id)
        {
            bool acquired;
            var problem=Reserve(layout,id,out acquired);
            if(problem!=null) return problem;
            int old=layout.Shortcut;
            layout.Shortcut=id;
            try { Write(); }
            catch(Exception ex) {
                layout.Shortcut=old;
                if(acquired) Release(id);
                return "Could not save the shortcut. "+ex.Message;
            }
            Sync();
            return null;
        }
    }
}
