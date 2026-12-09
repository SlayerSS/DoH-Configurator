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
            if (string.IsNullOrWhiteSpace(dohTemplate))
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
                    WritePolicy(browser.PolicyRegistryPath, dohTemplate);
                    WritePolicy(ToWow6432Path(browser.PolicyRegistryPath), dohTemplate);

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
                    DeletePolicyValues(browser.PolicyRegistryPath);
                    DeletePolicyValues(ToWow6432Path(browser.PolicyRegistryPath));

                    results.Add(new PolicyApplyResult
                    {
                        BrowserName = browser.DisplayName,
                        Success = true,
                        Message = "Политики DoH удалены."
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

        private static string ToWow6432Path(string relativePath)
        {
            // SOFTWARE\Policies\... -> SOFTWARE\WOW6432Node\Policies\...
            const string prefix = @"SOFTWARE\";
            if (relativePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return prefix + @"WOW6432Node\" + relativePath.Substring(prefix.Length);
            return @"SOFTWARE\WOW6432Node\" + relativePath;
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

        private static void DeletePolicyValues(string relativePath)
        {
            using (RegistryKey key = Registry.LocalMachine.OpenSubKey(relativePath, true))
            {
                if (key == null)
                    return;

                TryDeleteValue(key, ModeValueName);
                TryDeleteValue(key, TemplatesValueName);
            }
        }

        private static void TryDeleteValue(RegistryKey key, string name)
        {
            try
            {
                if (key.GetValue(name) != null)
                    key.DeleteValue(name, false);
            }
            catch
            {
                // ignore missing values
            }
        }
    }
}
