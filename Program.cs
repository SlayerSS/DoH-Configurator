using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace DoHConfigurator
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            System.Net.ServicePointManager.DefaultConnectionLimit=16;
            if (HasElevatedArg(args))
            {
                try { ElevatedWork.Run(); } catch(Exception ex) { ShowFatal(ex); }
                return;
            }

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

        private static bool HasElevatedArg(string[] args)
        {
            if (args == null)
                return false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, "--elevated-pending", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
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

    internal static class ElevatedWork
    {
        public static void Run()
        {
            AppState state = AppState.Load();
            string action = state.PendingAction ?? "";
            bool manual=action=="manual";
            string ip=manual ? state.PendingIp : null;
            string doh = state.PendingDoh ?? "";
            bool windows = state.PendingWindows == "1";
            var kinds = new HashSet<string>(
                (state.PendingBrowsers ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);

            var selected = new List<DetectedBrowser>();

            foreach (DetectedBrowser browser in BrowserDetector.Detect())
            {
                if (!browser.SupportsPolicy)
                    continue;

                if (kinds.Contains(browser.Kind.ToString()))
                    selected.Add(browser);
            }

            if(windows) selected.Clear();
            bool ok = false;
            string message;
            try
            {
                string summary=(action=="apply" || manual ? "Установить строгий DoH "+doh : "Восстановить прежние настройки")+
                    "\n"+(windows ? "Windows IPv4 (один активный адаптер)" : string.Join(", ",kinds));
                if(manual) summary+="\nВручную без теста. Возможна потеря DNS. "+(ip??"");
                if(MessageBox.Show(summary,"Подтвердите изменения",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning)!=DialogResult.OK)
                    message="Изменения отменены.";
                else if (!Elevation.IsAdministrator())
                {
                    message = "Права администратора не получены.";
                }
                else if (action=="apply" || manual)
                {
                    message = Apply(doh, windows, selected, manual, ip, out ok);
                }
                else if (string.Equals(action, "reset", StringComparison.OrdinalIgnoreCase))
                {
                    message = Reset(windows, selected, out ok);
                }
                else
                {
                    message = "Нет отложенного действия.";
                }
            }
            catch (Exception ex)
            {
                ok = false;
                message = ex.Message;
            }

            state = AppState.Load();
            state.PendingAction = null;
            state.PendingIp=null;
            state.PendingDoh = null;
            state.PendingBrowsers = null;
            state.PendingWindows = null;
            state.LastResult = message;
            state.LastResultOk = ok ? "1" : "0";
            state.Save();
        }

        private static string Apply(string doh, bool windows, List<DetectedBrowser> selected, bool manual,string ip,out bool ok)
        {
            ok = false;
            if (windows)
            {
                WindowsDnsResult windowsResult = WindowsDns.Apply(doh,ip,manual);
                ok = windowsResult.Ok;
                return windowsResult.Message;
            }

            if (selected.Count == 0)
                return "Не выбран браузер.";

            List<PolicyApplyResult> results = RegistryPolicyWriter.Apply(selected, doh);
            var names = new List<string>();
            foreach (PolicyApplyResult result in results)
            {
                if (result.Success)
                {
                    ok = true;
                    names.Add(result.BrowserName);
                }
            }
            ok=names.Count==results.Count && names.Count>0;
            foreach(var result in results) if(!result.Success) names.Add(result.BrowserName+" — "+result.Message);
            return (ok?"Применено: ":"Результаты: ")+string.Join(", ",names)+". Перезапустите браузеры.";
        }

        private static string Reset(bool windows, List<DetectedBrowser> selected, out bool ok)
        {
            ok = false;
            string message = "";
            if (selected.Count > 0)
            {
                List<PolicyApplyResult> results = RegistryPolicyWriter.Reset(selected);
                var names = new List<string>();
                foreach (PolicyApplyResult result in results)
                {
                    if (result.Success)
                        names.Add(result.BrowserName);
                }
                if (names.Count == results.Count)
                {
                    ok = true;
                    message = "Сброшено: " + string.Join(", ", names.ToArray()) + ".";
                }
                else
                {
                    message = "Ошибки восстановления: ";
                    foreach(var result in results) if(!result.Success) message+=result.BrowserName+" — "+result.Message+" ";
                }
            }

            if (windows)
            {
                WindowsDnsResult restored = WindowsDns.Restore();
                ok = restored.Ok && (selected.Count==0 || ok);
                if (message.Length > 0)
                    message += " ";
                message += restored.Message;
            }

            if (message.Length == 0)
                return "Нечего сбрасывать.";
            return message;
        }
    }
}
