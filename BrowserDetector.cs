using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace DoHConfigurator
{
    internal enum BrowserKind
    {
        Chrome,
        Edge,
        Yandex,
        Opera,
        OperaGx
    }

    internal sealed class DetectedBrowser
    {
        public BrowserKind Kind { get; set; }
        public string DisplayName { get; set; }
        public string InstallPath { get; set; }
        public bool SupportsPolicy { get; set; }
        public string PolicyRegistryPath { get; set; }
    }

    internal static class BrowserDetector
    {
        public static List<DetectedBrowser> Detect()
        {
            var result = new List<DetectedBrowser>();

            TryAdd(result, BrowserKind.Chrome, "Google Chrome", true,
                @"SOFTWARE\Policies\Google\Chrome",
                BuildPaths(@"Google\Chrome\Application\chrome.exe", localAppDataSub: @"Google\Chrome\Application\chrome.exe"),
                new[] { "Google Chrome" });

            TryAdd(result, BrowserKind.Edge, "Microsoft Edge", true,
                @"SOFTWARE\Policies\Microsoft\Edge",
                BuildPaths(@"Microsoft\Edge\Application\msedge.exe"),
                new[] { "Microsoft Edge" });

            TryAdd(result, BrowserKind.Yandex, "Яндекс.Браузер", true,
                @"SOFTWARE\Policies\YandexBrowser",
                BuildPaths(@"Yandex\YandexBrowser\Application\browser.exe",
                    localAppDataSub: @"Yandex\YandexBrowser\Application\browser.exe"),
                new[] { "Yandex Browser", "Яндекс.Браузер", "Yandex" });

            TryAdd(result, BrowserKind.Opera, "Opera", false, null,
                BuildPaths(@"Opera\opera.exe",
                    localAppDataSub: @"Programs\Opera\opera.exe"),
                new[] { "Opera Stable", "Opera" },
                excludeNames: new[] { "Opera GX", "OperaGX" });

            TryAdd(result, BrowserKind.OperaGx, "Opera GX", false, null,
                BuildPaths(@"Opera GX\opera.exe",
                    localAppDataSub: @"Programs\Opera GX\opera.exe"),
                new[] { "Opera GX Stable", "Opera GX" });

            return result;
        }

        private static string[] BuildPaths(string underProgramFiles, string localAppDataSub = null)
        {
            var list = new List<string>();

            // Real 64-bit Program Files even when process is 32-bit
            string programW6432 = Environment.GetEnvironmentVariable("ProgramW6432");
            if (!string.IsNullOrEmpty(programW6432))
                list.Add(Path.Combine(programW6432, underProgramFiles));

            list.Add(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                underProgramFiles));

            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(programFilesX86))
                list.Add(Path.Combine(programFilesX86, underProgramFiles));

            if (!string.IsNullOrEmpty(localAppDataSub))
            {
                list.Add(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    localAppDataSub));
            }

            return list.ToArray();
        }

        private static void TryAdd(
            List<DetectedBrowser> list,
            BrowserKind kind,
            string displayName,
            bool supportsPolicy,
            string policyPath,
            string[] exePaths,
            string[] uninstallNames,
            string[] excludeNames = null)
        {
            string found = FindExecutable(exePaths);
            if (found == null)
                found = FindFromUninstall(uninstallNames, excludeNames);

            if (found == null)
                return;

            list.Add(new DetectedBrowser
            {
                Kind = kind,
                DisplayName = displayName,
                InstallPath = found,
                SupportsPolicy = supportsPolicy,
                PolicyRegistryPath = policyPath
            });
        }

        private static string FindExecutable(string[] paths)
        {
            foreach (string path in paths)
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    return path;
            }
            return null;
        }

        private static string FindFromUninstall(string[] names, string[] excludeNames)
        {
            RegistryView[] views =
            {
                RegistryView.Registry64,
                RegistryView.Registry32
            };

            foreach (RegistryView view in views)
            {
                string found = FindFromUninstallView(RegistryHive.LocalMachine, view, names, excludeNames);
                if (found != null)
                    return found;
            }

            // Per-user installs
            string userFound = FindFromUninstallView(RegistryHive.CurrentUser, RegistryView.Default, names, excludeNames);
            return userFound;
        }

        private static string FindFromUninstallView(
            RegistryHive hive,
            RegistryView view,
            string[] names,
            string[] excludeNames)
        {
            string[] roots =
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                {
                    foreach (string root in roots)
                    {
                        using (RegistryKey key = baseKey.OpenSubKey(root))
                        {
                            if (key == null)
                                continue;

                            foreach (string subName in key.GetSubKeyNames())
                            {
                                using (RegistryKey sub = key.OpenSubKey(subName))
                                {
                                    if (sub == null)
                                        continue;

                                    string display = sub.GetValue("DisplayName") as string;
                                    if (string.IsNullOrEmpty(display))
                                        continue;

                                    if (IsExcluded(display, excludeNames))
                                        continue;

                                    if (!MatchesAny(display, names))
                                        continue;

                                    string location = sub.GetValue("InstallLocation") as string;
                                    string icon = sub.GetValue("DisplayIcon") as string;

                                    string exe = ResolveExeFromUninstall(location, icon);
                                    if (exe != null)
                                        return exe;

                                    // Known default for Yandex when uninstall has empty paths
                                    string guessed = GuessKnownPaths(display);
                                    if (guessed != null)
                                        return guessed;

                                    return display;
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // ignore registry access issues
            }

            return null;
        }

        private static bool MatchesAny(string display, string[] names)
        {
            foreach (string name in names)
            {
                if (display.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool IsExcluded(string display, string[] excludeNames)
        {
            if (excludeNames == null)
                return false;

            foreach (string name in excludeNames)
            {
                if (display.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static string GuessKnownPaths(string display)
        {
            if (display.IndexOf("Yandex", StringComparison.OrdinalIgnoreCase) >= 0
                || display.IndexOf("Яндекс", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return FindExecutable(BuildPaths(
                    @"Yandex\YandexBrowser\Application\browser.exe",
                    localAppDataSub: @"Yandex\YandexBrowser\Application\browser.exe"));
            }

            return null;
        }

        private static string ResolveExeFromUninstall(string location, string icon)
        {
            if (!string.IsNullOrEmpty(icon))
            {
                string cleaned = icon.Trim('"');
                int comma = cleaned.IndexOf(',');
                if (comma > 0)
                    cleaned = cleaned.Substring(0, comma);

                if (File.Exists(cleaned))
                    return cleaned;
            }

            if (!string.IsNullOrEmpty(location) && Directory.Exists(location))
            {
                string[] candidates =
                {
                    Path.Combine(location, "chrome.exe"),
                    Path.Combine(location, "msedge.exe"),
                    Path.Combine(location, "browser.exe"),
                    Path.Combine(location, "opera.exe"),
                    Path.Combine(location, "Application", "chrome.exe"),
                    Path.Combine(location, "Application", "msedge.exe"),
                    Path.Combine(location, "Application", "browser.exe")
                };

                foreach (string c in candidates)
                {
                    if (File.Exists(c))
                        return c;
                }
            }

            return null;
        }
    }
}
