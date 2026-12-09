using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DoHConfigurator
{
    internal sealed class BypassCheckResult
    {
        public string Domain { get; set; }
        public bool DnsOk { get; set; }
        public bool BypassWorks { get; set; }
        public string Address { get; set; }
        public string Detail { get; set; }
        public int ElapsedMs { get; set; }
        public string ServerIp { get; set; }
        public int DohPort { get; set; }
        public bool DotOpen { get; set; }
        public bool DohOpen { get; set; }
        public int DotMs { get; set; }
        public string TlsProtocol { get; set; }
        public string TlsCipher { get; set; }
        public string CertCn { get; set; }
        public string HttpStatus { get; set; }
        public string Layer1 { get; set; }
        public string Layer2 { get; set; }
        public string Layer3 { get; set; }
        public string Layer4 { get; set; }
        public string Region { get; set; }
        public string Isp { get; set; }
    }

    internal static class DohBypassCheck
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DoHConfigurator/1.0");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/dns-message");
            return client;
        }

        public static async Task<string> LookupIspAsync(CancellationToken token)
        {
            try
            {
                using (var client = new HttpClient())
                using (var timeout = new CancellationTokenSource(4000))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, token))
                {
                    client.Timeout = TimeSpan.FromSeconds(5);
                    using (HttpResponseMessage response = await client.GetAsync("http://ip-api.com/line/?fields=isp", linked.Token).ConfigureAwait(false))
                    {
                        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        body = (body ?? "").Trim();
                        if (body.Length > 0 && body.Length < 80)
                            return body;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                // operator lookup is optional
            }

            return "не определён";
        }

        public static List<string> LoadSearchUrls()
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DohServer server in AppConfig.DefaultDohServers)
                AddUrl(list, seen, server.Url);
            foreach (DohServer server in AppConfig.BypassDohServers)
                AddUrl(list, seen, server.Url);

            return list;
        }

        public static async Task<BypassCheckResult> CheckAsync(string dohUrl, string domain, string isp, int timeoutMs, CancellationToken token)
        {
            var started = DateTime.UtcNow;
            var result = new BypassCheckResult
            {
                Domain = domain,
                Address = "",
                Isp = isp ?? "",
                DohPort = 443
            };

            try
            {
                token.ThrowIfCancellationRequested();
                Uri uri;
                if (!Uri.TryCreate((dohUrl ?? "").Trim(), UriKind.Absolute, out uri) || string.IsNullOrEmpty(uri.Host))
                {
                    result.Detail = "Некорректный URL DoH";
                    result.Layer1 = "Слой 1: Не удалось преобразовать хост в IP";
                    return Finish(result, started);
                }

                result.DohPort = uri.IsDefaultPort ? 443 : uri.Port;

                IPAddress[] addresses;
                try
                {
                    addresses = await Task.Run(() => Dns.GetHostAddresses(uri.Host)).ConfigureAwait(false);
                }
                catch
                {
                    result.Detail = "Хост не найден";
                    result.Layer1 = "Слой 1: Не удалось преобразовать хост в IP";
                    return Finish(result, started);
                }

                IPAddress serverIp = null;
                foreach (IPAddress address in addresses)
                {
                    if (address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        serverIp = address;
                        break;
                    }
                }
                if (serverIp == null && addresses.Length > 0)
                    serverIp = addresses[0];
                if (serverIp == null)
                {
                    result.Detail = "Хост не найден";
                    result.Layer1 = "Слой 1: Не удалось преобразовать хост в IP";
                    return Finish(result, started);
                }

                result.ServerIp = serverIp.ToString();
                int portBudget = Math.Min(2500, Math.Max(800, timeoutMs));
                Task<PortProbe> dotProbe = TcpOpenTimed(uri.Host, 853, portBudget, token);
                Task<PortProbe> dohProbe = TcpOpenTimed(uri.Host, result.DohPort, portBudget, token);
                await Task.WhenAll(dotProbe, dohProbe).ConfigureAwait(false);
                result.DotOpen = dotProbe.Result.Open;
                result.DohOpen = dohProbe.Result.Open;
                result.DotMs = dotProbe.Result.Ms;

                if (!result.DotOpen && !result.DohOpen)
                {
                    result.Detail = "Невалидный / порты 853 и " + result.DohPort + " закрыты";
                    result.Layer1 = "Узел не отвечает ни на порт 853 (DoT), ни на " + result.DohPort + " (DoH).";
                    return Finish(result, started);
                }

                if (result.DotOpen && result.DohOpen)
                    result.Layer1 = "Оба порта открыты";
                else if (result.DohOpen)
                    result.Layer1 = "Открыт только DoH (порт 853 закрыт)";
                else
                    result.Layer1 = "Открыт только DoT (порт " + result.DohPort + " закрыт)";

                DnsAnswer doh = null;
                if (result.DohOpen)
                    doh = await QueryDohAsync(uri, domain, timeoutMs, token).ConfigureAwait(false);

                DnsAnswer dot = null;
                if (result.DotOpen)
                {
                    var dotStarted = DateTime.UtcNow;
                    dot = await QueryDotAsync(uri.Host, domain, timeoutMs, token).ConfigureAwait(false);
                    result.DotMs = (int)(DateTime.UtcNow - dotStarted).TotalMilliseconds;
                }

                DnsAnswer chosen = Prefer(doh, dot);
                if (chosen == null || chosen.Ips == null || chosen.Ips.Count == 0)
                {
                    result.Layer2 = chosen != null && !string.IsNullOrEmpty(chosen.Error)
                        ? chosen.Error
                        : "Слой 2: Нет резолва";
                    result.Detail = result.Layer2;
                    result.DnsOk = chosen != null && chosen.Reached;
                    return Finish(result, started);
                }

                result.Address = string.Join(", ", chosen.Ips.ToArray());
                result.DnsOk = true;
                bool sinkhole = true;
                string probeIp = null;
                foreach (string ip in chosen.Ips)
                {
                    if (!IsSinkhole(ip))
                    {
                        sinkhole = false;
                        if (probeIp == null)
                            probeIp = ip;
                    }
                }

                if (sinkhole)
                {
                    result.Layer2 = "Слой 2: служебный адрес";
                    result.Detail = "DNS отвечает, сервис не открылся";
                    return Finish(result, started);
                }

                result.Layer2 = "Слой 2: DNS OK, выдан " + probeIp;
                TlsProbe tls = await ProbeHttpsAsync(probeIp, domain, timeoutMs, token).ConfigureAwait(false);
                result.TlsProtocol = tls.Protocol;
                result.TlsCipher = tls.Cipher;
                result.CertCn = tls.Cn;
                result.HttpStatus = tls.HttpStatus;

                if (!string.IsNullOrEmpty(tls.Protocol))
                    result.Layer3 = "Защита: " + tls.Protocol + (string.IsNullOrEmpty(tls.Cn) ? "" : " (CN=" + tls.Cn + ")");
                else
                    result.Layer3 = string.IsNullOrEmpty(tls.Fail) ? "Слой 3: TLS сбой" : tls.Fail;

                if (tls.Bypass)
                {
                    result.Region = await ReadProxyRegionAsync(probeIp, domain, token).ConfigureAwait(false);
                    result.BypassWorks = true;
                    result.Layer4 = "Слой 4: сайт ответил";
                    result.Detail = string.IsNullOrEmpty(result.Region)
                        ? "сервис открывается"
                        : "сервис открывается · " + result.Region;
                }
                else if (!string.IsNullOrEmpty(tls.Layer4) && tls.Layer4.IndexOf("Google не принял", StringComparison.Ordinal) >= 0)
                {
                    result.Layer4 = tls.Layer4;
                    result.Detail = "Google не принял этот адрес";
                }
                else if (!string.IsNullOrEmpty(tls.Layer4))
                {
                    result.Layer4 = tls.Layer4;
                    result.Detail = "адрес выдан, но сервис не открылся";
                }
                else
                {
                    result.Layer4 = result.Layer3;
                    result.Detail = "адрес выдан, но HTTPS до сервиса не открылся";
                }

                return Finish(result, started);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                result.Detail = ex.Message;
                return Finish(result, started);
            }
        }

        private static void AddUrl(List<string> list, HashSet<string> seen, string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;
            url = url.Trim();
            if (!seen.Add(url))
                return;
            list.Add(url);
        }

        private sealed class PortProbe
        {
            public bool Open;
            public int Ms;
        }

        private sealed class DnsAnswer
        {
            public List<string> Ips;
            public string Error;
            public bool Reached;
        }

        private sealed class TlsProbe
        {
            public bool Bypass;
            public string Protocol;
            public string Cipher;
            public string Cn;
            public string HttpStatus;
            public string Fail;
            public string Layer4;
        }

        private static DnsAnswer Prefer(DnsAnswer doh, DnsAnswer dot)
        {
            if (HasReal(doh))
                return doh;
            if (HasReal(dot))
                return dot;
            if (doh != null && doh.Ips != null && doh.Ips.Count > 0)
                return doh;
            if (dot != null && dot.Ips != null && dot.Ips.Count > 0)
                return dot;
            if (doh != null && !string.IsNullOrEmpty(doh.Error))
                return doh;
            return dot ?? doh;
        }

        private static bool HasReal(DnsAnswer answer)
        {
            if (answer == null || answer.Ips == null)
                return false;
            foreach (string ip in answer.Ips)
            {
                if (!IsSinkhole(ip))
                    return true;
            }
            return false;
        }

        private static BypassCheckResult Finish(BypassCheckResult result, DateTime started)
        {
            result.ElapsedMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
            if (string.IsNullOrEmpty(result.Detail))
                result.Detail = "Нет ответа";
            return result;
        }

        private static bool IsSinkhole(string ip)
        {
            if (string.IsNullOrEmpty(ip))
                return true;
            if (ip == "0.0.0.0" || ip == "127.0.0.1" || ip == "255.255.255.255")
                return true;
            if (ip.StartsWith("127.", StringComparison.Ordinal))
                return true;
            return false;
        }

        private static async Task<PortProbe> TcpOpenTimed(string host, int port, int timeoutMs, CancellationToken token)
        {
            var probe = new PortProbe();
            var started = DateTime.UtcNow;
            TcpClient tcp = new TcpClient();
            try
            {
                token.ThrowIfCancellationRequested();
                Task connect = tcp.ConnectAsync(host, port);
                bool opened = await WaitSocket(tcp, connect, timeoutMs, token).ConfigureAwait(false);
                probe.Ms = (int)(DateTime.UtcNow - started).TotalMilliseconds;
                probe.Open = opened;
                return probe;
            }
            catch
            {
                probe.Ms = (int)(DateTime.UtcNow - started).TotalMilliseconds;
                return probe;
            }
            finally
            {
                tcp.Close();
            }
        }

        private static async Task<bool> WaitSocket(TcpClient tcp, Task connect, int timeoutMs, CancellationToken token)
        {
            using (token.Register(delegate
            {
                try { tcp.Close(); } catch { }
            }))
            {
                Task finished = await Task.WhenAny(connect, Task.Delay(timeoutMs)).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (finished != connect || !tcp.Connected)
                    return false;
                await connect.ConfigureAwait(false);
                return tcp.Connected;
            }
        }

        private static async Task<DnsAnswer> QueryDohAsync(Uri doh, string domain, int timeoutMs, CancellationToken token)
        {
            var answer = new DnsAnswer();
            try
            {
                byte[] query = BuildQuery(domain);
                string dnsParam = ToBase64Url(query);
                string url = doh.AbsoluteUri;
                if (url.IndexOf('?') >= 0)
                    url += "&dns=" + dnsParam;
                else
                    url += "?dns=" + dnsParam;

                using (var cts = new CancellationTokenSource(timeoutMs))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, token))
                using (var request = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    request.Headers.TryAddWithoutValidation("Accept", "application/dns-message");
                    using (HttpResponseMessage response = await Http.SendAsync(request, linked.Token).ConfigureAwait(false))
                    {
                        int code = (int)response.StatusCode;
                        if (code == 429)
                        {
                            answer.Error = "Лимит запросов DoH (HTTP 429)";
                            return answer;
                        }

                        byte[] body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        if (!response.IsSuccessStatusCode)
                        {
                            answer.Error = "Ошибка DoH HTTP " + code;
                            return answer;
                        }

                        answer.Reached = true;
                        answer.Ips = ReadAddresses(body);
                        if (answer.Ips.Count == 0)
                            answer.Error = "Слой 2: Нет резолва";
                        return answer;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                answer.Error = "Таймаут DoH";
                return answer;
            }
            catch (Exception ex)
            {
                token.ThrowIfCancellationRequested();
                answer.Error = "Сбой DoH: " + ex.Message;
                return answer;
            }
        }

        private static async Task<DnsAnswer> QueryDotAsync(string host, string domain, int timeoutMs, CancellationToken token)
        {
            var answer = new DnsAnswer();
            TcpClient tcp = new TcpClient();
            using (token.Register(delegate { try { tcp.Close(); } catch { } }))
            try
            {
                token.ThrowIfCancellationRequested();
                Task connect = tcp.ConnectAsync(host, 853);
                if (!await WaitSocket(tcp, connect, timeoutMs, token).ConfigureAwait(false))
                {
                    answer.Error = "Порт 853 закрыт";
                    return answer;
                }

                using (var ssl = new SslStream(tcp.GetStream(), false, (sender, cert, chain, errors) => true))
                {
                    await ssl.AuthenticateAsClientAsync(host).ConfigureAwait(false);
                    byte[] query = BuildQuery(domain);
                    byte[] packet = new byte[query.Length + 2];
                    packet[0] = (byte)(query.Length >> 8);
                    packet[1] = (byte)(query.Length & 0xff);
                    Buffer.BlockCopy(query, 0, packet, 2, query.Length);
                    await ssl.WriteAsync(packet, 0, packet.Length).ConfigureAwait(false);

                    byte[] header = new byte[2];
                    if (!await ReadExactAsync(ssl, header, timeoutMs).ConfigureAwait(false))
                    {
                        answer.Error = "DoT не вернул ответ";
                        return answer;
                    }

                    int length = (header[0] << 8) | header[1];
                    if (length <= 0 || length > 4096)
                    {
                        answer.Error = "Некорректная длина ответа DoT";
                        return answer;
                    }

                    byte[] body = new byte[length];
                    if (!await ReadExactAsync(ssl, body, timeoutMs).ConfigureAwait(false))
                    {
                        answer.Error = "DoT оборвал ответ";
                        return answer;
                    }

                    answer.Reached = true;
                    answer.Ips = ReadAddresses(body);
                    if (answer.Ips.Count == 0)
                        answer.Error = "Слой 2: Нет резолва";
                    return answer;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                token.ThrowIfCancellationRequested();
                answer.Error = "Сбой DoT: " + ShortError(ex);
                return answer;
            }
            finally
            {
                tcp.Close();
            }
        }

        private static async Task<TlsProbe> ProbeHttpsAsync(string ip, string host, int timeoutMs, CancellationToken token)
        {
            var probe = new TlsProbe();
            TcpClient tcp = new TcpClient();
            using (token.Register(delegate { try { tcp.Close(); } catch { } }))
            try
            {
                token.ThrowIfCancellationRequested();
                Task connect = tcp.ConnectAsync(ip, 443);
                if (!await WaitSocket(tcp, connect, timeoutMs, token).ConfigureAwait(false))
                {
                    probe.Fail = "Слой 3: нет ответа";
                    return probe;
                }

                using (var ssl = new SslStream(tcp.GetStream(), false, (sender, cert, chain, errors) => true))
                {
                    await ssl.AuthenticateAsClientAsync(host).ConfigureAwait(false);
                    probe.Protocol = FormatProtocol(ssl.SslProtocol);
                    probe.Cipher = FormatCipher(ssl);
                    probe.Cn = ReadCn(ssl.RemoteCertificate);

                    string request = "GET / HTTP/1.1\r\nHost: " + host
                        + "\r\nUser-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36"
                        + "\r\nAccept: text/html\r\nConnection: close\r\n\r\n";
                    byte[] bytes = Encoding.ASCII.GetBytes(request);
                    await ssl.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);

                    var buffer = new byte[4096];
                    int read = await ReadSomeAsync(ssl, buffer, timeoutMs).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        probe.Layer4 = "Слой 4: HTTP без ответа";
                        return probe;
                    }

                    string head = Encoding.ASCII.GetString(buffer, 0, read);
                    string status = head;
                    int line = head.IndexOf('\r');
                    if (line > 0)
                        status = head.Substring(0, line);
                    probe.HttpStatus = status.Trim();

                    int code = 0;
                    string[] parts = probe.HttpStatus.Split(' ');
                    if (parts.Length >= 2)
                        int.TryParse(parts[1], out code);

                    string low = head.ToLowerInvariant();
                    if (low.Contains("роскомнадзор") || low.Contains("доступ ограничен") || low.Contains("заблокирован"))
                    {
                        probe.Layer4 = "Слой 4: страница недоступна" + (code > 0 ? " (HTTP " + code + ")" : "");
                        return probe;
                    }
                    if (low.Contains("cloudflare") || low.Contains("cf-browser") || low.Contains("attention required"))
                    {
                        probe.Layer4 = "Слой 4: Cloudflare" + (code > 0 ? " (HTTP " + code + ")" : "");
                        return probe;
                    }
                    if (code == 451)
                    {
                        probe.Layer4 = "Слой 4: регион не принят (HTTP 451)";
                        return probe;
                    }
                    if (IsGoogleSorry(low))
                    {
                        probe.Layer4 = "Слой 4: Google не принял адрес";
                        return probe;
                    }
                    if (code >= 200 && code < 400)
                    {
                        probe.Bypass = true;
                        return probe;
                    }

                    probe.Layer4 = code > 0 ? "Слой 4: HTTP " + code : "Слой 4: HTTP без статуса";
                    return probe;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                token.ThrowIfCancellationRequested();
                probe.Fail = ClassifyTls(ex);
                return probe;
            }
            finally
            {
                tcp.Close();
            }
        }

        private static async Task<string> ReadProxyRegionAsync(string ip, string host, CancellationToken token)
        {
            TcpClient tcp = new TcpClient();
            using (var limit = new CancellationTokenSource(4000))
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, token))
            using (linked.Token.Register(delegate { try { tcp.Close(); } catch { } }))
            try
            {
                Task connect = tcp.ConnectAsync(ip, 443);
                if (!await WaitSocket(tcp, connect, 4000, linked.Token).ConfigureAwait(false))
                    return "";

                using (var ssl = new SslStream(tcp.GetStream(), false, (sender, cert, chain, errors) => true))
                {
                    await ssl.AuthenticateAsClientAsync(host).ConfigureAwait(false);
                    string request = "GET /cdn-cgi/trace HTTP/1.1\r\nHost: " + host + "\r\nUser-Agent: DoHConfigurator/1.0\r\nConnection: close\r\n\r\n";
                    byte[] bytes = Encoding.ASCII.GetBytes(request);
                    await ssl.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);
                    var buffer = new byte[2048];
                    int read = await ReadSomeAsync(ssl, buffer, 4000).ConfigureAwait(false);
                    if (read <= 0)
                        return "";
                    return ParseLoc(Encoding.ASCII.GetString(buffer, 0, read));
                }
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                return "";
            }
            catch
            {
                return "";
            }
            finally
            {
                tcp.Close();
            }
        }

        private static bool IsGoogleSorry(string head)
        {
            if (string.IsNullOrEmpty(head))
                return false;
            return head.Contains("/sorry/")
                || head.Contains("sorry/index")
                || head.Contains("unusual traffic")
                || head.Contains("detected unusual traffic")
                || head.Contains("our systems have detected");
        }

        private static string ParseLoc(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            string colo = "";
            string[] lines = text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.StartsWith("loc=", StringComparison.OrdinalIgnoreCase))
                {
                    string loc = line.Substring(4).Trim();
                    if (loc.Length >= 2 && loc.Length <= 8)
                        return loc.ToUpperInvariant();
                }
                if (line.StartsWith("colo=", StringComparison.OrdinalIgnoreCase) && colo.Length == 0)
                    colo = line.Substring(5).Trim();
            }
            if (colo.Length >= 2 && colo.Length <= 8)
                return colo.ToUpperInvariant();
            return "";
        }

        private static string ClassifyTls(Exception ex)
        {
            string text = ex.ToString().ToLowerInvariant();
            if (text.Contains("reset") || text.Contains("forcibly") || text.Contains("разор"))
                return "Слой 3: соединение сброшено";
            if (ex is TimeoutException || text.Contains("timed out") || text.Contains("таймаут"))
                return "Слой 3: нет ответа";
            return "Слой 3: TLS сбой";
        }

        private static string ShortError(Exception ex)
        {
            string message = ex.Message ?? "";
            if (message.Length > 80)
                return message.Substring(0, 80);
            return message;
        }

        private static string FormatProtocol(SslProtocols protocol)
        {
            int value = (int)protocol;
            if (value == 12288)
                return "TLSv1.3";
            if (value == 3072)
                return "TLSv1.2";
            if (value == 768)
                return "TLSv1.1";
            if (value == 192)
                return "TLSv1.0";
            return protocol.ToString();
        }

        private static string FormatCipher(SslStream ssl)
        {
            int version = (int)ssl.SslProtocol;
            if (version == 12288 && ssl.CipherAlgorithm == CipherAlgorithmType.Aes256)
                return "TLS_AES_256_GCM_SHA384";
            if (version == 12288 && ssl.CipherAlgorithm == CipherAlgorithmType.Aes128)
                return "TLS_AES_128_GCM_SHA256";
            return ssl.CipherAlgorithm + "-" + ssl.CipherStrength + " / " + ssl.HashAlgorithm;
        }

        private static string ReadCn(X509Certificate certificate)
        {
            if (certificate == null)
                return "";
            try
            {
                var cert = new X509Certificate2(certificate);
                string name = cert.GetNameInfo(X509NameType.SimpleName, false);
                return name ?? "";
            }
            catch
            {
                return "";
            }
        }

        private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, int timeoutMs)
        {
            int offset = 0;
            while (offset < buffer.Length)
            {
                int read = await ReadSomeAsync(stream, buffer, timeoutMs, offset, buffer.Length - offset).ConfigureAwait(false);
                if (read <= 0)
                    return false;
                offset += read;
            }
            return true;
        }

        private static Task<int> ReadSomeAsync(Stream stream, byte[] buffer, int timeoutMs)
        {
            return ReadSomeAsync(stream, buffer, timeoutMs, 0, buffer.Length);
        }

        private static async Task<int> ReadSomeAsync(Stream stream, byte[] buffer, int timeoutMs, int offset, int count)
        {
            Task<int> read = stream.ReadAsync(buffer, offset, count);
            Task finished = await Task.WhenAny(read, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (finished != read)
                return -1;
            return await read.ConfigureAwait(false);
        }

        private static byte[] BuildQuery(string domain)
        {
            var body = new List<byte>();
            foreach (string label in domain.Split('.'))
            {
                byte[] raw = Encoding.ASCII.GetBytes(label);
                body.Add((byte)raw.Length);
                body.AddRange(raw);
            }
            body.Add(0);
            body.AddRange(new byte[] { 0, 1, 0, 1 });

            var packet = new List<byte>();
            packet.AddRange(new byte[] { 0x12, 0x34, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 });
            packet.AddRange(body);
            return packet.ToArray();
        }

        private static string ToBase64Url(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static List<string> ReadAddresses(byte[] msg)
        {
            var ips = new List<string>();
            if (msg == null || msg.Length < 12)
                return ips;

            int qd = (msg[4] << 8) | msg[5];
            int an = (msg[6] << 8) | msg[7];
            int i = 12;

            for (int q = 0; q < qd && i < msg.Length; q++)
            {
                i = SkipName(msg, i);
                i += 4;
            }

            for (int a = 0; a < an && i + 10 <= msg.Length; a++)
            {
                i = SkipName(msg, i);
                if (i + 10 > msg.Length)
                    break;

                int type = (msg[i] << 8) | msg[i + 1];
                int rdlen = (msg[i + 8] << 8) | msg[i + 9];
                i += 10;
                if (type == 1 && rdlen == 4 && i + 4 <= msg.Length)
                    ips.Add(new IPAddress(new byte[] { msg[i], msg[i + 1], msg[i + 2], msg[i + 3] }).ToString());
                i += rdlen;
            }

            return ips;
        }

        private static int SkipName(byte[] msg, int i)
        {
            while (i < msg.Length)
            {
                byte len = msg[i];
                if (len == 0)
                    return i + 1;
                if ((len & 0xC0) == 0xC0)
                    return i + 2;
                i += 1 + len;
            }
            return i;
        }
    }
}
