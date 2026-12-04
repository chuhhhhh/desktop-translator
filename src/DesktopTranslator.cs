using System;
using System.Drawing;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TranslatorWindow());
    }
}

internal sealed class TranslatorWindow : Form
{
    private static readonly Color Ink = Color.FromArgb(27, 40, 57);
    private static readonly Color Muted = Color.FromArgb(80, 98, 119);
    private static readonly Color Accent = Color.FromArgb(29, 79, 183);
    private static readonly Color Background = Color.FromArgb(242, 246, 251);
    private static readonly Color Border = Color.FromArgb(208, 219, 233);
    private const string ReadyMessage = "百度翻译直连";
    private const string SetupMessage = "首次使用请点击「百度设置」";

    private readonly ComboBox direction = new ComboBox();
    private readonly TextBox source = new TextBox();
    private readonly TextBox result = new TextBox();
    private readonly Button translate = new Button();
    private readonly Button copy = new Button();
    private readonly Button settings = new Button();
    private readonly Label status = new Label();
    private BaiduCredentials credentials;
    private bool translating;

    internal TranslatorWindow()
    {
        SuspendLayout();
        Text = "桌面翻译";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(548, 420);
        MinimumSize = new Size(420, 370);
        Font = new Font("Microsoft YaHei UI", 10F);
        ForeColor = Ink;
        BackColor = Background;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 16, 18, 7),
            ColumnCount = 1,
            RowCount = 4
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
        Controls.Add(layout);

        direction.Name = "Direction";
        direction.AccessibleName = "翻译方向";
        direction.DropDownStyle = ComboBoxStyle.DropDownList;
        direction.Items.AddRange(new object[] { "自动中英互译", "译成简体中文", "译成英语" });
        direction.SelectedIndex = 0;
        direction.Width = 158;
        direction.Margin = Padding.Empty;
        direction.Anchor = AnchorStyles.Right;
        direction.SelectedIndexChanged += delegate { ResetResult(); };

        ConfigureButton(translate, "翻译", true, 106, 36);
        translate.Name = "TranslateButton";
        translate.Click += async delegate { await TranslateAsync(); };
        translate.Enabled = false;

        ConfigureButton(copy, "复制译文", false, 96, 30);
        copy.Name = "CopyButton";
        copy.Click += delegate { CopyResult(); };
        copy.Enabled = false;

        ConfigureButton(settings, "百度设置", false, 96, 30);
        settings.Name = "SettingsButton";
        settings.Click += delegate { EditCredentials(); };

        source.Name = "SourceText";
        source.TextChanged += delegate { ResetResult(); };
        result.Name = "ResultText";

        layout.Controls.Add(MakeEditor(source, "原文", direction, false), 0, 0);

        var action = MakeRow();
        var shortcut = MakeLabel("Enter 翻译   ·   Shift+Enter 换行");
        shortcut.ForeColor = Muted;
        action.Padding = new Padding(2, 0, 0, 0);
        action.Controls.Add(shortcut, 0, 0);
        action.Controls.Add(translate, 1, 0);
        layout.Controls.Add(action, 0, 1);

        layout.Controls.Add(MakeEditor(result, "译文", copy, true), 0, 2);

