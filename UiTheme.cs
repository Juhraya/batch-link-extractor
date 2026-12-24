using System.Drawing;
using System.Windows.Forms;

namespace BatchLinkExtractor
{
    internal static class UiTheme
    {
        internal static readonly Color Background = Color.FromArgb(246, 248, 251);
        internal static readonly Color Text = Color.FromArgb(31, 41, 55);
        internal static readonly Color Accent = Color.FromArgb(37, 99, 235);
        internal static void Apply(Control control)
        {
            control.Font = new Font("Microsoft YaHei UI", 10F);
            control.BackColor = Background;
            control.ForeColor = Text;
        }
        internal static void SetupButton(Button button, string text, int width, bool primary)
        {
            button.Text = text; button.Size = new Size(width, 36);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(212, 220, 230);
            button.Margin = new Padding(0, 0, 10, 0);
            button.BackColor = primary ? Accent : Color.White;
            button.ForeColor = primary ? Color.White : Text;
            button.Cursor = Cursors.Hand;
        }
        internal static Control Heading(string text, string help)
        {
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            panel.Controls.Add(new Label { Text = text, Font = new Font("Microsoft YaHei UI", 23F, FontStyle.Bold), AutoSize = true, Margin = new Padding(0) });
            panel.Controls.Add(new HelpIcon(text, help) { Margin = new Padding(8, 8, 0, 0) }); return panel;
        }
        internal static Control CaptionHelp(string text, string help)
        {
            var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            panel.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(0, 7, 3, 0) });
            panel.Controls.Add(new HelpIcon(text, help) { Margin = new Padding(0) }); return panel;
        }
    }
}
