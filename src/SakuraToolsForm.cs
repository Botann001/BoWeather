using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// Sakura Tools panel, opened from the Control Center's feature button in Sakura weather.
    /// For now it only has "+ Cat"; the Sakura tools come here later.
    /// </summary>
    public class SakuraToolsForm : Form
    {
        private const int PAD = 16;
        private readonly bool _dark, _isId;
        private Rectangle _closeRect;
        private bool _hoverClose, _dragging;
        private Point _dragCursor, _dragForm;
        private readonly CharacterButtons _charButtons;
        private readonly CatButton _catButton;
        private readonly Timer _spriteTimer;

        private readonly Font _titleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _subFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _howFont = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);

        public SakuraToolsForm(bool isDarkMode, bool isIndonesian)
        {
            _dark = isDarkMode;
            _isId = isIndonesian;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Size = new Size(440, 260);
            BackColor = _dark ? Color.FromArgb(26, 18, 26) : Color.FromArgb(255, 246, 250);
            Opacity = 0.97;
            using (GraphicsPath path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 24f))
            {
                Region = new Region(path);
            }
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + (screen.Height - Height) / 2);
            int w = ClientSize.Width;
            _closeRect = new Rectangle(w - PAD - 26, 16, 26, 26);
            _charButtons = new CharacterButtons(new Rectangle(PAD, 74, w - PAD * 2, 64), false);
            _catButton = new CatButton(new Rectangle(PAD, _charButtons.Rect.Bottom + 10, w - PAD * 2, 52));
            CatSprites.PreloadAsync();
            _spriteTimer = _charButtons.StartSpriteTimer(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = ClientSize.Width, h = ClientSize.Height;
            Color textMain = _dark ? Color.White : Color.FromArgb(42, 22, 34);
            Color textSub = _dark ? Color.FromArgb(240, 200, 220) : Color.FromArgb(130, 80, 104);
            Color textMuted = _dark ? Color.FromArgb(205, 170, 190) : Color.FromArgb(140, 105, 124);
            Color accent = Color.FromArgb(240, 130, 170);

            using (GraphicsPath formPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 24f))
            {
                Color top = _dark ? Color.FromArgb(250, 40, 24, 36) : Color.FromArgb(250, 255, 246, 250);
                Color bot = _dark ? Color.FromArgb(252, 18, 12, 18) : Color.FromArgb(252, 248, 228, 238);
                using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), top, bot)) g.FillPath(bg, formPath);
                using (Pen border = new Pen(Color.FromArgb(_dark ? 90 : 120, 240, 140, 180), 1.2f)) g.DrawPath(border, formPath);
            }

            VectorIcons.DrawIcon(g, "sakura", PAD + 20, 36, 26f, accent);
            using (SolidBrush tb = new SolidBrush(textMain)) g.DrawString(_isId ? "Alat Sakura" : "Sakura Tools", _titleFont, tb, PAD + 44, 14);
            using (SolidBrush sb = new SolidBrush(textSub))
            {
                g.DrawString(_isId ? "Teman kecil di bawah kelopak sakura." : "A little friend under the falling petals.", _subFont, sb, PAD + 44, 36);
            }
            if (_hoverClose)
            {
                using (GraphicsPath cp = VectorIcons.CreateRoundedRect(_closeRect, 13f))
                using (SolidBrush ch = new SolidBrush(Color.FromArgb(_dark ? 60 : 30, _dark ? 255 : 0, _dark ? 255 : 0, _dark ? 255 : 0)))
                {
                    g.FillPath(ch, cp);
                }
            }
            using (Pen xp = new Pen(_hoverClose ? textMain : textSub, 1.8f))
            {
                xp.StartCap = LineCap.Round; xp.EndCap = LineCap.Round;
                g.DrawLine(xp, _closeRect.X + 8, _closeRect.Y + 8, _closeRect.Right - 8, _closeRect.Bottom - 8);
                g.DrawLine(xp, _closeRect.Right - 8, _closeRect.Y + 8, _closeRect.X + 8, _closeRect.Bottom - 8);
            }

            _charButtons.Paint(g, _dark, _isId, textMain, textSub, textMuted, accent);
            _catButton.Paint(g, _dark, _isId, textMain, textSub, textMuted, accent);

            using (SolidBrush fb = new SolidBrush(textMuted))
            {
                StringFormat fc = new StringFormat();
                fc.Alignment = StringAlignment.Center;
                g.DrawString(_isId ? "Klik kanan karakter untuk ganti penampilan atau menyuruhnya pulang" : "Right-click a character to customize or send them home", _howFont, fb, new RectangleF(PAD, h - 30, w - PAD * 2, 18), fc);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_closeRect.Contains(e.Location)) { Close(); return; }
            if (_charButtons.MouseDown(e.Location)) { Invalidate(); return; }
            if (_catButton.MouseDown(e.Location)) { Invalidate(); return; }
            if (e.Y < _charButtons.Rect.Top)
            {
                _dragging = true;
                _dragCursor = Cursor.Position;
                _dragForm = Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                Point c = Cursor.Position;
                Location = new Point(_dragForm.X + c.X - _dragCursor.X, _dragForm.Y + c.Y - _dragCursor.Y);
                return;
            }
            bool hc = _closeRect.Contains(e.Location);
            bool changed = _charButtons.MouseMove(e.Location) | _catButton.MouseMove(e.Location);
            if (hc != _hoverClose || changed) { _hoverClose = hc; Invalidate(); }
            Cursor want = (hc || _charButtons.Clickable || _catButton.Clickable) ? Cursors.Hand : Cursors.Default;
            if (Cursor != want) Cursor = want;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverClose = false;
            _charButtons.MouseLeave();
            _catButton.MouseLeave();
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _spriteTimer.Stop();
                _spriteTimer.Dispose();
                Region r = Region;
                Region = null;
                if (r != null) r.Dispose();
                _titleFont.Dispose(); _subFont.Dispose(); _howFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
