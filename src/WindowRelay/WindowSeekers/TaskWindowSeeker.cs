using System;
using System.Collections.Generic;
using System.Text;
using OnTopReplica.Native;

namespace OnTopReplica.WindowSeekers {
    /// <summary>
    /// Window seeker that attempts to mimic ALT+TAB behavior in filtering windows to show.
    /// </summary>
    class TaskWindowSeeker : BaseWindowSeeker {
        
        List<WindowHandle> _list = new List<WindowHandle>();

        public override IList<WindowHandle> Windows {
            get {
                return _list;
            }
        }

        public override void Refresh() {
            _list.Clear();

            base.Refresh();
        }

        protected override bool InspectWindow(WindowHandle handle) {
            //Code taken from: http://www.thescarms.com/VBasic/alttab.aspx

            //Reject empty titles
            if (string.IsNullOrEmpty(handle.Title))
                return true;

            //Accept windows that
            // - are visible
            // - do not have a parent
            // - have no owner and are not Tool windows OR
            // - have an owner and are App windows
            if ((long)WindowManagerMethods.GetParent(handle.Handle) == 0) {
                bool hasOwner = (long)WindowManagerMethods.GetWindow(handle.Handle, WindowManagerMethods.GetWindowMode.GW_OWNER) != 0;
                WindowMethods.WindowExStyles exStyle = (WindowMethods.WindowExStyles)WindowMethods.GetWindowLong(handle.Handle, WindowMethods.WindowLong.ExStyle);

                bool appWindow = (exStyle & WindowMethods.WindowExStyles.AppWindow) != 0;
                bool candidate = ((exStyle & WindowMethods.WindowExStyles.ToolWindow) == 0 && !hasOwner) || //unowned non-tool window
                    (appWindow && hasOwner); //owned application window

                //Like modern Alt+Tab: skip windows that never take focus (input panels, overlays) unless they
                //explicitly ask for a taskbar button, and cloaked ones (suspended UWP frames, other desktops)
                if (candidate && (exStyle & WindowMethods.WindowExStyles.NoActivate) != 0 && !appWindow)
                    candidate = false;
                if (candidate && VirtualMouseMethods.IsCloaked(handle.Handle))
                    candidate = false;

                if (candidate)
                    _list.Add(handle);
            }

            return true;
        }
    }
}
