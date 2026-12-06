using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OnTopReplica.Theming {

    enum FluentButtonKind {
        /// <summary>Neutral filled button with a hairline border.</summary>
        Standard,
        /// <summary>Primary action, filled with the accent colour.</summary>
        Accent,
        /// <summary>No chrome until hovered (toolbar and icon buttons).</summary>
        Subtle
    }

    /// <summary>
    /// Owner-drawn Windows 11 style button: rounded, themed, with an optional vector glyph.
    /// Derives from <see cref="Control"/> (not Button) so the generic theming leaves it alone.
    /// </summary>
    sealed class FluentButton : Button {

        FluentButtonKind _kind;
        FluentGlyph _glyph;
        Color? _glyphColor;
        bool _hover, _pressed;

        public FluentButton() {
            //Derives from Button (fully owner-drawn) so UI Automation exposes a real, invokable button
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            UseVisualStyleBackColor = false;
            UseMnemonic = false;
            Cursor = Cursors.Default;
            TabStop = true;
        }

        public FluentButtonKind Kind {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        public FluentGlyph Glyph {
            get { return _glyph; }
            set { _glyph = value; Relayout(); }
        }

        /// <summary>Overrides the glyph colour (e.g. red for Stop).</summary>
        public Color? GlyphColor {
            get { return _glyphColor; }
            set { _glyphColor = value; Invalidate(); }
        }

        /// <summary>Text shown as a tooltip (and to screen readers) for glyph-only buttons.</summary>
        public string Tip {
            get { return AccessibleName; }
            set {
                AccessibleName = value;
                if (_toolTip == null)
                    _toolTip = new ToolTip();
                _toolTip.SetToolTip(this, value);
            }
        }
        ToolTip _toolTip;

        protected override void OnTextChanged(EventArgs e) {
            base.OnTextChanged(e);
            Relayout();
        }

        protected override void OnFontChanged(EventArgs e) {
            base.OnFontChanged(e);
            Relayout();
        }

        private void Relayout() {
            Invalidate();
            if (AutoSize)
                Parent?.PerformLayout(this, nameof(Text));
        }

        int Px(float logical) {
            return (int)Math.Round(logical * DeviceDpi / 96f);
        }

        public override Size GetPreferredSize(Size proposedSize) {
            int height = Px(32);
            if (string.IsNullOrEmpty(Text))
                return new Size(height, height);

            var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int width = Px(_glyph == FluentGlyph.None ? 14 : 10) + text.Width + Px(14);
            if (_glyph != FluentGlyph.None)
                width += Px(16 + 8);
            return new Size(Math.Max(width, Px(72)), height);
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

        protected override bool IsInputKey(Keys keyData) {
            return keyData == Keys.Enter || base.IsInputKey(keyData);
        }

        protected override void OnKeyUp(KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter && Enabled) {
                e.Handled = true;
                PerformClick();
            }
            base.OnKeyUp(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        #endregion

        protected override void OnPaintBackground(PaintEventArgs e) {
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics;
            bool dark = ThemeManager.IsDark;
            g.Clear(Parent?.BackColor ?? ThemeManager.WindowBackground);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var r = new RectangleF(0, 0, Width, Height);
            float radius = Px(4);
            Color fill = Color.Empty, border = Color.Empty, text = ThemeManager.TextColor;

            switch (_kind) {
                case FluentButtonKind.Accent:
                    var accent = ThemeManager.AccentColor;
                    if (!Enabled) {
                        fill = dark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(204, 204, 204);
                        text = dark ? Color.FromArgb(140, 140, 140) : Color.FromArgb(250, 250, 250);
                    }
                    else {
                        fill = _pressed ? Fluent.Mix(accent, Color.Black, 0.12f) : _hover ? Fluent.Mix(accent, Color.White, 0.1f) : accent;
                        text = Color.White;
                    }
                    break;

                case FluentButtonKind.Standard:
                    fill = dark
                        ? (_pressed ? Color.FromArgb(39, 39, 39) : _hover ? Color.FromArgb(56, 56, 56) : Color.FromArgb(48, 48, 48))
                        : (_pressed ? Color.FromArgb(243, 243, 243) : _hover ? Color.FromArgb(246, 246, 246) : Color.FromArgb(253, 253, 253));
                    border = dark ? Color.FromArgb(66, 66, 66) : Color.FromArgb(214, 214, 214);
                    if (!Enabled)
                        text = Fluent.TertiaryText;
                    break;

                case FluentButtonKind.Subtle:
                    if (Enabled && (_hover || _pressed))
                        fill = Fluent.Overlay(_pressed ? 2 : 1);
                    if (!Enabled)
                        text = Fluent.TertiaryText;
                    break;
            }

            if (fill != Color.Empty)
                Fluent.FillRound(g, fill, r, radius);
            if (border != Color.Empty)
                Fluent.StrokeRound(g, border, 1f, r, radius);

            if (Focused && ShowFocusCues)
                Fluent.StrokeRound(g, ThemeManager.TextColor, Px(2), RectangleF.Inflate(r, 0, 0), radius + 1);

            //Content: glyph and/or text, centred together
            float glyphSize = Px(16);
            bool hasText = !string.IsNullOrEmpty(Text);
            Size textSize = hasText ? TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine) : Size.Empty;
            float contentWidth = (_glyph != FluentGlyph.None ? glyphSize : 0) + (hasText && _glyph != FluentGlyph.None ? Px(8) : 0) + textSize.Width;
            float x = (Width - contentWidth) / 2f;

            if (_glyph != FluentGlyph.None) {
                var glyphColor = Enabled && _glyphColor.HasValue ? _glyphColor.Value : text;
                Fluent.DrawGlyph(g, _glyph, new RectangleF(x, (Height - glyphSize) / 2f, glyphSize, glyphSize), glyphColor);
                x += glyphSize + (hasText ? Px(8) : 0);
            }
            if (hasText) {
                var bounds = new Rectangle((int)Math.Floor(x), 0, textSize.Width + 2, Height);
                TextRenderer.DrawText(g, Text, Font, bounds, text,
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            }
        }

        protected override void Dispose(bool disposing) {
            if (disposing)
                _toolTip?.Dispose();
            base.Dispose(disposing);
        }

    }

}
