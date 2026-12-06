using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.Native;
using OnTopReplica.Properties;
using OnTopReplica.TvMode;

namespace OnTopReplica.SidePanels {

    /// <summary>
    /// Side panel used to send the cloned window to a TV display and pick the TV's audio output.
    /// </summary>
    class TvModePanel : SidePanel {

        readonly ComboBox _comboDisplay;
        readonly ComboBox _comboAudio;
        readonly Label _labelStatus;
        readonly Button _buttonStart;
        readonly Button _buttonStop;

        bool _audioAvailable;
        bool _loading;

        public TvModePanel() {
            _comboDisplay = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            _comboAudio = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            _labelStatus = new Label { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3) };
            _buttonStart = new Button { Text = Strings.TvModeStart, AutoSize = true, Image = Resources.xiao_ok, TextImageRelation = TextImageRelation.ImageBeforeText };
            _buttonStop = new Button { Text = Strings.TvModeStop, AutoSize = true };
            var buttonClose = new Button { Text = Strings.TvModeClose, AutoSize = true };

            var hint = new Label {
                Text = Strings.TvModeHint,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 9, 3, 3),
                ForeColor = SystemColors.GrayText
            };

            var buttons = new FlowLayoutPanel {
                FlowDirection = FlowDirection.RightToLeft,
                AutoSize = true,
                Dock = DockStyle.Fill,
                WrapContents = false
            };
            buttons.Controls.AddRange(new Control[] { buttonClose, _buttonStop, _buttonStart });

            var layout = new TableLayoutPanel {
                ColumnCount = 1,
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(3)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.Controls.Add(new Label { Text = Strings.TvModeDisplay, AutoSize = true });
            layout.Controls.Add(_comboDisplay);
            layout.Controls.Add(new Label { Text = Strings.TvModeAudioDevice, AutoSize = true, Margin = new Padding(3, 9, 3, 0) });
            layout.Controls.Add(_comboAudio);
            layout.Controls.Add(hint);
            layout.Controls.Add(_labelStatus);
            layout.Controls.Add(buttons);
            for (int i = 0; i < layout.Controls.Count; ++i)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var group = new GroupBox {
                Text = Strings.TvModeTitle,
                Dock = DockStyle.Fill
            };
            group.Controls.Add(layout);

            Padding = new Padding(6);
            MinimumSize = new Size(260, 260);
            Size = new Size(300, 340);
            Controls.Add(group);

            //Wrap long labels to the available width
            layout.SizeChanged += (s, e) => {
                var width = Math.Max(100, layout.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 12);
                hint.MaximumSize = new Size(width, 0);
                _labelStatus.MaximumSize = new Size(width, 0);
            };

            _comboDisplay.SelectedIndexChanged += Display_changed;
            _comboAudio.SelectedIndexChanged += Audio_changed;
            _buttonStart.Click += Start_click;
            _buttonStop.Click += Stop_click;
            buttonClose.Click += (s, e) => OnRequestClosing();

            this.FixDefaultFont();
        }

        public override string Title {
            get {
                return Strings.TvModeTitle;
            }
        }

        public override void OnFirstShown(MainForm form) {
            base.OnFirstShown(form);

            _loading = true;
            LoadDisplays();
            LoadAudioDevices();
            _loading = false;
            SelectSavedAudioDevice();

            form.TvController.StateChanged += Controller_StateChanged;
            UpdateState();
        }

        public override void OnClosing(MainForm form) {
            form.TvController.StateChanged -= Controller_StateChanged;
            base.OnClosing(form);
        }

        private void Controller_StateChanged(object sender, EventArgs e) {
            UpdateState();
        }

        #region Lists

        sealed class DisplayItem {
            public Screen Screen;
            public string Text;
            public override string ToString() { return Text; }
        }

        sealed class AudioItem {
            public string Id;
            public string Text;
            public override string ToString() { return Text; }
        }

        private void LoadDisplays() {
            var formScreen = Screen.FromControl(ParentMainForm);
            int index = 1;
            DisplayItem preferred = null;
            DisplayItem fallback = null;

            foreach (var screen in Screen.AllScreens) {
                var b = screen.Bounds;
                var text = string.Format("{0} {1}: {2}×{3}{4}", Strings.TvModeDisplayItem, index++, b.Width, b.Height,
                    screen.Primary ? " (" + Strings.TvModeDisplayPrimary + ")" : string.Empty);
                var item = new DisplayItem { Screen = screen, Text = text };
                _comboDisplay.Items.Add(item);

                bool hostsForm = screen.DeviceName == formScreen.DeviceName;
                if (preferred == null && !screen.Primary && !hostsForm)
                    preferred = item;
                if (fallback == null && !hostsForm)
                    fallback = item;
            }

            var selected = preferred ?? fallback;
            if (selected != null)
                _comboDisplay.SelectedItem = selected;
            else if (_comboDisplay.Items.Count > 0)
                _comboDisplay.SelectedIndex = 0;
        }

