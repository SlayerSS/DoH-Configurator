using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace DoHConfigurator
{
    internal sealed class PolicyApplyResult
    {
        public string BrowserName { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
    }

    internal static class RegistryPolicyWriter
    {
        private const string ModeValueName = "DnsOverHttpsMode";
        private const string TemplatesValueName = "DnsOverHttpsTemplates";

        public static List<PolicyApplyResult> Apply(IEnumerable<DetectedBrowser> browsers, string dohTemplate)
        {
            if (!Wire.Endpoint(dohTemplate))
                throw new ArgumentException("Не указан DoH-сервер.", "dohTemplate");

            dohTemplate = dohTemplate.Trim();
            var results = new List<PolicyApplyResult>();

            foreach (DetectedBrowser browser in browsers)
            {
                if (!browser.SupportsPolicy || string.IsNullOrEmpty(browser.PolicyRegistryPath))
                {
                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = false,
                        Message = "Политики не поддерживаются — настройте вручную."
                    });
                    continue;
                }

                try
                {
                    string path=browser.PolicyRegistryPath;
                    Backup(path,dohTemplate);
                    try { WritePolicy(path,dohTemplate); }
                    catch { Restore(path); throw; }

                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = true,
                        Message = "Политики DoH записаны."
                    });
                }
                catch (UnauthorizedAccessException)
                {
                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = false,
                        Message = "Нет прав администратора для записи в реестр."
                    });
                }
                catch (Exception ex)
                {
                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = false,
                        Message = ex.Message
                    });
                }
            }

            return results;
        }

        public static List<PolicyApplyResult> Reset(IEnumerable<DetectedBrowser> browsers)
        {
            var results = new List<PolicyApplyResult>();

            foreach (DetectedBrowser browser in browsers)
            {
                if (!browser.SupportsPolicy || string.IsNullOrEmpty(browser.PolicyRegistryPath))
                {
                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = false,
                        Message = "Политики не поддерживаются."
                    });
                    continue;
                }

                try
                {
                    Restore(browser.PolicyRegistryPath);

                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = true,
                        Message = "Прежние политики возвращены."
                    });
                }
                catch (UnauthorizedAccessException)
                {
                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = false,
                        Message = "Нет прав администратора для записи в реестр."
                    });
                }
                catch (Exception ex)
                {
                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = false,
                        Message = ex.Message
                    });
                }
            }

            return results;
        }

        public static string ReadCurrentTemplate(DetectedBrowser browser)
        {
            if (browser == null || string.IsNullOrEmpty(browser.PolicyRegistryPath))
                return null;

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(browser.PolicyRegistryPath))
                {
                    if (key == null)
                        return null;
                    return key.GetValue(TemplatesValueName) as string;
                }
            }
            catch
            {
                return null;
            }
        }

        private const string Store=@"SOFTWARE\SlayerNSK\DoHConfigurator\Policies\";
        private static void Backup(string path,string url)
        {
            using(var saved=Registry.LocalMachine.CreateSubKey(Store+path,true))
            using(var key=Registry.LocalMachine.OpenSubKey(path))
            {
                if(saved.GetValue("Applied")!=null) throw new InvalidOperationException("Сначала восстановите прежнюю политику.");
                foreach(string name in new[]{ModeValueName,TemplatesValueName})
                {
                    saved.DeleteValue(name,false);
                    if(key==null || key.GetValue(name)==null) continue;
                    if(key.GetValueKind(name)!=RegistryValueKind.String) throw new InvalidOperationException("Неизвестный тип политики");
                    saved.SetValue(name,key.GetValue(name));
                }
                saved.SetValue("Applied",url);
                saved.Flush();
            }
        }

        private static void Restore(string path)
        {
            using(var saved=Registry.LocalMachine.OpenSubKey(Store+path,true))
            {
                if(saved==null || saved.GetValue("Applied")==null)
                    throw new InvalidOperationException("Копии нет. Чужие политики оставлены без изменений.");
                using(var key=Registry.LocalMachine.CreateSubKey(path,true))
                {
                    foreach(string name in new[]{TemplatesValueName,ModeValueName})
                    {
                        object current=key.GetValue(name);
                        object expected=name==ModeValueName ? AppConfig.DnsOverHttpsMode : saved.GetValue("Applied");
                        if(!object.Equals(current,expected) && !object.Equals(current,saved.GetValue(name)))
                            throw new InvalidOperationException("Политика изменена извне. Копия сохранена.");
                    }
                    foreach(string name in new[]{TemplatesValueName,ModeValueName})
                    {
                        object value=saved.GetValue(name);
                        if(value==null) key.DeleteValue(name,false);
                        else key.SetValue(name,value);
                        if(!object.Equals(value,key.GetValue(name))) throw new InvalidOperationException("Сбой восстановления");
                    }
                    key.Flush();
                }
            }
            Registry.LocalMachine.DeleteSubKey(Store+path);
        }

        private static void WritePolicy(string relativePath, string dohTemplate)
        {
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(relativePath, true))
            {
                if (key == null)
                    throw new InvalidOperationException("Не удалось создать ключ: " + relativePath);

                key.SetValue(ModeValueName, AppConfig.DnsOverHttpsMode, RegistryValueKind.String);
                key.SetValue(TemplatesValueName, dohTemplate, RegistryValueKind.String);
            }
        }

    }
}
