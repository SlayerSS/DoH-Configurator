using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DoHConfigurator
{
    internal sealed class RelayIssue
    {
        public bool Personal { get; set; }
        public string Url { get; set; }
        public string Message { get; set; }
    }

    internal static class RelayService
    {
        public const string PublicDohUrl = "https://dns.wlrus.cfd/dns-query";

        private static readonly HttpClient Http = CreateClient();
        private static readonly Regex DohUrl = new Regex(
            @"https://[a-z0-9.\-]+(?::\d+)?(?:/[a-z0-9._~:/?#\[\]@!$&'()*+,;=%\-]*)?/dns-query[a-z0-9._~:/?#\[\]@!$&'()*+,;=%\-]*",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly string[] RequestUrls = new[]
        {
            "https://relay.wlrus.cfd/api/request",
            "https://relay.wlrus.cfd/api/new",
            "https://relay.wlrus.cfd/api",
            "https://relay.wlrus.cfd/",
            "https://dns.wlrus.cfd/api/request",
            "https://dns.wlrus.cfd/api/new"
        };

        private static HttpClient CreateClient()
        {
            var client = new HttpClient(new HttpClientHandler {AllowAutoRedirect=false,UseCookies=false});
            client.MaxResponseContentBufferSize=262144;
            client.Timeout = TimeSpan.FromSeconds(12);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DoHConfigurator/2.0");
            return client;
        }

        public static async Task<RelayIssue> RequestAsync(CancellationToken token)
        {
            string personal = null;
            string lastError = null;

            foreach (string url in RequestUrls)
            {
                token.ThrowIfCancellationRequested();
                string body = await TryGet(url, token);
                if (body == null)
                {
                    body = await TryPost(url, token);
                }

                if (body == null)
                {
                    lastError = "Сервис Fast Relay не ответил.";
                    continue;
                }

                string found = ExtractPersonal(body);
                if (!string.IsNullOrEmpty(found))
                {
                    personal = found;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(personal))
            {
                return new RelayIssue
                {
                    Personal = true,
                    Url = personal,
                    Message = "Получен личный адрес Fast Relay."
                };
            }

            return new RelayIssue
            {
                Personal = false,
                Url = PublicDohUrl,
                Message = string.IsNullOrEmpty(lastError)
                    ? "Личный адрес не выдан. Выбран общий DoH Fast Relay."
                    : "Сервис не выдал личный адрес. Выбран общий DoH Fast Relay."
            };
        }

        private static string ExtractPersonal(string body)
        {
            if (string.IsNullOrEmpty(body))
                return null;

            MatchCollection matches = DohUrl.Matches(body);
            foreach (Match match in matches)
            {
                string url = match.Value.Trim().TrimEnd('.', ',', ';', '"', '\'');
                if (string.Equals(url, PublicDohUrl, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (url.IndexOf("wlrus.cfd", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                return url;
            }

            return null;
        }

        private static async Task<string> TryGet(string url, CancellationToken token)
        {
            try
            {
                using (HttpResponseMessage response = await Http.GetAsync(url, token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        return null;
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                return null;
            }
            catch
            {
                return null;
            }
        }

        private static async Task<string> TryPost(string url, CancellationToken token)
        {
            try
            {
                using (var content = new StringContent("{}", Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = await Http.PostAsync(url, content, token).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        return null;
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                return null;
            }
            catch
            {
                return null;
            }
        }
    }
}
