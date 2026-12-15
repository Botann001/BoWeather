using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// The "+ Cat" and "+ Box" row shown at the bottom of every tool panel. The panel gives it a rectangle and forwards
    /// paint and mouse events; adding goes through <see cref="CatManager.RequestAdd"/> / <see cref="CatManager.RequestAddBox"/>.
    /// </summary>
    internal class CatButton
    {
        public Rectangle Rect;
        private bool _hoverCat;
        private bool _hoverBox;
        private int _lastCount = -1;
        private int _lastBoxCount = -1;

        public CatButton(Rectangle rect) { Rect = rect; }

        private Rectangle CatRect
        {
            get
            {
                int boxW = Math.Min(92, Math.Max(74, Rect.Width / 4));
                return new Rectangle(Rect.X, Rect.Y, Math.Max(120, Rect.Width - boxW - 6), Rect.Height);
            }
        }

        private Rectangle BoxRect
        {
            get
            {
                Rectangle cr = CatRect;
                return new Rectangle(cr.Right + 6, Rect.Y, Math.Max(60, Rect.Right - (cr.Right + 6)), Rect.Height);
            }
        }

        public static bool CanAdd
        {
            get { return CatManager.RequestAdd != null && CatManager.TotalCats < CatManager.MaxCats && CatSprites.IsAvailable; }
        }

        public static bool CanAddBox
        {
            get { return CatManager.RequestAddBox != null && CatManager.TotalBoxes < CatManager.MaxBoxes && CatSprites.IsAvailable; }
        }

        public bool Hover { get { return _hoverCat || _hoverBox; } }
        public bool Clickable { get { return (_hoverCat && CanAdd) || (_hoverBox && CanAddBox); } }

        /// <summary>True if the panel should repaint (hover changed, or the cat / box came / went).</summary>
        public bool MouseMove(Point p)
        {
            bool hc = CatRect.Contains(p);
            bool hb = BoxRect.Contains(p);
            bool changed = hc != _hoverCat || hb != _hoverBox || _lastCount != CatManager.TotalCats || _lastBoxCount != CatManager.TotalBoxes;
            _hoverCat = hc;
            _hoverBox = hb;
            return changed;
        }

        public void MouseLeave() { _hoverCat = false; _hoverBox = false; }

        /// <summary>True if the click was on either "+ Cat" or "+ Box".</summary>
        public bool MouseDown(Point p)
        {
            if (CatRect.Contains(p))
            {
                if (CanAdd) CatManager.RequestAdd();
                return true;
            }
            if (BoxRect.Contains(p))
            {
                if (CanAddBox) CatManager.RequestAddBox();
                return true;
            }
            return false;
        }

        public void Paint(Graphics g, bool dark, bool isId, Color textMain, Color textSub, Color textMuted, Color accent)
        {
            int count = CatManager.TotalCats;
            int boxCount = CatManager.TotalBoxes;
            _lastCount = count;
            _lastBoxCount = boxCount;

            Rectangle cr = CatRect;
            Rectangle br = BoxRect;

            // 1. Left pill: + Cat
            bool can = CanAdd;
            bool hover = _hoverCat && can;
            Color bg = dark
                ? (hover ? Color.FromArgb(190, 44, 50, 64) : Color.FromArgb(115, 28, 32, 44))
                : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255));
            if (!can) bg = Color.FromArgb(bg.A / 2, bg);
            Color border = dark ? Color.FromArgb(hover ? 120 : 40, 210, 210, 230) : Color.FromArgb(hover ? 150 : 65, 130, 140, 170);
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(cr, 16f))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, tp);
                using (Pen p = new Pen(border, 1.1f)) g.DrawPath(p, tp);
            }

            RectangleF icon = new RectangleF(cr.X + 8, cr.Y + 5, 38, cr.Height - 10);
            CatSprites s = CatSprites.TryGetLoaded();
            CharacterFrame f = s != null ? s.Pose("idle_1", 1) : null;
            if (f != null)
            {
                float sc = Math.Min(icon.Height / f.Image.Height, icon.Width / f.Image.Width);
                GraphicsState st = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(f.Image, icon.X + (icon.Width - f.Image.Width * sc) / 2f, icon.Bottom - f.Image.Height * sc, f.Image.Width * sc, f.Image.Height * sc);
                g.Restore(st);
            }
            else
            {
                CatSprites.PreloadAsync();
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(150, 120, 122, 132)))
                {
                    float cx = icon.X + icon.Width / 2f, cy = icon.Y + icon.Height * 0.55f;
                    g.FillEllipse(cb, cx - 12, cy - 10, 24, 20);
                    g.FillPolygon(cb, new PointF[] { new PointF(cx - 11, cy - 4), new PointF(cx - 9, cy - 16), new PointF(cx - 2, cy - 8) });
                    g.FillPolygon(cb, new PointF[] { new PointF(cx + 11, cy - 4), new PointF(cx + 9, cy - 16), new PointF(cx + 2, cy - 8) });
                }
            }

            // 2. Right pill: + Box (cardboard box for the cat)
            bool canBox = CanAddBox;
            bool hoverBox = _hoverBox && canBox;
            Color bgBox = dark
                ? (hoverBox ? Color.FromArgb(190, 56, 48, 40) : Color.FromArgb(115, 34, 30, 32))
                : (hoverBox ? Color.FromArgb(245, 255, 250, 244) : Color.FromArgb(185, 255, 252, 248));
            if (!canBox) bgBox = Color.FromArgb(bgBox.A / 2, bgBox);
            Color borderBox = dark
                ? Color.FromArgb(hoverBox ? 140 : 48, 224, 186, 140)
                : Color.FromArgb(hoverBox ? 160 : 75, 168, 126, 86);
            using (GraphicsPath bp = VectorIcons.CreateRoundedRect(br, 14f))
            {
                using (SolidBrush b = new SolidBrush(bgBox)) g.FillPath(b, bp);
                using (Pen p = new Pen(borderBox, 1.1f)) g.DrawPath(p, bp);
            }

            RectangleF bIcon = new RectangleF(br.X + 8, br.Y + 4, br.Width - 16, Math.Max(18, br.Height - 24));
            CharacterFrame bf = s != null ? (s.Pose("box_sit", 1) ?? s.Pose("box", 1) ?? s.Pose("box_empty", 1)) : null;
            if (bf != null)
            {
                float bsc = Math.Min(bIcon.Height / bf.Image.Height, bIcon.Width / bf.Image.Width);
                GraphicsState bst = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bf.Image, bIcon.X + (bIcon.Width - bf.Image.Width * bsc) / 2f, bIcon.Bottom - bf.Image.Height * bsc, bf.Image.Width * bsc, bf.Image.Height * bsc);
                g.Restore(bst);
            }
            else
            {
                using (SolidBrush kb = new SolidBrush(Color.FromArgb(190, 198, 152, 104)))
                using (Pen kp = new Pen(Color.FromArgb(190, 118, 82, 48), 1.1f))
                {
                    float bx = bIcon.X + bIcon.Width * 0.5f - 10f, by = bIcon.Bottom - 15f;
                    g.FillRectangle(kb, bx, by, 20f, 13f);
                    g.DrawRectangle(kp, bx, by, 20f, 13f);
                }
            }

            Font name = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            Font small = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel);
            Font boxFont = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Pixel);
            try
            {
                string title = (isId ? "+ Kucing" : "+ Cat") + " (" + count + "/" + CatManager.MaxCats + ")";
                using (SolidBrush nb = new SolidBrush(can ? textMain : textMuted)) g.DrawString(title, name, nb, cr.X + 52, cr.Y + 7);
                string sub = count > 0
                    ? (isId ? "Klik kanan untuk pulang" : "Right-click to send home")
                    : (isId ? "Aktif di semua cuaca" : "Active in every weather");
                using (SolidBrush sb = new SolidBrush(textSub)) g.DrawString(sub, small, sb, cr.X + 52, cr.Y + cr.Height - 21);

                string boxLabel = boxCount > 0 ? (isId ? "Kardus ✓" : "Box ✓") : (isId ? "+ Kardus" : "+ Box");
                using (SolidBrush bb = new SolidBrush(canBox ? textMain : textMuted))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString(boxLabel, boxFont, bb, new RectangleF(br.X + 2, br.Bottom - 18, br.Width - 4, 16), sf);
                }
            }
            finally { name.Dispose(); small.Dispose(); boxFont.Dispose(); }
        }
    }
}
