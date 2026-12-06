using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OnTopReplica.Native;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Floating toolbar shown over the chromeless small window while the pointer is on it:
    /// title, optional hint, keep-on-top, more options and close.
    /// </summary>
    /// <remarks>
    /// A separate owned window, because the DWM thumbnail is composed above every child control
    /// of the small window itself.
    /// </remarks>
    sealed class PipOverlay : Form {

        const int WS_EX_NOACTIVATE = 0x08000000;
        const int WS_EX_TOOLWINDOW = 0x00000080;

        [DllImport("user32.dll")]
        static extern bool ReleaseCapture();

        readonly Form _host;
        readonly TableLayoutPanel _layout;
        readonly Label _title, _hint;
        //Tracked separately: Control.Visible reads false while the form itself is hidden
        bool _showHint;

        public PipOverlay(Form host) {
            _host = host;
            SuspendLayout();
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Font = new Font("Segoe UI", 9.75f);
            Owner = host;

            _layout = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                Padding = new Padding(12, 4, 4, 4)
            };
            _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 3; i++)
                _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            _layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _title = new Label {
                Dock = DockStyle.Fill,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Fluent.TitleFont,
                Margin = new Padding(0, 0, 8, 0)
            };
            _hint = new Label {
                Dock = DockStyle.Fill,
                AutoSize = true,
                UseMnemonic = false,
                Font = Fluent.CaptionFont,
                Margin = new Padding(0, 0, 8, 6),
                Visible = false
            };

            PinButton = new FluentButton { Kind = FluentButtonKind.Subtle, Glyph = FluentGlyph.Pin, Size = new Size(32, 32), Margin = new Padding(0) };
            MoreButton = new FluentButton { Kind = FluentButtonKind.Subtle, Glyph = FluentGlyph.More, Size = new Size(32, 32), Margin = new Padding(0) };
            CloseButton = new FluentButton { Kind = FluentButtonKind.Subtle, Glyph = FluentGlyph.Close, Size = new Size(32, 32), Margin = new Padding(0) };

            _layout.Controls.Add(_title, 0, 0);
            _layout.Controls.Add(PinButton, 1, 0);
            _layout.Controls.Add(MoreButton, 2, 0);
            _layout.Controls.Add(CloseButton, 3, 0);
            _layout.Controls.Add(_hint, 0, 1);
            _layout.SetColumnSpan(_hint, 4);
            Controls.Add(_layout);

            //Dragging the title bar area moves the small window, not the overlay
            _title.MouseDown += Drag_MouseDown;
            _hint.MouseDown += Drag_MouseDown;
            _layout.MouseDown += Drag_MouseDown;
            _title.DoubleClick += (s, e) => TitleDoubleClick?.Invoke(this, EventArgs.Empty);

            ResumeLayout(false);
            ApplyTheme();
        }

        public FluentButton PinButton { get; }
        public FluentButton MoreButton { get; }
        public FluentButton CloseButton { get; }

        /// <summary>Raised when the title is double-clicked.</summary>
        public event EventHandler TitleDoubleClick;

        public string Title {
            get { return _title.Text; }
            set { _title.Text = value; }
        }

        /// <summary>One line of guidance under the title; hidden when empty.</summary>
        public string Hint {
            get { return _hint.Text; }
            set {
                _hint.Text = value;
                bool visible = !string.IsNullOrEmpty(value);
                _hint.Visible = visible;
                if (_showHint != visible) {
                    _showHint = visible;
                    if (Visible)
                        PlaceOver(_host);
                }
            }
        }

        public bool Pinned {
            set { PinButton.Glyph = value ? FluentGlyph.PinFilled : FluentGlyph.Pin; PinButton.GlyphColor = value ? Fluent.AccentStrong : (Color?)null; }
        }

        protected override bool ShowWithoutActivation {
            get { return true; }
        }

        protected override CreateParams CreateParams {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            DwmThemeMethods.SetRoundedCorners(Handle);
        }

        /// <summary>Floats the toolbar along the top edge of the given window.</summary>
        public void PlaceOver(Form host) {
            int inset = LogicalToDeviceUnits(6);
            int width = Math.Max(LogicalToDeviceUnits(120), host.Width - inset * 2);
            _layout.Width = width;
            int height = _layout.Padding.Vertical + LogicalToDeviceUnits(32);
            if (_showHint)
                height += _hint.GetPreferredSize(new Size(width - _layout.Padding.Horizontal, 0)).Height + _hint.Margin.Vertical;
            Bounds = new Rectangle(host.Left + inset, host.Top + inset, width, height);
        }

        public void ApplyTheme() {
            BackColor = Fluent.Mix(ThemeManager.WindowBackground, ThemeManager.IsDark ? Color.Black : Color.White, 0.25f);
            _layout.BackColor = BackColor;
            _title.ForeColor = ThemeManager.TextColor;
            _hint.ForeColor = Fluent.SecondaryText;
            foreach (Control c in _layout.Controls)
                c.Invalidate();
        }

        private void Drag_MouseDown(object sender, MouseEventArgs e) {
            if (e.Button != MouseButtons.Left || e.Clicks > 1)
                return;
            ReleaseCapture();
            MessagingMethods.SendMessage(_host.Handle, WM.NCLBUTTONDOWN, new IntPtr(HT.CAPTION), IntPtr.Zero);
        }

    }

}
