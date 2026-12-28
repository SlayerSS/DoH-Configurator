using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DoHConfigurator
{
    internal static class Catalog
    {
        const string Source = "https://raw.githubusercontent.com/DNSCrypt/dnscrypt-resolvers/master/v3/public-resolvers.md";
        static readonly string Cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DoHConfigurator", "resolvers.txt");

        static string Field(byte[] data, ref int pos)
        {
            int length = data[pos++];
            string text = Encoding.ASCII.GetString(data, pos, length);
            pos += length;
            return text;
        }

        internal static List<string> Decode(string text)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in text.Split('\n'))
            {
                if (!line.StartsWith("sdns://", StringComparison.Ordinal) || line.Length > 2048)
                    continue;
                try
                {
                    string raw = line.Substring(7).Trim().Replace('-', '+').Replace('_', '/');
                    byte[] d = Convert.FromBase64String(raw.PadRight((raw.Length + 3) / 4 * 4, '='));
                    if (d.Length < 13 || d[0] != 2)
                        continue;
                    int pos = 9;
                    Field(d, ref pos);
                    int hash;
                    do
                    {
                        hash = d[pos++];
                        pos += hash & 127;
                    } while ((hash & 128) != 0);
                    string host = Field(d, ref pos), path = Field(d, ref pos);
                    string url = "https://" + host + path;
                    if (!path.StartsWith("/") || !Wire.Endpoint(url))
                        continue;
                    var u = new Uri(url);
                    if (u.Port != 443 || u.HostNameType != UriHostNameType.Dns || !u.Host.Contains(".") ||
                        !string.Equals(u.Authority, host, StringComparison.OrdinalIgnoreCase) ||
                        u.Host.EndsWith(".local") || u.Host.EndsWith(".onion") || u.Host.EndsWith(".localhost"))
                        continue;
                    if (seen.Add(u.AbsoluteUri))
                        result.Add(u.AbsoluteUri);
                    if (result.Count == 256)
                        break;
                }
                catch (FormatException) { }
                catch (ArgumentException) { }
                catch (IndexOutOfRangeException) { }
            }
            return result;
        }

        const string DirectoryUrl = "https://wifigid.ru/poleznoe-i-interesnoe/dns-dlya-ii";
        static readonly HashSet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "geohide.ru","eu.geohide.ru","us.geohide.ru","dns.dns-ai.ru","cf.dns-ai.ru",
            "dns.magicdns.ru","api.magicinfo.art","dns.dagami.ru","luma.dagami.ru",
            "ad.dagami.ru","doh.dagami.ru","doh.dagami.ru:2053","dns.geodema.love",
            "dns.webshiftvpn.ru","free.pereval.top"
        };

        internal static List<string> SmartUrls(string html)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<string>();
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(
                html, @"https://([A-Za-z0-9.\-:]{1,100})/dns-query(?=[\s<>""'\x60,;)]|$)"))
            {
                if (Allowed.Contains(match.Groups[1].Value) && seen.Add(match.Value))
                    entries.Add(match.Value);
            }
            return entries;
        }

        internal sealed class Result
        {
            internal List<string> Urls = new List<string>();
            internal string Name;
            internal bool FromCache;
            internal bool Failed;
            internal string Label
            {
                get
                {
                    return Name + " " + (Failed ? "недоступен" : Urls.Count.ToString() + (FromCache ? " (кэш)" : ""));
                }
            }
        }

        internal static Task<Result> Load(bool smart, CancellationToken token)
        {
            var path = smart ? Path.Combine(Path.GetDirectoryName(Cache), "smart-dns.txt") : Cache;
            return LoadFrom(smart, token, path, Download);
        }

        internal static async Task<Result> LoadFrom(bool smart, CancellationToken token, string path,
            Func<string, CancellationToken, Task<string>> download)
        {
            var result = new Result { Name = smart ? "Smart DNS" : "DNSCrypt" };
            var old = ReadCache(path);
            var cached = smart ? SmartUrls(old) : Decode(old);
            token.ThrowIfCancellationRequested();
            try
            {
                if (!smart && cached.Count > 0 && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromHours(24))
                {
                    result.Urls = cached;
                    result.FromCache = true;
                    return result;
                }
                var text = await download(smart ? DirectoryUrl : Source, token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                var urls = smart ? SmartUrls(text) : Decode(text);
                if (urls.Count == 0)
                    throw new InvalidDataException("В каталоге нет записей DoH.");
                result.Urls = urls;
                CacheText(path, smart ? string.Join("\n", urls) : text);
            }
            catch (Exception)
            {
                token.ThrowIfCancellationRequested();
                result.Urls = cached;
                result.FromCache = cached.Count > 0;
                result.Failed = cached.Count == 0;
            }
            return result;
        }

        static void CacheText(string path, string value)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, value);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static string ReadCache(string path)
        {
            try
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length <= 2097152 && DateTime.UtcNow - info.LastWriteTimeUtc < TimeSpan.FromDays(7))
                    return File.ReadAllText(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return "";
        }

        static async Task<string> Download(string address, CancellationToken token)
        {
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }))
            {
                client.Timeout = TimeSpan.FromSeconds(10);
                client.MaxResponseContentBufferSize = 2097152;
                using (var response = await client.GetAsync(address, token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
        }
    }
}
