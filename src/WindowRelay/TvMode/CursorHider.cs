using System;
using System.IO;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Hides the mouse cursor system-wide by replacing every system cursor with a blank one.
    /// </summary>
    /// <remarks>
    /// ShowCursor only affects the calling thread, so it cannot hide the cursor over other
    /// applications (the TV window). A marker file records the hidden state so that a crash
    /// cannot leave the user without a cursor: <see cref="RestoreIfLeftHidden"/> runs at startup.
    /// </remarks>
    static class CursorHider {

        //OCR_* identifiers of every standard system cursor
        static readonly uint[] SystemCursorIds = {
            32512, 32513, 32514, 32515, 32516, 32631, 32640, 32641, 32642, 32643,
            32644, 32645, 32646, 32648, 32649, 32650, 32651, 32671, 32672
        };

        static bool _hidden;

        static string MarkerPath {
            get { return AppPaths.PrivateDataFolderPath == null ? null : Path.Combine(AppPaths.PrivateDataFolderPath, "cursor-hidden.marker"); }
        }

        public static bool IsHidden {
            get { return _hidden; }
        }

        public static void Hide() {
            if (_hidden)
                return;
            _hidden = true;
            WriteMarker(true);

            int width = Math.Max(32, VirtualMouseMethods.GetSystemMetrics(VirtualMouseMethods.SM_CXCURSOR));
            int height = Math.Max(32, VirtualMouseMethods.GetSystemMetrics(VirtualMouseMethods.SM_CYCURSOR));
            int stride = (width + 15) / 16 * 2;
            var andPlane = new byte[stride * height];
            var xorPlane = new byte[stride * height];
            for (int i = 0; i < andPlane.Length; i++)
                andPlane[i] = 0xFF;

            foreach (var id in SystemCursorIds) {
                //SetSystemCursor takes ownership of (and destroys) the handle: one copy per cursor
                var blank = VirtualMouseMethods.CreateCursor(IntPtr.Zero, 0, 0, width, height, andPlane, xorPlane);
                if (blank != IntPtr.Zero)
                    VirtualMouseMethods.SetSystemCursor(blank, id);
            }
        }

        public static void Show() {
            if (!_hidden)
                return;
            _hidden = false;
            ReloadSystemCursors();
            WriteMarker(false);
        }

        /// <summary>
        /// Restores the system cursors if a previous session ended while they were hidden.
        /// </summary>
        public static void RestoreIfLeftHidden() {
            var path = MarkerPath;
            if (path == null || !File.Exists(path))
                return;

            Log.Write("Restoring system cursors hidden by a previous session");
            ReloadSystemCursors();
            WriteMarker(false);
        }

        private static void ReloadSystemCursors() {
            VirtualMouseMethods.SystemParametersInfo(VirtualMouseMethods.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
        }

        private static void WriteMarker(bool hidden) {
            var path = MarkerPath;
            if (path == null)
                return;

            try {
                if (hidden)
                    File.WriteAllText(path, string.Empty);
                else if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex) {
                Log.WriteException("Unable to update the cursor marker file", ex);
            }
        }

    }

}
