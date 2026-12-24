using System;
using System.Drawing;
using System.Windows.Forms;

namespace BatchLinkExtractor
{
    internal sealed class HelpIcon : Control
    {
        readonly ToolTip tip = new ToolTip { InitialDelay = 250, ReshowDelay = 100, AutoPopDelay = 30000, ShowAlways = true };
        internal string HelpText { get; private set; }
        bool hovering;
        internal HelpIcon(string title, string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Opaque | ControlStyles.Selectable, true);
            HelpText = text; Size = new Size(28, 28); Margin = new Padding(3, 4, 3, 4);
            BackColor = UiTheme.Background;
            Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = title + "说明"; AccessibleDescription = text; TabStop = true;
            tip.ToolTipTitle = title; tip.SetToolTip(this, text);
        }
        public void PerformClick() { if (Enabled && CanSelect) OnClick(EventArgs.Empty); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); tip.Show(HelpText, this, new Point(0, Height + 3), 30000); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Focus(); base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys keyData) { return (keyData & Keys.KeyCode) == Keys.Space || base.IsInputKey(keyData); }
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter) { PerformClick(); return true; }
            return base.ProcessDialogKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Space) { e.Handled = true; e.SuppressKeyPress = true; }
            base.OnKeyDown(e);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyData == Keys.Space) { PerformClick(); e.Handled = true; }
            base.OnKeyUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { tip.Hide(this); Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { hovering = false; tip.Hide(this); Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseEnter(EventArgs e) { hovering = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovering = false; tip.Hide(this); Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            // Own every pixel, including partial paints: never leave native button or sibling pixels underneath.
            using (var background = new SolidBrush(BackColor)) e.Graphics.FillRectangle(background, ClientRectangle);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int diameter = Math.Min(Width, Height) - 8;
            if (diameter < 4) return;
            var bounds = new Rectangle((Width - diameter) / 2, (Height - diameter) / 2, diameter, diameter);
            Color ink = Enabled ? UiTheme.Accent : SystemColors.GrayText;
            using (var brush = new SolidBrush(hovering && Enabled ? Color.FromArgb(219, 234, 254) : Color.FromArgb(235, 241, 250))) e.Graphics.FillEllipse(brush, bounds);
            using (var pen = new Pen(ink, Math.Max(1F, diameter / 20F))) e.Graphics.DrawEllipse(pen, bounds);
            using (var font = new Font("Segoe UI", Math.Max(8F, diameter * .43F), FontStyle.Bold, GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics, "i", font, bounds, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -1), ink, BackColor);
        }
        protected override AccessibleObject CreateAccessibilityInstance() { return new HelpAccessibleObject(this); }
        sealed class HelpAccessibleObject : ControlAccessibleObject
        {
            readonly HelpIcon owner;
            internal HelpAccessibleObject(HelpIcon icon) : base(icon) { owner = icon; }
            public override string DefaultAction { get { return "查看说明"; } }
            public override void DoDefaultAction() { owner.PerformClick(); }
        }
        protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
    }
}
