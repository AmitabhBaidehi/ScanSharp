using ScanSharp.UI.ViewModels;
using ScanSharp.UI.Views;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;

public static class MainPipelineHarness
{
    private static readonly string LogPath = Path.Combine(@"E:\Backup\ScanSharp", "artifacts", "validation", "main-pipeline-harness.log");

    [STAThread]
    public static int Main()
    {
        Exception failure = null;
        var app = new ScanSharp.UI.App();
        Log("Harness start.");

        app.Startup += async (sender, args) =>
        {
            try
            {
                var window = new MainWindow
                {
                    ShowInTaskbar = false
                };
                window.Show();
                Log("Main window shown.");

                var viewModel = (MainViewModel)window.DataContext;
                var loadMethod = typeof(MainViewModel).GetMethod("HandleFolderSelected", BindingFlags.Instance | BindingFlags.NonPublic);
                if (loadMethod == null)
                {
                    throw new MissingMethodException("MainViewModel", "HandleFolderSelected");
                }

                loadMethod.Invoke(viewModel, new object[] { @"E:\Backup\ScanSharp" });
                var loadDeadline = DateTime.UtcNow.AddMinutes(1);
                while (!viewModel.IsScanReady && DateTime.UtcNow < loadDeadline)
                {
                    Log("Waiting for solution load. Status='" + viewModel.CurrentStatus + "'.");
                    await Task.Delay(500);
                }

                if (!viewModel.IsScanReady)
                {
                    throw new TimeoutException("Solution load did not complete. Status='" + viewModel.CurrentStatus + "'.");
                }

                Log("Solution ready. Starting scan pipeline.");
                viewModel.StartScanCommand.Execute(null);

                var scanDeadline = DateTime.UtcNow.AddMinutes(3);
                while (viewModel.IsScanning && DateTime.UtcNow < scanDeadline)
                {
                    Log("Scanning. Progress=" + viewModel.ProgressValue.ToString("F0") + " Status='" + viewModel.CurrentStatus + "'.");
                    await Task.Delay(1000);
                }

                if (viewModel.IsScanning)
                {
                    throw new TimeoutException("Scan did not complete. Status='" + viewModel.CurrentStatus + "'.");
                }

                await Task.Delay(1500);

                var dashboardOpen = Application.Current.Windows.OfType<DashboardWindow>().Any();
                var resultsOpen = Application.Current.Windows.OfType<ScanResultsWindow>().Any();
                Log("Windows open. Dashboard=" + dashboardOpen + " Results=" + resultsOpen + ".");

                if (!dashboardOpen)
                {
                    throw new InvalidOperationException("DashboardWindow was not opened by the scan pipeline.");
                }

                if (!resultsOpen)
                {
                    throw new InvalidOperationException("ScanResultsWindow was not opened by the scan pipeline.");
                }
            }
            catch (Exception ex)
            {
                failure = ex;
                Log("Failure: " + ex);
            }
            finally
            {
                foreach (Window window in Application.Current.Windows)
                {
                    window.Close();
                }

                app.Shutdown();
            }
        };

        app.Run();
        Log("Run loop ended.");

        if (failure != null)
        {
            Console.Error.WriteLine(failure);
            return 1;
        }

        return 0;
    }

    private static void Log(string message)
    {
        File.AppendAllText(LogPath, DateTime.Now.ToString("O") + " " + message + Environment.NewLine);
    }
}
