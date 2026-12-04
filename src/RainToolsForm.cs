using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// "Rain Tools" panel, opened from the Control Center while it rains. Picking a tool (or
    /// placing a standing bucket) applies it and closes the panel.
    /// </summary>
    public class RainToolsForm : Form
    {
        private static readonly RainTool[] Tools = { RainTool.Hand, RainTool.Bucket, RainTool.Umbrella, RainTool.Mop };
        private static readonly string[] NamesEn = { "Hand", "Bucket", "Umbrella", "Mop" };
        private static readonly string[] NamesId = { "Tangan", "Ember", "Payung", "Pel" };
        private static readonly string[] DescEn = { "Normal mouse", "Catch the rain", "Stay dry", "Dry up puddles" };
        private static readonly string[] DescId = { "Mouse biasa", "Tampung air hujan", "Tetap kering", "Keringkan genangan" };
        private static readonly string[] HowEn =
        {
            "Drag standing buckets around.",
            "Fills by itself. Hold left click to pour.",
            "Rain runs off the edges.",
            "Hold left click and drag over a puddle. Lift it to wring it out."
        };
        private static readonly string[] HowId =
        {
            "Seret ember yang berdiri untuk memindahkannya.",
            "Terisi sendiri. Tahan klik kiri untuk menuang.",
            "Air hujan menetes dari pinggirnya.",
            "Tahan klik kiri dan geser di genangan. Angkat untuk memerasnya."
        };

        public static string ToolName(RainTool tool, bool isId)
        {
            int i = Array.IndexOf(Tools, tool);
            if (i < 0) i = 0;
            return isId ? NamesId[i] : NamesEn[i];
        }

        private const int PAD = 16;
        private readonly bool _dark;
        private readonly bool _isId;
        private readonly Func<int> _bucketCount;
        private readonly Func<bool> _placeBucket;
        private readonly Func<int> _characterCount;
        private readonly Func<string, bool> _addCharacter;
        private readonly Rectangle[] _tileRects = new Rectangle[4];
        private Rectangle _placeRect;
        private Rectangle _stopRect;                                  // + bus stop
        private readonly Func<int> _stopCount;
        private readonly Func<bool> _addStop;
        private readonly Rectangle[] _charRects = new Rectangle[2];   // + girl, + boy
        private static readonly string[] CharKinds = { "girl", "boy" };
        private static readonly string[] CharNamesId = { "Siswi", "Siswa" };
        private static readonly string[] CharNamesEn = { "Schoolgirl", "Schoolboy" };
        private Rectangle _closeRect;
        private int _hover = -1;          // 0..3 tools, 4 = place bucket, 5..6 = characters
        private bool _hoverClose;
        private bool _dragging;
        private Point _dragCursor, _dragForm;
        private bool _waitingForSprites = false;
        private readonly Timer _spriteTimer = new Timer();

        private readonly Font _titleFont = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _subFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _nameFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _descFont = new Font("Segoe UI", 11.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _howFont = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);

        public RainToolsForm(bool isDarkMode, bool isIndonesian, Func<int> bucketCount, Func<bool> placeBucket,
            Func<int> characterCount, Func<string, bool> addCharacter, Func<int> stopCount, Func<bool> addStop)
        {
            _dark = isDarkMode;
            _isId = isIndonesian;
            _bucketCount = bucketCount;
            _placeBucket = placeBucket;
            _characterCount = characterCount;
            _addCharacter = addCharacter;
            _stopCount = stopCount;
            _addStop = addStop;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Size = new Size(440, 552);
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
            int tileH = 138;
            int top = 74;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2, row = i / 2;
                _tileRects[i] = new Rectangle(PAD + col * (tileW + 10), top + row * (tileH + 10), tileW, tileH);
            }
            int placeW = (w - PAD * 2 - 10) / 2;
            _placeRect = new Rectangle(PAD, _tileRects[3].Bottom + 10, placeW, 62);
            _stopRect = new Rectangle(PAD + placeW + 10, _tileRects[3].Bottom + 10, placeW, 62);

            // Start loading the character images if that hasn't happened yet, and repaint once they are in
            CharacterSprites.PreloadAsync();
            _spriteTimer.Interval = 150;
            _spriteTimer.Tick += delegate
            {
                if (!_waitingForSprites) return;
                bool ready = true;
                foreach (string k in CharKinds)
                    if (CharacterSprites.IsAvailable(k) && CharacterSprites.TryGetLoaded(k) == null) ready = false;
                if (ready) { _waitingForSprites = false; Invalidate(); }
            };
            _spriteTimer.Start();
            int halfW = (w - PAD * 2 - 10) / 2;
            _charRects[0] = new Rectangle(PAD, _placeRect.Bottom + 10, halfW, 64);
            _charRects[1] = new Rectangle(PAD + halfW + 10, _placeRect.Bottom + 10, halfW, 64);
        }

        private int BucketCount { get { return _bucketCount != null ? _bucketCount() : 0; } }
        private bool CanPlace { get { return BucketCount < RainManager.MaxPlacedBuckets; } }
        private int CharacterCount { get { return _characterCount != null ? _characterCount() : 0; } }
        private int StopCount { get { return _stopCount != null ? _stopCount() : 0; } }
        private bool CanAddStop { get { return StopCount < RainManager.MaxBusStops && BusStopSprite.Get() != null; } }
        private bool CanAddCharacter(int i) { return CharacterCount < RainManager.MaxCharacters && CharacterSprites.IsAvailable(CharKinds[i]); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = ClientSize.Width, h = ClientSize.Height;

            Color textMain = _dark ? Color.White : Color.FromArgb(22, 28, 42);
            Color textSub = _dark ? Color.FromArgb(190, 212, 240) : Color.FromArgb(80, 96, 122);
            Color textMuted = _dark ? Color.FromArgb(160, 180, 210) : Color.FromArgb(100, 115, 140);
            Color accent = Color.FromArgb(56, 150, 240);

            using (GraphicsPath formPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 24f))
            {
                Color bgTop = _dark ? Color.FromArgb(250, 20, 28, 42) : Color.FromArgb(250, 244, 249, 255);
                Color bgBot = _dark ? Color.FromArgb(252, 12, 16, 26) : Color.FromArgb(252, 228, 238, 252);
                using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), bgTop, bgBot)) g.FillPath(bg, formPath);
                using (LinearGradientBrush sheen = new LinearGradientBrush(new PointF(0, 0), new PointF(0, 75),
                    Color.FromArgb(_dark ? 36 : 90, 255, 255, 255), Color.Transparent))
                {
                    g.FillRectangle(sheen, 0, 0, w, 75);
                }
                using (Pen border = new Pen(Color.FromArgb(_dark ? 80 : 110, 90, 170, 245), 1.2f)) g.DrawPath(border, formPath);
            }

            // Header: rain cloud icon, title, subtitle, close
            VectorIcons.DrawIcon(g, "rain", PAD + 20, 38, 26f, _dark ? Color.FromArgb(150, 205, 255) : Color.FromArgb(30, 110, 200));
            using (SolidBrush tb = new SolidBrush(textMain))
            {
                g.DrawString(_isId ? "Alat Hujan" : "Rain Tools", _titleFont, tb, PAD + 44, 14);
            }
            using (SolidBrush sb = new SolidBrush(textSub))
            {
                g.DrawString(_isId ? "Tampung hujan, berteduh, dan keringkan genangan." : "Catch the rain, stay dry and mop up puddles.",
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

            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            RainTool current = RainTools.Current;

            for (int i = 0; i < 4; i++)
            {
                Rectangle r = _tileRects[i];
                bool selected = Tools[i] == current;
                DrawTile(g, r, selected, i == _hover, true, accent);

                RainToolArt.DrawIcon(g, Tools[i], new RectangleF(r.X + r.Width * 0.5f - 32, r.Y + 10, 64, 54), textMain);
                using (SolidBrush nb = new SolidBrush(textMain))
                {
                    g.DrawString(_isId ? NamesId[i] : NamesEn[i], _nameFont, nb, new RectangleF(r.X, r.Y + 68, r.Width, 20), center);
                }
                using (SolidBrush db = new SolidBrush(selected ? textMain : textSub))
                {
                    g.DrawString(_isId ? DescId[i] : DescEn[i], _descFont, db, new RectangleF(r.X + 6, r.Y + 88, r.Width - 12, 18), center);
                }
                using (SolidBrush hb = new SolidBrush(textMuted))
                {
                    g.DrawString(_isId ? HowId[i] : HowEn[i], _howFont, hb, new RectangleF(r.X + 8, r.Y + 106, r.Width - 16, 30), center);
                }
                if (selected) DrawCheck(g, r, accent);
            }

            // Place a standing bucket
            bool canPlace = CanPlace;
            DrawTile(g, _placeRect, false, _hover == 4 && canPlace, canPlace, accent);
            RainToolArt.DrawIcon(g, RainTool.Bucket, new RectangleF(_placeRect.X + 10, _placeRect.Y + 12, 36, 38), textMain);
            using (SolidBrush nb = new SolidBrush(canPlace ? textMain : textMuted))
            {
                g.DrawString(_isId ? "+ Ember" : "+ Bucket", _nameFont, nb, _placeRect.X + 54, _placeRect.Y + 12);
            }
            using (SolidBrush db = new SolidBrush(textSub))
            {
                string desc = canPlace
                    ? (_isId ? "Terisi hujan sendiri" : "Fills with rain") + " (" + BucketCount + "/" + RainManager.MaxPlacedBuckets + ")"
                    : (_isId ? "Penuh (5/5)" : "Full (5/5)");
                g.DrawString(desc, _howFont, db, _placeRect.X + 54, _placeRect.Y + 34);
            }

            // Place a bus stop
            bool canStop = CanAddStop;
            DrawTile(g, _stopRect, false, _hover == 7 && canStop, canStop, accent);
            BusStopSprite bsp = BusStopSprite.Get();
            if (bsp != null)
            {
                float s = Math.Min(44f / bsp.Image.Width, 38f / bsp.Image.Height);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(bsp.Image, _stopRect.X + 6 + (44 - bsp.Image.Width * s) / 2f, _stopRect.Y + 12 + (38 - bsp.Image.Height * s) / 2f, bsp.Image.Width * s, bsp.Image.Height * s);
            }
            using (SolidBrush nb = new SolidBrush(canStop ? textMain : textMuted))
            {
                g.DrawString(_isId ? "+ Halte Bus" : "+ Bus Stop", _nameFont, nb, _stopRect.X + 54, _stopRect.Y + 12);
            }
            using (SolidBrush db = new SolidBrush(textSub))
            {
                string desc = bsp == null ? (_isId ? "Gambar tidak ditemukan" : "Image not found")
                    : (_isId ? "Tempat berteduh" : "A place to shelter") + " (" + StopCount + "/" + RainManager.MaxBusStops + ")";
                g.DrawString(desc, _howFont, db, _stopRect.X + 54, _stopRect.Y + 34);
            }

            // Add a character
            for (int i = 0; i < 2; i++)
            {
                Rectangle r = _charRects[i];
                bool can = CanAddCharacter(i);
                DrawTile(g, r, false, _hover == 5 + i && can, can, accent);
                // Never load images while painting (that left the panel blank for ~1 s): use them once preloaded
                CharacterSpriteSet sprites = CharacterSprites.TryGetLoaded(CharKinds[i]);
                if (sprites != null && sprites.IdleRight != null)
                {
                    Bitmap img = sprites.IdleRight.Image;
                    float s = Math.Min(52f / img.Height, 40f / img.Width);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, r.X + 10 + (40 - img.Width * s) / 2f, r.Y + 6, img.Width * s, img.Height * s);
                }
                else
                {
                    // Simple person placeholder until the images are ready
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(120, textMain)))
                    {
                        g.FillEllipse(pb, r.X + 24, r.Y + 12, 12, 12);
                        using (GraphicsPath body = VectorIcons.CreateRoundedRect(new RectangleF(r.X + 22, r.Y + 26, 16, 26), 6f)) g.FillPath(pb, body);
                    }
                    _waitingForSprites = true;
                }
                using (SolidBrush nb = new SolidBrush(can ? textMain : textMuted))
                {
                    g.DrawString("+ " + (_isId ? CharNamesId[i] : CharNamesEn[i]), _nameFont, nb, r.X + 56, r.Y + 12);
                }
                using (SolidBrush db = new SolidBrush(textSub))
                {
                    string cd = !CharacterSprites.IsAvailable(CharKinds[i]) ? (_isId ? "Gambar tidak ditemukan" : "Images not found")
                        : (_isId ? "Di layar: " : "On screen: ") + CharacterCount + "/" + RainManager.MaxCharacters;
                    g.DrawString(cd, _howFont, db, r.X + 56, r.Y + 34);
                }
            }

            using (SolidBrush fb = new SolidBrush(textMuted))
            {
                StringFormat fc = new StringFormat();
                fc.Alignment = StringAlignment.Center;
                g.DrawString(_isId ? "Klik kanan: ember = tumpahkan/buang · karakter = pulang · halte = buang" : "Right-click: bucket = pour/remove · character = home · stop = remove",
                    _howFont, fb, new RectangleF(PAD, h - 30, w - PAD * 2, 18), fc);
            }
        }

        private void DrawTile(Graphics g, Rectangle r, bool selected, bool hover, bool enabled, Color accent)
        {
            Color tileBg = _dark
                ? (selected ? Color.FromArgb(200, 24, 52, 88) : (hover ? Color.FromArgb(190, 40, 52, 76) : Color.FromArgb(115, 26, 34, 50)))
                : (selected ? Color.FromArgb(255, 222, 238, 255) : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
            if (!enabled) tileBg = Color.FromArgb(tileBg.A / 2, tileBg);
            Color tileBorder = selected ? accent
                : (_dark ? Color.FromArgb(hover ? 110 : 35, 160, 210, 255) : Color.FromArgb(hover ? 150 : 65, 120, 160, 210));
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(r, 16f))
            {
                using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
            }
        }

        private static void DrawCheck(Graphics g, Rectangle r, Color accent)
        {
            using (SolidBrush cb = new SolidBrush(accent)) g.FillEllipse(cb, r.Right - 30, r.Y + 10, 20, 20);
            using (Pen ck = new Pen(Color.White, 2f))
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
            for (int i = 0; i < 4; i++)
            {
                if (_tileRects[i].Contains(e.Location))
                {
                    RainTools.Current = Tools[i];
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }
            }
            if (_placeRect.Contains(e.Location))
            {
                if (CanPlace && _placeBucket != null && _placeBucket())
                {
                    DialogResult = DialogResult.OK;
                    Close();
                }
                return;
            }
            if (_stopRect.Contains(e.Location))
            {
                if (CanAddStop && _addStop != null && _addStop())
                {
                    DialogResult = DialogResult.OK;
                    Close();
                }
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                if (!_charRects[i].Contains(e.Location)) continue;
                if (CanAddCharacter(i) && _addCharacter != null && _addCharacter(CharKinds[i]))
                {
                    DialogResult = DialogResult.OK;
                    Close();
                }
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
            if (hv < 0 && _placeRect.Contains(e.Location)) hv = 4;
            for (int i = 0; i < 2 && hv < 0; i++) if (_charRects[i].Contains(e.Location)) hv = 5 + i;
            if (hv < 0 && _stopRect.Contains(e.Location)) hv = 7;
            bool hc = _closeRect.Contains(e.Location);
            if (hv != _hover || hc != _hoverClose)
            {
                _hover = hv;
                _hoverClose = hc;
                Invalidate();
            }
            bool clickable = (hv >= 0 && hv < 4) || (hv == 4 && CanPlace) || (hv >= 5 && hv <= 6 && CanAddCharacter(hv - 5)) || (hv == 7 && CanAddStop) || hc;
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
