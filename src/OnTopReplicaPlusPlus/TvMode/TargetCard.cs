using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// A large selectable card with an illustration, a title and a short description:
    /// one of the places a window can be shown (TV or small window).
    /// </summary>
    sealed class TargetCard : Control {

        public enum Art { Tv, Pip }

        readonly Art _art;
        string _description;
        string _unavailableText;
        bool _selected, _available = true, _hover, _pressed;

        public TargetCard(Art art) {
            _art = art;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.StandardClick, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            AccessibleRole = AccessibleRole.RadioButton;
        }

        /// <summary>Raised when the user picks this card.</summary>
        public event EventHandler Picked;

        public string Description {
            get { return _description; }
            set { _description = value; Invalidate(); }
        }

        /// <summary>Shown instead of the description when the card cannot be used.</summary>
        public string UnavailableText {
            get { return _unavailableText; }
            set { _unavailableText = value; Invalidate(); }
        }

        public bool Selected {
            get { return _selected; }
            set {
                if (_selected == value)
                    return;
                _selected = value;
                AccessibleDescription = value ? "selected" : null;
                Invalidate();
            }
        }

        /// <summary>False when this target cannot be used right now (e.g. no second screen).</summary>
        public bool Available {
            get { return _available; }
            set {
                if (_available == value)
                    return;
                _available = value;
                Cursor = value ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        int Px(float logical) {
            return (int)Math.Round(logical * DeviceDpi / 96f);
        }

        #region Input

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e) {
            if (e.Button == MouseButtons.Left) {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e) {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnClick(EventArgs e) {
            base.OnClick(e);
            Pick();
        }

        protected override bool IsInputKey(Keys keyData) {
            return keyData == Keys.Space || base.IsInputKey(keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e) {
            if (e.KeyCode == Keys.Space) {
                e.Handled = true;
                Pick();
            }
            base.OnKeyUp(e);
        }

        private void Pick() {
            if (_available)
                Picked?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        #endregion

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            bool dark = ThemeManager.IsDark;
            g.Clear(Parent?.BackColor ?? ThemeManager.WindowBackground);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Px(8);
            var accent = ThemeManager.AccentColor;

            var fill = Fluent.CardBackground;
            if (_selected)
                fill = Fluent.Mix(fill, accent, dark ? 0.16f : 0.07f);
            Fluent.FillRound(g, fill, r, radius);
            if (_available && !_selected && (_hover || _pressed))
                Fluent.FillRound(g, Fluent.Overlay(_pressed ? 2 : 1), r, radius);

            if (_selected)
                Fluent.StrokeRound(g, Fluent.AccentStrong, Px(2), r, radius);
            else
                Fluent.StrokeRound(g, Fluent.CardBorder, 1f, r, radius);
            if (Focused && ShowFocusCues)
                Fluent.StrokeRound(g, ThemeManager.TextColor, Px(2), RectangleF.Inflate(r, -Px(3), -Px(3)), radius - Px(3));

            int pad = Px(12);
            var art = new RectangleF(pad, pad, Width - pad * 2, Px(52));
            if (_art == Art.Tv)
                Fluent.DrawTvArt(g, art, _available);
            else
                Fluent.DrawPipArt(g, art, _available);

            //Selection check badge
            if (_selected) {
                float d = Px(20);
                var badge = new RectangleF(Width - pad - d + Px(4), pad - Px(4), d, d);
                using (var brush = new SolidBrush(Fluent.AccentStrong))
                    g.FillEllipse(brush, badge);
                Fluent.DrawGlyph(g, FluentGlyph.Check, RectangleF.Inflate(badge, -Px(3), -Px(3)), dark ? Color.Black : Color.White);
            }

            int y = (int)art.Bottom + Px(10);
            var titleColor = _available ? ThemeManager.TextColor : Fluent.TertiaryText;
            using (var titleFont = new Font("Segoe UI Semibold", 10.5f)) {
                var titleBounds = new Rectangle(pad, y, Width - pad * 2, titleFont.Height + Px(2));
                TextRenderer.DrawText(g, Text, titleFont, titleBounds, titleColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                y = titleBounds.Bottom + Px(2);
            }

            var description = _available ? _description : (_unavailableText ?? _description);
            if (!string.IsNullOrEmpty(description)) {
                using (var small = new Font("Segoe UI", 8.75f)) {
                    var bounds = new Rectangle(pad, y, Width - pad * 2, Height - y - Px(8));
                    TextRenderer.DrawText(g, description, small, bounds, Fluent.SecondaryText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }

    }

}
