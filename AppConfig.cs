using System;
using System.Collections.Generic;

namespace DoHConfigurator
{
    internal sealed class DohServer
    {
        public string Name { get; private set; }
        public string Url { get; private set; }

        public DohServer(string name, string url)
        {
            Name = name;
            Url = url;
        }

        public override string ToString()
        {
            return Name;
        }
    }

    internal static class AppConfig
    {
        public static readonly DohServer[] DefaultDohServers = new[]
        {
            new DohServer("Xbox DNS", "https://xbox-dns.ru/dns-query"),
            new DohServer("GeoHide DNS", "https://dns.geohide.ru:444/dns-query"),
            new DohServer("Fast Relay", RelayService.PublicDohUrl),
            new DohServer("Comss.one DNS", "https://dns.comss.one/dns-query"),
            new DohServer("Dagami DNS", "https://luma.dagami.ru/dns-query"),
            new DohServer("Bezmezhau DNS", "https://sync.bezmezhau.com/dns-query")
        };

        public static readonly DohServer[] BypassDohServers = new[]
        {
            new DohServer("GeoHide", "https://geohide.ru/dns-query"),
            new DohServer("GeoHide EU", "https://eu.geohide.ru/dns-query"),
            new DohServer("GeoHide US", "https://us.geohide.ru/dns-query"),
            new DohServer("Dagami", "https://dns.dagami.ru/dns-query"),
            new DohServer("Bezmezhau", "https://dns.bezmezhau.com/dns-query"),
            new DohServer("DNS-AI", "https://dns.dns-ai.ru/dns-query"),
            new DohServer("DNS-AI Cloudflare", "https://cf.dns-ai.ru/dns-query"),
            new DohServer("Malw.link", "https://dns.malw.link/dns-query"),
            new DohServer("Astracat", "https://dns.astracat.ru/dns-query"),
            new DohServer("MagicDNS", "https://dns.magicdns.ru/dns-query"),
            new DohServer("Zapret DNS", "https://dns.zapret.moe/dns-query"),
            new DohServer("Pereval", "https://free.pereval.top/dns-query"),
            new DohServer("Lunemi", "https://lunemi.ru/dns-query")
        };

        public static readonly string[][] CheckTargets = new[]
        {
            new[] { "Gemini", "gemini.google.com" },
            new[] { "NotebookLM", "notebooklm.google.com" },
            new[] { "ChatGPT", "chatgpt.com" },
            new[] { "Claude", "claude.ai" },
            new[] { "Grok", "grok.com" },
            new[] { "Copilot", "copilot.microsoft.com" },
            new[] { "Perplexity", "www.perplexity.ai" },
            new[] { "DeepSeek", "chat.deepseek.com" },
            new[] { "Mistral", "chat.mistral.ai" },
            new[] { "Midjourney", "www.midjourney.com" },
            new[] { "Suno", "suno.com" },
            new[] { "Discord", "discord.com" },
            new[] { "YouTube", "youtube.com" },
            new[] { "Instagram", "instagram.com" }
        };

