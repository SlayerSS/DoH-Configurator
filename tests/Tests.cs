using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using DoHConfigurator;

class Tests
{
    static int count;
    static void Assert(bool condition, string title)
    {
        if (!condition)
            throw new Exception(title);
        count++;
    }
    static async Task Main()
    {
        var q = DohBypassCheck.BuildQuery("example.org");
        var a = q.Concat(new byte[] { 192, 12, 0, 1, 0, 1, 0, 0, 0, 5, 0, 4, 1, 2, 3, 4 }).ToArray();
        a[2] = 129;
        a[3] = 128;
        a[7] = 1;
        Assert(Wire.Parse(a, q).Single() == "1.2.3.4", "A");
        void Invalid(byte[] sample)
        {
            try
            {
                Wire.Parse(sample, q);
                throw new Exception("Invalid packet accepted");
            }
            catch (InvalidDataException) { count++; }
        }
        for (int n = 0; n < a.Length; n++)
            Invalid(a.Take(n).ToArray());
        foreach (int offset in new[] { 0, 2, 3, 5, 7, 13, q.Length - 1, q.Length + 11 })
        {
            var m = a.ToArray();
            m[offset] ^= (byte)(offset == 2 ? 2 : 1);
            Invalid(m);
        }
        var cycle = a.ToArray();
        cycle[q.Length + 1] = (byte)q.Length;
        Invalid(cycle);
        var alias = q.Concat(new byte[] { 192, 12, 0, 5, 0, 1, 0, 0, 0, 3, 0, 4, 1, 97, 192, 12, 192, (byte)(q.Length + 12) }).Concat(a.Skip(q.Length + 2)).ToArray();
        alias[2] = 129;
        alias[7] = 2;
        Assert(Wire.Parse(alias, q).Single() == "1.2.3.4", "CNAME");
        var six = DohBypassCheck.BuildQuery("example.org", 28);
        var reply = six.Concat(new byte[] { 192, 12, 0, 28, 0, 1, 0, 0, 0, 1, 0, 16 }).Concat(IPAddress.Parse("2606:4700::1111").GetAddressBytes()).ToArray();
        reply[2] = 129;
        reply[7] = 1;
        Assert(Wire.Parse(reply, six).Single() == "2606:4700::1111", "AAAA");
        foreach (var ip in new[] { "127.0.0.1", "::1", "10.1.2.3", "192.168.0.1", "169.254.169.254", "::ffff:127.0.0.1", "0.0.0.0", "fe80::1" })
            Assert(!Wire.Public(ip), ip);
        foreach (var u in new[] { "http://dns.com/", "https://u@a.com", "https://a.com/#a", "https://a.com/ a" })
            Assert(!Wire.Endpoint(u), u);
        foreach (var h in new[] { "HTTP/1.1 301 Redirect", "HTTP/1.1 403", "HTTP/1.1 429", "HTTP/1.1 500", "HTTP/1.1 2000", "HTML 200" })
            Assert(!DohBypassCheck.HttpOk(h), h);
        Assert(DohBypassCheck.HttpOk("HTTP/1.1 200 OK"), "status");
        Assert(Catalog.Decode("sdns://AgcAAAAAAAAADTIxNy4xNjkuMjAuMjKgjFAzlz_-T_HvCqkphPyTKBunqSeO-L9kEia4mNENTnSgNp0c-FjjCcAqooJMN2PhLAWXXgMpG_8rtGJWe8vpPyEgMu27Ecwlj74zws0koUknDwvm9Eb1cmSzvRwluYUzJy4NZG5zLmFhLm5ldC51awovZG5zLXF1ZXJ5").Single() == "https://dns.aa.net.uk/dns-query", "live stamp");
        Assert(Wire.ManualIp("https://dns.example.org/dns-query", "1.2.3.4"), "manual IP");
        Assert(Wire.ManualIp("https://dns.example.org/dns-query", ""), "automatic IP");
        foreach (string bad in new[] { "::1", "0.0.0.0", "255.255.255.255", "1.1.1.1 extra", "1.1", "224.0.0.1", "8.8.8.8" })
            Assert(!Wire.ManualIp("https://1.1.1.1/dns-query", bad), bad);
        var smart = Catalog.SmartUrls("<a href='https://dns.magicdns.ru/dns-query'>https://dns.magicdns.ru/dns-query</a> https://unlisted.test/dns-query https://geohide.ru/dns-query?token=bad https://doh.dagami.ru:2053/dns-query");
        Assert(smart.Count == 2 && smart[1].Contains(":2053"), "directory restrictions");
        var stamp = new byte[11];
        stamp[0] = 2;
        byte[] Field(string s) => new[] { (byte)s.Length }.Concat(Encoding.ASCII.GetBytes(s)).ToArray();
        var line = "sdns://" + Convert.ToBase64String(stamp.Concat(Field("dns.example.org")).Concat(Field("/dns-query")).ToArray());
        Assert(Catalog.Decode(line + "\n" + line + "\nsdns://bad").Single() == "https://dns.example.org/dns-query", "catalog");
        var stamps = Enumerable.Range(0, 300).Select(i => "sdns://" + Convert.ToBase64String(stamp.Concat(Field("dns" + i + ".example.org")).Concat(Field("/dns-query")).ToArray()));
        var catalog = Catalog.Decode(string.Join("\n", stamps));
        Assert(catalog.Count == 256 && catalog.Last().Contains("dns255.example.org"), "expanded bounded catalog");
        string cacheDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            foreach (bool smartFeed in new[] { true, false })
            {
                string path = Path.Combine(cacheDir, smartFeed ? "smart" : "stamps");
                var initialFeed = await Catalog.LoadFrom(smartFeed, CancellationToken.None, path, (addr, t) => Task.FromResult(smartFeed ? "https://geohide.ru/dns-query" : line));
                Assert(initialFeed.Urls.Count == 1 && !initialFeed.FromCache && File.Exists(path), "fresh catalog");
                int downloads = 0;
                Task<string> Down(string addr, CancellationToken t)
                {
                    downloads++;
                    throw new IOException("offline");
                }
                var reuse = await Catalog.LoadFrom(smartFeed, CancellationToken.None, path, Down);
                Assert(reuse.FromCache && downloads == (smartFeed ? 1 : 0), "DNSCrypt cached 24h, Smart refreshed");
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-3));
                var older = await Catalog.LoadFrom(smartFeed, CancellationToken.None, path, (addr, t) => Task.FromResult("bad content"));
                Assert(older.FromCache && older.Urls.Single() == initialFeed.Urls.Single(), "malformed download fallback");
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-9));
                var expired = await Catalog.LoadFrom(smartFeed, CancellationToken.None, path, Down);
                Assert(!expired.FromCache && expired.Failed && expired.Urls.Count == 0, "ignore expired cache");
            }
        }
        finally { if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, true); }
        // TLS on loopback only. A self-signed certificate must never turn the card green.
        using var key = RSA.Create(2048);
        using var cert = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = Task.Run(async () =>
        {
            using var peer = await listener.AcceptTcpClientAsync();
            using var tls = new SslStream(peer.GetStream());
            try
            {
                await tls.AuthenticateAsServerAsync(cert);
                await tls.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\n\r\n"));
            }
            catch (IOException) { }
        });
        var url = "https://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + "/dns-query";
        var method = typeof(DohBypassCheck).GetMethod("QueryDohAsync", BindingFlags.Static | BindingFlags.NonPublic);
        var task = (Task)method.Invoke(null, new object[] { new Uri(url), "example.org", 4000, CancellationToken.None, (byte)1 });
        await task;
        var answer = task.GetType().GetProperty("Result").GetValue(task);
        string error = (string)answer.GetType().GetField("Error").GetValue(answer);
        Assert(error.Contains("SSL") || error.Contains("TLS"), error);
        await server.WaitAsync(TimeSpan.FromSeconds(6));
        // Exercise the worker pool locally, without a network or a message pump.
        string[] names = Enumerable.Range(0, 1000).Select(i => "https://s" + i + ".example.org/dns-query").ToArray();
        var batch = new Scan(names.Concat(names).Append("bad"));
        Assert(batch.Entries.Count == names.Length, "deduplicate and reject malformed endpoints");
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        var job = batch.Start(6, async (name, ct) =>
        {
            int n = Interlocked.Increment(ref calls);
            if (n == 6)
                started.TrySetResult(true);
            await release.Task;
            if (n == 13)
                throw new IOException("timeout");
            if (n == 6)
                return null;
            return new BypassCheckResult { BypassWorks = n % 2 == 0, DnsOk = true, ElapsedMs = 1001 - n };
        }, CancellationToken.None);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert(batch.Drain(i => { }) && batch.Count == 0 && calls == 6, "six active workers at most");
        Assert(batch.Entries.Count(x => x.State == Phase.Running) == 6, "in flight");
        release.SetResult(true);
        await job.WaitAsync(TimeSpan.FromSeconds(5));
        Assert(batch.Count == 0, "workers never write display state");
        batch.Finish();
        Assert(batch.Count == 1000 && calls == 1000 && batch.Successes == 499, "one result per URL");
        Assert(batch.Sorted().First() == batch.Best && batch.Best.Result.ElapsedMs == 1, "fastest successful");
        Assert(batch.Entries.Count(x => !x.Result.DnsOk) == 2, "errors isolated");
        Assert(!batch.Drain(i => { }) && batch.Count == 1000, "no duplication on drain");
        var partial = new Scan(names);
        using var cancellation = new CancellationTokenSource();
        await partial.Start(1, (name, ct) =>
        {
            if (name == names[1])
                cancellation.Cancel();
            return Task.FromResult(new BypassCheckResult { DnsOk = true, BypassWorks = true });
        }, cancellation.Token);
        partial.Finish();
        Assert(partial.Count == 1 && partial.Best.Url == names[0], "preserve results on cancellation");
        Assert(partial.Entries.Skip(1).All(x => x.State == Phase.Stopped && !x.Good), "mark untested");
        var growing = new Scan(names.Take(4));
        var block = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = growing.Start(2, async (name, ct) =>
        {
            await block.Task;
            return new BypassCheckResult { DnsOk = true, BypassWorks = true, ElapsedMs = 90 };
        }, CancellationToken.None);
        Assert(growing.Append(names.Take(8).Concat(names.Take(2))) == 4, "skip catalog duplicates");
        block.SetResult(true);
        await first;
        growing.Drain(i => { });
        Assert(growing.Count == 4, "immutable local batch");
        await growing.Start(2, (name, ct) => Task.FromResult(new BypassCheckResult { DnsOk = true, BypassWorks = true, ElapsedMs = 10 }), CancellationToken.None);
        growing.Finish();
        Assert(growing.Successes == 8 && growing.Count == 8 && growing.Best.Result.ElapsedMs == 10, "combined ranking");
        Console.WriteLine("PASS " + count);
    }
}
