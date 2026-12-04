using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class BaiduSettingsDialog : Form
{
    private const string ApplicationUrl = "https://fanyi-api.baidu.com/access/0";
    private const string SaveError = "验证通过，但 Windows 无法保存设置。";
    private readonly TextBox appId = new TextBox();
    private readonly TextBox secret = new TextBox();
    private readonly Label status = new Label();
    private readonly Button save = new Button();

    internal BaiduCredentials Credentials { get; private set; }

    internal BaiduSettingsDialog(BaiduCredentials existing)
    {
        SuspendLayout();
        Text = "百度设置";
        ClientSize = new Size(458, 246);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Microsoft YaHei UI", 10F);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 11, 16, 12),
            ColumnCount = 2,
            RowCount = 5
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 57));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        Controls.Add(grid);

        var help = new LinkLabel
        {
            Text = "开通百度通用文本翻译，获取 APP ID 和密钥\n验证时会向百度发送示例 Good morning.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };
        help.LinkArea = new LinkArea(0, "开通百度通用文本翻译".Length);
        help.LinkClicked += delegate
        {
            try
            {
                Process.Start(new ProcessStartInfo(ApplicationUrl) { UseShellExecute = true });
            }
            catch (Win32Exception)
            {
                status.Text = "浏览器未能打开，请访问 fanyi-api.baidu.com。";
            }
        };
        grid.Controls.Add(help, 0, 0);
        grid.SetColumnSpan(help, 2);

        AddField(grid, 1, "APP ID", appId);
        AddField(grid, 2, "密钥", secret);
        secret.UseSystemPasswordChar = true;
        if (existing != null)
        {
            appId.Text = existing.AppId;
            secret.Text = existing.Secret;
        }

        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Margin = Padding.Empty;
        grid.Controls.Add(status, 0, 3);
        grid.SetColumnSpan(status, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty
        };
        save.Text = "验证并保存";
        save.Size = new Size(105, 30);
        save.Click += async delegate { await ValidateAndSaveAsync(); };

        var cancel = new Button { Text = "取消", Size = new Size(74, 30), DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        grid.Controls.Add(buttons, 0, 4);
        grid.SetColumnSpan(buttons, 2);
        AcceptButton = save;
        CancelButton = cancel;

        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Shown += delegate { appId.Focus(); };
        ResumeLayout();
    }

    private static void AddField(TableLayoutPanel grid, int row, string label, TextBox field)
    {
        grid.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        }, 0, row);
        field.AccessibleName = label;
        field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        field.MaxLength = 256;
        grid.Controls.Add(field, 1, row);
    }

    private async Task ValidateAndSaveAsync()
    {
        var id = appId.Text.Trim();
        var key = secret.Text.Trim();
        if (id.Length == 0 || key.Length == 0)
        {
            status.Text = "请填写 APP ID 和密钥。";
            (id.Length == 0 ? appId : secret).Focus();
            return;
        }

        var pending = new BaiduCredentials(id, key);
        save.Enabled = false;
        appId.ReadOnly = true;
        secret.ReadOnly = true;
        status.Text = "正在连接百度翻译…";

        try
        {
            await TranslationService.TranslateAsync("Good morning.", "zh", pending);
            if (IsDisposed)
                return;

            pending.Save();
            Credentials = pending;
            DialogResult = DialogResult.OK;
        }
        catch (TranslationException error)
        {
            if (!IsDisposed)
                status.Text = error.Message;
        }
        catch (IOException)
        {
            status.Text = SaveError;
        }
        catch (UnauthorizedAccessException)
        {
            status.Text = SaveError;
        }
        catch (CryptographicException)
        {
            status.Text = SaveError;
        }
        finally
        {
            if (!IsDisposed)
            {
                save.Enabled = true;
                appId.ReadOnly = false;
                secret.ReadOnly = false;
            }
        }
    }
}
