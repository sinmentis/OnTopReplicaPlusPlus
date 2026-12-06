using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Small click-through, non-activating top-most window drawing an arrow pointer.
    /// Stands in for the real cursor over the TV mirror while the real cursor is on the TV
    /// (and the system cursors are hidden, so a regular cursor cannot be used).
    /// </summary>
    sealed class CursorOverlay : Form {

        const int WS_EX_TRANSPARENT = 0x20;
        const int WS_EX_TOOLWINDOW = 0x80;
        const int WS_EX_LAYERED = 0x80000;
        const int WS_EX_NOACTIVATE = 0x8000000;
        const int WS_EX_TOPMOST = 0x8;

        static readonly Color KeyColor = Color.FromArgb(255, 0, 255);

        public CursorOverlay() {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = KeyColor;
            TransparencyKey = KeyColor;
            var scale = DeviceDpi / 96f;
            Size = new Size((int)Math.Ceiling(16 * scale), (int)Math.Ceiling(24 * scale));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }

        protected override CreateParams CreateParams {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation {
            get { return true; }
        }

        /// <summary>Shows the pointer with its tip at the given screen point.</summary>
        public void MoveTo(Point screenPoint) {
            if (Location != screenPoint)
                Location = screenPoint;
            if (!Visible)
                Show();
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(KeyColor);
            float s = Width / 16f;
            var arrow = new[] {
                new PointF(1, 1), new PointF(1, 17), new PointF(5, 13), new PointF(8, 20),
                new PointF(10.5f, 19), new PointF(7.5f, 12.5f), new PointF(13, 12.5f)
            };
            for (int i = 0; i < arrow.Length; i++)
                arrow[i] = new PointF(arrow[i].X * s, arrow[i].Y * s);

            //No anti-aliasing: blended edge pixels would not match the transparency key
            e.Graphics.SmoothingMode = SmoothingMode.None;
            using (var pen = new Pen(Color.Black, Math.Max(1, s))) {
                e.Graphics.FillPolygon(Brushes.White, arrow);
                e.Graphics.DrawPolygon(pen, arrow);
            }
        }

    }

}