        private void LoadAudioDevices() {
            _comboAudio.Items.Add(new AudioItem { Id = string.Empty, Text = Strings.TvModeAudioNone });
            _comboAudio.SelectedIndex = 0;

            _audioAvailable = AudioInterop.IsPerAppRoutingAvailable(out var error);
            if (!_audioAvailable) {
                Log.Write("Per-app audio routing unavailable: {0}", error);
                _comboAudio.Enabled = false;
                return;
            }

            try {
                foreach (var endpoint in AudioInterop.GetRenderEndpoints().OrderBy(ep => ep.Name, StringComparer.CurrentCultureIgnoreCase)) {
                    _comboAudio.Items.Add(new AudioItem { Id = endpoint.Id, Text = endpoint.Name });
                }
            }
            catch (Exception ex) {
                Log.WriteException("Unable to enumerate audio devices", ex);
                _audioAvailable = false;
                _comboAudio.Enabled = false;
            }
        }

        private void SelectSavedAudioDevice() {
            var display = SelectedDisplay;
            if (display == null || !_audioAvailable)
                return;

            var saved = Settings.Default.GetTvAudioDevice(display.DeviceName) ?? string.Empty;
            var item = _comboAudio.Items.Cast<AudioItem>().FirstOrDefault(i => i.Id == saved);

            _loading = true;
            _comboAudio.SelectedItem = item ?? _comboAudio.Items[0];
            _loading = false;
        }

        private Screen SelectedDisplay {
            get {
                return (_comboDisplay.SelectedItem as DisplayItem)?.Screen;
            }
        }

        private string SelectedAudioDevice {
            get {
                var id = (_comboAudio.SelectedItem as AudioItem)?.Id;
                return string.IsNullOrEmpty(id) ? null : id;
            }
        }

        private void Display_changed(object sender, EventArgs e) {
            if (_loading)
                return;
            SelectSavedAudioDevice();
            UpdateState();
        }

        private void Audio_changed(object sender, EventArgs e) {
            if (_loading || SelectedDisplay == null)
                return;

            //Remember the choice per display, including an explicit "do not route"
            Settings.Default.SetTvAudioDevice(SelectedDisplay.DeviceName, SelectedAudioDevice ?? string.Empty);
        }

        #endregion

        private void UpdateState() {
            if (ParentMainForm == null || IsDisposed)
                return;

            var controller = ParentMainForm.TvController;
            bool active = controller.IsActive;

            _buttonStart.Enabled = !active;
            _buttonStop.Enabled = active;
            _comboDisplay.Enabled = !active;
            _comboAudio.Enabled = !active && _audioAvailable;

            string status;
            if (active) {
                status = Strings.TvModeStatusActive;
                if (controller.AudioError != null)
                    status += Environment.NewLine + Strings.TvModeErrorAudio + " " + controller.AudioError;
            }
            else if (Screen.AllScreens.Length < 2) {
                status = Strings.TvModeErrorOneScreen;
            }
            else if (ParentMainForm.CurrentThumbnailWindowHandle == null) {
                status = Strings.TvModeErrorNoWindow;
            }
            else if (!_audioAvailable) {
                status = Strings.TvModeErrorAudioUnavailable;
            }
            else {
                status = Strings.TvModeStatusInactive;
            }
            _labelStatus.Text = status;
        }

        private void Start_click(object sender, EventArgs e) {
            var form = ParentMainForm;
            var display = SelectedDisplay;
            var window = form.CurrentThumbnailWindowHandle;

            if (Screen.AllScreens.Length < 2 || display == null) {
                _labelStatus.Text = Strings.TvModeErrorOneScreen;
                return;
            }
            if (window == null) {
                _labelStatus.Text = Strings.TvModeErrorNoWindow;
                return;
            }

            try {
                form.TvController.Start(new WindowTvSource(window, display), _audioAvailable ? SelectedAudioDevice : null);
            }
            catch (Exception ex) {
                Log.WriteException("Unable to start TV mode", ex);
                _labelStatus.Text = Strings.TvModeErrorStart + " " + ex.Message;
                return;
            }

            if (form.TvController.AudioError != null) {
                //Keep the panel open: the status explains why audio stays on the default device
                return;
            }

            //Leave the whole form to the preview
            OnRequestClosing();
        }

        private void Stop_click(object sender, EventArgs e) {
            ParentMainForm.TvController.Stop();
        }

    }

}
