using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

[assembly: System.Reflection.AssemblyTitle("Deskmark")]
[assembly: System.Reflection.AssemblyProduct("Deskmark")]
[assembly: System.Reflection.AssemblyDescription("Save and restore multi-monitor window layouts")]
[assembly: System.Reflection.AssemblyVersion("1.6.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Deskmark
{
    static class Program
    {
        [DllImport("user32",CharSet=CharSet.Unicode)]
        static extern int RegisterWindowMessage(string name);
        [DllImport("user32")]
        static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);

        public static readonly int ShowMessage=RegisterWindowMessage("Deskmark.Activate.1B56E517");
        [STAThread]
        public static int Main(string[] args)
        {
            bool first;
            bool background=args.Contains("--tray");
            using(var guard=new Mutex(true,@"Local\Deskmark.1B56E517",out first)) {
                if(!first) {
                    if(!background) PostMessage(new IntPtr(0xffff),ShowMessage,IntPtr.Zero,IntPtr.Zero);
                    return 0;
                }
                try {
                    var path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Deskmark","layouts.json");
                    var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                    using(var host=new Host(Library.Load(path),path)) {
                        app.MainWindow=host.UI.View;
                        host.Start(background);
                        host.ConnectDeck();
                        return app.Run();
                    }
                }
                catch(Exception ex) {
                    MessageBox.Show(ex.Message,"Deskmark could not run",MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                }
                finally { guard.ReleaseMutex(); }
            }
        }
    }
}
