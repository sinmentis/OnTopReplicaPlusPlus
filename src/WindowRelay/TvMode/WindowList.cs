using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>A window that can be shown, as listed in the setup view.</summary>
    sealed class WindowEntry {
        public WindowHandle Window;
        public uint Pid;
        /// <summary>Program icon (shared, owned by the icon cache); null until loaded.</summary>
        public Bitmap Icon;
        /// <summary>The program the window belongs to (e.g. "Google Chrome"); null until loaded.</summary>
        public string Source;

        public override string ToString() { return Window.Title; }

        public bool Matches(string query) {
            return string.IsNullOrEmpty(query)
                || Window.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || (Source != null && Source.Contains(query, StringComparison.CurrentCultureIgnoreCase));
        }
    }

    /// <summary>
    /// Owner-drawn list of windows: roomy rows with the program icon, the window title and the
    /// program name, Windows 11 style selection (tinted row with an accent pill).
    /// </summary>
    sealed partial class WindowList : ListBox {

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

        [LibraryImport("uxtheme.dll", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int SetWindowTheme(IntPtr hwnd, string appName, string idList);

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
            {
                var small = Fluent.SmallFont;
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
    /// Rounded card hosting the window list, with a search field on top; shows an illustrated empty
    /// state when there is nothing to list.
    /// </summary>
    sealed class WindowListFrame : Panel {

        readonly WindowList _list;
        readonly SearchBar _search;
        string _emptyText;
        bool _hasWindows;

        public WindowListFrame(WindowList list) {
            _list = list;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            _search = new SearchBar { Dock = DockStyle.Top };
            _search.TextBox.TextChanged += (s, e) => SearchChanged?.Invoke(this, EventArgs.Empty);
            _search.TextBox.KeyDown += Search_KeyDown;
            list.Dock = DockStyle.Fill;
            list.KeyPress += List_KeyPress;
            Controls.Add(list);
            Controls.Add(_search);
        }

        /// <summary>Raised when the search text changes.</summary>
        public event EventHandler SearchChanged;

        public string SearchText {
            get { return _search.TextBox.Text.Trim(); }
        }

        public string SearchPlaceholder {
            get { return _search.TextBox.PlaceholderText; }
            set { _search.TextBox.PlaceholderText = value; }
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
            Padding = new Padding(Px(4), Px(4), Px(4), Px(5));
        }

        /// <summary>Re-applies the theme colours (call after the generic theming has run).</summary>
        public void ApplyTheme() {
            BackColor = Fluent.CardBackground;
            _list.BackColor = Fluent.CardBackground;
            _list.ForeColor = ThemeManager.TextColor;
            _list.ApplyScrollbarTheme();
            _search.ApplyTheme();
            _list.Invalidate();
            Invalidate();
        }

        /// <summary>Shows the list, or the empty state when it has no items.</summary>
        /// <param name="hasWindows">False when there is nothing at all to list (the search is hidden too).</param>
        public void UpdateEmptyState(bool hasWindows) {
            _hasWindows = hasWindows;
            _search.Visible = hasWindows || _search.TextBox.TextLength > 0;
            _list.Visible = _list.Items.Count > 0;
            Invalidate();
        }

        /// <summary>Down arrow / Enter in the search field moves into the results.</summary>
        private void Search_KeyDown(object sender, KeyEventArgs e) {
            if ((e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter) && _list.Visible && _list.Items.Count > 0) {
                e.Handled = e.SuppressKeyPress = true;
                if (_list.SelectedIndex < 0)
                    _list.SelectedIndex = 0;
                _list.Focus();
            }
            else if (e.KeyCode == Keys.Escape && _search.TextBox.TextLength > 0) {
                e.Handled = e.SuppressKeyPress = true;
                _search.TextBox.Clear();
            }
        }

        /// <summary>Typing while the list has focus starts a search.</summary>
        private void List_KeyPress(object sender, KeyPressEventArgs e) {
            if (char.IsControl(e.KeyChar) || !_search.Visible)
                return;
            e.Handled = true;
            _search.TextBox.Focus();
            _search.TextBox.AppendText(e.KeyChar.ToString());
        }

        /// <summary>Puts the caret in the search field.</summary>
        public void FocusSearch() {
            if (_search.Visible) {
                _search.TextBox.Focus();
                _search.TextBox.SelectAll();
            }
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

            int top = _search.Visible ? _search.Bottom : 0;
            int height = Height - top;
            int artHeight = Math.Min(Px(64), height / 3);
            var text = _emptyText ?? string.Empty;
            var textSize = TextRenderer.MeasureText(g, text, Font, new Size(Width - Px(40), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int total = (_hasWindows ? 0 : artHeight + Px(12)) + textSize.Height;
            int y = top + (height - total) / 2;
            if (!_hasWindows) {
                Fluent.DrawEmptyWindowsArt(g, new RectangleF(0, y, Width, artHeight));
                y += artHeight + Px(12);
            }
            TextRenderer.DrawText(g, text, Font, new Rectangle(Px(20), y, Width - Px(40), textSize.Height),
                Fluent.SecondaryText, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

    }

    /// <summary>Borderless search field with a magnifier glyph and a hairline under it.</summary>
    sealed class SearchBar : Panel {

        public readonly TextBox TextBox;

        public SearchBar() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TextBox = new TextBox { BorderStyle = BorderStyle.None, AccessibleRole = AccessibleRole.Text };
            Controls.Add(TextBox);
            Cursor = Cursors.IBeam;
        }

        int Px(float logical) {
            return (int)Math.Round(logical * DeviceDpi / 96f);
        }

        protected override void OnClick(EventArgs e) {
            base.OnClick(e);
            TextBox.Focus();
        }

        public void ApplyTheme() {
            BackColor = Fluent.CardBackground;
            TextBox.BorderStyle = BorderStyle.None;
            TextBox.BackColor = Fluent.CardBackground;
            TextBox.ForeColor = ThemeManager.TextColor;
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e) {
            base.OnLayout(e);
            Height = Math.Max(Px(36), TextBox.PreferredHeight + Px(14));
            int left = Px(36);
            TextBox.Bounds = new Rectangle(left, (Height - Px(1) - TextBox.PreferredHeight) / 2, Math.Max(0, Width - left - Px(10)), TextBox.PreferredHeight);
            AccessibleName = TextBox.PlaceholderText;
            TextBox.AccessibleName = TextBox.PlaceholderText;
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            g.Clear(BackColor);
            int glyph = Px(16);
            Fluent.DrawGlyph(g, FluentGlyph.Search, new RectangleF(Px(12), (Height - Px(1) - glyph) / 2f, glyph, glyph),
                TextBox.Focused ? Fluent.AccentStrong : Fluent.SecondaryText);
            using (var pen = new Pen(TextBox.Focused ? Fluent.AccentStrong : Fluent.CardBorder, TextBox.Focused ? Px(1.5f) : 1f))
                g.DrawLine(pen, Px(8), Height - 1, Width - Px(8), Height - 1);
        }

        protected override void OnControlAdded(ControlEventArgs e) {
            base.OnControlAdded(e);
            e.Control.GotFocus += (s, a) => Invalidate();
            e.Control.LostFocus += (s, a) => Invalidate();
        }

    }

}
