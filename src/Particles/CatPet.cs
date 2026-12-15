using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BoWeather.Particles
{
    /// <summary>The cat's pictures from assets/pet/cat, scaled once to display size (CharacterFrame: X = centre, Y = feet).</summary>
    public class CatSprites
    {
        public const float SitHeight = 58f;          // a sitting cat on screen, in px

        public CharacterFrame[] WalkRight, WalkLeft;
        public bool NewWalk;                          // walk_right_1..12 or 1..6 (otherwise the 4 old frames)
        public readonly Dictionary<string, CharacterFrame> Right = new Dictionary<string, CharacterFrame>();
        public readonly Dictionary<string, CharacterFrame> Left = new Dictionary<string, CharacterFrame>();
        public readonly Dictionary<string, Bitmap> Fx = new Dictionary<string, Bitmap>();
        public bool HasHeld;

        public CharacterFrame Pose(string name, int facing)
        {
            CharacterFrame f;
            Dictionary<string, CharacterFrame> d = facing > 0 ? Right : Left;
            if (d.TryGetValue(name, out f)) return f;
            return d.TryGetValue("idle_1", out f) ? f : null;
        }

        public bool Has(string name) { return Right.ContainsKey(name); }

        // ------------------------------------------------------------------

        private static readonly object _lock = new object();
        private static CatSprites _cache;
        private static bool _tried;

        /// <summary>Which way each picture looks: +1 right, -1 left, 0 the viewer (never mirrored).</summary>
        private static readonly Dictionary<string, int> Native = new Dictionary<string, int>
        {
            { "idle_1", 0 }, { "idle_2", 0 }, { "idle_3", 0 }, { "idle_blink", 0 },
            { "sit_front", 0 }, { "sit_tilt", 0 }, { "sit_look_side", 1 }, { "sit_look_back", -1 },
            { "sleep_curl", -1 }, { "sleep_side", -1 }, { "sleep_stretch", -1 },
            { "react_surprised", 0 }, { "react_happy", 0 }, { "react_paw", 1 }, { "react_roll", -1 },
            { "groom", 1 }, { "groom_1", 1 }, { "groom_2", 1 }, { "groom_3", 1 }, { "groom_4", 1 },
            { "jump_1", 1 }, { "jump_2", 1 }, { "jump_3", 1 }, { "jump_4", 1 },
            { "stretch", -1 }, { "pounce", 0 }, { "back", 0 }, { "peek", 0 }, { "box", 0 }, { "box_empty", 0 },
            { "box_sniff", -1 }, { "box_climb", 0 }, { "box_sit", 0 }, { "box_happy", 0 }, { "box_peek", 0 },
            { "box_sleep", 0 }, { "box_loaf", 0 }, { "box_tilt", 0 }, { "box_paw", 0 }, { "box_dive", 0 },
            { "wave_paw", -1 }, { "held", 0 }
        };

        private static string FindDir()
        {
            string asmDir = "";
            try { asmDir = Path.GetDirectoryName(typeof(CatSprites).Assembly.Location) ?? ""; } catch { }
            string[] c =
            {
                Path.Combine(asmDir, Path.Combine("assets", Path.Combine("pet", "cat"))),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Path.Combine("assets", Path.Combine("pet", "cat"))),
                Path.Combine(Environment.CurrentDirectory, Path.Combine("assets", Path.Combine("pet", "cat")))
            };
            foreach (string d in c)
            {
                try { if (File.Exists(Path.Combine(d, "idle_1.png"))) return d; } catch { }
            }
            return null;
        }

        private static int _available = -1;
        public static bool IsAvailable
        {
            get
            {
                if (_available < 0) _available = FindDir() != null ? 1 : 0;
                return _available == 1;
            }
        }

        private static volatile bool _preloadStarted;

        /// <summary>Loads the pictures on a background thread, so panels and "+ Cat" do not have to wait.</summary>
        public static void PreloadAsync()
        {
            if (_preloadStarted) return;
            _preloadStarted = true;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { Get(); } catch { } });
        }

        /// <summary>The pictures if they are loaded already, otherwise null (never waits).</summary>
        public static CatSprites TryGetLoaded()
        {
            if (!System.Threading.Monitor.TryEnter(_lock)) return null;
            try { return _tried ? _cache : null; }
            finally { System.Threading.Monitor.Exit(_lock); }
        }

        public static CatSprites Get()
        {
            lock (_lock)
            {
                if (_tried) return _cache;
                _tried = true;
                try { _cache = Load(FindDir()); } catch { _cache = null; }
                return _cache;
            }
        }

        private static int[] Pixels(Bitmap src, out int w, out int h)
        {
            w = src.Width; h = src.Height;
            int[] px = new int[w * h];
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, w, h);
                BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
            }
            return px;
        }

        /// <summary>Opaque area of a picture; light colourless pixels at the very bottom (a drawn shadow) are not counted.</summary>
        private static Rectangle BodyOf(int[] px, int w, int h)
        {
            int l = w, t = h, r = -1, b = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (((px[y * w + x] >> 24) & 255) < 40) continue;
                    if (x < l) l = x;
                    if (x > r) r = x;
                    if (y < t) t = y;
                    if (y > b) b = y;
                }
            }
            if (r < 0) return new Rectangle(0, 0, w, h);
            return Rectangle.FromLTRB(l, t, r + 1, b + 1);
        }

        /// <summary>A light grey shadow drawn under the feet looks like a white patch at night: make it dark.</summary>
        private static void DarkenShadow(int[] px, int w, int h, Rectangle body)
        {
            int y0 = Math.Max(0, body.Bottom - (int)(body.Height * 0.08f));
            for (int y = y0; y < body.Bottom; y++)
            {
                for (int x = body.Left; x < body.Right; x++)
                {
                    int p = px[y * w + x];
                    int a = (p >> 24) & 255;
                    if (a < 8) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    int mx = Math.Max(R, Math.Max(G, B)), mn = Math.Min(R, Math.Min(G, B));
                    // A light grey shadow, or a see-through grey one (the fur is solid; the drawn shadow is not)
                    bool shadow = (mn > 165 && mx - mn < 26) || (a < 246 && mx - mn < 10 && mn > 90);
                    if (shadow) px[y * w + x] = ((int)(a * 0.3f) << 24) | (12 << 16) | (16 << 8) | 26;
                }
            }
        }

        private static CharacterFrame Build(int[] px, int w, int h, Rectangle region, float s, float anchorX, bool mirror)
        {
            using (Bitmap src = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                BitmapData d = src.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(px, 0, d.Scan0, px.Length);
                src.UnlockBits(d);
                int pad = 2;
                int dw = (int)Math.Ceiling(region.Width * s) + pad * 2, dh = (int)Math.Ceiling(region.Height * s) + pad * 2;
                Bitmap dst = new Bitmap(dw, dh, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(dst))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    if (mirror) { g.TranslateTransform(dw, 0f); g.ScaleTransform(-1f, 1f); }
                    g.DrawImage(src, new RectangleF(pad, pad, region.Width * s, region.Height * s), region, GraphicsUnit.Pixel);
                }
                CharacterFrame f = new CharacterFrame();
                f.Image = dst;
                float ax = pad + (anchorX - region.Left) * s;
                f.OffsetX = mirror ? dw - ax : ax;
                f.OffsetY = pad + region.Height * s;
                return f;
            }
        }

        private static CatSprites Load(string dir)
        {
            if (dir == null) return null;
            CatSprites set = new CatSprites();

            // Scale: the sitting idle cat is SitHeight tall; all cut-out poses share it (they come from one sheet)
            List<int> heights = new List<int>();
            foreach (string n in new[] { "idle_1", "idle_2", "idle_3" })
            {
                string f = Path.Combine(dir, n + ".png");
                if (!File.Exists(f)) continue;
                using (Bitmap b = new Bitmap(f))
                {
                    int w, h;
                    int[] px = Pixels(b, out w, out h);
                    heights.Add(BodyOf(px, w, h).Height);
                }
            }
            if (heights.Count == 0) return null;
            heights.Sort();
            float s = SitHeight / Math.Max(1, heights[heights.Count / 2]);

            foreach (KeyValuePair<string, int> kv in Native)
            {
                string f = Path.Combine(dir, kv.Key + ".png");
                if (!File.Exists(f)) continue;
                using (Bitmap b = new Bitmap(f))
                {
                    int w, h;
                    int[] px = Pixels(b, out w, out h);
                    Rectangle body = BodyOf(px, w, h);
                    DarkenShadow(px, w, h, body);
                    float ax = body.Left + body.Width * 0.5f;
                    int native = kv.Value;
                    set.Right[kv.Key] = Build(px, w, h, body, s, ax, native < 0);
                    set.Left[kv.Key] = Build(px, w, h, body, s, ax, native > 0);
                }
            }
            set.HasHeld = set.Right.ContainsKey("held");
            if (!set.Right.ContainsKey("idle_1")) return null;

            // Walk: 12 smooth frames on one canvas (facing right), else 6 frames, else the 4 old cut-outs (facing left)
            set.WalkRight = LoadWalk(dir, "walk_right_", 12, s, false, out set.NewWalk, false);
            set.WalkLeft = LoadWalk(dir, "walk_right_", 12, s, true, out set.NewWalk, false);
            if (set.WalkRight == null || set.WalkLeft == null)
            {
                set.WalkRight = LoadWalk(dir, "walk_right_", 6, s, false, out set.NewWalk, false);
                set.WalkLeft = LoadWalk(dir, "walk_right_", 6, s, true, out set.NewWalk, false);
            }
            if (set.WalkRight == null || set.WalkLeft == null)
            {
                bool dummy;
                set.WalkRight = LoadWalk(dir, "old_walk_left_", 4, s, true, out dummy, true);
                set.WalkLeft = LoadWalk(dir, "old_walk_left_", 4, s, false, out dummy, true);
                set.NewWalk = false;
                if (set.WalkRight == null) { set.WalkRight = new[] { set.Right["idle_1"] }; set.WalkLeft = new[] { set.Left["idle_1"] }; }
            }

            foreach (string fx in new[] { "exclaim", "question", "heart", "note", "zzz", "grumpy", "butterfly", "paw" })
            {
                string f = Path.Combine(dir, "fx_" + fx + ".png");
                if (!File.Exists(f)) continue;
                using (Bitmap b = new Bitmap(f))
                {
                    Bitmap p = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(p)) { g.Clear(Color.Transparent); g.DrawImage(b, 0, 0, b.Width, b.Height); }
                    set.Fx[fx] = p;
                }
            }
            return set;
        }

        private static CharacterFrame BuildCut(string file, float s, bool mirror)
        {
            using (Bitmap b = new Bitmap(file))
            {
                int w, h;
                int[] px = Pixels(b, out w, out h);
                Rectangle body = BodyOf(px, w, h);
                DarkenShadow(px, w, h, body);
                return Build(px, w, h, body, s, body.Left + body.Width * 0.5f, mirror);
            }
        }

        /// <summary>
        /// Walk frames. New frames share one canvas: same scale and anchor for all of them (scaled so the walking
        /// cat is as tall as the old walk). Old frames are separate cut-outs on the sheet's scale.
        /// </summary>
        private static CharacterFrame[] LoadWalk(string dir, string prefix, int count, float sheetScale, bool mirror, out bool found, bool separate)
        {
            found = false;
            for (int i = 1; i <= count; i++) if (!File.Exists(Path.Combine(dir, prefix + i + ".png"))) return null;
            int[][] pxs = new int[count][];
            int w = 0, h = 0;
            Rectangle union = Rectangle.Empty;
            Rectangle[] bodies = new Rectangle[count];
            List<int> hs = new List<int>();
            for (int i = 0; i < count; i++)
            {
                using (Bitmap b = new Bitmap(Path.Combine(dir, prefix + (i + 1) + ".png")))
                {
                    int bw, bh;
                    pxs[i] = Pixels(b, out bw, out bh);
                    bodies[i] = BodyOf(pxs[i], bw, bh);
                    DarkenShadow(pxs[i], bw, bh, bodies[i]);
                    if (!separate && i > 0 && (bw != w || bh != h)) return null;   // new frames must share one canvas
                    w = bw; h = bh;
                    union = i == 0 ? bodies[i] : Rectangle.Union(union, bodies[i]);
                    hs.Add(bodies[i].Height);
                }
            }
            hs.Sort();
            const float WalkHeight = 57f;     // the old walk on the sheet scale is about this tall (tail up)
            float s = separate ? sheetScale : WalkHeight / Math.Max(1, hs[hs.Count / 2]);
            CharacterFrame[] frames = new CharacterFrame[count];
            for (int i = 0; i < count; i++)
            {
                if (separate)
                {
                    // Cut-outs differ in size: each is anchored at its own centre
                    frames[i] = BuildCut(Path.Combine(dir, prefix + (i + 1) + ".png"), s, mirror);
                }
                else
                {
                    // One canvas: the same region and anchor for every frame, so the cat does not jump
                    frames[i] = Build(pxs[i], w, h, union, s, union.Left + union.Width * 0.5f, mirror);
                }
            }
            found = true;
            return frames;
        }
    }

    /// <summary>A little effect (heart, "!", zzz...) floating up from the cat.</summary>
    public class CatFx
    {
        public string Name;
        public float X, Y, Vx, Vy, Size, Life, MaxLife, Phase;
        public bool Flutter;               // butterfly: wobbles around instead of rising
    }

    /// <summary>
    /// The desktop cat (one for all monitors). It walks along the taskbar or a window, sits, grooms, stretches
    /// and naps; clicks get a reaction, the mouse can carry it, a right-click sends it home. It stays through
    /// every weather. Coordinates are local to one monitor's overlay; the cat moves between monitors while
    /// it is dragged. Public methods are called while that overlay's interaction lock is held.
    /// </summary>
    public class CatManager
    {
        public const int MaxCats = 1;
        public const int MaxBoxes = 1;
        private static int _total;            // cats on all monitors
        private static int _totalBoxes;       // cardboard boxes on all monitors
        private static readonly object _totalLock = new object();
        public static int TotalCats { get { lock (_totalLock) return _total; } }
        public static int TotalBoxes { get { lock (_totalLock) return _totalBoxes; } }

        /// <summary>The "+ Cat" and "+ Box" buttons in the tool panels call these (set by the primary overlay).</summary>
        public static Func<bool> RequestAdd;
        public static Func<bool> RequestAddBox;

        public const int StWalk = 0, StSit = 1, StGroom = 2, StStretch = 3, StSleep = 4, StReact = 5, StHeld = 6, StFalling = 7;
        public const int StStalk = 8, StChase = 9, StNosePerch = 10, StWatchJar = 11, StSeekShelter = 12;
        public const int StJumpPrep = 13, StJump = 14, StJumpLand = 15;
        public const int StSocial = 16, StFollowChar = 17;
        public const int StSeekBox = 18, StInBox = 19, StPeek = 20;

        private static readonly string[] GroomSeq =
        {
            "groom_1", "groom_2", "groom_3", "groom_2", "groom_3",
            "groom_4", "groom_2", "groom_3", "groom_4", "groom_1"
        };

        // World references wired by ParticleSystem (optional; all null-checked)
        public EffectType CurrentEffect = EffectType.Snow;
        public Func<float, float, float, float, Particle> FindFirefly;
        public Func<float, float, float, float, Particle> FindFallingPetalOrLeaf;
        public FireflyJarManager Jars;
        public RainManager Rain;
        public SnowplowManager Snowplow;
        public SnowballManager Snowballs;
        public SakuraManager Sakura;

        private class Cat
        {
            public float X, Y, Vx, Vy, PrevY;
            public int Facing = 1;
            public int State = StWalk;
            public int Timer;
            public int Frame, FrameTick;
            public float WalkPhase;            // continuous frame phase locked to horizontal stride distance
            public string Pose = "idle_1";
            public float Alpha;
            public bool Leaving;
            public IntPtr Window = IntPtr.Zero;
            public float WinOffsetX;
            public float GrabOffsetX, GrabOffsetY;
            public int BlinkTimer = 120;
            public int AwakeFrames;            // time since the last nap (naps get more likely)
            public int FxTimer;
            public float Sway, SwayV;          // swinging while carried
            public bool Entering = true;       // walking in from the screen edge
            public bool LookingAtCursor;       // true while looking toward a nearby cursor
            public int ActionCooldown;         // cooldown between seasonal interactions (chase, swat, jar, etc.)
            public Particle TargetFly;         // firefly being stalked, chased, or perched near nose
            public FireflyJar TargetJar;       // glowing jar being approached/watched
            public float TargetX;              // desired X position (e.g. beside jar or under bus stop)
            public bool WasUnderShelter;       // true while sheltered under a bus stop roof in rain
            public float JumpGroundY;          // ground Y where the current jump started (for dynamic shadow)
            public float JumpLaunchVx, JumpLaunchVy;
            public string JumpAirPose = "pounce";
            public IntPtr JumpIgnoreWin = IntPtr.Zero;
            public float LandSquash;           // 0..1 soft landing cushion
            public int GroomTick;              // drives rhythmic paw-licking strokes & paw switching
            public RainCharacter SocialChar;   // character currently petting, feeding, or playing with the cat
            public int SocialMode;             // 0 = petted, 1 = treat bowl, 2 = teaser wand
            public int SocialTick;
            public float SocialTargetX;        // focus X (bowl or lure position)
            public RainCharacter FollowChar;   // character the cat is tagging along behind / sheltering under
            public int FollowCooldown;
            public int GreetCharCooldown;
            public int BoxCooldown;            // cooldown before hopping back into a box or spawning an auto-box
            public int BoxNapTimer;            // occasional cozy zzz while relaxing inside the box
            public int BoxPhase;               // 0=sniffing outside, 1=climbing over rim, 2=cozy inside cycling poses
            public int BoxSubTimer;            // frames until next box pose / phase transition
        }

        private class CatBox
        {
            public float X, Y, Vy, PrevY;
            public IntPtr Window = IntPtr.Zero;
            public float WinOffsetX;
            public float GrabOffsetX, GrabOffsetY;
            public float Alpha = 0f;
            public float LandSquash;
            public bool Falling, Grabbed, Removing, Auto;
        }

        private readonly Random _rand = new Random();
        private Cat _cat;
        private CatBox _box;
        private readonly List<CatFx> _fx = new List<CatFx>();
        private int _screenW = 1920, _screenH = 1080, _floorY = 1040;
        private float _tick;

        private bool _down, _dragging;
        private bool _downOnBox, _draggingBox;
        private float _pressX, _pressY, _lastX;

        public bool HasCat { get { return _cat != null; } }
        public bool HasBox { get { return _box != null && !_box.Removing; } }
        public bool HasAny { get { return _cat != null || _box != null; } }
        public bool IsBoxAuto { get { return _box != null && _box.Auto; } }
        public float BoxX { get { return _box != null ? _box.X : 0f; } }
        public float BoxY { get { return _box != null ? _box.Y : 0f; } }
        public IntPtr BoxWindow { get { return _box != null ? _box.Window : IntPtr.Zero; } }
        public bool IsDragging { get { return (_down && _cat != null) || (_downOnBox && _box != null); } }
        public int State { get { return _cat != null ? _cat.State : -1; } }
        public float CatX { get { return _cat != null ? _cat.X : 0f; } }
        public float CatY { get { return _cat != null ? _cat.Y : 0f; } }
        public IntPtr CatWindow { get { return _cat != null ? _cat.Window : IntPtr.Zero; } }
        public int CatFacing { get { return _cat != null ? _cat.Facing : 1; } }
        public bool IsCatLeaving { get { return _cat == null || _cat.Leaving; } }
        public bool IsCatSleeping { get { return _cat != null && _cat.State == StSleep && !_cat.Leaving; } }
        public int SocialMode { get { return _cat != null ? _cat.SocialMode : -1; } }
        public RainCharacter SocialPartner { get { return _cat != null ? _cat.SocialChar : null; } }
        public RainCharacter FollowPartner { get { return _cat != null ? _cat.FollowChar : null; } }
        public bool IsCatAvailableForInteraction
        {
            get
            {
                Cat c = _cat;
                if (c == null || c.Leaving || c.Entering || _down || _dragging) return false;
                return c.State == StWalk || c.State == StSit || c.State == StGroom || c.State == StStretch ||
                       c.State == StSleep || c.State == StFollowChar;
            }
        }
        public string CurrentPose { get { return _cat != null ? _cat.Pose : null; } }
        public IList<CatFx> Effects { get { return _fx.AsReadOnly(); } }

        /// <summary>Starts a coordinated interaction between a character and the cat (0=pet, 1=treat, 2=teaser).</summary>
        public bool BeginCharacterInteraction(RainCharacter ch, int mode, float focusX)
        {
            Cat c = _cat;
            if (c == null || ch == null || c.Leaving || c.Entering || _down || _dragging) return false;
            if (c.Window != ch.Window) return false;
            if (c.SocialChar != null && c.SocialChar != ch) return false;
            if (c.State == StHeld || c.State == StFalling || c.State == StJumpPrep || c.State == StJump || c.State == StJumpLand) return false;

            // Gentle petting while asleep: keep the cat peacefully napping!
            if (c.State == StSleep && mode == 0)
            {
                c.SocialChar = ch;
                c.SocialMode = 0;
                c.SocialTick = 0;
                c.SocialTargetX = focusX;
                c.FollowChar = null;
                AddFx("heart", c.X, c.Y - 46f);
                return true;
            }

            if (c.State == StSleep) return false;

            ReleasePerchedFly(c);
            ClearTargets(c);
            c.LookingAtCursor = false;
            c.SocialChar = ch;
            c.SocialMode = mode;
            c.SocialTick = 0;
            c.SocialTargetX = focusX;
            c.State = StSocial;
            c.Timer = 280;
            c.AwakeFrames = Math.Min(c.AwakeFrames, 1200);
            c.Facing = (ch.X >= c.X) ? 1 : -1;

            CatSprites s = Sprites;
            if (mode == 0)
            {
                c.Pose = "react_happy";
                AddFx("heart", c.X, c.Y - 56f);
            }
            else if (mode == 1)
            {
                float d = Math.Abs(focusX - c.X);
                c.Pose = d > 28f ? "walk" : (s != null && s.Has("groom_1") ? "groom_1" : "react_happy");
                c.Facing = (focusX >= c.X) ? 1 : -1;
                AddFx("note", c.X + c.Facing * 10f, c.Y - 56f);
            }
            else
            {
                c.Pose = (s != null && s.Has("pounce")) ? "pounce" : "react_paw";
                AddFx("exclaim", c.X + c.Facing * 12f, c.Y - 58f);
            }
            return true;
        }

        /// <summary>Keeps an active character-cat interaction synchronized while the character stays engaged.</summary>
        public void KeepCharacterInteraction(RainCharacter ch, int mode, float focusX)
        {
            Cat c = _cat;
            if (c == null || ch == null || c.SocialChar != ch) return;
            c.SocialMode = mode;
            c.SocialTargetX = focusX;
            if (c.State == StSocial && c.Timer < 60) c.Timer = 60;
        }

        /// <summary>Ends a character-cat interaction gracefully.</summary>
        public void EndCharacterInteraction(RainCharacter ch, bool happyEnd)
        {
            Cat c = _cat;
            if (c == null || ch == null || c.SocialChar != ch) return;
            c.SocialChar = null;
            if (c.State == StSocial)
            {
                c.State = StSit;
                c.Pose = happyEnd ? "react_happy" : "idle_1";
                c.Timer = happyEnd ? 95 : 110;
                c.ActionCooldown = 220;
                c.FollowCooldown = 180;
                if (happyEnd) AddFx("heart", c.X, c.Y - 56f);
            }
        }

        private CatSprites Sprites { get { return CatSprites.Get(); } }

        // ------------------------------------------------------------------
        // Adding / removing
        // ------------------------------------------------------------------

        /// <summary>A cat walks in from the nearest screen edge. False if there is one already or the pictures are missing.</summary>
        public bool AddCat()
        {
            if (Sprites == null) return false;
            lock (_totalLock)
            {
                if (_total >= MaxCats) return false;
                _total++;
            }
            Cat c = new Cat();
            int w = _screenW > 0 ? _screenW : 1920;
            bool fromLeft = _rand.Next(0, 2) == 0;
            c.X = fromLeft ? -30f : w + 30f;
            c.Facing = fromLeft ? 1 : -1;
            c.Y = _floorY;
            c.State = StWalk;
            c.Timer = 240 + _rand.Next(0, 240);
            c.Alpha = 1f;
            _cat = c;
            return true;
        }

        private void RemoveCat()
        {
            if (_cat == null) return;
            if (_box != null && _box.Auto) _box.Removing = true;
            _cat = null;
            _fx.Clear();
            _down = _dragging = false;
            lock (_totalLock) { if (_total > 0) _total--; }
        }

        /// <summary>Places a movable cardboard box on the taskbar (or promotes an existing auto-box to a permanent box).</summary>
        public bool AddBox(bool autoBox = false, float? atX = null)
        {
            CatSprites s = Sprites;
            if (s == null || !s.Has("box")) return false;
            if (_box != null)
            {
                if (!autoBox && (_box.Auto || _box.Removing))
                {
                    _box.Auto = false;
                    _box.Removing = false;
                    _box.Alpha = Math.Max(_box.Alpha, 0.25f);
                    return true;
                }
                return false;
            }
            lock (_totalLock)
            {
                if (_totalBoxes >= MaxBoxes) return false;
                _totalBoxes++;
            }
            int w = _screenW > 0 ? _screenW : 1920;
            CatBox b = new CatBox();
            if (atX.HasValue)
            {
                b.X = Math.Max(68f, Math.Min(w - 68f, atX.Value));
            }
            else if (_cat != null && !_cat.Leaving && _cat.Window == IntPtr.Zero)
            {
                float off = _cat.X < w * 0.5f ? 115f : -115f;
                b.X = Math.Max(68f, Math.Min(w - 68f, _cat.X + off));
            }
            else
            {
                b.X = Math.Max(90f, Math.Min(w - 90f, w * 0.78f));
            }
            b.Auto = autoBox;
            if (autoBox)
            {
                b.Y = _floorY;
                b.Falling = false;
                b.Alpha = 0.05f;
            }
            else
            {
                b.Y = Math.Max(40f, _floorY - 95f);
                b.PrevY = b.Y;
                b.Vy = 0f;
                b.Falling = true;
                b.Alpha = 1f;
            }
            _box = b;
            if (!autoBox && _cat != null) _cat.BoxCooldown = Math.Min(_cat.BoxCooldown, 40);
            return true;
        }

        /// <summary>Right-click on the box: fades and removes it (popping the cat safely out if inside).</summary>
        public void RemoveBox()
        {
            if (_box == null) return;
            PopCatOutOfBox(false);
            _box.Removing = true;
            _box.Grabbed = false;
            _downOnBox = _draggingBox = false;
        }

        private void DestroyBoxImmediate()
        {
            if (_box == null) return;
            _box = null;
            _downOnBox = _draggingBox = false;
            lock (_totalLock) { if (_totalBoxes > 0) _totalBoxes--; }
        }

        private void PopCatOutOfBox(bool startledJump)
        {
            Cat c = _cat;
            if (c == null || c.State != StInBox) return;
            if (startledJump)
            {
                int dir = c.X < (_screenW > 0 ? _screenW : 1920) * 0.5f ? 1 : -1;
                AddFx("exclaim", c.X + dir * 12f, c.Y - 56f);
                StartJump(c, dir * 2.5f, -7.8f, null, 0, IntPtr.Zero);
            }
            else
            {
                c.State = StSit;
                c.Pose = "sit_front";
                c.Timer = 90 + _rand.Next(0, 60);
                c.LandSquash = 0.5f;
            }
            c.BoxCooldown = 480 + _rand.Next(0, 240);
        }

        private static void ClearTargets(Cat c)
        {
            if (c == null) return;
            c.TargetFly = null;
            c.TargetJar = null;
            c.SocialChar = null;
            c.FollowChar = null;
        }

        /// <summary>Right-click: the cat goes home (walks off and fades).</summary>
        public void SendHome()
        {
            if (_cat == null) return;
            ClearTargets(_cat);
            if (_cat.State == StInBox && _box != null && _box.Auto) _box.Removing = true;
            if (_cat.State == StHeld || _cat.State == StFalling || _cat.State == StJump) { _cat.State = StFalling; _cat.Vx = 0f; }
            else { _cat.State = StWalk; _cat.Pose = "walk"; }
            _cat.Leaving = true;
            _down = _dragging = false;
        }

        // ------------------------------------------------------------------
        // Mouse
        // ------------------------------------------------------------------

        private CharacterFrame CurrentFrame
        {
            get
            {
                Cat c = _cat;
                CatSprites s = Sprites;
                if (c == null || s == null) return null;
                bool isWalkingSprite = c.State == StWalk || (c.State == StChase && c.Pose == "walk") || c.State == StSeekShelter ||
                    c.State == StSeekBox || (c.State == StWatchJar && c.Pose == "walk") || (c.State == StSocial && c.Pose == "walk") || (c.State == StFollowChar && c.Pose == "walk");
                if (isWalkingSprite)
                {
                    CharacterFrame[] arr = c.Facing > 0 ? s.WalkRight : s.WalkLeft;
                    return arr[Math.Min(c.Frame, arr.Length - 1)];
                }
                if (c.State == StHeld || c.State == StFalling) return s.Pose(s.HasHeld ? "held" : "sit_front", c.Facing);
                return s.Pose(c.Pose, c.Facing);
            }
        }

        public bool HitTest(float x, float y)
        {
            CharacterFrame f = CurrentFrame;
            if (f == null || _cat == null || _cat.Leaving) return false;
            RectangleF r = new RectangleF(_cat.X - f.OffsetX, _cat.Y - f.OffsetY, f.Image.Width, f.Image.Height);
            r.Inflate(4f, 4f);
            return r.Contains(x, y);
        }

        public bool HitTestBox(float x, float y)
        {
            if (_box == null || _box.Removing) return false;
            CatSprites s = Sprites;
            CharacterFrame f = s != null ? (s.Pose("box_empty", 1) ?? s.Pose("box", 1)) : null;
            if (f == null) return false;
            RectangleF r = new RectangleF(_box.X - f.OffsetX, _box.Y - f.OffsetY, f.Image.Width, f.Image.Height);
            r.Inflate(4f, 4f);
            return r.Contains(x, y);
        }

        public bool HitTestAny(float x, float y) { return HitTest(x, y) || HitTestBox(x, y); }

        /// <summary>Right-click: removes cardboard box if clicked on box (popping cat out safely), else sends cat home.</summary>
        public bool HandleRightClick(float x, float y)
        {
            if (_cat != null && _cat.State == StInBox && (HitTest(x, y) || HitTestBox(x, y)))
            {
                RemoveBox();
                return true;
            }
            if (_cat != null && HitTest(x, y))
            {
                SendHome();
                return true;
            }
            if (_box != null && HitTestBox(x, y))
            {
                RemoveBox();
                return true;
            }
            return false;
        }

        /// <summary>Left button down: true if on the cat or cardboard box (click reacts, drag carries).</summary>
        public bool BeginDrag(float x, float y)
        {
            // When cat is inside the box: click pops the cat out playfully; drag moves the box (popping cat out safely)!
            if (_cat != null && _cat.State == StInBox && _box != null && !_box.Removing && (HitTest(x, y) || HitTestBox(x, y)))
            {
                _downOnBox = true;
                _draggingBox = false;
                _pressX = x; _pressY = y; _lastX = x;
                _box.GrabOffsetX = x - _box.X;
                _box.GrabOffsetY = y - _box.Y;
                return true;
            }
            if (HitTest(x, y))
            {
                _down = true;
                _dragging = false;
                _pressX = x; _pressY = y; _lastX = x;
                _cat.GrabOffsetX = x - _cat.X;
                _cat.GrabOffsetY = y - _cat.Y;
                return true;
            }
            if (HitTestBox(x, y))
            {
                _downOnBox = true;
                _draggingBox = false;
                _pressX = x; _pressY = y; _lastX = x;
                _box.GrabOffsetX = x - _box.X;
                _box.GrabOffsetY = y - _box.Y;
                return true;
            }
            return false;
        }

        public void MoveDrag(float x, float y)
        {
            if (_downOnBox && _box != null)
            {
                if (!_draggingBox && (Math.Abs(x - _pressX) > 6f || Math.Abs(y - _pressY) > 6f))
                {
                    _draggingBox = true;
                    _box.Grabbed = true;
                    _box.Falling = false;
                    _box.Window = IntPtr.Zero;
                    _box.Auto = false; // user touched an auto-box -> promote to persistent movable box!
                    _box.Removing = false;
                    _box.Alpha = 1f;
                    if (_cat != null && _cat.State == StInBox) PopCatOutOfBox(true);
                }
                if (_draggingBox)
                {
                    _box.X = x - _box.GrabOffsetX;
                    _box.Y = y - _box.GrabOffsetY;
                }
                return;
            }
            if (!_down || _cat == null) return;
            if (!_dragging && (Math.Abs(x - _pressX) > 6f || Math.Abs(y - _pressY) > 6f))
            {
                _dragging = true;
                ReleasePerchedFly(_cat);
                ClearTargets(_cat);
                _cat.State = StHeld;
                _cat.Window = IntPtr.Zero;
                _cat.Entering = false;
                // Carried by the scruff: hold it just below the cursor
                CharacterFrame f = CurrentFrame;
                _cat.GrabOffsetX = 0f;
                _cat.GrabOffsetY = f != null ? -f.OffsetY + 10f : -40f;
                AddFx("question", _cat.X + _cat.Facing * 14f, _cat.Y - 66f);
            }
            if (_dragging)
            {
                float dx = x - _lastX;
                _lastX = x;
                _cat.SwayV += -dx * 0.25f;
                _cat.X = x - _cat.GrabOffsetX;
                _cat.Y = y - _cat.GrabOffsetY;
                if (Math.Abs(dx) > 1.5f) _cat.Facing = dx > 0 ? 1 : -1;
            }
        }

        public void EndDrag(float x, float y, WindowManager winMgr)
        {
            if (_downOnBox && _box != null)
            {
                MoveDrag(x, y);
                if (_draggingBox)
                {
                    _box.Grabbed = false;
                    _box.Falling = true;
                    _box.Vy = 0f;
                    _box.PrevY = _box.Y;
                    if (_cat != null) _cat.BoxCooldown = Math.Min(_cat.BoxCooldown, 45);
                }
                else if (_cat != null && _cat.State == StInBox)
                {
                    // Click while peeking inside box: playful startled leap out!
                    PopCatOutOfBox(true);
                    if (_box.Auto) _box.Removing = true;
                }
                else
                {
                    // Click empty box: cute little bounce nudge to invite the cat!
                    _box.LandSquash = 0.65f;
                    if (_cat != null) _cat.BoxCooldown = 0;
                }
                _downOnBox = _draggingBox = false;
                return;
            }
            if (!_down || _cat == null) { _down = false; return; }
            MoveDrag(x, y);
            if (_dragging)
            {
                _cat.State = StFalling;
                _cat.Vy = 0f;
                _cat.PrevY = _cat.Y;
            }
            else React();
            _down = _dragging = false;
        }

        public void CancelDrag()
        {
            if (_box != null && _draggingBox) { _box.Grabbed = false; _box.Falling = true; _box.Vy = 0f; _box.PrevY = _box.Y; }
            _downOnBox = _draggingBox = false;
            if (_cat != null && _dragging) { _cat.State = StFalling; _cat.Vy = 0f; _cat.PrevY = _cat.Y; }
            _down = _dragging = false;
        }

        /// <summary>Carried onto another monitor: transfers either the dragged cat or the dragged cardboard box.</summary>
        public bool TransferDragTo(CatManager dst, float dstX, float dstY)
        {
            if (dst == null || dst == this) return false;
            if (_box != null && _draggingBox && dst._box == null)
            {
                CatBox b = _box;
                _box = null;
                _downOnBox = _draggingBox = false;
                b.X = dstX - b.GrabOffsetX;
                b.Y = dstY - b.GrabOffsetY;
                b.Window = IntPtr.Zero;
                dst._box = b;
                dst._downOnBox = dst._draggingBox = true;
                dst._pressX = dstX; dst._pressY = dstY; dst._lastX = dstX;
                return true;
            }
            if (_cat == null || !_dragging || dst._cat != null) return false;
            Cat c = _cat;
            ClearTargets(c);
            _cat = null;
            _down = _dragging = false;
            c.X = dstX - c.GrabOffsetX;
            c.Y = dstY - c.GrabOffsetY;
            dst._cat = c;
            dst._down = dst._dragging = true;
            dst._pressX = dstX; dst._pressY = dstY; dst._lastX = dstX;
            dst._fx.Clear();
            _fx.Clear();
            return true;
        }

        public bool HasTransferableDrag { get { return (_cat != null && _dragging) || (_box != null && _draggingBox); } }

        /// <summary>A click: a little reaction (asleep: wakes up with a start).</summary>
        private void React()
        {
            Cat c = _cat;
            if (c == null || c.Leaving) return;
            ReleasePerchedFly(c);
            ClearTargets(c);
            c.Entering = false;
            int pick = c.State == StSleep ? 0 : _rand.Next(0, 4);
            c.State = StReact;
            c.AwakeFrames = 0;
            float headY = c.Y - 64f;
            switch (pick)
            {
                case 0:
                    c.Pose = "react_surprised"; c.Timer = 90;
                    AddFx("exclaim", c.X + 18f, headY);
                    break;
                case 1:
                    c.Pose = "react_happy"; c.Timer = 130;
                    for (int i = 0; i < 3; i++) AddFx("heart", c.X + (i - 1) * 14f, headY + 6f + i * 4f, i * 14);
                    break;
                case 2:
                    c.Pose = "react_paw"; c.Timer = 150;
                    {
                        CatFx b = AddFx("butterfly", c.X + c.Facing * 22f, c.Y - 70f);
                        if (b != null) { b.Flutter = true; b.MaxLife = b.Life = 150f; }
                    }
                    break;
                default:
                    c.Pose = "react_roll"; c.Timer = 140;
                    AddFx("note", c.X, headY + 20f);
                    break;
            }
        }

        // ------------------------------------------------------------------
        // Behaviour
        // ------------------------------------------------------------------

        private CatFx AddFx(string name, float x, float y, int delay = 0)
        {
            CatSprites s = Sprites;
            if (s == null || !s.Fx.ContainsKey(name)) return null;
            CatFx f = new CatFx();
            f.Name = name;
            f.X = x; f.Y = y;
            f.Vx = (float)(_rand.NextDouble() - 0.5) * 0.3f;
            f.Vy = -0.45f;
            f.Size = name == "zzz" ? 20f : (name == "butterfly" ? 16f : 15f);
            f.MaxLife = f.Life = 70f + delay;
            f.Phase = -delay;
            _fx.Add(f);
            return f;
        }

        private void StartWalk(Cat c, bool turn)
        {
            c.State = StWalk;
            c.Timer = 240 + _rand.Next(0, 360);      // 4-10 s
            c.FrameTick = 0;
            c.WalkPhase = c.Frame;
            if (turn) c.Facing = -c.Facing;
        }

        private void StartGroom(Cat c)
        {
            CatSprites s = Sprites;
            c.State = StGroom;
            c.Pose = (s != null && s.Has("groom_1")) ? "groom_1" : "groom";
            c.GroomTick = 0;
            c.Timer = 220 + _rand.Next(0, 160);      // 3.6-6.3 s paw-licking & face-washing
        }

        private void StartJump(Cat c, float vx, float vy, string airPose, int prepTicks, IntPtr ignoreWin)
        {
            CatSprites s = Sprites;
            bool hasJumpSet = s != null && s.Has("jump_1") && s.Has("jump_2") && s.Has("jump_3");
            c.JumpGroundY = c.Y;
            c.JumpLaunchVx = vx;
            c.JumpLaunchVy = vy;
            c.JumpAirPose = !string.IsNullOrEmpty(airPose) ? airPose : (hasJumpSet ? "jump_3" : "pounce");
            c.JumpIgnoreWin = ignoreWin;
            if (Math.Abs(vx) > 0.2f) c.Facing = vx >= 0f ? 1 : -1;

            if (prepTicks <= 0)
            {
                c.State = StJump;
                c.Window = IntPtr.Zero;
                c.Vx = vx;
                c.Vy = vy;
                c.PrevY = c.Y;
                c.Pose = (hasJumpSet && c.JumpAirPose == "jump_3") ? "jump_2" : c.JumpAirPose;
                c.Timer = 90;
            }
            else
            {
                c.State = StJumpPrep;
                c.Pose = hasJumpSet ? "jump_1" : "pounce";
                c.Timer = prepTicks;
            }
        }

        private bool TryPlanJump(Cat c, WindowManager winMgr, float minX, float maxX)
        {
            const float G = 0.55f;

            // 1. Jump UP onto a reachable floating window above the cat
            if (winMgr != null)
            {
                List<WindowInfo> wins = winMgr.ActiveWindows;
                for (int i = 0; i < wins.Count; i++)
                {
                    WindowInfo w = wins[i];
                    if (w.Handle == c.Window) continue;
                    Rectangle wb = w.Bounds;
                    if (wb.Width < 110) continue;
                    float dh = c.Y - wb.Top;
                    if (dh < 42f || dh > 185f) continue;

                    float landMin = wb.Left + 36f;
                    float landMax = wb.Right - 36f;
                    if (landMin > landMax) continue;
                    float landX = Math.Max(landMin, Math.Min(landMax, c.X));
                    if (Math.Abs(landX - c.X) > 175f) continue;

                    float apexClear = 26f;
                    float vy = -(float)Math.Sqrt(2f * G * (dh + apexClear));
                    float tUp = -vy / G;
                    float tDown = (float)Math.Sqrt(2f * apexClear / G);
                    float vx = (landX - c.X) / Math.Max(14f, tUp + tDown);
                    StartJump(c, vx, vy, null, 16, c.Window);
                    return true;
                }
            }

            // 2. If perched on a floating window, occasionally hop playfully down to the taskbar
            if (c.Window != IntPtr.Zero && _rand.Next(0, 2) == 0)
            {
                int dir = (c.X < _screenW * 0.5f) ? 1 : -1;
                StartJump(c, dir * 2.5f, -6.2f, null, 15, c.Window);
                return true;
            }

            // 3. Playful forward pounce-hop along the taskbar or current window
            int hopDir = c.Facing;
            if (hopDir > 0 && maxX - c.X < 95f) hopDir = -1;
            else if (hopDir < 0 && c.X - minX < 95f) hopDir = 1;
            if ((hopDir > 0 && maxX - c.X >= 70f) || (hopDir < 0 && c.X - minX >= 70f))
            {
                float vx = hopDir * (2.2f + (float)_rand.NextDouble() * 1.1f);
                float vy = -(8.2f + (float)_rand.NextDouble() * 2.0f);
                StartJump(c, vx, vy, null, 15, IntPtr.Zero);
                return true;
            }

            return false;
        }

        private void ChooseNext(Cat c, WindowManager winMgr, float minX, float maxX)
        {
            CatSprites s = Sprites;
            int r = _rand.Next(0, 100);

            // 1. Automatic cozy cardboard box near the screen edges (when no box is out yet)
            if (_box == null && TotalBoxes == 0 && c.Window == IntPtr.Zero && c.BoxCooldown <= 0 &&
                s != null && s.Has("box") && (c.X < 280f || c.X > _screenW - 280f) && _rand.Next(0, 100) < 22)
            {
                if (AddBox(true, c.X))
                {
                    c.X = _box.X;
                    c.Y = _box.Y;
                    c.State = StInBox;
                    c.BoxPhase = s.Has("box_climb") ? 1 : 2;
                    c.Pose = c.BoxPhase == 1 ? "box_climb" : (s.Has("box_sit") ? "box_sit" : "box");
                    c.BoxSubTimer = c.BoxPhase == 1 ? 28 : (90 + _rand.Next(0, 70));
                    c.Timer = 60 * (14 + _rand.Next(0, 12));
                    c.BoxNapTimer = 140 + _rand.Next(0, 120);
                    c.LandSquash = 0.65f;
                    AddFx("heart", c.X, c.Y - 52f);
                    return;
                }
            }

            // 2. Adorable edge-peeking pose (especially when perched on an open window!)
            int peekChance = (c.Window != IntPtr.Zero) ? 24 : 10;
            if (s != null && s.Has("peek") && _rand.Next(0, 100) < peekChance)
            {
                c.State = StPeek;
                c.Pose = "peek";
                c.Timer = 210 + _rand.Next(0, 190);
                AddFx(_rand.Next(0, 2) == 0 ? "question" : "note", c.X + c.Facing * 14f, c.Y - 40f);
                return;
            }

            int sleepChance = c.AwakeFrames > 60 * 90 ? 40 : (CurrentEffect == EffectType.Rain ? 26 : 14);
            if (r < sleepChance)
            {
                c.State = StSleep;
                string[] poses = { "sleep_curl", "sleep_side", "sleep_stretch" };
                c.Pose = poses[_rand.Next(0, poses.Length)];
                c.Timer = 60 * (15 + _rand.Next(0, 26));               // 15-40 s
                c.FxTimer = 60;
            }
            else if (r < sleepChance + 24)
            {
                c.State = StSit;
                int v = _rand.Next(0, 100);
                c.Pose = v < 55 ? "idle_1" : (v < 70 ? "sit_look_side" : (v < 82 ? "sit_tilt" : (v < 92 ? "sit_look_back" : "back")));
                c.Timer = 260 + _rand.Next(0, 260);                     // 4-9 s
            }
            else if (r < sleepChance + 46)
            {
                StartGroom(c);
            }
            else if (r < sleepChance + 60 && !(CurrentEffect == EffectType.Rain && c.WasUnderShelter))
            {
                if (!TryPlanJump(c, winMgr, minX, maxX)) StartWalk(c, _rand.Next(0, 2) == 0);
            }
            else if (r < sleepChance + 69)
            {
                c.State = StStretch; c.Pose = "stretch"; c.Timer = 100;
            }
            else StartWalk(c, _rand.Next(0, 2) == 0);
        }

        private void AdvanceWalk(Cat c, CatSprites s, float speed)
        {
            c.X += c.Facing * speed;
            if (c.Window != IntPtr.Zero) c.WinOffsetX += c.Facing * speed;
            int frameCount = c.Facing > 0 ? s.WalkRight.Length : s.WalkLeft.Length;
            float pxPerFrame = frameCount >= 12 ? 2.82f : (s.NewWalk ? 5.8f : 8.5f);
            c.WalkPhase = (c.WalkPhase + speed / pxPerFrame) % Math.Max(1, frameCount);
            c.Frame = (int)c.WalkPhase % Math.Max(1, frameCount);
        }

        private void ReleasePerchedFly(Cat c)
        {
            if (c != null && c.TargetFly != null)
            {
                Particle fly = c.TargetFly;
                c.TargetFly = null;
                FireflyRenderer.Startle(fly, c.X, c.Y - 24f);
                fly.Heading = (float)(-Math.PI * 0.5 + (_rand.NextDouble() - 0.5) * 0.8);
                fly.Boost = 2.4f;
            }
        }

        private static readonly string[] BoxCozyPoses =
        {
            "box_sit", "box_happy", "box_peek", "box_tilt", "box_loaf", "box_paw", "box_dive", "box_sleep"
        };

        private void PickNextBoxPose(Cat c, CatSprites s)
        {
            string prev = c.Pose;
            string pick = "box";
            for (int tries = 0; tries < 6; tries++)
            {
                string cand = BoxCozyPoses[_rand.Next(0, BoxCozyPoses.Length)];
                if (s != null && s.Has(cand) && (cand != prev || tries == 5)) { pick = cand; break; }
            }
            c.Pose = pick;
            if (pick == "box_sleep")
            {
                c.BoxSubTimer = 175 + _rand.Next(0, 110);
                c.BoxNapTimer = 45;
            }
            else if (pick == "box_dive")
            {
                c.BoxSubTimer = 85 + _rand.Next(0, 55);
                AddFx("note", c.X + 16f, c.Y - 58f);
            }
            else if (pick == "box_paw")
            {
                c.BoxSubTimer = 80 + _rand.Next(0, 50);
                AddFx("paw", c.X - 18f, c.Y - 56f);
            }
            else if (pick == "box_happy" || pick == "box_tilt")
            {
                c.BoxSubTimer = 105 + _rand.Next(0, 70);
                AddFx("heart", c.X + 14f, c.Y - 58f);
            }
            else
            {
                c.BoxSubTimer = 95 + _rand.Next(0, 75);
            }
        }

        private void UpdateLookAtCursor(Cat c, int mouseX, int mouseY)
        {
            if (c == null || c.Leaving || c.Entering) return;
            if (c.State == StHeld || c.State == StFalling || c.State == StSleep || c.State == StReact || c.State == StJumpPrep || c.State == StJump || c.State == StJumpLand || c.State == StSocial || c.State == StFollowChar || c.State == StSeekBox || c.State == StInBox || c.State == StPeek)
            {
                c.LookingAtCursor = false;
                return;
            }

            if (mouseX < -1000 || mouseY < -1000)
            {
                c.LookingAtCursor = false;
                return;
            }

            float dx = mouseX - c.X;
            float dy = mouseY - (c.Y - 30f);
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float radius = c.LookingAtCursor ? 175f : 135f;

            if (dist < radius && Math.Abs(dy) < 140f)
            {
                if (c.State == StNosePerch) ReleasePerchedFly(c);
                if (c.State == StWalk || c.State == StGroom || c.State == StStalk || c.State == StChase || c.State == StWatchJar || c.State == StSeekShelter || c.State == StNosePerch)
                {
                    ClearTargets(c);
                    c.State = StSit;
                    c.Timer = 90 + _rand.Next(0, 60);
                }

                if (c.State == StSit)
                {
                    c.LookingAtCursor = true;
                    if (dx > 22f)
                    {
                        c.Facing = 1;
                        c.Pose = "sit_look_side";
                    }
                    else if (dx < -22f)
                    {
                        c.Facing = -1;
                        c.Pose = "sit_look_side";
                    }
                    else
                    {
                        c.Pose = "idle_1";
                    }
                    if (c.Timer < 45) c.Timer = 45;
                }
            }
            else if (c.LookingAtCursor)
            {
                c.LookingAtCursor = false;
                if (c.State == StSit) c.Pose = "idle_1";
            }
        }

        private void UpdateSeasonalTriggers(Cat c, CatSprites s, float minX, float maxX)
        {
            if (c == null || c.Leaving || c.Entering || c.LookingAtCursor || c.State == StJumpPrep || c.State == StJump || c.State == StJumpLand) return;
            if (c.ActionCooldown > 0) c.ActionCooldown--;
            if (c.FollowCooldown > 0) c.FollowCooldown--;
            if (c.GreetCharCooldown > 0) c.GreetCharCooldown--;
            if (c.BoxCooldown > 0) c.BoxCooldown--;
            if (c.State == StSocial || c.State == StInBox || c.State == StSeekBox) return;

            // Drawn to a placed cardboard box on the same surface!
            if (_box != null && !_box.Falling && !_box.Grabbed && !_box.Removing && _box.Window == c.Window &&
                c.BoxCooldown <= 0 && s.Has("box") && (c.State == StWalk || c.State == StSit))
            {
                float bdist = Math.Abs(_box.X - c.X);
                if (bdist <= 520f && (_rand.Next(0, 100) < 4 || bdist < 42f))
                {
                    ClearTargets(c);
                    c.State = StSeekBox;
                    c.Pose = "walk";
                    c.TargetX = _box.X;
                    c.Facing = _box.X >= c.X ? 1 : -1;
                    c.Timer = Math.Max(220, (int)(bdist / 1.25f) + 90);
                    return;
                }
            }

            // Rain shelter check runs EVEN while sleeping/grooming so moving a bus stop immediately wakes the cat
            if (CurrentEffect == EffectType.Rain && Rain != null)
            {
                IList<BusStop> stops = Rain.BusStops;
                BusStopSprite bsp = BusStopSprite.Get();
                bool underAnyRoof = false;
                BusStop nearestStanding = null;
                float bestD = float.MaxValue;

                if (stops != null && stops.Count > 0 && bsp != null)
                {
                    for (int i = 0; i < stops.Count; i++)
                    {
                        BusStop st = stops[i];
                        if (st.Falling || st.Grabbed || st.Window != c.Window) continue;
                        float leftRoof = st.X + bsp.RoofLeft + 18f;
                        float rightRoof = st.X + bsp.RoofRight - 18f;
                        if (c.X >= leftRoof && c.X <= rightRoof)
                        {
                            underAnyRoof = true;
                        }
                        float d = Math.Abs(st.X - c.X);
                        if (d < bestD) { bestD = d; nearestStanding = st; }
                    }
                }

                if (underAnyRoof)
                {
                    c.WasUnderShelter = true;
                }
                else
                {
                    // Roof was just picked up / moved away from a sleeping cat -> wake up immediately!
                    if (c.WasUnderShelter && c.State == StSleep)
                    {
                        c.WasUnderShelter = false;
                        c.AwakeFrames = 0;
                        c.State = StSit;
                        c.Pose = "react_surprised";
                        c.Timer = 45;
                        c.ActionCooldown = 0;
                    }

                    // Standing bus stop available on this surface -> wake/leave current idle and walk under its roof!
                    if (nearestStanding != null &&
                        (c.State == StWalk || c.State == StSit || c.State == StGroom || c.State == StStretch || c.State == StSleep))
                    {
                        c.WasUnderShelter = false;
                        c.AwakeFrames = 0;
                        float shelterX = Math.Max(minX, Math.Min(maxX, nearestStanding.X + (float)(_rand.NextDouble() * 36.0 - 18.0)));
                        c.State = StSeekShelter;
                        c.TargetX = shelterX;
                        c.Facing = shelterX >= c.X ? 1 : -1;
                        c.Pose = "walk";
                        c.Timer = Math.Max(260, (int)(Math.Abs(shelterX - c.X) / 1.35f) + 90);
                        c.ActionCooldown = 60;
                        return;
                    }
                }
            }
            else
            {
                c.WasUnderShelter = false;
            }

            // Snowplow passing close on taskbar: look at it and step aside if in its path
            if (CurrentEffect == EffectType.Snow && Snowplow != null && Snowplow.IsActive && c.Window == IntPtr.Zero &&
                (c.State == StWalk || c.State == StSit || c.State == StGroom))
            {
                float pdx = Snowplow.X - c.X;
                if (Math.Abs(pdx) < 145f)
                {
                    bool headingTowardCat = (Snowplow.Direction > 0 && pdx < 0f) || (Snowplow.Direction < 0 && pdx > 0f);
                    if (headingTowardCat && Math.Abs(pdx) < 105f)
                    {
                        // Step briskly out of the snowplow's blade path if there is room
                        float safeDir = Snowplow.Direction > 0 ? 1f : -1f;
                        float fleeX = Math.Max(minX, Math.Min(maxX, c.X + safeDir * 115f));
                        if (Math.Abs(fleeX - c.X) > 25f)
                        {
                            c.State = StSeekShelter;
                            c.TargetX = fleeX;
                            c.Facing = fleeX >= c.X ? 1 : -1;
                            c.Pose = "walk";
                            c.Timer = 90;
                            c.ActionCooldown = 140;
                            return;
                        }
                    }
                    else if (c.State == StSit)
                    {
                        c.Facing = pdx >= 0f ? 1 : -1;
                        c.Pose = "sit_look_side";
                    }
                }
            }

            if (c.ActionCooldown > 0) return;
            if (c.State != StWalk && c.State != StSit) return;

            // Character interactions (all 5 seasons): passing greeting & tagging along / sharing umbrella in rain
            if (TryCharacterWorldInteractions(c, s, minX, maxX)) return;

            if (CurrentEffect == EffectType.Fireflies)
            {
                // 1. Firefly hovering down near the cat's nose while sitting
                if (c.State == StSit && FindFirefly != null && _rand.Next(0, 100) < 3)
                {
                    Particle nearFly = FindFirefly(c.X, c.Y - 58f, 110f, 80f);
                    if (nearFly != null)
                    {
                        c.State = StNosePerch;
                        c.TargetFly = nearFly;
                        c.Facing = nearFly.X >= c.X ? 1 : -1;
                        c.Pose = s.Has("sit_tilt") ? "sit_tilt" : "sit_look_side";
                        c.Timer = 150 + _rand.Next(0, 90);
                        FireflyRenderer.Answer(nearFly, 0);
                        return;
                    }
                }

                // 2. Glowing firefly jar on the same ground surface: walk over & watch it
                if (Jars != null && Jars.JarCount > 0 && _rand.Next(0, 100) < 2)
                {
                    FireflyJar bestJar = null;
                    float bestD = 340f;
                    IList<FireflyJar> jars = Jars.Jars;
                    for (int i = 0; i < jars.Count; i++)
                    {
                        FireflyJar j = jars[i];
                        if (j.Falling || j.Grabbed || j.Carried || j.Flies.Count == 0 || j.Window != c.Window) continue;
                        float d = Math.Abs(j.X - c.X);
                        if (d < bestD) { bestD = d; bestJar = j; }
                    }
                    if (bestJar != null)
                    {
                        float side = (c.X <= bestJar.X) ? -44f : 44f;
                        float standX = Math.Max(minX, Math.Min(maxX, bestJar.X + side));
                        c.State = StWatchJar;
                        c.TargetJar = bestJar;
                        c.TargetX = standX;
                        c.Pose = Math.Abs(standX - c.X) > 10f ? "walk" : "sit_look_side";
                        c.Facing = (c.Pose == "walk") ? (standX >= c.X ? 1 : -1) : (bestJar.X >= c.X ? 1 : -1);
                        c.Timer = 260 + _rand.Next(0, 180);
                        return;
                    }
                }

                // 3. Stalk & chase a low-flying firefly!
                if (FindFirefly != null && _rand.Next(0, 100) < 4)
                {
                    Particle fly = FindFirefly(c.X, c.Y - 78f, 240f, 115f);
                    if (fly != null && fly.X >= minX && fly.X <= maxX)
                    {
                        c.State = StStalk;
                        c.TargetFly = fly;
                        c.Facing = fly.X >= c.X ? 1 : -1;
                        c.Pose = "sit_look_side";
                        c.Timer = 46 + _rand.Next(0, 26);
                        return;
                    }
                }
            }
            else if (CurrentEffect == EffectType.Snow && Snowballs != null)
            {
                // Playfully swat a rolling/falling snowball passing close by
                List<Snowball> balls = Snowballs.Snowballs;
                for (int i = 0; i < balls.Count; i++)
                {
                    Snowball b = balls[i];
                    if (b.IsGrabbed || b.IsMelting || b.IsSnowman) continue;
                    float bdx = b.X - c.X;
                    float bdy = b.Y - (c.Y - 24f);
                    float spd = (float)Math.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy);
                    if (Math.Abs(bdx) < 68f && Math.Abs(bdy) < 46f && spd > 1.2f)
                    {
                        c.Facing = bdx >= 0f ? 1 : -1;
                        c.State = StReact;
                        c.Pose = "react_paw";
                        c.Timer = 42;
                        c.ActionCooldown = 190;
                        b.Vx += c.Facing * 2.4f;
                        return;
                    }
                }
            }
            else if ((CurrentEffect == EffectType.Sakura || CurrentEffect == EffectType.AutumnLeaves) && FindFallingPetalOrLeaf != null)
            {
                if (CurrentEffect == EffectType.Sakura && Sakura != null)
                {
                    float fx, fy, fstr;
                    int fdir;
                    if (Sakura.TryGetFanSwirl(out fx, out fy, out fdir, out fstr) &&
                        SakuraManager.FanStrengthAt(fx, fy, fdir, c.X, c.Y - 26f) > 0.2f && c.ActionCooldown <= 0)
                    {
                        AddFx("note", c.X, c.Y - 48f);
                        c.ActionCooldown = 90;
                        if (c.State == StSit) { c.Pose = "react_happy"; c.Timer = 45; }
                        return;
                    }
                    if (c.Window == IntPtr.Zero && c.State == StWalk && c.ActionCooldown <= 0)
                    {
                        IList<HanamiMat> mats = Sakura.Mats;
                        for (int i = 0; i < mats.Count; i++)
                        {
                            HanamiMat m = mats[i];
                            if (Math.Abs(m.X - c.X) < m.Width * 0.45f && _rand.Next(0, 100) < 35)
                            {
                                c.State = StSleep;
                                c.Pose = s.Has("sleep_curl") ? "sleep_curl" : "sleep_side";
                                c.Timer = 280 + _rand.Next(0, 180);
                                c.ActionCooldown = 500;
                                AddFx("heart", c.X, c.Y - 46f);
                                return;
                            }
                        }
                    }
                }
                // Playfully bat a falling sakura petal or autumn leaf right near the cat's nose
                Particle leaf = FindFallingPetalOrLeaf(c.X, c.Y - 46f, 46f, 30f);
                if (leaf != null)
                {
                    c.Facing = leaf.X >= c.X ? 1 : -1;
                    c.State = StReact;
                    c.Pose = "react_paw";
                    c.Timer = 42;
                    c.ActionCooldown = 210 + _rand.Next(0, 160);
                    leaf.Vx = c.Facing * 3.0f;
                    leaf.Vy = -1.4f;
                    return;
                }
            }
        }

        private bool TryCharacterWorldInteractions(Cat c, CatSprites s, float minX, float maxX)
        {
            if (Rain == null) return false;
            IList<RainCharacter> chars = Rain.Characters;
            if (chars == null || chars.Count == 0) return false;

            // 1. Passing greeting: when sitting and a character walks right past, turn and greet with a friendly paw!
            if (c.State == StSit && c.GreetCharCooldown <= 0)
            {
                for (int i = 0; i < chars.Count; i++)
                {
                    RainCharacter ch = chars[i];
                    if (ch.Leaving || ch.Window != c.Window || ch.State != RainCharacter.StateWalk) continue;
                    float dx = ch.X - c.X;
                    if (Math.Abs(dx) < 68f && Math.Abs(dx) > 12f)
                    {
                        c.Facing = dx >= 0f ? 1 : -1;
                        c.Pose = (s.Has("wave_paw") && _rand.Next(0, 100) < 60) ? "wave_paw" : "sit_look_side";
                        c.Timer = Math.Max(c.Timer, 72);
                        c.GreetCharCooldown = 280 + _rand.Next(0, 160);
                        AddFx(_rand.Next(0, 2) == 0 ? "note" : "paw", c.X + c.Facing * 12f, c.Y - 56f);
                        return true;
                    }
                }
            }

            // 2. Tagging along behind a walking character (especially eager in Rain to shelter under their umbrella!)
            if (c.FollowCooldown <= 0)
            {
                bool eagerRain = (CurrentEffect == EffectType.Rain && !c.WasUnderShelter);
                int chance = eagerRain ? 8 : 2;
                if (_rand.Next(0, 100) < chance)
                {
                    RainCharacter best = null;
                    float bestD = eagerRain ? 260f : 200f;
                    for (int i = 0; i < chars.Count; i++)
                    {
                        RainCharacter ch = chars[i];
                        if (ch.Leaving || ch.Window != c.Window || ch.InCatAction) continue;
                        if (ch.State != RainCharacter.StateWalk && ch.State != RainCharacter.StatePairStand) continue;
                        if (ch.X < minX || ch.X > maxX) continue;
                        float d = Math.Abs(ch.X - c.X);
                        if (d >= 36f && d < bestD) { bestD = d; best = ch; }
                    }
                    if (best != null)
                    {
                        c.State = StFollowChar;
                        c.FollowChar = best;
                        c.Pose = "walk";
                        c.Facing = best.X >= c.X ? 1 : -1;
                        c.Timer = eagerRain ? (420 + _rand.Next(0, 240)) : (320 + _rand.Next(0, 200));
                        c.FollowCooldown = 540 + _rand.Next(0, 320);
                        c.ActionCooldown = 140;
                        AddFx(eagerRain ? "heart" : "note", c.X, c.Y - 56f);
                        return true;
                    }
                }
            }
            return false;
        }

        private void UpdateBox(WindowManager winMgr, int screenW)
        {
            CatBox b = _box;
            if (b == null) return;
            if (b.LandSquash > 0.005f) b.LandSquash *= 0.80f;
            else b.LandSquash = 0f;

            if (b.Removing)
            {
                b.Alpha -= 0.035f;
                if (b.Alpha <= 0f) DestroyBoxImmediate();
                return;
            }
            if (b.Alpha < 1f) b.Alpha = Math.Min(1f, b.Alpha + 0.05f);
            if (b.Grabbed) return;

            if (b.Falling)
            {
                b.PrevY = b.Y;
                b.Vy = Math.Min(16f, b.Vy + 0.8f);
                b.Y += b.Vy;
                IntPtr hit;
                int top;
                float offX;
                bool landed = false;
                if (winMgr != null && winMgr.CheckLedgeCollision(b.X, b.Y, b.PrevY, out hit, out top, out offX) && b.PrevY <= top)
                {
                    b.Window = hit; b.WinOffsetX = offX; b.Y = top; landed = true;
                }
                else if (b.Y >= _floorY)
                {
                    b.Y = _floorY; b.Window = IntPtr.Zero; landed = true;
                }
                if (landed)
                {
                    b.Vy = 0f;
                    b.Falling = false;
                    b.LandSquash = 0.85f;
                }
                return;
            }

            if (b.Window != IntPtr.Zero)
            {
                Rectangle wb;
                bool moved;
                if (winMgr != null && winMgr.TryGetWindowCurrentBounds(b.Window, out wb, out moved))
                {
                    b.X = wb.Left + b.WinOffsetX;
                    b.Y = wb.Top;
                }
                else
                {
                    if (_cat != null && _cat.State == StInBox) PopCatOutOfBox(false);
                    b.Window = IntPtr.Zero;
                    b.Falling = true;
                    b.PrevY = b.Y;
                    b.Vy = 0f;
                }
            }
            else
            {
                b.Y = _floorY;
                b.X = Math.Max(52f, Math.Min(Math.Max(52, screenW - 52), b.X));
            }
        }

        public void Update(WindowManager winMgr, int screenW, int screenH, int floorY, int mouseX = -9999, int mouseY = -9999)
        {
            _screenW = screenW; _screenH = screenH; _floorY = floorY;
            _tick += 1f;
            UpdateFx();
            UpdateBox(winMgr, screenW);
            Cat c = _cat;
            if (c == null) return;
            CatSprites s = Sprites;
            if (s == null) return;

            if (c.Leaving)
            {
                c.Alpha -= 0.02f;
                if (c.Alpha <= 0f) { RemoveCat(); return; }
            }
            c.AwakeFrames++;

            if (c.State == StHeld)
            {
                // Swing a little while carried
                c.SwayV += -c.Sway * 0.08f;
                c.SwayV *= 0.9f;
                c.Sway = Math.Max(-18f, Math.Min(18f, c.Sway + c.SwayV));
                return;
            }
            c.Sway *= 0.85f;
            if (c.LandSquash > 0.005f) c.LandSquash *= 0.80f;
            else c.LandSquash = 0f;

            if (c.State == StJump)
            {
                c.PrevY = c.Y;
                c.Vy = Math.Min(15f, c.Vy + 0.55f);
                c.X = Math.Max(28f, Math.Min(screenW - 28f, c.X + c.Vx));
                c.Y += c.Vy;

                // Switch jump_2 (launch) -> jump_3 (mid-air glide) smoothly as the cat rises toward apex
                if (c.Pose == "jump_2" && c.Vy >= -3.2f && s.Has("jump_3"))
                {
                    c.Pose = "jump_3";
                }

                // Mid-air firefly swat (keep jump_2 / jump_3 leaping pose in the air!)
                if (c.TargetFly != null && !c.TargetFly.IsFadingOut)
                {
                    if (Math.Abs(c.TargetFly.X - c.X) < 52f && Math.Abs(c.TargetFly.Y - (c.Y - 30f)) < 58f)
                    {
                        FireflyRenderer.Startle(c.TargetFly, c.X, c.Y - 26f);
                        c.TargetFly.Heading = (float)(-Math.PI * 0.5 + (_rand.NextDouble() - 0.5) * 0.9);
                        c.TargetFly.Boost = 4.2f;
                        c.TargetFly = null;
                    }
                }

                // Only land while descending
                if (c.Vy > 0f)
                {
                    IntPtr hit;
                    int top;
                    float offX;
                    bool landed = false;
                    if (winMgr != null && winMgr.CheckLedgeCollision(c.X, c.Y, c.PrevY, out hit, out top, out offX) &&
                        c.PrevY <= top && hit != c.JumpIgnoreWin)
                    {
                        c.Window = hit; c.WinOffsetX = offX; c.Y = top; landed = true;
                    }
                    else if (c.Y >= _floorY)
                    {
                        c.Y = _floorY; c.Window = IntPtr.Zero; landed = true;
                    }

                    if (landed)
                    {
                        c.Vx = 0f;
                        c.Vy = 0f;
                        c.JumpIgnoreWin = IntPtr.Zero;
                        c.LandSquash = 1.0f;
                        ClearTargets(c);
                        if (s.Has("jump_4"))
                        {
                            c.State = StJumpLand;
                            c.Pose = "jump_4";
                            c.Timer = 16;
                        }
                        else if (_rand.Next(0, 100) < 35) StartGroom(c);
                        else { c.State = StSit; c.Pose = "idle_1"; c.Timer = 110 + _rand.Next(0, 120); }
                    }
                }
                return;
            }

            if (c.State == StFalling)
            {
                c.PrevY = c.Y;
                c.Vy = Math.Min(16f, c.Vy + 0.8f);
                c.Y += c.Vy;
                IntPtr hit;
                int top;
                float offX;
                bool landed = false;
                if (winMgr != null && winMgr.CheckLedgeCollision(c.X, c.Y, c.PrevY, out hit, out top, out offX) && c.PrevY <= top)
                {
                    c.Window = hit; c.WinOffsetX = offX; c.Y = top; landed = true;
                }
                else if (c.Y >= _floorY) { c.Y = _floorY; c.Window = IntPtr.Zero; landed = true; }
                if (landed)
                {
                    c.Vy = 0f;
                    c.LandSquash = 1.0f;
                    c.State = StSit; c.Pose = "sit_front"; c.Timer = 120 + _rand.Next(0, 90);
                    if (!c.Leaving) AddFx("question", c.X + 16f, c.Y - 66f);
                }
                return;
            }

            // Ground: the taskbar, or the top of the window it is on
            float minX = 40f, maxX = screenW - 40f;
            if (c.Window != IntPtr.Zero)
            {
                Rectangle wb;
                bool moved;
                if (winMgr != null && winMgr.TryGetWindowCurrentBounds(c.Window, out wb, out moved))
                {
                    c.X = wb.Left + c.WinOffsetX;
                    c.Y = wb.Top;
                    minX = wb.Left + 30f;
                    maxX = wb.Right - 30f;
                }
                else
                {
                    ClearTargets(c);
                    c.Window = IntPtr.Zero;                  // window closed or minimised: falls
                    c.State = StFalling; c.PrevY = c.Y; c.Vy = 0f;
                    return;
                }
            }
            else c.Y = _floorY;

            UpdateLookAtCursor(c, mouseX, mouseY);
            UpdateSeasonalTriggers(c, s, minX, maxX);

            c.Timer--;
            switch (c.State)
            {
                case StWalk:
                {
                    float speed = c.Leaving ? 1.6f : 0.85f;
                    AdvanceWalk(c, s, speed);
                    if (c.Leaving) return;
                    if (c.Entering)
                    {
                        if (c.X > 60f && c.X < screenW - 60f) c.Entering = false;
                        return;
                    }
                    if ((c.X < minX && c.Facing < 0) || (c.X > maxX && c.Facing > 0)) c.Facing = -c.Facing;
                    if (c.Timer <= 0) ChooseNext(c, winMgr, minX, maxX);
                    break;
                }
                case StSit:
                    // Blink now and then
                    if (c.Pose == "idle_1" || c.Pose == "idle_blink")
                    {
                        if (--c.BlinkTimer <= 0)
                        {
                            if (c.Pose == "idle_1") { c.Pose = "idle_blink"; c.BlinkTimer = 9; }
                            else { c.Pose = "idle_1"; c.BlinkTimer = 120 + _rand.Next(0, 180); }
                        }
                    }
                    if (c.Timer <= 0) ChooseNext(c, winMgr, minX, maxX);
                    break;
                case StGroom:
                    c.GroomTick++;
                    if (s.Has("groom_1") && s.Has("groom_2") && s.Has("groom_3") && s.Has("groom_4"))
                    {
                        const int StepTicks = 14;
                        int step = (c.GroomTick / StepTicks) % GroomSeq.Length;
                        c.Pose = GroomSeq[step];
                        if (c.GroomTick % (StepTicks * GroomSeq.Length) == 0 && _rand.Next(0, 100) < 55)
                        {
                            c.Facing = -c.Facing; // switch to washing the other paw & cheek
                        }
                    }
                    else
                    {
                        int phase = c.GroomTick % 96;
                        if (phase < 72) c.Pose = "groom";
                        else if (phase == 72) c.Pose = s.Has("sit_tilt") ? "sit_tilt" : "idle_1";
                        else if (phase == 95 && _rand.Next(0, 100) < 55) c.Facing = -c.Facing;
                    }
                    if (c.Timer <= 0) { c.State = StSit; c.Pose = "idle_1"; c.Timer = 120 + _rand.Next(0, 120); }
                    break;
                case StJumpPrep:
                    if (c.Timer <= 0)
                    {
                        c.State = StJump;
                        c.Window = IntPtr.Zero;
                        c.Vx = c.JumpLaunchVx;
                        c.Vy = c.JumpLaunchVy;
                        c.PrevY = c.Y;
                        c.Pose = (s.Has("jump_2") && c.JumpAirPose == "jump_3") ? "jump_2" : c.JumpAirPose;
                        c.Timer = 90;
                    }
                    break;
                case StJumpLand:
                    if (c.Timer <= 0)
                    {
                        if (_rand.Next(0, 100) < 35) StartGroom(c);
                        else { c.State = StSit; c.Pose = "idle_1"; c.Timer = 110 + _rand.Next(0, 120); }
                    }
                    break;
                case StStretch:
                    if (c.Timer <= 0) StartWalk(c, false);
                    break;
                case StSleep:
                    if (--c.FxTimer <= 0)
                    {
                        CharacterFrame f = CurrentFrame;
                        float headX = c.X - c.Facing * (f != null ? f.Image.Width * 0.3f : 20f);   // the head is at the front
                        AddFx("zzz", headX, c.Y - (f != null ? f.OffsetY : 40f) - 4f);
                        c.FxTimer = 150;
                    }
                    if (c.Timer <= 0)
                    {
                        c.SocialChar = null;
                        c.AwakeFrames = 0;
                        c.State = StStretch; c.Pose = "stretch"; c.Timer = 110;   // wakes up with a stretch
                    }
                    break;
                case StReact:
                    if (c.Timer <= 0) { c.State = StSit; c.Pose = "idle_1"; c.Timer = 150 + _rand.Next(0, 120); }
                    break;
                case StStalk:
                {
                    Particle fly = c.TargetFly;
                    if (CurrentEffect != EffectType.Fireflies || fly == null || fly.IsFadingOut || fly.Y < c.Y - 220f)
                    {
                        ClearTargets(c);
                        c.State = StSit; c.Pose = "idle_1"; c.Timer = 90; c.ActionCooldown = 140;
                        break;
                    }
                    if (Math.Abs(fly.X - c.X) > 6f) c.Facing = fly.X >= c.X ? 1 : -1;
                    if (c.Timer <= 28) c.Pose = s.Has("jump_1") ? "jump_1" : (s.Has("pounce") ? "pounce" : c.Pose);
                    if (c.Timer <= 0)
                    {
                        c.State = StChase;
                        c.Pose = "walk";
                        c.WalkPhase = c.Frame;
                        c.Timer = 180;
                    }
                    break;
                }
                case StChase:
                {
                    Particle fly = c.TargetFly;
                    if (CurrentEffect != EffectType.Fireflies || fly == null || fly.IsFadingOut || fly.Y < c.Y - 195f || c.Timer <= 0)
                    {
                        ClearTargets(c);
                        c.State = StSit; c.Pose = "idle_1"; c.Timer = 100; c.ActionCooldown = 220;
                        break;
                    }
                    float fdx = fly.X - c.X;
                    if (Math.Abs(fdx) > 14f) c.Facing = fdx >= 0f ? 1 : -1;

                    float walkEnterDist = (c.Pose == "walk") ? 22f : 32f;
                    if (Math.Abs(fdx) > walkEnterDist)
                    {
                        float nextX = c.X + c.Facing * 1.45f;
                        if (nextX >= minX && nextX <= maxX)
                        {
                            c.Pose = "walk";
                            AdvanceWalk(c, s, 1.45f);
                        }
                        else
                        {
                            // Reached edge of taskbar/window while chasing -> give up gently
                            ClearTargets(c);
                            c.State = StSit; c.Pose = "sit_look_side"; c.Timer = 90; c.ActionCooldown = 200;
                            break;
                        }
                    }
                    else
                    {
                        // Already directly below the firefly -> hold steady crouch waiting to leap
                        c.Pose = s.Has("jump_1") ? "jump_1" : "sit_look_side";
                    }
                    if (Math.Abs(fly.X - c.X) < 76f && fly.Y < c.Y - 36f && fly.Y >= c.Y - 155f)
                    {
                        // Leap up using the full jump_1 -> jump_2 -> jump_3 -> jump_4 animation!
                        float targetHeight = Math.Max(46f, (c.Y - fly.Y) - 10f);
                        float vy = -(float)Math.Sqrt(2f * 0.55f * targetHeight);
                        float tApex = Math.Max(8f, -vy / 0.55f);
                        float vx = Math.Max(-3.4f, Math.Min(3.4f, (fly.X - c.X) / tApex));
                        c.ActionCooldown = 260 + _rand.Next(0, 220);
                        StartJump(c, vx, vy, null, 8, IntPtr.Zero);
                    }
                    else if (Math.Abs(fly.X - c.X) < 36f && fly.Y >= c.Y - 125f)
                    {
                        // Swat upward! The firefly flashes brightly and darts upward away
                        FireflyRenderer.Startle(fly, c.X, c.Y - 30f);
                        fly.Heading = (float)(-Math.PI * 0.5 + (_rand.NextDouble() - 0.5) * 0.9);
                        fly.Boost = 4.2f;
                        ClearTargets(c);
                        c.State = StReact;
                        c.Pose = "react_paw";
                        c.Timer = 52;
                        c.ActionCooldown = 260 + _rand.Next(0, 220);
                    }
                    break;
                }
                case StNosePerch:
                {
                    Particle fly = c.TargetFly;
                    if (CurrentEffect != EffectType.Fireflies || fly == null || fly.IsFadingOut || c.Timer <= 0)
                    {
                        ReleasePerchedFly(c);
                        c.State = StSit; c.Pose = "idle_1"; c.Timer = 120; c.ActionCooldown = 340 + _rand.Next(0, 200);
                        break;
                    }
                    float noseX = c.X + c.Facing * 10f;
                    float noseY = c.Y - 38f + (float)Math.Sin(_tick * 0.14f) * 2.5f;
                    fly.X += (noseX - fly.X) * 0.10f;
                    fly.Y += (noseY - fly.Y) * 0.10f;
                    fly.Boost = 0f;
                    if (fly.Glow < 0.25f && c.Timer % 28 == 0) FireflyRenderer.Answer(fly, 0);
                    break;
                }
                case StWatchJar:
                {
                    FireflyJar jar = c.TargetJar;
                    if (CurrentEffect != EffectType.Fireflies || jar == null || jar.Falling || jar.Grabbed || jar.Carried || jar.Window != c.Window || jar.Flies.Count == 0 || c.Timer <= 0)
                    {
                        ClearTargets(c);
                        c.State = StSit; c.Pose = "idle_1"; c.Timer = 100; c.ActionCooldown = 360 + _rand.Next(0, 180);
                        break;
                    }
                    float jdx = c.TargetX - c.X;
                    if (c.Pose == "walk")
                    {
                        if (Math.Abs(jdx) > 6f)
                        {
                            c.Facing = jdx >= 0f ? 1 : -1;
                            AdvanceWalk(c, s, 0.9f);
                        }
                        else
                        {
                            c.Facing = jar.X >= c.X ? 1 : -1;
                            c.Pose = "sit_look_side";
                        }
                    }
                    else
                    {
                        c.Facing = jar.X >= c.X ? 1 : -1;
                    }
                    break;
                }
                case StSeekShelter:
                {
                    // If raining and the user moved the bus stop while the cat is walking to it, smoothly retarget!
                    if (CurrentEffect == EffectType.Rain && Rain != null)
                    {
                        IList<BusStop> stops = Rain.BusStops;
                        if (stops != null && stops.Count > 0)
                        {
                            BusStop nearest = null;
                            float bestD = float.MaxValue;
                            for (int i = 0; i < stops.Count; i++)
                            {
                                BusStop st = stops[i];
                                if (st.Falling || st.Grabbed || st.Window != c.Window) continue;
                                float d = Math.Abs(st.X - c.X);
                                if (d < bestD) { bestD = d; nearest = st; }
                            }
                            if (nearest != null && Math.Abs(nearest.X - c.TargetX) > 40f)
                            {
                                c.TargetX = Math.Max(minX, Math.Min(maxX, nearest.X));
                                c.Timer = Math.Max(c.Timer, (int)(Math.Abs(c.TargetX - c.X) / 1.35f) + 90);
                            }
                        }
                    }
                    float sdx = c.TargetX - c.X;
                    if (Math.Abs(sdx) <= 6f || c.Timer <= 0)
                    {
                        c.State = StSit;
                        c.Pose = (CurrentEffect == EffectType.Rain) ? "sit_front" : "sit_look_side";
                        c.Timer = 240 + _rand.Next(0, 180);
                        break;
                    }
                    c.Facing = sdx >= 0f ? 1 : -1;
                    float seekSpeed = (CurrentEffect == EffectType.Rain) ? 1.35f : 1.25f;
                    float nx = c.X + c.Facing * seekSpeed;
                    if (nx >= minX && nx <= maxX) AdvanceWalk(c, s, seekSpeed);
                    else { c.State = StSit; c.Pose = "idle_1"; c.Timer = 150; }
                    break;
                }
                case StSocial:
                {
                    RainCharacter ch = c.SocialChar;
                    if (ch == null || ch.Leaving || ch.Window != c.Window || !ch.InCatAction || c.Timer <= 0)
                    {
                        c.SocialChar = null;
                        c.State = StSit;
                        c.Pose = "idle_1";
                        c.Timer = 110;
                        c.ActionCooldown = 200;
                        break;
                    }
                    c.SocialTick++;
                    if (c.SocialMode == 0)
                    {
                        // Being petted affectionately: stay seated upright so the character's hand rests cleanly on the cat's head!
                        if (Math.Abs(ch.X - c.X) > 6f) c.Facing = ch.X >= c.X ? 1 : -1;
                        if (c.SocialTick < 12 && ch.CatPetFrameIndex == 0)
                            c.Pose = s.Has("sit_front") ? "sit_front" : "idle_1";
                        else
                            c.Pose = "react_happy";
                        if (c.SocialTick % 62 == 20)
                            AddFx(c.SocialTick % 124 == 20 ? "heart" : "note", c.X + (float)(_rand.NextDouble() - 0.5) * 12f, c.Y - 58f);
                    }
                    else if (c.SocialMode == 1)
                    {
                        // Approaching and eating from the fish treat bowl
                        float desiredX = Math.Max(minX, Math.Min(maxX, c.SocialTargetX + (c.X >= c.SocialTargetX ? 28f : -28f)));
                        float dxBowl = desiredX - c.X;
                        if (c.Pose == "walk")
                        {
                            if (Math.Abs(dxBowl) > 5f)
                            {
                                c.Facing = dxBowl >= 0f ? 1 : -1;
                                float nx = c.X + c.Facing * 1.15f;
                                if (nx >= minX && nx <= maxX) AdvanceWalk(c, s, 1.15f);
                                else c.Pose = s.Has("groom_1") ? "groom_1" : "react_happy";
                            }
                            else
                            {
                                c.Facing = c.SocialTargetX >= c.X ? 1 : -1;
                                c.Pose = s.Has("groom_1") ? "groom_1" : "react_happy";
                            }
                        }
                        else
                        {
                            c.Facing = c.SocialTargetX >= c.X ? 1 : -1;
                            int cycle = (c.SocialTick / 26) % 4;
                            if (cycle == 0 || cycle == 2) c.Pose = s.Has("groom_2") ? "groom_2" : "react_happy";
                            else if (cycle == 1) c.Pose = s.Has("groom_1") ? "groom_1" : "sit_tilt";
                            else c.Pose = "react_happy";
                            if (c.SocialTick % 64 == 24)
                                AddFx(c.SocialTick % 128 == 24 ? "heart" : "note", c.X + c.Facing * 8f, c.Y - 54f);
                        }
                    }
                    else
                    {
                        // Playing with the nekojarashi cat teaser wand: synced directly to character's 4-frame wand motion!
                        float dxLook = ch.X - c.X;
                        if (Math.Abs(dxLook) > 4f) c.Facing = dxLook >= 0f ? 1 : -1;
                        int pf = ch.CatPlayFrameIndex;
                        string prevPose = c.Pose;
                        if (pf == 0) c.Pose = s.Has("pounce") ? "pounce" : "sit_tilt";
                        else if (pf == 1) c.Pose = "react_paw";
                        else if (pf == 2) c.Pose = s.Has("jump_2") ? "jump_2" : "react_paw";
                        else c.Pose = s.Has("wave_paw") ? "wave_paw" : "react_paw";

                        if (pf == 2 && prevPose != c.Pose)
                        {
                            AddFx(_rand.Next(0, 2) == 0 ? "paw" : "note", c.X + c.Facing * 14f, c.Y - 72f);
                        }
                        else if (pf == 1 && prevPose == "jump_2")
                        {
                            c.LandSquash = 0.60f;
                        }
                        else if (pf == 3 && prevPose != c.Pose)
                        {
                            AddFx("paw", c.X + c.Facing * 14f, c.Y - 56f);
                        }
                    }
                    break;
                }
                case StFollowChar:
                {
                    RainCharacter ch = c.FollowChar;
                    if (ch == null || ch.Leaving || ch.Window != c.Window || ch.InCatAction ||
                        ch.State == RainCharacter.StateHeld || ch.State == RainCharacter.StateFalling || c.Timer <= 0)
                    {
                        c.FollowChar = null;
                        c.State = StSit;
                        c.Pose = "idle_1";
                        c.Timer = 110 + _rand.Next(0, 80);
                        break;
                    }
                    bool underUmbrella = (CurrentEffect == EffectType.Rain && !ch.NightMode);
                    float desiredX = underUmbrella
                        ? (ch.X + ch.Facing * 16f)
                        : (ch.X - ch.Facing * 44f);
                    desiredX = Math.Max(minX, Math.Min(maxX, desiredX));
                    float fdx = desiredX - c.X;
                    if (Math.Abs(fdx) > 10f)
                    {
                        c.Pose = "walk";
                        c.Facing = fdx >= 0f ? 1 : -1;
                        float spd = Math.Min(1.38f, Math.Max(0.85f, Math.Abs(fdx) * 0.045f));
                        float nx = c.X + c.Facing * spd;
                        if (nx >= minX && nx <= maxX) AdvanceWalk(c, s, spd);
                    }
                    else
                    {
                        c.Facing = ch.X >= c.X ? 1 : -1;
                        if (Math.Abs(ch.X - c.X) < 10f) c.Facing = ch.Facing;
                        c.Pose = underUmbrella ? "sit_front" : (s.Has("sit_look_side") ? "sit_look_side" : "idle_1");
                        if (underUmbrella && c.Timer % 110 == 40) AddFx("heart", c.X, c.Y - 54f);
                    }
                    break;
                }
                case StSeekBox:
                {
                    if (_box == null || _box.Falling || _box.Grabbed || _box.Removing || _box.Window != c.Window || c.Timer <= 0)
                    {
                        c.State = StSit;
                        c.Pose = "idle_1";
                        c.Timer = 100;
                        break;
                    }
                    float bdx = _box.X - c.X;
                    float stopDist = s.Has("box_sniff") ? 46f : 16f;
                    if (Math.Abs(bdx) <= stopDist)
                    {
                        c.Facing = bdx >= 0f ? 1 : -1;
                        c.X = _box.X;
                        c.Y = _box.Y;
                        c.WinOffsetX = _box.WinOffsetX;
                        c.State = StInBox;
                        c.Timer = 60 * (15 + _rand.Next(0, 12));
                        c.BoxNapTimer = 140 + _rand.Next(0, 120);
                        if (s.Has("box_sniff"))
                        {
                            c.BoxPhase = 0;
                            c.Pose = "box_sniff";
                            c.BoxSubTimer = 46;
                            AddFx("question", _box.X - c.Facing * 28f, c.Y - 62f);
                        }
                        else if (s.Has("box_climb"))
                        {
                            c.BoxPhase = 1;
                            c.Pose = "box_climb";
                            c.BoxSubTimer = 30;
                            c.LandSquash = 0.55f;
                        }
                        else
                        {
                            c.BoxPhase = 2;
                            c.Pose = s.Has("box_sit") ? "box_sit" : "box";
                            c.BoxSubTimer = 100;
                            c.LandSquash = 0.72f;
                            AddFx("heart", c.X, c.Y - 54f);
                        }
                        break;
                    }
                    c.Facing = bdx >= 0f ? 1 : -1;
                    float nx = c.X + c.Facing * 1.25f;
                    if (nx >= minX && nx <= maxX) AdvanceWalk(c, s, 1.25f);
                    else { c.State = StSit; c.Pose = "idle_1"; c.Timer = 120; }
                    break;
                }
                case StInBox:
                {
                    if (_box == null || _box.Grabbed || _box.Falling || _box.Removing)
                    {
                        PopCatOutOfBox(false);
                        break;
                    }
                    c.X = _box.X;
                    c.Y = _box.Y;
                    c.Window = _box.Window;
                    c.WinOffsetX = _box.WinOffsetX;

                    c.BoxSubTimer--;
                    if (c.BoxPhase == 0)
                    {
                        // Sniffing / inspecting the cardboard box before climbing in
                        c.Pose = s.Has("box_sniff") ? "box_sniff" : "box";
                        if (c.BoxSubTimer <= 0)
                        {
                            if (s.Has("box_climb"))
                            {
                                c.BoxPhase = 1;
                                c.Pose = "box_climb";
                                c.BoxSubTimer = 30;
                                c.LandSquash = 0.55f;
                                _box.LandSquash = 0.65f;
                            }
                            else
                            {
                                c.BoxPhase = 2;
                                c.Pose = s.Has("box_sit") ? "box_sit" : "box";
                                c.BoxSubTimer = 100 + _rand.Next(0, 60);
                                c.LandSquash = 0.70f;
                                AddFx("heart", c.X, c.Y - 56f);
                            }
                        }
                    }
                    else if (c.BoxPhase == 1)
                    {
                        // Climbing over the rim (fluffy butt & dangling back leg!)
                        c.Pose = "box_climb";
                        if (c.BoxSubTimer <= 0)
                        {
                            c.BoxPhase = 2;
                            c.Pose = s.Has("box_sit") ? "box_sit" : "box";
                            c.BoxSubTimer = 95 + _rand.Next(0, 75);
                            c.LandSquash = 0.68f;
                            _box.LandSquash = 0.55f;
                            AddFx("heart", c.X + 14f, c.Y - 58f);
                        }
                    }
                    else
                    {
                        // Cozy inside the box: respond to nearby cursor with playful paw swat, or cycle expressions!
                        if (mouseX > -1000 && mouseY > -1000 && c.Pose != "box_sleep" && c.Pose != "box_paw" && s.Has("box_paw"))
                        {
                            float mdx = mouseX - c.X, mdy = mouseY - (c.Y - 36f);
                            if (mdx * mdx + mdy * mdy < 115f * 115f)
                            {
                                c.Pose = "box_paw";
                                c.BoxSubTimer = 65;
                                AddFx("paw", c.X - 18f, c.Y - 58f);
                            }
                        }

                        if (c.Pose == "box_sleep")
                        {
                            if (--c.BoxNapTimer <= 0)
                            {
                                AddFx("zzz", c.X + 20f, c.Y - 50f);
                                c.BoxNapTimer = 115;
                            }
                        }

                        if (c.BoxSubTimer <= 0)
                        {
                            PickNextBoxPose(c, s);
                        }
                    }

                    if (c.Timer <= 0 && c.BoxPhase == 2)
                    {
                        bool wasAuto = _box.Auto;
                        int hopDir = c.X < screenW * 0.5f ? 1 : -1;
                        c.BoxCooldown = 620 + _rand.Next(0, 320);
                        StartJump(c, hopDir * 2.3f, -7.2f, null, 0, IntPtr.Zero);
                        if (wasAuto && _box != null) _box.Removing = true;
                    }
                    break;
                }
                case StPeek:
                {
                    c.Pose = "peek";
                    if (c.Timer <= 0) ChooseNext(c, winMgr, minX, maxX);
                    break;
                }
            }
        }

        private void UpdateFx()
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                CatFx f = _fx[i];
                f.Phase += 1f;
                if (f.Phase < 0f) continue;                  // waiting to start
                f.Life -= 1f;
                if (f.Life <= 0f) { _fx.RemoveAt(i); continue; }
                if (f.Flutter)
                {
                    f.X += (float)Math.Sin(f.Phase * 0.09f) * 0.9f;
                    f.Y += (float)Math.Cos(f.Phase * 0.13f) * 0.5f - 0.12f;
                }
                else
                {
                    f.X += f.Vx + (float)Math.Sin(f.Phase * 0.08f) * 0.15f;
                    f.Y += f.Vy;
                }
            }
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        public void Draw(Graphics g)
        {
            CatSprites s = Sprites;
            Cat c = _cat;

            // 1. Draw empty cardboard box when placed and the cat is NOT currently inside it (StInBox draws box.png directly!)
            if (_box != null && s != null && _box.Alpha > 0.01f && !(c != null && c.State == StInBox))
            {
                CharacterFrame bf = s.Pose("box_empty", 1) ?? s.Pose("box", 1);
                if (bf != null)
                {
                    GraphicsState bst = g.Save();
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float ba = Math.Max(0f, Math.Min(1f, _box.Alpha));
                    if (!_box.Grabbed && !_box.Falling)
                    {
                        float sw = bf.Image.Width * 0.78f;
                        int shA = (int)(65f * ba);
                        if (shA > 4)
                        {
                            using (SolidBrush sb = new SolidBrush(Color.FromArgb(shA, 8, 10, 18)))
                            {
                                g.FillEllipse(sb, _box.X - sw / 2f, _box.Y - 3f, sw, 6f);
                            }
                        }
                    }
                    float bsx = 1f + 0.09f * _box.LandSquash;
                    float bsy = 1f - 0.08f * _box.LandSquash;
                    g.TranslateTransform(_box.X, _box.Y);
                    g.ScaleTransform(bsx, bsy);
                    RectangleF bdest = new RectangleF(-bf.OffsetX, -bf.OffsetY, bf.Image.Width, bf.Image.Height);
                    if (ba >= 0.99f) g.DrawImage(bf.Image, bdest);
                    else
                    {
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ColorMatrix cm = new ColorMatrix();
                            cm.Matrix33 = ba;
                            ia.SetColorMatrix(cm);
                            PointF[] pts = { new PointF(bdest.Left, bdest.Top), new PointF(bdest.Right, bdest.Top), new PointF(bdest.Left, bdest.Bottom) };
                            g.DrawImage(bf.Image, pts, new RectangleF(0f, 0f, bf.Image.Width, bf.Image.Height), GraphicsUnit.Pixel, ia);
                        }
                    }
                    g.Restore(bst);
                }
            }

            CharacterFrame f = CurrentFrame;
            if (c != null && f != null && c.Alpha > 0.01f)
            {
                GraphicsState st = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                float a = Math.Max(0f, Math.Min(1f, c.Alpha));

                // Playful mid-air hop height when leaping for the raised nekojarashi feather (frame 2 / play 3)
                float playAirH = 0f;
                if (c.State == StSocial && c.SocialMode == 2 && c.SocialChar != null && !c.SocialChar.CatHeading && c.SocialChar.CatPlayFrameIndex == 2)
                {
                    float hopT = c.SocialChar.CatPlayFrameProgress;
                    playAirH = (float)Math.Sin(hopT * Math.PI) * 26f;
                }

                // Soft shadow on the ground (shrinks & fades dynamically while jumping or leaping for nekojarashi!)
                if (c.State != StHeld && c.State != StFalling)
                {
                    float shadowX = (c.State == StInBox && c.Pose == "box_sniff") ? (c.X - c.Facing * 38.5f) : c.X;
                    float shadowY = (c.State == StJump) ? c.JumpGroundY : c.Y;
                    float airH = (c.State == StJump) ? Math.Max(0f, c.JumpGroundY - c.Y) : playAirH;
                    float heightFactor = Math.Max(0.28f, 1f - airH / 180f);
                    float sw = f.Image.Width * 0.72f * heightFactor;
                    int shadowA = (int)(70f * a * heightFactor);
                    if (shadowA > 4)
                    {
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(shadowA, 8, 10, 18)))
                        {
                            g.FillEllipse(sb, shadowX - sw / 2f, shadowY - 3f, sw, 6f * heightFactor);
                        }
                    }
                }

                float sx = 1f, sy = 1f;
                float bodyTilt = 0f;
                if (c.State == StSleep)
                {
                    sy = 1f + (float)Math.Sin(_tick * 0.05f) * 0.025f;        // breathing
                    if (c.SocialChar != null && c.SocialChar.State == RainCharacter.StateCatPet && !c.SocialChar.CatHeading && c.SocialChar.CatPhase == 0)
                    {
                        int pf = c.SocialChar.CatPetFrameIndex;
                        float pSleep = pf == 2 ? 1f : ((pf == 1 || pf == 3) ? 0.5f : 0f);
                        sy -= pSleep * 0.018f;
                        sx += pSleep * 0.012f;
                    }
                }
                else if (c.State == StSocial && c.SocialMode == 0 && c.SocialChar != null && !c.SocialChar.CatHeading && c.SocialChar.CatPhase == 0)
                {
                    // Gentle, natural head-pat cushion synced to the 4-frame hand animation (no exaggerated wobble)
                    int pf = c.SocialChar.CatPetFrameIndex;
                    float petPress = pf == 2 ? 1f : ((pf == 1 || pf == 3) ? 0.45f : 0f);
                    sy = 1f - petPress * 0.032f;
                    sx = 1f + petPress * 0.022f;
                }
                else if (c.State == StInBox)
                {
                    if (c.Pose == "box_climb" || c.Pose == "box_dive")
                    {
                        // Playful fluffy butt & tail wiggle while climbing in or diving head-first!
                        float wig = (float)Math.Sin(_tick * 0.34f);
                        sx = 1f + wig * 0.025f;
                        sy = 1f - wig * 0.020f;
                        bodyTilt = wig * 2.2f;
                    }
                    else if (c.Pose == "box_sleep")
                    {
                        sy = 1f + (float)Math.Sin(_tick * 0.05f) * 0.022f;
                    }
                    else
                    {
                        sy = 1f + (float)Math.Sin(_tick * 0.06f) * 0.018f;
                    }
                }
                else if (c.State == StPeek)
                {
                    // Curious subtle bob while peeking over the window/taskbar edge
                    sy = 1f + (float)Math.Sin(_tick * 0.07f) * 0.026f;
                }
                else if (c.State == StGroom && (c.Pose == "groom" || c.Pose == "groom_3" || c.Pose == "groom_4"))
                {
                    // Gentle rhythmic bob while licking paw / wiping cheek
                    float lick = (float)Math.Sin((c.GroomTick % 14) * Math.PI * 2.0 / 14.0);
                    float amp = (c.Pose == "groom") ? 0.042f : 0.016f;
                    sy = 1f - lick * amp;
                    sx = 1f + lick * (amp * 0.55f);
                    bodyTilt = c.Facing * lick * (c.Pose == "groom" ? 4.2f : 1.6f);
                }
                else if (c.State == StStalk && (c.Pose == "pounce" || c.Pose == "jump_1")) sx = 1f + (float)Math.Sin(_tick * 0.45f) * 0.018f;  // pre-pounce wiggle
                else if (c.State == StSocial && c.SocialMode == 1 && c.Pose != "walk")
                {
                    float munch = (float)Math.Sin(c.SocialTick * 0.34f);
                    sy = 1f - munch * 0.028f;
                    sx = 1f + munch * 0.018f;
                    bodyTilt = c.Facing * munch * 2.4f;
                }
                else if (c.State == StSocial && c.SocialMode == 2)
                {
                    if (playAirH > 1f)
                    {
                        sx = 0.96f;
                        sy = 1.05f;
                        bodyTilt = -5.5f * c.Facing;
                    }
                    else if (c.Pose == "pounce")
                    {
                        float wiggle = (float)Math.Sin(c.SocialTick * 0.48f);
                        sx = 1f + wiggle * 0.022f;
                        sy = 1f - wiggle * 0.018f;
                    }
                }
                else if (c.State == StJumpPrep)
                {
                    sx = 1.04f;
                    sy = 0.94f;
                }
                else if (c.State == StJump)
                {
                    if (c.Pose == "jump_2")
                    {
                        bodyTilt = -3.0f * c.Facing;
                    }
                    else if (c.Pose == "jump_3")
                    {
                        bodyTilt = Math.Max(-8f, Math.Min(10f, c.Vy * 0.85f)) * c.Facing;
                    }
                    else
                    {
                        sx = 0.95f;
                        sy = 1.07f;
                        bodyTilt = Math.Max(-14f, Math.Min(14f, c.Vy * 1.4f)) * c.Facing;
                    }
                }

                if (c.LandSquash > 0.01f)
                {
                    sx *= 1f + 0.11f * c.LandSquash;
                    sy *= 1f - 0.10f * c.LandSquash;
                }

                // Align box_sniff so the cardboard box inside the sprite stays locked cleanly on top of _box.X
                float drawX = c.X;
                if (c.State == StInBox && c.Pose == "box_sniff")
                {
                    drawX = c.X - c.Facing * 38.5f;
                }
                g.TranslateTransform(drawX, c.Y - playAirH);
                if (c.State == StHeld || c.State == StFalling)
                {
                    // Pivot at the scruff
                    g.TranslateTransform(0f, -f.OffsetY + 10f);
                    g.RotateTransform(c.Sway);
                    g.TranslateTransform(0f, f.OffsetY - 10f);
                }
                else if (bodyTilt != 0f)
                {
                    g.TranslateTransform(0f, -f.OffsetY * 0.45f);
                    g.RotateTransform(bodyTilt);
                    g.TranslateTransform(0f, f.OffsetY * 0.45f);
                }
                g.ScaleTransform(sx, sy);
                RectangleF dest = new RectangleF(-f.OffsetX, -f.OffsetY, f.Image.Width, f.Image.Height);
                if (a >= 0.99f) g.DrawImage(f.Image, dest);
                else
                {
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix33 = a;
                        ia.SetColorMatrix(cm);
                        PointF[] destPts = new PointF[]
                        {
                            new PointF(dest.Left, dest.Top),
                            new PointF(dest.Right, dest.Top),
                            new PointF(dest.Left, dest.Bottom)
                        };
                        g.DrawImage(f.Image, destPts, new RectangleF(0f, 0f, f.Image.Width, f.Image.Height), GraphicsUnit.Pixel, ia);
                    }
                }
                g.Restore(st);
            }

            if (s == null) return;
            foreach (CatFx fx in _fx)
            {
                if (fx.Phase < 0f) continue;
                Bitmap img;
                if (!s.Fx.TryGetValue(fx.Name, out img)) continue;
                float t = fx.Life / fx.MaxLife;
                float alpha = Math.Min(1f, t * 3f) * Math.Min(1f, fx.Phase / 8f);
                float size = fx.Size * (0.8f + 0.2f * Math.Min(1f, fx.Phase / 10f));
                float w = size * img.Width / Math.Max(img.Width, img.Height), h = size * img.Height / Math.Max(img.Width, img.Height);
                GraphicsState st2 = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                Rectangle dest = new Rectangle((int)(fx.X - w / 2f), (int)(fx.Y - h / 2f), (int)Math.Ceiling(w), (int)Math.Ceiling(h));
                if (fx.Name == "note" || fx.Name == "grumpy" || fx.Name == "paw")
                {
                    // Black icons: a light rim so they show on a dark desktop
                    using (ImageAttributes rim = new ImageAttributes())
                    {
                        ColorMatrix wm = new ColorMatrix(new float[][]
                        {
                            new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 },
                            new float[] { 0, 0, 0, Math.Max(0f, alpha) * 0.75f, 0 }, new float[] { 0.95f, 0.95f, 0.98f, 0, 1 }
                        });
                        rim.SetColorMatrix(wm);
                        for (int k = 0; k < 8; k++)
                        {
                            int ox = (int)Math.Round(Math.Cos(k * Math.PI / 4) * 1.4), oy = (int)Math.Round(Math.Sin(k * Math.PI / 4) * 1.4);
                            Rectangle r2 = dest; r2.Offset(ox, oy);
                            g.DrawImage(img, r2, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, rim);
                        }
                    }
                }
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ColorMatrix cm = new ColorMatrix();
                    cm.Matrix33 = Math.Max(0f, alpha);
                    ia.SetColorMatrix(cm);
                    g.DrawImage(img, dest, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                }
                g.Restore(st2);
            }
        }
    }
}
