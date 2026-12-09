using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DoHConfigurator
{
    internal static class Elevation
    {
        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    var principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool TryRestartElevated()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    UseShellExecute = true,
                    Verb = "runas"
                });
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    internal sealed class AppState
    {
        public string PendingAction { get; set; }
        public string PendingDoh { get; set; }
        public string PendingBrowsers { get; set; }
        public string RelayDoh { get; set; }
        public string Hosts { get; set; }
        public string HostsBackup { get; set; }
        public string TargetHosts { get; set; }
        public string TargetHostsBackup { get; set; }
        public string CustomServices { get; set; }
        public string PendingWindows { get; set; }
        public string LastResult { get; set; }
        public string LastResultOk { get; set; }
        public string WindowsDnsBackup { get; set; }
        public string WindowsDohIp { get; set; }

        private static string FilePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DoHConfigurator",
                    "state.json");
            }
        }

        public static AppState Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new AppState();

                string json = File.ReadAllText(FilePath);
                var serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                var data = serializer.Deserialize<AppState>(json);
                return data ?? new AppState();
            }
            catch
            {
                return new AppState();
            }
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                File.WriteAllText(FilePath, serializer.Serialize(this));
            }
            catch
            {
                // ignore persistence errors
            }
        }

        public void ClearPending()
        {
            PendingAction = null;
            PendingDoh = null;
            PendingBrowsers = null;
            PendingWindows = null;
            Save();
        }
    }
}
