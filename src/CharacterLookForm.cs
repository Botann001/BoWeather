using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// Right-click panel for one schoolgirl / schoolboy: Colours and Hat tabs, a live preview, and
    /// "Go home". Changes apply to the character at once and are saved for its slot (e.g. schoolgirl 1).
    /// </summary>
    public class CharacterLookForm : Form
    {
        private struct Swatch
        {
            public Rectangle Rect;
            public LookPart Part;
            public LookSwatch Option;
        }

        private struct HatTile
        {
            public Rectangle Rect;
            public string Id, En, Idn;
        }

        private const int PAD = 16;
        private const int PREVIEW_W = 112;
        private const int SW = 26;          // swatch size
        private const int SW_GAP = 7;
        private const int CONTENT_TOP = 96;
        private const int HAT_W = 82, HAT_H = 84, HAT_GAP = 8;

        private readonly RainCharacter _c;
        private readonly Func<RainCharacter, bool> _isAlive;
        private readonly Action<RainCharacter> _sendHome;
        private readonly Action<RainCharacter> _applyOutfit;
        private readonly bool _dark, _isId;
        private readonly Timer _liveTimer;
        /// <summary>Parts that can be recoloured on the outfit the character wears now.</summary>
        private LookPart[] Parts { get { return CharacterLooks.PartsFor(_c.Kind, _c.Sprites != null ? _c.Sprites.Outfit : ""); } }
        private int _contentX;

        private int _tab = 0;
        private readonly List<Swatch> _swatches = new List<Swatch>();
        private readonly List<KeyValuePair<LookPart, Point>> _headings = new List<KeyValuePair<LookPart, Point>>();
        private readonly List<HatTile> _hats = new List<HatTile>();
        private readonly List<HatTile> _outfits = new List<HatTile>();
        private readonly Rectangle[] _tabRects = new Rectangle[3];
        private Rectangle _closeRect, _resetRect, _homeRect, _previewRect;
        private int _hoverSwatch = -1, _hoverHat = -1, _hoverTab = -1, _hoverOutfit = -1;
        private bool _hoverClose, _hoverReset, _hoverHome;
        private bool _dragging;
        private Point _dragCursor, _dragForm;

        private readonly Font _titleFont = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _subFont = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _tabFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _headFont = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _valueFont = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _labelFont = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _btnFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _smallFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Pixel);

        public RainCharacter Character { get { return _c; } }

        public CharacterLookForm(RainCharacter c, Func<RainCharacter, bool> isAlive, Action<RainCharacter> sendHome, bool isDarkMode, bool isIndonesian,
            Action<RainCharacter> applyOutfit = null)
        {
            _c = c;
            _isAlive = isAlive;
            _sendHome = sendHome;
            _applyOutfit = applyOutfit;
            _dark = isDarkMode;
            _isId = isIndonesian;
            if (_c.Look == null) _c.Look = new CharacterLook();
            LookPart[] allParts = CharacterLooks.PartsFor(_c.Kind);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            int contentW = 8 * SW + 7 * SW_GAP;                       // 8 swatches per row
            int contentH = Math.Max(allParts.Length * 52, 2 * HAT_H + HAT_GAP + 8);
            Size = new Size(PAD + PREVIEW_W + 14 + contentW + PAD, CONTENT_TOP + contentH + 60);
            BackColor = _dark ? Color.FromArgb(18, 22, 34) : Color.FromArgb(245, 249, 255);
            Opacity = 0.97;
            using (GraphicsPath path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 22f))
            {
                Region = new Region(path);
            }

            int w = ClientSize.Width, h = ClientSize.Height;
            _closeRect = new Rectangle(w - PAD - 26, 14, 26, 26);
            _resetRect = new Rectangle(_closeRect.Left - 34, 14, 26, 26);
            int contentX = PAD + PREVIEW_W + 14;
            int tabW = (w - contentX - PAD - 8) / 3;
            for (int i = 0; i < 3; i++) _tabRects[i] = new Rectangle(contentX + 4 + i * tabW, 56, tabW, 30);
            _contentX = contentX;
            _previewRect = new Rectangle(PAD, 52, PREVIEW_W, h - 52 - 60);
            _homeRect = new Rectangle(w - PAD - 124, h - 48, 124, 34);

            LayoutItems(contentX);

            // Close when the character leaves (sent home, the weather changed)
            _liveTimer = new Timer();
            _liveTimer.Interval = 300;
            _liveTimer.Tick += delegate
            {
                bool alive = false;
                try { alive = !_c.Leaving && (_isAlive == null || _isAlive(_c)); } catch { }
                if (!alive) Close();
            };
            _liveTimer.Start();
        }

        private string KindName
        {
            get
            {
                string n = _c.Kind == "boy" ? (_isId ? "Siswa" : "Schoolboy") : (_isId ? "Siswi" : "Schoolgirl");
                return _c.Slot > 0 ? n + " " + _c.Slot : n;
            }
        }

        private void LayoutItems(int contentX)
        {
            _swatches.Clear();
            _headings.Clear();
            int y = CONTENT_TOP;
            foreach (LookPart p in Parts)
            {
                _headings.Add(new KeyValuePair<LookPart, Point>(p, new Point(contentX + 2, y)));
                y += 19;
                for (int i = 0; i < p.Swatches.Length; i++)
                {
                    Swatch s = new Swatch();
                    s.Rect = new Rectangle(contentX + i * (SW + SW_GAP), y, SW, SW);
                    s.Part = p;
                    s.Option = p.Swatches[i];
                    _swatches.Add(s);
                }
                y += SW + 7;
            }

            _hats.Clear();
            for (int i = 0; i < CharacterLooks.Hats.Length; i++)
            {
                HatTile t = new HatTile();
                t.Rect = new Rectangle(contentX + (i % 3) * (HAT_W + HAT_GAP), CONTENT_TOP + (i / 3) * (HAT_H + HAT_GAP), HAT_W, HAT_H);
                t.Id = CharacterLooks.Hats[i][0]; t.En = CharacterLooks.Hats[i][1]; t.Idn = CharacterLooks.Hats[i][2];
                _hats.Add(t);
            }

            _outfits.Clear();
            List<string> outfits = new List<string>();
            outfits.Add("");
            outfits.AddRange(CharacterSprites.OutfitsFor(_c.Kind));
            for (int i = 0; i < outfits.Count; i++)
            {
                HatTile t = new HatTile();
                t.Rect = new Rectangle(contentX + (i % 3) * (HAT_W + HAT_GAP), CONTENT_TOP + (i / 3) * (HAT_H + HAT_GAP), HAT_W, HAT_H);
                t.Id = outfits[i];
                t.En = CharacterLooks.OutfitName(outfits[i], false);
                t.Idn = CharacterLooks.OutfitName(outfits[i], true);
                _outfits.Add(t);
            }
        }

        /// <summary>The outfit can be worn in this character's season (uniform always).</summary>
        private bool OutfitAvailable(string id)
        {
            return string.IsNullOrEmpty(id) || CharacterSprites.OutfitWorksIn(_c.Kind, id, _c.NightMode);
        }

        /// <summary>The outfit the character wears now ("" = uniform).</summary>
        private string WornOutfit { get { return _c.Sprites != null ? _c.Sprites.Outfit : ""; } }

        private void Changed()
        {
            CharacterLooks.Save();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Painting
        // ------------------------------------------------------------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int w = ClientSize.Width, h = ClientSize.Height;

            Color textMain = _dark ? Color.White : Color.FromArgb(22, 28, 42);
            Color textMuted = _dark ? Color.FromArgb(175, 200, 230) : Color.FromArgb(95, 112, 138);
            Color accent = _dark ? Color.FromArgb(150, 210, 255) : Color.FromArgb(10, 111, 214);

            using (GraphicsPath formPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 22f))
            {
                Color top = _dark ? Color.FromArgb(250, 22, 30, 48) : Color.FromArgb(250, 246, 250, 255);
                Color bot = _dark ? Color.FromArgb(252, 12, 16, 26) : Color.FromArgb(252, 232, 240, 252);
                using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), top, bot)) g.FillPath(bg, formPath);
                using (Pen border = new Pen(_dark ? Color.FromArgb(60, 130, 200, 255) : Color.FromArgb(90, 140, 185, 235), 1.2f)) g.DrawPath(border, formPath);
            }

            // Header
            using (SolidBrush tb = new SolidBrush(textMain)) g.DrawString(_isId ? "Ganti Penampilan" : "Change Outfit", _titleFont, tb, PAD, 12);
            using (SolidBrush sb = new SolidBrush(textMuted)) g.DrawString(KindName, _subFont, sb, PAD + 1, 32);
            DrawRoundButton(g, _resetRect, _hoverReset);
            using (Pen rp = new Pen(_hoverReset ? textMain : textMuted, 1.7f))
            {
                rp.EndCap = LineCap.ArrowAnchor;
                g.DrawArc(rp, new RectangleF(_resetRect.X + 7.5f, _resetRect.Y + 7.5f, 11f, 11f), -60, 290);
            }
            DrawRoundButton(g, _closeRect, _hoverClose);
            using (Pen xp = new Pen(_hoverClose ? textMain : textMuted, 1.8f))
            {
                xp.StartCap = LineCap.Round; xp.EndCap = LineCap.Round;
                g.DrawLine(xp, _closeRect.X + 8, _closeRect.Y + 8, _closeRect.Right - 8, _closeRect.Bottom - 8);
                g.DrawLine(xp, _closeRect.Right - 8, _closeRect.Y + 8, _closeRect.X + 8, _closeRect.Bottom - 8);
            }

            // Preview
            using (GraphicsPath pp = VectorIcons.CreateRoundedRect(_previewRect, 16f))
            {
                using (LinearGradientBrush pb = new LinearGradientBrush(_previewRect,
                    _dark ? Color.FromArgb(150, 40, 56, 86) : Color.FromArgb(200, 226, 236, 250),
                    _dark ? Color.FromArgb(150, 20, 28, 44) : Color.FromArgb(200, 206, 222, 244), LinearGradientMode.Vertical))
                {
                    g.FillPath(pb, pp);
                }
                using (Pen pn = new Pen(_dark ? Color.FromArgb(40, 160, 210, 255) : Color.FromArgb(60, 120, 160, 210), 1f)) g.DrawPath(pn, pp);
            }
            DrawCharacterPreview(g);

            // Tabs
            int contentX = PAD + PREVIEW_W + 14;
            Rectangle tabBar = new Rectangle(contentX, 52, w - contentX - PAD, 38);
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(tabBar, 19f))
            using (SolidBrush tbb = new SolidBrush(_dark ? Color.FromArgb(110, 30, 40, 60) : Color.FromArgb(160, 220, 230, 245)))
            {
                g.FillPath(tbb, tp);
            }
            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Center;
            string[] tabNames = _isId ? new[] { "Warna", "Topi", "Baju" } : new[] { "Colours", "Hat", "Outfit" };
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = _tabRects[i];
                if (i == _tab || i == _hoverTab)
                {
                    Color fill = (i == _tab)
                        ? (_dark ? Color.FromArgb(230, 70, 86, 112) : Color.FromArgb(255, 255, 255, 255))
                        : (_dark ? Color.FromArgb(90, 70, 86, 112) : Color.FromArgb(140, 255, 255, 255));
                    using (GraphicsPath p = VectorIcons.CreateRoundedRect(r, 15f))
                    using (SolidBrush b = new SolidBrush(fill))
                    {
                        g.FillPath(b, p);
                    }
                }
                using (SolidBrush lb = new SolidBrush(i == _tab ? textMain : textMuted)) g.DrawString(tabNames[i], _tabFont, lb, r, center);
            }

            if (_tab == 0) PaintColours(g, textMain, textMuted, accent);
            else if (_tab == 1) PaintHats(g, textMain, accent, center);
            else PaintOutfits(g, textMain, textMuted, accent, center);

            // Footer
            string hint = _isId ? "Tersimpan otomatis" : "Saved automatically";
            using (SolidBrush hb = new SolidBrush(textMuted)) g.DrawString(hint, _valueFont, hb, PAD + 2, _homeRect.Y + 9);
            Color dBg = _hoverHome ? Color.FromArgb(70, 250, 170, 60) : (_dark ? Color.FromArgb(50, 40, 52, 72) : Color.FromArgb(25, 22, 32, 55));
            Color dBorder = _hoverHome ? Color.FromArgb(250, 170, 60) : (_dark ? Color.FromArgb(50, 160, 220, 255) : Color.FromArgb(65, 140, 175, 220));
            using (GraphicsPath dp = VectorIcons.CreateRoundedRect(_homeRect, 17f))
            {
                using (SolidBrush b = new SolidBrush(dBg)) g.FillPath(b, dp);
                using (Pen p = new Pen(dBorder, 1.1f)) g.DrawPath(p, dp);
            }
            using (SolidBrush b = new SolidBrush(textMain)) g.DrawString(_isId ? "Pulang" : "Go home", _btnFont, b, _homeRect, center);
        }

        private void PaintColours(Graphics g, Color textMain, Color textMuted, Color accent)
        {
            foreach (KeyValuePair<LookPart, Point> hd in _headings)
            {
                LookPart p = hd.Key;
                string name = _isId ? p.Idn : p.En;
                string cur = _c.Look.GetColor(p.Id);
                string valueName = "";
                foreach (LookSwatch s in p.Swatches) if (s.Id == cur) valueName = _isId ? s.Idn : s.En;
                using (SolidBrush hb = new SolidBrush(textMain)) g.DrawString(name, _headFont, hb, hd.Value);
                float nw = g.MeasureString(name, _headFont).Width;
                using (SolidBrush vb = new SolidBrush(textMuted)) g.DrawString("· " + valueName, _valueFont, vb, hd.Value.X + nw, hd.Value.Y + 0.5f);
            }
            for (int i = 0; i < _swatches.Count; i++)
            {
                Swatch s = _swatches[i];
                bool selected = _c.Look.GetColor(s.Part.Id) == s.Option.Id;
                bool hover = i == _hoverSwatch;
                RectangleF r = new RectangleF(s.Rect.X + 3f, s.Rect.Y + 3f, s.Rect.Width - 6f, s.Rect.Height - 6f);
                if (hover && !selected) r.Inflate(1.5f, 1.5f);
                using (SolidBrush b = new SolidBrush(s.Option.Color)) g.FillEllipse(b, r);
                using (Pen p = new Pen(Color.FromArgb(_dark ? 90 : 70, _dark ? 255 : 0, _dark ? 255 : 0, _dark ? 255 : 0), 1f)) g.DrawEllipse(p, r);
                if (s.Option.Id == "")
                {
                    // "Original": a small dot marks the colour from the picture
                    using (SolidBrush dot = new SolidBrush(Color.FromArgb(220, 255, 255, 255))) g.FillEllipse(dot, r.X + r.Width / 2f - 2f, r.Y + r.Height / 2f - 2f, 4f, 4f);
                }
                if (selected)
                {
                    using (Pen sp = new Pen(accent, 2.2f)) g.DrawEllipse(sp, s.Rect.X + 0.5f, s.Rect.Y + 0.5f, s.Rect.Width - 1f, s.Rect.Height - 1f);
                }
            }
        }

        private void PaintHats(Graphics g, Color textMain, Color accent, StringFormat center)
        {
            for (int i = 0; i < _hats.Count; i++)
            {
                HatTile t = _hats[i];
                bool selected = _c.Look.Hat == t.Id;
                bool hover = i == _hoverHat;
                Color tileBg = _dark
                    ? (selected ? Color.FromArgb(200, 48, 66, 96) : (hover ? Color.FromArgb(180, 40, 52, 76) : Color.FromArgb(115, 26, 34, 50)))
                    : (selected ? Color.FromArgb(255, 255, 255, 255) : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
                Color tileBorder = selected ? accent : (_dark ? Color.FromArgb(hover ? 110 : 35, 160, 210, 255) : Color.FromArgb(hover ? 150 : 65, 120, 160, 210));
                using (GraphicsPath tp = VectorIcons.CreateRoundedRect(t.Rect, 14f))
                {
                    using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                    using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
                }
                DrawHeadWithHat(g, t);
                using (SolidBrush lb = new SolidBrush(_dark ? Color.FromArgb(240, 245, 255) : textMain))
                {
                    string label = _isId ? t.Idn : t.En;
                    Font lf = g.MeasureString(label, _labelFont).Width > t.Rect.Width - 6 ? _smallFont : _labelFont;
                    g.DrawString(label, lf, lb, new Rectangle(t.Rect.X - 2, t.Rect.Bottom - 21, t.Rect.Width + 4, 18), center);
                }
            }
            using (SolidBrush hb = new SolidBrush(_dark ? Color.FromArgb(175, 200, 230) : Color.FromArgb(95, 112, 138)))
            {
                int y = _hats[_hats.Count - 1].Rect.Bottom + 10;
                g.DrawString(_isId ? "Klik lagi untuk melepas" : "Click again to take it off", _valueFont, hb, _hats[0].Rect.X + 2, y);
            }
        }

        private void PaintOutfits(Graphics g, Color textMain, Color textMuted, Color accent, StringFormat center)
        {
            string worn = WornOutfit;
            for (int i = 0; i < _outfits.Count; i++)
            {
                HatTile t = _outfits[i];
                bool available = OutfitAvailable(t.Id);
                bool selected = worn == t.Id;
                bool hover = i == _hoverOutfit && available;
                Color tileBg = _dark
                    ? (selected ? Color.FromArgb(200, 48, 66, 96) : (hover ? Color.FromArgb(180, 40, 52, 76) : Color.FromArgb(115, 26, 34, 50)))
                    : (selected ? Color.FromArgb(255, 255, 255, 255) : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
                Color tileBorder = selected ? accent : (_dark ? Color.FromArgb(hover ? 110 : 35, 160, 210, 255) : Color.FromArgb(hover ? 150 : 65, 120, 160, 210));
                using (GraphicsPath tp = VectorIcons.CreateRoundedRect(t.Rect, 14f))
                {
                    using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                    using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
                }
                DrawOutfitPreview(g, t, available);
                using (SolidBrush lb = new SolidBrush(available ? (_dark ? Color.FromArgb(240, 245, 255) : textMain) : textMuted))
                {
                    string label = _isId ? t.Idn : t.En;
                    Font lf = g.MeasureString(label, _labelFont).Width > t.Rect.Width - 6 ? _smallFont : _labelFont;
                    g.DrawString(label, lf, lb, new Rectangle(t.Rect.X - 2, t.Rect.Bottom - 21, t.Rect.Width + 4, 18), center);
                }
            }
            // Which outfits only work in the other season
            string note = null;
            foreach (HatTile t in _outfits)
            {
                if (OutfitAvailable(t.Id)) continue;
                note = _c.NightMode
                    ? (_isId ? "Redup: hanya untuk musim hujan" : "Dimmed: rain season only")
                    : (_isId ? "Redup: hanya untuk cuaca cerah" : "Dimmed: clear weather only");
            }
            int y = _outfits[_outfits.Count - 1].Rect.Bottom + 10;
            using (SolidBrush hb = new SolidBrush(textMuted))
            {
                if (note != null) { g.DrawString(note, _valueFont, hb, _outfits[0].Rect.X + 2, y); y += 18; }
                if (_outfits.Count == 1)
                    g.DrawString(_isId ? "Belum ada baju lain di folder outfits" : "No other outfits in the outfits folder", _valueFont, hb, _outfits[0].Rect.X + 2, y);
            }
        }

        /// <summary>The outfit's standing picture (facing the viewer) in a tile.</summary>
        private void DrawOutfitPreview(Graphics g, HatTile t, bool available)
        {
            CharacterSpriteSet set = string.IsNullOrEmpty(t.Id) ? CharacterSprites.Get(_c.Kind) : CharacterSprites.GetOutfit(_c.Kind, t.Id);
            if (set == null) return;
            CharacterFrame f;
            bool night = available ? _c.NightMode : !_c.NightMode;
            if (night) f = set.StandFrontRight ?? set.StandNoUmbrellaRight ?? set.WalkRight[0];
            else f = (set.IdleRight != null && set.IdleRight.Front) ? set.IdleRight : (set.StandRight ?? set.WalkRight[0]);
            if (f == null) return;
            Bitmap img = CharacterLooks.Recolored(_c.Kind, set, f, _c.Look);
            float scale = Math.Min((t.Rect.Height - 28f) / img.Height, (t.Rect.Width - 10f) / img.Width);
            float dw = img.Width * scale, dh = img.Height * scale;
            GraphicsState st = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            RectangleF dest = new RectangleF(t.Rect.X + (t.Rect.Width - dw) / 2f, t.Rect.Y + 4f, dw, dh);
            if (available) g.DrawImage(img, dest);
            else
            {
                using (System.Drawing.Imaging.ImageAttributes ia = new System.Drawing.Imaging.ImageAttributes())
                {
                    System.Drawing.Imaging.ColorMatrix cm = new System.Drawing.Imaging.ColorMatrix();
                    cm.Matrix33 = 0.35f;
                    ia.SetColorMatrix(cm);
                    g.DrawImage(img, Rectangle.Round(dest), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                }
            }
            g.Restore(st);
        }

        /// <summary>The picture the preview shows: standing facing the viewer (with the umbrella in the rain).</summary>
        private CharacterFrame PreviewFrame
        {
            get
            {
                CharacterSpriteSet s = _c.Sprites;
                if (s == null) return null;
                if (_c.NightMode)
                {
                    if (s.HasStandFront && s.StandFrontRight != null) return s.StandFrontRight;
                    return s.StandNoUmbrellaRight ?? s.IdleRight;
                }
                if (s.IdleRight != null && s.IdleRight.Front) return s.IdleRight;
                return s.StandRight ?? s.IdleRight;
            }
        }

        private void DrawCharacterPreview(Graphics g)
        {
            CharacterFrame f = PreviewFrame;
            if (f == null) return;
            Bitmap img = CharacterLooks.Recolored(_c.Kind, _c.Sprites, f, _c.Look);
            float scale = Math.Min((_previewRect.Height - 20f) / img.Height, (_previewRect.Width - 12f) / img.Width);
            scale = Math.Min(scale, 2.2f);
            float dw = img.Width * scale, dh = img.Height * scale;
            float x = _previewRect.X + (_previewRect.Width - dw) / 2f, y = _previewRect.Bottom - 10f - dh;
            GraphicsState st = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(img, x, y, dw, dh);
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale, scale);
            RainCharacter probe = new RainCharacter();
            probe.Kind = _c.Kind; probe.Sprites = _c.Sprites; probe.Look = _c.Look; probe.Facing = 1;
            CharacterLooks.DrawHat(g, probe, f, 0f, 0f, 1f);
            g.Restore(st);
        }

        private void DrawHeadWithHat(Graphics g, HatTile t)
        {
            CharacterFrame f = _c.Sprites != null ? (_c.Sprites.StandFrontRight ?? PreviewFrame) : null;
            if (f == null) return;
            float hx, ht, hw;
            if (!CharacterLooks.HeadOf(f, _c.Kind, out hx, out ht, out hw)) return;
            Bitmap img = CharacterLooks.Recolored(_c.Kind, _c.Sprites, f, _c.Look);
            float scale = 1.65f;
            float cx = t.Rect.X + t.Rect.Width / 2f, top = t.Rect.Y + 34f;
            GraphicsState st = g.Save();
            g.SetClip(new Rectangle(t.Rect.X + 2, t.Rect.Y + 2, t.Rect.Width - 4, t.Rect.Height - 24));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(cx - hx * scale, top - ht * scale);
            g.ScaleTransform(scale, scale);
            g.DrawImage(img, 0f, 0f, img.Width, img.Height);
            CharacterLooks.DrawHatShape(g, t.Id, hx, ht, hw, 1, f.Front, CharacterLooks.HairColor(_c.Look), 1f);
            g.Restore(st);
        }

        private void DrawRoundButton(Graphics g, Rectangle r, bool hover)
        {
            using (GraphicsPath p = VectorIcons.CreateRoundedRect(r, 13f))
            using (SolidBrush b = new SolidBrush(hover
                ? Color.FromArgb(_dark ? 60 : 30, _dark ? 255 : 0, _dark ? 255 : 0, _dark ? 255 : 0)
                : Color.FromArgb(_dark ? 28 : 14, _dark ? 255 : 0, _dark ? 255 : 0, _dark ? 255 : 0)))
            {
                g.FillPath(b, p);
            }
        }

        // ------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_closeRect.Contains(e.Location)) { Close(); return; }
            if (_resetRect.Contains(e.Location))
            {
                _c.Look.Reset();                         // back to the plain uniform
                if (_applyOutfit != null) _applyOutfit(_c);
                LayoutItems(_contentX);
                Changed();
                return;
            }
            if (_homeRect.Contains(e.Location))
            {
                if (_sendHome != null) _sendHome(_c);
                Close();
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                if (_tabRects[i].Contains(e.Location))
                {
                    if (_tab != i) { _tab = i; _hoverSwatch = _hoverHat = _hoverOutfit = -1; Invalidate(); }
                    return;
                }
            }
            if (_tab == 0)
            {
                foreach (Swatch s in _swatches)
                {
                    if (!s.Rect.Contains(e.Location)) continue;
                    _c.Look.SetColor(s.Part.Id, s.Option.Id);
                    Changed();
                    return;
                }
            }
            else if (_tab == 1)
            {
                foreach (HatTile t in _hats)
                {
                    if (!t.Rect.Contains(e.Location)) continue;
                    _c.Look.Hat = _c.Look.Hat == t.Id ? "" : t.Id;
                    Changed();
                    return;
                }
            }
            else
            {
                foreach (HatTile t in _outfits)
                {
                    if (!t.Rect.Contains(e.Location)) continue;
                    if (!OutfitAvailable(t.Id) || WornOutfit == t.Id) return;
                    _c.Look.Outfit = t.Id;
                    if (_applyOutfit != null) _applyOutfit(_c);
                    LayoutItems(_contentX);          // the colour parts depend on the outfit
                    Changed();
                    return;
                }
            }
            if (e.Y < 50)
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
            int hs = -1, hh = -1, htab = -1, ho = -1;
            if (_tab == 0) { for (int i = 0; i < _swatches.Count; i++) if (_swatches[i].Rect.Contains(e.Location)) { hs = i; break; } }
            else if (_tab == 1) { for (int i = 0; i < _hats.Count; i++) if (_hats[i].Rect.Contains(e.Location)) { hh = i; break; } }
            else { for (int i = 0; i < _outfits.Count; i++) if (_outfits[i].Rect.Contains(e.Location)) { ho = i; break; } }
            for (int i = 0; i < 3; i++) if (_tabRects[i].Contains(e.Location)) { htab = i; break; }
            bool hc = _closeRect.Contains(e.Location), hr = _resetRect.Contains(e.Location), hm = _homeRect.Contains(e.Location);
            if (hs != _hoverSwatch || hh != _hoverHat || ho != _hoverOutfit || htab != _hoverTab || hc != _hoverClose || hr != _hoverReset || hm != _hoverHome)
            {
                _hoverSwatch = hs; _hoverHat = hh; _hoverOutfit = ho; _hoverTab = htab; _hoverClose = hc; _hoverReset = hr; _hoverHome = hm;
                Invalidate();
            }
            bool outfitClickable = ho >= 0 && OutfitAvailable(_outfits[ho].Id);
            Cursor want = (hs >= 0 || hh >= 0 || outfitClickable || htab >= 0 || hc || hr || hm) ? Cursors.Hand : Cursors.Default;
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
            _hoverSwatch = _hoverHat = _hoverTab = _hoverOutfit = -1;
            _hoverClose = _hoverReset = _hoverHome = false;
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
                if (_liveTimer != null) { _liveTimer.Stop(); _liveTimer.Dispose(); }
                Region r = Region;
                Region = null;
                if (r != null) r.Dispose();
                _titleFont.Dispose(); _subFont.Dispose(); _tabFont.Dispose(); _headFont.Dispose();
                _valueFont.Dispose(); _labelFont.Dispose(); _btnFont.Dispose(); _smallFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
