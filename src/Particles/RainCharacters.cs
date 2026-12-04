using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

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
    }

    public class CharacterSpriteSet
    {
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

        private struct Scan
        {
            public Rectangle Body;      // opaque pixels
            public Rectangle Canopy;    // blue umbrella pixels (Width = 0 if none)
        }

        private static Scan ScanImage(Bitmap src)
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
            for (int y = y0; y < Math.Min(h, body.Bottom + 1); y++)
            {
                for (int x = body.Left; x < body.Right; x++)
                {
                    int p = px[y * w + x];
                    int A = (p >> 24) & 255;
                    if (A < 8) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    int mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B));
                    if (mn > 170 && mx - mn < 28)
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
        /// Scales the region <paramref name="region"/> of src so the body is DisplayHeight tall.
        /// anchorX is the source x that becomes the character's X.
        /// </summary>
        private static CharacterFrame Build(Bitmap src, Rectangle region, float s, float anchorX, Rectangle canopy, bool mirror)
        {
            int pad = 2;
            int dw = (int)Math.Ceiling(region.Width * s) + pad * 2;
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
                g.DrawImage(src, new RectangleF(pad, pad, region.Width * s, region.Height * s), region, GraphicsUnit.Pixel);
            }

            CharacterFrame f = new CharacterFrame();
            f.Image = dst;
            float ax = pad + (anchorX - region.Left) * s;
            f.OffsetX = mirror ? dw - ax : ax;
            f.OffsetY = pad + region.Height * s;   // feet (bottom of the body, incl. the drawn shadow)

            if (canopy.Width > 0)
            {
                float feetSrc = region.Bottom;
                float cx = (canopy.Left + canopy.Width * 0.5f - anchorX) * s;
                f.HasCanopy = true;
                f.CanopyCx = mirror ? -cx : cx;
                f.CanopyHalfW = canopy.Width * 0.5f * s;
                f.CanopyTop = (canopy.Top - feetSrc) * s;
                f.CanopyRim = (canopy.Bottom - feetSrc) * s;
            }
            return f;
        }

        /// <summary>Scale and anchor of the walk cycle; every image on the same canvas size reuses them.</summary>
        private class LoadContext
        {
            public string Dir;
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
                Scan sc = ScanImage(b);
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
                    return Build(fixedImg, sc.Body, s, anchorX, OpenCanopy(sc), mirror);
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
            string rf = FirstExisting(ctx.Dir, name + "_right.png", name + ".png");
            if (rf == null) return false;
            string lf = FirstExisting(ctx.Dir, name + "_left.png");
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
                    scans[i] = ScanImage(imgs[i]);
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
                        right[i] = Build(fixedImg, union, ctx.Scale, ctx.AnchorX, OpenCanopy(scans[i]), false);
                        if (!hasLeft) left[i] = Build(fixedImg, union, ctx.Scale, ctx.AnchorX, OpenCanopy(scans[i]), true);
                    }
                }
                if (hasLeft)
                {
                    for (int i = 0; i < WalkFrames; i++)
                    {
                        using (Bitmap lb = new Bitmap(Path.Combine(ctx.Dir, leftPrefix + (i + 1) + ".png")))
                        {
                            Scan ls = ScanImage(lb);
                            Rectangle lunion = new Rectangle(lb.Width - union.Right, union.Top, union.Width, union.Height);
                            using (Bitmap fixedImg = WithDarkShadow(lb, ls.Body))
                            {
                                left[i] = Build(fixedImg, lunion, ctx.Scale, lb.Width - ctx.AnchorX, OpenCanopy(ls), false);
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
            ctx.Dir = Path.Combine(root, kind);
            if (!File.Exists(Path.Combine(ctx.Dir, "walk_right_1.png"))) return null;

            CharacterSpriteSet set = new CharacterSpriteSet();
            int narrowest;
            if (!LoadWalk(ctx, "walk_right_", "walk_left_", true, out set.WalkRight, out set.WalkLeft, out narrowest)) return null;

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

        public string Kind;
        public CharacterSpriteSet Sprites;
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
            get { return Partner != null && !IsLeader && Sprites.WalkNoUmbrellaRight != null; }
        }

        public CharacterFrame CurrentFrame
        {
            get
            {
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
                    case StatePairStand:
                        if (SharingUnderPartner && Sprites.StandNoUmbrellaRight != null)
                            return right ? Sprites.StandNoUmbrellaRight : Sprites.StandNoUmbrellaLeft;
                        return right ? Sprites.StandRight : Sprites.StandLeft;
                    case StateHeld:
                    case StateFalling: return right ? Sprites.HeldRight : Sprites.HeldLeft;
                    default:
                        if (SharingUnderPartner) return right ? Sprites.WalkNoUmbrellaRight[Frame] : Sprites.WalkNoUmbrellaLeft[Frame];
                        return right ? Sprites.WalkRight[Frame] : Sprites.WalkLeft[Frame];
                }
            }
        }
    }
}