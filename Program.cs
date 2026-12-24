using System;
using System.Drawing;
using System.Windows.Forms;

namespace BatchLinkExtractor
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var window = new Form
            {
                Text = "批量链接提取",
                StartPosition = FormStartPosition.CenterScreen,
                MinimumSize = new Size(800, 600),
                ClientSize = new Size(1080, 760)
            })
            {
                var panel = new ArchivePanel();
                UiTheme.Apply(window);
                window.Controls.Add(panel);
                RegisterDrop(window, panel);
                window.FormClosing += delegate(object sender, FormClosingEventArgs e)
                {
                    if (!panel.IsBusy) return;
                    e.Cancel = true;
                    panel.SetStatus("正在提取，请先点击「停止提取」，完成后即可关闭。");
                };
                panel.AddFiles(args);
                Application.Run(window);
            }
        }

        static void RegisterDrop(Control control, ArchivePanel panel)
        {
            control.AllowDrop = true;
            control.DragEnter += (sender, e) => UpdateDropEffect(e, panel);
            control.DragOver += (sender, e) => UpdateDropEffect(e, panel);
            control.DragDrop += delegate(object sender, DragEventArgs e)
            {
                var paths = GetDropPaths(e, panel);
                if (paths != null) panel.AddFiles(paths);
            };
            foreach (Control child in control.Controls) RegisterDrop(child, panel);
        }

        static void UpdateDropEffect(DragEventArgs e, ArchivePanel panel)
        {
            var paths = GetDropPaths(e, panel);
            e.Effect = paths != null && Array.Exists(paths, IsSupportedDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        static bool IsSupportedDrop(string path)
        {
            try { return !string.IsNullOrEmpty(path) && ArchiveReader.IsSupported(path); }
            catch (ArgumentException) { return false; }
        }

        static string[] GetDropPaths(DragEventArgs e, ArchivePanel panel)
        {
            if (panel.IsBusy || (e.AllowedEffect & DragDropEffects.Copy) == 0 || e.Data == null) return null;
            return e.Data.GetData(DataFormats.FileDrop) as string[];
        }
    }
}
