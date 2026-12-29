using System;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("2027 Countdown - Claude Edition")]
[assembly: System.Reflection.AssemblyProduct("2027 Countdown")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Desktop.Run();
    }
}
