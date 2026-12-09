using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Microsoft.Win32;

namespace DoHConfigurator
{
    internal sealed class WindowsDnsResult
    {
        public bool Ok;
        public string Message;
    }

    internal static class WindowsDns
    {
        private sealed class Adapter
        {
            public string Name;
            public string Id;
        }

        public static WindowsDnsResult Apply(string dohUrl, string knownIp)
        {
            Uri uri;
            if (!Uri.TryCreate((dohUrl ?? "").Trim(), UriKind.Absolute, out uri) || string.IsNullOrEmpty(uri.Host))
                return Fail("Некорректный адрес для Windows.");

            string ip = knownIp;
            if (string.IsNullOrWhiteSpace(ip))
                ip = Resolve(uri.Host);
            if (string.IsNullOrWhiteSpace(ip))
                return Fail("Не удалось узнать IP сервера " + uri.Host + ".");

            List<Adapter> adapters = ActiveAdapters();
            if (adapters.Count == 0)
                return Fail("Нет активного сетевого адаптера с интернетом.");

            AppState state = AppState.Load();
            if (string.IsNullOrWhiteSpace(state.WindowsDnsBackup))
                state.WindowsDnsBackup = Snapshot(adapters);
            state.WindowsDohIp = ip;
            state.Save();

            string ignored;
            Run("dns delete encryption server=" + ip, out ignored);
            bool encrypted = Run(
                "dns add encryption server=" + ip + " dohtemplate=" + dohUrl.Trim() + " autoupgrade=yes udpfallback=no",
                out ignored);

            var failed = new List<string>();
            foreach (Adapter adapter in adapters)
            {
                string output;
                bool ok = Run(
                    "interface ipv4 set dnsservers name=\"" + adapter.Name.Replace("\"", "") + "\" source=static address=" + ip + " validate=no",
                    out output);
                if (!ok)
                    failed.Add(adapter.Name);
            }

            if (failed.Count == adapters.Count)
                return Fail("Windows не приняла DNS. " + (ignored ?? ""));

            if (!encrypted)
                return new WindowsDnsResult
                {
                    Ok = true,
                    Message = "Windows смотрит на " + ip + ", но DoH-шифрование не включилось."
                };

            string names = string.Join(", ", adapters.ConvertAll(a => a.Name).ToArray());
            return new WindowsDnsResult
            {
                Ok = true,
                Message = "Windows использует DoH " + uri.Host + " (" + ip + ") на: " + names + "."
            };
        }

        public static WindowsDnsResult Restore()
        {
            AppState state = AppState.Load();
            if (string.IsNullOrWhiteSpace(state.WindowsDnsBackup) && string.IsNullOrWhiteSpace(state.WindowsDohIp))
                return Fail("Для Windows нечего сбрасывать.");

            string ignored;
            if (!string.IsNullOrWhiteSpace(state.WindowsDohIp))
                Run("dns delete encryption server=" + state.WindowsDohIp.Trim(), out ignored);

            var failed = new List<string>();
            string[] lines = (state.WindowsDnsBackup ?? "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in lines)
            {
                string[] parts = raw.Trim().Split('\t');
                if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]))
                    continue;
                string name = parts[0].Replace("\"", "");
                string mode = parts[1];
                string servers = parts.Length > 2 ? parts[2] : "";
                if (!RestoreAdapter(name, mode, servers))
                    failed.Add(name);
            }

            state.WindowsDnsBackup = null;
            state.WindowsDohIp = null;
            state.Save();

