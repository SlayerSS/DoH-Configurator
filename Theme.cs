using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DoHConfigurator
{
    internal static class UiTheme
    {
        private static bool IsDark()
        {
            try
            {
                return !SystemInformation.HighContrast && Convert.ToInt32(Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 0;
            }
            catch { return false; }
        }
        internal static Color Hex(int n)
        {
            return Color.FromArgb(255, (n >> 16) & 255, (n >> 8) & 255, n & 255);
        }
        public static readonly bool Dark = IsDark();
        public static readonly Color Bg = Hex(Dark ? 0x101820 : 0xF2F6F9);
        public static readonly Color Surface = Hex(Dark ? 0x192634 : 0xFFFFFF);
        public static readonly Color Text = Hex(Dark ? 0xEDF5FB : 0x152637);
        public static readonly Color Muted = Hex(Dark ? 0xABBDCF : 0x53697E);
        public static readonly Color Border = Hex(Dark ? 0x374859 : 0xDBE4EC);
        public static readonly Color Tint = Hex(Dark ? 0x133A3C : 0xE0F5F0);
        public static readonly Color Accent = Hex(Dark ? 0x59E2C8 : 0x066E61);
        public static readonly Color Primary = Hex(0x00796B);
        public static readonly Color Danger = Hex(Dark ? 0xFF9696 : 0xB63240);
        public static readonly Color Warn = Hex(Dark ? 0xFFCD82 : 0x925300);
        public static readonly Color Navy = Hex(0x122335);
        public static readonly Font BodyFont = new Font("Segoe UI", 10f);
        public static readonly Font Strong = new Font("Segoe UI", 10f, FontStyle.Bold);
        public static readonly Font Small = new Font("Segoe UI", 9f);
        public static readonly Font Title = new Font("Segoe UI", 18f, FontStyle.Bold);
        public static readonly Font Name = new Font("Segoe UI", 13f, FontStyle.Bold);

        public static Button MakePrimaryButton(string text, int width = 150)
        {
            return new ActionButton(text, 1) { Width = width };
        }
        public static Button MakeSecondaryButton(string text, int width = 150)
        {
            return new ActionButton(text, 0) { Width = width };
        }
        public static void StyleTextBox(TextBox box)
        {
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Surface;
            box.ForeColor = Text;
            box.Font = BodyFont;
        }
        internal static ComboBox Combo(string name, params string[] items)
        {
            var c = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = name,
                FlatStyle = FlatStyle.Flat,
                Font = BodyFont,
                ForeColor = Text,
                BackColor = Surface,
                IntegralHeight = true
            };
            c.Items.AddRange(items);
            if (items.Length > 0)
                c.SelectedIndex = 0;
            return c;
        }
        public static void Card(Graphics g, Rectangle r, Color bg, Color border, int rad)
        {
            if (r.Width < 2 * rad || r.Height < 2 * rad)
                return;
            int d = rad * 2;
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(bg))
            using (var pen = new Pen(border))
            {
                path.AddArc(r.X, r.Y, d, d, 180, 90);
                path.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
                path.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
        }
        public static void Print(Graphics g, string s, Font font, Color color, Rectangle rect, bool center = false)
        {
            if (rect.Width < 1 || rect.Height < 1)
                return;
            TextRenderer.DrawText(g, s ?? "", font, rect, color, TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
        }
    }

    internal sealed class ActionButton : Button
    {
        // 0 outlined, 1 primary, 2 header tab, 3 selected tab, 4 quiet.
        int tone;
        bool hover, down;
        internal bool OnCard;
        public int Tone
        {
            get
            {
                return tone;
            }
            set
            {
                if (tone != value)
                {
                    tone = value;
                    Invalidate();
                }
            }
        }
        public ActionButton(string text, int style = 0)
        {
            tone = style;
            Text = text;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = UiTheme.BodyFont;
            Cursor = Cursors.Hand;
            Height = 40;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = down = false;
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            down = true;
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            down = false;
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool tab = tone == 2 || tone == 3;
            Color bg = tab ? UiTheme.Navy : OnCard ? UiTheme.Surface : Parent.BackColor;
            Color fill = tone == 1 ? UiTheme.Primary : tone == 3 ? UiTheme.Hex(0x28455D) : tone == 0 ? UiTheme.Surface : bg;
            Color ink = tone == 2 ? UiTheme.Hex(0xBDD0DC) : tone == 1 || tone == 3 ? Color.White : tone == 4 ? UiTheme.Accent : UiTheme.Text;
            if (!Enabled)
            {
                fill = UiTheme.Bg;
                ink = UiTheme.Muted;
            }
            else if (down || hover)
            {
                fill = tone == 1 ? UiTheme.Hex(down ? 0x045448 : 0x066457) : tab ? UiTheme.Hex(0x28455D) : UiTheme.Tint;
            }
            g.Clear(bg);
            UiTheme.Card(g, ClientRectangle, fill, tone == 0 ? UiTheme.Border : fill, Math.Max(4, Height / 5));
            UiTheme.Print(g, Text, tone == 1 || tone == 3 ? UiTheme.Strong : Font, ink, Rectangle.Inflate(ClientRectangle, -4, 0), true);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4), ink, fill);
        }
    }

    internal sealed class ResultGrid : DataGridView
    {
        internal string EmptyMessage = "";
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (RowCount == 0 && ClientSize.Height > ColumnHeadersHeight)
                UiTheme.Print(e.Graphics, EmptyMessage, UiTheme.BodyFont, UiTheme.Muted,
                    new Rectangle(10, ColumnHeadersHeight, ClientSize.Width - 20, ClientSize.Height - ColumnHeadersHeight), true);
        }
        public ResultGrid()
        {
            DoubleBuffered = true;
            AccessibleName = "Серверы DNS";
            VirtualMode = true;
            ReadOnly = true;
            AllowUserToResizeRows = false;
            AllowUserToResizeColumns = false;
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            MultiSelect = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            RowHeadersVisible = false;
            BorderStyle = BorderStyle.None;
            BackgroundColor = UiTheme.Surface;
            GridColor = UiTheme.Border;
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            EnableHeadersVisualStyles = false;
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Font = UiTheme.BodyFont,
                BackColor = UiTheme.Surface,
                ForeColor = UiTheme.Text,
                SelectionBackColor = UiTheme.Tint,
                SelectionForeColor = UiTheme.Text,
                Padding = new Padding(6, 0, 0, 0)
            };
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Font = UiTheme.Small,
                ForeColor = UiTheme.Muted,
                BackColor = UiTheme.Bg,
                SelectionBackColor = UiTheme.Bg,
                SelectionForeColor = UiTheme.Muted,
                Padding = new Padding(6, 0, 0, 0)
            };
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            string[] titles = { "Сервер", "Результат", "DoH, мс", "Всего, мс", "Ответ сайта" };
            int[] weights = { 34, 21, 12, 13, 20 };
            for (int i = 0; i < titles.Length; i++)
                Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = titles[i],
                    FillWeight = weights[i],
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
        }
    }
}
