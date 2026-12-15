using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// Sakura Tools panel, opened from the Control Center's feature button in Sakura weather.
    /// Provides Hand / Folding Fan tools, interactive Sakura props (+ Tree, + Hanami Mat, + Lantern),
    /// characters, and cat buttons.
    /// </summary>
    public class SakuraToolsForm : Form
    {
        private static readonly SakuraTool[] Tools = { SakuraTool.Hand, SakuraTool.Fan };
        private static readonly string[] ToolNamesEn = { "Hand", "Folding fan" };
        private static readonly string[] ToolNamesId = { "Tangan", "Kipas Sensu" };
        private static readonly string[] ToolDescEn = { "Drag tree, mat & lantern", "Swirl petals with breeze" };
        private static readonly string[] ToolDescId = { "Geser pohon, tikar & lentera", "Kibaskan pusaran kelopak" };
        private static readonly string[] ToolHowEn = { "Right-click a tree to shake petals.", "Hold left click and wave cursor." };
        private static readonly string[] ToolHowId = { "Klik kanan pohon untuk goyang.", "Tahan klik kiri & kibas kursor." };

        public static string ToolName(SakuraTool tool, bool isId)
        {
            int i = Array.IndexOf(Tools, tool);
            if (i < 0) i = 0;
            return isId ? ToolNamesId[i] : ToolNamesEn[i];
        }

        private const int PAD = 16;
        private readonly bool _dark, _isId;
        private readonly Func<int> _treeCount, _matCount, _lanternCount;
        private readonly Func<bool> _addTree, _addMat, _addLantern;
        private readonly Rectangle[] _toolRects = new Rectangle[2];
        private readonly Rectangle[] _propRects = new Rectangle[3];
        private Rectangle _closeRect;
        private int _hoverTool = -1, _hoverProp = -1;
        private bool _hoverClose, _dragging;
        private Point _dragCursor, _dragForm;
        private readonly CharacterButtons _charButtons;
        private readonly CatButton _catButton;
        private readonly Timer _spriteTimer;

        private readonly Font _titleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _subFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _nameFont = new Font("Segoe UI", 13.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _smallNameFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _descFont = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _howFont = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Pixel);

        public SakuraToolsForm(bool isDarkMode, bool isIndonesian)
            : this(isDarkMode, isIndonesian, null, null, null, null, null, null)
        {
        }

        public SakuraToolsForm(bool isDarkMode, bool isIndonesian,
            Func<int> treeCount, Func<bool> addTree,
            Func<int> matCount, Func<bool> addMat,
            Func<int> lanternCount, Func<bool> addLantern)
        {
            _dark = isDarkMode;
            _isId = isIndonesian;
            _treeCount = treeCount;
            _addTree = addTree;
            _matCount = matCount;
            _addMat = addMat;
            _lanternCount = lanternCount;
            _addLantern = addLantern;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Size = new Size(440, 564);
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

            int toolW = (w - PAD * 2 - 10) / 2;
            int toolH = 126;
            for (int i = 0; i < 2; i++)
            {
                _toolRects[i] = new Rectangle(PAD + i * (toolW + 10), 74, toolW, toolH);
            }

            int propW = (w - PAD * 2 - 16) / 3;
            int propH = 130;
            int propTop = _toolRects[0].Bottom + 10;
            for (int i = 0; i < 3; i++)
            {
                _propRects[i] = new Rectangle(PAD + i * (propW + 8), propTop, propW, propH);
            }

            _charButtons = new CharacterButtons(new Rectangle(PAD, _propRects[0].Bottom + 10, w - PAD * 2, 64), false);
            _catButton = new CatButton(new Rectangle(PAD, _charButtons.Rect.Bottom + 10, w - PAD * 2, 52));
            CatSprites.PreloadAsync();
            _spriteTimer = _charButtons.StartSpriteTimer(this);
        }

        private int PropCount(int idx)
        {
            if (idx == 0) return _treeCount != null ? _treeCount() : 0;
            if (idx == 1) return _matCount != null ? _matCount() : 0;
            return _lanternCount != null ? _lanternCount() : 0;
        }

        private static int PropMax(int idx)
        {
            if (idx == 0) return SakuraManager.MaxTrees;
            if (idx == 1) return SakuraManager.MaxMats;
            return SakuraManager.MaxLanterns;
        }

        private bool CanAddProp(int idx) { return PropCount(idx) < PropMax(idx); }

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
                g.DrawString(_isId ? "Kipas angin kelopak, pohon sakura, tikar hanami & lentera." : "Swirl petals, sakura trees, hanami mat & lanterns.", _subFont, sb, PAD + 44, 36);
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

            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            SakuraTool current = SakuraTools.Current;

            // Row 1: Hand & Sensu Folding Fan
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = _toolRects[i];
                bool selected = Tools[i] == current;
                DrawCard(g, r, selected, i == _hoverTool, true, accent);
                SakuraManager.DrawIcon(g, i == 0 ? "hand" : "fan", new RectangleF(r.X + r.Width * 0.5f - 26, r.Y + 8, 52, 46), textMain);
                using (SolidBrush nb = new SolidBrush(textMain)) g.DrawString(_isId ? ToolNamesId[i] : ToolNamesEn[i], _nameFont, nb, new RectangleF(r.X + 4, r.Y + 58, r.Width - 8, 19), center);
                using (SolidBrush db = new SolidBrush(selected ? textMain : textSub)) g.DrawString(_isId ? ToolDescId[i] : ToolDescEn[i], _descFont, db, new RectangleF(r.X + 6, r.Y + 78, r.Width - 12, 16), center);
                using (SolidBrush hb = new SolidBrush(textMuted)) g.DrawString(_isId ? ToolHowId[i] : ToolHowEn[i], _howFont, hb, new RectangleF(r.X + 6, r.Y + 95, r.Width - 12, 26), center);
                if (selected) DrawCheck(g, r, accent);
            }

            // Row 2: + Pohon, + Tikar, + Lentera
            string[] propKinds = { "tree", "mat", "lantern" };
            string[] propNamesId = { "+ Pohon", "+ Tikar", "+ Lentera" };
            string[] propNamesEn = { "+ Tree", "+ Mat", "+ Lantern" };
            string[] propDescId = { "Goyang kelopak", "Piknik Hanami", "Cahaya hangat" };
            string[] propDescEn = { "Shake petals", "Hanami picnic", "Warm glow" };

            for (int i = 0; i < 3; i++)
            {
                Rectangle r = _propRects[i];
                bool enabled = CanAddProp(i);
                DrawCard(g, r, false, i == _hoverProp && enabled, enabled, accent);
                SakuraManager.DrawIcon(g, propKinds[i], new RectangleF(r.X + r.Width * 0.5f - 24, r.Y + 10, 48, 48), enabled ? textMain : textMuted);
                string title = _isId ? propNamesId[i] : propNamesEn[i];
                Font tf = g.MeasureString(title, _nameFont).Width > r.Width - 8 ? _smallNameFont : _nameFont;
                using (SolidBrush nb = new SolidBrush(enabled ? textMain : textMuted)) g.DrawString(title, tf, nb, new RectangleF(r.X + 4, r.Y + 62, r.Width - 8, 19), center);
                using (SolidBrush db = new SolidBrush(enabled ? textSub : textMuted)) g.DrawString(_isId ? propDescId[i] : propDescEn[i], _descFont, db, new RectangleF(r.X + 4, r.Y + 84, r.Width - 8, 16), center);
                string cnt = PropCount(i) + "/" + PropMax(i);
                using (SolidBrush cb = new SolidBrush(enabled ? accent : textMuted)) g.DrawString(cnt, _howFont, cb, new RectangleF(r.X + 4, r.Y + 103, r.Width - 8, 16), center);
            }

            _charButtons.Paint(g, _dark, _isId, textMain, textSub, textMuted, accent);
            _catButton.Paint(g, _dark, _isId, textMain, textSub, textMuted, accent);

            using (SolidBrush fb = new SolidBrush(textMuted))
            {
                StringFormat fc = new StringFormat();
                fc.Alignment = StringAlignment.Center;
                g.DrawString(_isId ? "Klik kanan pohon: goyang kelopak · Klik kanan lagi/tikar/lentera: hapus" : "Right-click tree: shake petals · Right-click again/mat/lantern: remove",
                    _howFont, fb, new RectangleF(PAD, h - 30, w - PAD * 2, 18), fc);
            }
        }

        private void DrawCard(Graphics g, Rectangle r, bool selected, bool hover, bool enabled, Color accent)
        {
            Color tileBg = _dark
                ? (selected ? Color.FromArgb(205, 86, 36, 62) : (hover ? Color.FromArgb(190, 56, 36, 48) : Color.FromArgb(115, 34, 22, 32)))
                : (selected ? Color.FromArgb(255, 255, 228, 238) : (hover ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
            if (!enabled) tileBg = Color.FromArgb(tileBg.A / 2, tileBg);
            Color tileBorder = selected ? accent : (_dark ? Color.FromArgb(hover ? 120 : 45, 240, 150, 185) : Color.FromArgb(hover ? 150 : 75, 210, 130, 165));
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(r, 16f))
            {
                using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
            }
        }

        private static void DrawCheck(Graphics g, Rectangle r, Color accent)
        {
            using (SolidBrush cb = new SolidBrush(accent)) g.FillEllipse(cb, r.Right - 28, r.Y + 9, 18, 18);
            using (Pen ck = new Pen(Color.White, 2f))
            {
                ck.StartCap = LineCap.Round; ck.EndCap = LineCap.Round;
                float cx = r.Right - 19, cy = r.Y + 18;
                g.DrawLines(ck, new PointF[] { new PointF(cx - 4.5f, cy), new PointF(cx - 1.5f, cy + 3f), new PointF(cx + 4.5f, cy - 3.5f) });
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_closeRect.Contains(e.Location)) { Close(); return; }
            for (int i = 0; i < 2; i++)
            {
                if (_toolRects[i].Contains(e.Location))
                {
                    SakuraTools.Current = Tools[i];
                    Invalidate();
                    return;
                }
            }
            for (int i = 0; i < 3; i++)
            {
                if (_propRects[i].Contains(e.Location))
                {
                    if (!CanAddProp(i)) return;
                    if (i == 0 && _addTree != null) _addTree();
                    else if (i == 1 && _addMat != null) _addMat();
                    else if (i == 2 && _addLantern != null) _addLantern();
                    Invalidate();
                    return;
                }
            }
            if (_charButtons.MouseDown(e.Location)) { Invalidate(); return; }
            if (_catButton.MouseDown(e.Location)) { Invalidate(); return; }
            if (e.Y < _toolRects[0].Top)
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
            int ht = -1, hp = -1;
            for (int i = 0; i < 2; i++) if (_toolRects[i].Contains(e.Location)) { ht = i; break; }
            for (int i = 0; i < 3; i++) if (_propRects[i].Contains(e.Location)) { hp = i; break; }
            bool hc = _closeRect.Contains(e.Location);
            bool changed = ht != _hoverTool || hp != _hoverProp || hc != _hoverClose
                | _charButtons.MouseMove(e.Location) | _catButton.MouseMove(e.Location);
            if (changed)
            {
                _hoverTool = ht; _hoverProp = hp; _hoverClose = hc;
                Invalidate();
            }
            bool clickable = hc || ht >= 0 || (hp >= 0 && CanAddProp(hp)) || _charButtons.Clickable || _catButton.Clickable;
            Cursor want = clickable ? Cursors.Hand : Cursors.Default;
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
            _hoverTool = _hoverProp = -1;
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
                _titleFont.Dispose(); _subFont.Dispose(); _nameFont.Dispose(); _smallNameFont.Dispose();
                _descFont.Dispose(); _howFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
