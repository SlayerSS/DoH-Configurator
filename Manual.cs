using System;
using System.Drawing;
using System.Windows.Forms;

namespace DoHConfigurator
{
    internal sealed class Manual : Form
    {
        readonly TextBox url = new TextBox();
        readonly TextBox ip = new TextBox();
        public string Endpoint
        {
            get; private set;
        }
        public string IPv4
        {
            get; private set;
        }

        public Manual(string address, bool windows)
        {
            Text = "Ручная настройка · " + (windows ? "Windows 11 IPv4" : "Политики браузеров");
            Font = UiTheme.BodyFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            BackColor = UiTheme.Surface;
            ForeColor = UiTheme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(550, windows ? 320 : 250);
            Controls.Add(new Label { Text = "Полный URL DoH (HTTPS)", Location = new Point(20, 16), AutoSize = true });
            url.SetBounds(20, 42, 510, 28);
            UiTheme.StyleTextBox(url);
            url.Text = address;
            Controls.Add(url);
            if (windows)
            {
                Controls.Add(new Label { Text = "IPv4 сервера · оставь пустым для определения по имени", Location = new Point(20, 86), AutoSize = true });
                ip.SetBounds(20, 112, 510, 28);
                UiTheme.StyleTextBox(ip);
                Controls.Add(ip);
            }
            int top = windows ? 160 : 90;
            Controls.Add(new Label { Text = "Доступность не проверяется. Если сервер не отвечает, домены могут перестать открываться. Автоотката из-за недоступности не будет. Для возврата нажми «Восстановить» в том же режиме.", Location = new Point(20, top), Size = new Size(510, 90), ForeColor = UiTheme.Warn });
            var cancel = UiTheme.MakeSecondaryButton("Отмена", 116);
            cancel.Location = new Point(178, top + 100);
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            Controls.Add(cancel);
            var save = UiTheme.MakePrimaryButton("Применить без проверки", 226);
            save.Location = new Point(304, top + 100);
            save.Click += (sender, args) =>
            {
                Endpoint = url.Text.Trim();
                IPv4 = ip.Text.Trim();
                if (!Wire.Endpoint(Endpoint) || !Wire.ManualIp(Endpoint, IPv4))
                {
                    MessageBox.Show(this, "Нужен HTTPS URL и, если указан, корректный IPv4 сервера. IP в URL и поле IPv4 должны совпадать.");
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            Controls.Add(save);
        }
    }
}
