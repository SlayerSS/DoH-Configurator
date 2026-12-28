using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace DoHConfigurator
{
    internal sealed class WindowsDnsResult
    {
        public bool Ok;
        public string Message;
    }

    internal static class WindowsDns
    {
        public static WindowsDnsResult Apply(string url, string ip, bool manual)
        {
            if (!Wire.ManualIp(url,ip) || (!manual && !string.IsNullOrEmpty(ip))) return Fail("Некорректный URL.");
            if (!string.IsNullOrEmpty(AppState.Load().WindowsDnsBackup))
                return Fail("Сначала восстановите настройки версии 1.0 через прежнюю программу.");
            return Run(url,ip,manual);
        }

        public static WindowsDnsResult Restore() { return Run(null,null,false); }
        private static WindowsDnsResult Fail(string error) { return new WindowsDnsResult { Message=error }; }

        private static WindowsDnsResult Run(string url,string ip,bool manual)
        {
            try
            {
                string script;
                using(var reader=new StreamReader(typeof(WindowsDns).Assembly.GetManifestResourceStream("Network.ps1")))
                    script=reader.ReadToEnd();
                var info=new ProcessStartInfo {
                    FileName=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments="-NoLogo -NonInteractive -NoProfile -Command \"" + script + "\"",
                    CreateNoWindow=true, UseShellExecute=false, RedirectStandardOutput=true,
                    RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
                };
                info.EnvironmentVariables["PSModulePath"]=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\Modules");
                info.EnvironmentVariables["SLAYER_MANUAL"]=manual?"1":"0";
                info.EnvironmentVariables["SLAYER_IP"]=ip??"";
                info.EnvironmentVariables["SLAYER_ENDPOINT"]=url??"";
                using(var proc=Process.Start(info))
                {
                    var stdout=proc.StandardOutput.ReadToEndAsync();
                    var stderr=proc.StandardError.ReadToEndAsync();
                    if(!proc.WaitForExit(75000))
                    {
                        try { proc.Kill(); } catch(InvalidOperationException) {}
                        return Fail("Таймаут. Проверьте DNS и запустите восстановление.");
                    }
                    if(!Task.WaitAll(new Task[]{stdout,stderr},3000)) return Fail("Нет подтверждения. Проверьте DNS.");
                    string result=stdout.Result.Trim();
                    if(proc.ExitCode!=0 || !result.StartsWith("OK "))
                        return Fail((result+" "+stderr.Result).Trim());
                    return new WindowsDnsResult {Ok=true, Message=result.Substring(3)};
                }
            }
            catch(Exception e) { return Fail(e.Message); }
        }
    }
}
