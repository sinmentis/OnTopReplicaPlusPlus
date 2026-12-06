using System;

namespace OnTopReplica {
    partial class MainForm {

        private void MainForm_LanguageChanged(object sender, EventArgs e) {
            ApplyMenuStrings();
            ThumbnailPanel.Localize();
            if (_trayIcon != null)
                _trayIcon.Localize();
        }

        /// <summary>
        /// Re-applies the strings the designer assigns, after the interface language changed.
        /// </summary>
        private void ApplyMenuStrings() {
            this.menuContextWindows.Text = global::OnTopReplica.Strings.MenuWindows;
            this.menuContextWindows.ToolTipText = global::OnTopReplica.Strings.MenuWindowsTT;
            this.noneToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuWindowsNone;
            this.switchToWindowToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuSwitch;
            this.switchToWindowToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuSwitchTT;
            this.selectRegionToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuRegion;
            this.selectRegionToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuRegionTT;
            this.savedRegionsToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuSavedRegions;
            this.advancedToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuAdvanced;
            this.clickForwardingToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuClickForwarding;
            this.clickForwardingToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuClickForwardingTT;
            this.clickThroughToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuClickThrough;
            this.clickThroughToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuClickThroughTT;
            this.groupSwitchModeToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuGroupSwitch;
            this.groupSwitchModeToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuGroupSwitchTT;
            this.restoreLastClonedWindowToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuRestoreLast;
            this.restoreLastClonedWindowToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuRestoreLastTT;
            this.menuContextOpacity.Text = global::OnTopReplica.Strings.MenuOpacity;
            this.toolStripMenuItem1.Text = global::OnTopReplica.Strings.MenuOp100;
            this.toolStripMenuItem1.ToolTipText = global::OnTopReplica.Strings.MenuOp100TT;
            this.toolStripMenuItem2.Text = global::OnTopReplica.Strings.MenuOp75;
            this.toolStripMenuItem2.ToolTipText = global::OnTopReplica.Strings.MenuOp75TT;
            this.toolStripMenuItem3.Text = global::OnTopReplica.Strings.MenuOp50;
            this.toolStripMenuItem3.ToolTipText = global::OnTopReplica.Strings.MenuOp50TT;
            this.toolStripMenuItem4.Text = global::OnTopReplica.Strings.MenuOp25;
            this.toolStripMenuItem4.ToolTipText = global::OnTopReplica.Strings.MenuOp25TT;
            this.resizeToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuResize;
            this.doubleToolStripMenuItem1.Text = global::OnTopReplica.Strings.MenuFitDouble;
            this.fitToWindowToolStripMenuItem1.Text = global::OnTopReplica.Strings.MenuFitOriginal;
            this.halfToolStripMenuItem1.Text = global::OnTopReplica.Strings.MenuFitHalf;
            this.quarterToolStripMenuItem1.Text = global::OnTopReplica.Strings.MenuFitQuarter;
            this.fullscreenToolStripMenuItem1.Text = global::OnTopReplica.Strings.MenuFitFullscreen;
            this.restorePositionAndSizeToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuRecall;
            this.restorePositionAndSizeToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuRecallTT;
            this.dockToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosition;
            this.dockToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuPositionTT;
            this.disabledToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosDisabled;
            this.topLeftToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosTopLeft;
            this.topRightToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosTopRight;
            this.centerToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosCenter;
            this.bottomLeftToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosBottomLeft;
            this.bottomRightToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuPosBottomRight;
            this.chromeToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuChrome;
            this.chromeToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuChromeTT;
            this.restoreToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuRestore;
            this.restoreToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuRestoreTT;
            this.reduceToIconToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuReduce;
            this.reduceToIconToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuReduceTT;
            this.trayIconToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuTrayIcon;
            this.trayIconToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuTrayIconTT;
            this.themeToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuTheme;
            this.themeSystemToolStripMenuItem.Text = global::OnTopReplica.Strings.SettingsThemeSystem;
            this.themeLightToolStripMenuItem.Text = global::OnTopReplica.Strings.SettingsThemeLight;
            this.themeDarkToolStripMenuItem.Text = global::OnTopReplica.Strings.SettingsThemeDark;
            this.settingsToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuSettings;
            this.settingsToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuSettingsTT;
            this.aboutToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuAbout;
            this.aboutToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuAboutTT;
            this.menuContextClose.Text = global::OnTopReplica.Strings.MenuClose;
            this.fullOpacityToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuOpacity;
            this.fullSelectWindowToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuWindows;
            this.fullSelectWindowToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuWindowsTT;
            this.modeToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuMode;
            this.menuModeStandardToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuModeStandard;
            this.menuModeFullscreenToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuModeFullscreen;
            this.menuModeAllScreensToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuModeAllScreens;
            this.enableClickthroughToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuClickThrough;
            this.enableClickthroughToolStripMenuItem.ToolTipText = global::OnTopReplica.Strings.MenuClickThroughTT;
            this.fullExitToolStripMenuItem.Text = global::OnTopReplica.Strings.MenuQuitFullscreen;
        }

    }
}
