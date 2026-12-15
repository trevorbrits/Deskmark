using System;
using System.Windows.Forms;

sealed class QuickLaunchProbe : Form
{
    protected override bool ShowWithoutActivation { get { return true; } }

    [STAThread]
    static void Main()
    {
        using(var form=new QuickLaunchProbe {Text="Deskmark quick launch probe",Opacity=0.01,
            StartPosition=FormStartPosition.Manual,Bounds=new System.Drawing.Rectangle(60,80,450,350)})
        using(var timer=new Timer {Interval=15000}) {
            timer.Tick+=delegate { form.Close(); };
            timer.Start();
            Application.Run(form);
        }
    }
}
