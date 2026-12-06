using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Shows a label in the middle of every screen (its name, resolution and position), so the
    /// person choosing a screen can see which one is which. The chosen screen is outlined in the accent colour.
    /// </summary>
    sealed class DisplayIdentifier : IDisposable {

        public sealed class ScreenLabel {
            public Screen Screen;
            public string Title;
            public string Detail;
            public bool Selected;
        }

        readonly List<Card> _cards = new List<Card>();
        readonly Timer _hideTimer = new Timer();

        public DisplayIdentifier() {
            _hideTimer.Tick += (s, e) => Hide();
        }

        /// <summary>Shows the labels; they stay until <see cref="Hide"/> unless a duration is given.</summary>
        public void Show(IEnumerable<ScreenLabel> labels, int durationMs = 0) {
            _hideTimer.Stop();
            Close();
            foreach (var label in labels) {
                var card = new Card();
                card.Present(label);
                _cards.Add(card);
            }
            if (durationMs > 0) {
                _hideTimer.Interval = durationMs;
                _hideTimer.Start();
            }
        }

        public void Hide() {
            _hideTimer.Stop();
            foreach (var card in _cards)
                card.FadeOutAndClose();
            _cards.Clear();
        }

        private void Close() {
            foreach (var card in _cards)
                card.Dispose();
            _cards.Clear();
        }

        public void Dispose() {
            _hideTimer.Dispose();
            Close();
        }

        /// <summary>A click-through, non-activating, per-pixel-alpha window drawn once and faded in or out.</summary>
        sealed class Card : Form {

            const int WS_EX_TRANSPARENT = 0x20;
            const int WS_EX_TOOLWINDOW = 0x80;
            const int WS_EX_TOPMOST = 0x8;
            const int WS_EX_LAYERED = 0x80000;
            const int WS_EX_NOACTIVATE = 0x8000000;
            const int WM_NCHITTEST = 0x84;
            const int WM_DPICHANGED = 0x02E0;
            const int HTTRANSPARENT = -1;
            const int ULW_ALPHA = 2;
            const int FadeSteps = 6;

            [StructLayout(LayoutKind.Sequential)]
            struct NativePoint { public int X, Y; }

            [StructLayout(LayoutKind.Sequential)]
            struct NativeSize { public int Cx, Cy; }

            [StructLayout(LayoutKind.Sequential, Pack = 1)]
            struct BlendFunction {
                public byte BlendOp;
                public byte BlendFlags;
                public byte SourceConstantAlpha;
                public byte AlphaFormat;
            }

            [DllImport("user32.dll", SetLastError = true)]
            static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref NativePoint pptDst, ref NativeSize psize,
                IntPtr hdcSrc, ref NativePoint pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);

            [DllImport("user32.dll", EntryPoint = "UpdateLayeredWindow", SetLastError = true)]
            static extern bool UpdateLayeredWindowAlpha(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, IntPtr psize,
                IntPtr hdcSrc, IntPtr pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);

            [DllImport("user32.dll")]
            static extern IntPtr GetDC(IntPtr hwnd);

            [DllImport("user32.dll")]
            static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

            [DllImport("gdi32.dll")]
            static extern IntPtr CreateCompatibleDC(IntPtr hdc);

            [DllImport("gdi32.dll")]
            static extern bool DeleteDC(IntPtr hdc);

            [DllImport("gdi32.dll")]
            static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);

            [DllImport("gdi32.dll")]
            static extern bool DeleteObject(IntPtr obj);

            [DllImport("user32.dll")]
            static extern IntPtr MonitorFromPoint(NativePoint pt, uint flags);

            [DllImport("shcore.dll")]
            static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

            readonly Timer _fade = new Timer { Interval = 16 };
            int _step;
            bool _fadingOut;

            public Card() {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                TopMost = true;
                _fade.Tick += Fade_Tick;
            }

            protected override CreateParams CreateParams {
                get {
                    var cp = base.CreateParams;
                    cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_LAYERED | WS_EX_NOACTIVATE;
                    return cp;
                }
            }

            protected override bool ShowWithoutActivation {
                get { return true; }
            }

            protected override void WndProc(ref Message m) {
                if (m.Msg == WM_NCHITTEST) {
                    m.Result = (IntPtr)HTTRANSPARENT;
                    return;
                }
                //The window is sized in physical pixels for its screen: never let Windows rescale it
                if (m.Msg == WM_DPICHANGED) {
                    m.Result = IntPtr.Zero;
                    return;
                }
                base.WndProc(ref m);
            }

            public void Present(ScreenLabel label) {
                float scale = ScaleOf(label.Screen);
                using (var bitmap = Render(label, scale)) {
                    var area = label.Screen.Bounds;
                    var location = new Point(area.X + (area.Width - bitmap.Width) / 2, area.Y + (area.Height - bitmap.Height) / 2);
                    Bounds = new Rectangle(location, bitmap.Size);
                    CreateHandle();
                    Apply(bitmap, location, 0);
                }
                NativeShow();
                _step = 0;
                _fadingOut = false;
                _fade.Start();
            }

            public void FadeOutAndClose() {
                if (IsDisposed)
                    return;
                _fadingOut = true;
                _step = FadeSteps;
                _fade.Start();
            }

            private void NativeShow() {
                //SW_SHOWNOACTIVATE
                ShowWindow(Handle, 4);
            }

            [DllImport("user32.dll")]
            static extern bool ShowWindow(IntPtr hwnd, int cmd);

            private void Fade_Tick(object sender, EventArgs e) {
                _step += _fadingOut ? -1 : 1;
                float t = Math.Max(0f, Math.Min(1f, _step / (float)FadeSteps));
                //Ease out
                float eased = 1f - (1f - t) * (1f - t);
                SetAlpha((byte)(255 * eased));
                if (!_fadingOut && _step >= FadeSteps)
                    _fade.Stop();
                else if (_fadingOut && _step <= 0) {
                    _fade.Stop();
                    Dispose();
                }
            }

            private void SetAlpha(byte alpha) {
                if (!IsHandleCreated)
                    return;
                var blend = new BlendFunction { SourceConstantAlpha = alpha, AlphaFormat = 1 };
                UpdateLayeredWindowAlpha(Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, ULW_ALPHA);
            }

            private void Apply(Bitmap bitmap, Point location, byte alpha) {
                IntPtr screenDc = GetDC(IntPtr.Zero);
                IntPtr memDc = CreateCompatibleDC(screenDc);
                IntPtr hBitmap = IntPtr.Zero, old = IntPtr.Zero;
                try {
                    hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                    old = SelectObject(memDc, hBitmap);
                    var size = new NativeSize { Cx = bitmap.Width, Cy = bitmap.Height };
                    var source = new NativePoint();
                    var destination = new NativePoint { X = location.X, Y = location.Y };
                    var blend = new BlendFunction { SourceConstantAlpha = alpha, AlphaFormat = 1 };
                    UpdateLayeredWindow(Handle, screenDc, ref destination, ref size, memDc, ref source, 0, ref blend, ULW_ALPHA);
                }
                finally {
                    if (old != IntPtr.Zero)
                        SelectObject(memDc, old);
                    if (hBitmap != IntPtr.Zero)
                        DeleteObject(hBitmap);
                    DeleteDC(memDc);
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
            }

            private static float ScaleOf(Screen screen) {
                try {
                    var b = screen.Bounds;
                    var monitor = MonitorFromPoint(new NativePoint { X = b.X + b.Width / 2, Y = b.Y + b.Height / 2 }, 2);
                    if (GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 && dpi > 0)
                        return dpi / 96f;
                }
                catch (Exception) {
                    //Older systems: fall back to the system scale below
                }
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                    return g.DpiX / 96f;
            }

            private static Bitmap Render(ScreenLabel label, float s) {
                int shadow = (int)Math.Ceiling(24 * s);
                float radius = 18 * s;
                float padX = 34 * s, padTop = 24 * s, padBottom = 26 * s;
                Color accent = Color.FromArgb(96, 205, 255);

                using (var titleFont = new Font("Segoe UI Semibold", 30 * s, GraphicsUnit.Pixel))
                using (var detailFont = new Font("Segoe UI", 17 * s, GraphicsUnit.Pixel))
                using (var badgeFont = new Font("Segoe UI Semibold", 13 * s, GraphicsUnit.Pixel))
                using (var measure = new Bitmap(1, 1))
                using (var mg = Graphics.FromImage(measure)) {
                    mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    var format = StringFormat.GenericTypographic;
                    var titleSize = mg.MeasureString(label.Title, titleFont, int.MaxValue, format);
                    var detailSize = mg.MeasureString(label.Detail, detailFont, int.MaxValue, format);
                    string badge = label.Selected ? Strings.TvModeIdentifySelected : null;
                    var badgeSize = badge == null ? SizeF.Empty : mg.MeasureString(badge, badgeFont, int.MaxValue, format);
                    float badgeHeight = badge == null ? 0 : badgeSize.Height + 8 * s;
                    float badgeGap = badge == null ? 0 : 14 * s;

                    float contentWidth = Math.Max(titleSize.Width, Math.Max(detailSize.Width, badgeSize.Width + 24 * s));
                    float cardWidth = Math.Max(300 * s, contentWidth + padX * 2);
                    float cardHeight = padTop + badgeHeight + badgeGap + titleSize.Height + 6 * s + detailSize.Height + padBottom;

                    var bitmap = new Bitmap((int)Math.Ceiling(cardWidth) + shadow * 2, (int)Math.Ceiling(cardHeight) + shadow * 2, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bitmap)) {
                        g.Clear(Color.Transparent);
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                        var card = new RectangleF(shadow, shadow, cardWidth, cardHeight);

                        //Soft shadow: stacked translucent rounded rectangles, slightly lower than the card
                        for (int i = shadow; i > 0; i -= Math.Max(1, shadow / 12)) {
                            int a = (int)(34 * (1f - i / (float)shadow) * (1f - i / (float)shadow));
                            if (a <= 0)
                                continue;
                            var r = RectangleF.Inflate(card, i, i);
                            r.Offset(0, 4 * s);
                            Fluent.FillRound(g, Color.FromArgb(a, 0, 0, 0), r, radius + i);
                        }

                        Fluent.FillRound(g, Color.FromArgb(242, 28, 28, 30), card, radius);
                        if (label.Selected)
                            Fluent.StrokeRound(g, accent, 3 * s, card, radius);
                        else
                            Fluent.StrokeRound(g, Color.FromArgb(40, 255, 255, 255), Math.Max(1, s), card, radius);

                        float x = card.X + padX, y = card.Y + padTop;
                        if (badge != null) {
                            var pill = new RectangleF(x, y, badgeSize.Width + 24 * s, badgeHeight);
                            Fluent.FillRound(g, accent, pill, pill.Height / 2);
                            using (var brush = new SolidBrush(Color.FromArgb(0, 32, 52)))
                                g.DrawString(badge, badgeFont, brush, pill.X + 12 * s, pill.Y + (pill.Height - badgeSize.Height) / 2, format);
                            y += badgeHeight + badgeGap;
                        }
                        using (var brush = new SolidBrush(Color.White))
                            g.DrawString(label.Title, titleFont, brush, x, y, format);
                        y += titleSize.Height + 6 * s;
                        using (var brush = new SolidBrush(Color.FromArgb(200, 200, 204)))
                            g.DrawString(label.Detail, detailFont, brush, x, y, format);
                    }
                    return bitmap;
                }
            }

            protected override void Dispose(bool disposing) {
                if (disposing)
                    _fade.Dispose();
                base.Dispose(disposing);
            }

        }

    }

}
