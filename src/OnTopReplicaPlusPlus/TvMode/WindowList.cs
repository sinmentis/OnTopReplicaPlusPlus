using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>A window that can be shown, as listed in the setup view.</summary>
    sealed class WindowEntry : IDisposable {
        public WindowHandle Window;
        public Bitmap Icon;
        /// <summary>The program the window belongs to (e.g. "Google Chrome").</summary>
        public string Source;

        public override string ToString() { return Window.Title; }

        public void Dispose() {
            Icon?.Dispose();
            Icon = null;
        }
    }

    /// <summary>
    /// Owner-drawn list of windows: roomy rows with the program icon, the window title and the
    /// program name, Windows 11 style selection (tinted row with an accent pill).
    /// </summary>
    sealed class WindowList : ListBox {

        int _hot = -1;

        public WindowList() {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }

        int Px(float logical) {
            return (int)Math.Round(logical * DeviceDpi / 96f);
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            ItemHeight = Px(46);
            ApplyScrollbarTheme();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e) {
            base.OnDpiChangedAfterParent(e);
            ItemHeight = Px(46);
        }

        /// <summary>Dark scrollbars in dark mode (Windows 10 1809+; ignored elsewhere).</summary>
        public void ApplyScrollbarTheme() {
            if (!IsHandleCreated)
                return;
            try {
                SetWindowTheme(Handle, ThemeManager.IsDark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch (Exception) {
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            int hot = IndexFromPoint(e.Location);
            if (hot != _hot) {
                InvalidateItem(_hot);
                _hot = hot;
                InvalidateItem(_hot);
            }
        }

        protected override void OnMouseLeave(EventArgs e) {
            base.OnMouseLeave(e);
            InvalidateItem(_hot);
            _hot = -1;
        }

        private void InvalidateItem(int index) {
            if (index >= 0 && index < Items.Count)
                Invalidate(GetItemRectangle(index));
        }

        protected override void OnDrawItem(DrawItemEventArgs e) {
            var g = e.Graphics;
            using (var back = new SolidBrush(BackColor))
                g.FillRectangle(back, e.Bounds);
            if (e.Index < 0 || e.Index >= Items.Count)
                return;

            var entry = Items[e.Index] as WindowEntry;
            if (entry == null)
                return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var row = new RectangleF(e.Bounds.X + Px(4), e.Bounds.Y + Px(2), e.Bounds.Width - Px(8), e.Bounds.Height - Px(4));
            if (selected)
                Fluent.FillRound(g, Fluent.Overlay(2), row, Px(4));
            else if (e.Index == _hot)
                Fluent.FillRound(g, Fluent.Overlay(1), row, Px(4));
            if (selected) {
                float pill = row.Height * 0.42f;
                Fluent.FillRound(g, Fluent.AccentStrong, new RectangleF(row.X, row.Y + (row.Height - pill) / 2f, Px(3), pill), Px(1.5f));
            }

            int iconSize = Px(24);
            var iconBox = new Rectangle((int)row.X + Px(12), (int)(row.Y + (row.Height - iconSize) / 2f), iconSize, iconSize);
            if (entry.Icon != null) {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(entry.Icon, iconBox);
            }
            else {
                Fluent.DrawGlyph(g, FluentGlyph.Window, iconBox, Fluent.SecondaryText);
            }

            int textX = iconBox.Right + Px(12);
            int textWidth = (int)row.Right - textX - Px(8);
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.Left;
            bool hasSource = !string.IsNullOrEmpty(entry.Source) && !string.Equals(entry.Source, entry.Window.Title, StringComparison.OrdinalIgnoreCase);
            using (var small = new Font("Segoe UI", 8.25f)) {
                int titleHeight = Font.Height;
                int total = titleHeight + (hasSource ? small.Height : 0);
                int y = (int)(row.Y + (row.Height - total) / 2f);
                TextRenderer.DrawText(g, entry.Window.Title, Font, new Rectangle(textX, y, textWidth, titleHeight), ForeColor, flags);
                if (hasSource)
                    TextRenderer.DrawText(g, entry.Source, small, new Rectangle(textX, y + titleHeight, textWidth, small.Height), Fluent.SecondaryText, flags);
            }
        }

    }

    /// <summary>
    /// Rounded card hosting the window list; shows an illustrated empty state when there is nothing to list.
    /// </summary>
    sealed class WindowListFrame : Panel {

        readonly WindowList _list;
        string _emptyText;

        public WindowListFrame(WindowList list) {
            _list = list;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            list.Dock = DockStyle.Fill;
            Controls.Add(list);
        }

        public string EmptyText {
            get { return _emptyText; }
            set { _emptyText = value; Invalidate(); }
        }

        int Px(float logical) {
            return (int)Math.Round(logical * DeviceDpi / 96f);
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            Padding = new Padding(Px(4), Px(5), Px(4), Px(5));
        }

        /// <summary>Re-applies the theme colours (call after the generic theming has run).</summary>
        public void ApplyTheme() {
            BackColor = Fluent.CardBackground;
            _list.BackColor = Fluent.CardBackground;
            _list.ForeColor = ThemeManager.TextColor;
            _list.ApplyScrollbarTheme();
            _list.Invalidate();
            Invalidate();
        }

        /// <summary>Shows the list, or the empty state when it has no items.</summary>
        public void UpdateEmptyState() {
            _list.Visible = _list.Items.Count > 0;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e) {
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? ThemeManager.WindowBackground);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Fluent.FillRound(g, Fluent.CardBackground, r, Px(8));
            Fluent.StrokeRound(g, Fluent.CardBorder, 1f, r, Px(8));

            if (_list.Visible)
                return;

            int artHeight = Math.Min(Px(64), Height / 3);
            var text = _emptyText ?? string.Empty;
            var textSize = TextRenderer.MeasureText(g, text, Font, new Size(Width - Px(40), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int total = artHeight + Px(12) + textSize.Height;
            int y = (Height - total) / 2;
            Fluent.DrawEmptyWindowsArt(g, new RectangleF(0, y, Width, artHeight));
            TextRenderer.DrawText(g, text, Font, new Rectangle(Px(20), y + artHeight + Px(12), Width - Px(40), textSize.Height),
                Fluent.SecondaryText, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

    }

}