        public static string[] HostsFor(string domain)
        {
            string host = (domain ?? "").Trim().ToLowerInvariant();
            if (host.IndexOf("gemini", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://lunemi.ru/dns-query",
                    "https://dns.comss.one/dns-query",
                    "https://luma.dagami.ru/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://sync.bezmezhau.com/dns-query"
                };
            }
            if (host.IndexOf("notebook", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://lunemi.ru/dns-query",
                    "https://dns.comss.one/dns-query",
                    "https://luma.dagami.ru/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://sync.bezmezhau.com/dns-query"
                };
            }
            if (host.IndexOf("chatgpt", StringComparison.Ordinal) >= 0 || host.IndexOf("openai", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://eu.geohide.ru/dns-query",
                    "https://dns.dagami.ru/dns-query",
                    "https://dns.dns-ai.ru/dns-query"
                };
            }
            if (host.IndexOf("discord", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://us.geohide.ru/dns-query",
                    "https://dns.malw.link/dns-query",
                    "https://sync.bezmezhau.com/dns-query",
                    "https://xbox-dns.ru/dns-query"
                };
            }
            if (host.IndexOf("youtube", StringComparison.Ordinal) >= 0 || host.IndexOf("youtu.be", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://geohide.ru/dns-query",
                    "https://dns.magicdns.ru/dns-query",
                    "https://luma.dagami.ru/dns-query"
                };
            }
            if (host.IndexOf("instagram", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://us.geohide.ru/dns-query",
                    "https://dns.astracat.ru/dns-query",
                    "https://dns.bezmezhau.com/dns-query",
                    "https://cf.dns-ai.ru/dns-query"
                };
            }
            if (host.IndexOf("claude", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://eu.geohide.ru/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://luma.dagami.ru/dns-query",
                    "https://dns.dns-ai.ru/dns-query"
                };
            }
            if (host.IndexOf("grok", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://us.geohide.ru/dns-query",
                    "https://sync.bezmezhau.com/dns-query",
                    "https://cf.dns-ai.ru/dns-query",
                    "https://dns.magicdns.ru/dns-query"
                };
            }
            if (host.IndexOf("copilot", StringComparison.Ordinal) >= 0 || host.IndexOf("microsoft", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://geohide.ru/dns-query",
                    "https://dns.dagami.ru/dns-query",
                    "https://xbox-dns.ru/dns-query"
                };
            }
            if (host.IndexOf("perplexity", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://us.geohide.ru/dns-query",
                    "https://dns.malw.link/dns-query",
                    "https://luma.dagami.ru/dns-query",
                    "https://cf.dns-ai.ru/dns-query"
                };
            }
            if (host.IndexOf("deepseek", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://eu.geohide.ru/dns-query",
                    "https://sync.bezmezhau.com/dns-query",
                    "https://dns.astracat.ru/dns-query"
                };
            }
            if (host.IndexOf("mistral", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://eu.geohide.ru/dns-query",
                    "https://dns.bezmezhau.com/dns-query",
                    "https://dns.dagami.ru/dns-query",
                    "https://dns.magicdns.ru/dns-query"
                };
            }
            if (host.IndexOf("midjourney", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://us.geohide.ru/dns-query",
                    "https://dns.geohide.ru:444/dns-query",
                    "https://dns.malw.link/dns-query",
                    "https://luma.dagami.ru/dns-query"
                };
            }
            if (host.IndexOf("suno", StringComparison.Ordinal) >= 0)
            {
                return new[]
                {
                    "https://dns.comss.one/dns-query",
                    "https://us.geohide.ru/dns-query",
                    "https://sync.bezmezhau.com/dns-query",
                    "https://cf.dns-ai.ru/dns-query",
                    "https://dns.astracat.ru/dns-query"
                };
            }

            var common = new List<string>();
            foreach (DohServer server in DefaultDohServers)
                common.Add(server.Url);
            return common.ToArray();
        }

        public static string ResolveDohUrl(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return null;

            line = line.Trim();
            if (line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return line;

            foreach (DohServer server in DefaultDohServers)
            {
                Uri uri;
                if (!Uri.TryCreate(server.Url, UriKind.Absolute, out uri))
                    continue;
                if (string.Equals(uri.Host, line, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(server.Name, line, StringComparison.OrdinalIgnoreCase))
                    return server.Url;
            }

            string host = line.Trim().TrimEnd('/');
            int slash = host.IndexOf('/');
            if (slash > 0)
                host = host.Substring(0, slash);
            if (host.IndexOf('.') < 0)
                return null;
            return "https://" + host + "/dns-query";
        }

        public const string DnsOverHttpsMode = "automatic";

        public static string DescribeUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return "не задан";

            url = url.Trim();
            foreach (DohServer server in DefaultDohServers)
            {
                if (string.Equals(server.Url, url, StringComparison.OrdinalIgnoreCase))
                    return server.Name;
            }

            if (url.IndexOf("wlrus.cfd", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Fast Relay";
            if (url.IndexOf("dagami.ru", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Dagami DNS";
            if (url.IndexOf("geohide.ru", StringComparison.OrdinalIgnoreCase) >= 0)
                return "GeoHide DNS";
            if (url.IndexOf("bezmezhau.com", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Bezmezhau DNS";
            if (url.IndexOf("dns-ai.ru", StringComparison.OrdinalIgnoreCase) >= 0)
                return "DNS-AI";
            if (url.IndexOf("malw.link", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Malw.link";
            if (url.IndexOf("astracat.ru", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Astracat";
            if (url.IndexOf("magicdns.ru", StringComparison.OrdinalIgnoreCase) >= 0)
                return "MagicDNS";
            if (url.IndexOf("zapret.moe", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Zapret DNS";
            if (url.IndexOf("pereval.top", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Pereval";
            if (url.IndexOf("lunemi.ru", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Lunemi";

            return "свой URL";
        }
    }
}
