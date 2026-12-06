using System;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

namespace OnTopReplica {
    /// <summary>
    /// EventArgs structure for clicks on a cloned window.
    /// </summary>
	public class CloneClickEventArgs : EventArgs {

		public Point ClientClickLocation { get; set; }

		public bool IsDoubleClick { get; set; }

        public MouseButtons Buttons { get; set; }

		public CloneClickEventArgs(Point location, MouseButtons buttons) {
			ClientClickLocation = location;
            Buttons = buttons;
			IsDoubleClick = false;
		}

		public CloneClickEventArgs(Point location, MouseButtons buttons, bool doubleClick) {
			ClientClickLocation = location;
            Buttons = buttons;
			IsDoubleClick = doubleClick;
		}

	}

    /// <summary>
    /// EventArgs structure for mouse wheel rotation on a cloned window.
    /// </summary>
    public class CloneWheelEventArgs : EventArgs {

        /// <summary>Cursor location expressed in client coordinates of the cloned window.</summary>
        public Point ClientLocation { get; private set; }

        /// <summary>Wheel rotation, in multiples of 120 (WHEEL_DELTA).</summary>
        public int Delta { get; private set; }

        public CloneWheelEventArgs(Point location, int delta) {
            ClientLocation = location;
            Delta = delta;
        }

    }
}
