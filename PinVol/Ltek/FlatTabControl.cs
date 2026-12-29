using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): a TabControl that can drop the 3-D frame around its pages. With Flat on, the page fills
    // everything under the tab row, so choosing a tab just swaps what is shown below it. The tab row itself is
    // drawn by UIWin (UIWin.Theme.cs). With Flat off it is the ordinary TabControl.
    public class FlatTabControl : TabControl
    {
        const int TCM_ADJUSTRECT = 0x1328;

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        public bool Flat { get; set; }

        protected override void WndProc(ref Message m)
        {
            if (Flat && m.Msg == TCM_ADJUSTRECT && m.WParam == IntPtr.Zero)
            {
                // the display area: what the control works out, but out to the edges on the left, right and bottom
                base.WndProc(ref m);
                RECT rc = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                Rectangle cr = ClientRectangle;
                rc.Left = cr.Left;
                rc.Right = cr.Right;
                rc.Bottom = cr.Bottom;
                Marshal.StructureToPtr(rc, m.LParam, true);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
