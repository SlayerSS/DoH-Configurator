using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static DoHConfigurator.UiTheme;

namespace DoHConfigurator
{
    internal sealed partial class MainForm : Form
    {
        readonly ActionButton simple = new ActionButton("Простой", 3), expert = new ActionButton("Расширенный", 2);
        readonly ActionButton check = new ActionButton("Проверить DNS", 1), choose = new ActionButton("Применить…", 1);
        readonly ActionButton manual = new ActionButton("Задать вручную…"), restore = new ActionButton("Восстановить DNS…");
        readonly ActionButton showAll = new ActionButton("Все результаты  →", 4), details = new ActionButton("Подробнее");
        readonly ActionButton star = new ActionButton("В избранное"), tools = new ActionButton("Управление  ▾"), report = new ActionButton("Отчёт  ▾");
        readonly ComboBox service = Combo("Сервис");
        readonly ComboBox scope = Combo("Список серверов", "Список сервиса", "Все встроенные и мои", "Избранное", "Поиск + Smart DNS", "Поиск + DNSCrypt", "Поиск + оба каталога");
        readonly ComboBox filter = Combo("Фильтр результата", "Все результаты", "HTTPS 2xx", "Только DNS", "Ошибка DoH", "Избранное");
        readonly ResultGrid table = new ResultGrid();
        readonly System.Windows.Forms.Timer pulse = new System.Windows.Forms.Timer { Interval = 120 };
        readonly List<ServiceItem> _services = new List<ServiceItem>();
        readonly Dictionary<string, List<string>> _targetLists = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> favorites = new HashSet<string>(StringComparer.Ordinal);
        List<Entry> entries = new List<Entry>(), visible = new List<Entry>();
        bool ready, advanced, busy, stopped, warning, locking, loading, pinned;
        const int BothCatalogs = 5;
        bool fetching;
        string sources = "";
        string status = "", systemDns = "определяется…", systemAnswer = "";
        Scan scan;
        CancellationTokenSource cancel;
        Entry Selected
        {
            get
            {
                int i = table.CurrentCell == null ? -1 : table.CurrentCell.RowIndex;
                return i >= 0 && i < visible.Count ? visible[i] : null;
            }
        }
        Entry Best
        {
            get
            {
                return scan == null ? null : scan.Best;
            }
        }
        ServiceItem Target
        {
            get
            {
                return (ServiceItem)service.SelectedItem;
            }
        }
        List<string> Hosts
        {
            get
            {
                List<string> value;
                if (!_targetLists.TryGetValue(Target.Host, out value))
                    _targetLists[Target.Host] = value = AppConfig.HostsFor(Target.Host).Where(Wire.Endpoint).Distinct().ToList();
                return value;
            }
        }

