using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace klick
{
    public partial class App : Application
    {
        [DllImport("shell32.dll", SetLastError = true)]
        private static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);

        protected override void OnStartup(StartupEventArgs e)
        {
            SetCurrentProcessExplicitAppUserModelID("Klip.Studio.DesktopApp");
            base.OnStartup(e);
        }
    }
}