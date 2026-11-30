using System;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly: AssemblyTitle("PinNote")]
[assembly: AssemblyDescription("Ultra-lightweight native Windows Always-On-Top Sticky & Checklist Note")]
[assembly: AssemblyCompany("PinNote")]
[assembly: AssemblyProduct("PinNote")]
[assembly: AssemblyCopyright("Copyright (c) PinNote contributors")]
[assembly: AssemblyTrademark("PinNote")]
[assembly: AssemblyVersion("1.2.2.0")]
[assembly: AssemblyFileVersion("1.2.2.0")]
[assembly: AssemblyInformationalVersion("1.2.2")]

namespace PinNote
{
    public static class Program
    {
        public const string AppVersion = "1.2.2";
        private const string BaseMutexName = @"Local\PinNote_SingleInstance_Mutex_v2_";
        private const string BroadcastMessageName = "PinNote_ActivateExistingInstance_Msg_v2";

        [STAThread]
        public static int Main(string[] args)
        {
            uint activateMsg = NativeMethods.RegisterWindowMessage(BroadcastMessageName);
            string desktopName = NativeMethods.GetCurrentDesktopName();
            string safeDesktop = desktopName.Replace('\\', '_').Replace('/', '_');
            string mutexName = BaseMutexName + safeDesktop;

            bool createdNew = false;
            Mutex instanceMutex = null;
            try
            {
                instanceMutex = new Mutex(true, mutexName, out createdNew);
            }
            catch
            {
                createdNew = true;
            }

            if (!createdNew)
            {
                // Wake up the already running instance cleanly on the same desktop and exit in < 1ms
                if (activateMsg != 0)
                {
                    NativeMethods.PostMessage(NativeMethods.HWND_BROADCAST, activateMsg, IntPtr.Zero, IntPtr.Zero);
                }
                if (instanceMutex != null)
                {
                    instanceMutex.Dispose();
                }
                return 0;
            }

            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AppController controller = new AppController(app, activateMsg);

            app.DispatcherUnhandledException += (object sender, DispatcherUnhandledExceptionEventArgs e) =>
            {
                // Prevent unexpected UI exception from crashing or losing unsaved data
                e.Handled = true;
            };

            AppDomain.CurrentDomain.UnhandledException += (object sender, UnhandledExceptionEventArgs e) =>
            {
                try { controller.Dispose(); } catch { }
            };

            try
            {
                controller.Initialize();
                return app.Run();
            }
            finally
            {
                controller.Dispose();
                if (instanceMutex != null)
                {
                    try { instanceMutex.ReleaseMutex(); } catch { }
                    instanceMutex.Dispose();
                }
            }
        }
    }
}
