using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using BoWeather;

namespace BoWeather.Particles
{
    /// <summary>One pose, pre-scaled to display size. Positions are relative to the character's feet.</summary>
    public class CharacterFrame
    {
        public Bitmap Image;
        public float OffsetX;       // where the character's X is inside Image
        public float OffsetY;       // where the feet line is inside Image
        public bool HasCanopy;
        public float CanopyCx;      // umbrella canopy, relative to (X, feet)
        public float CanopyTop;
        public float CanopyRim;
        public float CanopyHalfW;
        public bool HasNet;         // butterfly net in the picture (found from its green rim)
        public float NetRimX, NetRimY;   // rim centre, relative to (X, feet): where it catches
        public float NetBagX, NetBagY;   // inside the mesh bag: where caught fireflies glow

        public bool HasJar;         // holding a glass jar (jar_carry_*): where its fireflies glow
        public float JarX, JarY;

        // Outfits (CharacterLooks): facing the viewer (hats drawn from the front), part analysis, recoloured pictures
        public bool Front;
        public object LookInfo;
        public Dictionary<string, Bitmap> LookCache;

        // Light from a firefly jar, Christmas tree, or sakura lantern falling on character: [0] = left, [1] = right
        public Bitmap[] JarLit;
        public Bitmap[] TreeLit;
        public Bitmap[] LanternLit;

        // Cached raised waving palm anchor inside Image (for handheld Sakura Sensu fan & Hanami dango)
        public int WaveHandState;   // 0=unchecked, 1=found, -1=none
        public float WaveHandX, WaveHandY;
        public int WaveHandSide;    // -1=left of sprite center, +1=right
    }

    public class CharacterSpriteSet
    {
        // Which outfit these pictures show ("" = the school uniform) and where it can be worn
        public string Outfit = "";
        public bool SupportsRain, SupportsNight;
        // Scale / anchor of the walk cycle, reused when an outfit folder is loaded
        public Size LoadCanvas;
        public float LoadScale, LoadAnchorX;

        public CharacterFrame[] WalkRight, WalkLeft;
        public CharacterFrame IdleRight, IdleLeft, BackRight, BackLeft, UpRight, UpLeft;

        // Side-view standing with the umbrella (idle_side): facing each other, standing together
        public CharacterFrame StandRight, StandLeft;

        // Optional poses. When a file is missing these point at a stand-in pose and the Has* flag is false.
        public CharacterFrame DownRight, DownLeft;          // look_down: looking into a bucket
        public CharacterFrame WaveRight, WaveLeft;          // wave: waving / smiling at a click
        public CharacterFrame RainbowRight, RainbowLeft;    // rainbow: umbrella closed, pointing at the rainbow
        public CharacterFrame HeldRight, HeldLeft;          // held: lifted by the mouse
        public bool HasDown, HasWave, HasRainbow, HasHeld, HasStand;

        // Optional, for walking / standing under the other character's umbrella
        public CharacterFrame[] WalkNoUmbrellaRight, WalkNoUmbrellaLeft;
        public CharacterFrame StandNoUmbrellaRight, StandNoUmbrellaLeft;

        // Bus stop poses (umbrella closed): standing side-on, standing facing the viewer, sitting on the bench
        public CharacterFrame ShelterSideRight, ShelterSideLeft;
        public CharacterFrame ShelterFrontRight, ShelterFrontLeft;
        public CharacterFrame SitRight, SitLeft;
        public bool HasShelter, HasSit;

        // Without an umbrella, facing the viewer (stand_idle): firefly nights
        public CharacterFrame StandFrontRight, StandFrontLeft;
        public bool HasStandFront;
        // Without an umbrella: waving and being carried by the mouse (firefly nights)
        public CharacterFrame WaveNoUmbrellaRight, WaveNoUmbrellaLeft;
        public CharacterFrame HeldNoUmbrellaRight, HeldNoUmbrellaLeft;
        public bool HasWaveNoUmbrella, HasHeldNoUmbrella;

        // Catching fireflies with a butterfly net (catch_net_*): stand, swing start / mid / end, look inside.
        // HasNet only when all five exist. Walking with the net (catch_net_walk_right_1..6) is optional.
        public CharacterFrame NetStandRight, NetStandLeft, NetLookRight, NetLookLeft;
        public CharacterFrame[] NetSwingRight, NetSwingLeft;
        public CharacterFrame[] NetWalkRight, NetWalkLeft;
        public bool HasNet;

        // Optional: crouching to look into a standing jar (jar_look); otherwise the side-on standing pose
        public CharacterFrame JarLookRight, JarLookLeft;
        public bool HasJarLook;

        // Carrying a standing jar somewhere else (jar_carry_walk_right_1..6 + jar_carry_stand), opening its lid
        // (jar_open), watching the fireflies fly away (look_up_noumbrella). Has* false when missing.
        public CharacterFrame[] JarCarryWalkRight, JarCarryWalkLeft;
        public CharacterFrame JarCarryStandRight, JarCarryStandLeft;
        public bool HasJarCarry;
        public CharacterFrame JarOpenRight, JarOpenLeft;
        public bool HasJarOpen;
        public float JarOpenReach;           // jar centre distance in front of the character while opening it
        public CharacterFrame LookUpNightRight, LookUpNightLeft;
        public bool HasLookUpNight;

        // Snow season expressive poses (snowball fight, warming hands, hot cocoa)
        public CharacterFrame SnowScoopRight, SnowScoopLeft;
        public CharacterFrame SnowThrow1Right, SnowThrow1Left;
        public CharacterFrame SnowThrow2Right, SnowThrow2Left;
        public CharacterFrame SnowHitRight, SnowHitLeft;
        public bool HasSnowFight;
        public CharacterFrame WarmHandsRight, WarmHandsLeft;
        public bool HasWarmHands;
        public CharacterFrame HotCocoaRight, HotCocoaLeft;
        public bool HasHotCocoa;

        // Autumn season expressive poses (leaf toss, mini broom sweep, yaki-imo, hot tea)
        public CharacterFrame LeafScoopRight, LeafScoopLeft;
        public CharacterFrame LeafTossRight, LeafTossLeft;
        public bool HasLeafToss;
        public CharacterFrame LeafSweep1Right, LeafSweep1Left;
        public CharacterFrame LeafSweep2Right, LeafSweep2Left;
        public bool HasLeafSweep;
        public CharacterFrame YakiImoRight, YakiImoLeft;
        public bool HasYakiImo;
        public CharacterFrame HotTeaRight, HotTeaLeft;
        public bool HasHotTea;

        // Crouching-petting 4-frame sequence (cat_pet_1..4, reaches hand gently onto cat's head; falls back to cat_pet / JarOpen)
        public CharacterFrame[] CatPetRight, CatPetLeft;
        public bool HasCatPet;

        // Nekojarashi cat-teaser 4-frame sequence (cat_play_1..4, wooden wand + string + pink feather)
        public CharacterFrame[] CatPlayRight, CatPlayLeft;
        public bool HasCatPlay;
    }
    /// <summary>
    /// Loads the rain characters from assets/characters/&lt;kind&gt;/ (walk_right_1..6, idle, look_back,
    /// look_up). Every pose is scaled to the same height with the feet on one line, and the umbrella
    /// canopy is found from its blue colour so rain can bounce off it in every pose.
    /// </summary>
    public static class CharacterSprites
    {
        public const float DisplayHeight = 150f;
        public const int WalkFrames = 6;
        public static readonly string[] Kinds = { "girl", "boy" };

        private static readonly Dictionary<string, CharacterSpriteSet> _cache = new Dictionary<string, CharacterSpriteSet>();
        private static readonly object _lock = new object();
        private static string _root = null;
        private static bool _rootSearched = false;

        private static string FindRoot()
        {
            if (_rootSearched) return _root;
            _rootSearched = true;
            string asmDir = "";
            try { asmDir = Path.GetDirectoryName(typeof(CharacterSprites).Assembly.Location) ?? ""; } catch { }
            string[] candidates =
            {
                Path.Combine(asmDir, "assets", "characters"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "characters"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "assets", "characters"),
                Path.Combine(Environment.CurrentDirectory, "assets", "characters")
            };
            foreach (string c in candidates)
            {
                try
                {
                    if (Directory.Exists(c) && File.Exists(Path.Combine(c, "girl", "walk_right_1.png"))) { _root = c; break; }
                }
                catch { }
            }
            return _root;
        }

        public static bool IsAvailable(string kind)
        {
            string root = FindRoot();
            return root != null && File.Exists(Path.Combine(root, kind, "walk_right_1.png")) && File.Exists(Path.Combine(root, kind, "idle.png"));
        }

        private static volatile bool _preloadStarted = false;

