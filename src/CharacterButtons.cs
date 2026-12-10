using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using BoWeather.Particles;

namespace BoWeather
{
    /// <summary>
    /// Reusable side-by-side "+ Schoolgirl" / "+ Schoolboy" buttons shared by every season's tool panel.
    /// Shows umbrella poses in rain and no-umbrella poses in dry weather, and spawns on the primary overlay.
    /// </summary>
    internal class CharacterButtons
    {
        private static readonly string[] Kinds = { "girl", "boy" };
        private static readonly string[] NamesId = { "Siswi", "Siswa" };
        private static readonly string[] NamesEn = { "Schoolgirl", "Schoolboy" };

        public Rectangle Rect;
        private readonly bool _rainPreview;
        private int _hover = -1;
        private int _lastCount = -1;
        private bool _waitingForSprites;

        public CharacterButtons(Rectangle rect, bool rainPreview)
        {
            Rect = rect;
            _rainPreview = rainPreview;
            CharacterSprites.PreloadAsync();
        }

        private Rectangle TileRect(int i)
        {
            int leftW = (Rect.Width - 10) / 2;
            return i == 0
                ? new Rectangle(Rect.X, Rect.Y, leftW, Rect.Height)
                : new Rectangle(Rect.X + leftW + 10, Rect.Y, Rect.Width - leftW - 10, Rect.Height);
        }

        public static bool CanAdd(int i)
        {
            return RainManager.RequestAddCharacter != null
                && RainManager.TotalCharacters < RainManager.MaxCharacters
                && CharacterSprites.IsAvailable(Kinds[i]);
        }

        public bool SpritesReady
        {
            get
            {
                for (int i = 0; i < 2; i++)
                {
                    if (CharacterSprites.IsAvailable(Kinds[i]) && CharacterSprites.TryGetLoaded(Kinds[i]) == null) return false;
                }
                return true;
            }
        }

        public bool Clickable
        {
            get { return _hover >= 0 && CanAdd(_hover); }
        }

        /// <summary>Attaches a lightweight polling timer to repaint a host panel once background sprite loading finishes.</summary>
        public Timer StartSpriteTimer(Form host)
        {
            Timer t = new Timer();
            t.Interval = 150;
            t.Tick += delegate
            {
                if (host == null || host.IsDisposed) { t.Stop(); return; }
                if (!_waitingForSprites)
                {
                    if (SpritesReady) t.Stop();
                    return;
                }
                if (SpritesReady)
                {
                    _waitingForSprites = false;
                    t.Stop();
                    host.Invalidate();
                }
            };
            t.Start();
            return t;
        }

        public bool MouseMove(Point p)
        {
            int hv = -1;
            for (int i = 0; i < 2; i++)
            {
                if (TileRect(i).Contains(p)) { hv = i; break; }
            }
            bool changed = hv != _hover || _lastCount != RainManager.TotalCharacters;
            _hover = hv;
            return changed;
        }

        public void MouseLeave() { _hover = -1; }

        public bool MouseDown(Point p)
        {
            for (int i = 0; i < 2; i++)
            {
                if (!TileRect(i).Contains(p)) continue;
                if (CanAdd(i)) RainManager.RequestAddCharacter(Kinds[i]);
                return true;
            }
            return false;
        }

        public void Paint(Graphics g, bool dark, bool isId, Color textMain, Color textSub, Color textMuted, Color accent, string subtitlePrefix = null)
        {
            int count = RainManager.TotalCharacters;
            _lastCount = count;
            bool compact = Rect.Height < 60;
            Font nameFont = new Font("Segoe UI", 14f, FontStyle.Bold, GraphicsUnit.Pixel);
            Font smallFont = new Font("Segoe UI", 10.5f, FontStyle.Regular, GraphicsUnit.Pixel);
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    Rectangle r = TileRect(i);
                    bool can = CanAdd(i);
                    bool hover = _hover == i && can;

                    Color bg = dark
                        ? (hover ? Color.FromArgb(190, 44, 52, 70) : Color.FromArgb(115, 26, 34, 50))
                        : (hover ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(185, 255, 255, 255));
                    if (!can) bg = Color.FromArgb(bg.A / 2, bg);
                    Color border = dark
                        ? Color.FromArgb(hover ? 120 : 40, 200, 215, 240)
                        : Color.FromArgb(hover ? 150 : 65, 130, 150, 190);
                    if (hover && accent != Color.Empty)
                    {
                        border = Color.FromArgb(150, accent);
                    }

                    using (GraphicsPath tp = VectorIcons.CreateRoundedRect(r, 16f))
                    {
                        using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, tp);
                        using (Pen p = new Pen(border, 1.1f)) g.DrawPath(p, tp);
                    }

                    CharacterSpriteSet sp = CharacterSprites.TryGetLoaded(Kinds[i]);
                    CharacterFrame fr = null;
                    if (sp != null)
                    {
                        fr = _rainPreview ? sp.IdleRight : (sp.StandFrontRight ?? sp.StandNoUmbrellaRight ?? sp.IdleRight);
                    }

                    if (fr != null)
                    {
                        float boxW = 40f, boxH = r.Height - 8f;
                        float sc = Math.Min(boxH / fr.Image.Height, boxW / fr.Image.Width);
                        float dw = fr.Image.Width * sc, dh = fr.Image.Height * sc;
                        GraphicsState st = g.Save();
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(fr.Image, r.X + 8 + (boxW - dw) / 2f, r.Y + (r.Height - dh) / 2f, dw, dh);
                        g.Restore(st);
                    }
                    else
                    {
                        _waitingForSprites = true;
                        using (SolidBrush pb = new SolidBrush(Color.FromArgb(120, textMain)))
                        {
                            float hy = r.Y + (compact ? 10f : 12f);
                            g.FillEllipse(pb, r.X + 22, hy, 12, 12);
                            using (GraphicsPath body = VectorIcons.CreateRoundedRect(new RectangleF(r.X + 20, hy + 14, 16, compact ? 22f : 26f), 6f))
                            {
                                g.FillPath(pb, body);
                            }
                        }
                    }

                    int titleY = r.Y + (compact ? 8 : 11);
                    int subY = r.Y + (compact ? 30 : 35);
                    using (SolidBrush nb = new SolidBrush(can ? textMain : textMuted))
                    {
                        g.DrawString("+ " + (isId ? NamesId[i] : NamesEn[i]), nameFont, nb, r.X + 54, titleY);
                    }

                    string sub;
                    if (!CharacterSprites.IsAvailable(Kinds[i]))
                    {
                        sub = isId ? "Gambar tidak ditemukan" : "Images not found";
                    }
                    else if (!string.IsNullOrEmpty(subtitlePrefix))
                    {
                        sub = subtitlePrefix + count + "/" + RainManager.MaxCharacters;
                    }
                    else
                    {
                        sub = (isId ? "Di layar: " : "On screen: ") + count + "/" + RainManager.MaxCharacters;
                    }

                    using (SolidBrush db = new SolidBrush(textSub))
                    {
                        g.DrawString(sub, smallFont, db, r.X + 54, subY);
                    }
                }
            }
            finally
            {
                nameFont.Dispose();
                smallFont.Dispose();
            }
        }
    }
}
