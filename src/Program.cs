using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("TrayBin")]
[assembly: AssemblyDescription("Корзина Windows в системном трее")]
[assembly: AssemblyProduct("TrayBin")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace TrayBin
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            bool firstInstance;
            using (new Mutex(true, @"Local\TrayBin.SingleInstance", out firstInstance))
            {
                if (!firstInstance) return;

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) =>
                    MessageBox.Show(e.Exception.ToString(), "TrayBin — ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);

                using (var app = new TrayApp()) Application.Run(app);
            }
        }
    }
}
