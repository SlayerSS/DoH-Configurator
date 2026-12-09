using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DoHConfigurator
{
    internal static class UiTheme
    {
        public static readonly Color Bg = Color.FromArgb(236, 242, 247);
        public static readonly Color Surface = Color.White;
        public static readonly Color HeaderTop = Color.FromArgb(15, 23, 42);
        public static readonly Color HeaderBottom = Color.FromArgb(30, 41, 59);
        public static readonly Color Accent = Color.FromArgb(20, 184, 166);
        public static readonly Color AccentDark = Color.FromArgb(13, 148, 136);
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color Warn = Color.FromArgb(217, 119, 6);
        public static readonly Color Ok = Color.FromArgb(22, 163, 74);

        private static readonly Font TitleFontValue = new Font("Segoe UI", 20F, FontStyle.Bold);
        private static readonly Font SectionFontValue = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold);
        private static readonly Font BodyFontValue = new Font("Segoe UI", 9.5F);
        private static readonly Font ButtonFontValue = new Font("Segoe UI Semibold", 9.5F);
        private static readonly Font SmallFontValue = new Font("Segoe UI", 8.75F);

        public static Font TitleFont
        {
            get { return TitleFontValue; }
        }

        public static Font SectionFont
        {
            get { return SectionFontValue; }
        }

        public static Font BodyFont
        {
            get { return BodyFontValue; }
        }

        public static Font SmallFont
        {
            get { return SmallFontValue; }
        }

        public static Button MakePrimaryButton(string text, int width = 140)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.White,
                Font = ButtonFontValue,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = AccentDark;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(15, 118, 110);
            return btn;
        }

        public static Button MakeSecondaryButton(string text, int width = 140)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Surface,
                ForeColor = Text,
                Font = ButtonFontValue,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Border;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(248, 250, 252);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(241, 245, 249);
            return btn;
        }

        public static Panel MakeCard(int radius = 12)
        {
            var card = new RoundedPanel
            {
                BackColor = Surface,
                Padding = new Padding(18),
                CornerRadius = radius
            };
            return card;
        }

        public static void StyleTextBox(TextBox box)
        {
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Color.FromArgb(248, 250, 252);
            box.ForeColor = Text;
            box.Font = BodyFont;
        }

    }

    internal sealed class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; }

        public RoundedPanel()
        {
            CornerRadius = 12;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            using (var path = RoundedRect(rect, CornerRadius))
            using (var brush = new SolidBrush(BackColor))
            using (var pen = new Pen(UiTheme.Border))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            using (var path = RoundedRect(new Rectangle(0, 0, Width, Height), CornerRadius))
            {
                Region = new Region(path);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                path.CloseFigure();
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class GradientHeader : Panel
    {
        public string TitleText { get; set; }
        public string SubtitleText { get; set; }

        public GradientHeader()
        {
            Height = 96;
            Dock = DockStyle.Top;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new LinearGradientBrush(
                ClientRectangle, UiTheme.HeaderTop, UiTheme.HeaderBottom, LinearGradientMode.Vertical))
            {
                e.Graphics.FillRectangle(brush, ClientRectangle);
            }

            using (var accent = new SolidBrush(UiTheme.Accent))
                e.Graphics.FillRectangle(accent, 0, 0, 5, Height);

            using (var titleBrush = new SolidBrush(Color.White))
            using (var subBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                e.Graphics.DrawString(TitleText ?? "", UiTheme.TitleFont, titleBrush, 24, 20);
                e.Graphics.DrawString(SubtitleText ?? "", UiTheme.BodyFont, subBrush, 24, 58);
            }
        }
    }

    internal sealed class BrowserListItem
    {
        public DetectedBrowser Browser { get; private set; }

        private readonly string _label;

        public BrowserListItem(DetectedBrowser browser, string currentTemplate)
        {
            Browser = browser;
            _label = browser.DisplayName + "  ·  " + AppConfig.DescribeUrl(currentTemplate);
        }

        public override string ToString()
        {
            return _label;
        }
    }

    internal sealed class MainForm : Form
    {
        private Panel _panelMain;

        private CheckedListBox _lstBrowsers;
        private Button _btnCheck;
        private Button _btnRefresh;
        private Button _btnReset;
        private readonly List<string> _hosts = new List<string>();
        private List<ServerRow> _lastRows = new List<ServerRow>();
        private string _lastTarget = "gemini.google.com";
        private string _systemAnswer = "";
        private readonly HashSet<string> _expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _resultsGeneration;
        private readonly HashSet<string> _checkingHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Panel> _hostSpinners = new Dictionary<string, Panel>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Label> _hostLabels = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);
        private System.Windows.Forms.Timer _spinTimer;
        private int _spinAngle;
        private CheckBox _chkWindows;
        private Button _btnCopyWorking;
        private Button _btnCopyReport;
        private Button _btnApplyBest;
        private Panel _hostList;
        private TextBox _txtNewHost;
        private Button _btnSearch;
        private Button _btnRelay;
        private Button _btnAddHost;
        private Button _btnClear;
        private CancellationTokenSource _workCancel;
        private DateTime _workStartedUtc;
        private Panel _serviceList;
        private TextBox _txtServiceName;
        private TextBox _txtServiceHost;
        private Label _lblHostsStep;
        private readonly List<ServiceItem> _services = new List<ServiceItem>();
        private readonly Dictionary<string, List<string>> _targetLists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private string _listKey;
        private Panel _results;
        private Label _lblCountAll;
        private Label _lblCountOk;
        private Label _lblCountBad;
        private Label _lblMainStatus;
        private string _selectedDohUrl;

        private List<DetectedBrowser> _browsers = new List<DetectedBrowser>();

        public MainForm()
        {
            Text = "DoH Configurator · Slayer NSK";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new Size(1060, 860);
            Font = UiTheme.BodyFont;
            BackColor = UiTheme.Bg;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // ignore missing icon at design time
            }

            _panelMain = BuildMainPanel();
            Controls.Add(_panelMain);
            _panelMain.Visible = true;
            RefreshBrowsers();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            AppState state = AppState.Load();
            if (string.IsNullOrEmpty(state.PendingAction))
                return;

            TryRunPending(state);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static Label MakeStepTitle(string number, string text)
        {
            return new Label
            {
                Text = number + "   " + text,
                Font = UiTheme.SectionFont,
                ForeColor = UiTheme.Text,
                AutoSize = true,
                Location = new Point(16, 12)
            };
        }

        private static Button MakeSmallButton(string text, int width, int x, int y, bool primary)
        {
            Button button = primary ? UiTheme.MakePrimaryButton(text, width) : UiTheme.MakeSecondaryButton(text, width);
            button.Height = 32;
            button.Location = new Point(x, y);
            return button;
        }

        private Panel BuildMainPanel()
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Bg,
                Visible = false
            };

            var header = new GradientHeader
            {
                TitleText = "Проверка DNS",
                SubtitleText = "Slayer NSK   ·   сервис и его список DNS   ·   проверка   ·   применение"
            };

            _lblMainStatus = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                Padding = new Padding(16, 0, 16, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = UiTheme.Surface,
                ForeColor = UiTheme.Muted,
                AutoEllipsis = true,
                Text = "Системный DNS: " + ReadSystemDns() + ". Проверка идёт по слоям: порты, резолв, TLS, сайт."
            };

            const int leftX = 16;
            const int leftW = 420;
            const int inner = leftW - 32;

            // Step 1: target
            var targetCard = UiTheme.MakeCard();
            targetCard.Location = new Point(leftX, 112);
            targetCard.Size = new Size(leftW, 210);
            targetCard.Controls.Add(MakeStepTitle("1", "Что проверяем"));

            _serviceList = new Panel
            {
                Location = new Point(16, 40),
                Size = new Size(inner, 112),
                AutoScroll = true,
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle
            };
            targetCard.Controls.Add(_serviceList);

            _txtServiceName = new TextBox
            {
                Location = new Point(16, 162),
                Size = new Size(90, 26)
            };
            UiTheme.StyleTextBox(_txtServiceName);
            _txtServiceName.HandleCreated += (s, e) =>
                SendMessage(_txtServiceName.Handle, 0x1501, (IntPtr)1, "имя");
            _txtServiceHost = new TextBox
            {
                Location = new Point(112, 162),
                Size = new Size(168, 26)
            };
            UiTheme.StyleTextBox(_txtServiceHost);
            _txtServiceHost.HandleCreated += (s, e) =>
                SendMessage(_txtServiceHost.Handle, 0x1501, (IntPtr)1, "домен, например claude.ai");
            _txtServiceHost.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    AddCustomService();
                    e.SuppressKeyPress = true;
                }
            };
            var btnAddService = MakeSmallButton("Добавить", 96, 16 + inner - 96, 159, false);
            btnAddService.Click += (s, e) => AddCustomService();
            targetCard.Controls.Add(_txtServiceName);
            targetCard.Controls.Add(_txtServiceHost);
            targetCard.Controls.Add(btnAddService);

            // Step 2: servers
            var hostsCard = UiTheme.MakeCard();
            hostsCard.Location = new Point(leftX, 334);
            hostsCard.Size = new Size(leftW, 280);
            _lblHostsStep = MakeStepTitle("2", "Список DNS");
            hostsCard.Controls.Add(_lblHostsStep);

            _hostList = new Panel
            {
                Location = new Point(16, 42),
                Size = new Size(inner, 140),
                AutoScroll = true,
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle
            };

            _txtNewHost = new TextBox
            {
                Location = new Point(16, 190),
                Size = new Size(inner - 112, 26)
            };
            UiTheme.StyleTextBox(_txtNewHost);
            _txtNewHost.HandleCreated += (s, e) =>
                SendMessage(_txtNewHost.Handle, 0x1501, (IntPtr)1, "хост или https://…/dns-query");
            _txtNewHost.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    AddHostFromBox();
                    e.SuppressKeyPress = true;
                }
            };
            _btnAddHost = MakeSmallButton("Добавить", 104, 16 + inner - 104, 187, false);
            _btnAddHost.Click += (s, e) => AddHostFromBox();

            int third = (inner - 12) / 3;
            _btnSearch = MakeSmallButton("Найти DNS", third, 16, 228, false);
            _btnSearch.Click += async (s, e) =>
            {
                if (IsWorking()) { StopWork(); return; }
                await SearchDns();
            };
            _btnRelay = MakeSmallButton("Fast Relay", third, 16 + third + 6, 228, false);
            _btnRelay.Click += async (s, e) =>
            {
                if (IsWorking()) { StopWork(); return; }
                await RequestRelay();
            };
            _btnClear = MakeSmallButton("Очистить", third, 16 + (third + 6) * 2, 228, false);
            _btnClear.Click += (s, e) => ClearHosts();

            hostsCard.Controls.Add(_hostList);
            hostsCard.Controls.Add(_txtNewHost);
            hostsCard.Controls.Add(_btnAddHost);
            hostsCard.Controls.Add(_btnSearch);
            hostsCard.Controls.Add(_btnRelay);
            hostsCard.Controls.Add(_btnClear);

            AppState savedHosts = AppState.Load();
            LoadServices(savedHosts);
            LoadStoredLists(savedHosts);

            // Step 3: where to apply
            var applyCard = UiTheme.MakeCard();
            applyCard.Location = new Point(leftX, 626);
            applyCard.Size = new Size(leftW, 178);
            applyCard.Controls.Add(MakeStepTitle("3", "Куда применить"));

            _lstBrowsers = new CheckedListBox
            {
                Location = new Point(16, 40),
                Size = new Size(inner, 62),
                CheckOnClick = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(248, 250, 252),
                Font = UiTheme.BodyFont
            };

            _chkWindows = new CheckBox
            {
                Text = "Windows — системный DNS (все программы)",
                AutoSize = true,
                Location = new Point(16, 108),
                ForeColor = UiTheme.Text,
                BackColor = Color.White,
                Checked = true,
                Font = UiTheme.BodyFont
            };
            _lstBrowsers.Enabled = false;
            _chkWindows.CheckedChanged += (s, e) =>
            {
                _lstBrowsers.Enabled = !_chkWindows.Checked;
            };

            int half = (inner - 6) / 2;
            _btnRefresh = MakeSmallButton("Обновить список", half, 16, 134, false);
            _btnRefresh.Click += (s, e) => RefreshBrowsers();
            _btnReset = MakeSmallButton("Сбросить DNS", half, 16 + half + 6, 134, false);
            _btnReset.ForeColor = UiTheme.Danger;
            _btnReset.Click += (s, e) => ResetPolicies(false, false);

            applyCard.Controls.Add(_lstBrowsers);
            applyCard.Controls.Add(_chkWindows);
            applyCard.Controls.Add(_btnRefresh);
            applyCard.Controls.Add(_btnReset);

            // Right column: run + results
            const int rightX = leftX + leftW + 16;
            const int rightW = 1060 - rightX - 16;

            var runCard = UiTheme.MakeCard();
            runCard.Location = new Point(rightX, 112);
            runCard.Size = new Size(rightW, 72);

            _btnCheck = UiTheme.MakePrimaryButton("Проверить соединение", 210);
            _btnCheck.Location = new Point(16, 16);
            _btnCheck.Height = 40;
            _btnCheck.Click += async (s, e) =>
            {
                if (IsWorking()) { StopWork(); return; }
                await CheckAll();
            };

            _lblCountAll = MakeCounter("Всего: 0", 244, 26, UiTheme.Text);
            _lblCountOk = MakeCounter("Успешно: 0", 340, 26, UiTheme.Ok);
            _lblCountBad = MakeCounter("Ошибок: 0", 462, 26, UiTheme.Danger);
            _lblCountAll.Width = 92;

            runCard.Controls.Add(_btnCheck);
            runCard.Controls.Add(_lblCountAll);
            runCard.Controls.Add(_lblCountOk);
            runCard.Controls.Add(_lblCountBad);

            var lblResults = new Label
            {
                Text = "Результаты",
                Font = UiTheme.SectionFont,
                ForeColor = UiTheme.Text,
                AutoSize = true,
                Location = new Point(rightX + 2, 196)
            };

            _results = new Panel
            {
                Location = new Point(rightX, 222),
                Size = new Size(rightW, 540),
                AutoScroll = true,
                BackColor = UiTheme.Bg
            };
            ShowResultsPlaceholder();

            _btnCopyWorking = MakeSmallButton("Скопировать рабочие", 180, rightX, 774, false);
            _btnCopyWorking.Click += (s, e) => CopyWorking();
            _btnCopyReport = MakeSmallButton("Скопировать отчёт", 170, rightX + 188, 774, false);
            _btnCopyReport.Click += (s, e) => CopyReport();
            _btnApplyBest = MakeSmallButton("Применить лучший", 200, rightX + rightW - 200, 774, true);
            _btnApplyBest.Click += (s, e) => ApplyBest();
            _btnCopyWorking.Enabled = false;
            _btnCopyReport.Enabled = false;
            _btnApplyBest.Enabled = false;

            panel.Controls.Add(targetCard);
            panel.Controls.Add(hostsCard);
            panel.Controls.Add(applyCard);
            panel.Controls.Add(runCard);
            panel.Controls.Add(lblResults);
            panel.Controls.Add(_results);
            panel.Controls.Add(_btnCopyWorking);
            panel.Controls.Add(_btnCopyReport);
            panel.Controls.Add(_btnApplyBest);
            panel.Controls.Add(header);
            panel.Controls.Add(_lblMainStatus);

            SelectService("gemini.google.com");
            string savedRelay = savedHosts.RelayDoh;
            if (!string.IsNullOrWhiteSpace(savedRelay))
                AppendHost(savedRelay);
            RebuildHostRows();
            UpdateClearButton();
            return panel;
        }

        private void ShowResultsPlaceholder()
        {
            _results.Controls.Clear();
            _results.Controls.Add(new Label
            {
                Text = "Выберите сервис и нажмите «Проверить соединение».\n\n"
                    + "Зелёный — сервис открывается через этот DNS.\n"
                    + "Жёлтый — DNS отвечает, но обход не работает.\n"
                    + "Красный — сервер недоступен.",
                ForeColor = UiTheme.Muted,
                AutoSize = false,
                Size = new Size(_results.Width - 24, 120),
                Location = new Point(4, 8)
            });
        }

        private static Label MakeCounter(string text, int x, int y, Color color)
        {
            return new Label
            {
                Text = text,
                AutoSize = false,
                Size = new Size(116, 24),
                Location = new Point(x, y),
                ForeColor = color,
                Font = UiTheme.SectionFont
            };
        }

        private sealed class ServiceItem
        {
            public string Title;
            public string Host;
            public bool Custom;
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

        private void AddCustomService()
        {
            if (IsWorking())
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Сначала остановите текущую проверку.";
                return;
            }

            string title = (_txtServiceName.Text ?? "").Trim().Replace("\t", " ");
            string host = NormalizeHost(_txtServiceHost.Text);
            if (string.IsNullOrEmpty(host) || host.IndexOf('.') < 0 || host.IndexOf(' ') >= 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Danger;
                _lblMainStatus.Text = "Введите домен сервиса, например chat.example.com.";
                return;
            }
            if (IsRemovedService(host))
            {
                _txtServiceName.Text = "";
                _txtServiceHost.Text = "";
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Этот сервис в список не добавляется.";
                return;
            }
            if (title.Length == 0)
                title = host;
            if (title.Length > 28)
                title = title.Substring(0, 28);

            ServiceItem existing = FindService(host);
            _txtServiceName.Text = "";
            _txtServiceHost.Text = "";
            if (existing != null)
            {
                SelectService(existing.Host);
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = existing.Title + " уже есть в списке.";
                return;
            }

            _services.Add(new ServiceItem { Title = title, Host = host, Custom = true });
            SelectService(host);
            _lblMainStatus.ForeColor = UiTheme.Ok;
            _lblMainStatus.Text = "Сервис «" + title + "» добавлен со своим списком DNS.";
        }

        private void RemoveCustomService(string host)
        {
            if (IsWorking())
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Сначала остановите текущую проверку.";
                return;
            }

            ServiceItem item = FindService(host);
            if (item == null || !item.Custom)
                return;

            DialogResult confirm = MessageBox.Show(this,
                "Удалить сервис «" + item.Title + "» и его список DNS?",
                "DoH Configurator",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
                return;

            _services.Remove(item);
            _targetLists.Remove(host);
            if (string.Equals(_listKey, host, StringComparison.OrdinalIgnoreCase))
            {
                _listKey = null;
                _hosts.Clear();
                SelectService("gemini.google.com");
            }
            else
            {
                SaveHosts();
                RebuildServiceList();
            }
            _lblMainStatus.ForeColor = UiTheme.Warn;
            _lblMainStatus.Text = "Сервис «" + item.Title + "» удалён.";
        }

        private void RebuildServiceList()
        {
            if (_serviceList == null)
                return;
            _serviceList.SuspendLayout();
            _serviceList.Controls.Clear();
            _serviceList.AutoScrollPosition = Point.Empty;
            int y = 0;
            int rowW = _serviceList.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2;
            if (rowW < 80)
                rowW = 300;
            foreach (ServiceItem item in _services)
            {
                ServiceItem captured = item;
                bool on = string.Equals(captured.Host, _listKey, StringComparison.OrdinalIgnoreCase);
                var row = new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(rowW, 28),
                    BackColor = on ? UiTheme.Accent : Color.FromArgb(248, 250, 252),
                    Cursor = Cursors.Hand
                };
                var name = new Label
                {
                    Text = captured.Title,
                    AutoSize = false,
                    AutoEllipsis = true,
                    Size = new Size(captured.Custom ? 118 : 150, 20),
                    Location = new Point(8, 4),
                    ForeColor = on ? Color.White : UiTheme.Text,
                    Font = UiTheme.SectionFont,
                    BackColor = row.BackColor,
                    Cursor = Cursors.Hand
                };
                var hostLabel = new Label
                {
                    Text = captured.Host,
                    AutoSize = false,
                    AutoEllipsis = true,
                    Size = new Size(rowW - (captured.Custom ? 168 : 166), 20),
                    Location = new Point(captured.Custom ? 128 : 160, 5),
                    ForeColor = on ? Color.FromArgb(226, 232, 240) : UiTheme.Muted,
                    Font = UiTheme.SmallFont,
                    BackColor = row.BackColor,
                    Cursor = Cursors.Hand
                };
                EventHandler pick = (s, e) => SelectService(captured.Host);
                row.Click += pick;
                name.Click += pick;
                hostLabel.Click += pick;
                row.Controls.Add(name);
                row.Controls.Add(hostLabel);
                if (captured.Custom)
                {
                    var del = UiTheme.MakeSecondaryButton("✕", 26);
                    del.Height = 22;
                    del.ForeColor = UiTheme.Danger;
                    del.Location = new Point(rowW - 32, 3);
                    del.Click += (s, e) => RemoveCustomService(captured.Host);
                    row.Controls.Add(del);
                }
                _serviceList.Controls.Add(row);
                y += 28;
            }
            _serviceList.AutoScrollMinSize = new Size(0, Math.Max(0, y));
            _serviceList.ResumeLayout();
        }

        private void SelectService(string host)
        {
            if (string.IsNullOrWhiteSpace(host))
                return;
            host = host.Trim();
            if (IsWorking() && !string.Equals(_listKey, host, StringComparison.OrdinalIgnoreCase))
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Сначала остановите текущую проверку.";
                return;
            }

            bool changed = !string.Equals(_listKey, host, StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(_listKey))
                _targetLists[_listKey] = new List<string>(_hosts);

            _listKey = host;
            _hosts.Clear();
            List<string> stored;
            if (_targetLists.TryGetValue(host, out stored))
            {
                foreach (string url in stored)
                    _hosts.Add(url);
            }
            else
            {
                foreach (string url in AppConfig.HostsFor(host))
                {
                    if (!ContainsHost(url))
                        _hosts.Add(url);
                }
                _targetLists[host] = new List<string>(_hosts);
            }

            if (_lblHostsStep != null)
                _lblHostsStep.Text = "2   Список · " + TargetTitle(host);
            RebuildServiceList();
            RebuildHostRows();
            UpdateClearButton();
            if (!changed)
                return;

            _lastRows = new List<ServerRow>();
            _expanded.Clear();
            if (_results != null)
                ShowResultsPlaceholder();
            if (_btnCopyWorking != null)
                _btnCopyWorking.Enabled = false;
            if (_btnCopyReport != null)
                _btnCopyReport.Enabled = false;
            if (_btnApplyBest != null)
                _btnApplyBest.Enabled = false;
            if (_lblCountAll != null)
                _lblCountAll.Text = "Всего: 0";
            if (_lblCountOk != null)
                _lblCountOk.Text = "Успешно: 0";
            if (_lblCountBad != null)
                _lblCountBad.Text = "Ошибок: 0";
            SaveHosts();
        }

        private void RefreshBrowsers()
        {
            var previouslyChecked = new HashSet<BrowserKind>();
            bool hadItems = _lstBrowsers.Items.Count > 0;
            for (int i = 0; i < _lstBrowsers.Items.Count; i++)
            {
                if (!_lstBrowsers.GetItemChecked(i))
                    continue;
                var item = _lstBrowsers.Items[i] as BrowserListItem;
                if (item != null)
                    previouslyChecked.Add(item.Browser.Kind);
            }

            _browsers = BrowserDetector.Detect();
            _lstBrowsers.Items.Clear();

            var policyBrowsers = _browsers.Where(b => b.SupportsPolicy).ToList();

            foreach (DetectedBrowser browser in policyBrowsers)
            {
                string current = RegistryPolicyWriter.ReadCurrentTemplate(browser);
                int index = _lstBrowsers.Items.Add(new BrowserListItem(browser, current));
                bool check = !hadItems || previouslyChecked.Contains(browser.Kind);
                _lstBrowsers.SetItemChecked(index, check);
            }

            if (policyBrowsers.Count == 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Браузеры с поддержкой политик (Chrome / Edge / Яндекс) не найдены.";
            }
        }

        private sealed class ServerRow
        {
            public string Title;
            public string Url;
            public BypassCheckResult Check;
        }

        private string CurrentTarget()
        {
            if (!string.IsNullOrEmpty(_listKey))
                return _listKey;
            return "gemini.google.com";
        }

        private void RebuildHostRows()
        {
            if (_hostList == null)
                return;
            _hostList.Controls.Clear();
            _hostList.AutoScrollPosition = Point.Empty;
            _hostSpinners.Clear();
            _hostLabels.Clear();
            int y = 0;
            int rowW = _hostList.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2;
            foreach (string url in _hosts.ToArray())
            {
                string captured = url;
                bool busy = _checkingHosts.Contains(captured);
                var row = new Panel
                {
                    Location = new Point(0, y),
                    Size = new Size(rowW, 32),
                    BackColor = Color.FromArgb(248, 250, 252)
                };
                var spin = new Panel
                {
                    Location = new Point(6, 7),
                    Size = new Size(18, 18),
                    BackColor = row.BackColor,
                    Visible = busy
                };
                spin.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var pen = new Pen(UiTheme.Accent, 2f))
                        e.Graphics.DrawArc(pen, 1, 1, 14, 14, _spinAngle, 100);
                };
                var label = new Label
                {
                    Text = DisplayHost(captured),
                    AutoSize = false,
                    AutoEllipsis = true,
                    Size = new Size(rowW - (busy ? 70 : 48), 22),
                    Location = new Point(busy ? 28 : 8, 7),
                    ForeColor = UiTheme.Text,
                    Font = UiTheme.BodyFont
                };
                _hostSpinners[captured] = spin;
                _hostLabels[captured] = label;
                var del = UiTheme.MakeSecondaryButton("✕", 30);
                del.Height = 26;
                del.ForeColor = UiTheme.Danger;
                del.Location = new Point(rowW - 36, 3);
                new ToolTip().SetToolTip(del, "Удалить из списка");
                del.Click += (s, e) =>
                {
                    _hosts.Remove(captured);
                    SaveHosts();
                    RebuildHostRows();
                };
                row.Controls.Add(spin);
                row.Controls.Add(label);
                row.Controls.Add(del);
                _hostList.Controls.Add(row);
                y += 34;
            }
            _hostList.AutoScrollMinSize = new Size(0, Math.Max(0, y));
            if (_checkingHosts.Count > 0)
                StartSpin();
        }

        private void SetHostChecking(string url, bool on)
        {
            if (string.IsNullOrEmpty(url))
                return;
            if (on)
                _checkingHosts.Add(url);
            else
                _checkingHosts.Remove(url);

            Panel spin;
            Label label;
            if (_hostSpinners.TryGetValue(url, out spin) && _hostLabels.TryGetValue(url, out label) && !spin.IsDisposed)
            {
                spin.Visible = on;
                int rowW = spin.Parent != null ? spin.Parent.Width : label.Width + 48;
                label.Location = new Point(on ? 28 : 8, 7);
                label.Size = new Size(Math.Max(40, rowW - (on ? 70 : 48)), 22);
            }

            if (on)
                StartSpin();
            else if (_checkingHosts.Count == 0)
                StopSpin();
        }

        private void ClearCheckingMarks()
        {
            string[] urls = new string[_checkingHosts.Count];
            _checkingHosts.CopyTo(urls);
            foreach (string url in urls)
                SetHostChecking(url, false);
        }

        private void StartSpin()
        {
            if (_spinTimer == null)
            {
                _spinTimer = new System.Windows.Forms.Timer();
                _spinTimer.Interval = 40;
                _spinTimer.Tick += (s, e) =>
                {
                    _spinAngle = (_spinAngle + 24) % 360;
                    foreach (Panel spin in _hostSpinners.Values)
                    {
                        if (spin.Visible && !spin.IsDisposed)
                            spin.Invalidate();
                    }
                };
            }
            if (!_spinTimer.Enabled)
                _spinTimer.Start();
        }

        private void StopSpin()
        {
            if (_spinTimer != null)
                _spinTimer.Stop();
            _spinAngle = 0;
        }

        private static string DisplayHost(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out uri))
                return url ?? "";
            if (!uri.IsDefaultPort && uri.Port != 443)
                return uri.Host + ":" + uri.Port;
            return uri.Host;
        }

        private bool ContainsHost(string url)
        {
            foreach (string have in _hosts)
            {
                if (string.Equals(have, url, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void AddHostFromBox()
        {
            string url = AppConfig.ResolveDohUrl(_txtNewHost.Text);
            if (string.IsNullOrEmpty(url))
            {
                _lblMainStatus.ForeColor = UiTheme.Danger;
                _lblMainStatus.Text = "Введите хост или https-адрес DoH.";
                return;
            }
            if (ContainsHost(url))
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Такой DNS уже есть в списке.";
                return;
            }
            _hosts.Add(url);
            _txtNewHost.Text = "";
            SaveHosts();
            RebuildHostRows();
            _lblMainStatus.ForeColor = UiTheme.Ok;
            _lblMainStatus.Text = "Добавлено: " + DisplayHost(url);
        }

        private void SaveHosts()
        {
            if (!string.IsNullOrEmpty(_listKey))
                _targetLists[_listKey] = new List<string>(_hosts);

            var custom = new List<string>();
            foreach (ServiceItem item in _services)
            {
                if (item.Custom)
                    custom.Add(item.Title.Replace("\t", " ") + "\t" + item.Host);
            }

            AppState state = AppState.Load();
            state.Hosts = string.Join("\n", _hosts.ToArray());
            state.HostsBackup = null;
            state.TargetHosts = EncodeMap(_targetLists);
            state.TargetHostsBackup = null;
            state.CustomServices = string.Join("\n", custom.ToArray());
            state.Save();
        }

        private void ClearHosts()
        {
            string key = string.IsNullOrEmpty(_listKey) ? "gemini.google.com" : _listKey;
            if (_hosts.Count == 0)
                return;

            DialogResult confirm = MessageBox.Show(this,
                "Убрать серверы из списка для " + TargetTitle(key) + " (" + _hosts.Count + ")?",
                "DoH Configurator",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
                return;

            int count = _hosts.Count;
            _hosts.Clear();
            SaveHosts();
            RebuildHostRows();
            UpdateClearButton();
            _lblMainStatus.ForeColor = UiTheme.Warn;
            _lblMainStatus.Text = "Список для " + TargetTitle(key) + " очищен: " + count + " серверов.";
        }

        private void UpdateClearButton()
        {
            if (_btnClear == null)
                return;
            _btnClear.Text = "Очистить";
            _btnClear.ForeColor = UiTheme.Danger;
            _btnClear.Enabled = _hosts.Count > 0;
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

        private bool IsWorking()
        {
            return _workCancel != null;
        }

        private CancellationToken StartWork()
        {
            _workStartedUtc = DateTime.UtcNow;
            _workCancel = new CancellationTokenSource();
            SetBusy(true);
            return _workCancel.Token;
        }

        private void StopWork()
        {
            if (_workCancel == null)
                return;
            if ((DateTime.UtcNow - _workStartedUtc).TotalMilliseconds < 400)
                return;
            try
            {
                _workCancel.Cancel();
            }
            catch
            {
                // already disposed
            }
            _lblMainStatus.ForeColor = UiTheme.Muted;
            _lblMainStatus.Text = "Останавливаю…";
        }

        private void FinishWork()
        {
            if (_workCancel != null)
            {
                _workCancel.Dispose();
                _workCancel = null;
            }
            ClearCheckingMarks();
            SetBusy(false);
        }

        private void SetBusy(bool busy)
        {
            if (_btnCheck != null)
            {
                _btnCheck.Text = busy ? "Остановить" : "Проверить соединение";
                _btnCheck.Enabled = true;
            }
            if (_btnSearch != null)
            {
                _btnSearch.Text = busy ? "Остановить" : "Найти DNS";
                _btnSearch.Enabled = true;
            }
            if (_btnRelay != null)
            {
                _btnRelay.Text = busy ? "Остановить" : "Fast Relay";
                _btnRelay.Enabled = true;
            }
            if (_btnAddHost != null)
                _btnAddHost.Enabled = !busy;
        }

        private List<ServerRow> ReadHostRows()
        {
            var rows = new List<ServerRow>();
            foreach (string raw in _hosts)
            {
                string url = AppConfig.ResolveDohUrl(raw);
                if (string.IsNullOrEmpty(url))
                    continue;
                rows.Add(new ServerRow { Title = DisplayHost(url), Url = url });
            }
            return rows;
        }

        private async Task CheckAll()
        {
            string target = CurrentTarget();
            List<ServerRow> rows = ReadHostRows();
            if (rows.Count == 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Danger;
                _lblMainStatus.Text = "Добавьте хотя бы один DNS-сервер.";
                return;
            }

            CancellationToken token = StartWork();
            var tasks = new List<Task>();
            try
            {
                _lblMainStatus.ForeColor = UiTheme.Muted;
                _lblMainStatus.Text = "Проверка системного DNS…";
                _systemAnswer = await LookupSystemAnswer(target, token);
                ClearLiveResults(target);
                int generation = _resultsGeneration;
                int done = 0;
                var gate = new SemaphoreSlim(4);
                foreach (ServerRow row in rows)
                {
                    await gate.WaitAsync(token);
                    ServerRow current = row;
                    SetHostChecking(current.Url, true);
                    tasks.Add(Task.Run(async delegate
                    {
                        try
                        {
                            current.Check = await DohBypassCheck.CheckAsync(current.Url, target, "", 10000, token);
                        }
                        catch (OperationCanceledException)
                        {
                            current.Check = null;
                        }
                        catch (Exception ex)
                        {
                            current.Check = new BypassCheckResult
                            {
                                Domain = target,
                                Detail = ex.Message,
                                Address = ""
                            };
                        }
                        finally
                        {
                            int n = Interlocked.Increment(ref done);
                            try
                            {
                                BeginInvoke((Action)delegate
                                {
                                    if (!IsDisposed)
                                        SetHostChecking(current.Url, false);
                                    if (IsDisposed || generation != _resultsGeneration)
                                        return;
                                    PublishRows(rows, target, false);
                                    if (token.IsCancellationRequested || n >= rows.Count)
                                        return;
                                    _lblMainStatus.ForeColor = UiTheme.Muted;
                                    _lblMainStatus.Text = "Проверка " + n + " из " + rows.Count + ": " + current.Title;
                                });
                            }
                            catch
                            {
                                // window is closing
                            }
                            gate.Release();
                        }
                    }));
                }
                await Task.WhenAll(tasks.ToArray());
                PublishRows(rows, target);
                if (token.IsCancellationRequested)
                {
                    int ready = CountChecked(rows);
                    _lblMainStatus.ForeColor = UiTheme.Warn;
                    _lblMainStatus.Text = "Проверка остановлена. Готово " + ready + " из " + rows.Count + ".";
                }
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (tasks.Count > 0)
                        await Task.WhenAll(tasks.ToArray());
                }
                catch
                {
                    // leftover probes were cancelled
                }
                PublishRows(rows, target);
                int ready = CountChecked(rows);
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Проверка остановлена. Готово " + ready + " из " + rows.Count + ".";
            }
            finally
            {
                FinishWork();
            }
        }

        private List<string> SearchUrls()
        {
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in _hosts)
            {
                string url = AppConfig.ResolveDohUrl(raw);
                if (!string.IsNullOrEmpty(url) && seen.Add(url))
                    list.Add(url);
            }
            foreach (string url in DohBypassCheck.LoadSearchUrls())
            {
                if (seen.Add(url))
                    list.Add(url);
            }
            return list;
        }

        private async Task SearchDns()
        {
            CancellationToken token = StartWork();
            var tasks = new List<Task>();
            var rows = new List<ServerRow>();
            int total = 0;
            int found = 0;
            string target = CurrentTarget();
            try
            {
                _lblMainStatus.ForeColor = UiTheme.Muted;
                _lblMainStatus.Text = "Проверка стандартного списка и дополнительных DNS…";
                ClearLiveResults(target);
                int generation = _resultsGeneration;
                List<string> urls = SearchUrls();
                int done = 0;
                found = 0;
                total = urls.Count;
                var rowsGate = new object();
                var gate = new SemaphoreSlim(8);
                foreach (string url in urls)
                {
                    await gate.WaitAsync(token);
                    string current = url;
                    SetHostChecking(current, true);
                    tasks.Add(Task.Run(async delegate
                    {
                        BypassCheckResult check = null;
                        bool cancelled = false;
                        try
                        {
                            check = await DohBypassCheck.CheckAsync(current, target, "", 6000, token);
                        }
                        catch (OperationCanceledException)
                        {
                            cancelled = true;
                        }
                        catch (Exception ex)
                        {
                            check = new BypassCheckResult
                            {
                                Domain = target,
                                Detail = ex.Message,
                                Address = ""
                            };
                        }
                        finally
                        {
                            gate.Release();
                            try
                            {
                                BeginInvoke((Action)delegate
                                {
                                    if (!IsDisposed)
                                        SetHostChecking(current, false);
                                });
                            }
                            catch
                            {
                                // window is closing
                            }
                        }

                        if (cancelled || check == null)
                            return;

                        int n = Interlocked.Increment(ref done);
                        bool works = check.BypassWorks;
                        int f = found;
                        if (works)
                            f = Interlocked.Increment(ref found);
                        var row = new ServerRow
                        {
                            Title = DisplayHost(current),
                            Url = current,
                            Check = check
                        };
                        List<ServerRow> snapshot;
                        lock (rowsGate)
                        {
                            rows.Add(row);
                            snapshot = new List<ServerRow>(rows);
                        }
                        string title = row.Title;
                        try
                        {
                            BeginInvoke((Action)delegate
                            {
                                if (IsDisposed || generation != _resultsGeneration)
                                    return;
                                if (works)
                                    AppendHost(current);
                                PublishRows(snapshot, target, false);
                                if (token.IsCancellationRequested || n >= total)
                                    return;
                                _lblMainStatus.ForeColor = UiTheme.Muted;
                                _lblMainStatus.Text = "Поиск " + n + " из " + total + ": " + title + " · рабочих " + f;
                            });
                        }
                        catch
                        {
                            // window is closing
                        }
                    }));
                }

                await Task.WhenAll(tasks.ToArray());
                if (!token.IsCancellationRequested)
                    _systemAnswer = await LookupSystemAnswer(target, token);
                PublishRows(rows, target);
                if (token.IsCancellationRequested)
                {
                    _lblMainStatus.ForeColor = UiTheme.Warn;
                    _lblMainStatus.Text = "Поиск остановлен. Проверено " + rows.Count + " из " + total + ", рабочих " + found + ".";
                    return;
                }
                _lblMainStatus.ForeColor = found > 0 ? UiTheme.Ok : UiTheme.Warn;
                _lblMainStatus.Text = found > 0
                    ? "Из стандартных и дополнительных DNS " + TargetTitle(target) + " открывают " + found + ". Рабочие добавлены в список."
                    : "Ни стандартные, ни дополнительные DNS не открыли " + TargetTitle(target) + ".";
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (tasks.Count > 0)
                        await Task.WhenAll(tasks.ToArray());
                }
                catch
                {
                    // leftover probes were cancelled
                }
                PublishRows(rows, target);
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Поиск остановлен. Проверено " + rows.Count + " из " + total + ", рабочих " + found + ".";
            }
            finally
            {
                FinishWork();
            }
        }

        private static int CountChecked(List<ServerRow> rows)
        {
            int ready = 0;
            foreach (ServerRow row in rows)
            {
                if (row.Check != null)
                    ready++;
            }
            return ready;
        }

        private void ClearLiveResults(string target)
        {
            _resultsGeneration++;
            _expanded.Clear();
            _lastRows = new List<ServerRow>();
            _lastTarget = target;
            _results.Controls.Clear();
            _lblCountAll.Text = "Всего: 0";
            _lblCountOk.Text = "Успешно: 0";
            _lblCountBad.Text = "Ошибок: 0";
            _btnCopyWorking.Enabled = false;
            _btnCopyReport.Enabled = false;
            _btnApplyBest.Enabled = false;
        }

        private void PublishRows(List<ServerRow> rows, string target)
        {
            PublishRows(rows, target, true);
        }

        private void PublishRows(List<ServerRow> rows, string target, bool final)
        {
            var ready = new List<ServerRow>();
            foreach (ServerRow row in rows)
            {
                if (row.Check != null)
                    ready.Add(row);
            }
            ready.Sort(delegate(ServerRow a, ServerRow b)
            {
                int scoreA = a.Check != null && a.Check.BypassWorks ? 0 : (a.Check != null && a.Check.DnsOk ? 1 : 2);
                int scoreB = b.Check != null && b.Check.BypassWorks ? 0 : (b.Check != null && b.Check.DnsOk ? 1 : 2);
                int cmp = scoreA.CompareTo(scoreB);
                if (cmp != 0)
                    return cmp;
                int msA = a.Check != null ? a.Check.ElapsedMs : int.MaxValue;
                int msB = b.Check != null ? b.Check.ElapsedMs : int.MaxValue;
                return msA.CompareTo(msB);
            });
            if (final)
                _resultsGeneration++;
            _lastRows = ready;
            _lastTarget = target;
            if (final)
            {
                foreach (ServerRow row in ready)
                {
                    if (row.Check != null && row.Check.BypassWorks)
                        AppendHost(row.Url);
                }
            }
            if (ready.Count > 0)
                RenderResults(ready, target, final);
        }

        private void RenderResults(List<ServerRow> rows, string target)
        {
            RenderResults(rows, target, !IsWorking());
        }

        private void RenderResults(List<ServerRow> rows, string target, bool writeStatus)
        {
            Point scroll = _results.AutoScrollPosition;
            _results.SuspendLayout();
            _results.AutoScrollPosition = Point.Empty;
            _results.Controls.Clear();
            int ok = 0;
            int bad = 0;
            int y = 0;
            int cardW = _results.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2;
            string shortName = TargetTitle(target);

            foreach (ServerRow row in rows)
            {
                BypassCheckResult check = row.Check;
                bool works = check != null && check.BypassWorks;
                bool alive = check != null && check.DnsOk;
                if (works) ok++;
                else bad++;

                Color tone = works ? UiTheme.Ok : (alive ? UiTheme.Warn : UiTheme.Danger);
                string headline;
                if (works)
                    headline = "Работает для " + shortName + "  ·  IP: " + check.Address;
                else if (alive && check.Detail != null && check.Detail.StartsWith("Google", StringComparison.Ordinal))
                    headline = check.Detail + "  ·  IP: " + check.Address;
                else if (alive)
                    headline = "DNS живой, но обход не работает  ·  IP: " + check.Address;
                else
                    headline = check != null ? check.Detail : "Нет ответа";

                string url = row.Url;
                bool open = _expanded.Contains(url);
                string details = BuildDetails(check, shortName, target);
                int detailsHeight = 0;
                if (open)
                {
                    Size measured = TextRenderer.MeasureText(details, UiTheme.SmallFont, new Size(cardW - 40, 1000),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
                    detailsHeight = Math.Max(18, measured.Height);
                }
                int buttonY = open ? 58 + detailsHeight + 8 : 58;

                var card = UiTheme.MakeCard();
                card.Size = new Size(cardW, buttonY + 42);
                card.Location = new Point(0, y);

                var bar = new Panel
                {
                    BackColor = tone,
                    Location = new Point(0, 0),
                    Size = new Size(6, card.Height)
                };
                var title = new Label
                {
                    Text = row.Title,
                    Font = UiTheme.SectionFont,
                    ForeColor = UiTheme.Text,
                    AutoSize = false,
                    Size = new Size(cardW - 140, 22),
                    Location = new Point(18, 8)
                };
                var ms = new Label
                {
                    Text = (check != null ? check.ElapsedMs : 0) + " мс",
                    ForeColor = UiTheme.Muted,
                    AutoSize = false,
                    Size = new Size(100, 20),
                    TextAlign = ContentAlignment.TopRight,
                    Location = new Point(cardW - 116, 10)
                };
                var status = new Label
                {
                    Text = headline,
                    ForeColor = tone,
                    AutoSize = false,
                    AutoEllipsis = true,
                    Size = new Size(cardW - 36, 20),
                    Location = new Point(18, 32)
                };
                card.Controls.Add(bar);
                card.Controls.Add(title);
                card.Controls.Add(ms);
                card.Controls.Add(status);
                Label detailsLabel = null;
                if (open)
                {
                    detailsLabel = new Label
                    {
                        Text = details,
                        ForeColor = UiTheme.Text,
                        Font = UiTheme.SmallFont,
                        AutoSize = false,
                        Size = new Size(cardW - 36, detailsHeight),
                        Location = new Point(18, 58),
                        Cursor = Cursors.Hand
                    };
                    card.Controls.Add(detailsLabel);
                }

                string toggleUrl = url;
                EventHandler toggle = (s, e) => ToggleResult(toggleUrl);
                card.Cursor = Cursors.Hand;
                card.Click += toggle;
                bar.Cursor = Cursors.Hand;
                bar.Click += toggle;
                title.Cursor = Cursors.Hand;
                title.Click += toggle;
                ms.Cursor = Cursors.Hand;
                ms.Click += toggle;
                status.Cursor = Cursors.Hand;
                status.Click += toggle;
                if (detailsLabel != null)
                    detailsLabel.Click += toggle;

                var copy = MakeSmallButton("Копировать URL", 140, 18, buttonY, false);
                copy.Height = 30;
                copy.Click += (s, e) => CopyUrl(url);
                card.Controls.Add(copy);

                if (works || alive)
                {
                    var apply = MakeSmallButton("Применить", 130, cardW - 148, buttonY, works);
                    apply.Height = 30;
                    apply.Click += (s, e) =>
                    {
                        _selectedDohUrl = url;
                        ApplyPolicies(false);
                    };
                    card.Controls.Add(apply);
                }

                _results.Controls.Add(card);
                y += card.Height + 10;
            }

            _results.ResumeLayout();
            _results.AutoScrollPosition = new Point(-scroll.X, -scroll.Y);

            _lblCountAll.Text = "Всего: " + rows.Count;
            _lblCountOk.Text = "Успешно: " + ok;
            _lblCountBad.Text = "Ошибок: " + bad;
            _btnCopyWorking.Enabled = ok > 0;
            _btnCopyReport.Enabled = rows.Count > 0;
            _btnApplyBest.Enabled = ok > 0;
            if (!writeStatus)
                return;
            _lblMainStatus.ForeColor = ok > 0 ? UiTheme.Ok : UiTheme.Warn;
            _lblMainStatus.Text = ok > 0
                ? "Системный DNS отвечает: " + _systemAnswer + ". Рабочих серверов: " + ok + " — «Применить лучший» выберет самый быстрый."
                : "Системный DNS отвечает: " + _systemAnswer + ". Ни один сервер не открыл " + shortName + ".";
        }

        private void ToggleResult(string url)
        {
            if (_expanded.Contains(url))
                _expanded.Remove(url);
            else
                _expanded.Add(url);
            RenderResults(_lastRows, _lastTarget);
        }

        private static string BuildDetails(BypassCheckResult check, string title, string target)
        {
            if (check == null)
                return "• Нет данных";

            var lines = new List<string>();
            lines.Add("• Режим проверки: " + title);
            lines.Add("• Проверяемый адрес: " + target);
            lines.Add("• IP DNS-сервера: " + (string.IsNullOrEmpty(check.ServerIp) ? "нет" : check.ServerIp));
            lines.Add("• Выданный IP (" + title + "): " + (string.IsNullOrEmpty(check.Address) ? "нет" : check.Address));
            string dot = check.DotOpen ? check.DotMs + " мс" : "закрыт";
            lines.Add("• Отклик DoT / Общий: " + dot + " / " + check.ElapsedMs + " мс");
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
                lines.Add("• Статус прокси: HTTPS 443 OK (" + check.HttpStatus + ") — доступ к " + title + " открыт");
            else if (!string.IsNullOrEmpty(check.Layer4))
                lines.Add("• " + check.Layer4);
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        private string TargetTitle(string host)
        {
            ServiceItem item = FindService(host);
            if (item != null && !string.IsNullOrEmpty(item.Title))
                return item.Title;
            foreach (string[] pair in AppConfig.CheckTargets)
            {
                if (string.Equals(pair[1], host, StringComparison.OrdinalIgnoreCase))
                    return pair[0];
            }
            return host;
        }

        private void CopyUrl(string url)
        {
            CopyText(url, "URL скопирован: " + url);
        }

        private void CopyText(string text, string status)
        {
            try
            {
                Clipboard.SetText(text);
                _lblMainStatus.ForeColor = UiTheme.Ok;
                _lblMainStatus.Text = status;
            }
            catch
            {
                MessageBox.Show(this, "Не удалось скопировать в буфер обмена.", "DoH Configurator",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopyWorking()
        {
            var urls = new List<string>();
            foreach (ServerRow row in _lastRows)
            {
                if (row.Check != null && row.Check.BypassWorks)
                    urls.Add(row.Url);
            }
            if (urls.Count == 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Рабочих DNS в последней проверке нет.";
                return;
            }
            CopyText(string.Join(Environment.NewLine, urls.ToArray()), "Скопированы рабочие DNS: " + urls.Count);
        }

        private void CopyReport()
        {
            if (_lastRows == null || _lastRows.Count == 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Сначала запустите проверку.";
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("--- Отчёт DoH Configurator ---");
            sb.AppendLine("Цель: " + _lastTarget + " (" + TargetTitle(_lastTarget) + ")");
            sb.AppendLine("Системный DNS: " + ReadSystemDns());
            sb.AppendLine("Ответ системы на " + _lastTarget + ": " + _systemAnswer);
            sb.AppendLine(_lblCountAll.Text + "  " + _lblCountOk.Text + "  " + _lblCountBad.Text);
            sb.AppendLine();
            foreach (ServerRow row in _lastRows)
            {
                sb.AppendLine(row.Title + "  " + row.Url);
                sb.AppendLine(BuildDetails(row.Check, TargetTitle(_lastTarget), _lastTarget));
                sb.AppendLine();
            }
            CopyText(sb.ToString().TrimEnd(), "Отчёт скопирован.");
        }

        private void AppendHost(string url)
        {
            string resolved = AppConfig.ResolveDohUrl(url);
            if (string.IsNullOrEmpty(resolved))
                return;
            if (ContainsHost(resolved))
                return;
            _hosts.Add(resolved);
            SaveHosts();
            RebuildHostRows();
        }

        private async Task RequestRelay()
        {
            CancellationToken token = StartWork();
            _lblMainStatus.ForeColor = UiTheme.Muted;
            _lblMainStatus.Text = "Запрос личного адреса Fast Relay…";
            try
            {
                RelayIssue issue = await RelayService.RequestAsync(token);
                if (issue.Personal)
                {
                    AppState state = AppState.Load();
                    state.RelayDoh = issue.Url;
                    state.Save();
                }
                AppendHost(issue.Url);
                _lblMainStatus.ForeColor = issue.Personal ? UiTheme.Ok : UiTheme.Warn;
                _lblMainStatus.Text = issue.Message;
            }
            catch (OperationCanceledException)
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Запрос Fast Relay остановлен.";
            }
            finally
            {
                FinishWork();
            }
        }

        private string GetSelectedDoh()
        {
            return (_selectedDohUrl ?? "").Trim();
        }

        private void SelectDohUrl(string url)
        {
            _selectedDohUrl = url;
        }

        private List<DetectedBrowser> GetSelectedPolicyBrowsers()
        {
            var selected = new List<DetectedBrowser>();
            for (int i = 0; i < _lstBrowsers.Items.Count; i++)
            {
                if (!_lstBrowsers.GetItemChecked(i))
                    continue;
                var item = _lstBrowsers.Items[i] as BrowserListItem;
                if (item != null)
                    selected.Add(item.Browser);
            }
            return selected;
        }

        private bool TryGetValidDoh(out string doh)
        {
            doh = GetSelectedDoh();
            Uri uri;
            if (string.IsNullOrWhiteSpace(doh)
                || !Uri.TryCreate(doh, UriKind.Absolute, out uri)
                || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrEmpty(uri.Host))
            {
                MessageBox.Show(this,
                    "Укажите корректный DoH URL (должен начинаться с https:// и содержать имя сервера).",
                    "DoH Configurator",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                doh = null;
                return false;
            }

            if (uri.AbsolutePath.IndexOf("dns-query", StringComparison.OrdinalIgnoreCase) < 0)
            {
                DialogResult warn = MessageBox.Show(this,
                    "В адресе нет /dns-query. Использовать его всё равно?",
                    "DoH Configurator",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (warn != DialogResult.Yes)
                    return false;
            }

            return true;
        }

        private bool EnsureElevation(string action, string doh, List<DetectedBrowser> selected)
        {
            if (Elevation.IsAdministrator())
                return true;

            AppState state = AppState.Load();
            state.PendingAction = action;
            state.PendingDoh = doh;
            state.PendingBrowsers = string.Join(",", selected.Select(b => b.Kind.ToString()).ToArray());
            state.PendingWindows = _chkWindows != null && _chkWindows.Checked ? "1" : "0";
            state.LastResult = null;
            state.LastResultOk = null;
            state.Save();

            _lblMainStatus.ForeColor = UiTheme.Muted;
            _lblMainStatus.Text = "Подтвердите права администратора. Это окно останется открытым.";
            _lblMainStatus.Refresh();

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = "--elevated-pending",
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch
            {
                state.ClearPending();
                MessageBox.Show(this,
                    "Для записи политик нужны права администратора.",
                    "DoH Configurator",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }

            var started = DateTime.UtcNow;
            while ((DateTime.UtcNow - started).TotalSeconds < 120)
            {
                AppState done = AppState.Load();
                if (string.IsNullOrEmpty(done.PendingAction) && !string.IsNullOrEmpty(done.LastResult))
                {
                    _lblMainStatus.ForeColor = done.LastResultOk == "1" ? UiTheme.Ok : UiTheme.Warn;
                    _lblMainStatus.Text = done.LastResult;
                    RefreshBrowsers();
                    if (done.LastResultOk == "1")
                    {
                        FlushDnsCache();
                        if (string.Equals(action, "apply", StringComparison.OrdinalIgnoreCase))
                            VerifyApplied(doh);
                    }
                    return false;
                }
                System.Threading.Thread.Sleep(250);
            }

            _lblMainStatus.ForeColor = UiTheme.Warn;
            _lblMainStatus.Text = "Запись DNS не завершилась. Списки на экране сохранены.";
            return false;
        }

        private void TryRunPending(AppState state)
        {
            SelectDohUrl(state.PendingDoh);

            var kinds = new HashSet<string>(
                (state.PendingBrowsers ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                StringComparer.OrdinalIgnoreCase);

            if (kinds.Count > 0)
            {
                for (int i = 0; i < _lstBrowsers.Items.Count; i++)
                {
                    var item = _lstBrowsers.Items[i] as BrowserListItem;
                    bool check = item != null && kinds.Contains(item.Browser.Kind.ToString());
                    _lstBrowsers.SetItemChecked(i, check);
                }
            }

            if (_chkWindows != null)
                _chkWindows.Checked = state.PendingWindows == "1";

            string action = state.PendingAction;
            state.ClearPending();

            if (string.Equals(action, "apply", StringComparison.OrdinalIgnoreCase))
                ApplyPolicies(true);
            else if (string.Equals(action, "reset", StringComparison.OrdinalIgnoreCase))
                ResetPolicies(true, true);
        }

        private void ApplyPolicies(bool skipElevation)
        {
            string doh;
            if (!TryGetValidDoh(out doh))
                return;

            List<DetectedBrowser> selected = GetSelectedPolicyBrowsers();
            bool windows = _chkWindows != null && _chkWindows.Checked;
            if (selected.Count == 0 && !windows)
            {
                MessageBox.Show(this,
                    "Отметьте браузер или Windows.",
                    "DoH Configurator",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (!skipElevation && !EnsureElevation("apply", doh, selected))
                return;

            bool applied = false;
            if (windows)
            {
                string browserNote = ClearBrowserPolicies();
                WindowsDnsResult windowsResult = WindowsDns.Apply(doh, ServerIpFor(doh));
                applied = windowsResult.Ok;
                _lblMainStatus.ForeColor = windowsResult.Ok ? UiTheme.Ok : UiTheme.Warn;
                _lblMainStatus.Text = browserNote + windowsResult.Message;
            }
            else if (selected.Count > 0)
            {
                List<PolicyApplyResult> results = RegistryPolicyWriter.Apply(selected, doh);
                foreach (PolicyApplyResult result in results)
                {
                    if (result.Success)
                    {
                        applied = true;
                        break;
                    }
                }
                ShowResults(results, "Применено", "Не удалось применить");
                RefreshBrowsers();
            }

            if (applied)
            {
                FlushDnsCache();
                VerifyApplied(doh);
            }
        }

        private string ClearBrowserPolicies()
        {
            var policy = _browsers.Where(b => b.SupportsPolicy).ToList();
            if (policy.Count == 0)
                return "";

            List<PolicyApplyResult> cleared = RegistryPolicyWriter.Reset(policy);
            RefreshBrowsers();
            foreach (PolicyApplyResult result in cleared)
            {
                if (!result.Success)
                    return "Не все политики браузеров удалось снять. ";
            }
            return "Политики браузеров сняты, чтобы не спорить с Windows. ";
        }

        private string ServerIpFor(string doh)
        {
            foreach (ServerRow row in _lastRows)
            {
                if (row.Check == null || string.IsNullOrEmpty(row.Check.ServerIp))
                    continue;
                if (string.Equals(row.Url, doh, StringComparison.OrdinalIgnoreCase))
                    return row.Check.ServerIp;
            }
            return null;
        }

        private void ApplyBest()
        {
            ServerRow best = null;
            foreach (ServerRow row in _lastRows)
            {
                if (row.Check == null || !row.Check.BypassWorks)
                    continue;
                if (best == null || row.Check.ElapsedMs < best.Check.ElapsedMs)
                    best = row;
            }
            if (best == null)
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = "Сначала нужен сервер, который открывает выбранный домен.";
                return;
            }
            _selectedDohUrl = best.Url;
            _lblMainStatus.ForeColor = UiTheme.Muted;
            _lblMainStatus.Text = "Применяю самый быстрый: " + best.Title + " (" + best.Check.ElapsedMs + " мс)";
            ApplyPolicies(false);
        }

        private static void FlushDnsCache()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "ipconfig",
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

        private async void VerifyApplied(string doh)
        {
            if (IsWorking())
                return;
            string target = CurrentTarget();
            string previous = _lblMainStatus.Text ?? "";
            CancellationToken token = StartWork();
            _lblMainStatus.ForeColor = UiTheme.Muted;
            _lblMainStatus.Text = previous + " Повторная проверка…";
            try
            {
                BypassCheckResult check = await DohBypassCheck.CheckAsync(doh, target, "", 10000, token);
                if (IsDisposed)
                    return;
                if (check.BypassWorks)
                {
                    _lblMainStatus.ForeColor = UiTheme.Ok;
                    _lblMainStatus.Text = previous + " Кэш DNS сброшен. Повторно " + TargetTitle(target) + " открывается.";
                }
                else if (check.Detail != null && check.Detail.StartsWith("Google", StringComparison.Ordinal))
                {
                    _lblMainStatus.ForeColor = UiTheme.Warn;
                    _lblMainStatus.Text = previous + " Google блокирует IP этого DNS (" + check.Address + "). Выберите другой сервер.";
                }
                else
                {
                    _lblMainStatus.ForeColor = UiTheme.Warn;
                    _lblMainStatus.Text = previous + " Кэш DNS сброшен. Повторно доступ не подтвердился.";
                }
            }
            catch (OperationCanceledException)
            {
                if (!IsDisposed)
                {
                    _lblMainStatus.ForeColor = UiTheme.Warn;
                    _lblMainStatus.Text = previous + " Повторная проверка остановлена.";
                }
            }
            catch
            {
                // the policy is already written
            }
            finally
            {
                if (!IsDisposed)
                    FinishWork();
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

        private void ResetPolicies(bool skipElevation, bool skipConfirm)
        {
            List<DetectedBrowser> selected = GetSelectedPolicyBrowsers();
            bool windows = _chkWindows != null && _chkWindows.Checked;
            if (selected.Count == 0 && !windows)
            {
                MessageBox.Show(this,
                    "Отметьте браузер или Windows.",
                    "DoH Configurator",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (!skipConfirm)
            {
                string question = windows
                    ? "Сбросить DoH у выбранных браузеров и вернуть прежний DNS Windows?"
                    : "Удалить политики DoH для выбранных браузеров?";
                DialogResult confirm = MessageBox.Show(this,
                    question,
                    "DoH Configurator",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes)
                    return;
            }

            if (!skipElevation && !EnsureElevation("reset", GetSelectedDoh(), selected))
                return;

            if (selected.Count > 0)
            {
                List<PolicyApplyResult> results = RegistryPolicyWriter.Reset(selected);
                ShowResults(results, "Сброшено", "Не удалось сбросить");
                RefreshBrowsers();
            }

            if (windows)
            {
                WindowsDnsResult windowsResult = WindowsDns.Restore();
                _lblMainStatus.ForeColor = windowsResult.Ok ? UiTheme.Ok : UiTheme.Warn;
                string prefix = selected.Count > 0 ? _lblMainStatus.Text + " " : "";
                _lblMainStatus.Text = prefix + windowsResult.Message;
                FlushDnsCache();
            }
        }

        private void ShowResults(List<PolicyApplyResult> results, string successHint, string failHint)
        {
            var okNames = new List<string>();
            var failNames = new List<string>();

            foreach (PolicyApplyResult r in results)
            {
                if (r.Success)
                    okNames.Add(r.BrowserName);
                else
                    failNames.Add(r.BrowserName);
            }

            if (okNames.Count > 0 && failNames.Count == 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Ok;
                _lblMainStatus.Text = successHint + ": " + string.Join(", ", okNames)
                    + ". Перезапустите браузеры.";
            }
            else if (okNames.Count > 0)
            {
                _lblMainStatus.ForeColor = UiTheme.Warn;
                _lblMainStatus.Text = successHint + ": " + string.Join(", ", okNames)
                    + ". Не удалось: " + string.Join(", ", failNames) + ".";
            }
            else
            {
                _lblMainStatus.ForeColor = UiTheme.Danger;
                _lblMainStatus.Text = failHint
                    + (failNames.Count > 0 ? ": " + string.Join(", ", failNames) : "")
                    + ".";
            }
        }
    }
}