        /// <summary>Loads both characters on a background thread (started when it starts raining),
        /// so neither the Rain Tools panel nor "+ character" has to wait for the images.</summary>
        public static void PreloadAsync()
        {
            if (_preloadStarted) return;
            _preloadStarted = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    foreach (string k in Kinds) if (IsAvailable(k)) Get(k);
                    foreach (string k in Kinds) if (IsAvailable(k)) foreach (string o in OutfitsFor(k)) GetOutfit(k, o);
                }
                catch { }
            });
        }

        /// <summary>The sprites if they are already loaded, otherwise null (never blocks).</summary>
        public static CharacterSpriteSet TryGetLoaded(string kind)
        {
            if (!System.Threading.Monitor.TryEnter(_lock)) return null;
            try
            {
                CharacterSpriteSet set;
                return _cache.TryGetValue(kind, out set) ? set : null;
            }
            finally
            {
                System.Threading.Monitor.Exit(_lock);
            }
        }

        /// <summary>Returns the sprites for a character, loading them the first time. Null if the files are missing.</summary>
        public static CharacterSpriteSet Get(string kind)
        {
            lock (_lock)
            {
                CharacterSpriteSet set;
                if (_cache.TryGetValue(kind, out set)) return set;
                set = null;
                try { set = Load(kind); } catch { set = null; }
                _cache[kind] = set;
                return set;
            }
        }

        /// <summary>Outfit folders of a character (assets/characters/&lt;kind&gt;/outfits/&lt;name&gt;) that have a walk cycle.</summary>
        public static string[] OutfitsFor(string kind)
        {
            List<string> list = new List<string>();
            try
            {
                string root = FindRoot();
                string dir = root != null ? Path.Combine(Path.Combine(root, kind), "outfits") : null;
                if (dir != null && Directory.Exists(dir))
                {
                    foreach (string d in Directory.GetDirectories(dir))
                    {
                        if (File.Exists(Path.Combine(d, "walk_noumbrella_right_1.png")) || File.Exists(Path.Combine(d, "walk_right_1.png")))
                            list.Add(Path.GetFileName(d));
                    }
                }
            }
            catch { }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }

        /// <summary>The pictures of an outfit (loaded the first time, on the character's scale). Null if missing.</summary>
        public static CharacterSpriteSet GetOutfit(string kind, string outfit)
        {
            if (string.IsNullOrEmpty(outfit)) return Get(kind);
            lock (_lock)
            {
                string key = kind + "/" + outfit;
                CharacterSpriteSet set;
                if (_cache.TryGetValue(key, out set)) return set;
                set = null;
                try
                {
                    CharacterSpriteSet baseSet = Get(kind);
                    string root = FindRoot();
                    string dir = root != null ? Path.Combine(Path.Combine(Path.Combine(root, kind), "outfits"), outfit) : null;
                    if (baseSet != null && dir != null && Directory.Exists(dir))
                    {
                        LoadContext ctx = new LoadContext();
                        ctx.Kind = kind;
                        ctx.Dir = dir;
                        ctx.Canvas = baseSet.LoadCanvas;
                        ctx.Scale = baseSet.LoadScale;
                        ctx.AnchorX = baseSet.LoadAnchorX;
                        ctx.KeepWhite = true;
                        set = LoadSet(ctx, outfit);
                    }
                }
                catch { set = null; }
                _cache[key] = set;
                return set;
            }
        }

        /// <summary>True if the outfit has pictures for rain (night = false) or firefly nights (night = true).</summary>
        public static bool OutfitWorksIn(string kind, string outfit, bool night)
        {
            CharacterSpriteSet s = GetOutfit(kind, outfit);
            return s != null && (night ? s.SupportsNight : s.SupportsRain);
        }

        /// <summary>The pictures a character wears: its chosen outfit when it has pictures for this season, else the uniform.</summary>
        public static CharacterSpriteSet ForLook(string kind, CharacterLook look, bool night)
        {
            CharacterSpriteSet b = Get(kind);
            if (look == null || string.IsNullOrEmpty(look.Outfit)) return b;
            return OutfitWorksIn(kind, look.Outfit, night) ? GetOutfit(kind, look.Outfit) : b;
        }

        private struct Scan
        {
            public Rectangle Body;      // opaque pixels
            public Rectangle Canopy;    // blue umbrella pixels (Width = 0 if none)
            public bool HasNet;
            public PointF NetRim, NetBag;   // source pixels
            public bool HasJar;
            public PointF JarPt;            // middle of a held jar's glass (source pixels)
        }

        /// <summary>
        /// Finds a butterfly net: the centre of its green rim, and a point inside the grey mesh bag
        /// (halfway between the rim centre and the middle of the mesh near it).
        /// </summary>
        private static void ScanNet(int[] px, int w, int h, ref Scan s)
        {
            long gx = 0, gy = 0;
            int gn = 0;
            for (int i = 0; i < px.Length; i++)
            {
                int p = px[i];
                if (((p >> 24) & 255) < 100) continue;
                int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                if (G > R + 40 && G > B + 30) { gx += i % w; gy += i / w; gn++; }
            }
            if (gn < 150) return;
            float rx = gx / (float)gn, ry = gy / (float)gn;
            long mx = 0, my = 0;
            int mn = 0;
            int x0 = Math.Max(0, (int)rx - 90), x1 = Math.Min(w - 1, (int)rx + 90);
            int y0 = Math.Max(0, (int)ry - 90), y1 = Math.Min(h - 1, (int)ry + 90);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    if ((x - rx) * (x - rx) + (y - ry) * (y - ry) > 90f * 90f) continue;
                    int p = px[y * w + x];
                    if (((p >> 24) & 255) < 30) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    int hi = Math.Max(R, Math.Max(G, B)), lo = Math.Min(R, Math.Min(G, B));
                    if (hi - lo < 22 && hi > 90 && hi < 238) { mx += x; my += y; mn++; }
                }
            }
            float bx = mn > 0 ? mx / (float)mn : rx, by = mn > 0 ? my / (float)mn : ry;
            s.HasNet = true;
            s.NetRim = new PointF(rx, ry);
            s.NetBag = new PointF((rx + bx) * 0.5f, (ry + by) * 0.5f);
        }

        private static Scan ScanImage(Bitmap src, int jarSide = 0)
        {
            int w = src.Width, h = src.Height;
            int[] px = new int[w * h];
            using (Bitmap b = src.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format32bppArgb))
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
            }
            int l = w, t = h, r = -1, bo = -1, ul = w, ut = h, ur = -1, ub = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    int p = px[row + x];
                    int A = (p >> 24) & 255;
                    if (A < 20) continue;
                    if (x < l) l = x;
                    if (x > r) r = x;
                    if (y < t) t = y;
                    if (y > bo) bo = y;
                    if (A < 120) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    if (B > 190 && G > 150 && R < 175 && B - R > 45)
                    {
                        if (x < ul) ul = x;
                        if (x > ur) ur = x;
                        if (y < ut) ut = y;
                        if (y > ub) ub = y;
                    }
                }
            }
            Scan s = new Scan();
            s.Body = (r < 0) ? new Rectangle(0, 0, w, h) : Rectangle.FromLTRB(l, t, r + 1, bo + 1);
            s.Canopy = (ur < 0) ? Rectangle.Empty : Rectangle.FromLTRB(ul, ut, ur + 1, ub + 1);
            ScanNet(px, w, h, ref s);
            if (jarSide != 0) ScanJar(px, w, jarSide, ref s);
            return s;
        }

        /// <summary>
        /// The images have a light grey shadow under the feet, which looks like a white patch on a dark
        /// desktop. Turn the light, colourless pixels near the bottom into a soft dark shadow.
        /// </summary>
        private static Bitmap WithDarkShadow(Bitmap src, Rectangle body)
        {
            int w = src.Width, h = src.Height;
            Bitmap b = src.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format32bppArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int[] px = new int[w * h];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            int y0 = Math.Max(0, body.Bottom - (int)(body.Height * 0.045f));
            // Extend the band upward while rows still contain cool/neutral light-grey ground shadow (without touching warm skin or pink yukata fabric)
            float maxBand = body.Height < h * 0.45f ? 0.14f : 0.085f;
            int yMin = Math.Max(0, body.Bottom - (int)(body.Height * maxBand));
            while (y0 > yMin)
            {
                int light = 0;
                for (int x = body.Left; x < body.Right; x++)
                {
                    int p = px[(y0 - 1) * w + x];
                    if (((p >> 24) & 255) < 150) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    int mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B));
                    if (mn > 170 && mx - mn < 28 && B >= R - 2) light++;
                }
                if (light < 6) break;
                y0--;
            }
            for (int y = y0; y < Math.Min(h, body.Bottom + 1); y++)
            {
                for (int x = body.Left; x < body.Right; x++)
                {
                    int p = px[y * w + x];
                    int A = (p >> 24) & 255;
                    if (A < 8) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    int mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B));
                    if (mn > 170 && mx - mn < 28 && B >= R - 2)
                    {
                        int na = (int)(A * 0.32f);
                        px[y * w + x] = (na << 24) | (12 << 16) | (18 << 8) | 30;
                    }
                }
            }
            Marshal.Copy(px, 0, d.Scan0, px.Length);
            b.UnlockBits(d);
            return b;
        }

        /// <summary>
        /// Some generated poses keep a patch of the white background between the legs. Pure white,
        /// colourless pixels in the leg area (below the hips, above the shadow) are made transparent.
        /// </summary>
        private static void ClearLegGap(Bitmap b, Rectangle body)
        {
            int w = b.Width, h = b.Height;
            int y0 = body.Top + (int)(body.Height * 0.72f);
            int y1 = body.Bottom - (int)(body.Height * 0.05f);
            if (y1 <= y0) return;
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int[] px = new int[w * h];
            Marshal.Copy(d.Scan0, px, 0, px.Length);
            for (int y = y0; y < y1 && y < h; y++)
            {
                for (int x = body.Left; x < body.Right && x < w; x++)
                {
                    int p = px[y * w + x];
                    if (((p >> 24) & 255) < 200) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    int mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B));
                    if (mn > 236 && mx - mn < 12) px[y * w + x] = 0;
                }
            }
            Marshal.Copy(px, 0, d.Scan0, px.Length);
            b.UnlockBits(d);
        }

        /// <summary>
        /// Scales the region <paramref name="region"/> of src so the body is DisplayHeight tall.
        /// anchorX is the source x that becomes the character's X.
        /// </summary>
        private static CharacterFrame Build(Bitmap src, Rectangle region, float s, float anchorX, Rectangle canopy, bool mirror, float sx = 1f)
        {
            int pad = 2;
            int dw = (int)Math.Ceiling(region.Width * s * sx) + pad * 2;
            int dh = (int)Math.Ceiling(region.Height * s) + pad * 2;

            Bitmap dst = new Bitmap(dw, dh, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                if (mirror)
                {
                    g.TranslateTransform(dw, 0f);
                    g.ScaleTransform(-1f, 1f);
                }
                g.DrawImage(src, new RectangleF(pad, pad, region.Width * s * sx, region.Height * s), region, GraphicsUnit.Pixel);
            }

            CharacterFrame f = new CharacterFrame();
            f.Image = dst;
            float ax = pad + (anchorX - region.Left) * s * sx;
            f.OffsetX = mirror ? dw - ax : ax;
            f.OffsetY = pad + region.Height * s;   // feet (bottom of the body, incl. the drawn shadow)

            if (canopy.Width > 0)
            {
                float feetSrc = region.Bottom;
                float cx = (canopy.Left + canopy.Width * 0.5f - anchorX) * s * sx;
                f.HasCanopy = true;
                f.CanopyCx = mirror ? -cx : cx;
                f.CanopyHalfW = canopy.Width * 0.5f * s * sx;
                f.CanopyTop = (canopy.Top - feetSrc) * s;
                f.CanopyRim = (canopy.Bottom - feetSrc) * s;
            }
            return f;
        }

        /// <summary>Copies the net found in the source picture into the frame (display units, relative to X / feet).</summary>
        private static CharacterFrame WithNet(CharacterFrame f, Scan sc, Rectangle region, float s, float anchorX, bool mirror)
        {
            if (!sc.HasNet) return f;
            float feetSrc = region.Bottom;
            float rx = (sc.NetRim.X - anchorX) * s, bx = (sc.NetBag.X - anchorX) * s;
            f.HasNet = true;
            f.NetRimX = mirror ? -rx : rx;
            f.NetBagX = mirror ? -bx : bx;
            f.NetRimY = (sc.NetRim.Y - feetSrc) * s;
            f.NetBagY = (sc.NetBag.Y - feetSrc) * s;
            return f;
        }

        /// <summary>Copies the net and the held jar found in the source picture into the frame (display units, relative to X / feet).</summary>
        private static CharacterFrame WithExtras(CharacterFrame f, Scan sc, Rectangle region, float s, float anchorX, bool mirror)
        {
            WithNet(f, sc, region, s, anchorX, mirror);
            if (!sc.HasJar) return f;
            float jx = (sc.JarPt.X - anchorX) * s;
            f.HasJar = true;
            f.JarX = mirror ? -jx : jx;
            f.JarY = (sc.JarPt.Y - region.Bottom) * s;
            return f;
        }

        /// <summary>
        /// Finds a glass jar held in front of the chest: light, slightly cool pixels on the facing side
        /// (jarSide +1 = right), between 20% and 62% of the body height from the top. JarPt = their centre.
        /// </summary>
        private static void ScanJar(int[] px, int w, int jarSide, ref Scan s)
        {
            Rectangle body = s.Body;
            int cx = body.Left + body.Width / 2;
            int x0 = jarSide > 0 ? cx : body.Left, x1 = jarSide > 0 ? body.Right : cx;
            int y0 = body.Top + (int)(body.Height * 0.2f), y1 = body.Top + (int)(body.Height * 0.62f);
            long sx = 0, sy = 0;
            int n = 0;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    int p = px[y * w + x];
                    if (((p >> 24) & 255) < 200) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    if (R > 200 && G > 212 && B > 218 && B - R >= 6 && B - R <= 35) { sx += x; sy += y; n++; }
                }
            }
            if (n < 60) return;
            s.HasJar = true;
            s.JarPt = new PointF(sx / (float)n, sy / (float)n);
        }

        /// <summary>
        /// The firefly-green light a jar standing at the character's feet throws on them: the character's
        /// silhouette in light green, strongest on the side facing the jar and low down, fading upwards.
        /// side: -1 = jar on the left, +1 = on the right. Built once per frame and side, then cached.
        /// </summary>
        public static Bitmap JarLitOverlay(CharacterFrame f, int side)
        {
            if (f == null || f.Image == null) return null;
            if (f.JarLit == null) f.JarLit = new Bitmap[2];
            int k = side > 0 ? 1 : 0;
            if (f.JarLit[k] != null) return f.JarLit[k];

            int w = f.Image.Width, h = f.Image.Height;
            int[] px = new int[w * h];
            using (Bitmap copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(f.Image, 0, 0);
                BitmapData d = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                copy.UnlockBits(d);
            }
            float lightY = f.OffsetY - 24f;   // about the middle of the jar
            for (int y = 0; y < h; y++)
            {
                float fy = 1f - Math.Abs(y - lightY) / 85f;
                fy = 0.08f + 0.92f * Math.Max(0f, Math.Min(1f, fy)) * Math.Max(0f, Math.Min(1f, fy));
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    int a = (px[i] >> 24) & 255;
                    if (a < 8) { px[i] = 0; continue; }
                    float u = w > 1 ? x / (float)(w - 1) : 0.5f;
                    float fx = 0.15f + 0.85f * (float)Math.Pow(side > 0 ? u : 1f - u, 2.0);
                    int na = (int)(a * fx * fy * 0.5f);
                    px[i] = (na << 24) | (215 << 16) | (255 << 8) | 140;
                }
            }
            Bitmap o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData od = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, od.Scan0, px.Length);
            o.UnlockBits(od);
            f.JarLit[k] = o;
            return o;
        }

        /// <summary>
        /// Locates and caches the raised waving palm center inside a wave_noumbrella frame's display image
        /// so handheld props (Sensu fan, Hanami dango) tuck cleanly behind the raised open hand.
        /// </summary>
        public static bool TryGetWaveHand(CharacterFrame f, out float hx, out float hy, out int side)
        {
            hx = hy = 0f;
            side = -1;
            if (f == null || f.Image == null) return false;
            if (f.WaveHandState != 0)
            {
                if (f.WaveHandState < 0) return false;
                hx = f.WaveHandX; hy = f.WaveHandY; side = f.WaveHandSide;
                return true;
            }
            int w = f.Image.Width, h = f.Image.Height;
            int[] px = new int[w * h];
            using (Bitmap copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(f.Image, 0, 0);
                BitmapData d = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                copy.UnlockBits(d);
            }
            int top = h, bot = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (((px[row + x] >> 24) & 255) > 30)
                    {
                        if (y < top) top = y;
                        if (y > bot) bot = y;
                        break;
                    }
                }
            }
            int bh = bot - top + 1;
            if (bh < 24) { f.WaveHandState = -1; return false; }

            int ya = top + (int)(bh * 0.14f);
            int yb = Math.Min(h - 1, top + (int)(bh * 0.44f));
            int minX = w, maxX = -1;
            for (int y = ya; y <= yb; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (((px[row + x] >> 24) & 255) > 140)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                    }
                }
            }
            if (minX > maxX) { f.WaveHandState = -1; return false; }

            int handSide = (f.OffsetX - minX >= maxX - f.OffsetX) ? -1 : 1;
            int sx = 0, sy = 0, sn = 0;
            int ox = 0, oy = 0, on = 0;
            for (int y = ya; y <= yb; y++)
            {
                int row = y * w;
                int x0 = handSide < 0 ? minX : Math.Max(0, maxX - 11);
                int x1 = handSide < 0 ? Math.Min(w - 1, minX + 11) : maxX;
                for (int x = x0; x <= x1; x++)
                {
                    int c = px[row + x];
                    if (((c >> 24) & 255) <= 140) continue;
                    int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                    ox += x; oy += y; on++;
                    if (r > 180 && g > 140 && b > 115 && r - b >= 12)
                    {
                        sx += x; sy += y; sn++;
                    }
                }
            }
            if (on == 0) { f.WaveHandState = -1; return false; }
            float avgX = sn >= 4 ? (sx / (float)sn) : (ox / (float)on);
            float avgY = sn >= 4 ? (sy / (float)sn) : (oy / (float)on);
            f.WaveHandX = avgX - handSide * 1.0f;
            f.WaveHandY = avgY + 2.0f;
            f.WaveHandSide = handSide;
            f.WaveHandState = 1;
            hx = f.WaveHandX; hy = f.WaveHandY; side = f.WaveHandSide;
            return true;
        }

        /// <summary>
        /// Warm golden-amber light a lit Christmas tree casts onto a nearby character's silhouette.
        /// side: -1 = tree on the left, +1 = on the right. Built once per frame and side, then cached.
        /// </summary>
        public static Bitmap TreeLitOverlay(CharacterFrame f, int side)
        {
            if (f == null || f.Image == null) return null;
            if (f.TreeLit == null) f.TreeLit = new Bitmap[2];
            int k = side > 0 ? 1 : 0;
            if (f.TreeLit[k] != null) return f.TreeLit[k];

            int w = f.Image.Width, h = f.Image.Height;
            int[] px = new int[w * h];
            using (Bitmap copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(f.Image, 0, 0);
                BitmapData d = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                copy.UnlockBits(d);
            }
            float lightY = f.OffsetY - 82f;   // mid-upper body & face facing the tall tree
            for (int y = 0; y < h; y++)
            {
                float fy = 1f - Math.Abs(y - lightY) / 98f;
                fy = 0.14f + 0.86f * Math.Max(0f, Math.Min(1f, fy)) * Math.Max(0f, Math.Min(1f, fy));
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    int a = (px[i] >> 24) & 255;
                    if (a < 8) { px[i] = 0; continue; }
                    float u = w > 1 ? x / (float)(w - 1) : 0.5f;
                    float fx = 0.14f + 0.86f * (float)Math.Pow(side > 0 ? u : 1f - u, 1.8);
                    int na = (int)(a * fx * fy * 0.52f);
                    px[i] = (na << 24) | (255 << 16) | (212 << 8) | 118;
                }
            }
            Bitmap o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData od = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, od.Scan0, px.Length);
            o.UnlockBits(od);
            f.TreeLit[k] = o;
            return o;
        }

        /// <summary>Warm pink-amber glow a sakura Chochin lantern casts onto nearby characters.</summary>
        public static Bitmap LanternLitOverlay(CharacterFrame f, int side)
        {
            if (f == null || f.Image == null) return null;
            if (f.LanternLit == null) f.LanternLit = new Bitmap[2];
            int k = side > 0 ? 1 : 0;
            if (f.LanternLit[k] != null) return f.LanternLit[k];

            int w = f.Image.Width, h = f.Image.Height;
            int[] px = new int[w * h];
            using (Bitmap copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy)) g.DrawImageUnscaled(f.Image, 0, 0);
                BitmapData d = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                copy.UnlockBits(d);
            }
            float lightY = f.OffsetY - 88f;
            for (int y = 0; y < h; y++)
            {
                float fy = 1f - Math.Abs(y - lightY) / 95f;
                fy = 0.14f + 0.86f * Math.Max(0f, Math.Min(1f, fy)) * Math.Max(0f, Math.Min(1f, fy));
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    int a = (px[i] >> 24) & 255;
                    if (a < 8) { px[i] = 0; continue; }
                    float u = w > 1 ? x / (float)(w - 1) : 0.5f;
                    float fx = 0.14f + 0.86f * (float)Math.Pow(side > 0 ? u : 1f - u, 1.8);
                    int na = (int)(a * fx * fy * 0.50f);
                    px[i] = (na << 24) | (255 << 16) | (194 << 8) | 212;
                }
            }
            Bitmap o = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData od = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, od.Scan0, px.Length);
            o.UnlockBits(od);
            f.LanternLit[k] = o;
            return o;
        }

        /// <summary>Scale and anchor of the walk cycle; every image on the same canvas size reuses them.</summary>
        private class LoadContext
        {
            public string Kind;
            public string Dir;
            public float SqueezeX = 1f;     // horizontal correction for a pose drawn too wide (1 = none)
            public bool KeepWhite;          // outfit folders: never clear white pixels in the leg area
            public bool DetectJar;          // look for a held glass jar in front of the chest (jar_carry_* pictures)
            public Size Canvas;
            public float Scale;
            public float AnchorX;
        }

        private static string FirstExisting(string dir, params string[] names)
        {
            foreach (string n in names)
            {
                string f = Path.Combine(dir, n);
                if (File.Exists(f)) return f;
            }
            return null;
        }

        /// <summary>A umbrella held down by the leg (closed) must not catch rain: only count canopies above the chest.</summary>
        private static Rectangle OpenCanopy(Scan sc)
        {
            if (sc.Canopy.Width <= 0) return Rectangle.Empty;
            float cy = sc.Canopy.Top + sc.Canopy.Height * 0.5f;
            return cy < sc.Body.Top + sc.Body.Height * 0.45f ? sc.Canopy : Rectangle.Empty;
        }

        /// <summary>
        /// Builds one pose image. Images on the walk-cycle canvas (512x512) share its scale and anchor, so poses
        /// without an umbrella overhead keep the same size. Other images are scaled to the walk-cycle height.
        /// </summary>
        private static CharacterFrame BuildPose(LoadContext ctx, string file, bool mirror, bool isLeftFile)
        {
            using (Bitmap b = new Bitmap(file))
            {
                Scan sc = ScanImage(b, ctx.DetectJar ? (isLeftFile ? -1 : 1) : 0);
                float s, anchorX;
                if (b.Width == ctx.Canvas.Width && b.Height == ctx.Canvas.Height)
                {
                    s = ctx.Scale;
                    anchorX = isLeftFile ? ctx.Canvas.Width - ctx.AnchorX : ctx.AnchorX;
                }
                else
                {
                    s = DisplayHeight / Math.Max(1f, sc.Body.Height);
                    anchorX = sc.Body.Left + sc.Body.Width * 0.5f;
                }
                using (Bitmap fixedImg = WithDarkShadow(b, sc.Body))
                {
                    if (!ctx.KeepWhite) ClearLegGap(fixedImg, sc.Body);   // outfits may be white below the waist (yukata)
                    return WithExtras(Build(fixedImg, sc.Body, s, anchorX, OpenCanopy(sc), mirror, ctx.SqueezeX), sc, sc.Body, s, anchorX, mirror);
                }
            }
        }

        /// <summary>
        /// Loads a pose facing right and left. Accepts name_right.png / name_left.png or name.png (+ name_left.png);
        /// a missing left image is mirrored from the right one.
        /// </summary>
        private static bool LoadPose(LoadContext ctx, string name, out CharacterFrame right, out CharacterFrame left)
        {
            right = left = null;
            string kp = ctx.Kind + "_" + name;   // also accept files named girl_xxx / boy_xxx
            string rf = FirstExisting(ctx.Dir, name + "_right.png", name + ".png", kp + "_right.png", kp + ".png", name + "_right_" + ctx.Kind + ".png", name + "_" + ctx.Kind + ".png");
            if (rf == null) return false;
            string lf = FirstExisting(ctx.Dir, name + "_left.png", kp + "_left.png", name + "_left_" + ctx.Kind + ".png");
            right = BuildPose(ctx, rf, false, false);
            left = lf != null ? BuildPose(ctx, lf, false, true) : BuildPose(ctx, rf, true, false);
            return true;
        }

        /// <summary>Loads a 6-frame walk cycle (prefix_1..6). Left frames come from leftPrefix files or are mirrored.</summary>
        private static bool LoadWalk(LoadContext ctx, string rightPrefix, string leftPrefix, bool defineScale,
            out CharacterFrame[] right, out CharacterFrame[] left, out int narrowest)
        {
            right = left = null;
            narrowest = 0;
            for (int i = 1; i <= WalkFrames; i++) if (!File.Exists(Path.Combine(ctx.Dir, rightPrefix + i + ".png"))) return false;
            bool hasLeft = true;
            for (int i = 1; i <= WalkFrames; i++) if (!File.Exists(Path.Combine(ctx.Dir, leftPrefix + i + ".png"))) hasLeft = false;

            Bitmap[] imgs = new Bitmap[WalkFrames];
            Scan[] scans = new Scan[WalkFrames];
            try
            {
                Rectangle union = Rectangle.Empty;
                for (int i = 0; i < WalkFrames; i++)
                {
                    imgs[i] = new Bitmap(Path.Combine(ctx.Dir, rightPrefix + (i + 1) + ".png"));
                    scans[i] = ScanImage(imgs[i], ctx.DetectJar ? 1 : 0);
                    union = (i == 0) ? scans[i].Body : Rectangle.Union(union, scans[i].Body);
                    if (scans[i].Body.Width < scans[narrowest].Body.Width) narrowest = i;
                }
                if (defineScale)
                {
                    ctx.Canvas = imgs[0].Size;
                    ctx.Scale = DisplayHeight / Math.Max(1f, union.Height);
                    ctx.AnchorX = union.Left + union.Width * 0.5f;
                }

                right = new CharacterFrame[WalkFrames];
                left = new CharacterFrame[WalkFrames];
                for (int i = 0; i < WalkFrames; i++)
                {
                    using (Bitmap fixedImg = WithDarkShadow(imgs[i], scans[i].Body))
                    {
                        right[i] = WithExtras(Build(fixedImg, union, ctx.Scale, ctx.AnchorX, OpenCanopy(scans[i]), false), scans[i], union, ctx.Scale, ctx.AnchorX, false);
                        if (!hasLeft) left[i] = WithExtras(Build(fixedImg, union, ctx.Scale, ctx.AnchorX, OpenCanopy(scans[i]), true), scans[i], union, ctx.Scale, ctx.AnchorX, true);
                    }
                }
                if (hasLeft)
                {
                    for (int i = 0; i < WalkFrames; i++)
                    {
                        using (Bitmap lb = new Bitmap(Path.Combine(ctx.Dir, leftPrefix + (i + 1) + ".png")))
                        {
                            Scan ls = ScanImage(lb, ctx.DetectJar ? -1 : 0);
                            Rectangle lunion = new Rectangle(lb.Width - union.Right, union.Top, union.Width, union.Height);
                            using (Bitmap fixedImg = WithDarkShadow(lb, ls.Body))
                            {
                                left[i] = WithExtras(Build(fixedImg, lunion, ctx.Scale, lb.Width - ctx.AnchorX, OpenCanopy(ls), false), ls, lunion, ctx.Scale, lb.Width - ctx.AnchorX, false);
                            }
                        }
                    }
                }
                return true;
            }
            finally
            {
                foreach (Bitmap b in imgs) if (b != null) b.Dispose();
            }
        }

        private static CharacterSpriteSet Load(string kind)
        {
            string root = FindRoot();
            if (root == null) return null;
            LoadContext ctx = new LoadContext();
            ctx.Kind = kind;
            ctx.Dir = Path.Combine(root, kind);
            if (!File.Exists(Path.Combine(ctx.Dir, "walk_right_1.png"))) return null;
            return LoadSet(ctx, null);
        }

        /// <summary>
        /// Loads every pose from ctx.Dir. outfit = null: the character's own folder (defines the scale).
        /// Otherwise an outfit folder (outfits/&lt;name&gt;) on the same scale; it needs the rain walk
        /// (walk_right_1..6) and/or the firefly-night walk (walk_noumbrella_right_1..6). Missing poses use
        /// stand-ins from the same outfit, and actions without pictures (net, jar) are switched off.
        /// </summary>
        private static CharacterSpriteSet LoadSet(LoadContext ctx, string outfit)
        {
            string kind = ctx.Kind;
            CharacterSpriteSet set = new CharacterSpriteSet();
            set.Outfit = outfit ?? "";
            int narrowest;
            bool rainWalk = LoadWalk(ctx, "walk_right_", "walk_left_", outfit == null, out set.WalkRight, out set.WalkLeft, out narrowest);
            if (!rainWalk)
            {
                if (outfit == null) return null;
                // Night-only outfit: its no-umbrella walk stands in for the rain walk
                if (!LoadWalk(ctx, "walk_noumbrella_right_", "walk_noumbrella_left_", false, out set.WalkRight, out set.WalkLeft, out narrowest)) return null;
            }
            set.SupportsRain = rainWalk;
            set.LoadCanvas = ctx.Canvas;
            set.LoadScale = ctx.Scale;
            set.LoadAnchorX = ctx.AnchorX;

            if (!LoadPose(ctx, "idle", out set.IdleRight, out set.IdleLeft)) { set.IdleRight = set.WalkRight[narrowest]; set.IdleLeft = set.WalkLeft[narrowest]; }
            if (!LoadPose(ctx, "look_back", out set.BackRight, out set.BackLeft)) { set.BackRight = set.IdleRight; set.BackLeft = set.IdleLeft; }
            if (!LoadPose(ctx, "look_up", out set.UpRight, out set.UpLeft)) { set.UpRight = set.IdleRight; set.UpLeft = set.IdleLeft; }

            set.HasStand = LoadPose(ctx, "idle_side", out set.StandRight, out set.StandLeft);
            if (!set.HasStand) { set.StandRight = set.WalkRight[narrowest]; set.StandLeft = set.WalkLeft[narrowest]; }

            // Optional poses with stand-ins until the images exist
            set.HasDown = LoadPose(ctx, "look_down", out set.DownRight, out set.DownLeft);
            if (!set.HasDown) { set.DownRight = set.IdleRight; set.DownLeft = set.IdleLeft; }
            set.HasWave = LoadPose(ctx, "wave", out set.WaveRight, out set.WaveLeft);
            if (!set.HasWave) { set.WaveRight = set.IdleRight; set.WaveLeft = set.IdleLeft; }
            set.HasRainbow = LoadPose(ctx, "rainbow", out set.RainbowRight, out set.RainbowLeft);
            if (!set.HasRainbow) { set.RainbowRight = set.UpRight; set.RainbowLeft = set.UpLeft; }
            set.HasHeld = LoadPose(ctx, "held", out set.HeldRight, out set.HeldLeft);
            if (!set.HasHeld) { set.HeldRight = set.IdleRight; set.HeldLeft = set.IdleLeft; }

            int n2;
            if (!LoadWalk(ctx, "walk_noumbrella_right_", "walk_noumbrella_left_", false, out set.WalkNoUmbrellaRight, out set.WalkNoUmbrellaLeft, out n2))
            {
                set.WalkNoUmbrellaRight = set.WalkNoUmbrellaLeft = null;
            }
            if (!LoadPose(ctx, "idle_noumbrella_side", out set.StandNoUmbrellaRight, out set.StandNoUmbrellaLeft))
            {
                set.StandNoUmbrellaRight = set.StandNoUmbrellaLeft = null;
            }

            // Bus stop poses, with stand-ins (rainbow pose has the umbrella closed too)
            set.HasShelter = LoadPose(ctx, "shelter_stand", out set.ShelterSideRight, out set.ShelterSideLeft);
            if (!set.HasShelter) { set.ShelterSideRight = set.RainbowRight; set.ShelterSideLeft = set.RainbowLeft; }
            if (!LoadPose(ctx, "shelter_stand_front", out set.ShelterFrontRight, out set.ShelterFrontLeft))
            {
                set.ShelterFrontRight = set.ShelterSideRight; set.ShelterFrontLeft = set.ShelterSideLeft;
            }
            set.HasStandFront = LoadPose(ctx, "stand_idle", out set.StandFrontRight, out set.StandFrontLeft);
            set.HasWaveNoUmbrella = LoadPose(ctx, "wave_noumbrella", out set.WaveNoUmbrellaRight, out set.WaveNoUmbrellaLeft);
            set.HasHeldNoUmbrella = LoadPose(ctx, "held_noumbrella", out set.HeldNoUmbrellaRight, out set.HeldNoUmbrellaLeft);

            set.HasJarLook = LoadPose(ctx, "jar_look", out set.JarLookRight, out set.JarLookLeft)
                || LoadPose(ctx, "crouch", out set.JarLookRight, out set.JarLookLeft);

            // Carrying a jar, opening a jar, looking up at the fireflies flying away
            ctx.DetectJar = true;
            int n4;
            bool carryWalk = LoadWalk(ctx, "jar_carry_walk_right_", "jar_carry_walk_left_", false, out set.JarCarryWalkRight, out set.JarCarryWalkLeft, out n4)
                || LoadWalk(ctx, kind + "_jar_carry_walk_right_", kind + "_jar_carry_walk_left_", false, out set.JarCarryWalkRight, out set.JarCarryWalkLeft, out n4);
            bool carryStand = LoadPose(ctx, "jar_carry_stand", out set.JarCarryStandRight, out set.JarCarryStandLeft);
            ctx.DetectJar = false;
            set.HasJarCarry = carryWalk && carryStand && set.HasJarLook && set.JarCarryStandRight.HasJar;
            if (set.HasJarCarry) foreach (CharacterFrame cf in set.JarCarryWalkRight) if (!cf.HasJar) set.HasJarCarry = false;
            set.HasJarOpen = set.HasJarLook && LoadPose(ctx, "jar_open", out set.JarOpenRight, out set.JarOpenLeft);
            if (set.HasJarOpen) set.JarOpenReach = Math.Max(20f, set.JarOpenRight.Image.Width - set.JarOpenRight.OffsetX - 9f);
            set.HasLookUpNight = LoadPose(ctx, "look_up_noumbrella", out set.LookUpNightRight, out set.LookUpNightLeft);

            // Expressive winter poses (snowball fight, warming hands, hot cocoa)
            set.HasSnowFight = LoadPose(ctx, "snow_scoop", out set.SnowScoopRight, out set.SnowScoopLeft)
                && LoadPose(ctx, "snow_throw_1", out set.SnowThrow1Right, out set.SnowThrow1Left)
                && LoadPose(ctx, "snow_throw_2", out set.SnowThrow2Right, out set.SnowThrow2Left)
                && LoadPose(ctx, "snow_hit", out set.SnowHitRight, out set.SnowHitLeft);
            set.HasWarmHands = LoadPose(ctx, "warm_hands", out set.WarmHandsRight, out set.WarmHandsLeft);
            set.HasHotCocoa = LoadPose(ctx, "hot_cocoa", out set.HotCocoaRight, out set.HotCocoaLeft);

            // Expressive autumn poses (leaf toss, mini broom sweep, yaki-imo, hot tea)
            bool hasLeafScoop = LoadPose(ctx, "leaf_scoop", out set.LeafScoopRight, out set.LeafScoopLeft);
            bool hasLeafTossPose = LoadPose(ctx, "leaf_toss", out set.LeafTossRight, out set.LeafTossLeft);
            set.HasLeafToss = hasLeafScoop && hasLeafTossPose;
            set.HasLeafSweep = LoadPose(ctx, "leaf_sweep_1", out set.LeafSweep1Right, out set.LeafSweep1Left)
                && LoadPose(ctx, "leaf_sweep_2", out set.LeafSweep2Right, out set.LeafSweep2Left);
            set.HasYakiImo = LoadPose(ctx, "yaki_imo", out set.YakiImoRight, out set.YakiImoLeft);
            set.HasHotTea = LoadPose(ctx, "hot_tea", out set.HotTeaRight, out set.HotTeaLeft);
            CharacterFrame[] petR = new CharacterFrame[4];
            CharacterFrame[] petL = new CharacterFrame[4];
            bool hasAllPet4 = true;
            for (int pk = 0; pk < 4; pk++)
            {
                if (!LoadPose(ctx, "cat_pet_" + (pk + 1), out petR[pk], out petL[pk]))
                {
                    hasAllPet4 = false;
                    break;
                }
            }
            if (hasAllPet4)
            {
                set.CatPetRight = petR;
                set.CatPetLeft = petL;
                set.HasCatPet = true;
            }
            else
            {
                CharacterFrame singleR, singleL;
                if (LoadPose(ctx, "cat_pet", out singleR, out singleL))
                {
                    set.CatPetRight = new CharacterFrame[] { singleR };
                    set.CatPetLeft = new CharacterFrame[] { singleL };
                    set.HasCatPet = true;
                }
                else if (set.HasJarOpen)
                {
                    set.CatPetRight = new CharacterFrame[] { set.JarOpenRight };
                    set.CatPetLeft = new CharacterFrame[] { set.JarOpenLeft };
                    set.HasCatPet = true;
                }
            }
            CharacterFrame[] playR = new CharacterFrame[4];
            CharacterFrame[] playL = new CharacterFrame[4];
            bool hasAllPlay4 = true;
            for (int pk = 0; pk < 4; pk++)
            {
                if (!LoadPose(ctx, "cat_play_" + (pk + 1), out playR[pk], out playL[pk]))
                {
                    hasAllPlay4 = false;
                    break;
                }
            }
            if (hasAllPlay4)
            {
                set.CatPlayRight = playR;
                set.CatPlayLeft = playL;
                set.HasCatPlay = true;
            }

            // Butterfly net (firefly nights)
            set.NetSwingRight = new CharacterFrame[3];
            set.NetSwingLeft = new CharacterFrame[3];
            set.HasNet = LoadPose(ctx, "catch_net_stand", out set.NetStandRight, out set.NetStandLeft)
                && LoadPose(ctx, "catch_net_swing_start", out set.NetSwingRight[0], out set.NetSwingLeft[0])
                && LoadPose(ctx, "catch_net_swing_mid", out set.NetSwingRight[1], out set.NetSwingLeft[1])
                && LoadPose(ctx, "catch_net_swing_end", out set.NetSwingRight[2], out set.NetSwingLeft[2])
                && LoadPose(ctx, "catch_net_look_inside", out set.NetLookRight, out set.NetLookLeft)
                && set.NetStandRight.HasNet && set.NetSwingRight[1].HasNet && set.NetSwingRight[2].HasNet && set.NetLookRight.HasNet;
            if (set.HasNet)
            {
                int n3;
                if (!LoadWalk(ctx, "catch_net_walk_right_", "catch_net_walk_left_", false, out set.NetWalkRight, out set.NetWalkLeft, out n3)
                    && !LoadWalk(ctx, kind + "_catch_net_walk_right_", kind + "_catch_net_walk_left_", false, out set.NetWalkRight, out set.NetWalkLeft, out n3))
                {
                    set.NetWalkRight = set.NetWalkLeft = null;
                }
            }
            set.HasSit = LoadPose(ctx, "sit", out set.SitRight, out set.SitLeft);
            if (!set.HasSit) { set.SitRight = set.ShelterFrontRight; set.SitLeft = set.ShelterFrontLeft; }

            set.SupportsNight = set.WalkNoUmbrellaRight != null;
            if (!rainWalk)
            {
                // Night-only outfit: the rain-only poses (never shown) point at its own standing poses
                CharacterFrame fr = set.StandFrontRight ?? set.StandNoUmbrellaRight ?? set.WalkRight[narrowest];
                CharacterFrame fl = set.StandFrontLeft ?? set.StandNoUmbrellaLeft ?? set.WalkLeft[narrowest];
                CharacterFrame sr = set.StandNoUmbrellaRight ?? fr, sl = set.StandNoUmbrellaLeft ?? fl;
                set.IdleRight = fr; set.IdleLeft = fl;
                set.BackRight = set.UpRight = set.DownRight = set.WaveRight = set.HeldRight = fr;
                set.BackLeft = set.UpLeft = set.DownLeft = set.WaveLeft = set.HeldLeft = fl;
                set.RainbowRight = set.StandRight = set.ShelterSideRight = sr;
                set.RainbowLeft = set.StandLeft = set.ShelterSideLeft = sl;
                set.ShelterFrontRight = set.SitRight = fr;
                set.ShelterFrontLeft = set.SitLeft = fl;
                set.HasStand = set.HasDown = set.HasWave = set.HasRainbow = set.HasHeld = set.HasShelter = set.HasSit = false;
            }

            // Poses facing the viewer (hats are drawn from the front); stand-ins keep their own setting
            HashSet<CharacterFrame> side = new HashSet<CharacterFrame>();
            foreach (CharacterFrame[] arr in new CharacterFrame[][] { set.WalkRight, set.WalkLeft, set.WalkNoUmbrellaRight, set.WalkNoUmbrellaLeft })
                if (arr != null) foreach (CharacterFrame cf in arr) side.Add(cf);
            side.Add(set.StandRight); side.Add(set.StandLeft); side.Add(set.StandNoUmbrellaRight); side.Add(set.StandNoUmbrellaLeft);
            side.Add(set.ShelterSideRight); side.Add(set.ShelterSideLeft); side.Add(set.RainbowRight); side.Add(set.RainbowLeft);
            foreach (CharacterFrame cf in new CharacterFrame[] { set.IdleRight, set.IdleLeft, set.UpRight, set.UpLeft, set.WaveRight, set.WaveLeft,
                set.HeldRight, set.HeldLeft, set.ShelterFrontRight, set.ShelterFrontLeft, set.SitRight, set.SitLeft, set.StandFrontRight, set.StandFrontLeft,
                set.WaveNoUmbrellaRight, set.WaveNoUmbrellaLeft, set.HeldNoUmbrellaRight, set.HeldNoUmbrellaLeft,
                set.WarmHandsRight, set.WarmHandsLeft, set.HotCocoaRight, set.HotCocoaLeft,
                set.YakiImoRight, set.YakiImoLeft, set.HotTeaRight, set.HotTeaLeft })
            {
                if (cf != null && !side.Contains(cf)) cf.Front = true;
            }
            return set;
        }
    }
    /// <summary>A character walking along the taskbar (or a window) with an umbrella.</summary>
    public class RainCharacter
    {
        public const int StateWalk = 0, StateIdle = 1, StateLookBack = 2, StateLookUp = 3;
        public const int StateLookDown = 4;   // looking into a standing bucket
        public const int StateWave = 5;       // clicked: waves / smiles
        public const int StateRainbow = 6;    // the rain stopped: points at the rainbow
        public const int StateMeet = 7;       // met the other character: facing each other
        public const int StateHeld = 8;       // lifted by the mouse
        public const int StateFalling = 9;    // dropped in the air
        public const int StatePairStand = 10; // walking together: stopped for a moment side by side
        public const int StateShelterSide = 11;  // at a bus stop: umbrella closed, standing side-on (arriving / leaving)
        public const int StateShelterFront = 12; // at a bus stop: standing, facing the viewer
        public const int StateSit = 13;          // at a bus stop: sitting on the bench

        // Firefly nights: catching fireflies with a butterfly net
        public const int StateNetApproach = 14;  // walking up to a firefly (net not out yet)
        public const int StateNetAim = 15;       // net out, looking up at the firefly
        public const int StateNetSwing = 16;     // swinging (NetPhase 0..2)
        public const int StateNetLook = 17;      // looking into the net
        public const int StateNetCarry = 18;     // carrying the catch to a standing jar
        public const int StateNetEmpty = 19;     // net over the jar, fireflies go in one by one
        public const int StateNetRelease = 20;   // net held up: letting the fireflies go (or missed)

        public bool InNetAction { get { return State >= StateNetApproach && State <= StateNetRelease; } }

        // Firefly nights: stopping at a standing jar to watch the fireflies inside
        public const int StateJarWatch = 21;
        public FireflyJar WatchJar;              // the jar being watched (or walked to)
        public FireflyJar LastJar;               // already reacted to this jar
        public bool JarHeading;                  // still walking to the spot beside the jar
        public float JarSpotX;
        public int JarGreetTimer;

        // Moving a jar / opening it
        public const int StateJarPickup = 22;    // crouching, picking the jar up
        public const int StateJarCarry = 23;     // JarPhase 0: standing with it (happy), 1: walking with it
        public const int StateJarPutDown = 24;   // crouching, the jar back on the ground
        public const int StateJarOpen = 25;      // JarPhase 0: lid open, fireflies fly out; 1: looking up after them
        public FireflyJar CarryJar;              // in their hands
        public int JarPhase;
        public float JarTargetX;                 // where the carried jar goes
        public int JarActCooldown;               // frames before moving / opening a jar again
        public int JarReleaseLeft;               // fireflies still to let out

        public bool InJarAction { get { return State >= StateJarPickup && State <= StateJarOpen; } }

        // Snow season activities
        public const int StateSnowmanWatch = 26;
        public const int StateTreeWatch = 27;
        public const int StatePlowReact = 28;
        public const int StateSnowCatch = 29;
        public const int StateSnowFight = 30;
        public const int StateWarmHands = 31;
        public const int StateHotCocoa = 32;
        public bool InSnowAction { get { return State >= StateSnowmanWatch && State <= StateHotCocoa; } }

        public Snowball WatchSnowman, LastSnowman;
        public ChristmasTreeItem WatchTree, LastTree;
        public bool SnowHeading;
        public float SnowSpotX;
        public int PlowPhase;           // 0 = startled hop (!), 1 = watch & wave
        public int PlowHopTick;         // 0..24 frames for startled hop arc
        public int PlowCooldown;
        public int BreathTimer;         // countdown to next warm breath puff
        public Particle CatchFlake;
        public int CatchSmileTimer;     // brief happy smile/wave after catching a snowflake
        public int SnowCatchCooldown;
        public RainCharacter FightPartner;
        public int FightPhase;          // 0=position, 1=scoop, 2=windup, 3=throw, 4=wait, 5=hit
        public int FightRounds;
        public int FightCooldown;
        public int CozyCooldown;        // shared cooldown for warm hands / hot cocoa

        // Autumn season activities
        public const int StateLeafJump = 33;
        public const int StateBlowerReact = 34;
        public const int StateLeafCatch = 35;
        public const int StatePileInspect = 36;
        public const int StateLeafToss = 37;
        public const int StateLeafSweep = 38;
        public const int StateYakiImo = 39;
        public const int StateHotTea = 40;
        public bool InAutumnAction { get { return State >= StateLeafJump && State <= StateHotTea; } }

        public LeafPile TargetPile, LastPile;
        public bool AutumnHeading;
        public float AutumnSpotX;
        public int LeafJumpPhase;       // 0=approach takeoff, 1=parabolic leap into pile, 2=landing wave
        public int LeafJumpTick;        // 0..28 frames
        public float JumpStartX, JumpTargetX;
        public int BlowerCooldown;
        public int BlowerWindDir;
        public Particle CatchLeaf;
        public int LeafCatchSmileTimer;
        public int LeafCatchCooldown;
        public int HeadLeafTimer;       // >0 while a maple leaf rests on head
        public int HeadLeafColorIdx;
        public float HeadLeafAngle;
        public float HeadLeafOffsetX;
        public int FootRustleTick;
        public RainCharacter LeafTossPartner;
        public int LeafTossPhase;       // 0=position, 1=scoop, 2=toss, 3=enjoy shower, 4=wait partner
        public int LeafTossRounds;
        public int LeafTossCooldown;
        public int SweepTick;           // >=0 sweeping, <0 brief proud smile/wave at end
        public int SweepLeavesGathered;
        public int SweepCooldown;
        public int AutumnCozyCooldown;

        // Sakura season activities
        public const int StateHanamiSit = 41;
        public const int StateSakuraTreeWatch = 42;
        public const int StatePetalCatch = 43;
        public const int StateFanBreeze = 44;
        public const int StateHanamiDango = 45;
        public const int StateSakuraPhoto = 46;
        public const int StatePetalToss = 47;
        public const int StateSensuWave = 48;
        public bool InSakuraAction { get { return State >= StateHanamiSit && State <= StateSensuWave; } }

        public SakuraTree TargetSakuraTree, LastSakuraTree;
        public HanamiMat TargetHanamiMat, LastHanamiMat;
        public bool SakuraHeading;
        public float SakuraSpotX;
        public Particle CatchPetal;
        public int PetalCatchSmileTimer;
        public int PetalCatchCooldown;
        public int HeadPetalTimer;
        public int HeadPetalColorIdx;
        public float HeadPetalAngle;
        public float HeadPetalOffsetX;
        public int FanCooldown;
        public int SakuraBreakCooldown;
        public int PhotoPhase;           // 0=aim camera, 1=flash, 2=happy wave
        public int PhotoTick;
        public int PetalStepTick;
        public RainCharacter PetalTossPartner;
        public int PetalTossPhase;       // 0=position, 1=gather, 2=toss, 3=cheer, 4=wait partner
        public int PetalTossRounds;
        public int PetalTossCooldown;
        public int SensuTick;

        // Character <-> Cat interactions (active across all 5 seasons)
        public const int StateCatPet = 49;
        public const int StateCatFeed = 50;
        public const int StateCatPlay = 51;
        public bool InCatAction { get { return State >= StateCatPet && State <= StateCatPlay; } }

        public bool CatHeading;
        public float CatSpotX;
        public float CatBowlX;
        public int CatPhase;
        public int CatTick;
        public int CatCooldown;
        private static readonly int[] CatPetSeq = { 0, 1, 2, 3, 2, 1 };
        public int CatPetFrameIndex { get { return CatPetSeq[(CatTick / 12) % CatPetSeq.Length]; } }
        private static readonly int[] CatPlaySeq = { 0, 1, 2, 1, 0, 3 };
        public const int CatPlayFrameTicks = 16;
        public int CatPlayFrameIndex { get { return CatPlaySeq[(CatTick / CatPlayFrameTicks) % CatPlaySeq.Length]; } }
        public float CatPlayFrameProgress { get { return (CatTick % CatPlayFrameTicks) / (float)CatPlayFrameTicks; } }

        public readonly List<JarFly> NetFlies = new List<JarFly>();
        public int NetCooldown;
        public int NetPhase;
        public int NetCaughtThisSwing;
        public bool NetDodge;                    // the firefly will dodge this swing
        public Particle NetTarget;
        public FireflyJar NetJar;

        // Bus stop
        public BusStop Shelter;
        public int Seat = -1;                    // bench seat index while sitting
        public bool ShelterLeaving;              // second ShelterSide phase: about to walk on
        public BusStop LastStop;                 // already decided about this stop
        public bool ShelterHeading;              // walking to a spot / seat at the stop
        public float ShelterTargetX;
        public bool ShelterSit;                  // planned to sit (seat reserved)

        public bool InShelter
        {
            get { return State == StateShelterSide || State == StateShelterFront || State == StateSit; }
        }

        public string Kind;
        public CharacterSpriteSet Sprites;
        public int Slot;                      // schoolgirl / schoolboy 1..4: which saved outfit it wears
        public CharacterLook Look;
        public float X, Y;                    // Y = feet line
        public float Vy, PrevY;
        public int Facing = 1;
        public int State = StateWalk;
        public int Timer;
        public int Frame;
        public int FrameTick;
        public float Alpha = 0f;
        public bool Leaving;
        public float Hits;

        // Standing on a window instead of the taskbar
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;

        // Walking together
        public RainCharacter Partner;
        public bool IsLeader;                 // the one holding the shared umbrella
        public int PairTimer;
        public RainCharacter MeetWith;
        public int MeetCooldown;

        // Standing buckets already reacted to
        public PlacedBucket LastBucket;
        public bool TurnAfterLook;

        public float GrabOffsetX, GrabOffsetY;

        /// <summary>Walking next to a partner who holds the umbrella (only if no-umbrella frames exist).</summary>
        public bool SharingUnderPartner
        {
            get { return !NightMode && Partner != null && !IsLeader && Sprites.WalkNoUmbrellaRight != null; }
        }

        /// <summary>Firefly night: no rain, so no umbrella (uses the no-umbrella poses).</summary>
        public bool NightMode;

        private CharacterFrame NightFrame
        {
            get
            {
                bool right = Facing > 0;
                CharacterSpriteSet s = Sprites;
                CharacterFrame side = right ? s.StandNoUmbrellaRight : s.StandNoUmbrellaLeft;
                CharacterFrame front = right ? s.StandFrontRight : s.StandFrontLeft;
                if (side == null) side = front;
                if (front == null) front = side;
                switch (State)
                {
                    case StateWalk:
                        if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                        return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                    case StateIdle:
                    case StateMeet:
                    case StatePairStand:
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateJarWatch:
                        if (JarHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateJarPickup:
                    case StateJarPutDown:
                        if (s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateJarCarry:
                        if (!s.HasJarCarry) return side ?? (right ? s.IdleRight : s.IdleLeft);
                        if (JarPhase == 0) return right ? s.JarCarryStandRight : s.JarCarryStandLeft;
                        return right ? s.JarCarryWalkRight[Frame] : s.JarCarryWalkLeft[Frame];
                    case StateJarOpen:
                        if (JarPhase == 0 && s.HasJarOpen) return right ? s.JarOpenRight : s.JarOpenLeft;
                        if (JarPhase == 1 && s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateLookUp:
                        if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateNetApproach:
                        if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                        return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                    case StateNetCarry:
                        if (s.NetWalkRight != null) return right ? s.NetWalkRight[Frame] : s.NetWalkLeft[Frame];
                        if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                        return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                    case StateNetAim:
                    case StateNetRelease:
                        if (s.HasNet) return right ? s.NetStandRight : s.NetStandLeft;
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateNetSwing:
                        if (s.HasNet) { int k = Math.Max(0, Math.Min(2, NetPhase)); return right ? s.NetSwingRight[k] : s.NetSwingLeft[k]; }
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateNetEmpty:
                        if (s.HasNet) return right ? s.NetSwingRight[2] : s.NetSwingLeft[2];
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateNetLook:
                        if (s.HasNet) return right ? s.NetLookRight : s.NetLookLeft;
                        return side ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateWave:
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateHeld:
                    case StateFalling:
                        if (s.HasHeldNoUmbrella) return right ? s.HeldNoUmbrellaRight : s.HeldNoUmbrellaLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateSnowmanWatch:
                        if (SnowHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateTreeWatch:
                        if (SnowHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StatePlowReact:
                        if (PlowPhase == 0) return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateSnowCatch:
                        if (CatchSmileTimer > 0)
                        {
                            if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                            return front ?? (right ? s.IdleRight : s.IdleLeft);
                        }
                        if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StateSnowFight:
                        switch (FightPhase)
                        {
                            case 0:
                                if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                                return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                            case 1:
                                if (s.HasSnowFight) return right ? s.SnowScoopRight : s.SnowScoopLeft;
                                return s.HasJarLook ? (right ? s.JarLookRight : s.JarLookLeft) : (side ?? (right ? s.IdleRight : s.IdleLeft));
                            case 2:
                                if (s.HasSnowFight) return right ? s.SnowThrow1Right : s.SnowThrow1Left;
                                return side ?? (right ? s.IdleRight : s.IdleLeft);
                            case 3:
                                if (s.HasSnowFight) return right ? s.SnowThrow2Right : s.SnowThrow2Left;
                                return (s.HasWaveNoUmbrella ? (right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft) : side) ?? (right ? s.IdleRight : s.IdleLeft);
                            case 5:
                                if (s.HasSnowFight) return right ? s.SnowHitRight : s.SnowHitLeft;
                                return (s.HasHeldNoUmbrella ? (right ? s.HeldNoUmbrellaRight : s.HeldNoUmbrellaLeft) : front) ?? (right ? s.IdleRight : s.IdleLeft);
                            default:
                                return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                        }
                    case StateWarmHands:
                        if (s.HasWarmHands) return right ? s.WarmHandsRight : s.WarmHandsLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateHotCocoa:
                        if (s.HasHotCocoa) return right ? s.HotCocoaRight : s.HotCocoaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateLeafJump:
                        if (LeafJumpPhase == 0)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (LeafJumpPhase == 1)
                        {
                            if (s.HasHeldNoUmbrella) return right ? s.HeldNoUmbrellaRight : s.HeldNoUmbrellaLeft;
                            return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                        }
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateBlowerReact:
                        if (s.HasHeldNoUmbrella) return right ? s.HeldNoUmbrellaRight : s.HeldNoUmbrellaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateLeafCatch:
                        if (LeafCatchSmileTimer > 0)
                        {
                            if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                            return front ?? (right ? s.IdleRight : s.IdleLeft);
                        }
                        if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StatePileInspect:
                        if (AutumnHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                        return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateLeafToss:
                        switch (LeafTossPhase)
                        {
                            case 0:
                                if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                                return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                            case 1:
                                if (s.HasLeafToss) return right ? s.LeafScoopRight : s.LeafScoopLeft;
                                return s.HasJarLook ? (right ? s.JarLookRight : s.JarLookLeft) : (side ?? (right ? s.IdleRight : s.IdleLeft));
                            case 2:
                                if (s.LeafTossRight != null) return right ? s.LeafTossRight : s.LeafTossLeft;
                                if (s.HasSnowFight) return right ? s.SnowThrow2Right : s.SnowThrow2Left;
                                return (s.HasWaveNoUmbrella ? (right ? s.WaveNoUmbrellaLeft : s.WaveNoUmbrellaRight) : front) ?? (right ? s.IdleRight : s.IdleLeft);
                            case 3:
                                if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                                return (s.HasWaveNoUmbrella ? (right ? s.WaveNoUmbrellaLeft : s.WaveNoUmbrellaRight) : front) ?? (right ? s.IdleRight : s.IdleLeft);
                            default:
                                return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                        }
                    case StateLeafSweep:
                        if (SweepTick < 0)
                        {
                            if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                            return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                        }
                        if (s.HasLeafSweep) return ((SweepTick / 12) % 2 == 0) ? (right ? s.LeafSweep1Right : s.LeafSweep1Left) : (right ? s.LeafSweep2Right : s.LeafSweep2Left);
                        if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                        return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                    case StateYakiImo:
                        if (s.HasYakiImo) return right ? s.YakiImoRight : s.YakiImoLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateHotTea:
                        if (s.HasHotTea) return right ? s.HotTeaRight : s.HotTeaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateHanamiSit:
                        if (SakuraHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (s.HasSit) return right ? s.SitRight : s.SitLeft;
                        if (s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateSakuraTreeWatch:
                        if (SakuraHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                    case StatePetalCatch:
                        if (PetalCatchSmileTimer > 0)
                        {
                            if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                            return front ?? (right ? s.IdleRight : s.IdleLeft);
                        }
                        if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateFanBreeze:
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateHanamiDango:
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateSakuraPhoto:
                        if (SakuraHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (PhotoPhase == 2 && s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                    case StatePetalToss:
                        switch (PetalTossPhase)
                        {
                            case 0:
                                if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                                return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                            case 1:
                                if (s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                                if (s.HasSit) return right ? s.SitRight : s.SitLeft;
                                return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                            case 2:
                                if (s.LeafTossRight != null) return right ? s.LeafTossRight : s.LeafTossLeft;
                                if (s.HasSnowFight) return right ? s.SnowThrow2Right : s.SnowThrow2Left;
                                return (s.HasWaveNoUmbrella ? (right ? s.WaveNoUmbrellaLeft : s.WaveNoUmbrellaRight) : front) ?? (right ? s.IdleRight : s.IdleLeft);
                            case 3:
                                if (s.HasLookUpNight) return right ? s.LookUpNightRight : s.LookUpNightLeft;
                                return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                            default:
                                return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                        }
                    case StateSensuWave:
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateCatPet:
                        if (CatHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (CatPhase == 1 && s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaRight : s.WaveNoUmbrellaLeft;
                        if (s.HasCatPet)
                        {
                            CharacterFrame[] arr = right ? s.CatPetRight : s.CatPetLeft;
                            int idx = arr.Length >= 4 ? CatPetFrameIndex : 0;
                            return arr[Math.Min(idx, arr.Length - 1)];
                        }
                        if (s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                        return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateCatFeed:
                        if (CatHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (CatPhase == 0 && s.HasJarLook) return right ? s.JarLookRight : s.JarLookLeft;
                        return front ?? (side ?? (right ? s.IdleRight : s.IdleLeft));
                    case StateCatPlay:
                        if (CatHeading)
                        {
                            if (s.WalkNoUmbrellaRight != null) return right ? s.WalkNoUmbrellaRight[Frame] : s.WalkNoUmbrellaLeft[Frame];
                            return right ? s.WalkRight[Frame] : s.WalkLeft[Frame];
                        }
                        if (s.HasCatPlay)
                        {
                            CharacterFrame[] arr = right ? s.CatPlayRight : s.CatPlayLeft;
                            return arr[Math.Min(CatPlayFrameIndex, arr.Length - 1)];
                        }
                        // Fallback when no cat_play_1..4 sprites: flipped WaveNoUmbrella + procedural wand
                        if (s.HasWaveNoUmbrella) return right ? s.WaveNoUmbrellaLeft : s.WaveNoUmbrellaRight;
                        return side ?? (front ?? (right ? s.IdleRight : s.IdleLeft));
                    default:
                        // looking back / up, waving, held: standing facing the viewer, watching the fireflies
                        return front ?? (right ? s.IdleRight : s.IdleLeft);
                }
            }
        }

        public CharacterFrame CurrentFrame
        {
            get
            {
                if (NightMode) return NightFrame;
                bool right = Facing > 0;
                switch (State)
                {
                    case StateIdle: return right ? Sprites.IdleRight : Sprites.IdleLeft;
                    case StateLookBack: return right ? Sprites.BackRight : Sprites.BackLeft;
                    case StateLookUp: return right ? Sprites.UpRight : Sprites.UpLeft;
                    case StateLookDown: return right ? Sprites.DownRight : Sprites.DownLeft;
                    case StateWave: return right ? Sprites.WaveRight : Sprites.WaveLeft;
                    case StateRainbow: return right ? Sprites.RainbowRight : Sprites.RainbowLeft;
                    case StateMeet: return right ? Sprites.StandRight : Sprites.StandLeft;
                    case StateShelterSide: return right ? Sprites.ShelterSideRight : Sprites.ShelterSideLeft;
                    case StateShelterFront: return right ? Sprites.ShelterFrontRight : Sprites.ShelterFrontLeft;
                    case StateSit: return right ? Sprites.SitRight : Sprites.SitLeft;
                    case StatePairStand:
                        if (SharingUnderPartner && Sprites.StandNoUmbrellaRight != null)
                            return right ? Sprites.StandNoUmbrellaRight : Sprites.StandNoUmbrellaLeft;
                        return right ? Sprites.StandRight : Sprites.StandLeft;
                    case StateHeld:
                    case StateFalling: return right ? Sprites.HeldRight : Sprites.HeldLeft;
                    case StateCatPet:
                    case StateCatFeed:
                    case StateCatPlay:
                        if (CatHeading) return right ? Sprites.WalkRight[Frame] : Sprites.WalkLeft[Frame];
                        return right ? Sprites.DownRight : Sprites.DownLeft;
                    default:
                        if (SharingUnderPartner) return right ? Sprites.WalkNoUmbrellaRight[Frame] : Sprites.WalkNoUmbrellaLeft[Frame];
                        return right ? Sprites.WalkRight[Frame] : Sprites.WalkLeft[Frame];
                }
            }
        }
    }
}