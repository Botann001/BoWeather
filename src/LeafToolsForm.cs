using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// "Autumn Tools" panel, opened from the Control Center in autumn (same style as the
    /// Christmas decorations panel). Picking a tool activates it and closes the panel.
    /// </summary>
    public class LeafToolsForm : Form
    {
        private static readonly LeafTool[] Tools = { LeafTool.Hand, LeafTool.Rake, LeafTool.Shovel, LeafTool.Blower };
        private static readonly string[] NamesEn = { "Hand", "Rake", "Shovel", "Blower" };
        private static readonly string[] NamesId = { "Tangan", "Garu", "Sekop", "Peniup" };
        private static readonly string[] DescEn = { "Normal mouse", "Gather leaves into a pile", "Lift and move a pile", "Blow leaves away" };
        private static readonly string[] DescId = { "Mouse biasa", "Kumpulkan daun jadi tumpukan", "Angkat & pindahkan tumpukan", "Tiup daun beterbangan" };
        private static readonly string[] HowEn =
        {
            "",
            "Hold left click and drag along the bottom of the screen.",
            "Click a pile (or loose leaves), release to drop it.",
            "Hold left click; it blows the way you move."
        };
        private static readonly string[] HowId =
        {
            "",
            "Tahan klik kiri lalu geser di bawah layar.",
            "Klik tumpukan (atau daun), lepas untuk menaruh.",
            "Tahan klik kiri; arah tiup ikut gerakan mouse."
        };

        public static string ToolName(LeafTool tool, bool isId)
        {
            int i = Array.IndexOf(Tools, tool);
            if (i < 0) i = 0;
            return isId ? NamesId[i] : NamesEn[i];
        }

        private const int PAD = 16;
        private readonly bool _dark;
        private readonly bool _isId;
        private readonly Rectangle[] _tileRects = new Rectangle[4];
        private Rectangle _closeRect;
        private int _hover = -1;
        private bool _hoverClose;
        private bool _dragging;
        private Point _dragCursor, _dragForm;

        private CharacterButtons _charButtons;
        private CatButton _catButton;
        private Timer _spriteTimer;
        private readonly Font _titleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);

        private readonly Font _subFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _nameFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _descFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _howFont = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);

        public LeafToolsForm(bool isDarkMode, bool isIndonesian)
        {
            _dark = isDarkMode;
            _isId = isIndonesian;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Size = new Size(440, 572);
            BackColor = _dark ? Color.FromArgb(18, 22, 34) : Color.FromArgb(245, 249, 255);
            Opacity = 0.97;

            using (GraphicsPath path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 24f))
            {
                Region = new Region(path);
            }

            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + (screen.Height - Height) / 2);

            int w = ClientSize.Width;
            _closeRect = new Rectangle(w - PAD - 26, 16, 26, 26);
            int tileW = (w - PAD * 2 - 10) / 2;
            int tileH = 150;
            int top = 74;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2, row = i / 2;
                _tileRects[i] = new Rectangle(PAD + col * (tileW + 10), top + row * (tileH + 10), tileW, tileH);
            }
            _charButtons = new CharacterButtons(new Rectangle(PAD, _tileRects[3].Bottom + 10, w - PAD * 2, 64), false);
            _catButton = new CatButton(new Rectangle(PAD, _charButtons.Rect.Bottom + 10, w - PAD * 2, 52));
            _spriteTimer = _charButtons.StartSpriteTimer(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = ClientSize.Width, h = ClientSize.Height;

            Color textMain = _dark ? Color.White : Color.FromArgb(22, 28, 42);
            Color textSub = _dark ? Color.FromArgb(190, 212, 240) : Color.FromArgb(80, 96, 122);
            Color textMuted = _dark ? Color.FromArgb(160, 180, 210) : Color.FromArgb(100, 115, 140);
            Color accent = Color.FromArgb(234, 120, 40);

            // Body, same glass look as the Christmas panel with a warm autumn border
            using (GraphicsPath formPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 24f))
            {
                Color bgTop = _dark ? Color.FromArgb(250, 26, 24, 30) : Color.FromArgb(250, 255, 250, 244);
                Color bgBot = _dark ? Color.FromArgb(252, 14, 14, 20) : Color.FromArgb(252, 246, 236, 226);
                using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), bgTop, bgBot)) g.FillPath(bg, formPath);
                using (LinearGradientBrush sheen = new LinearGradientBrush(new PointF(0, 0), new PointF(0, 75),
                    Color.FromArgb(_dark ? 36 : 90, 255, 255, 255), Color.Transparent))
                {
                    g.FillRectangle(sheen, 0, 0, w, 75);
                }
                using (Pen border = new Pen(Color.FromArgb(_dark ? 90 : 120, 234, 140, 60), 1.2f)) g.DrawPath(border, formPath);
            }

            // Header: falling-leaf icon, title, subtitle, close
            DrawHeaderLeaves(g, PAD + 20, 38);
            using (SolidBrush tb = new SolidBrush(textMain))
            {
                g.DrawString(_isId ? "Alat Musim Gugur" : "Autumn Tools", _titleFont, tb, PAD + 44, 14);
            }
            using (SolidBrush sb = new SolidBrush(textSub))
            {
                g.DrawString(_isId ? "Kumpulkan, angkat, dan tiup daun di desktop." : "Rake, lift and blow the leaves on your desktop.",
                    _subFont, sb, PAD + 44, 36);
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

            // Tool tiles
            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Near;
            LeafTool current = LeafTools.Current;
            for (int i = 0; i < 4; i++)
            {
                Rectangle r = _tileRects[i];
                bool selected = Tools[i] == current;
                bool hover = i == _hover;

                Color tileBg = _dark
                    ? (selected ? Color.FromArgb(200, 74, 42, 22) : (hover ? Color.FromArgb(190, 44, 46, 58) : Color.FromArgb(115, 30, 32, 44)))
                    : (selected ? Color.FromArgb(255, 255, 236, 218) : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
                Color tileBorder = selected ? accent
                    : (_dark ? Color.FromArgb(hover ? 110 : 40, 234, 170, 120) : Color.FromArgb(hover ? 150 : 70, 200, 150, 110));
                using (GraphicsPath tp = VectorIcons.CreateRoundedRect(r, 16f))
                {
                    using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                    using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
                }

                LeafToolArt.DrawIcon(g, Tools[i], new RectangleF(r.X + r.Width * 0.5f - 34, r.Y + 12, 68, 58), textMain);

                using (SolidBrush nb = new SolidBrush(textMain))
                {
                    g.DrawString(_isId ? NamesId[i] : NamesEn[i], _nameFont, nb, new RectangleF(r.X, r.Y + 76, r.Width, 20), center);
                }
                using (SolidBrush db = new SolidBrush(selected ? textMain : textSub))
                {
                    g.DrawString(_isId ? DescId[i] : DescEn[i], _descFont, db, new RectangleF(r.X + 6, r.Y + 97, r.Width - 12, 18), center);
                }
                string how = _isId ? HowId[i] : HowEn[i];
                if (how.Length > 0)
                {
                    using (SolidBrush hb = new SolidBrush(textMuted))
                    {
                        g.DrawString(how, _howFont, hb, new RectangleF(r.X + 8, r.Y + 116, r.Width - 16, 32), center);
                    }
                }

                if (selected)
                {
                    using (SolidBrush cb = new SolidBrush(accent))
                    {
                        g.FillEllipse(cb, r.Right - 30, r.Y + 10, 20, 20);
                    }
                    using (Pen ck = new Pen(Color.White, 2f))
                    {
                        ck.StartCap = LineCap.Round; ck.EndCap = LineCap.Round;
                        float cx = r.Right - 20, cy = r.Y + 20;
                        g.DrawLines(ck, new PointF[] { new PointF(cx - 5, cy), new PointF(cx - 1.5f, cy + 3.5f), new PointF(cx + 5, cy - 4) });
                    }
                }
            }

            _charButtons.Paint(g, _dark, _isId, textMain, textSub, textMuted, accent);
            _catButton.Paint(g, _dark, _isId, textMain, textSub, textMuted, accent);

            // Footer hint
            using (SolidBrush fb = new SolidBrush(textMuted))
            {
                StringFormat fc = new StringFormat();
                fc.Alignment = StringAlignment.Center;
                g.DrawString(_isId ? "Klik kanan tumpukan daun untuk meledakkannya" : "Right-click a leaf pile to burst it",
                    _subFont, fb, new RectangleF(PAD, h - 34, w - PAD * 2, 20), fc);
            }
        }

        private void DrawHeaderLeaves(Graphics g, float cx, float cy)
        {
            Color[] cols = { Color.FromArgb(235, 120, 25), Color.FromArgb(205, 55, 30), Color.FromArgb(240, 175, 35) };
            float[][] leaves = { new float[] { -6f, -6f, -25f, 15f }, new float[] { 6f, 2f, 30f, 14f }, new float[] { -2f, 10f, 80f, 11f } };
            for (int i = 0; i < 3; i++)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(cx + leaves[i][0], cy + leaves[i][1]);
                g.RotateTransform(leaves[i][2]);
                float s = leaves[i][3];
                using (SolidBrush b = new SolidBrush(cols[i]))
                {
                    g.FillPolygon(b, new PointF[]
                    {
                        new PointF(0, -s * 0.6f), new PointF(s * 0.25f, -s * 0.35f), new PointF(s * 0.6f, -s * 0.4f), new PointF(s * 0.35f, -s * 0.1f),
                        new PointF(s * 0.5f, s * 0.2f), new PointF(s * 0.2f, s * 0.2f), new PointF(0, s * 0.55f), new PointF(-s * 0.2f, s * 0.2f),
                        new PointF(-s * 0.5f, s * 0.2f), new PointF(-s * 0.35f, -s * 0.1f), new PointF(-s * 0.6f, -s * 0.4f), new PointF(-s * 0.25f, -s * 0.35f)
                    });
                }
                g.Restore(st);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_closeRect.Contains(e.Location)) { Close(); return; }
            for (int i = 0; i < 4; i++)
            {
                if (_tileRects[i].Contains(e.Location))
                {
                    LeafTools.Current = Tools[i];   // the panel stays open; close it with X or Esc
                    Invalidate();
                    return;
                }
            }
            if (_charButtons.MouseDown(e.Location)) { Invalidate(); return; }
            if (_catButton.MouseDown(e.Location)) { Invalidate(); return; }
            if (e.Y < _tileRects[0].Top)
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
            int hv = -1;
            for (int i = 0; i < 4; i++) if (_tileRects[i].Contains(e.Location)) { hv = i; break; }
            bool hc = _closeRect.Contains(e.Location);
            bool charChanged = _charButtons.MouseMove(e.Location);
            bool catChanged = _catButton.MouseMove(e.Location);
            if (hv != _hover || hc != _hoverClose || charChanged || catChanged)
            {
                _hover = hv;
                _hoverClose = hc;
                Invalidate();
            }
            Cursor want = (hv >= 0 || hc || _charButtons.Clickable || _catButton.Clickable) ? Cursors.Hand : Cursors.Default;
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
            _hover = -1;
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
                if (_spriteTimer != null) { _spriteTimer.Stop(); _spriteTimer.Dispose(); }
                Region r = Region;
                Region = null;
                if (r != null) r.Dispose();
                _titleFont.Dispose(); _subFont.Dispose(); _nameFont.Dispose(); _descFont.Dispose(); _howFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
