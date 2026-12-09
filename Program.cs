using System;
using System.Threading;
using System.Windows.Forms;

namespace DoHConfigurator
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                ShowFatal(ex);
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            ShowFatal(e.Exception);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            ShowFatal(e.ExceptionObject as Exception ?? new Exception(Convert.ToString(e.ExceptionObject)));
        }

        private static void ShowFatal(Exception ex)
        {
            MessageBox.Show(
                "Ошибка запуска:\n\n" + (ex != null ? ex.ToString() : "неизвестно"),
                "DoH Configurator",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