        public MainForm()
        {
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "DoH Configurator 2.0 RC4 · Slayer NSK";
            Font = BodyFont;
            BackColor = Bg;
            ForeColor = UiTheme.Text;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            Controls.AddRange(new Control[] { simple, expert, service, scope, check, filter, tools, report, table, details, star, manual, restore, choose, showAll });
            for (int i = 0; i < Controls.Count; i++)
                Controls[i].TabIndex = i;
            var state = AppState.Load();
            LoadServices(state);
            LoadStoredLists(state);
            foreach (var s in (state.Favorites ?? "").Split('\n').Where(Wire.Endpoint))
                favorites.Add(new Uri(s).AbsoluteUri);
            service.Items.AddRange(_services.ToArray());
            service.SelectedIndex = 0;
            if (Wire.Endpoint(state.RelayDoh) && !Hosts.Contains(state.RelayDoh))
                Hosts.Add(state.RelayDoh);
            simple.Click += (s, e) => ChangeMode(false);
            expert.Click += (s, e) => ChangeMode(true);
            showAll.Click += (s, e) =>
            {
                if (!busy && filter.SelectedIndex != 0)
                    filter.SelectedIndex = 0;
                ChangeMode(true);
            };
            service.SelectedIndexChanged += (s, e) => { if (!loading && !busy && Target != null) ResetRows(); };
            scope.SelectedIndexChanged += (s, e) => { if (!loading && !busy) ResetRows(); };
            filter.SelectedIndexChanged += (s, e) => { if (!loading && !busy) ShowRows(Selected); };
            check.Click += async (s, e) => { if (busy) Stop(); else await Run(); };
            manual.Click += async (s, e) => await Configure("manual", advanced ? Selected : Best);
            restore.Click += async (s, e) => await Configure("reset", null);
            choose.Click += async (s, e) => await Configure("apply", advanced ? Selected : Best);
            tools.Click += (s, e) => Manage();
            report.Click += (s, e) => Reports();
            star.Click += (s, e) => ToggleFavorite();
            details.Click += (s, e) => Details();
            table.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Details(); };
            table.CellValueNeeded += Cell;
            table.CellFormatting += Tone;
            table.CurrentCellChanged += (s, e) =>
            {
                if (!ready || loading || !advanced)
                    return;
                if (table.Focused || table.ContainsFocus)
                    pinned = Selected != null;
                RefreshActions();
            };
            table.CellClick += (s, e) => { if (e.RowIndex >= 0) pinned = true; };
            table.KeyDown += (s, e) => { if (Selected != null) pinned = true; };
            pulse.Tick += (s, e) => Drain();
            ChangeMode(false);
            ready = true;
            ScaleScreen(dpi);
            ClientSize = new Size(Px(900), Px(574));
            ResetRows();
            ResumeLayout(false);
        }
        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            var work = Screen.FromControl(this).WorkingArea;
            ClientSize = new Size(Math.Max(Px(748), Math.Min(Px(900), work.Width - 50)),
                Math.Max(Px(460), Math.Min(Px(574), work.Height - 80)));
            CenterToScreen();
            Arrange();
            check.Focus();
            systemDns = await Task.Run(ReadSystemDns);
            if (!IsDisposed)
                RefreshFooter();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (locking && e.CloseReason == CloseReason.UserClosing)
                e.Cancel = true;
            if (!e.Cancel)
            {
                pulse.Stop();
                if (cancel != null)
                    cancel.Cancel();
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                pulse.Dispose();
                if (cancel != null)
                    cancel.Cancel();
            }
            base.Dispose(disposing);
        }
        void SetStatus(string message, bool warn = false)
        {
            status = message;
            warning = warn;
            AccessibleDescription = message;
            RefreshFooter();
        }
        string Guidance()
        {
            if (!string.IsNullOrEmpty(status))
                return status;
            if (!busy && scan != null && scan.Successes > 0)
            {
                if (advanced && Selected == null)
                    return "Выбери другой фильтр для просмотра результатов.";
                if (advanced && !Selected.Good)
                    return "HTTPS не подтверждён. Выбери строку «HTTPS 2xx» или задай адрес вручную.";
                return sources.Length > 0 ? sources : "Выбери «Применить», чтобы настроить Windows или браузер.";
            }
            if (!advanced && scan == null)
                return "Во время проверки DNS-серверы увидят твой IP и домен сервиса. Настройки останутся прежними.";
            return "DNS Windows   ·   " + systemDns;
        }
        void RefreshActions()
        {
            var current = advanced ? Selected : Best;
            bool canApply = !busy && current != null && current.Good;
            service.Enabled = scope.Enabled = filter.Enabled = tools.Enabled = manual.Enabled = restore.Enabled = !busy;
            star.Enabled = !busy && current != null;
            star.Text = current != null && favorites.Contains(current.Url) ? "★ В избранном" : "☆ В избранное";
            report.Enabled = scan != null && !busy && scan.Count > 0;
            details.Enabled = current != null;
            choose.Visible = advanced || canApply;
            choose.Enabled = canApply;
            choose.Tone = canApply ? 1 : 0;
            check.Tone = canApply ? 0 : 1;
            bool stopping = busy && cancel != null && cancel.IsCancellationRequested;
            check.Text = stopping ? "Останавливаю…" : busy ? "Остановить" : !advanced ? "Проверить все DNS" :
                scan != null ? "Повторить тест" : "Проверить DNS";
            manual.Text = advanced ? "Вручную…" : "Задать вручную…";
            restore.Text = advanced ? "Восстановить…" : "Восстановить DNS…";
            showAll.Text = scan == null ? "Список серверов  →" : "Все результаты  →";
            check.Enabled = !stopping && (busy || !advanced || entries.Count > 0 || scope.SelectedIndex >= 3);
            if (!busy && scan != null && scan.Successes > 0)
                RefreshFooter();
        }
        IEnumerable<string> Source(int index)
        {
            if (index == 0)
                return Hosts;
            if (index == 2)
                return favorites;
            return Hosts.Concat(favorites).Concat(DohBypassCheck.LoadSearchUrls());
        }
        void ResetRows()
        {
            scan = null;
            sources = "";
            stopped = false;
            pinned = false;
            systemAnswer = "";
            entries = new Scan(Source(scope.SelectedIndex)).Entries;
            loading = true;
            filter.SelectedIndex = 0;
            loading = false;
            ShowRows(null);
            SetStatus(entries.Count == 0 && advanced ? "Список пуст. Добавь сервер через «Управление» или выбери другой список." : "");
        }
        void ShowRows(Entry keep)
        {
            loading = true;
            bool unfiltered = filter.SelectedIndex <= 0;
            visible = unfiltered ? entries : entries.Where(x => x.Matches((ViewKind)filter.SelectedIndex, favorites)).ToList();
            int i = keep == null ? -1 : visible.IndexOf(keep);
            table.EmptyMessage = busy ? "Загружаю список…" : unfiltered ? "Список пуст. Выбери другой источник или добавь сервер." : "Нет серверов с таким результатом. Измени фильтр.";
            if (table.RowCount != visible.Count)
                table.RowCount = visible.Count;
            if (visible.Count > 0)
            {
                int target = Math.Max(0, i);
                if (table.CurrentCell == null || table.CurrentCell.RowIndex != target)
                    table.CurrentCell = table[0, target];
                if (i < 0 && table.IsHandleCreated && table.Visible)
                    table.FirstDisplayedScrollingRowIndex = 0;
            }
            table.Invalidate();
            loading = false;
            RefreshActions();
            RefreshSummary();
        }
        void Cell(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= visible.Count)
                return;
            var row = visible[e.RowIndex];
            var r = row.Result;
            switch (e.ColumnIndex)
            {
                case 0:
                    e.Value = (favorites.Contains(row.Url) ? "★  " : "") + row.Host;
                    break;
                case 1:
                    e.Value = row.Status;
                    break;
                case 2:
                    e.Value = r != null && r.DohMs > 0 ? r.DohMs.ToString() : "—";
                    break;
                case 3:
                    e.Value = r != null && r.ElapsedMs > 0 ? r.ElapsedMs.ToString() : "—";
                    break;
                case 4:
                    e.Value = r == null ? "—" : !string.IsNullOrEmpty(r.HttpStatus) ? r.HttpStatus.Replace("HTTP/1.1 ", "") : r.Layer4 ?? r.Detail;
                    break;
            }
        }
        void Tone(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.ColumnIndex != 1 || e.RowIndex < 0 || e.RowIndex >= visible.Count)
                return;
            var item = visible[e.RowIndex];
            var fg = item.Good ? Accent : item.Result == null ? Muted : item.Result.DnsOk ? Warn : Danger;
            e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = fg;
        }
        void Drain()
        {
            if (scan != null && scan.Drain(i =>
            {
                if (advanced && i < table.RowCount && table.Rows.GetRowState(i).HasFlag(DataGridViewElementStates.Displayed))
                    table.InvalidateRow(i);
            }))
                RefreshSummary();
        }
        void Stop()
        {
            if (cancel == null)
                return;
            cancel.Cancel();
            RefreshActions();
            SetStatus("Останавливаю проверку…");
        }
        async Task Run(Func<string, CancellationToken, Task<BypassCheckResult>> probe = null,
            Func<bool, CancellationToken, Task<Catalog.Result>> load = null)
        {
            bool simulation = probe != null;
            int source = advanced ? scope.SelectedIndex : BothCatalogs;
            if (load == null)
                load = Catalog.Load;
            var selectedUrl = advanced && pinned ? Selected?.Url : null;
            if (advanced && source >= 3 && MessageBox.Show(this, "Каталоги загружаются из интернета. При проверке серверы увидят IP и домен " + Target.Host + ". Продолжить?",
                "Внешние DNS", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            string domain = Target.Host;
            busy = true;
            stopped = false;
            cancel = new CancellationTokenSource();
            var token = cancel.Token;
            var notes = new List<string>();
            try
            {
                loading = true;
                scope.SelectedIndex = source;
                filter.SelectedIndex = 0;
                loading = false;
                sources = systemAnswer = "";
                var feeds = new List<Task<Catalog.Result>>();
                if (source == 3 || source == BothCatalogs)
                    feeds.Add(Task.Run(() => load(true, token), token));
                if (source >= 4)
                    feeds.Add(Task.Run(() => load(false, token), token));
                fetching = feeds.Count > 0;
                scan = new Scan(Source(source));
                entries = scan.Entries;
                var system = simulation ? Task.FromResult("тест") : LookupSystemAnswer(domain, token);
                if (probe == null)
                    probe = (url, t) => DohBypassCheck.CheckAsync(url, domain, "", 8000, t);
                var local = scan.Start(6, probe, token);
                var previous = selectedUrl == null ? null : entries.Find(x => x.Url == selectedUrl);
                pinned = previous != null;
                ShowRows(previous);
                SetStatus(fetching ? "Обновляю каталоги и проверяю сохранённые серверы…" : "Проверяю " + domain + "   ·   " + entries.Count + " серверов");
                pulse.Start();
                if (fetching)
                {
                    int added = 0;
                    try
                    {
                        var results = await Task.WhenAll(feeds);
                        token.ThrowIfCancellationRequested();
                        fetching = false;
                        int initial = entries.Count;
                        added = scan.Append(results.SelectMany(r => r.Urls));
                        for (int i = initial; i < entries.Count; i++)
                            entries[i].State = Phase.Waiting;
                        sources = string.Join("   ·   ", results.Select(r => r.Label)) + "   ·   Новых адресов " + added;
                        foreach (var result in results.Where(r => r.Failed))
                            notes.Add(result.Label);
                        var current = Selected;
                        if (previous == null && selectedUrl != null && !pinned)
                        {
                            current = entries.Find(x => x.Url == selectedUrl);
                            pinned = current != null;
                        }
                        if (added > 0)
                            ShowRows(current);
                        else
                            RefreshSummary();
                        SetStatus(sources, notes.Count > 0);
                    }
                    finally
                    {
                        // Join local workers even when a catalog request is cancelled.
                        await local;
                    }
                    token.ThrowIfCancellationRequested();
                    if (added > 0)
                        await scan.Start(6, probe, token);
                }
                else
                    await local;
                systemAnswer = await system;
            }
            catch (OperationCanceledException) { stopped = true; }
            catch (Exception ex) { notes.Add(ex.Message); stopped = true; }
            finally
            {
                busy = fetching = false;
                stopped |= token.IsCancellationRequested;
                cancel.Dispose();
                cancel = null;
                if (!IsDisposed)
                {
                    pulse.Stop();
                    var keep = Selected;
                    if (scan != null)
                    {
                        scan.Finish();
                        entries = scan.Sorted();
                        if (!simulation && !stopped && source != 0)
                        {
                            int old = Hosts.Count;
                            foreach (var item in entries.Where(x => x.Good))
                                if (!Hosts.Contains(item.Url))
                                    Hosts.Add(item.Url);
                            if (old != Hosts.Count)
                            {
                                try
                                {
                                    SaveLists();
                                }
                                catch (Exception) { notes.Add("Не удалось сохранить список"); sources = ""; }
                            }
                        }
                    }
                    else
                        entries = new Scan(Source(source)).Entries;
                    ShowRows(pinned && keep != null ? keep : Best);
                    string msg = stopped ? "Проверка остановлена" : scan != null && scan.Successes > 0 ?
                        "" : "Нет ответа HTTPS 2xx. Проверь результаты или задай DNS вручную.";
                    if (notes.Count > 0)
                        msg = (sources.Length > 0 && !stopped ? sources : string.Join(" · ", notes)) + (msg.Length == 0 ? "" : "   ·   " + msg);
                    SetStatus(msg, notes.Count > 0);
                }
            }
        }
    }
}
