using System.Drawing;
using System.Windows.Forms;

namespace OnTopReplica.Theming {

    /// <summary>The product wordmark, with "Relay" in the accent color.</summary>
    sealed class Wordmark : Control {

        const string Name1 = "Window";
        const string Name2 = "Relay";
        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        public Wordmark() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            AccessibleName = "WindowRelay";
            AccessibleRole = AccessibleRole.StaticText;
            AutoSize = true;
        }

        public override Size GetPreferredSize(Size proposedSize) {
            var a = TextRenderer.MeasureText(Name1, Font, Size.Empty, Flags);
            var b = TextRenderer.MeasureText(Name2, Font, Size.Empty, Flags);
            return new Size(a.Width + b.Width, a.Height);
        }

        protected override void OnFontChanged(System.EventArgs e) {
            base.OnFontChanged(e);
            if (AutoSize)
                Size = GetPreferredSize(Size.Empty);
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Parent?.BackColor ?? BackColor);
            var a = TextRenderer.MeasureText(e.Graphics, Name1, Font, Size.Empty, Flags);
            int y = (Height - a.Height) / 2;
            TextRenderer.DrawText(e.Graphics, Name1, Font, new Point(0, y), ForeColor, Flags);
            TextRenderer.DrawText(e.Graphics, Name2, Font, new Point(a.Width, y), Fluent.AccentStrong, Flags);
        }

    }

}
