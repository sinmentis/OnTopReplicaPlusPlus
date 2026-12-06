using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using OnTopReplica.Properties;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// About box: name, version, attribution to the original projects, license and links.
    /// </summary>
    sealed class AboutForm : Form {

        readonly Label _name;
        readonly Label _version;
        readonly Label _tagline;
        readonly Label _attribution;
        readonly LinkLabel _projectLink;
        readonly LinkLabel _updatesLink;
        readonly LinkLabel _licenseLink;
        readonly LinkLabel _creditsLink;
        readonly Button _close;

        public AboutForm() {
            Icon = Resources.new_flat_icon;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = new Font("Segoe UI", 9.75f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            const int width = 380;
            var layout = new FlowLayoutPanel {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(20, 18, 20, 16)
            };

            _name = new Label { AutoSize = true, Text = "OnTopReplicaPlusPlus", Font = new Font("Segoe UI Semibold", 15f), Margin = new Padding(0) };
            _version = new Label { AutoSize = true, Margin = new Padding(1, 0, 0, 12) };
            _tagline = new Label { AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, 12) };
            _attribution = new Label { AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, 14) };

            _projectLink = NewLink(AppStrings.ApplicationWebsite);
            _updatesLink = NewLink(AppStrings.UpdateFeed);
            _licenseLink = NewLink(AppStrings.MsRlLicenseLink);
            _creditsLink = NewLink(null);
            _creditsLink.LinkClicked += (s, e) => {
                var path = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "CREDITS.txt");
                if (File.Exists(path))
                    Shell.Execute(path);
            };

            _close = new Button { AutoSize = true, MinimumSize = new Size(88, 30), Anchor = AnchorStyles.Right, Margin = new Padding(0, 16, 0, 0), DialogResult = DialogResult.OK };
            var buttonRow = new Panel { Width = width, Height = 0, AutoSize = true, Margin = new Padding(0) };
            buttonRow.Controls.Add(_close);
            AcceptButton = _close;
            CancelButton = _close;

            layout.Controls.AddRange(new Control[] {
                _name, _version, _tagline, _attribution,
                _projectLink, _updatesLink, _licenseLink, _creditsLink,
                buttonRow
            });
            var hero = LoadHero();
            if (hero != null) {
                var outer = new FlowLayoutPanel {
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Padding = Padding.Empty,
                    Margin = Padding.Empty
                };
                int heroWidth = width + layout.Padding.Horizontal;
                outer.Controls.Add(new PictureBox {
                    Image = hero,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Size = new Size(heroWidth, heroWidth * hero.Height / hero.Width),
                    Margin = Padding.Empty
                });
                layout.Margin = Padding.Empty;
                outer.Controls.Add(layout);
                Controls.Add(outer);
            }
            else {
                Controls.Add(layout);
            }

            ApplyStrings();
            Localization.LanguageChanged += Localization_LanguageChanged;
            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
        }

        private static Image LoadHero() {
            try {
                using (var stream = typeof(AboutForm).Assembly.GetManifestResourceStream("OnTopReplica.AboutHero.jpg")) {
                    return stream == null ? null : Image.FromStream(new MemoryStream(ReadAll(stream)));
                }
            }
            catch (Exception) {
                return null;
            }
        }

        private static byte[] ReadAll(Stream stream) {
            using (var copy = new MemoryStream()) {
                stream.CopyTo(copy);
                return copy.ToArray();
            }
        }

        private static LinkLabel NewLink(string url) {
            var link = new LinkLabel {
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6),
                LinkBehavior = LinkBehavior.HoverUnderline
            };
            if (url != null)
                link.LinkClicked += (s, e) => Shell.Execute(url);
            return link;
        }

        protected override void OnLoad(EventArgs e) {
            base.OnLoad(e);
            LayoutCloseButton();
            ThemeManager.ApplyTheme(this);
            _version.ForeColor = ThemeManager.IsDark ? Color.FromArgb(170, 170, 170) : SystemColors.GrayText;
        }

        protected override void OnFormClosed(FormClosedEventArgs e) {
            Localization.LanguageChanged -= Localization_LanguageChanged;
            ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
            base.OnFormClosed(e);
        }

        private void LayoutCloseButton() {
            var row = _close.Parent;
            _close.Location = new Point(row.Width - _close.Width, _close.Margin.Top);
        }

        private void ApplyStrings() {
            Text = Strings.AboutTitle;
            _version.Text = string.Format(Strings.AboutVersion, Application.ProductVersion);
            _tagline.Text = Strings.AboutTagline;
            _attribution.Text = Strings.AboutAttribution;
            _projectLink.Text = Strings.AboutProjectPage;
            _updatesLink.Text = Strings.AboutReleases;
            _licenseLink.Text = Strings.AboutDividerLicense + ": " + Strings.AboutLicenseContent;
            _creditsLink.Text = Strings.AboutCreditsSourcesContent;
            _close.Text = Strings.MenuClose;
            if (IsHandleCreated)
                LayoutCloseButton();
        }

        private void Localization_LanguageChanged(object sender, EventArgs e) {
            ApplyStrings();
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e) {
            ThemeManager.ApplyTheme(this);
            _version.ForeColor = ThemeManager.IsDark ? Color.FromArgb(170, 170, 170) : SystemColors.GrayText;
        }

    }

}
