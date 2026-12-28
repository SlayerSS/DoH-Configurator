// Built only for /p:UiSmoke=true. No DNS probes, Windows settings or elevation.
using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DoHConfigurator
{
    internal sealed partial class MainForm
    {
        static int checks;
        static void Expect(bool value, string name)
        {
            if (!value)
                throw new InvalidOperationException(name);
            checks++;
        }
        async Task Snapshot(string name)
        {
            string dir = Environment.GetEnvironmentVariable("DOH_TEST_VIEWS");
            if (string.IsNullOrWhiteSpace(dir))
                return;
            await Task.Delay(180); // Allow the native windows to finish painting.
            using (var b = new Bitmap(ClientSize.Width, ClientSize.Height))
            using (var g = Graphics.FromImage(b))
            {
                g.CopyFromScreen(PointToScreen(Point.Empty), Point.Empty, ClientSize);
                b.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        async Task Exercise()
        {
            await Task.Delay(130);
            Expect(!advanced && !choose.Visible && check.Enabled, "simple startup");
            await Snapshot("simple");
            expert.PerformClick();
            Expect(table.Visible && advanced && table.VirtualMode && manual.Enabled, "advanced startup");
            await Snapshot("advanced");
            int count = Controls.Count;
            var handle = table.Handle;
            _targetLists[Target.Host] = Enumerable.Range(1, 180).Select(i => "https://test-" + i + ".example.org/dns-query").ToList();
            ResetRows();
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var test = Run(async (url, token) =>
            {
                int i = int.Parse(new Uri(url).Host.Split('-')[1].Split('.')[0]);
                if (i > 6)
                    await gate.Task;
                await Task.Delay(13, token);
                return new BypassCheckResult { DnsOk = i % 3 != 0, BypassWorks = i % 3 == 1, ElapsedMs = 350 - i, DohMs = i, Detail = i % 3 == 0 ? "Нет ответа" : "Тест", HttpStatus = i % 3 == 1 ? "HTTP/1.1 200 OK" : i % 3 == 2 ? "HTTP/1.1 403 Forbidden" : null };
            });
            Expect(busy && !manual.Enabled && !choose.Enabled && check.Enabled, "busy");
            table.Focus();
            table.CurrentCell = table[0, 15];
            var selected = Selected;
            for (int n = 0; n < 100 && scan.Count < 6; n++)
                await Task.Delay(25);
            Expect(scan.Count > 0 && busy, "incremental progress");
            Expect(Selected == selected && table.CurrentCell.RowIndex == 15, "stable row");
            Expect(scan.Count == 6 && (string)table[1, 0].Value == "HTTPS 2xx", "results visible while testing");
            simple.PerformClick();
            Expect(!advanced && busy && !choose.Visible, "inspect progress");
            expert.PerformClick();
            gate.SetResult(true);
            await test;
            Expect(Selected == selected, "stable selection after sort");
            Expect(handle == table.Handle && count == Controls.Count, "no rebuilding controls");
            Expect(scan.Successes == 60 && scan.Count == 180 && Best.Host == "test-178.example.org", "rank");
            filter.SelectedIndex = 1;
            Expect(table.RowCount == 60 && choose.Enabled, "success");
            filter.SelectedIndex = 2;
            Expect(table.RowCount == 60 && !choose.Enabled && manual.Enabled, "manual on failure");
            Expect(Guidance().Contains("вручную"), "guidance for failed rows");
            filter.SelectedIndex = 0;
            table.CurrentCell = table[0, 0];
            await Snapshot("results");
            simple.PerformClick();
            Expect(choose.Enabled && choose.Visible && advanced == false, "recommendation");
            await Snapshot("best");
            expert.PerformClick();
            var stop = Run(async (url, token) => { await Task.Delay(10000, token); return new BypassCheckResult(); });
            await Task.Delay(50);
            check.PerformClick();
            await stop;
            Expect(stopped && !busy && !choose.Enabled && scan.Count == 0 && manual.Enabled, "cancel");
            service.SelectedIndex = 1;
            Expect(scan == null && !choose.Enabled && manual.Enabled, "reset on service change");
            simple.PerformClick();
            _targetLists[Target.Host] = new System.Collections.Generic.List<string> { "https://test.example.org/dns-query" };
            ResetRows();
            Expect(check.Text == "Проверить все DNS", "simple full search button");
            const string localUrl = "https://test.example.org/dns-query";
            const string firstUrl = "https://a.example.org/dns-query";
            const string secondUrl = "https://b.example.org/dns-query";
            const string favorite = "https://favorite.example.org/dns-query";
            favorites.Add(favorite);
            var both = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            int providers = 0, probes = 0;
            var fullRun = Run((url, token) =>
            {
                Interlocked.Increment(ref probes);
                return Task.FromResult(new BypassCheckResult { DnsOk = true, BypassWorks = url == localUrl || url == secondUrl, ElapsedMs = url == secondUrl ? 10 : 100 });
            }, async (smart, ct) =>
            {
                Interlocked.Increment(ref providers);
                await both.Task;
                return new Catalog.Result { Name = smart ? "Smart DNS" : "DNSCrypt", Urls = new List<string> { localUrl, firstUrl, smart ? firstUrl : secondUrl } };
            });
            for (int i = 0; i < 80 && (providers < 2 || probes == 0); i++)
                await Task.Delay(25);
            Expect(fetching && busy && providers == 2 && probes > 0, "parallel catalogs and local checks");
            both.SetResult(true);
            await fullRun;
            Expect(scope.SelectedIndex == BothCatalogs && probes == entries.Count && entries.Count == Source(1).Distinct().Count() + 2, "merge once");
            Expect(entries.Any(r => r.Url == favorite) && entries.Any(r => r.Url == firstUrl) && entries.Any(r => r.Url == secondUrl), "all sources");
            Expect(scan.Successes == 2 && Best.Url == secondUrl && choose.Visible, "faster catalog result wins");
            Expect(Guidance().Contains("DNSCrypt") && Guidance().Contains("Smart DNS"), "source summary");
            await Snapshot("catalogs");
            await Run((url, token) => Task.FromResult(new BypassCheckResult { DnsOk = true, HttpStatus = "HTTP/1.1 403 Forbidden" }),
                (smart, ct) => Task.FromResult(new Catalog.Result { Name = smart ? "Smart DNS" : "DNSCrypt", Failed = smart, FromCache = !smart, Urls = smart ? new List<string>() : new List<string> { secondUrl } }));
            Expect(!choose.Visible && manual.Enabled && entries.Any(x => x.Url == secondUrl) && warning && status.Contains("кэш"), "single outage cached fallback, 403 denied");
            await Run((url, token) => Task.FromResult(new BypassCheckResult { DnsOk = false }),
                (smart, ct) => Task.FromResult(new Catalog.Result { Name = smart ? "Smart DNS" : "DNSCrypt", Failed = true }));
            Expect(entries.Count > 1 && !choose.Visible && warning && status.Contains("недоступен"), "both catalogs unavailable");
            var cancelFeeds = Run((url, ct) => Task.FromResult(new BypassCheckResult { DnsOk = false }), async (smart, ct) =>
            {
                await Task.Delay(10000, ct);
                return new Catalog.Result();
            });
            await Task.Delay(60);
            check.PerformClick();
            await cancelFeeds;
            Expect(stopped && !busy && !fetching && manual.Enabled, "cancel catalog requests");
            expert.PerformClick();
            filter.SelectedIndex = 1;
            Expect(visible.Count == 0 && !choose.Enabled && manual.Enabled, "empty filter");
            filter.SelectedIndex = 0;
            int originalDpi = dpi;
            foreach (int testDpi in new[] { 96, 120, 144 })
                foreach (int height in new[] { 460, 500, 574 })
                    foreach (bool full in new[] { false, true })
                    {
                        ScaleScreen(testDpi);
                        ClientSize = new Size(Px(748), Px(height));
                        ChangeMode(full);
                        foreach (Control a in Controls)
                        {
                            if (!a.Visible)
                                continue;
                            Expect(ClientRectangle.Contains(a.Bounds) && a.Bottom <= Px(H - 48), "bounds " + a.Text);
                            foreach (Control b in Controls)
                                if (b.Visible && a != b)
                                    Expect(!a.Bounds.IntersectsWith(b.Bounds), "overlap " + a.Text + " / " + b.Text);
                        }
                    }
            ScaleScreen(originalDpi);
            var browser = new DetectedBrowser { DisplayName = "Тест", SupportsPolicy = true };
            using (var d = new Destination(new System.Collections.Generic.List<DetectedBrowser> { browser }, "manual", null))
            {
                d.Show(this);
                Expect(!((Control)d.AcceptButton).Enabled, "requires explicit choice");
                d.Controls.OfType<RadioButton>().Last().Checked = true;
                d.Controls.OfType<CheckedListBox>().Single().SetItemChecked(0, true);
                Expect(((Control)d.AcceptButton).Enabled && !d.Windows && d.Selection.Single() == browser, "browser choice");
                d.Close();
            }
            foreach (bool windows in new[] { true, false })
                using (var m = new Manual("https://test.example.org/dns-query", windows))
                {
                    m.Show(this);
                    Expect(m.Controls.OfType<TextBox>().Count() == (windows ? 2 : 1), "manual fields");
                    Expect(m.Controls.Cast<Control>().All(c => m.ClientRectangle.Contains(c.Bounds)), "manual bounds");
                    m.Close();
                }
            Console.WriteLine("PASS UI · " + checks + " checks · 180 rows · stable handle · cancel");
        }
        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            int code = 1;
            using (var f = new MainForm())
            {
                f.Shown += async delegate
                {
                    try
                    {
                        await f.Exercise();
                        code = 0;
                    }
                    catch (Exception ex) { Console.WriteLine(ex); }
                    finally { f.Close(); }
                };
                Application.Run(f);
            }
            return code;
        }
    }
}
