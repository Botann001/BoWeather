using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// The "+ Cat" row shown at the bottom of every tool panel. The panel gives it a rectangle and forwards
    /// paint and mouse events; adding goes through <see cref="CatManager.RequestAdd"/> (the main monitor).
    /// </summary>
    internal class CatButton
    {
        public Rectangle Rect;
        private bool _hover;
        private int _lastCount = -1;

        public CatButton(Rectangle rect) { Rect = rect; }

        public static bool CanAdd
        {
            get { return CatManager.RequestAdd != null && CatManager.TotalCats < CatManager.MaxCats && CatSprites.IsAvailable; }
        }

        public bool Hover { get { return _hover; } }
        public bool Clickable { get { return _hover && CanAdd; } }

        /// <summary>True if the panel should repaint (hover changed, or the cat came / went).</summary>
        public bool MouseMove(Point p)
        {
            bool h = Rect.Contains(p);
            bool changed = h != _hover || _lastCount != CatManager.TotalCats;
            _hover = h;
            return changed;
        }

        public void MouseLeave() { _hover = false; }

        /// <summary>True if the click was on the button (the cat is added when there is none yet).</summary>
        public bool MouseDown(Point p)
        {
            if (!Rect.Contains(p)) return false;
            if (CanAdd) CatManager.RequestAdd();
            return true;
        }

        public void Paint(Graphics g, bool dark, bool isId, Color textMain, Color textSub, Color textMuted, Color accent)
        {
            int count = CatManager.TotalCats;
            _lastCount = count;
            bool can = CanAdd;
            bool hover = _hover && can;
            Color bg = dark
                ? (hover ? Color.FromArgb(190, 44, 50, 64) : Color.FromArgb(115, 28, 32, 44))
                : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255));
            if (!can) bg = Color.FromArgb(bg.A / 2, bg);
            Color border = dark ? Color.FromArgb(hover ? 120 : 40, 210, 210, 230) : Color.FromArgb(hover ? 150 : 65, 130, 140, 170);
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(Rect, 16f))
            {
                using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, tp);
                using (Pen p = new Pen(border, 1.1f)) g.DrawPath(p, tp);
            }

            // The cat sitting in the icon spot
            RectangleF icon = new RectangleF(Rect.X + 10, Rect.Y + 5, 40, Rect.Height - 10);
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

            Font name = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
            Font small = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
            try
            {
                string title = (isId ? "+ Kucing" : "+ Cat") + " (" + count + "/" + CatManager.MaxCats + ")";
                using (SolidBrush nb = new SolidBrush(can ? textMain : textMuted)) g.DrawString(title, name, nb, Rect.X + 58, Rect.Y + 7);
                string sub = count > 0
                    ? (isId ? "Sudah ada. Klik kanan kucing untuk menyuruhnya pulang." : "Already out. Right-click the cat to send it home.")
                    : (isId ? "Jalan-jalan di taskbar, di semua cuaca" : "Strolls along the taskbar, in every weather");
                using (SolidBrush sb = new SolidBrush(textSub)) g.DrawString(sub, small, sb, Rect.X + 58, Rect.Y + Rect.Height - 22);
            }
            finally { name.Dispose(); small.Dispose(); }
        }
    }
}
