using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// Right-click panel for dressing up one snowman: Hat / Face / Body / Clothes tabs.
    /// Changes apply live to the snowman's <see cref="SnowmanLook"/>.
    /// </summary>
    public class SnowmanDecorForm : Form
    {
        private class Option
        {
            public string Id, En, Idn;
            public Option(string id, string en, string idn) { Id = id; En = en; Idn = idn; }
        }

        private class Section
        {
            public string Group, En, Idn;
            public Option[] Options;
            public Section(string group, string en, string idn, Option[] options) { Group = group; En = en; Idn = idn; Options = options; }
        }

        private struct Tile
        {
            public Rectangle Rect;
            public string Group;
            public Option Option;
        }

        private static readonly string[] TabEn = { "Hat", "Face", "Body", "Clothes" };
        private static readonly string[] TabId = { "Topi", "Wajah", "Badan", "Pakaian" };

        private static readonly Section[][] Tabs = new Section[][]
        {
            new Section[]
            {
                new Section("hat", "", "", new Option[]
                {
                    new Option("tophat", "Top hat", "Topi tinggi"),
                    new Option("bobble", "Bobble hat", "Kupluk"),
                    new Option("crown", "Crown", "Mahkota"),
                    new Option("cowboy", "Cowboy hat", "Topi koboi"),
                    new Option("party", "Party hat", "Topi pesta"),
                    new Option("earmuffs", "Earmuffs", "Tutup telinga"),
                    new Option("viking", "Viking", "Viking"),
                    new Option("santa", "Santa hat", "Topi Santa"),
                    new Option("elf", "Elf hat", "Topi elf"),
                    new Option("antlers", "Antlers", "Tanduk rusa"),
                    new Option("headphones", "Headphones", "Headphone"),
                    new Option("pirate", "Pirate hat", "Bajak laut")
                })
            },
            new Section[]
            {
                new Section("expr", "Expression", "Ekspresi", new Option[]
                {
                    new Option("smile", "Smile", "Senyum"),
                    new Option("happy", "Happy", "Gembira"),
                    new Option("wink", "Wink", "Kedip"),
                    new Option("surprised", "Surprised", "Kaget"),
                    new Option("sleepy", "Sleepy", "Ngantuk"),
                    new Option("grumpy", "Grumpy", "Cemberut"),
                    new Option("blush", "Blushing", "Pipi merah")
                }),
                new Section("eyewear", "Eyewear", "Kacamata", new Option[]
                {
                    new Option("sunglasses", "Sunglasses", "Kacamata hitam"),
                    new Option("roundglasses", "Round glasses", "Kacamata bulat"),
                    new Option("monocle", "Monocle", "Monokel")
                }),
                new Section("nose", "Nose", "Hidung", new Option[]
                {
                    new Option("carrot", "Carrot", "Wortel"),
                    new Option("rednose", "Red nose", "Hidung merah"),
                    new Option("button", "Button nose", "Kancing")
                })
            },
            new Section[]
            {
                new Section("arms", "Arms", "Tangan", new Option[]
                {
                    new Option("twig", "Twig arms", "Ranting"),
                    new Option("mittens", "Mittens", "Sarung tangan")
                }),
                new Section("buttons", "Buttons", "Kancing", new Option[]
                {
                    new Option("coal", "Coal", "Arang"),
                    new Option("colorful", "Colorful", "Warna-warni")
                })
            },
            new Section[]
            {
                new Section("clothes", "", "", new Option[]
                {
                    new Option("scarf_red", "Red scarf", "Syal merah"),
                    new Option("scarf_green", "Green scarf", "Syal hijau"),
                    new Option("scarf_striped", "Striped scarf", "Syal belang"),
                    new Option("bowtie", "Bow tie", "Dasi kupu"),
                    new Option("tie", "Tie", "Dasi"),
                    new Option("lights", "Light necklace", "Kalung lampu"),
                    new Option("vest", "Vest", "Rompi"),
                    new Option("cape", "Cape", "Jubah")
                })
            }
        };

        private const int PAD = 16;
        private const int COLS = 4;
        private const int TILE_W = 80;
        private const int TILE_H = 72;
        private const int GAP = 8;
        private const int CONTENT_TOP = 94;

        private readonly Snowball _ball;
        private readonly Func<Snowball, bool> _isAlive;
        private readonly Action<Snowball> _shatter;
        private readonly bool _dark;
        private readonly bool _isId;
        private readonly Timer _liveTimer;

        private int _tab = 0;
        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly List<KeyValuePair<Point, string>> _headings = new List<KeyValuePair<Point, string>>();
        private Rectangle[] _tabRects = new Rectangle[4];
        private Rectangle _closeRect, _resetRect, _destroyRect;
        private int _hoverTile = -1, _hoverTab = -1;
        private bool _hoverClose, _hoverReset, _hoverDestroy;
        private bool _dragging;
        private Point _dragCursor, _dragForm;

        private readonly Font _titleFont = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _tabFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _headFont = new Font("Segoe UI", 11f, FontStyle.Bold, GraphicsUnit.Pixel);
        private readonly Font _labelFont = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _labelSmallFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _hintFont = new Font("Segoe UI", 11f, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font _btnFont = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel);

        public Snowball Ball { get { return _ball; } }

        public SnowmanDecorForm(Snowball ball, Func<Snowball, bool> isAlive, Action<Snowball> shatter, bool isDarkMode, bool isIndonesian)
        {
            _ball = ball;
            _isAlive = isAlive;
            _shatter = shatter;
            _dark = isDarkMode;
            _isId = isIndonesian;
            if (_ball.Look == null) _ball.Look = new SnowmanLook();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            KeyPreview = true;
            Size = new Size(PAD * 2 + COLS * TILE_W + (COLS - 1) * GAP, 526);
            BackColor = _dark ? Color.FromArgb(18, 22, 34) : Color.FromArgb(245, 249, 255);
            Opacity = 0.97;

            using (GraphicsPath path = VectorIcons.CreateRoundedRect(new RectangleF(0, 0, Width, Height), 22f))
            {
                Region = new Region(path);
            }

            int w = ClientSize.Width;
            _closeRect = new Rectangle(w - PAD - 26, 14, 26, 26);
            _resetRect = new Rectangle(_closeRect.Left - 34, 14, 26, 26);
            int tabW = (w - PAD * 2 - 8) / 4;
            for (int i = 0; i < 4; i++) _tabRects[i] = new Rectangle(PAD + 4 + i * tabW, 52, tabW, 30);
            _destroyRect = new Rectangle(w - PAD - 124, ClientSize.Height - 48, 124, 34);

            LayoutTab();

            // Close automatically if the snowman is shattered, melted or unstacked elsewhere
            _liveTimer = new Timer();
            _liveTimer.Interval = 300;
            _liveTimer.Tick += delegate
            {
                bool alive = false;
                try { alive = _ball.BallCount >= 3 && (_isAlive == null || _isAlive(_ball)); } catch { }
                if (!alive) Close();
            };
            _liveTimer.Start();
        }

        // ------------------------------------------------------------------
        // Look access
        // ------------------------------------------------------------------

        private string GetValue(string group)
        {
            SnowmanLook l = _ball.Look;
            switch (group)
            {
                case "hat": return l.Hat;
                case "expr": return l.Expression;
                case "eyewear": return l.Eyewear;
                case "nose": return l.Nose;
                case "arms": return l.Arms;
                case "buttons": return l.Buttons;
                case "clothes": return l.Clothes;
            }
            return "";
        }

        private static void SetValue(SnowmanLook l, string group, string value)
        {
            switch (group)
            {
                case "hat": l.Hat = value; break;
                case "expr": l.Expression = string.IsNullOrEmpty(value) ? SnowmanLook.DefaultExpression : value; break;
                case "eyewear": l.Eyewear = value; break;
                case "nose": l.Nose = value; break;
                case "arms": l.Arms = value; break;
                case "buttons": l.Buttons = value; break;
                case "clothes": l.Clothes = value; break;
            }
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------

        private void LayoutTab()
        {
            _tiles.Clear();
            _headings.Clear();
            int y = CONTENT_TOP;
            Section[] sections = Tabs[_tab];
            for (int s = 0; s < sections.Length; s++)
            {
                Section sec = sections[s];
                string title = _isId ? sec.Idn : sec.En;
                if (!string.IsNullOrEmpty(title))
                {
                    _headings.Add(new KeyValuePair<Point, string>(new Point(PAD + 2, y), title));
                    y += 20;
                }
                for (int i = 0; i < sec.Options.Length; i++)
                {
                    int col = i % COLS, row = i / COLS;
                    Tile t = new Tile();
                    t.Rect = new Rectangle(PAD + col * (TILE_W + GAP), y + row * (TILE_H + GAP), TILE_W, TILE_H);
                    t.Group = sec.Group;
                    t.Option = sec.Options[i];
                    _tiles.Add(t);
                }
                int rows = (sec.Options.Length + COLS - 1) / COLS;
                y += rows * TILE_H + (rows - 1) * GAP + 10;
            }
            _hoverTile = -1;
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

            // Body
            using (GraphicsPath formPath = VectorIcons.CreateRoundedRect(new RectangleF(0.5f, 0.5f, w - 1f, h - 1f), 22f))
            {
                Color top = _dark ? Color.FromArgb(250, 22, 30, 48) : Color.FromArgb(250, 246, 250, 255);
                Color bot = _dark ? Color.FromArgb(252, 12, 16, 26) : Color.FromArgb(252, 232, 240, 252);
                using (LinearGradientBrush bg = new LinearGradientBrush(new PointF(0, 0), new PointF(0, h), top, bot)) g.FillPath(bg, formPath);
                using (Pen border = new Pen(_dark ? Color.FromArgb(60, 130, 200, 255) : Color.FromArgb(90, 140, 185, 235), 1.2f)) g.DrawPath(border, formPath);
            }

            // Header
            string title = _isId ? "Pekan mode, tapi lebih dingin." : "Fashion week, but colder.";
            using (SolidBrush tb = new SolidBrush(textMain)) g.DrawString(title, _titleFont, tb, PAD, 16);
            DrawRoundButton(g, _resetRect, _hoverReset);
            using (Pen rp = new Pen(_hoverReset ? textMain : textMuted, 1.7f))
            {
                rp.EndCap = LineCap.ArrowAnchor;
                RectangleF ar = new RectangleF(_resetRect.X + 7.5f, _resetRect.Y + 7.5f, 11f, 11f);
                g.DrawArc(rp, ar, -60, 290);
            }
            DrawRoundButton(g, _closeRect, _hoverClose);
            using (Pen xp = new Pen(_hoverClose ? textMain : textMuted, 1.8f))
            {
                xp.StartCap = LineCap.Round; xp.EndCap = LineCap.Round;
                g.DrawLine(xp, _closeRect.X + 8, _closeRect.Y + 8, _closeRect.Right - 8, _closeRect.Bottom - 8);
                g.DrawLine(xp, _closeRect.Right - 8, _closeRect.Y + 8, _closeRect.X + 8, _closeRect.Bottom - 8);
            }

            // Tabs (segmented control)
            Rectangle tabBar = new Rectangle(PAD, 48, w - PAD * 2, 38);
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(tabBar, 19f))
            using (SolidBrush tbb = new SolidBrush(_dark ? Color.FromArgb(110, 30, 40, 60) : Color.FromArgb(160, 220, 230, 245)))
            {
                g.FillPath(tbb, tp);
            }
            StringFormat center = new StringFormat();
            center.Alignment = StringAlignment.Center;
            center.LineAlignment = StringAlignment.Center;
            for (int i = 0; i < 4; i++)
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
                using (SolidBrush lb = new SolidBrush(i == _tab ? textMain : textMuted))
                {
                    g.DrawString(_isId ? TabId[i] : TabEn[i], _tabFont, lb, r, center);
                }
            }

            // Section headings
            using (SolidBrush hb = new SolidBrush(textMuted))
            {
                foreach (KeyValuePair<Point, string> hd in _headings) g.DrawString(hd.Value, _headFont, hb, hd.Key);
            }

            // Tiles
            for (int i = 0; i < _tiles.Count; i++)
            {
                Tile t = _tiles[i];
                bool selected = GetValue(t.Group) == t.Option.Id;
                bool hover = (i == _hoverTile);

                Color tileBg = _dark
                    ? (selected ? Color.FromArgb(200, 48, 66, 96) : (hover ? Color.FromArgb(180, 40, 52, 76) : Color.FromArgb(115, 26, 34, 50)))
                    : (selected ? Color.FromArgb(255, 255, 255, 255) : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255)));
                Color tileBorder = selected ? accent
                    : (_dark ? Color.FromArgb(hover ? 110 : 35, 160, 210, 255) : Color.FromArgb(hover ? 150 : 65, 120, 160, 210));
                using (GraphicsPath tp = VectorIcons.CreateRoundedRect(t.Rect, 14f))
                {
                    using (SolidBrush tb = new SolidBrush(tileBg)) g.FillPath(tb, tp);
                    using (Pen tpn = new Pen(tileBorder, selected ? 2f : 1.1f)) g.DrawPath(tpn, tp);
                }

                DrawPreview(g, t);

                Font lf = _labelFont;
                string label = _isId ? t.Option.Idn : t.Option.En;
                if (g.MeasureString(label, lf).Width > t.Rect.Width - 6) lf = _labelSmallFont;
                using (SolidBrush lb = new SolidBrush(_dark ? Color.FromArgb(240, 245, 255) : textMain))
                {
                    g.DrawString(label, lf, lb, new Rectangle(t.Rect.X, t.Rect.Bottom - 21, t.Rect.Width, 18), center);
                }
            }

            // Footer
            string hint = _isId ? "Klik lagi untuk melepas" : "Click again to remove";
            using (SolidBrush hb = new SolidBrush(textMuted))
            {
                g.DrawString(hint, _hintFont, hb, PAD + 2, _destroyRect.Y + 9);
            }
            Color dBg = _hoverDestroy ? Color.FromArgb(70, 220, 38, 38) : (_dark ? Color.FromArgb(50, 40, 52, 72) : Color.FromArgb(25, 22, 32, 55));
            Color dBorder = _hoverDestroy ? Color.FromArgb(220, 38, 38) : (_dark ? Color.FromArgb(50, 160, 220, 255) : Color.FromArgb(65, 140, 175, 220));
            using (GraphicsPath dp = VectorIcons.CreateRoundedRect(_destroyRect, 17f))
            {
                using (SolidBrush b = new SolidBrush(dBg)) g.FillPath(b, dp);
                using (Pen p = new Pen(dBorder, 1.1f)) g.DrawPath(p, dp);
            }
            using (SolidBrush b = new SolidBrush(_hoverDestroy ? Color.FromArgb(235, 60, 60) : textMain))
            {
                g.DrawString(_isId ? "Hancurkan" : "Shatter", _btnFont, b, _destroyRect, center);
            }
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

        private void DrawPreview(Graphics g, Tile t)
        {
            float cx = t.Rect.X + t.Rect.Width * 0.5f;
            SnowmanLook look = new SnowmanLook();
            SetValue(look, t.Group, t.Option.Id);

            GraphicsState st = g.Save();
            g.SetClip(new Rectangle(t.Rect.X + 2, t.Rect.Y + 2, t.Rect.Width - 4, t.Rect.Height - 22));
            try
            {
                if (t.Group == "hat")
                {
                    // Snow head sitting in a little snow drift, like the reference
                    float hy = t.Rect.Y + 36f;
                    using (SolidBrush drift = new SolidBrush(_dark ? Color.FromArgb(255, 214, 228, 244) : Color.FromArgb(255, 226, 236, 248)))
                    {
                        g.FillEllipse(drift, cx - 30f, hy + 8f, 60f, 18f);
                    }
                    SnowmanRenderer.DrawHead(g, look, cx, hy, 15f, 1f);
                }
                else if (t.Group == "expr" || t.Group == "eyewear" || t.Group == "nose")
                {
                    SnowmanRenderer.DrawHead(g, look, cx - 2f, t.Rect.Y + 28f, 19f, 1f);
                }
                else
                {
                    // Torso and head for body/clothes options
                    float r1 = 16f, r2 = 13f, r3 = 10f;
                    float overlap12 = Math.Max(2f, Math.Min(r1, r2) * 0.18f);
                    float y2 = t.Rect.Y + 38f;
                    float y1 = y2 + r1 + r2 - overlap12;
                    SnowmanRenderer.DrawFigure(g, look, cx, y1, r1, r2, r3, 1f, false);
                }
            }
            finally
            {
                g.Restore(st);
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
                _ball.Look.Reset();
                Invalidate();
                return;
            }

            if (_destroyRect.Contains(e.Location))
            {
                if (_shatter != null) _shatter(_ball);
                Close();
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                if (_tabRects[i].Contains(e.Location))
                {
                    if (_tab != i) { _tab = i; LayoutTab(); Invalidate(); }
                    return;
                }
            }

            for (int i = 0; i < _tiles.Count; i++)
            {
                Tile t = _tiles[i];
                if (!t.Rect.Contains(e.Location)) continue;
                bool selected = GetValue(t.Group) == t.Option.Id;
                // Clicking the active item removes it (an expression is always kept)
                SetValue(_ball.Look, t.Group, (selected && t.Group != "expr") ? "" : t.Option.Id);
                Invalidate();
                return;
            }

            if (e.Y < 48)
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

            int ht = -1;
            for (int i = 0; i < _tiles.Count; i++) if (_tiles[i].Rect.Contains(e.Location)) { ht = i; break; }
            int htab = -1;
            for (int i = 0; i < 4; i++) if (_tabRects[i].Contains(e.Location)) { htab = i; break; }
            bool hc = _closeRect.Contains(e.Location);
            bool hr = _resetRect.Contains(e.Location);
            bool hd = _destroyRect.Contains(e.Location);

            if (ht != _hoverTile || htab != _hoverTab || hc != _hoverClose || hr != _hoverReset || hd != _hoverDestroy)
            {
                _hoverTile = ht; _hoverTab = htab; _hoverClose = hc; _hoverReset = hr; _hoverDestroy = hd;
                Invalidate();
            }
            Cursor want = (ht >= 0 || htab >= 0 || hc || hr || hd) ? Cursors.Hand : Cursors.Default;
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
            _hoverTile = -1; _hoverTab = -1; _hoverClose = _hoverReset = _hoverDestroy = false;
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
                _titleFont.Dispose(); _tabFont.Dispose(); _headFont.Dispose(); _labelFont.Dispose();
                _labelSmallFont.Dispose(); _hintFont.Dispose(); _btnFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
