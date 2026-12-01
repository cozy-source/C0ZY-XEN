using System;
using System.IO;
using System.Text;
using System.Windows;
using CozyXenLauncher.Services;

namespace CozyXenLauncher
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (e.Args != null && e.Args.Length > 0 &&
                string.Equals(e.Args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                string logPath = e.Args.Length > 1 ? e.Args[1] : null;
                int code = SelfTestRunner.RunAll(logPath);
                Shutdown(code);
                return;
            }

            DispatcherUnhandledException += (s, ex) =>
            {
                WriteDiagnosticExceptionLog(ex.Exception);
                MessageBox.Show(
                    "An unexpected error occurred:\n" + ex.Exception.Message,
                    "C0ZY-XEN Launcher",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                ex.Handled = true;
            };

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
        }

        private static void WriteDiagnosticExceptionLog(Exception exception)
        {
            if (exception == null) return;
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "C0ZY-XEN-Launcher");
                Directory.CreateDirectory(dir);
                var sb = new StringBuilder();
                sb.AppendLine($"Timestamp (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
                var cur = exception;
                int depth = 0;
                while (cur != null)
                {
                    sb.AppendLine($"--- Exception Level {depth} ---");
                    sb.AppendLine(cur.ToString());
                    cur = cur.InnerException;
                    depth++;
                }
                File.WriteAllText(Path.Combine(dir, "last_error.log"), sb.ToString(), new UTF8Encoding(false));
            }
            catch
            {
                // Ignore logging failures
            }
        }
    }
}