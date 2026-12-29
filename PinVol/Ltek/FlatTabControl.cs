using System;
using System.Drawing;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): a TabControl that can drop the 3-D frame around its pages. With Flat on, the page fills
    // everything under the tab row (the control's own frame is covered), so choosing a tab just swaps what is
    // shown below it. The tab row itself is drawn by UIWin (UIWin.Theme.cs). With Flat off it is the ordinary
    // TabControl.
    public class FlatTabControl : TabControl
    {
        public bool Flat { get; set; }

        // where the pages go: the TabControl sizes its pages from this
        public override Rectangle DisplayRectangle
        {
            get
            {
                Rectangle r = base.DisplayRectangle;
                if (!Flat)
                    return r;
                Rectangle cr = ClientRectangle;
                int top = Math.Max(0, r.Top - 3);       // just under the tab row, not under its frame
                return new Rectangle(cr.Left, top, cr.Width, Math.Max(0, cr.Height - top));
            }
        }
    }
}