        status.Name = "StatusText";
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Font = new Font(Font.FontFamily, 9F);
        status.ForeColor = Muted;
        status.Margin = new Padding(0, 0, 8, 0);
        credentials = BaiduCredentials.Load();
        status.Text = credentials == null ? SetupMessage : ReadyMessage;
        var footer = MakeRow();
        footer.Padding = new Padding(2, 0, 0, 0);
        footer.Controls.Add(status, 0, 0);
        footer.Controls.Add(settings, 1, 0);
        layout.Controls.Add(footer, 0, 3);

        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Shown += delegate { source.Focus(); };
        ResumeLayout();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.Enter) || (keyData == Keys.Enter && source.Focused))
        {
            translate.PerformClick();
            return true;
        }

        return base.ProcessCmdKey(ref message, keyData);
    }

    private static TableLayoutPanel MakeRow()
    {
        var row = new TableLayoutPanel();
        row.Dock = DockStyle.Fill;
        row.Margin = Padding.Empty;
        row.ColumnCount = 2;
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.RowCount = 1;
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        return row;
    }

    private Label MakeLabel(string text, bool heading = false)
    {
        return new Label
        {
            Text = text,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Font = new Font(Font.FontFamily, heading ? 11F : 9F,
                heading ? FontStyle.Bold : FontStyle.Regular)
        };
    }

    private TableLayoutPanel MakeEditor(TextBox box, string label, Control action, bool readOnly)
    {
        var card = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(14, 5, 14, 11),
            BackColor = Color.White,
            RowCount = 2,
            ColumnCount = 1
        };
        card.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        card.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.Paint += delegate(object sender, PaintEventArgs e)
        {
            ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, Border, ButtonBorderStyle.Solid);
        };

        var header = MakeRow();
        header.Controls.Add(MakeLabel(label, true), 0, 0);
        header.Controls.Add(action, 1, 0);
        card.Controls.Add(header, 0, 0);

        box.AccessibleName = label;
        box.Multiline = true;
        box.AcceptsReturn = !readOnly;
        box.ReadOnly = readOnly;
        box.Dock = DockStyle.Fill;
        box.Margin = new Padding(0, 4, 0, 0);
        box.Font = new Font(Font.FontFamily, 11F);
        box.ScrollBars = ScrollBars.Vertical;
        box.BorderStyle = BorderStyle.None;
        box.BackColor = Color.White;
        box.ForeColor = Ink;
        card.Controls.Add(box, 0, 1);
        return card;
    }

    private static void ConfigureButton(Button button, string label, bool primary, int width, int height)
    {
        button.Text = label;
        button.Size = new Size(width, height);
        button.Margin = Padding.Empty;
        button.Anchor = AnchorStyles.Right;
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.ForeColor = primary ? Color.White : Ink;
        button.FlatAppearance.MouseOverBackColor = primary
            ? Color.FromArgb(23, 67, 160) : Color.FromArgb(239, 245, 252);
        button.FlatAppearance.MouseDownBackColor = primary
            ? Color.FromArgb(19, 55, 132) : Color.FromArgb(227, 237, 250);

        EventHandler updateColors = delegate
        {
            var active = primary && button.Enabled;
            button.FlatAppearance.BorderColor = active ? Accent : Border;
            button.BackColor = active ? Accent : Color.White;
        };
        button.EnabledChanged += updateColors;
        updateColors(button, EventArgs.Empty);
    }

    private void ResetResult()
    {
        result.Clear();
        copy.Enabled = false;
        translate.Enabled = !translating && !String.IsNullOrWhiteSpace(source.Text);
        status.Text = credentials == null ? SetupMessage : ReadyMessage;
    }

    private void EditCredentials()
    {
        using (var dialog = new BaiduSettingsDialog(credentials))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            credentials = dialog.Credentials;
            ResetResult();
            status.Text = "百度翻译已验证";
            source.Focus();
        }
    }

    private async Task TranslateAsync()
    {
        var input = source.Text.Trim();
        if (translating || input.Length == 0)
            return;

        if (input.Length > TranslationService.InputLimit)
        {
            status.Text = "每次最多 750 个字符，请分段翻译。";
            source.Focus();
            return;
        }

        if (credentials == null)
        {
            EditCredentials();
            return;
        }

        var target = TranslationService.ChooseTarget(input, direction.SelectedIndex);
        translating = true;
        source.ReadOnly = true;
        direction.Enabled = false;
        translate.Enabled = false;
        copy.Enabled = false;
        settings.Enabled = false;
        status.Text = "正在翻译…";

        try
        {
            result.Text = await TranslationService.TranslateAsync(input, target, credentials);
            status.Text = target == "en" ? "已译成英语" : "已译成简体中文";
        }
        catch (TranslationException error)
        {
            status.Text = error.Message;
        }
        finally
        {
            translating = false;
            source.ReadOnly = false;
            direction.Enabled = true;
            translate.Enabled = true;
            copy.Enabled = result.TextLength > 0;
            settings.Enabled = true;
        }
    }

    private void CopyResult()
    {
        if (result.TextLength == 0)
            return;

        try
        {
            Clipboard.SetText(result.Text);
            status.Text = "已复制译文";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            status.Text = "剪贴板暂时被占用，请再试一次。";
        }
    }
}
