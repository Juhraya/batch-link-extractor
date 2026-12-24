using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BatchLinkExtractor
{
    public sealed class ArchivePanel : UserControl
    {
        readonly ListView files = new ListView();
        readonly Button add = new Button(), remove = new Button(), clear = new Button();
        readonly Button extract = new Button(), copy = new Button(), cancel = new Button();
        readonly TextBox password = new TextBox(), links = new TextBox(), failures = new TextBox();
        readonly CheckBox deduplicate = new CheckBox(), showPassword = new CheckBox();
        readonly Label summary = new Label(), status = new Label();
        readonly ProgressBar progress = new ProgressBar();
        readonly TabControl results = new TabControl();
        readonly TabPage linkTab = new TabPage("提取的链接（0）"), failureTab = new TabPage("失败文件（0）");
        readonly ArchiveReader reader;
        readonly Action<string> clipboard;
        CancellationTokenSource cancellation;
        bool busy;

        public ArchivePanel() : this(Clipboard.SetText,
            new ArchiveReader(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "7zip", "7z.exe"))) { }

        internal ArchivePanel(Action<string> clipboard, ArchiveReader reader)
        {
            SuspendLayout();
            this.clipboard = clipboard; this.reader = reader;
            UiTheme.Apply(this);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Dock = DockStyle.Fill;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), ColumnCount = 1, RowCount = 9 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            Controls.Add(layout);
            layout.Controls.Add(UiTheme.Heading("压缩链接提取", "拖入压缩包，点击提取 ed2k，完成后自动汇总并复制。\r\n支持 7z、RAR、ZIP 等，读取各级目录中的 TXT。\r\n仅提取完整 ed2k 链接，其他下载地址不会混入结果。"), 0, 0);
            var top = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            SetupButton(add, "添加压缩包", 130, false); SetupButton(remove, "移除选中", 110, false); SetupButton(clear, "清空列表", 110, false);
            top.Controls.AddRange(new Control[] { add, remove, clear });
            layout.Controls.Add(top, 0, 2);
            files.Dock = DockStyle.Fill; files.View = View.Details; files.CheckBoxes = true;
            files.FullRowSelect = true; files.MultiSelect = true; files.HideSelection = false; files.ShowItemToolTips = true;
            files.Columns.Add("压缩文件名", 265); files.Columns.Add("大小", 90); files.Columns.Add("状态 / 结果", 300); files.Columns.Add("所在文件夹", 290);
            layout.Controls.Add(files, 0, 3);
            var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 7, 0, 0) };
            options.Controls.Add(new Label { Text = "压缩包密码", AutoSize = true, Margin = new Padding(0, 5, 10, 0) });
            password.Width = 230; password.UseSystemPasswordChar = true;
            password.AccessibleName = "压缩包密码，可留空";
            options.Controls.Add(password);
            showPassword.Text = "显示"; showPassword.AutoSize = true; showPassword.Margin = new Padding(10, 5, 18, 0);
            showPassword.CheckedChanged += delegate { password.UseSystemPasswordChar = !showPassword.Checked; };
            options.Controls.Add(showPassword);
            deduplicate.Text = "相同链接去重"; deduplicate.Checked = true; deduplicate.AutoSize = true; deduplicate.Margin = new Padding(0, 5, 16, 0);
            options.Controls.Add(deduplicate);
            options.Controls.Add(new HelpIcon("提取选项", "未加密的压缩包可留空密码，密码仅用于本次读取。\r\n去重按完整链接原文比较；关闭时保留重复链接。"));
            layout.Controls.Add(options, 0, 4);

            var resultPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 4, 0, 0) };
            resultPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 45)); resultPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            summary.Text = "提取摘要将在这里显示。"; summary.Dock = DockStyle.Fill; summary.TextAlign = ContentAlignment.MiddleLeft;
            summary.Font = new Font(Font, FontStyle.Bold); summary.AutoEllipsis = true;
            resultPanel.Controls.Add(summary, 0, 0);
            results.Dock = DockStyle.Fill; results.Controls.Add(linkTab); results.Controls.Add(failureTab);
            SetupOutput(links, "提取的 ed2k 链接，一行一条"); SetupOutput(failures, "失败的压缩文件名、完整路径和原因");
            links.WordWrap = false; links.ScrollBars = ScrollBars.Both;
            linkTab.Padding = new Padding(7); failureTab.Padding = new Padding(7);
            linkTab.Controls.Add(links); failureTab.Controls.Add(failures);
            resultPanel.Controls.Add(results, 0, 1); layout.Controls.Add(resultPanel, 0, 5);
            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 9, 0, 0) };
            SetupButton(extract, "提取 ed2k", 155, true); SetupButton(copy, "复制全部链接", 145, false); SetupButton(cancel, "停止提取", 115, false);
            copy.Enabled = false; cancel.Enabled = false;
            actions.Controls.AddRange(new Control[] { extract, copy, cancel, new HelpIcon("提取与复制", "完成后自动复制，一行一条链接。\r\n没有结果时保留已有剪贴板内容。\r\n停止提取后等待本批结束，再关闭窗口。") });
            layout.Controls.Add(actions, 0, 6);
            progress.Dock = DockStyle.Fill; progress.Margin = new Padding(0, 6, 0, 3); layout.Controls.Add(progress, 0, 7);
            status.Text = "就绪"; status.Dock = DockStyle.Fill; status.TextAlign = ContentAlignment.MiddleLeft; status.AutoEllipsis = true;
            layout.Controls.Add(status, 0, 8);

            add.Click += delegate {
                using (var dialog = new OpenFileDialog {
                    Title = "选择需要提取链接的压缩包", Multiselect = true,
                    Filter = "压缩文件 (*.7z;*.rar;*.zip;*.zipx;*.tar;*.cab;*.arj;*.lzh;*.lha;*.001)|*.7z;*.rar;*.zip;*.zipx;*.tar;*.cab;*.arj;*.lzh;*.lha;*.001|所有文件 (*.*)|*.*"
                }) if (dialog.ShowDialog(this) == DialogResult.OK) AddFiles(dialog.FileNames);
            };
            remove.Click += delegate { RemoveSelected(); };
            clear.Click += delegate { if (!busy) { files.Items.Clear(); status.Text = "列表已清空，可以添加新的压缩包。"; } };
            extract.Click += async delegate { await RunBatch(); };
            copy.Click += async delegate { await CopyLinks(); };
            cancel.Click += delegate { if (cancellation != null) { cancellation.Cancel(); cancel.Enabled = false; status.Text = "正在停止，已完成的结果将保留并复制。"; } };
            files.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Delete) { e.SuppressKeyPress = true; RemoveSelected(); } };
            ResumeLayout(true);
        }

        internal bool IsBusy { get { return busy; } }
        internal void SetStatus(string text) { status.Text = text; }

        void SetupButton(Button button, string text, int width, bool primary)
        {
            UiTheme.SetupButton(button, text, width, primary);
        }

        static void SetupOutput(TextBox box, string name)
        {
            box.Dock = DockStyle.Fill; box.Multiline = true; box.ReadOnly = true; box.BackColor = Color.White;
            box.ScrollBars = ScrollBars.Vertical; box.HideSelection = false; box.AccessibleName = name;
            box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Control && e.KeyCode == Keys.A) { box.SelectAll(); e.SuppressKeyPress = true; } };
        }

        internal void AddFiles(IEnumerable<string> paths)
        {
            if (busy) return;
            int added = 0, skipped = 0, duplicate = 0;
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ListViewItem item in files.Items) existing.Add((string)item.Tag);
            files.BeginUpdate();
            try
            {
                foreach (string input in paths)
                {
                    try
                    {
                        string path = Path.GetFullPath(input);
                        if (!ArchiveReader.IsSupported(path) || !File.Exists(path)) { skipped++; continue; }
                        if (!existing.Add(path)) { duplicate++; continue; }
                        long size = new FileInfo(path).Length;
                        var row = new ListViewItem(Path.GetFileName(path)) { Tag = path, Checked = true, ToolTipText = path };
                        row.SubItems.Add(size >= 1073741824L ? (size / 1073741824.0).ToString("0.00") + " GB" : (size / 1048576.0).ToString("0.00") + " MB");
                        row.SubItems.Add("待提取"); row.SubItems.Add(Path.GetDirectoryName(path)); files.Items.Add(row); added++;
                    }
                    catch (Exception) { skipped++; }
                }
            }
            finally { files.EndUpdate(); }
            if (added + skipped + duplicate > 0) status.Text = "列表共 " + files.Items.Count + " 个压缩文件。" +
                (skipped > 0 ? " 跳过 " + skipped + " 个文件夹 / 无效或不支持的文件。" : "") +
                (duplicate > 0 ? " 忽略 " + duplicate + " 个重复文件。" : "") + " 勾选后点击「提取 ed2k」。";
        }

        void RemoveSelected()
        {
            if (busy) return;
            var selected = new List<ListViewItem>(); foreach (ListViewItem row in files.SelectedItems) selected.Add(row);
            foreach (var row in selected) files.Items.Remove(row);
            status.Text = "已移除 " + selected.Count + " 条记录，列表剩余 " + files.Items.Count + " 个文件。";
        }

        void SetBusy(bool value)
        {
            busy = value;
            add.Enabled = remove.Enabled = clear.Enabled = extract.Enabled = password.Enabled = showPassword.Enabled = deduplicate.Enabled = files.Enabled = !value;
            cancel.Enabled = value; copy.Enabled = !value && links.TextLength > 0;
        }

        internal async Task RunBatch()
        {
            if (busy) return;
            var rows = new List<ListViewItem>(); foreach (ListViewItem row in files.CheckedItems) rows.Add(row);
            if (rows.Count == 0) { status.Text = "请先添加并勾选需要提取的压缩包。"; return; }
            string batchPassword = password.Text; bool unique = deduplicate.Checked;
            var batch = new BatchResult(); bool stopped = false;
            cancellation = new CancellationTokenSource(); SetBusy(true);
            links.Clear(); failures.Clear(); linkTab.Text = "提取的链接（0）"; failureTab.Text = "失败文件（0）";
            progress.Maximum = rows.Count; progress.Value = 0; summary.Text = "正在提取，共 " + rows.Count + " 个压缩文件…";
            foreach (var row in rows) { row.SubItems[2].Text = "待提取"; row.ForeColor = ForeColor; row.ToolTipText = (string)row.Tag; }
            try
            {
                foreach (var row in rows)
                {
                    if (cancellation.IsCancellationRequested) { stopped = true; break; }
                    string path = (string)row.Tag;
                    row.SubItems[2].Text = "正在读取 TXT…"; status.Text = "正在读取（" + (batch.Archives.Count + 1) + "/" + rows.Count + "）：" + row.Text;
                    ArchiveResult result;
                    try { result = await Task.Run(() => reader.Extract(path, batchPassword, cancellation.Token)); }
                    catch (OperationCanceledException) { row.SubItems[2].Text = "已停止，未计入本次摘要"; stopped = true; break; }
                    catch (Exception ex) { result = new ArchiveResult { Path = path }; result.Errors.Add(ex.Message); }
                    batch.Add(result, unique); row.SubItems[2].Text = result.Message;
                    row.ForeColor = result.Success ? Color.FromArgb(21, 128, 61) : Color.Firebrick;
                    row.ToolTipText = path + Environment.NewLine + result.Message;
                    progress.Value = batch.Archives.Count; summary.Text = batch.Summary;
                }
                links.Text = batch.LinkText; failures.Text = batch.FailureText;
                linkTab.Text = "提取的链接（" + batch.Links.Count + "）"; failureTab.Text = "失败文件（" + batch.FailureCount + "）";
                summary.Text = batch.Summary;
                results.SelectedTab = batch.Links.Count == 0 && batch.FailureCount > 0 ? failureTab : linkTab;
                if (batch.Links.Count > 0) await CopyLinks();
                else status.Text = "未提取到链接；可在「失败文件」查看文件名与原因。剪贴板内容未更改。";
                if (stopped) status.Text = "已停止；完成 " + batch.Archives.Count + "/" + rows.Count + " 个文件。" + status.Text;
                else if (batch.FailureCount > 0) status.Text += " 有 " + batch.FailureCount + " 个失败文件，详见「失败文件」。";
            }
            finally { batchPassword = null; cancellation.Dispose(); cancellation = null; SetBusy(false); }
        }

        internal async Task CopyLinks()
        {
            if (links.TextLength == 0) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try { clipboard(links.Text); status.Text = "全部 ed2k 链接已复制到剪贴板，可直接粘贴。"; return; }
                catch (ExternalException) { }
                catch (Exception) { break; }
                if (attempt < 4) await Task.Delay(120);
            }
            status.Text = "剪贴板暂不可用；结果已保留，请点击「复制全部链接」重试，或在链接框中 Ctrl+A、Ctrl+C。";
        }
    }
}
