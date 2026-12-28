using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static DoHConfigurator.UiTheme;

namespace DoHConfigurator
{
    internal sealed class Destination : Form
    {
        readonly RadioButton windows = new RadioButton(), browser = new RadioButton();
        readonly CheckedListBox list = new CheckedListBox();
        readonly List<DetectedBrowser> browsers;
        public bool Windows
        {
            get
            {
                return windows.Checked;
            }
        }
        public List<DetectedBrowser> Selection
        {
            get
            {
                return Windows ? new List<DetectedBrowser>() : list.CheckedIndices.Cast<int>().Select(i => browsers[i]).ToList();
            }
        }
        public Destination(List<DetectedBrowser> found, string action, Entry current)
        {
            SuspendLayout();
            Font = BodyFont;
            BackColor = Surface;
            ForeColor = UiTheme.Text;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Text = action == "reset" ? "Восстановление DNS" : action == "manual" ? "Ручная настройка" : "Применение DNS";
            ClientSize = new Size(510, 398);
            Controls.Add(new Label { Text = action == "reset" ? "Что восстановить?" : "Где настроить DNS?", Font = UiTheme.Name, AutoSize = true, Location = new Point(22, 20) });
            Controls.Add(new Label
            {
                Text = action == "reset" ? "Будут возвращены настройки из резервной копии." : action == "manual" ?
                "На следующем шаге укажи адрес сервера." : "Сервер   ·   " + current.Host,
                AutoEllipsis = true,
                ForeColor = Muted,
                Location = new Point(24, 57),
                Size = new Size(465, 26)
            });
            windows.Text = "Windows 11   ·   системный DNS IPv4";
            windows.SetBounds(24, 94, 460, 30);
            browser.Text = "Только выбранные браузеры";
            browser.SetBounds(24, 133, 460, 30);
            browsers = found.Where(b => b.SupportsPolicy).ToList();
            list.SetBounds(46, 170, 440, 87);
            list.CheckOnClick = true;
            list.IntegralHeight = false;
            list.ForeColor = UiTheme.Text;
            list.BackColor = Bg;
            list.BorderStyle = BorderStyle.None;
            foreach (var b in browsers)
                list.Items.Add(b.DisplayName);
            if (list.Items.Count == 0)
            {
                browser.Enabled = false;
                list.Items.Add("Поддерживаемые браузеры не найдены");
            }
            windows.Enabled = Environment.OSVersion.Version.Build >= 22000;
            list.Enabled = false;
            browser.CheckedChanged += (s, e) => list.Enabled = browser.Checked;
            Controls.AddRange(new Control[] { windows, browser, list });
            if (!windows.Enabled && browser.Enabled)
                browser.Checked = true;
            var info = new Label
            {
                Location = new Point(24, 270),
                Size = new Size(462, 58),
                ForeColor = Muted,
                Text = !windows.Enabled ? "Системный режим доступен в Windows 11. Для браузера выбери его в списке." : action == "reset" ? "Выбери тот же режим, в котором менял DNS." : "Старые настройки сохранятся для восстановления. Windows и браузеры настраиваются отдельно."
            };
            Controls.Add(info);
            var back = MakeSecondaryButton("Отмена", 124);
            back.Location = new Point(176, 337);
            back.DialogResult = DialogResult.Cancel;
            var next = MakePrimaryButton("Продолжить", 176);
            next.Location = new Point(310, 337);
            next.Enabled = false;
            windows.CheckedChanged += (s, e) => next.Enabled = windows.Checked || browser.Checked && list.CheckedItems.Count > 0;
            browser.CheckedChanged += (s, e) => next.Enabled = windows.Checked || browser.Checked && list.CheckedItems.Count > 0;
            list.ItemCheck += (s, e) => next.Enabled = browser.Checked && (list.CheckedItems.Count + (e.NewValue == CheckState.Checked ? 1 : -1) > 0);
            next.DialogResult = DialogResult.OK;
            CancelButton = back;
            AcceptButton = next;
            Controls.AddRange(new Control[] { back, next });
            ResumeLayout(true);
        }
    }
    internal static class Popups
    {
        public static string Input(IWin32Window owner, string title, string hint, string initial = "")
        {
            using (var f = new Form
            {
                Text = title,
                ClientSize = new Size(510, 174),
                BackColor = Surface,
                ForeColor = Text,
                Font = BodyFont,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                AutoScaleMode = AutoScaleMode.Dpi,
                AutoScaleDimensions = new SizeF(96, 96)
            })
            {
                var input = new TextBox { Text = initial, Location = new Point(22, 57), Width = 466, MaxLength = 2048 };
                StyleTextBox(input);
                var ok = MakePrimaryButton("Добавить", 145);
                ok.Location = new Point(343, 111);
                ok.DialogResult = DialogResult.OK;
                var back = MakeSecondaryButton("Отмена", 128);
                back.Location = new Point(205, 111);
                back.DialogResult = DialogResult.Cancel;
                f.Controls.AddRange(new Control[] { new Label { Text = hint, Location = new Point(22, 18), Size = new Size(466, 35) }, input, back, ok });
                f.CancelButton = back;
                f.AcceptButton = ok;
                return f.ShowDialog(owner) == DialogResult.OK ? input.Text.Trim() : null;
            }
        }
    }
}
