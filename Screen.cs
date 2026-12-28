using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static DoHConfigurator.UiTheme;

namespace DoHConfigurator
{
    internal sealed partial class MainForm
    {
        int dpi = 96;
        int Px(int n)
        {
            return (int)Math.Round(n * dpi / 96d);
        }
        int W
        {
            get
            {
                return (int)(ClientSize.Width * 96d / dpi);
            }
        }
        int H
        {
            get
            {
                return (int)(ClientSize.Height * 96d / dpi);
            }
        }
        int Centre
        {
            get
            {
                return Math.Max(20, (W - 706) / 2);
            }
        }
        int TopY
        {
            get
            {
                return Math.Max(76, 88 + (H - 500) / 3);
            }
        }
        int CardY
        {
            get
            {
                return H < 500 ? TopY - 30 : TopY;
            }
        }
        Rectangle Box(int x, int y, int width, int height)
        {
            return new Rectangle(Px(x), Px(y), Px(width), Px(height));
        }
        void Place(Control c, int x, int y, int w, int h)
        {
            var r = Box(x, y, w, h);
            if (c is ComboBox)
            {
                r.Y += (r.Height - c.PreferredSize.Height) / 2;
                r.Height = c.PreferredSize.Height;
            }
            if (c.Bounds != r)
                c.Bounds = r;
        }
        void ScaleScreen(int newDpi = 96)
        {
            dpi = newDpi > 0 ? newDpi : 96;
            MinimumSize = SizeFromClientSize(new Size(Px(748), Px(460)));
            table.RowTemplate.Height = Px(36);
            table.ColumnHeadersHeight = Px(31);
            if (table.RowCount > 0)
                foreach (DataGridViewRow row in table.Rows)
                    row.Height = Px(36);
            Arrange();
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (var g = CreateGraphics())
                ScaleScreen((int)Math.Round(g.DpiX));
        }
        protected override void WndProc(ref Message m)
        {
            const int WM_DPICHANGED = 0x02E0;
            base.WndProc(ref m);
            if (ready && m.Msg == WM_DPICHANGED)
                ScaleScreen((int)(m.WParam.ToInt64() & 65535));
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (ready && WindowState != FormWindowState.Minimized)
                Arrange();
        }
        void Arrange()
        {
            if (!ready)
                return;
            int w = W, h = H, x = Centre, y = TopY, b = w - 2 * x;
            SuspendLayout();
            Place(simple, w - 324, 15, 120, 38);
            Place(expert, w - 200, 15, 174, 38);
            if (!advanced)
            {
                y = CardY;
                Place(service, x + 18, y + 95, b - 266, 42);
                Place(check, x + b - 226, y + 93, 210, 46);
                Place(choose, x + b - 196, y + 206, 176, 42);
                Place(manual, x, y + 317, 185, 38);
                Place(restore, x + b - 198, y + 317, 198, 38);
                Place(showAll, x + 196, y + 317, b - 407, 38);
            }
            else
            {
                Place(service, 24, 100, w - 543, 38);
                Place(scope, w - 501, 100, 265, 38);
                Place(check, w - 217, 99, 193, 40);
                Place(filter, 24, 161, 186, 34);
                Place(tools, 220, 161, 155, 34);
                Place(report, w - 156, 161, 132, 34);
                Place(table, 24, 208, w - 48, h - 326);
                Place(details, 24, h - 102, 126, 40);
                Place(star, 158, h - 102, 148, 40);
                Place(restore, 314, h - 102, 145, 40);
                Place(manual, w - 282, h - 102, 125, 40);
                Place(choose, w - 150, h - 102, 126, 40);
            }
            ResumeLayout(false);
            Invalidate();
        }
        void ChangeMode(bool full)
        {
            if (ready && advanced == full)
                return;
            advanced = full;
            check.OnCard = choose.OnCard = !full;
            simple.Tone = full ? 2 : 3;
            expert.Tone = full ? 3 : 2;
            SuspendLayout();
            var extras = new Control[] { scope, filter, tools, report, table, details, star };
            if (!full)
                foreach (Control c in extras)
                    c.Visible = false;
            if (full)
                showAll.Visible = false;
            Arrange();
            if (full)
                foreach (Control c in extras)
                    c.Visible = true;
            showAll.Visible = !full;
            if (full && !busy)
                ShowRows(Selected);
            RefreshActions();
            ResumeLayout(false);
        }
        void RefreshSummary()
        {
            if (advanced)
                Invalidate(Box(382, 153, W - 545, 51));
            else
                Invalidate(Box(Centre - 1, CardY + 164, W - Centre * 2 + 2, 142));
        }
        void RefreshFooter()
        {
            Invalidate(Box(0, H - 49, W, 50));
        }
        void LabelAt(Graphics g, string s, Font f, Color c, int x, int y, int w, int h, bool middle = false)
        {
            Print(g, s, f, c, Box(x, y, w, h), middle);
        }
        void Fill(Graphics g, Color c, int x, int y, int w, int h)
        {
            using (var brush = new SolidBrush(c))
                g.FillRectangle(brush, Box(x, y, w, h));
        }
        void Mark(Graphics g, int x, int y)
        {
            using (var p = new Pen(Hex(0x52DFC5), Px(3)))
            using (var brush = new SolidBrush(Hex(0x52DFC5)))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLines(p, new[] { new Point(Px(x + 4), Px(y + 24)), new Point(Px(x + 16), Px(y + 5)), new Point(Px(x + 29), Px(y + 24)) });
                g.FillEllipse(brush, Box(x, y + 20, 9, 9));
                g.FillEllipse(brush, Box(x + 11, y, 10, 10));
                g.FillEllipse(brush, Box(x + 25, y + 20, 9, 9));
                g.FillEllipse(brush, Box(x + 13, y + 20, 7, 7));
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!ready || W < 100 || H < 100)
                return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (e.ClipRectangle.Top < Px(68))
            {
                Fill(g, Navy, 0, 0, W + 2, 68);
                Mark(g, 26, 19);
                LabelAt(g, "DoH Configurator", UiTheme.Name, Color.White, 74, 9, 220, 29);
                LabelAt(g, "SLAYER NSK    /    2.0 RC4", Small, Hex(0xA8BFD0), 75, 36, 255, 21);
            }
            if (advanced)
            {
                LabelAt(g, "Сервис", Small, Muted, 24, 76, W - 544, 24);
                LabelAt(g, "Какие серверы проверить", Small, Muted, W - 501, 76, 266, 24);
                Fill(g, Border, 24, 149, W - 48, 1);
                LabelAt(g, Summary(), Small, Muted, 383, 161, W - 545, 34, true);
            }
            else if (e.ClipRectangle.Top < Px(H - 48))
                DrawSimple(g, e.ClipRectangle);
            if (e.ClipRectangle.Bottom >= Px(H - 48))
            {
                Fill(g, Border, 0, H - 48, W + 1, 1);
                Fill(g, Surface, 0, H - 47, W + 1, 49);
                int limit = W - 50;
                LabelAt(g, Guidance(), Small,
                    warning ? Warn : Muted, 25, H - 45, limit, 42);
            }
        }
        string Summary()
        {
            if (scan == null)
                return "Серверов  " + entries.Count;
            if (fetching)
                return "Проверено " + scan.Count + "   ·   Загрузка списков";
            return scan.Count + " из " + scan.Entries.Count + "   ·   Успешно " + scan.Successes;
        }
        void DrawSimple(Graphics g, Rectangle clip)
        {
            int x = Centre, y = CardY, b = W - 2 * x;
            if (clip.Top < Px(y + 160))
            {
                LabelAt(g, "Подбор DNS", Title, UiTheme.Text, x, TopY, b, 35);
                if (H >= 500)
                    LabelAt(g, "Выбери сервис. Программа проверит все источники и предложит самый быстрый DNS.", BodyFont, Muted, x, y + 39, b, 25);
                Card(g, Box(x, y + 76, b, 80), Surface, Border, Px(12));
                LabelAt(g, "Сервис", Small, Muted, x + 22, y + 82, b - 280, 18);
            }
            if (clip.Bottom < Px(y + 165) || clip.Top > Px(y + 301))
                return;
            Card(g, Box(x, y + 169, b, 130), Surface, Border, Px(12));
            var best = Best;
            var color = busy ? Accent : scan == null ? Muted : best != null ? Accent : Warn;
            using (var p = new Pen(Border, Px(4)))
                g.DrawEllipse(p, Box(x + 23, y + 205, 56, 56));
            double ratio = fetching || scan == null || scan.Entries.Count == 0 ? 0 : (double)scan.Count / scan.Entries.Count;
            if (ratio > 0)
                using (var p = new Pen(color, Px(4)))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawArc(p, Box(x + 23, y + 205, 56, 56), -90, (float)(ratio * 360));
                }
            if (!busy && best != null)
            {
                using (var pen = new Pen(color, Px(3)))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLines(pen, new[] { new Point(Px(x + 40), Px(y + 233)), new Point(Px(x + 48), Px(y + 241)), new Point(Px(x + 63), Px(y + 225)) });
                }
            }
            else
                LabelAt(g, fetching || scan == null ? "DNS" : Math.Round(ratio * 100) + "%", Strong, color, x + 23, y + 205, 56, 56, true);
            int width = b - (choose.Visible ? 314 : 132);
            string cap = busy ? "ИДЁТ ПРОВЕРКА" : scan == null ? "ПЕРЕД СТАРТОМ" : stopped ? "ОСТАНОВЛЕНО" : best == null ? "ИТОГ ПРОВЕРКИ" : "ЛУЧШИЙ РЕЗУЛЬТАТ";
            string title = busy ? (scan == null ? "Получаю данные…" : Summary()) : scan == null ? "Готово к проверке" : best == null ? "Нет подтверждённого ответа" : best.Host;
            string sub = fetching ? "Smart DNS и DNSCrypt загружаются параллельно." : busy ? "Остановка сохранит уже полученные результаты." : scan == null ?
                "Список сервиса, встроенные, избранное, Smart DNS и DNSCrypt." :
                best == null ? "Открой «Все результаты» для подробностей." :
                "HTTPS 2xx   ·   " + best.Result.ElapsedMs + " мс всего   ·   успешно " + scan.Successes + " из " + scan.Entries.Count;
            LabelAt(g, cap, Small, color, x + 104, y + 191, width, 19);
            LabelAt(g, title, UiTheme.Name, UiTheme.Text, x + 104, y + 215, width, 30);
            LabelAt(g, sub, Small, Muted, x + 104, y + 250, width, 24);
        }
    }
}
