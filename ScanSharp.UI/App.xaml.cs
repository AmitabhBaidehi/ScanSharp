using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace ScanSharp.UI
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : System.Windows.Application
    {
        private const string CrashLogFileName = "ScanSharp_Error.log";

        /// <summary>
        /// Global initialization on application startup.
        /// </summary>
        /// <param name="e">Event arguments.</param>
        protected override void OnStartup(System.Windows.StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                if (!Microsoft.Build.Locator.MSBuildLocator.IsRegistered)
                {
                    Microsoft.Build.Locator.MSBuildLocator.RegisterDefaults();
                }
            }
            catch (Exception ex)
            {
                LogUnhandledException("MSBuild initialization", ex);
            }

            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                var ex = args.ExceptionObject as Exception ?? new Exception("Unknown unhandled exception.");
                LogUnhandledException("AppDomain", ex);
                MessageBox.Show(
                    "Unexpected error:\n" + ex.Message + "\n\nDetails saved to " + CrashLogFileName,
                    "ScanSharp Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            };

            DispatcherUnhandledException += (s, args) =>
            {
                LogUnhandledException("Dispatcher", args.Exception);
                MessageBox.Show(
                    "UI Error:\n" + args.Exception.Message + "\n\nDetails saved to " + CrashLogFileName,
                    "ScanSharp Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            TaskScheduler.UnobservedTaskException += (s, args) =>
            {
                LogUnhandledException("TaskScheduler", args.Exception);
                args.SetObserved();
            };
        }

        private static void LogUnhandledException(string source, Exception ex)
        {
            try
            {
                File.AppendAllText(
                    CrashLogFileName,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + source + "] " + ex + Environment.NewLine + Environment.NewLine);
            }
            catch
            {
            }
        }
    }
}
