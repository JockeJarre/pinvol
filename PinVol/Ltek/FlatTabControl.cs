using System;
using System.Drawing;
using System.Windows.Forms;

namespace PinVol
{
    // PinVol (Ltek): a TabControl that can drop the 3-D look. With Flat on, the page fills everything under the
    // tab row (the control's own frame is covered), and the tab row is painted by the owner of the control
    // (PaintTabs) as separate buttons, so choosing a tab just swaps what is shown below it. With Flat off it
    // is the ordinary TabControl.
    public class FlatTabControl : TabControl
    {
        bool flat;
        int hover = -1;

        // painted over a plain background: draw the tab buttons (use GetTabRect for where they are)
        public event Action<Graphics> PaintTabs;

        public bool Flat
        {
            get { return flat; }
            set
            {
                flat = value;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, value);
                Invalidate();
            }
        }

        // the tab the mouse is over, -1 if none
        public int HoverIndex { get { return hover; } }

        // where the pages go: the TabControl sizes its pages from this
        public override Rectangle DisplayRectangle
        {
            get
            {
                Rectangle r = base.DisplayRectangle;
                if (!flat)
                    return r;
                Rectangle cr = ClientRectangle;
                // under the tab buttons, with a little space so their bottom edges show
                int top = Math.Max(0, r.Top - 3);
                if (IsHandleCreated && TabCount > 0)
                {
                    int bottom = 0;
                    for (int i = 0; i < TabCount; i++)
                        bottom = Math.Max(bottom, GetTabRect(i).Bottom);
                    top = bottom + Font.Height / 2;
                }
                return new Rectangle(cr.Left, top, cr.Width, Math.Max(0, cr.Height - top));
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            if (!flat)
            {
                base.OnPaintBackground(pevent);
                return;
            }
            Color back = Parent != null ? Parent.BackColor : SystemColors.Control;
            using (var b = new SolidBrush(back))
                pevent.Graphics.FillRectangle(b, ClientRectangle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (flat)
            {
                Action<Graphics> h = PaintTabs;
                if (h != null)
                    h(e.Graphics);
            }
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            if (flat)
                Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!flat)
                return;
            int now = -1;
            for (int i = 0; i < TabCount; i++)
                if (GetTabRect(i).Contains(e.Location))
                {
                    now = i;
                    break;
                }
            if (now != hover)
            {
                hover = now;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (flat && hover != -1)
            {
                hover = -1;
                Invalidate();
            }
        }
    }
}
