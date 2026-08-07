using System;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace VeniceChat
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            // High-DPI support
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Global exception handler
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
            {
                MessageBox.Show(
                    $"Unexpected error:\n\n{e.Exception.Message}\n\n{e.Exception.StackTrace}",
                    "Venice Chat - Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                MessageBox.Show(
                    $"Fatal error:\n\n{e.ExceptionObject}",
                    "Venice Chat - Fatal Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            Application.Run(new MainForm());
        }
    }
}
