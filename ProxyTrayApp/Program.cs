using System;
using System.Threading;
using System.Windows.Forms;

namespace ProxyTrayApp
{
    internal static class Program
    {
        private const string MutexName = "ProxyTrayApp_SingleInstance_Mutex";

        [STAThread]
        static void Main()
        {
            using var mutex = new Mutex(true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                MessageBox.Show(
                    "Proxy Tray App is already running.\nCheck the system tray area near the clock.",
                    "Already Running",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            ApplicationConfiguration.Initialize();

            Application.Run(new TrayApplicationContext());
        }
    }
}