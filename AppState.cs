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
        public string PendingIp { get; set; }
        public string PendingAction { get; set; }
        public string PendingDoh { get; set; }
        public string PendingBrowsers { get; set; }
        public string RelayDoh { get; set; }
        public string Favorites { get; set; }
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
                if(data==null) throw new InvalidDataException("state.json");
                return data;
            }
            catch(Exception e)
            {
                throw new IOException("Не удалось прочитать настройки. Сохранён исходный файл "+FilePath,e);
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            string tmp=FilePath+"."+Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
                if(File.Exists(FilePath)) File.Replace(tmp,FilePath,null);
                else File.Move(tmp,FilePath);
            }
            finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }

        public void ClearPending()
        {
            PendingAction = null;
            PendingIp=null;
            PendingDoh = null;
            PendingBrowsers = null;
            PendingWindows = null;
            Save();
        }
    }
}
