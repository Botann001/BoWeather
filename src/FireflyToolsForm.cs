using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// "Firefly Tools" panel, opened from the Control Center in firefly weather. Picking a tool
    /// (or placing an empty jar) applies it and closes the panel.
    /// </summary>
    public class FireflyToolsForm : Form
    {
        private static readonly FireflyTool[] Tools = { FireflyTool.Hand, FireflyTool.Jar, FireflyTool.Net };
        private static readonly string[] NamesEn = { "Hand", "Glass jar", "Net" };
        private static readonly string[] NamesId = { "Tangan", "Toples kaca", "Jaring" };
        private static readonly string[] DescEn = { "Normal mouse", "Catch fireflies", "Catch a wider area" };
        private static readonly string[] DescId = { "Mouse biasa", "Tangkap kunang-kunang", "Tangkap lebih luas" };
        private static readonly string[] HowEn =
        {
            "Click a firefly to make it flash. Drag a jar to move it.",
            "Hold left click and sweep. Right-click to put it down.",
            "Hold and sweep. Click a jar to empty the net into it."
        };
        private static readonly string[] HowId =
        {
            "Klik kunang-kunang agar berkedip. Seret toples untuk memindahkan.",
            "Tahan klik kiri lalu sapukan. Klik kanan untuk menaruhnya.",
            "Tahan lalu sapukan. Klik toples untuk memindahkan isinya."
        };

        public static string ToolName(FireflyTool tool, bool isId)
        {
            int i = Array.IndexOf(Tools, tool);
            if (i < 0) i = 0;
            return isId ? NamesId[i] : NamesEn[i];
        }

        private const int PAD = 16;
        private readonly bool _dark;
        private readonly bool _isId;
        private readonly Func<int> _jarCount;
        private readonly Func<bool> _placeJar;
        private readonly Func<int> _charCount;
        private readonly Func<string, bool> _addChar;
        private readonly Rectangle[] _charRects = new Rectangle[2];
        private static readonly string[] CharKinds = { "girl", "boy" };
        private static readonly string[] CharNamesId = { "Siswi", "Siswa" };
        private static readonly string[] CharNamesEn = { "Schoolgirl", "Schoolboy" };
        private readonly Timer _spriteTimer = new Timer();
        private bool _waitingForSprites;
        private readonly Rectangle[] _tileRects = new Rectangle[4];   // 0..2 tools, 3 = place a jar
        private Rectangle _closeRect;
        private int _hover = -1;
        private bool _hoverClose;
        private bool _dragging;
        private Point _dragCursor, _dragForm;
        private readonly List<JarFly> _sample = FireflyJarManager.SampleFlies();

        private readonly Font _titleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _subFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _nameFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _descFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _howFont = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);

        public FireflyToolsForm(bool isDarkMode, bool isIndonesian, Func<int> jarCount, Func<bool> placeJar,
            Func<int> charCount, Func<string, bool> addChar)
        {
            _dark = isDarkMode;
            _isId = isIndonesian;
            _jarCount = jarCount;
            _placeJar = placeJar;
            _charCount = charCount;
            _addChar = addChar;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Size = new Size(440, 512);
            BackColor = _dark ? Color.FromArgb(14, 18, 24) : Color.FromArgb(245, 249, 244);
            Opacity = 0.97;

            using (GraphicsPath path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 24f))
            {
                Region = new Region(path);
            }
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + (screen.Height - Height) / 2);

            int w = ClientSize.Width;
            _closeRect = new Rectangle(w - PAD - 26, 16, 26, 26);
            int tileW = (w - PAD * 2 - 10) / 2, tileH = 150, top = 74;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2, row = i / 2;
                _tileRects[i] = new Rectangle(PAD + col * (tileW + 10), top + row * (tileH + 10), tileW, tileH);
            }
            _charRects[0] = new Rectangle(PAD, _tileRects[3].Bottom + 10, tileW, 64);
            _charRects[1] = new Rectangle(PAD + tileW + 10, _tileRects[3].Bottom + 10, tileW, 64);

            CharacterSprites.PreloadAsync();
            _spriteTimer.Interval = 150;
            _spriteTimer.Tick += delegate
            {
                if (!_waitingForSprites) return;
                foreach (string k in CharKinds) if (CharacterSprites.IsAvailable(k) && CharacterSprites.TryGetLoaded(k) == null) return;
                _waitingForSprites = false;
                Invalidate();
            };
            _spriteTimer.Start();
        }

        private int JarCount { get { return _jarCount != null ? _jarCount() : 0; } }
        private bool CanPlace { get { return JarCount < FireflyJarManager.MaxJars; } }
        private int CharCount { get { return _charCount != null ? _charCount() : 0; } }
        private bool CanAddChar(int i) { return CharCount < RainManager.MaxCharacters && CharacterSprites.IsAvailable(CharKinds[i]); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = ClientSize.Width, h = ClientSize.Height;

            Color textMain = _dark ? Color.White : Color.FromArgb(22, 28, 42);
            Color textSub = _dark ? Color.FromArgb(200, 222, 190) : Color.FromArgb(80, 100, 80);
            Color textMuted = _dark ? Color.FromArgb(160, 185, 160) : Color.FromArgb(100, 120, 100);
            Color accent = Color.FromArgb(170, 220, 60);

            using (GraphicsPath formPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 24f))
            {
                Color bgTop = _dark ? Color.FromArgb(250, 18, 26, 34) : Color.FromArgb(250, 246, 252, 244);
                Color bgBot = _dark ? Color.FromArgb(252, 10, 14, 18) : Color.FromArgb(252, 230, 240, 226);
                using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), bgTop, bgBot)) g.FillPath(bg, formPath);
                using (Pen border = new Pen(Color.FromArgb(_dark ? 80 : 110, 170, 220, 80), 1.2f)) g.DrawPath(border, formPath);
            }

            // Header: a small glowing firefly, title, subtitle, close
            ChristmasAssets.DrawSoftGlow(g, PAD + 20, 36, 16f, Color.FromArgb(205, 255, 90), 220);
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(255, 255, 255, 215))) g.FillEllipse(dot, PAD + 17, 33, 6, 6);
            using (SolidBrush tb = new SolidBrush(textMain))
            {
                g.DrawString(_isId ? "Alat Kunang-kunang" : "Firefly Tools", _titleFont, tb, PAD + 44, 14);
            }
            using (SolidBrush sb = new SolidBrush(textSub))
            {
                g.DrawString(_isId ? "Tangkap kunang-kunang dan jadikan lampu toples." : "Catch fireflies and make little jar lamps.", _subFont, sb, PAD + 44, 36);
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
            FireflyTool current = FireflyTools.Current;

            for (int i = 0; i < 4; i++)
            {
                Rectangle r = _tileRects[i];
                bool isPlace = i == 3;
                bool enabled = !isPlace || CanPlace;
                bool selected = !isPlace && Tools[i] == current;
                DrawTile(g, r, selected, i == _hover && enabled, enabled, accent);

                RectangleF icon = new RectangleF(r.X + r.Width * 0.5f - 30, r.Y + 10, 60, 58);
                string name, desc, how;
                if (isPlace)
                {
                    FireflyJarManager.DrawIcon(g, FireflyTool.Jar, icon, textMain, null);
                    name = (_isId ? "+ Taruh Toples" : "+ Place a jar") + " (" + JarCount + "/" + FireflyJarManager.MaxJars + ")";
                    desc = _isId ? "Toples kosong di taskbar" : "An empty jar on the taskbar";
                    how = CanPlace ? (_isId ? "Isi dengan jaring. Klik kanan toples untuk membukanya." : "Fill it with the net. Right-click a jar to open it.")
                                   : (_isId ? "Sudah 3 toples. Klik kanan toples kosong untuk membuangnya." : "3 jars out. Right-click an empty one to remove it.");
                }
                else
                {
                    FireflyJarManager.DrawIcon(g, Tools[i], icon, textMain, Tools[i] == FireflyTool.Jar ? _sample : null);
                    name = _isId ? NamesId[i] : NamesEn[i];
                    desc = _isId ? DescId[i] : DescEn[i];
                    how = _isId ? HowId[i] : HowEn[i];
                }
                using (SolidBrush nb = new SolidBrush(enabled ? textMain : textMuted)) g.DrawString(name, _nameFont, nb, new RectangleF(r.X, r.Y + 74, r.Width, 20), center);
                using (SolidBrush db = new SolidBrush(selected ? textMain : textSub)) g.DrawString(desc, _descFont, db, new RectangleF(r.X + 6, r.Y + 95, r.Width - 12, 18), center);
                using (SolidBrush hb = new SolidBrush(textMuted)) g.DrawString(how, _howFont, hb, new RectangleF(r.X + 8, r.Y + 114, r.Width - 16, 34), center);
                if (selected) DrawCheck(g, r, accent);
            }

            // Characters (no umbrella on a clear night)
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = _charRects[i];
                bool can = CanAddChar(i);
                DrawTile(g, r, false, _hover == 4 + i && can, can, accent);
                CharacterSpriteSet sp = CharacterSprites.TryGetLoaded(CharKinds[i]);
                CharacterFrame fr = sp == null ? null : (sp.StandFrontRight ?? sp.StandNoUmbrellaRight ?? sp.IdleRight);
                if (fr != null)
                {
                    float s = Math.Min(52f / fr.Image.Height, 40f / fr.Image.Width);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(fr.Image, r.X + 10 + (40 - fr.Image.Width * s) / 2f, r.Y + 6, fr.Image.Width * s, fr.Image.Height * s);
                }
                else
                {
                    _waitingForSprites = true;
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(120, textMain)))
                    {
                        g.FillEllipse(pb, r.X + 24, r.Y + 12, 12, 12);
                        using (GraphicsPath body = VectorIcons.CreateRoundedRect(new RectangleF(r.X + 22, r.Y + 26, 16, 26), 6f)) g.FillPath(pb, body);
                    }
                }
                using (SolidBrush nb = new SolidBrush(can ? textMain : textMuted))
                {
                    g.DrawString("+ " + (_isId ? CharNamesId[i] : CharNamesEn[i]), _nameFont, nb, r.X + 56, r.Y + 12);
                }
                using (SolidBrush db = new SolidBrush(textSub))
                {
                    g.DrawString((_isId ? "Menonton kunang-kunang · " : "Watches the fireflies · ") + CharCount + "/" + RainManager.MaxCharacters, _howFont, db, r.X + 56, r.Y + 36);
                }
            }

            using (SolidBrush fb = new SolidBrush(textMuted))
            {
                StringFormat fc = new StringFormat();
                fc.Alignment = StringAlignment.Center;
                g.DrawString(_isId ? "Saat ganti cuaca, semua toples terbuka dan kunang-kunang terbang pergi" : "When the weather changes, every jar opens and the fireflies fly away",
                    _howFont, fb, new RectangleF(PAD, h - 30, w - PAD * 2, 18), fc);
            }
        }

        private void DrawTile(Graphics g, Rectangle r, bool selected, bool hover, bool enabled, Color accent)
        {
            Color tileBg = _dark
                ? (selected ? Color.FromArgb(200, 40, 60, 24) : (hover ? Color.FromArgb(190, 38, 48, 40) : Color.FromArgb(115, 24, 32, 30)))
                : (selected ? Color.FromArgb(255, 236, 250, 214) : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
            if (!enabled) tileBg = Color.FromArgb(tileBg.A / 2, tileBg);
            Color tileBorder = selected ? accent : (_dark ? Color.FromArgb(hover ? 110 : 35, 190, 230, 150) : Color.FromArgb(hover ? 150 : 65, 140, 180, 120));
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(r, 16f))
            {
                using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
            }
        }

        private static void DrawCheck(Graphics g, Rectangle r, Color accent)
        {
            using (SolidBrush cb = new SolidBrush(accent)) g.FillEllipse(cb, r.Right - 30, r.Y + 10, 20, 20);
            using (Pen ck = new Pen(Color.FromArgb(30, 40, 20), 2f))
            {
                ck.StartCap = LineCap.Round; ck.EndCap = LineCap.Round;
                float cx = r.Right - 20, cy = r.Y + 20;
                g.DrawLines(ck, new PointF[] { new PointF(cx - 5, cy), new PointF(cx - 1.5f, cy + 3.5f), new PointF(cx + 5, cy - 4) });
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_closeRect.Contains(e.Location)) { Close(); return; }
            for (int i = 0; i < 3; i++)
            {
                if (_tileRects[i].Contains(e.Location))
                {
                    FireflyTools.Current = Tools[i];
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }
            }
            if (_tileRects[3].Contains(e.Location))
            {
                if (CanPlace && _placeJar != null && _placeJar()) { DialogResult = DialogResult.OK; Close(); }
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                if (!_charRects[i].Contains(e.Location)) continue;
                if (CanAddChar(i) && _addChar != null && _addChar(CharKinds[i])) { DialogResult = DialogResult.OK; Close(); }
                return;
            }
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
            for (int i = 0; i < 2 && hv < 0; i++) if (_charRects[i].Contains(e.Location)) hv = 4 + i;
            bool hc = _closeRect.Contains(e.Location);
            if (hv != _hover || hc != _hoverClose) { _hover = hv; _hoverClose = hc; Invalidate(); }
            bool clickable = (hv >= 0 && hv < 3) || (hv == 3 && CanPlace) || (hv >= 4 && CanAddChar(hv - 4)) || hc;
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
            _hover = -1;
            _hoverClose = false;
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
                _titleFont.Dispose(); _subFont.Dispose(); _nameFont.Dispose(); _descFont.Dispose(); _howFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
