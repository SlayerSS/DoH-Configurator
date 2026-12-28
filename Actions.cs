using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static DoHConfigurator.UiTheme;

namespace DoHConfigurator
{
    internal sealed partial class MainForm
    {
        void SaveLists()
        {
            var state = AppState.Load();
            state.Hosts = string.Join("\n", Hosts);
            state.TargetHosts = EncodeMap(_targetLists);
            state.Favorites = string.Join("\n", favorites);
            state.CustomServices = string.Join("\n", _services.Where(x => x.Custom).Select(x => x.Title + "\t" + x.Host));
            state.Save();
        }

        void ToggleFavorite()
        {
            var row = Selected;
            if (row == null || busy)
                return;
            if (!favorites.Add(row.Url))
                favorites.Remove(row.Url);
            SaveLists();
            if (scope.SelectedIndex == 2 && !favorites.Contains(row.Url))
                ResetRows();
            else
                ShowRows(row);
        }

        void MenuAt(Control button, Action<ContextMenuStrip> fill)
        {
            var m = new ContextMenuStrip { Font = BodyFont, ShowImageMargin = false, Padding = new Padding(4) };
            fill(m);
            m.Closed += (s, e) => BeginInvoke((Action)(() => m.Dispose()));
            m.Show(button, new Point(0, button.Height));
        }
        void Manage()
        {
            var item = Selected;
            MenuAt(tools, m =>
            {
                m.Items.Add("Добавить DNS…", null, (s, e) =>
                {
                    string raw = Popups.Input(this, "Новый сервер", "Имя сервера или полный URL DNS-over-HTTPS");
                    if (string.IsNullOrWhiteSpace(raw))
                        return;
                    string url = AppConfig.ResolveDohUrl(raw);
                    if (!Wire.Endpoint(url) || (raw.Contains("://") && !Wire.Endpoint(raw)))
                    {
                        SetStatus("Проверь адрес. Нужен HTTPS URL или имя сервера.", true);
                        return;
                    }
                    AddUrl(url);
                });
                m.Items.Add("Скопировать полный URL", null, (s, e) => CopyText(item.Url, "URL скопирован")).Enabled = item != null;
                m.Items.Add("Убрать из списка сервиса", null, (s, e) =>
                {
                    Hosts.Remove(item.Url);
                    SaveLists();
                    ShowServiceList();
                }).Enabled = item != null && Hosts.Contains(item.Url);
                m.Items.Add("Очистить список сервиса…", null, (s, e) =>
                {
                    if (MessageBox.Show(this, "Очистить список для " + Target.Title + "?", "Удаление адресов", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                        return;
                    Hosts.Clear();
                    SaveLists();
                    ShowServiceList();
                }).Enabled = Hosts.Count > 0;
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add("Добавить сервис…", null, (s, e) => NewService());
                m.Items.Add("Удалить свой сервис…", null, (s, e) =>
                {
                    if (MessageBox.Show(this, "Удалить " + Target.Title + " и его список DNS?", "Сервисы", MessageBoxButtons.YesNo) != DialogResult.Yes)
                        return;
                    var old = Target;
                    _services.Remove(old);
                    _targetLists.Remove(old.Host);
                    loading = true;
                    service.SelectedIndex = 0;
                    service.Items.Remove(old);
                    loading = false;
                    SaveLists();
                    ShowServiceList();
                }).Enabled = Target.Custom;
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add("Запросить Fast Relay…", null, async (s, e) => await RequestRelay());
            });
        }

        void ShowServiceList()
        {
            if (scope.SelectedIndex == 0)
                ResetRows();
            else
                scope.SelectedIndex = 0;
        }
        void AddUrl(string address)
        {
            if (!Wire.Endpoint(address))
            {
                SetStatus("Некорректный адрес DNS", true);
                return;
            }
            var url = new Uri(address).AbsoluteUri;
            if (!Hosts.Contains(url))
            {
                Hosts.Add(url);
                SaveLists();
            }
            ShowServiceList();
            ShowRows(entries.Find(x => x.Url == url));
            SetStatus("В списке сервиса   ·   " + new Uri(url).Authority);
        }
        void NewService()
        {
            var input = Popups.Input(this, "Новый сервис", "Домен сайта, например example.org");
            if (string.IsNullOrWhiteSpace(input))
                return;
            string host = NormalizeHost(input);
            if (Uri.CheckHostName(host) != UriHostNameType.Dns || !host.Contains(".") || IsRemovedService(host))
            {
                SetStatus("Недопустимый домен сервиса", true);
                return;
            }
            var existing = FindService(host);
            if (existing != null)
            {
                service.SelectedItem = existing;
                return;
            }
            string title = Popups.Input(this, "Название сервиса", "Как назвать сервис в списке?", host);
            if (string.IsNullOrWhiteSpace(title))
                return;
            var item = new ServiceItem { Title = title.Replace("\t", " "), Host = host, Custom = true };
            _services.Add(item);
            service.Items.Add(item);
            service.SelectedItem = item;
            ShowServiceList();
            SaveLists();
        }

        async Task RequestRelay()
        {
            if (busy || MessageBox.Show(this, "Запросить адрес у внешнего сервиса wlrus.cfd?", "Fast Relay", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            cancel = new CancellationTokenSource();
            busy = true;
            RefreshActions();
            SetStatus("Получаю адрес Fast Relay…");
            try
            {
                var issue = await RelayService.RequestAsync(cancel.Token);
                if (IsDisposed || cancel.IsCancellationRequested)
                    return;
                busy = false;
                if (issue.Personal)
                {
                    var state = AppState.Load();
                    state.RelayDoh = issue.Url;
                    state.Save();
                }
                AddUrl(issue.Url);
                SetStatus(issue.Message, !issue.Personal);
            }
            catch (OperationCanceledException) { if (!IsDisposed) SetStatus("Запрос остановлен"); }
            catch (Exception ex) { if (!IsDisposed) SetStatus(ex.Message, true); }
            finally { busy = false; cancel.Dispose(); cancel = null; if (!IsDisposed) RefreshActions(); }
        }

        void Reports()
        {
            MenuAt(report, m =>
            {
                m.Items.Add("Скопировать отчёт", null, (s, e) =>
                {
                    string text = Target.Host + " · DNS Windows " + systemDns + " · Ответ " + systemAnswer + Environment.NewLine;
                    CopyText(text + string.Join(Environment.NewLine, entries.Where(x => x.Result != null).Select(x => x.Host + Environment.NewLine +
                        BuildDetails(x.Result, Target.Title, Target.Host) + Environment.NewLine)), "Отчёт скопирован");
                });
                m.Items.Add("Скопировать рабочие URL", null, (s, e) => CopyText(string.Join(Environment.NewLine, entries.Where(x => x.Good).Select(x => x.Url)),
                    "Полные URL скопированы. Они могут содержать личные ключи.")).Enabled = entries.Any(x => x.Good);
                m.Items.Add("Сохранить CSV…", null, (s, e) => Export());
                m.Items.Add("Текущий DNS Windows", null, (s, e) => MessageBox.Show(this, systemDns + "\n" + Target.Host + "   ·   " + systemAnswer, "Системный DNS"));
            });
        }
        void Details()
        {
            var row = Selected;
            if (row == null)
                return;
            string text = row.Host + "   ·   " + row.Status + Environment.NewLine + Environment.NewLine;
            if (row.Result != null)
                text += BuildDetails(row.Result, Target.Title, Target.Host) + "\n" + row.Result.Detail;
            else if (busy)
                text += "Проверка ещё не завершена.";
            else
                text += "Выбери «Проверить DNS» для проверки списка или «Вручную» для настройки без теста.";
            MessageBox.Show(this, text, "Диагностика сервера", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        void CopyText(string value, string message)
        {
            try
            {
                Clipboard.SetText(value);
                SetStatus(message);
            }
            catch (Exception e) { SetStatus(e.Message, true); }
        }
        void Export()
        {
            using (var dialog = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "DoH-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                using (var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
                {
                    writer.WriteLine("Цель;Узел;DoH мс;Всего мс;Ответ;DoT;HTTPS;Итог");
                    foreach (var row in entries.Where(x => x.Result != null))
                    {
                        var x = row.Result;
                        writer.WriteLine(string.Join(";", Cell(Target.Host), Cell(row.Host), x.DohMs.ToString(), x.ElapsedMs.ToString(), Cell(x.Address), Cell(x.DotResult), Cell(x.HttpStatus), Cell(x.Detail)));
                    }
                }
                SetStatus("Отчёт сохранён   ·   " + Path.GetFileName(dialog.FileName));
            }
        }

        async Task Configure(string action, Entry item)
        {
            if (locking || busy || action == "apply" && (item == null || !item.Good))
                return;
            locking = true;
            try
            {
                string url = action == "reset" ? "" : item == null ? "" : item.Url;
                string ip = null;
                SetStatus("Ищу установленные браузеры…");
                Enabled = false;
                var browsers = await Task.Run(BrowserDetector.Detect);
                Enabled = true;
                using (var d = new Destination(browsers, action, item))
                {
                    SetStatus("");
                    if (d.ShowDialog(this) != DialogResult.OK)
                        return;
                    if (action == "manual")
                    {
                        using (var input = new Manual(url, d.Windows))
                        {
                            if (input.ShowDialog(this) != DialogResult.OK)
                                return;
                            url = input.Endpoint;
                            ip = input.IPv4;
                        }
                    }
                    if (!d.Windows && d.Selection.Count == 0)
                        return;
                    var state = AppState.Load();
                    state.PendingAction = action;
                    state.PendingIp = ip;
                    state.PendingDoh = url;
                    state.PendingWindows = d.Windows ? "1" : "0";
                    state.PendingBrowsers = string.Join(",", d.Selection.Select(b => b.Kind.ToString()));
                    state.LastResult = state.LastResultOk = null;
                    state.Save();
                }
                SetStatus("Подтверди изменения в системном окне…");
                Enabled = false;
                await Task.Run(delegate
                {
                    Process process;
                    try
                    {
                        process = Process.Start(new ProcessStartInfo { FileName = Application.ExecutablePath, Arguments = "--elevated-pending", UseShellExecute = true, Verb = "runas" });
                    }
                    catch { AppState.Load().ClearPending(); throw; }
                    using (process)
                        process.WaitForExit();
                });
                var done = AppState.Load();
                bool ok = done.LastResultOk == "1" && string.IsNullOrEmpty(done.PendingAction);
                string message = done.LastResult ?? "Не получено подтверждение. Проверь настройки.";
                if (ok)
                {
                    FlushDnsCache();
                    systemDns = await Task.Run(ReadSystemDns);
                    if (action == "manual")
                        message += " Доступность не проверялась.";
                    if (action == "apply")
                    {
                        SetStatus("Проверяю сервер после записи…");
                        string host = Target.Host;
                        var probe = await Task.Run(() => DohBypassCheck.CheckAsync(url, host, "", 6000, CancellationToken.None));
                        message += probe.BypassWorks ? "\nПрямой тест DoH и HTTPS прошёл." : "\nПрямой тест не прошёл. При необходимости нажми «Восстановить».";
                        ok = probe.BypassWorks;
                    }
                }
                Enabled = true;
                SetStatus(message.Replace("\n", " "), !ok || action == "manual");
                MessageBox.Show(this, message, "Результат настройки", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception e) { Enabled = true; SetStatus(e.Message, true); MessageBox.Show(this, e.Message, "Настройки DNS"); }
            finally { Enabled = true; locking = false; }
        }
        private static string Cell(string value)
        {
            value = (value ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (value.Length > 0 && "=+-@".IndexOf(value[0]) >= 0)
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private sealed class ServiceItem
        {
            public string Title;
            public string Host;
            public bool Custom;
            public override string ToString()
            {
                return Title;
            }
        }

        private void LoadServices(AppState state)
        {
            _services.Clear();
            foreach (string[] pair in AppConfig.CheckTargets)
                _services.Add(new ServiceItem { Title = pair[0], Host = pair[1], Custom = false });

            if (state == null || string.IsNullOrWhiteSpace(state.CustomServices))
                return;

            string[] lines = state.CustomServices.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                string[] parts = line.Split('\t');
                if (parts.Length < 2)
                    continue;
                string title = parts[0].Trim();
                string host = NormalizeHost(parts[1]);
                if (string.IsNullOrEmpty(host) || FindService(host) != null || IsRemovedService(host))
                    continue;
                if (string.IsNullOrEmpty(title))
                    title = host;
                _services.Add(new ServiceItem { Title = title, Host = host, Custom = true });
            }
        }

        private void LoadStoredLists(AppState state)
        {
            DecodeMap(state.TargetHosts, _targetLists);
            if (_targetLists.Count == 0 && state != null && !string.IsNullOrWhiteSpace(state.Hosts))
            {
                var migrated = new List<string>();
                string[] lines = state.Hosts.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string raw in lines)
                {
                    string url = AppConfig.ResolveDohUrl(raw);
                    if (!string.IsNullOrEmpty(url) && !migrated.Contains(url))
                        migrated.Add(url);
                }
                if (migrated.Count > 0)
                    _targetLists["gemini.google.com"] = migrated;
            }
        }

        private static void DecodeMap(string text, Dictionary<string, List<string>> map)
        {
            map.Clear();
            if (string.IsNullOrWhiteSpace(text))
                return;
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                string[] parts = line.Split('\t');
                if (parts.Length == 0 || string.IsNullOrWhiteSpace(parts[0]))
                    continue;
                var urls = new List<string>();
                for (int i = 1; i < parts.Length; i++)
                {
                    string url = AppConfig.ResolveDohUrl(parts[i]);
                    if (!string.IsNullOrEmpty(url) && !urls.Contains(url))
                        urls.Add(url);
                }
                map[parts[0].Trim()] = urls;
            }
        }

        private static string EncodeMap(Dictionary<string, List<string>> map)
        {
            var lines = new List<string>();
            foreach (KeyValuePair<string, List<string>> pair in map)
            {
                var parts = new List<string>();
                parts.Add(pair.Key);
                if (pair.Value != null)
                    parts.AddRange(pair.Value);
                lines.Add(string.Join("\t", parts.ToArray()));
            }
            return string.Join("\n", lines.ToArray());
        }

        private ServiceItem FindService(string host)
        {
            foreach (ServiceItem item in _services)
            {
                if (string.Equals(item.Host, host, StringComparison.OrdinalIgnoreCase))
                    return item;
            }
            return null;
        }

        private static string NormalizeHost(string raw)
        {
            raw = (raw ?? "").Trim().ToLowerInvariant();
            if (raw.StartsWith("https://", StringComparison.Ordinal))
                raw = raw.Substring(8);
            else if (raw.StartsWith("http://", StringComparison.Ordinal))
                raw = raw.Substring(7);
            int slash = raw.IndexOf('/');
            if (slash >= 0)
                raw = raw.Substring(0, slash);
            int colon = raw.IndexOf(':');
            if (colon >= 0)
                raw = raw.Substring(0, colon);
            return raw.Trim().TrimEnd('.');
        }

        private static bool IsRemovedService(string host)
        {
            host = (host ?? "").ToLowerInvariant();
            return host.IndexOf("instagram", StringComparison.Ordinal) >= 0
                || host.IndexOf("facebook", StringComparison.Ordinal) >= 0
                || host.IndexOf("discord", StringComparison.Ordinal) >= 0
                || host.IndexOf("youtube", StringComparison.Ordinal) >= 0
                || host.IndexOf("youtu.be", StringComparison.Ordinal) >= 0;
        }

        private static string ReadSystemDns()
        {
            try
            {
                var found = new List<string>();
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up)
                        continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    foreach (System.Net.IPAddress address in nic.GetIPProperties().DnsAddresses)
                    {
                        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                            continue;
                        string text = address.ToString();
                        if (!found.Contains(text))
                            found.Add(text);
                    }
                }
                if (found.Count == 0)
                    return "не найден";
                return string.Join(", ", found.ToArray());
            }
            catch
            {
                return "не найден";
            }
        }

        private static string BuildDetails(BypassCheckResult check, string title, string target)
        {
            if (check == null)
                return "• Нет данных";

            var lines = new List<string>();
            lines.Add("• Режим проверки: " + title);
            lines.Add("• Проверяемый адрес: " + target);
            lines.Add("• DoH AAAA — " + (check.Ipv6 ?? "нет данных"));
            lines.Add("• IP хоста DoH (системный DNS): " + (string.IsNullOrEmpty(check.ServerIp) ? "нет" : check.ServerIp));
            lines.Add("• Выданный IP (" + title + "): " + (string.IsNullOrEmpty(check.Address) ? "нет" : check.Address));
            string dot = check.DotOpen ? check.DotMs + " мс" : "закрыт";
            lines.Add("• DoH " + check.DohMs + " мс · DoT отдельно — " + (check.DotResult ?? "нет ответа"));
            lines.Add("• TCP 853 / Общее время: " + dot + " / " + check.ElapsedMs + " мс");
            lines.Add("• Порт 853 (DoT): " + (check.DotOpen ? "открыт" : "закрыт"));
            lines.Add("• Порт " + (check.DohPort > 0 ? check.DohPort : 443) + " (DoH): " + (check.DohOpen ? "открыт" : "закрыт"));
            if (!string.IsNullOrEmpty(check.Layer1))
                lines.Add("• " + check.Layer1);
            if (!string.IsNullOrEmpty(check.Layer2))
                lines.Add("• " + check.Layer2);
            if (!string.IsNullOrEmpty(check.Layer3))
                lines.Add("• " + check.Layer3);
            if (!string.IsNullOrEmpty(check.TlsCipher))
                lines.Add("• Шифр: " + check.TlsCipher);
            if (!string.IsNullOrEmpty(check.Region))
                lines.Add("• Регион прокси: " + check.Region);
            if (check.BypassWorks && !string.IsNullOrEmpty(check.HttpStatus))
                lines.Add("• HTTPS 443 (" + check.HttpStatus + ") · проверена главная страница");
            else if (!string.IsNullOrEmpty(check.Layer4))
                lines.Add("• " + check.Layer4);
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        private static void FlushDnsCache()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, "ipconfig.exe"),
                    Arguments = "/flushdns",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch
            {
                // cache flush is optional
            }
        }

        private static async Task<string> LookupSystemAnswer(string domain, CancellationToken token)
        {
            try
            {
                Task<string> lookup = Task.Run(delegate
                {
                    System.Net.IPAddress[] addresses = System.Net.Dns.GetHostAddresses(domain);
                    var ips = new List<string>();
                    bool sink = true;
                    foreach (System.Net.IPAddress address in addresses)
                    {
                        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                            continue;
                        string text = address.ToString();
                        ips.Add(text);
                        if (text != "0.0.0.0" && !text.StartsWith("127.", StringComparison.Ordinal))
                            sink = false;
                    }
                    if (ips.Count == 0)
                        return "нет A-записи";
                    string joined = string.Join(", ", ips.ToArray());
                    return sink ? joined + " (заглушка)" : joined;
                });
                Task finished = await Task.WhenAny(lookup, Task.Delay(3000, token));
                token.ThrowIfCancellationRequested();
                if (finished != lookup)
                    return "таймаут";
                return await lookup;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return "не резолвится";
            }
        }

    }
}
