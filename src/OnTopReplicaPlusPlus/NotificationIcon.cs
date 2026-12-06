using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using OnTopReplica.Properties;

namespace OnTopReplica {
    /// <summary>
    /// Notification icon that installs itself in the "tray" and manipulates the OnTopReplica main form.
    /// </summary>
    class NotificationIcon : IDisposable {

        public NotificationIcon(MainForm form) {
            Form = form;
            Install();
        }

        public MainForm Form { get; private set; }

        NotifyIcon _taskIcon;
        ContextMenuStrip _contextMenu;

        ToolStripMenuItem _openItem, _windowsItem, _resetItem, _closeItem;

        private void Install() {
            _openItem = new ToolStripMenuItem(null, Resources.icon, TaskIconOpen_click);
            _windowsItem = new ToolStripMenuItem(null, Resources.list) {
                DropDown = Form.MenuWindows
            };
            _resetItem = new ToolStripMenuItem(null, null, TaskIconReset_click);
            _closeItem = new ToolStripMenuItem(null, Resources.close_new, TaskIconExit_click);

            _contextMenu = new ContextMenuStrip();
            _contextMenu.Items.AddRange(new ToolStripItem[] { _openItem, _windowsItem, _resetItem, _closeItem });
            Theming.ThemeManager.ApplyMenuRenderer(_contextMenu);

            _taskIcon = new NotifyIcon {
                Icon = Resources.new_flat_icon,
                Visible = true,
                ContextMenuStrip = _contextMenu
            };
            _taskIcon.DoubleClick += new EventHandler(TaskIcon_doubleclick);

            Localize();
        }

        /// <summary>
        /// Applies the current interface language to the icon and its menu.
        /// </summary>
        public void Localize() {
            _openItem.Text = Strings.MenuOpen;
            _openItem.ToolTipText = Strings.MenuOpenTT;
            _windowsItem.Text = Strings.MenuWindows;
            _windowsItem.ToolTipText = Strings.MenuWindowsTT;
            _resetItem.Text = Strings.MenuReset;
            _resetItem.ToolTipText = Strings.MenuResetTT;
            _closeItem.Text = Strings.MenuClose;
            _closeItem.ToolTipText = Strings.MenuCloseTT;

            if (_taskIcon != null)
                _taskIcon.Text = Strings.ApplicationName;
        }

        #region IDisposable Members

        public void Dispose() {
            //Destroy NotifyIcon
            if (_taskIcon != null) {
                _taskIcon.Visible = false;
                _taskIcon.Dispose();
                _taskIcon = null;
            }
        }

        #endregion

        #region Task Icon events

        void TaskIcon_doubleclick(object sender, EventArgs e) {
            Form.EnsureMainFormVisible();
        }

        private void TaskIconOpen_click(object sender, EventArgs e) {
            Form.EnsureMainFormVisible();
        }

        private void TaskIconReset_click(object sender, EventArgs e) {
            Form.ResetMainFormWithConfirmation();
        }

        private void TaskIconExit_click(object sender, EventArgs e) {
            Form.Close();
        }

        #endregion

    }
}