            if (failed.Count > 0)
                return Fail("Не удалось вернуть DNS: " + string.Join(", ", failed.ToArray()));
            return new WindowsDnsResult { Ok = true, Message = "Прежний DNS Windows восстановлен." };
        }

        private static bool RestoreAdapter(string name, string mode, string servers)
        {
            string output;
            if (!string.Equals(mode, "static", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(servers))
                return Run("interface ipv4 set dnsservers name=\"" + name + "\" source=dhcp", out output);

            string[] ips = servers.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (ips.Length == 0)
                return Run("interface ipv4 set dnsservers name=\"" + name + "\" source=dhcp", out output);

            bool ok = Run(
                "interface ipv4 set dnsservers name=\"" + name + "\" source=static address=" + ips[0] + " validate=no",
                out output);
            for (int i = 1; i < ips.Length; i++)
            {
                ok = Run(
                    "interface ipv4 add dnsservers name=\"" + name + "\" address=" + ips[i] + " index=" + (i + 1) + " validate=no",
                    out output) && ok;
            }
            return ok;
        }

        private static string Snapshot(List<Adapter> adapters)
        {
            var lines = new List<string>();
            foreach (Adapter adapter in adapters)
            {
                string nameServer = "";
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                        @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + adapter.Id))
                    {
                        if (key != null)
                            nameServer = (key.GetValue("NameServer") as string) ?? "";
                    }
                }
                catch
                {
                    nameServer = "";
                }

                nameServer = nameServer.Trim();
                if (nameServer.Length == 0)
                    lines.Add(adapter.Name + "\tdhcp\t");
                else
                    lines.Add(adapter.Name + "\tstatic\t" + nameServer.Replace(" ", ","));
            }
            return string.Join("\n", lines.ToArray());
        }

        private static List<Adapter> ActiveAdapters()
        {
            var list = new List<Adapter>();
            NetworkInterface[] all = NetworkInterface.GetAllNetworkInterfaces();
            foreach (NetworkInterface nic in all)
            {
                if (!IsCandidate(nic))
                    continue;
                if (!HasGateway(nic))
                    continue;
                list.Add(new Adapter { Name = nic.Name, Id = nic.Id });
            }
            if (list.Count > 0)
                return list;

            foreach (NetworkInterface nic in all)
            {
                if (!IsCandidate(nic))
                    continue;
                if (nic.NetworkInterfaceType != NetworkInterfaceType.Ethernet
                    && nic.NetworkInterfaceType != NetworkInterfaceType.Wireless80211
                    && nic.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet)
                    continue;
                list.Add(new Adapter { Name = nic.Name, Id = nic.Id });
            }
            return list;
        }

        private static bool IsCandidate(NetworkInterface nic)
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
                return false;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback
                || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                return false;
            string name = (nic.Name ?? "") + " " + (nic.Description ?? "");
            string[] skip = { "vEthernet", "WSL", "Hyper-V", "VirtualBox", "VMware", "Bluetooth", "Loopback" };
            foreach (string token in skip)
            {
                if (name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
            return true;
        }

        private static bool HasGateway(NetworkInterface nic)
        {
            foreach (GatewayIPAddressInformation gateway in nic.GetIPProperties().GatewayAddresses)
            {
                if (gateway.Address == null)
                    continue;
                if (gateway.Address.AddressFamily != AddressFamily.InterNetwork)
                    continue;
                if (gateway.Address.Equals(IPAddress.Any) || gateway.Address.Equals(IPAddress.None))
                    continue;
                return true;
            }
            return false;
        }

        private static string Resolve(string host)
        {
            try
            {
                foreach (IPAddress address in Dns.GetHostAddresses(host))
                {
                    if (address.AddressFamily == AddressFamily.InterNetwork)
                        return address.ToString();
                }
            }
            catch
            {
                return null;
            }
            return null;
        }

        private static bool Run(string args, out string output)
        {
            output = "";
            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = args,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.GetEncoding(866),
                    StandardErrorEncoding = Encoding.GetEncoding(866)
                };
                using (Process process = Process.Start(info))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(20000))
                    {
                        try { process.Kill(); } catch { }
                        output = "netsh не ответил";
                        return false;
                    }
                    output = (stdout + " " + stderr).Trim();
                    return process.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                output = ex.Message;
                return false;
            }
        }

        private static WindowsDnsResult Fail(string message)
        {
            return new WindowsDnsResult { Ok = false, Message = message };
        }
    }
}
