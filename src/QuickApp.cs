using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Deskmark
{
    public sealed class QuickApp
    {
        public string Id;
        // Old libraries must expose the same ID even before their next save.
        internal static string LegacyId(string file,string name)
        {
            using(var hash=System.Security.Cryptography.SHA256.Create()) {
                var bytes=hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(file+"\n"+name));
                return BitConverter.ToString(bytes,0,16).Replace("-","").ToLowerInvariant();
            }
        }
        public string Name, File, Monitor="";
        public Position Position=Position.Center;
        public bool Reuse=true, LaunchOnly;

        internal static bool IsExecutable(string file)
        {
            return !string.IsNullOrEmpty(file) && file.Length>3 && char.IsLetter(file[0]) &&
                file[1]==':' && (file[2]=='\\' || file[2]=='/') &&
                file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(file);
        }

        internal ProcessStartInfo Command()
        {
            if(!IsExecutable(File))
                throw new InvalidOperationException("Can't find "+Name+". Edit its file path in Quick launch.");
            string path=Path.GetFullPath(File);
            return new ProcessStartInfo(path) {WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false};
        }

        internal static string ImagePath(Slot w)
        {
            if(w.Pid<1) return null;
            try {
                using(var p=Process.GetProcessById(w.Pid)) {
                    if(w.Start!=0 && p.StartTime.ToUniversalTime().Ticks!=w.Start) return null;
                    var module=p.MainModule;
                    return module==null?null:module.FileName;
                }
            } catch(ArgumentException) { }
              catch(InvalidOperationException) { }
              catch(Win32Exception) { }
              catch(NotSupportedException) { }
            return null;
        }

        internal Slot Find(List<Slot> windows, List<Slot> before=null, int startedPid=0)
        {
            // Never move an unrelated window just because the application names match.
            var processName=Path.GetFileNameWithoutExtension(File);
            var candidates=windows.Where(w=>string.Equals(w.App,processName,StringComparison.OrdinalIgnoreCase) &&
                (before==null || !before.Any(b=>b.Handle==w.Handle && b.Pid==w.Pid)));
            return candidates.OrderByDescending(w=>w.Pid==startedPid)
                .FirstOrDefault(w=>string.Equals(ImagePath(w),File,StringComparison.OrdinalIgnoreCase));
        }
    }
}
