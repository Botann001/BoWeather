using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using BoWeather;

namespace BoWeather.Particles
{
    public enum RainTool
    {
        Hand,
        Bucket,
        Umbrella,
        Mop
    }

    /// <summary>The tool picked in the Rain Tools panel. Shared by every monitor.</summary>
    public static class RainTools
    {
        private static volatile RainTool _current = RainTool.Hand;
        public static RainTool Current { get { return _current; } set { _current = value; } }
    }

    /// <summary>A loose drop of water (bucket overflow, pouring, umbrella and mop drips).</summary>
    public class WaterDrop
    {
        public float X, Y, PrevY, Vx, Vy;
        public float Amount;
    }

    public class Ripple
    {
        public float X, Y, Age, MaxAge, MaxR;
    }

    /// <summary>A bucket standing on the taskbar or a window, filling with rain.</summary>
    public class PlacedBucket
    {
        public float X, Y;              // Y = bottom of the bucket
        public float Water;             // 0..Capacity
        public float Tilt;              // degrees, while dragged
        public float Vy, PrevY;
        public bool Falling, Grabbed;
        public float GrabOffsetX, GrabOffsetY;
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;
        public float Alpha = 1f;
    }

    /// <summary>
    /// Rain season: puddles on the taskbar, held bucket / umbrella / mop, placed buckets and the
    /// rainbow shown when the rain stops. Coordinates are local to one monitor's overlay. Public
    /// methods are called while the overlay's interaction lock is held.
    /// </summary>
    public partial class RainManager
    {
        public const int MaxPlacedBuckets = 5;
        public const float BucketCapacity = 60f;
        private const int ColWidth = 6;
        private const int MaxDrops = 400;
        private const int MaxRipples = 60;
        private const int RainbowFrames = 210;      // ~3.5 seconds at 60 FPS
        private const float PuddleScale = 0.85f;     // drawn puddle thickness per px of water

        private readonly Random _rand = new Random();
        private float[] _level = new float[0];      // puddle water depth per column (px)
        private float[] _cap = new float[0];        // basin shape: max depth per column
        private readonly List<WaterDrop> _drops = new List<WaterDrop>();
        private readonly List<Ripple> _ripples = new List<Ripple>();
        private readonly List<PlacedBucket> _buckets = new List<PlacedBucket>();
        private readonly List<RainCharacter> _characters = new List<RainCharacter>();
        public const int MaxCharacters = 4;
        private static readonly object _totalCharLock = new object();
        private static int _totalCharacters = 0;

        /// <summary>Live characters across every monitor.</summary>
        public static int TotalCharacters { get { lock (_totalCharLock) { return _totalCharacters; } } }

        /// <summary>Summons a character on the main monitor ("girl" or "boy"), wired by OverlayForm.</summary>
        public static Func<string, bool> RequestAddCharacter;

        /// <summary>Clear / dry weather: no umbrella poses, no water landing ripples.</summary>
        public bool NightMode;

        /// <summary>Firefly season: net catching and jar watching / carrying / opening active.</summary>
        public bool FirefliesActive;

        /// <summary>Snow season: snowman/tree admiring, snowplow reaction, breath puffs, snowflake catching.</summary>
        public bool SnowActive;
        public SnowballManager Snowballs;
        public ChristmasManager Christmas;
        public SnowplowManager Snowplow;
        public Func<float, float, float, float, Particle> FindSnowflake;

        /// <summary>Autumn season: leaf pile jump/inspect, footstep rustle, blower reaction, leaf catch & head leaf.</summary>
        public bool AutumnActive;
        public LeafManager Leaves;
        public Func<float, float, float, float, Particle> FindAutumnLeaf;

        /// <summary>Sakura season: Hanami mat sit, sakura tree watch/photo, petal catch, fan breeze, dango.</summary>
        public bool SakuraActive;
        public SakuraManager Sakura;
        public Func<float, float, float, float, Particle> FindSakuraPetal;

        /// <summary>Desktop cat manager wired by ParticleSystem for all-season character-cat interactions.</summary>
        public CatManager Cat;

        /// <summary>Firefly nights: the jars (also catches from / releases to the sky). Set by ParticleSystem.</summary>
        public FireflyJarManager Jars;
        /// <summary>Firefly nights: nearest free firefly within (rx, ry) of (x, y), or null. Set by ParticleSystem.</summary>
        public Func<float, float, float, float, Particle> FindFirefly;
        private const int MaxNetUsers = 2;        // characters busy with a net at the same time
        private const int NetCapacityChar = 5;
        private const int NetPerSwing = 3;
        private const int NetSwingTicks = 7;      // frames per swing picture
        private readonly List<BusStop> _stops = new List<BusStop>();
        public const int MaxBusStops = 2;
        private BusStop _dragStop = null;

        private int _screenW = 0, _screenH = 1080, _floorY = 1040;
        private float _tick = 0f;
        private bool _fadingAll = false;
        private int _rainbowFrame = -1;

        // Held tools
        private RainTool _activeTool = RainTool.Hand;
        private bool _toolDown = false;
        private float _toolX = -9999f, _toolY = -9999f, _prevToolX;
        private bool _cursorOnScreen = false;
        private int _facing = 1;
        private float _heldWater = 0f;
        private float _heldTilt = 0f;
        private float _mopWet = 0f;
        private float _umbrellaHits = 0f;
        private PlacedBucket _dragBucket = null;
        private float _dragVx = 0f;
        private RainCharacter _dragChar = null;
        private bool _charDragging = false;
        private float _pressX, _pressY, _prevCharX;

        public bool HasRainProps
        {
            get
            {
                if (_rainbowFrame >= 0 || _drops.Count > 0 || _ripples.Count > 0 || _buckets.Count > 0 || _stops.Count > 0) return true;
                for (int i = 0; i < _level.Length; i++) if (_level[i] > 0.05f) return true;
                return false;
            }
        }

        public bool HasItems
        {
            get { return HasRainProps || _characters.Count > 0; }
        }

        public int PlacedBucketCount { get { return _buckets.Count; } }
        public IList<PlacedBucket> Buckets { get { return _buckets.AsReadOnly(); } }
        public bool IsToolActive { get { return _toolDown || _dragBucket != null || _dragStop != null; } }
        public bool IsCharacterInteracting { get { return _dragChar != null; } }
        public bool HasTransferableCharacterDrag { get { return _dragChar != null && _charDragging; } }
        public float HeldBucketWater { get { return _heldWater; } }
        public float MopWetness { get { return _mopWet; } }
        public bool IsRainbowVisible { get { return _rainbowFrame >= 0; } }

        public float TotalPuddleWater
        {
            get { float s = 0f; for (int i = 0; i < _level.Length; i++) s += _level[i]; return s; }
        }

        // ------------------------------------------------------------------
        // Puddle terrain
        // ------------------------------------------------------------------

        private void EnsureColumns(int screenW)
        {
            int cols = Math.Max(2, screenW / ColWidth + 1);
            if (_cap.Length == cols) return;

            float[] oldLevel = _level;
            _level = new float[cols];
            _cap = new float[cols];

            // A few shallow dips along the taskbar where water collects into separate puddles
            int basins = Math.Max(2, screenW / 340);
            for (int b = 0; b < basins; b++)
            {
                float cx = (b + 0.2f + (float)_rand.NextDouble() * 0.6f) * screenW / basins;
                float hw = 45f + (float)_rand.NextDouble() * 110f;
                float depth = 5f + (float)_rand.NextDouble() * 4f;
                for (int c = 0; c < cols; c++)
                {
                    float d = Math.Abs(c * ColWidth - cx);
                    if (d >= hw) continue;
                    float t = d / hw;
                    float v = depth * (1f - t * t);
                    if (v > _cap[c]) _cap[c] = v;
                }
            }
            for (int c = 0; c < cols; c++)
            {
                if (_cap[c] < 0.6f) _cap[c] = 0f;
                if (c < oldLevel.Length) _level[c] = Math.Min(_cap[c], oldLevel[c]);
            }
        }

        private int ColOf(float x)
        {
            int c = (int)(x / ColWidth + 0.5f);
            return (c < 0 || c >= _cap.Length) ? -1 : c;
        }

        /// <summary>Adds water at x; water that misses a dip runs into the nearest puddle (within reach).</summary>
        private bool AddWater(float x, float amount)
        {
            int c = ColOf(x);
            if (c < 0) return false;
            if (_cap[c] <= 0f)
            {
                int best = -1;
                for (int d = 1; d <= 18 && best < 0; d++)
                {
                    if (c - d >= 0 && _cap[c - d] > 0f) best = c - d;
                    else if (c + d < _cap.Length && _cap[c + d] > 0f) best = c + d;
                }
                if (best < 0) return false;
                c = best;
            }
            _level[c] = Math.Min(_cap[c], _level[c] + amount);
            return true;
        }

        public float SurfaceY(float x)
        {
            int c = ColOf(x);
            float lv = c >= 0 ? _level[c] : 0f;
            return _floorY - lv * PuddleScale;
        }

        // ------------------------------------------------------------------
        // Rain arriving
        // ------------------------------------------------------------------

        /// <summary>A raindrop reached the taskbar: it adds to the puddle there and makes a ripple.</summary>
        public void AddRainAt(float x)
        {
            if (_fadingAll || _cap.Length == 0) return;
            int c = ColOf(x);
            if (c < 0 || _cap[c] <= 0f) return;
            _level[c] = Math.Min(_cap[c], _level[c] + 0.5f);
            if (_level[c] > 0.6f && _rand.Next(0, 2) == 0) AddRipple(x, SurfaceY(x), 12f + (float)_rand.NextDouble() * 6f);
        }

        private void AddRipple(float x, float y, float maxR)
        {
            if (_ripples.Count >= MaxRipples) _ripples.RemoveAt(0);
            Ripple r = new Ripple();
            r.X = x; r.Y = y; r.MaxR = maxR; r.MaxAge = 26f;
            _ripples.Add(r);
        }

        private void SpawnDrop(float x, float y, float vx, float vy, float amount)
        {
            if (_drops.Count >= MaxDrops) _drops.RemoveAt(0);
            WaterDrop d = new WaterDrop();
            d.X = x; d.Y = y; d.PrevY = y; d.Vx = vx; d.Vy = vy; d.Amount = amount;
            _drops.Add(d);
        }

        /// <summary>
        /// Called for every falling raindrop. Returns true if the umbrella or a bucket caught it
        /// (the caller then removes the drop).
        /// </summary>
        public bool TryCatchDrop(float x, float prevY, float y)
        {
            if (_fadingAll) return false;

            RainTool tool = _toolDown ? _activeTool : RainTools.Current;
            if (_cursorOnScreen && tool == RainTool.Umbrella)
            {
                float cx = _toolX, rimY = _toolY - 58f, r = 46f;
                float dx = x - cx;
                if (Math.Abs(dx) < r && prevY <= rimY)
                {
                    float top = rimY - 26f * (float)Math.Sqrt(Math.Max(0.0, 1.0 - (dx / r) * (dx / r)));
                    if (y >= top)
                    {
                        _umbrellaHits += 1f;
                        if (_umbrellaHits >= 3f)
                        {
                            _umbrellaHits = 0f;
                            float side = dx < 0 ? -1f : 1f;
                            SpawnDrop(cx + side * (r + 1f), rimY + 4f, side * 0.6f, 1.5f, 0.35f);
                        }
                        return true;
                    }
                }
            }

            if (_cursorOnScreen && tool == RainTool.Bucket && Math.Abs(_heldTilt) < 25f)
            {
                float rimY = _toolY + 18f;
                if (Math.Abs(x - _toolX) < 15f && prevY <= rimY && y >= rimY)
                {
                    _heldWater = Math.Min(BucketCapacity, _heldWater + 1f);
                    return true;
                }
            }

            // Bus stop roofs: rain stops on top, now and then dripping off the front edge
            for (int i = 0; i < _stops.Count; i++)
            {
                BusStop st = _stops[i];
                BusStopSprite sp = BusStopSprite.Get();
                if (sp == null || st.Falling) continue;
                float roofY = st.Y + sp.RoofTop;
                if (x < st.X + sp.RoofLeft || x > st.X + sp.RoofRight || prevY > roofY || y < roofY) continue;
                st.Hits += 1f;
                if (st.Hits >= 6f)
                {
                    st.Hits = 0f;
                    float dx2 = st.X + sp.RoofLeft + (float)_rand.NextDouble() * (sp.RoofRight - sp.RoofLeft);
                    SpawnDrop(dx2, st.Y + sp.RoofBottom + 2f, 0f, 1.2f, 0.3f);
                }
                return true;
            }

            // Characters' umbrellas: same dome test as the umbrella tool, using the canopy found in each pose
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter ch = _characters[i];
                if (ch.Alpha < 0.3f) continue;
                CharacterFrame f = ch.CurrentFrame;
                if (f == null || !f.HasCanopy) continue;
                float cx = ch.X + f.CanopyCx;
                float rimY = ch.Y + f.CanopyRim;
                float topY = ch.Y + f.CanopyTop;
                float dx = x - cx;
                if (Math.Abs(dx) >= f.CanopyHalfW || prevY > rimY) continue;
                float u = dx / f.CanopyHalfW;
                float dome = topY + (rimY - topY) * (1f - (float)Math.Sqrt(Math.Max(0.0, 1.0 - u * u)));
                if (y < dome) continue;
                ch.Hits += 1f;
                if (ch.Hits >= 3f)
                {
                    ch.Hits = 0f;
                    float side = dx < 0 ? -1f : 1f;
                    SpawnDrop(cx + side * (f.CanopyHalfW + 1f), rimY + 2f, side * 0.6f, 1.5f, 0.35f);
                }
                return true;
            }

            for (int i = 0; i < _buckets.Count; i++)
            {
                PlacedBucket b = _buckets[i];
                if (b.Falling || Math.Abs(b.Tilt) > 20f) continue;
                float rimY = b.Y - 30f;
                if (Math.Abs(x - b.X) < 15f && prevY <= rimY && y >= rimY)
                {
                    b.Water = Math.Min(BucketCapacity, b.Water + 1f);
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Characters walking in the rain
        // ------------------------------------------------------------------

        public int CharacterCount
        {
            get { int n = 0; for (int i = 0; i < _characters.Count; i++) if (!_characters[i].Leaving) n++; return n; }
        }

        public IList<RainCharacter> Characters { get { return _characters.AsReadOnly(); } }

        /// <summary>Adds a character ("girl" or "boy") on the taskbar. False if the limit is reached or the images are missing.</summary>
        public bool AddCharacter(string kind)
        {
            if (TotalCharacters >= MaxCharacters) return false;
            CharacterSpriteSet sprites = CharacterSprites.Get(kind);
            if (sprites == null) return false;

            RainCharacter c = new RainCharacter();
            c.Kind = kind;
            c.Sprites = sprites;
            int w = _screenW > 0 ? _screenW : 1920;
            c.X = w * (0.2f + (float)_rand.NextDouble() * 0.6f);
            c.Y = _floorY;
            c.Facing = _rand.Next(0, 2) == 0 ? -1 : 1;
            c.State = RainCharacter.StateWalk;
            c.Timer = 200 + _rand.Next(0, 300);
            c.Frame = _rand.Next(0, CharacterSprites.WalkFrames);
            c.MeetCooldown = 120;
            c.NightMode = NightMode;
            c.NetCooldown = 300 + _rand.Next(0, 420);
            c.Slot = CharacterLooks.TakeSlot(kind);
            c.Look = c.Slot > 0 ? CharacterLooks.LookFor(kind, c.Slot) : new CharacterLook();
            CharacterSpriteSet dressed = CharacterSprites.ForLook(kind, c.Look, NightMode);   // saved outfit (e.g. yukata)
            if (dressed != null) c.Sprites = dressed;
            _characters.Add(c);
            lock (_totalCharLock) { _totalCharacters++; }
            return true;
        }

        public RainCharacter HitCharacter(float x, float y)
        {
            for (int i = _characters.Count - 1; i >= 0; i--)
            {
                RainCharacter c = _characters[i];
                if (c.Leaving) continue;
                CharacterFrame f = c.CurrentFrame;
                if (f == null) continue;
                RectangleF r = new RectangleF(c.X - f.OffsetX, c.Y - f.OffsetY, f.Image.Width, f.Image.Height);
                if (r.Contains(x, y)) return c;
            }
            return null;
        }

        private void RemoveCharacterAt(int i)
        {
            RainCharacter c = _characters[i];
            _characters.RemoveAt(i);
            if (_dragChar == c) { _dragChar = null; _charDragging = false; }
            CharacterLooks.ReleaseSlot(c.Kind, c.Slot);
            lock (_totalCharLock) { if (_totalCharacters > 0) _totalCharacters--; }
        }

        /// <summary>Moves all characters from a closing secondary monitor back to the primary monitor without altering total count.</summary>
        public void TransferAllCharactersTo(RainManager dst)
        {
            if (dst == null || dst == this || _characters.Count == 0) return;
            _dragChar = null;
            _charDragging = false;
            int dstW = dst._screenW > 0 ? dst._screenW : 1920;
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter c = _characters[i];
                Unpair(c);
                LeaveShelter(c);
                ClearFireflyActivity(c, true);
                ClearSnowActivity(c);
                ClearAutumnActivity(c);
                c.HeadLeafTimer = 0;
                ClearSakuraActivity(c);
                c.HeadPetalTimer = 0;
                ClearCatActivity(c);
                c.Window = IntPtr.Zero;
                c.LastBucket = null;
                c.X = Math.Max(70f, Math.Min(dstW - 70f, c.X));
                c.Y = dst._floorY;
                c.Vy = 0f;
                if (c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling)
                {
                    c.State = RainCharacter.StateWalk;
                    c.Timer = 240;
                    c.FrameTick = 0;
                }
                dst.SyncCharacterWeather(c, dst.NightMode);
                dst._characters.Add(c);
            }
            _characters.Clear();
        }

        /// <summary>Right-click: the character goes home (fades away).</summary>
        public void SendHome(RainCharacter c)
        {
            if (c == null) return;
            Unpair(c);
            LeaveShelter(c);
            ReleaseNet(c, false);
            DropCarriedJar(c);
            ClearSnowActivity(c);
            ClearAutumnActivity(c);
            c.HeadLeafTimer = 0;
            ClearSakuraActivity(c);
            c.HeadPetalTimer = 0;
            ClearCatActivity(c);
            c.Leaving = true;
        }

        private static void Unpair(RainCharacter c)
        {
            if (c.MeetWith != null)
            {
                RainCharacter m = c.MeetWith;
                m.MeetWith = null;
                if (m.State == RainCharacter.StateMeet) { m.State = RainCharacter.StateWalk; m.Timer = 200; }
                c.MeetWith = null;
            }
            if (c.Partner != null)
            {
                RainCharacter o = c.Partner;
                o.Partner = null;
                o.IsLeader = false;
                if (o.State == RainCharacter.StatePairStand) o.State = RainCharacter.StateWalk;
                if (o.InShelter) o.Timer = Math.Min(o.Timer, 150);
                o.MeetCooldown = 900;
                o.Timer = 240;
                c.Partner = null;
            }
            c.IsLeader = false;
            c.MeetCooldown = 900;
        }

        private void PlaceCharacter(RainCharacter c, WindowManager winMgr)
        {
            c.Window = IntPtr.Zero;
            c.Vy = 0f;
            if (winMgr != null)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    Rectangle r = windows[w].Bounds;
                    if (c.X >= r.Left + 30 && c.X <= r.Right - 30 && c.Y >= r.Top - 70 && c.Y <= r.Top + 35)
                    {
                        c.Window = windows[w].Handle;
                        c.WinOffsetX = c.X - r.Left;
                        c.Y = r.Top;
                        c.State = RainCharacter.StateIdle;
                        c.Timer = 60;
                        return;
                    }
                }
            }
            if (c.Y >= _floorY - 45)
            {
                c.Y = _floorY;
                c.State = RainCharacter.StateIdle;
                c.Timer = 60;
                return;
            }
            c.State = RainCharacter.StateFalling;
            c.PrevY = c.Y;
        }

        private void StartWave(RainCharacter c)
        {
            if (c.Partner != null || c.MeetWith != null) Unpair(c);
            LeaveShelter(c);
            if (c.InNetAction) c.NetCooldown = 600 + _rand.Next(0, 400);
            ReleaseNet(c, false);     // clicked while holding a full net: the fireflies fly out
            DropCarriedJar(c);        // carrying a jar: put it down first
            if (c.InJarAction) c.JarActCooldown = 1200;
            ClearSnowActivity(c);
            ClearAutumnActivity(c);
            ClearSakuraActivity(c);
            ClearCatActivity(c);
            c.State = RainCharacter.StateWave;
            c.Timer = 100;
        }

        private const float WalkSpeed = 1.1f;     // px per frame: slow stroll
        private const int WalkFrameTicks = 11;    // frames per walk-cycle image
        private const float PairGapShared = 22f;  // girl stands just past the canopy centre, slightly behind the boy
        private const float PairGapOwn = 60f;     // side by side, each with their own umbrella

        private void UpdateCharacters(WindowManager winMgr)
        {
            int screenW = _screenW > 0 ? _screenW : 1920;
            bool rainbowShowing = _rainbowFrame >= 0 && _rainbowFrame < RainbowFrames - 40;

            for (int i = _characters.Count - 1; i >= 0; i--)
            {
                RainCharacter c = _characters[i];

                // Fading in / out. Characters persist across every season; only SendHome removes them.
                if (c.Leaving)
                {
                    c.Alpha -= 0.03f;
                    if (c.Alpha <= 0f) { RemoveCharacterAt(i); continue; }
                }
                else
                {
                    if (c.Alpha < 1f) c.Alpha = Math.Min(1f, c.Alpha + 0.04f);
                    if (NightMode && !c.NightMode)
                    {
                        if (rainbowShowing && c.State != RainCharacter.StateHeld && c.State != RainCharacter.StateFalling)
                        {
                            if (c.State != RainCharacter.StateRainbow)
                            {
                                Unpair(c);
                                LeaveShelter(c);
                                ClearCatActivity(c);
                                c.State = RainCharacter.StateRainbow;
                            }
                        }
                        else
                        {
                            SyncCharacterWeather(c, true);
                        }
                    }
                    else if (!NightMode && c.NightMode)
                    {
                        SyncCharacterWeather(c, false);
                    }
                }

                if (c.MeetCooldown > 0) c.MeetCooldown--;
                if (c.NetCooldown > 0) c.NetCooldown--;
                if (c.JarActCooldown > 0) c.JarActCooldown--;
                if (c.PlowCooldown > 0) c.PlowCooldown--;
                if (c.SnowCatchCooldown > 0) c.SnowCatchCooldown--;
                if (c.FightCooldown > 0) c.FightCooldown--;
                if (c.CozyCooldown > 0) c.CozyCooldown--;
                if (c.BlowerCooldown > 0) c.BlowerCooldown--;
                if (c.LeafCatchCooldown > 0) c.LeafCatchCooldown--;
                if (c.LeafTossCooldown > 0) c.LeafTossCooldown--;
                if (c.SweepCooldown > 0) c.SweepCooldown--;
                if (c.AutumnCozyCooldown > 0) c.AutumnCozyCooldown--;
                if (c.FanCooldown > 0) c.FanCooldown--;
                if (c.PetalCatchCooldown > 0) c.PetalCatchCooldown--;
                if (c.SakuraBreakCooldown > 0) c.SakuraBreakCooldown--;
                if (c.PetalTossCooldown > 0) c.PetalTossCooldown--;
                if (c.CatCooldown > 0) c.CatCooldown--;
                if (c.NetFlies.Count > 0 && Jars != null) Jars.AnimateNetFlies(c.NetFlies);
                if (SnowActive && c.NightMode && !c.Leaving) UpdateCharacterBreath(c);
                if (AutumnActive && c.NightMode && !c.Leaving) UpdateHeadLeaf(c);
                if (SakuraActive && c.NightMode && !c.Leaving) UpdateHeadPetal(c);
                if (c.State == RainCharacter.StateHeld) continue;

                if (c.State == RainCharacter.StateFalling)
                {
                    c.PrevY = c.Y;
                    c.Vy = Math.Min(16f, c.Vy + 0.8f);
                    c.Y += c.Vy;
                    IntPtr hit;
                    int top;
                    float offX;
                    if (winMgr != null && winMgr.CheckLedgeCollision(c.X, c.Y, c.PrevY, out hit, out top, out offX) && c.PrevY <= top)
                    {
                        c.Window = hit; c.WinOffsetX = offX; c.Y = top; c.Vy = 0f;
                        c.State = RainCharacter.StateIdle; c.Timer = 60;
                    }
                    else if (c.Y >= _floorY)
                    {
                        c.Y = _floorY; c.Vy = 0f; c.Window = IntPtr.Zero;
                        c.State = RainCharacter.StateIdle; c.Timer = 60;
                        if (!c.NightMode)
                        {
                            for (int k = 0; k < 4; k++) AddRipple(c.X + (k - 1.5f) * 9f, SurfaceY(c.X), 12f);
                        }
                    }
                    continue;
                }

                // Ground: the taskbar, or the top of the window they were put on
                float minX = 70f, maxX = screenW - 70f;
                if (c.Window != IntPtr.Zero)
                {
                    Rectangle wb;
                    bool moved;
                    if (winMgr != null && winMgr.TryGetWindowCurrentBounds(c.Window, out wb, out moved))
                    {
                        c.X = wb.Left + c.WinOffsetX;
                        c.Y = wb.Top;
                        minX = wb.Left + 35f;
                        maxX = wb.Right - 35f;
                    }
                    else
                    {
                        // Window closed or minimised: fall down
                        Unpair(c);
                        LeaveShelter(c);
                        ClearSnowActivity(c);
                        ClearAutumnActivity(c);
                        ClearSakuraActivity(c);
                        ClearCatActivity(c);
                        c.Window = IntPtr.Zero;
                        c.State = RainCharacter.StateFalling;
                        c.PrevY = c.Y;
                        c.Vy = 0f;
                        continue;
                    }
                }
                else
                {
                    c.Y = _floorY;
                }

                if (c.Partner != null && !c.IsLeader)
                {
                    // Together: keep pace with the one holding the umbrella and stop when they stop
                    RainCharacter lead = c.Partner;
                    c.Facing = lead.Facing;
                    if (lead.Shelter != null && lead.InShelter)
                    {
                        // At the bus stop with the leader: sit on the other seat, or stand next to them
                        c.Shelter = lead.Shelter;
                        c.State = lead.State;
                        float spot = (c.Seat >= 0 && c.State != RainCharacter.StateShelterFront) ? StopSeatX(lead.Shelter, c.Seat) : lead.X - lead.Facing * 46f;
                        if (c.State == RainCharacter.StateSit && c.Seat >= 0) c.X = spot;
                        else MoveCharacterBy(c, (spot - c.X) * 0.15f);
                        continue;
                    }
                    if (c.Shelter != null && lead.Shelter == null) LeaveShelter(c);   // keep a seat reserved while heading there
                    c.State = (lead.State == RainCharacter.StatePairStand) ? RainCharacter.StatePairStand : RainCharacter.StateWalk;
                    c.Frame = (lead.Frame + 3) % CharacterSprites.WalkFrames;
                    float target;
                    if (c.SharingUnderPartner)
                    {
                        // Right under the canopy, which the leader holds a little in front of him
                        CharacterFrame lf = lead.CurrentFrame;
                        float under = (lf != null && lf.HasCanopy) ? lf.CanopyCx : lead.Facing * 10f;
                        target = lead.X + under + lead.Facing * PairGapShared;
                    }
                    else
                    {
                        target = lead.X - lead.Facing * PairGapOwn;
                    }
                    MoveCharacterBy(c, (target - c.X) * 0.15f);
                    continue;
                }

                c.Timer--;
                if (SnowActive && c.NightMode && CheckSnowplowReaction(c, minX, maxX)) continue;
                if (AutumnActive && c.NightMode && CheckBlowerReaction(c, minX, maxX)) continue;
                if (SakuraActive && c.NightMode && CheckFanReaction(c)) continue;
                if (FirefliesActive && UpdateNet(c, minX, maxX)) continue;
                if (FirefliesActive && c.InJarAction) { UpdateJarAction(c, screenW); continue; }
                if (SnowActive && c.State == RainCharacter.StatePlowReact) { UpdatePlowReact(c, minX, maxX); continue; }
                if (SnowActive && c.State == RainCharacter.StateSnowmanWatch) { UpdateSnowmanWatch(c); continue; }
                if (SnowActive && c.State == RainCharacter.StateTreeWatch) { UpdateTreeWatch(c); continue; }
                if (SnowActive && c.State == RainCharacter.StateSnowCatch) { UpdateSnowCatch(c); continue; }
                if (SnowActive && c.State == RainCharacter.StateSnowFight) { UpdateSnowFight(c, minX, maxX); continue; }
                if (SnowActive && c.State == RainCharacter.StateWarmHands) { UpdateWarmHands(c); continue; }
                if (SnowActive && c.State == RainCharacter.StateHotCocoa) { UpdateHotCocoa(c); continue; }
                if (AutumnActive && c.State == RainCharacter.StateBlowerReact) { UpdateBlowerReact(c, minX, maxX); continue; }
                if (AutumnActive && c.State == RainCharacter.StateLeafJump) { UpdateLeafJump(c, minX, maxX); continue; }
                if (AutumnActive && c.State == RainCharacter.StatePileInspect) { UpdatePileInspect(c); continue; }
                if (AutumnActive && c.State == RainCharacter.StateLeafCatch) { UpdateLeafCatch(c); continue; }
                if (AutumnActive && c.State == RainCharacter.StateLeafToss) { UpdateLeafToss(c, minX, maxX); continue; }
                if (AutumnActive && c.State == RainCharacter.StateLeafSweep) { UpdateLeafSweep(c, minX, maxX); continue; }
                if (AutumnActive && c.State == RainCharacter.StateYakiImo) { UpdateYakiImo(c); continue; }
                if (AutumnActive && c.State == RainCharacter.StateHotTea) { UpdateHotTea(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StateFanBreeze) { UpdateFanBreeze(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StateHanamiSit) { UpdateHanamiSit(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StateSakuraTreeWatch) { UpdateSakuraTreeWatch(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StateSakuraPhoto) { UpdateSakuraPhoto(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StatePetalCatch) { UpdatePetalCatch(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StateHanamiDango) { UpdateHanamiDango(c); continue; }
                if (SakuraActive && c.State == RainCharacter.StatePetalToss) { UpdatePetalToss(c, minX, maxX); continue; }
                if (SakuraActive && c.State == RainCharacter.StateSensuWave) { UpdateSensuWave(c); continue; }
                if (c.State == RainCharacter.StateCatPet)
                {
                    UpdateCatPet(c, minX, maxX);
                    if (c.State == RainCharacter.StateCatPet && !c.CatHeading && c.CatPhase == 0 && c.NightMode &&
                        c.Sprites != null && c.Sprites.HasCatPet && Cat != null && Cat.HasCat && !Cat.IsCatLeaving)
                    {
                        float desiredGap = Cat.IsCatSleeping ? 42f : 47f;
                        float idealX = Math.Max(minX, Math.Min(maxX, Cat.CatX - c.Facing * desiredGap));
                        MoveCharacterBy(c, (idealX - c.X) * 0.20f);
                    }
                    continue;
                }
                if (c.State == RainCharacter.StateCatFeed) { UpdateCatFeed(c, minX, maxX); continue; }
                if (c.State == RainCharacter.StateCatPlay)
                {
                    UpdateCatPlay(c, minX, maxX);
                    if (c.State == RainCharacter.StateCatPlay && !c.CatHeading && c.NightMode &&
                        c.Sprites != null && c.Sprites.HasCatPlay && Cat != null && Cat.HasCat && !Cat.IsCatLeaving)
                    {
                        float idealX = Math.Max(minX, Math.Min(maxX, Cat.CatX - c.Facing * 82f));
                        MoveCharacterBy(c, (idealX - c.X) * 0.20f);
                    }
                    continue;
                }
                if (c.InShelter)
                {
                    UpdateShelterState(c);
                    continue;
                }
                if (c.State == RainCharacter.StatePairStand)
                {
                    if (c.Timer <= 0) { c.State = RainCharacter.StateWalk; c.Timer = 300 + _rand.Next(0, 300); }
                    continue;
                }
                if (c.State == RainCharacter.StateWalk)
                {
                    if (c.ShelterHeading && c.Shelter != null)
                    {
                        float dxT = c.ShelterTargetX - c.X;
                        if (Math.Abs(dxT) <= WalkSpeed + 0.5f)
                        {
                            // Arrived: stop and close the umbrella
                            MoveCharacterBy(c, dxT);
                            c.ShelterHeading = false;
                            c.ShelterLeaving = false;
                            c.State = RainCharacter.StateShelterSide;
                            c.Timer = 45;
                            continue;
                        }
                        c.Facing = dxT > 0 ? 1 : -1;
                    }
                    MoveCharacterBy(c, c.Facing * WalkSpeed);
                    if (AutumnActive && c.NightMode) RustleGroundLeaves(c);
                    if (SakuraActive && c.NightMode) FlutterGroundPetals(c);
                    if (++c.FrameTick >= WalkFrameTicks)
                    {
                        c.FrameTick = 0;
                        c.Frame = (c.Frame + 1) % CharacterSprites.WalkFrames;
                    }
                    if (!c.ShelterHeading && ((c.X < minX && c.Facing < 0) || (c.X > maxX && c.Facing > 0))) c.Facing = -c.Facing;
                    if (c.ShelterHeading) continue;
                    if (c.LastStop != null && (!_stops.Contains(c.LastStop) || Math.Abs(c.LastStop.X - c.X) > 260f)) c.LastStop = null;
                    if (!NightMode && !_fadingAll && TryShelter(c)) continue;

                    if (c.Partner != null)
                    {
                        // Leader of a pair: after a while they say goodbye and walk apart
                        if (--c.PairTimer <= 0)
                        {
                            RainCharacter o = c.Partner;
                            Unpair(c);
                            o.Facing = -c.Facing;
                            o.State = RainCharacter.StateWalk;
                        }
                        else if (c.Timer <= 0)
                        {
                            // Now and then they stop together for a moment
                            c.State = RainCharacter.StatePairStand;
                            c.Timer = 120 + _rand.Next(0, 90);
                        }
                        continue;
                    }

                    if (c.LastBucket != null && (Math.Abs(c.LastBucket.X - c.X) > 150f || !_buckets.Contains(c.LastBucket))) c.LastBucket = null;
                    if (!NightMode && !_fadingAll && c.Window == IntPtr.Zero && ReactToBucket(c)) continue;
                    if (FirefliesActive && ReactToJar(c)) continue;
                    if (TryMeet(c)) continue;
                    if (FirefliesActive && TryStartNet(c, i)) continue;
                    if (SnowActive && ReactToSnowman(c, minX, maxX)) continue;
                    if (SnowActive && ReactToTree(c, minX, maxX)) continue;
                    if (SnowActive && TryStartSnowFight(c, minX, maxX)) continue;
                    if (SnowActive && TryStartCozyBreak(c)) continue;
                    if (SnowActive && TryStartSnowCatch(c)) continue;
                    if (AutumnActive && ReactToLeafPile(c, minX, maxX)) continue;
                    if (AutumnActive && TryStartLeafTossPair(c, minX, maxX)) continue;
                    if (AutumnActive && TryStartLeafSweep(c)) continue;
                    if (AutumnActive && TryStartAutumnCozyBreak(c)) continue;
                    if (AutumnActive && TryStartLeafCatch(c)) continue;
                    if (SakuraActive && ReactToHanamiMat(c, minX, maxX)) continue;
                    if (SakuraActive && ReactToSakuraTree(c, minX, maxX)) continue;
                    if (SakuraActive && TryStartPetalTossPair(c, minX, maxX)) continue;
                    if (SakuraActive && TryStartHanamiDango(c)) continue;
                    if (SakuraActive && TryStartPetalCatch(c)) continue;
                    if (TryStartCatInteraction(c, minX, maxX)) continue;

                    if (c.Timer <= 0)
                    {
                        int pick = _rand.Next(0, 10);
                        if (pick < 4) { c.State = RainCharacter.StateIdle; c.Timer = 120 + _rand.Next(0, 120); }
                        else if (pick < 7) { c.State = RainCharacter.StateLookBack; c.Timer = 90 + _rand.Next(0, 60); }
                        else { c.State = RainCharacter.StateLookUp; c.Timer = 120 + _rand.Next(0, 90); }
                    }
                }
                else if (c.State == RainCharacter.StateMeet)
                {
                    if (c.Timer <= 0 && c.MeetWith != null)
                    {
                        // After facing each other for a moment, walk on together under one umbrella
                        RainCharacter o = c.MeetWith;
                        RainCharacter lead = (c.Kind == "boy") ? c : (o.Kind == "boy" ? o : c);
                        RainCharacter follow = (lead == c) ? o : c;
                        c.MeetWith = null; o.MeetWith = null;
                        lead.Partner = follow; follow.Partner = lead;
                        lead.IsLeader = true; follow.IsLeader = false;
                        lead.Facing = _rand.Next(0, 2) == 0 ? -1 : 1;
                        lead.PairTimer = 600 + _rand.Next(0, 600);
                        lead.State = RainCharacter.StateWalk; follow.State = RainCharacter.StateWalk;
                        lead.Timer = 300 + _rand.Next(0, 300); follow.Timer = 100000;
                    }
                    else if (c.MeetWith == null && c.Timer <= 0)
                    {
                        c.State = RainCharacter.StateWalk;
                        c.Timer = 240;
                    }
                }
                else if (c.State == RainCharacter.StateRainbow)
                {
                    // stays pointing at the rainbow until it fades
                }
                else if (c.State == RainCharacter.StateJarWatch)
                {
                    UpdateJarWatch(c);
                }
                else if (c.Timer <= 0)
                {
                    bool turn = c.State == RainCharacter.StateLookDown ? c.TurnAfterLook : _rand.Next(0, 10) < 4;
                    c.TurnAfterLook = false;
                    c.State = RainCharacter.StateWalk;
                    c.Timer = 240 + _rand.Next(0, 360);
                    c.FrameTick = 0;
                    if (turn) c.Facing = -c.Facing;
                }
            }
        }

        // ------------------------------------------------------------------
        // Firefly nights: catching fireflies with a butterfly net
        // ------------------------------------------------------------------

        /// <summary>Where fireflies leave the net: the rim in the picture, or above the hand.</summary>
        private static PointF NetMouth(RainCharacter c)
        {
            CharacterFrame f = c.CurrentFrame;
            if (f != null && f.HasNet) return new PointF(c.X + f.NetRimX, c.Y + f.NetRimY);
            return new PointF(c.X + c.Facing * 30f, c.Y - 112f);
        }

        /// <summary>Lets every firefly in the character's net go.</summary>
        private void ReleaseNet(RainCharacter c, bool fading)
        {
            c.NetTarget = null;
            c.NetJar = null;
            if (c.NetFlies.Count == 0) return;
            if (Jars != null)
            {
                PointF m = NetMouth(c);
                Jars.ReleaseFlies(c.NetFlies, m.X, m.Y - 4f, fading);
            }
            c.NetFlies.Clear();
        }

        /// <summary>Walking along and a firefly is low and ahead: walk up to it and get the net out.</summary>
        private bool TryStartNet(RainCharacter c, int index)
        {
            if (Jars == null || FindFirefly == null || c.Sprites == null || !c.Sprites.HasNet) return false;
            if (c.NetCooldown > 0 || c.Partner != null || c.MeetWith != null || c.Leaving || !FirefliesActive || Jars.IsFading) return false;
            if (((int)_tick + index * 7) % 20 != 0) return false;
            int users = 0;
            foreach (RainCharacter o in _characters) if (o.InNetAction) users++;
            if (users >= MaxNetUsers) return false;

            // Within reach of a swing: up to ~170 px above the feet, mostly ahead
            Particle t = FindFirefly(c.X + c.Facing * 110f, c.Y - 95f, 230f, 75f);
            if (t == null) return false;
            if (_rand.Next(0, 3) == 0) { c.NetCooldown = 150; return false; }   // not this one
            c.NetTarget = t;
            c.State = RainCharacter.StateNetApproach;
            c.Timer = 220;
            return true;
        }

        private void EndNet(RainCharacter c, bool turn)
        {
            ReleaseNet(c, false);
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 300);
            c.FrameTick = 0;
            c.NetPhase = 0;
            c.NetCooldown = 600 + _rand.Next(0, 600);     // 10-20 s before the next try
            if (turn) c.Facing = -c.Facing;
        }

        private void StartNetRelease(RainCharacter c)
        {
            c.NetJar = null;
            c.State = RainCharacter.StateNetRelease;
            c.Timer = c.NetFlies.Count > 0 ? 70 : 50;
        }

        /// <summary>After a catch: take it to the nearest standing jar with room, or let it go.</summary>
        private void DecideAfterCatch(RainCharacter c)
        {
            FireflyJar j = Jars != null ? Jars.NearestJarWithRoom(c.X, c.Window, 900f) : null;
            if (j == null) { StartNetRelease(c); return; }
            c.NetJar = j;
            c.State = RainCharacter.StateNetCarry;
            c.Timer = 1500;
            c.FrameTick = 0;
        }

        private static void AnimateWalk(RainCharacter c)
        {
            if (++c.FrameTick >= WalkFrameTicks)
            {
                c.FrameTick = 0;
                c.Frame = (c.Frame + 1) % CharacterSprites.WalkFrames;
            }
        }

        /// <summary>The net's rim during the swing, sweeping from the middle picture to the end picture.</summary>
        private static PointF SwingRim(RainCharacter c, float p)
        {
            CharacterFrame a = c.Facing > 0 ? c.Sprites.NetSwingRight[1] : c.Sprites.NetSwingLeft[1];
            CharacterFrame b = c.Facing > 0 ? c.Sprites.NetSwingRight[2] : c.Sprites.NetSwingLeft[2];
            return new PointF(c.X + a.NetRimX + (b.NetRimX - a.NetRimX) * p, c.Y + a.NetRimY + (b.NetRimY - a.NetRimY) * p);
        }

        /// <summary>Net states on firefly nights. True if this frame's update for the character is done.</summary>
        private bool UpdateNet(RainCharacter c, float minX, float maxX)
        {
            if (!c.InNetAction)
            {
                // Put down (or dropped) with fireflies still in the net
                if (c.NetFlies.Count > 0 && c.State != RainCharacter.StateWave && c.State != RainCharacter.StateHeld && c.State != RainCharacter.StateFalling)
                {
                    if (Jars == null || !c.Sprites.HasNet) ReleaseNet(c, false);
                    else { DecideAfterCatch(c); return true; }
                }
                return false;
            }
            if (Jars == null || !c.Sprites.HasNet || !FirefliesActive) { EndNet(c, false); return true; }

            switch (c.State)
            {
                case RainCharacter.StateNetApproach:
                {
                    Particle t = c.NetTarget;
                    float up = t != null ? c.Y - t.Y : 0f;
                    if (t == null || t.IsFadingOut || c.Timer <= 0 || up < 15f || up > 240f) { EndNet(c, false); return true; }
                    float rel = t.X - c.X;
                    if (Math.Abs(rel) > 24f) c.Facing = rel > 0 ? 1 : -1;
                    float reach = Math.Abs(c.Sprites.NetSwingRight[1].NetRimX);
                    float ahead = (t.X - c.Facing * reach - c.X) * c.Facing;    // still to walk
                    bool atEdge = c.Facing > 0 ? c.X >= maxX : c.X <= minX;
                    if (ahead <= 2f || atEdge)
                    {
                        c.State = RainCharacter.StateNetAim;
                        c.Timer = 30 + _rand.Next(0, 20);
                        c.NetDodge = _rand.Next(0, 100) < 25;
                        return true;
                    }
                    MoveCharacterBy(c, c.Facing * Math.Min(ahead, WalkSpeed * 1.35f));
                    AnimateWalk(c);
                    return true;
                }
                case RainCharacter.StateNetAim:
                {
                    Particle t = c.NetTarget;
                    if (t != null && !t.IsFadingOut && Math.Abs(t.X - c.X) > 24f) c.Facing = t.X > c.X ? 1 : -1;
                    if (c.Timer <= 0)
                    {
                        c.State = RainCharacter.StateNetSwing;
                        c.NetPhase = 0;
                        c.NetCaughtThisSwing = 0;
                        c.Timer = NetSwingTicks * 3;
                    }
                    return true;
                }
                case RainCharacter.StateNetSwing:
                {
                    int elapsed = NetSwingTicks * 3 - c.Timer;
                    c.NetPhase = Math.Max(0, Math.Min(2, elapsed / NetSwingTicks));
                    if (elapsed >= NetSwingTicks)
                    {
                        PointF rim = SwingRim(c, Math.Min(1f, (elapsed - NetSwingTicks) / (float)(NetSwingTicks * 2 - 1)));
                        if (c.NetDodge)
                        {
                            // It saw the net coming and darts away
                            if (c.NetTarget != null && !c.NetTarget.IsFadingOut) FireflyRenderer.Startle(c.NetTarget, rim.X, rim.Y);
                            c.NetTarget = null;
                        }
                        else if (c.NetCaughtThisSwing < NetPerSwing && c.NetFlies.Count < NetCapacityChar)
                        {
                            int room = Math.Min(NetCapacityChar, c.NetFlies.Count + NetPerSwing - c.NetCaughtThisSwing);
                            c.NetCaughtThisSwing += Jars.CatchInto(c.NetFlies, room, rim.X, rim.Y, 42f);
                        }
                    }
                    if (c.Timer <= 0)
                    {
                        c.NetTarget = null;
                        if (c.NetCaughtThisSwing > 0) { c.State = RainCharacter.StateNetLook; c.Timer = 120 + _rand.Next(0, 60); }
                        else StartNetRelease(c);     // missed: holds the net up for a moment
                    }
                    return true;
                }
                case RainCharacter.StateNetLook:
                    if (c.Timer <= 0) DecideAfterCatch(c);
                    return true;
                case RainCharacter.StateNetCarry:
                {
                    FireflyJar j = c.NetJar;
                    if (!Jars.JarUsable(j, c.Window) || c.Timer <= 0) { StartNetRelease(c); return true; }
                    float reach = Math.Abs(c.Sprites.NetSwingRight[2].NetRimX);
                    float rel = j.X - c.X;
                    if (Math.Abs(rel) > reach + 20f) c.Facing = rel > 0 ? 1 : -1;
                    float d = (j.X - c.Facing * reach) - c.X;
                    float step = WalkSpeed * 1.2f;
                    if (Math.Abs(d) <= step + 0.5f)
                    {
                        MoveCharacterBy(c, d);
                        c.State = RainCharacter.StateNetEmpty;
                        c.NetPhase = 0;
                        c.Timer = 26;
                        return true;
                    }
                    MoveCharacterBy(c, Math.Sign(d) * step);
                    AnimateWalk(c);
                    return true;
                }
                case RainCharacter.StateNetEmpty:
                {
                    if (c.NetPhase == 9)
                    {
                        if (c.Timer <= 0) EndNet(c, _rand.Next(0, 2) == 0);   // done: walk on
                        return true;
                    }
                    if (!Jars.JarUsable(c.NetJar, c.Window))
                    {
                        if (c.NetFlies.Count > 0) StartNetRelease(c);
                        else EndNet(c, false);
                        return true;
                    }
                    if (c.Timer <= 0)
                    {
                        if (c.NetFlies.Count > 0)
                        {
                            JarFly f = c.NetFlies[c.NetFlies.Count - 1];
                            c.NetFlies.RemoveAt(c.NetFlies.Count - 1);
                            if (!Jars.PutInJar(c.NetJar, f)) { c.NetFlies.Add(f); StartNetRelease(c); return true; }
                            c.Timer = 16;
                        }
                        if (c.NetFlies.Count == 0) { c.NetPhase = 9; c.Timer = 40; }
                    }
                    return true;
                }
                case RainCharacter.StateNetRelease:
                    if (c.NetFlies.Count > 0 && c.Timer <= 45) ReleaseNet(c, false);
                    if (c.Timer <= 0) EndNet(c, false);
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Firefly nights: stopping at a standing jar
        // ------------------------------------------------------------------

        private const float JarWatchGap = 34f;    // character X to jar centre while watching (standing)
        private const float JarCrouchGap = 40f;   // the same when crouching (jar_look / crouch picture): knees clear of the jar

        private bool JarStanding(FireflyJar j, RainCharacter c)
        {
            return j != null && Jars != null && Jars.Jars.Contains(j) && !j.Grabbed && !j.Carried && !j.Falling && j.Alpha > 0.5f && j.Window == c.Window;
        }

        /// <summary>The other character watching (or walking up to) the same jar, or null.</summary>
        private RainCharacter OtherWatcher(RainCharacter c, FireflyJar j)
        {
            foreach (RainCharacter o in _characters)
            {
                if (o != c && !o.Leaving && o.State == RainCharacter.StateJarWatch && o.WatchJar == j) return o;
            }
            return null;
        }

        /// <summary>A standing jar right ahead: stop beside it and watch the fireflies (empty jar: walk on or turn away).</summary>
        private bool ReactToJar(RainCharacter c)
        {
            if (Jars == null) return false;
            if (c.LastJar != null && (!Jars.Jars.Contains(c.LastJar) || Math.Abs(c.LastJar.X - c.X) > 160f)) c.LastJar = null;
            foreach (FireflyJar j in Jars.Jars)
            {
                if (j == c.LastJar || !JarStanding(j, c)) continue;
                float ahead = (j.X - c.X) * c.Facing;
                if (ahead < 20f || ahead > 44f) continue;
                c.LastJar = j;
                if (j.Flies.Count == 0)
                {
                    if (_rand.Next(0, 2) == 0) { c.Facing = -c.Facing; return true; }   // nothing to see: turn back
                    return false;                                                       // or just walk past
                }
                RainCharacter other = OtherWatcher(c, j);
                int side;
                if (other != null)
                {
                    int count = 0;
                    foreach (RainCharacter o in _characters) if (o.State == RainCharacter.StateJarWatch && o.WatchJar == j) count++;
                    if (count >= 2) return false;
                    float otherSide = other.JarHeading ? other.JarSpotX - j.X : other.X - j.X;
                    side = otherSide >= 0f ? -1 : 1;           // the other side of the jar
                }
                else
                {
                    side = -c.Facing;                          // this side: just in front of the jar
                }
                c.WatchJar = j;
                c.State = RainCharacter.StateJarWatch;
                c.JarHeading = true;
                c.JarSpotX = j.X + side * (c.Sprites.HasJarLook ? JarCrouchGap : JarWatchGap);
                c.JarGreetTimer = 40 + _rand.Next(0, 30);
                c.Timer = 900;                                 // walking there; replaced on arrival
                return true;
            }
            return false;
        }

        private void EndJarWatch(RainCharacter c, bool turn)
        {
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 300);
            c.FrameTick = 0;
            c.WatchJar = null;
            c.JarHeading = false;
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdateJarWatch(RainCharacter c)
        {
            FireflyJar j = c.WatchJar;
            if (!JarStanding(j, c)) { EndJarWatch(c, false); return; }
            if (c.JarHeading)
            {
                float d = c.JarSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.JarHeading = false;
                    c.Facing = j.X >= c.X ? 1 : -1;
                    c.Timer = 240 + _rand.Next(0, 180);          // 4-7 s
                    RainCharacter o = OtherWatcher(c, j);
                    if (o != null && !o.JarHeading)
                    {
                        int t = 300 + _rand.Next(0, 180);           // together they stay a little longer
                        c.Timer = t;
                        o.Timer = Math.Max(o.Timer, t);
                    }
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) EndJarWatch(c, false);
                return;
            }
            if (j.Flies.Count == 0) { EndJarWatch(c, _rand.Next(0, 2) == 0); return; }   // they were let out

            // The fireflies inside answer the look with a flash together
            if (--c.JarGreetTimer <= 0)
            {
                Jars.GreetJar(j);
                c.JarGreetTimer = 150 + _rand.Next(0, 90);
            }
            if (c.Timer <= 0)
            {
                RainCharacter o = OtherWatcher(c, j);
                if (o == null && TryJarAction(c, j)) return;       // alone: sometimes move the jar or open it
                EndJarWatch(c, _rand.Next(0, 10) < 4);
                if (o != null && !o.JarHeading) o.Timer = Math.Min(o.Timer, 50 + _rand.Next(0, 60));   // the other one goes too
            }
        }

        // ------------------------------------------------------------------
        // Firefly nights: moving a jar somewhere else, opening a full one
        // ------------------------------------------------------------------

        /// <summary>After watching a jar alone: a full one is sometimes opened, any one is sometimes carried elsewhere.</summary>
        private bool TryJarAction(RainCharacter c, FireflyJar j)
        {
            if (Jars == null || c.JarActCooldown > 0 || !FirefliesActive || Jars.IsFading) return false;
            if (j.Flies.Count >= FireflyJarManager.JarCapacity && c.Sprites.HasJarOpen && _rand.Next(0, 2) == 0)
            {
                // Feels sorry for a full jar: lets a few out
                c.WatchJar = null;
                c.JarHeading = false;
                c.CarryJar = j;
                c.Facing = j.X >= c.X ? 1 : -1;
                MoveCharacterBy(c, (j.X - c.Facing * c.Sprites.JarOpenReach) - c.X);   // reach the lid
                c.State = RainCharacter.StateJarOpen;
                c.JarPhase = 0;
                c.Timer = 24;
                c.JarReleaseLeft = Math.Min(j.Flies.Count, 3 + _rand.Next(0, 3));
                return true;
            }
            bool netHeading = false;
            foreach (RainCharacter o in _characters) if (o.NetJar == j) netHeading = true;
            if (c.Sprites.HasJarCarry && j.Window == IntPtr.Zero && c.Window == IntPtr.Zero && !netHeading && _rand.Next(0, 10) < 3)
            {
                c.WatchJar = null;
                c.JarHeading = false;
                c.CarryJar = j;
                c.State = RainCharacter.StateJarPickup;
                c.Timer = 36;
                return true;
            }
            c.JarActCooldown = 600;
            return false;
        }

        /// <summary>Somewhere else on the taskbar, away from the other jars.</summary>
        private float PickJarDestination(RainCharacter c, int screenW)
        {
            float best = c.X + (c.X < screenW * 0.5f ? 350f : -350f);
            for (int tries = 0; tries < 8; tries++)
            {
                int dir = _rand.Next(0, 2) == 0 ? -1 : 1;
                float x = c.X + dir * (260f + (float)_rand.NextDouble() * 300f);
                if (x < 110f || x > screenW - 110f) continue;
                bool clear = true;
                foreach (FireflyJar o in Jars.Jars) if (o != c.CarryJar && Math.Abs(o.X - x) < 90f) clear = false;
                if (clear) return x;
            }
            return Math.Max(110f, Math.Min(screenW - 110f, best));
        }

        /// <summary>Carrying (or about to carry) a jar: put it back down in front of the feet.</summary>
        private void DropCarriedJar(RainCharacter c)
        {
            FireflyJar j = c.CarryJar;
            c.CarryJar = null;
            if (j == null || Jars == null || !j.Carried) return;
            float x = c.X + c.Facing * 24f;
            Jars.PutDownJar(j, x, c.Y, c.Window, c.WinOffsetX + (x - c.X));
        }

        private void EndJarAction(RainCharacter c, bool turn)
        {
            DropCarriedJar(c);
            c.CarryJar = null;
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 300);
            c.FrameTick = 0;
            c.JarPhase = 0;
            c.JarActCooldown = 1800 + _rand.Next(0, 1200);   // 30-50 s
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdateJarAction(RainCharacter c, int screenW)
        {
            FireflyJar j = c.CarryJar;
            if (Jars == null || j == null || !FirefliesActive || Jars.IsFading || !Jars.Jars.Contains(j) || j.Grabbed) { EndJarAction(c, false); return; }
            // Changed into an outfit without pictures for this: put the jar down and walk on
            bool carrying = c.State != RainCharacter.StateJarOpen;
            if (carrying ? !c.Sprites.HasJarCarry : !c.Sprites.HasJarOpen) { EndJarAction(c, false); return; }

            switch (c.State)
            {
                case RainCharacter.StateJarPickup:
                    if (j.Falling || j.Window != c.Window) { EndJarAction(c, false); return; }
                    if (c.Timer <= 0)
                    {
                        if (!Jars.PickUpJar(j)) { EndJarAction(c, false); return; }
                        c.State = RainCharacter.StateJarCarry;
                        c.JarPhase = 0;                        // stands up with it, smiling
                        c.Timer = 70;
                        c.JarTargetX = PickJarDestination(c, screenW);
                        c.Facing = c.JarTargetX >= c.X ? 1 : -1;
                        CharacterFrame pf = c.CurrentFrame;
                        if (pf != null && pf.HasJar) { j.X = c.X + pf.JarX; j.Y = c.Y + pf.JarY + FireflyJarManager.JarH * 0.5f; }
                    }
                    return;

                case RainCharacter.StateJarCarry:
                {
                    if (!j.Carried) { EndJarAction(c, false); return; }
                    if (c.JarPhase == 0)
                    {
                        if (c.Timer <= 0) { c.JarPhase = 1; c.Timer = 2000; c.FrameTick = 0; }
                    }
                    else
                    {
                        float d = c.JarTargetX - c.X;
                        if (Math.Abs(d) <= WalkSpeed + 0.5f || c.Timer <= 0)
                        {
                            // Put it down here
                            c.State = RainCharacter.StateJarPutDown;
                            c.JarPhase = 0;
                            c.Timer = 40;
                            float x = c.X + c.Facing * JarCrouchGap;
                            Jars.PutDownJar(j, x, c.Y, IntPtr.Zero, 0f);
                            return;
                        }
                        c.Facing = d > 0 ? 1 : -1;
                        MoveCharacterBy(c, c.Facing * WalkSpeed);
                    if (AutumnActive && c.NightMode) RustleGroundLeaves(c);
                        AnimateWalk(c);
                    }
                    // The jar goes along in their hands
                    CharacterFrame cf = c.CurrentFrame;
                    if (cf != null && cf.HasJar) { j.X = c.X + cf.JarX; j.Y = c.Y + cf.JarY + FireflyJarManager.JarH * 0.5f; }
                    return;
                }

                case RainCharacter.StateJarPutDown:
                    if (c.Timer <= 0)
                    {
                        // Look at it in its new place for a moment, then walk on
                        c.CarryJar = null;
                        c.State = RainCharacter.StateJarWatch;
                        c.WatchJar = j;
                        c.LastJar = j;
                        c.JarHeading = false;
                        c.Facing = j.X >= c.X ? 1 : -1;
                        c.Timer = 150;
                        c.JarGreetTimer = 30;
                        c.JarActCooldown = 1800 + _rand.Next(0, 1200);
                    }
                    return;

                case RainCharacter.StateJarOpen:
                    if (c.JarPhase == 0)
                    {
                        if (c.Timer <= 0)
                        {
                            if (c.JarReleaseLeft > 0 && Jars.ReleaseOneSwirling(j, -c.Facing))
                            {
                                c.JarReleaseLeft--;
                                c.Timer = 14;
                            }
                            else
                            {
                                c.JarPhase = 1;                // watch them fly away
                                c.Timer = 150 + _rand.Next(0, 60);
                            }
                        }
                    }
                    else if (c.Timer <= 0)
                    {
                        c.LastJar = j;
                        EndJarAction(c, _rand.Next(0, 2) == 0);
                    }
                    return;
            }
        }

        /// <summary>A lit jar next to a character throws its green light on them (strongest on the side facing it).</summary>
        private void DrawJarLight(Graphics g, RainCharacter c, CharacterFrame f, int x, int y)
        {
            if (Jars == null || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) return;
            float best = 0f;
            int side = 1;
            foreach (FireflyJar j in Jars.Jars)
            {
                if (j.Grabbed || j.Carried || j.Window != c.Window || Math.Abs(j.Y - c.Y) > 30f) continue;
                float dx = j.X - c.X, dist = Math.Abs(dx);
                if (dist > 110f) continue;
                float near = dist <= 40f ? 1f : 1f - (dist - 40f) / 70f;
                float v = near * Math.Min(1f, FireflyJarManager.JarLight(j) / 3f);
                if (v > best) { best = v; side = dx >= 0f ? 1 : -1; }
            }
            best *= c.Alpha;
            if (best < 0.03f) return;
            Bitmap lit = CharacterSprites.JarLitOverlay(f, side);
            if (lit == null) return;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = Math.Min(1f, best * 0.9f);
                ia.SetColorMatrix(cm);
                g.DrawImage(lit, new Rectangle(x, y, lit.Width, lit.Height), 0, 0, lit.Width, lit.Height, GraphicsUnit.Pixel, ia);
            }
        }

        /// <summary>Fireflies in the net: inside the net in the picture, or a drawn net when the pose has none.</summary>
        private static void DrawCharacterNet(Graphics g, RainCharacter c, CharacterFrame f, float hop)
        {
            bool carryNoNetImage = c.State == RainCharacter.StateNetCarry && !f.HasNet;
            if (c.NetFlies.Count == 0 && !carryNoNetImage) return;
            if (f.HasNet)
            {
                FireflyJarManager.DrawFliesInBag(g, c.X + f.NetBagX, c.Y + f.NetBagY + hop, c.NetFlies, c.Alpha);
                return;
            }
            if (c.State == RainCharacter.StateWave) return;
            bool held = c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling;
            float hx = c.X + c.Facing * (held ? 16f : 7f);
            float hy = c.Y + hop - (held ? 92f : 68f);
            FireflyJarManager.DrawNetAt(g, hx, hy, c.Facing, held ? -8f : -48f, 0.72f, c.NetFlies, c.Alpha, true);
        }

        // ------------------------------------------------------------------
        // Bus stops
        // ------------------------------------------------------------------

        public int BusStopCount { get { return _stops.Count; } }
        public IList<BusStop> BusStops { get { return _stops.AsReadOnly(); } }

        /// <summary>Puts a bus stop on the taskbar (at most 2). False if the limit is reached or the picture is missing.</summary>
        public bool AddBusStop(float x)
        {
            if (_fadingAll || _stops.Count >= MaxBusStops || BusStopSprite.Get() == null) return false;
            int w = _screenW > 0 ? _screenW : 1920;
            if (x < 0f) x = w * (_stops.Count == 0 ? 0.36f : 0.7f);
            BusStopSprite sp = BusStopSprite.Get();
            BusStop s = new BusStop();
            s.X = Math.Max(-sp.RoofLeft + 10f, Math.Min(w - sp.RoofRight - 10f, x));
            s.Y = _floorY;
            _stops.Add(s);
            return true;
        }

        public BusStop HitBusStop(float x, float y)
        {
            BusStopSprite sp = BusStopSprite.Get();
            if (sp == null) return null;
            for (int i = _stops.Count - 1; i >= 0; i--)
            {
                BusStop s = _stops[i];
                if (x >= s.X + sp.RoofLeft && x <= s.X + sp.RoofRight && y >= s.Y + sp.RoofTop && y <= s.Y + 4f) return s;
            }
            return null;
        }

        /// <summary>Right-click: removes the bus stop; anyone sheltering in it walks on.</summary>
        public void RemoveBusStop(BusStop s)
        {
            if (s == null) return;
            EvictStop(s);
            _stops.Remove(s);
            if (_dragStop == s) _dragStop = null;
        }

        private void EvictStop(BusStop s)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter c = _characters[i];
                if (c.Shelter != s) continue;
                bool wasIn = c.InShelter;
                LeaveShelter(c);
                if (wasIn) { c.State = RainCharacter.StateWalk; c.Timer = 240; }
            }
        }

        private void LeaveShelter(RainCharacter c)
        {
            if (c.Shelter != null) c.Shelter.ClearSeat(c);
            c.Shelter = null;
            c.Seat = -1;
            c.ShelterHeading = false;
            c.ShelterSit = false;
            c.ShelterLeaving = false;
        }

        private static float StopSeatX(BusStop s, int seat)
        {
            BusStopSprite sp = BusStopSprite.Get();
            if (sp == null || seat < 0) return s.X;
            return s.X + sp.SeatX[Math.Min(seat, sp.SeatX.Length - 1)];
        }

        /// <summary>
        /// Walking past a bus stop: sometimes go in to shelter. A planned seat is reserved straight away
        /// (two seats for a pair). Returns true when they head for the stop.
        /// </summary>
        private bool TryShelter(RainCharacter c)
        {
            BusStopSprite sp = BusStopSprite.Get();
            if (sp == null || c.Shelter != null) return false;
            for (int i = 0; i < _stops.Count; i++)
            {
                BusStop s = _stops[i];
                if (s == c.LastStop || s.Grabbed || s.Falling || s.Window != c.Window) continue;
                if (c.X < s.X + sp.BenchLeft - 20f || c.X > s.X + sp.BenchRight + 20f) continue;
                c.LastStop = s;
                if (c.Partner != null && c.Partner.LastStop != s) c.Partner.LastStop = s;
                if (_rand.Next(0, 100) >= 55) return false;   // walks on this time

                RainCharacter partner = (c.Partner != null && c.IsLeader) ? c.Partner : null;
                int free = (s.Seats[0] == null ? 1 : 0) + (s.Seats[1] == null ? 1 : 0);
                bool sit = c.Sprites.HasSit && _rand.Next(0, 100) < 60 && free >= (partner != null ? 2 : 1);
                if (partner != null && !partner.Sprites.HasSit) sit = false;

                c.Shelter = s;
                c.ShelterHeading = true;
                c.ShelterSit = sit;
                if (sit)
                {
                    // A pair takes both seats; the boy (leader) on the far side in his walking direction
                    int mine = partner != null ? (c.Facing > 0 ? 1 : 0) : s.FreeSeat();
                    if (partner == null && free == 2) mine = _rand.Next(0, 2);
                    c.Seat = mine;
                    s.Seats[mine] = c;
                    c.ShelterTargetX = StopSeatX(s, mine);
                    if (partner != null)
                    {
                        int other = 1 - mine;
                        partner.Seat = other;
                        s.Seats[other] = partner;
                        partner.Shelter = s;
                    }
                }
                else
                {
                    float lo = s.X + sp.BenchLeft + 10f, hi = s.X + sp.BenchRight - 10f;
                    c.ShelterTargetX = Math.Max(lo, Math.Min(hi, c.X + c.Facing * (30f + (float)_rand.NextDouble() * 50f)));
                    if (partner != null) { partner.Shelter = s; partner.Seat = -1; }
                }
                return true;
            }
            return false;
        }

        /// <summary>At the stop: close the umbrella (side pose), sit or stand for a while, then open it and walk on.</summary>
        private void UpdateShelterState(RainCharacter c)
        {
            if (c.Shelter == null || !_stops.Contains(c.Shelter))
            {
                LeaveShelter(c);
                c.State = RainCharacter.StateWalk;
                c.Timer = 240;
                return;
            }
            if (c.Timer > 0) return;

            if (c.State == RainCharacter.StateShelterSide && !c.ShelterLeaving)
            {
                if (c.ShelterSit && c.Seat >= 0)
                {
                    c.State = RainCharacter.StateSit;
                    c.Timer = 300 + _rand.Next(0, 300);      // 5-10 s
                }
                else
                {
                    c.State = RainCharacter.StateShelterFront;
                    c.Timer = 300 + _rand.Next(0, 250);
                }
            }
            else if (c.State == RainCharacter.StateSit || c.State == RainCharacter.StateShelterFront)
            {
                c.State = RainCharacter.StateShelterSide;   // stands up, opens the umbrella
                c.ShelterLeaving = true;
                c.Facing = _rand.Next(0, 2) == 0 ? -1 : 1;
                c.Timer = 40;
            }
            else
            {
                BusStop s = c.Shelter;
                LeaveShelter(c);
                if (c.Partner != null) { c.Partner.Shelter = null; s.ClearSeat(c.Partner); c.Partner.Seat = -1; }
                c.LastStop = s;
                c.State = RainCharacter.StateWalk;
                c.Timer = 300 + _rand.Next(0, 300);
            }
        }

        private void PlaceBusStop(BusStop s, WindowManager winMgr)
        {
            BusStopSprite sp = BusStopSprite.Get();
            s.Grabbed = false;
            s.Window = IntPtr.Zero;
            s.Vy = 0f;
            if (winMgr != null && sp != null)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    Rectangle r = windows[w].Bounds;
                    if (s.X + sp.BenchLeft >= r.Left && s.X + sp.BenchRight <= r.Right && s.Y >= r.Top - 50 && s.Y <= r.Top + 25)
                    {
                        s.Y = r.Top;
                        s.Window = windows[w].Handle;
                        s.WinOffsetX = s.X - r.Left;
                        s.Falling = false;
                        return;
                    }
                }
            }
            if (s.Y >= _floorY - 45) { s.Y = _floorY; s.Falling = false; return; }
            s.Falling = true;
            s.PrevY = s.Y;
        }

        private void UpdateBusStops(WindowManager winMgr)
        {
            for (int i = _stops.Count - 1; i >= 0; i--)
            {
                BusStop s = _stops[i];
                if (_fadingAll)
                {
                    s.Alpha -= 0.03f;
                    if (s.Alpha <= 0f) { EvictStop(s); _stops.RemoveAt(i); continue; }
                }
                if (s.Grabbed) continue;

                if (s.Window != IntPtr.Zero)
                {
                    Rectangle r;
                    bool moved;
                    if (winMgr != null && winMgr.TryGetWindowCurrentBounds(s.Window, out r, out moved))
                    {
                        s.X = r.Left + s.WinOffsetX;
                        s.Y = r.Top;
                    }
                    else
                    {
                        EvictStop(s);
                        s.Window = IntPtr.Zero;
                        s.Falling = true;
                        s.PrevY = s.Y;
                    }
                }
                else if (s.Falling)
                {
                    s.PrevY = s.Y;
                    s.Vy = Math.Min(16f, s.Vy + 0.9f);
                    s.Y += s.Vy;
                    if (s.Y >= _floorY)
                    {
                        s.Y = _floorY; s.Falling = false; s.Vy = 0f;
                        for (int k = 0; k < 6; k++) AddRipple(s.X + (k - 2.5f) * 30f, SurfaceY(s.X), 14f);
                    }
                }
            }
        }

        private void DrawBusStops(Graphics g)
        {
            BusStopSprite sp = _stops.Count > 0 ? BusStopSprite.Get() : null;
            if (sp == null) return;
            for (int i = 0; i < _stops.Count; i++)
            {
                BusStop s = _stops[i];
                int x = (int)Math.Round(s.X - sp.OffsetX);
                int y = (int)Math.Round(s.Y - sp.OffsetY);
                if (s.Alpha >= 0.99f)
                {
                    g.DrawImage(sp.Image, x, y, sp.Image.Width, sp.Image.Height);
                }
                else
                {
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix33 = Math.Max(0f, s.Alpha);
                        ia.SetColorMatrix(cm);
                        g.DrawImage(sp.Image, new Rectangle(x, y, sp.Image.Width, sp.Image.Height), 0, 0, sp.Image.Width, sp.Image.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
        }

        private static void MoveCharacterBy(RainCharacter c, float dx)
        {
            c.X += dx;
            if (c.Window != IntPtr.Zero) c.WinOffsetX += dx;
        }

        /// <summary>A standing bucket right ahead: stop and look into it, or turn away from it.</summary>
        private bool ReactToBucket(RainCharacter c)
        {
            for (int i = 0; i < _buckets.Count; i++)
            {
                PlacedBucket b = _buckets[i];
                if (b == c.LastBucket || b.Grabbed || b.Falling || b.Window != IntPtr.Zero) continue;
                float ahead = (b.X - c.X) * c.Facing;
                if (ahead < 22f || ahead > 46f) continue;
                c.LastBucket = b;
                if (_rand.Next(0, 2) == 0)
                {
                    c.State = RainCharacter.StateLookDown;
                    c.Timer = 120 + _rand.Next(0, 70);
                    c.TurnAfterLook = true;
                }
                else
                {
                    c.Facing = -c.Facing;
                }
                return true;
            }
            return false;
        }

        /// <summary>The schoolgirl and schoolboy walking towards each other: stop face to face.</summary>
        private bool TryMeet(RainCharacter c)
        {
            if (c.MeetCooldown > 0 || c.Partner != null || c.MeetWith != null || c.Shelter != null) return false;
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o == c || o.Kind == c.Kind || o.Leaving || o.Partner != null || o.MeetWith != null || o.MeetCooldown > 0 || o.Shelter != null) continue;
                if (o.State != RainCharacter.StateWalk || o.Window != c.Window) continue;
                float gap = (o.X - c.X) * c.Facing;
                if (gap <= 0f || gap > 78f || o.Facing == c.Facing) continue;

                c.MeetWith = o; o.MeetWith = c;
                c.State = RainCharacter.StateMeet; o.State = RainCharacter.StateMeet;
                c.Timer = 110; o.Timer = 110;
                c.Facing = o.X > c.X ? 1 : -1;
                o.Facing = -c.Facing;
                return true;
            }
            return false;
        }

        private void DrawHeart(Graphics g, float x, float y, float size, float alpha)
        {
            using (SolidBrush hb = new SolidBrush(Color.FromArgb((int)(230 * alpha), 255, 105, 140)))
            {
                float r = size * 0.5f;
                g.FillEllipse(hb, x - size, y - r, size, size);
                g.FillEllipse(hb, x, y - r, size, size);
                g.FillPolygon(hb, new PointF[] { new PointF(x - size + 0.4f, y + 0.6f), new PointF(x + size - 0.4f, y + 0.6f), new PointF(x, y + size * 1.15f) });
            }
        }

        public void DrawCharacters(Graphics g)
        {
            if (_characters.Count == 0) return;
            InterpolationMode oldMode = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;

            // Followers first so the shared umbrella is drawn over them
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < _characters.Count; i++)
                {
                    RainCharacter c = _characters[i];
                    if ((pass == 0) == c.IsLeader) continue;
                    // Dry-mode active petting & 4-frame nekojarashi render in DrawPostCat so hand/feather stay crisp in front of cat
                    if (c.NightMode && c.State == RainCharacter.StateCatPet && !c.CatHeading && c.CatPhase == 0) continue;
                    if (c.NightMode && c.State == RainCharacter.StateCatPlay && !c.CatHeading && c.Sprites != null && c.Sprites.HasCatPlay) continue;
                    CharacterFrame f = c.CurrentFrame;
                    if (f == null || c.Alpha <= 0.01f) continue;

                    float hop = 0f;
                    if (c.State == RainCharacter.StateWave && (c.NightMode ? !c.Sprites.HasWaveNoUmbrella : !c.Sprites.HasWave))
                    {
                        hop = -Math.Abs((float)Math.Sin(c.Timer * 0.22f)) * 7f;  // little happy hops until a wave image exists
                    }
                    else if (c.State == RainCharacter.StatePlowReact && c.PlowPhase == 0)
                    {
                        float pt = Math.Max(0f, Math.Min(1f, c.PlowHopTick / 24f));
                        hop = -(float)Math.Sin(pt * Math.PI) * 18f;
                    }
                    else if (c.State == RainCharacter.StateLeafJump && c.LeafJumpPhase == 1)
                    {
                        float pt = Math.Max(0f, Math.Min(1f, c.LeafJumpTick / 28f));
                        hop = -(float)Math.Sin(pt * Math.PI) * 34f;
                    }
                    else if (c.State == RainCharacter.StateBlowerReact)
                    {
                        hop = -(float)Math.Abs(Math.Sin(_tick * 0.45f)) * 2.5f;
                    }
                    else if (c.State == RainCharacter.StateLeafToss && c.LeafTossPhase == 2)
                    {
                        float tt = Math.Max(0f, Math.Min(1f, (26 - c.Timer) / 26f));
                        hop = -(float)Math.Sin(tt * Math.PI) * 8f;
                    }
                    else if (c.State == RainCharacter.StatePetalToss && c.PetalTossPhase == 2)
                    {
                        float tt = Math.Max(0f, Math.Min(1f, (24 - c.Timer) / 24f));
                        hop = -(float)Math.Sin(tt * Math.PI) * 8f;
                    }
                    int x = (int)Math.Round(c.X - f.OffsetX);
                    int y = (int)Math.Round(c.Y - f.OffsetY + hop);
                    Bitmap img = CharacterLooks.ImageFor(c, f) ?? f.Image;

                    if (SakuraActive && c.NightMode)
                    {
                        DrawCharacterSakuraHeldBehind(g, c, f, x, y);
                    }
                    if (c.NightMode && c.State == RainCharacter.StateCatPlay && (c.Sprites == null || !c.Sprites.HasCatPlay))
                    {
                        DrawCharacterCatHeldBehind(g, c, f, x, y);
                    }

                    if (c.Alpha >= 0.99f)
                    {
                        g.DrawImage(img, x, y, img.Width, img.Height);
                    }
                    else
                    {
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ColorMatrix cm = new ColorMatrix();
                            cm.Matrix33 = c.Alpha;
                            ia.SetColorMatrix(cm);
                            g.DrawImage(img, new Rectangle(x, y, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                        }
                    }

                    CharacterLooks.DrawHat(g, c, f, x, y, c.Alpha);

                    if (FirefliesActive && c.NightMode)
                    {
                        DrawJarLight(g, c, f, x, y);
                        if (c.CarryJar != null && c.CarryJar.Carried && f.HasJar)
                            FireflyJarManager.DrawFliesInHeldJar(g, c.X + f.JarX, c.Y + f.JarY + hop, c.CarryJar.Flies, c.Alpha);
                        DrawCharacterNet(g, c, f, hop);
                    }
                    else if (SnowActive && c.NightMode)
                    {
                        DrawTreeLight(g, c, f, x, y);
                    }
                    else if (SakuraActive && c.NightMode)
                    {
                        DrawLanternLight(g, c, f, x, y);
                    }

                    // A small heart rises when clicked, and between the two when they meet
                    if (c.State == RainCharacter.StateWave)
                    {
                        float t = 1f - c.Timer / 100f;
                        DrawHeart(g, c.X + c.Facing * 14f, c.Y - f.OffsetY + 52f - t * 26f, 6f, Math.Min(1f, (1f - t) * 2f) * c.Alpha);
                    }
                    else if (c.State == RainCharacter.StateSit && c.Kind == "girl" && c.Shelter != null)
                    {
                        RainCharacter other = c.Shelter.Seats[c.Seat == 0 ? 1 : 0];
                        if (other != null && other.Kind == "boy" && other.State == RainCharacter.StateSit)
                        {
                            float mx = (c.X + other.X) * 0.5f;
                            float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                            DrawHeart(g, mx, c.Y - f.OffsetY + 30f + bob, 6f, 0.85f * c.Alpha);
                        }
                    }
                    else if (c.State == RainCharacter.StateJarWatch && !c.JarHeading && c.Kind == "girl" && c.WatchJar != null)
                    {
                        // The two of them watching the same jar
                        RainCharacter other = OtherWatcher(c, c.WatchJar);
                        if (other != null && other.Kind == "boy" && !other.JarHeading)
                        {
                            float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                            DrawHeart(g, c.WatchJar.X, c.Y - f.OffsetY + 26f + bob, 6f, 0.85f * c.Alpha);
                        }
                    }
                    else if (c.State == RainCharacter.StateMeet && c.MeetWith != null && c.Kind == "girl")
                    {
                        float mx = (c.X + c.MeetWith.X) * 0.5f;
                        float t = 1f - c.Timer / 110f;
                        DrawHeart(g, mx, c.Y - f.OffsetY + 46f - t * 18f, 6.5f, Math.Min(1f, (1f - t) * 2.5f) * c.Alpha);
                    }
                    if (SnowActive && c.NightMode)
                    {
                        DrawCharacterSnowIndicators(g, c, f, hop);
                    }
                    if (AutumnActive && c.NightMode)
                    {
                        DrawCharacterAutumnIndicators(g, c, f, x, y, hop);
                    }
                    if (SakuraActive && c.NightMode)
                    {
                        DrawCharacterSakuraIndicators(g, c, f, x, y, hop);
                    }
                    if (c.InCatAction && !(c.State == RainCharacter.StateCatPet && !c.CatHeading && c.CatPhase == 0) &&
                        !(c.State == RainCharacter.StateCatPlay && !c.CatHeading && c.Sprites != null && c.Sprites.HasCatPlay))
                    {
                        DrawCharacterCatIndicators(g, c, f, x, y, hop);
                    }
                }
            }
            if (SnowActive) DrawSnowFx(g);
            if (AutumnActive) DrawAutumnFx(g);
            if (SakuraActive) DrawSakuraFx(g);
            g.InterpolationMode = oldMode;
        }

        /// <summary>
        /// Draws active petting and 4-frame nekojarashi characters AFTER CatManager.Draw so the character's animated
        /// petting hand and dangling pink feather stay crisp in front of the cat while their body stays planted.
        /// </summary>
        public void DrawPostCat(Graphics g)
        {
            if (_characters.Count == 0) return;
            InterpolationMode oldMode = g.InterpolationMode;

            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter c = _characters[i];
                if (c.Alpha <= 0.01f || c.CatHeading) continue;

                bool isPet = (c.State == RainCharacter.StateCatPet && c.CatPhase == 0);
                bool isPlaySprite = (c.NightMode && c.State == RainCharacter.StateCatPlay && c.Sprites != null && c.Sprites.HasCatPlay);
                if (!isPet && !isPlaySprite) continue;

                // 1. Dry mode: draw the character firmly planted (ONLY the 4-frame sprites animate!)
                if (c.NightMode)
                {
                    CharacterFrame f = c.CurrentFrame;
                    if (f != null)
                    {
                        Bitmap img = CharacterLooks.ImageFor(c, f) ?? f.Image;
                        int x = (int)Math.Round(c.X - f.OffsetX);
                        int y = (int)Math.Round(c.Y - f.OffsetY);

                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        if (c.Alpha >= 0.99f)
                        {
                            g.DrawImage(img, x, y, img.Width, img.Height);
                        }
                        else
                        {
                            using (ImageAttributes ia = new ImageAttributes())
                            {
                                ColorMatrix cm = new ColorMatrix();
                                cm.Matrix33 = c.Alpha;
                                ia.SetColorMatrix(cm);
                                g.DrawImage(img, new Rectangle(x, y, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, ia);
                            }
                        }

                        CharacterLooks.DrawHat(g, c, f, x, y, c.Alpha);
                        if (SnowActive) DrawTreeLight(g, c, f, x, y);
                        else if (SakuraActive) DrawLanternLight(g, c, f, x, y);
                    }
                }

                // 2. Clean, subtle floating pink heart during petting (no distracting lines over cat's head)
                if (isPet)
                {
                    float catX = (Cat != null && Cat.HasCat) ? Cat.CatX : (c.X + c.Facing * 47f);
                    float catY = (Cat != null && Cat.HasCat) ? Cat.CatY : c.Y;
                    float bob = (float)Math.Sin(_tick * 0.07f) * 2.5f;
                    bool sleeping = Cat != null && Cat.IsCatSleeping;
                    float heartY = sleeping ? (catY - 56f) : (catY - 76f);
                    DrawHeart(g, (c.X + catX) * 0.5f + c.Facing * 6f, heartY + bob, 6.0f, 0.88f * c.Alpha);
                }
            }

            g.InterpolationMode = oldMode;
        }
        // ------------------------------------------------------------------
        // Leaving rain / rainbow
        // ------------------------------------------------------------------

        public void InitWeather(EffectType weather)
        {
            NightMode = (weather != EffectType.Rain);
            FirefliesActive = (weather == EffectType.Fireflies);
            SnowActive = (weather == EffectType.Snow);
            AutumnActive = (weather == EffectType.AutumnLeaves);
            SakuraActive = (weather == EffectType.Sakura);
        }

        private void ClearFireflyActivity(RainCharacter c, bool fading)
        {
            if (c == null) return;
            ReleaseNet(c, fading);
            DropCarriedJar(c);
            c.WatchJar = null;
            c.LastJar = null;
            c.JarHeading = false;
            if (c.InNetAction || c.InJarAction || c.State == RainCharacter.StateJarWatch)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
                c.NetPhase = 0;
            }
        }

        private void SyncCharacterWeather(RainCharacter c, bool nightMode)
        {
            if (c == null || c.NightMode == nightMode) return;
            c.NightMode = nightMode;
            CharacterSpriteSet dressed = CharacterSprites.ForLook(c.Kind, c.Look, nightMode);
            if (dressed != null) c.Sprites = dressed;
            if (c.State == RainCharacter.StateRainbow)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
            if (nightMode && (c.InShelter || c.Shelter != null)) LeaveShelter(c);
            if (c.InCatAction) ClearCatActivity(c);
        }

        public void SetWeather(EffectType oldWeather, EffectType newWeather)
        {
            bool isRain = (newWeather == EffectType.Rain);
            bool isFireflies = (newWeather == EffectType.Fireflies);
            bool isSnow = (newWeather == EffectType.Snow);
            bool isAutumn = (newWeather == EffectType.AutumnLeaves);
            bool isSakura = (newWeather == EffectType.Sakura);
            NightMode = !isRain;
            FirefliesActive = isFireflies;
            SnowActive = isSnow;
            AutumnActive = isAutumn;
            SakuraActive = isSakura;

            if (oldWeather == EffectType.Snow && !isSnow)
            {
                ClearAllSnowActivity();
            }
            if (oldWeather == EffectType.AutumnLeaves && !isAutumn)
            {
                ClearAllAutumnActivity();
            }
            if (oldWeather == EffectType.Sakura && !isSakura)
            {
                ClearAllSakuraActivity();
            }

            if (oldWeather == EffectType.Rain && !isRain)
            {
                CancelTool();
                _fadingAll = true;
                _rainbowFrame = 0;
                for (int i = 0; i < _characters.Count; i++)
                {
                    RainCharacter c = _characters[i];
                    LeaveShelter(c);
                    c.LastBucket = null;
                    if (c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling)
                    {
                        SyncCharacterWeather(c, true);
                    }
                }
            }
            else if (oldWeather != EffectType.Rain && isRain)
            {
                StopFadingAll();
                for (int i = 0; i < _characters.Count; i++)
                {
                    RainCharacter c = _characters[i];
                    ClearFireflyActivity(c, true);
                    SyncCharacterWeather(c, false);
                }
            }
            else if (oldWeather == EffectType.Fireflies && !isFireflies)
            {
                for (int i = 0; i < _characters.Count; i++)
                {
                    ClearFireflyActivity(_characters[i], true);
                }
            }
        }

        public void StartFadingAll()
        {
            CancelTool();
            _fadingAll = true;
            _rainbowFrame = NightMode ? -1 : 0;
            foreach (RainCharacter c in _characters) ClearFireflyActivity(c, true);
        }

        public void StopFadingAll()
        {
            _fadingAll = false;
            _rainbowFrame = -1;
            for (int i = 0; i < _buckets.Count; i++) _buckets[i].Alpha = 1f;
            for (int i = 0; i < _stops.Count; i++) _stops[i].Alpha = 1f;
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter c = _characters[i];
                if (c.State == RainCharacter.StateRainbow) { c.State = RainCharacter.StateWalk; c.Timer = 240; }
            }
        }

        // ------------------------------------------------------------------
        // Placed buckets
        // ------------------------------------------------------------------

        /// <summary>Puts a new bucket on the taskbar. Returns false when the limit is reached.</summary>
        public bool AddPlacedBucket(float x)
        {
            if (_buckets.Count >= MaxPlacedBuckets || _fadingAll) return false;
            PlacedBucket b = new PlacedBucket();
            int w = _screenW > 0 ? _screenW : 1920;
            if (x < 0f) x = w * (0.22f + _buckets.Count * 0.13f);   // spread new buckets along the taskbar
            b.X = Math.Max(30f, Math.Min(w - 30f, x));
            b.Y = _floorY;
            _buckets.Add(b);
            return true;
        }

        public PlacedBucket HitBucket(float x, float y)
        {
            for (int i = _buckets.Count - 1; i >= 0; i--)
            {
                PlacedBucket b = _buckets[i];
                RectangleF r = new RectangleF(b.X - 22f, b.Y - 52f, 44f, 56f);
                if (r.Contains(x, y)) return b;
            }
            return null;
        }

        /// <summary>Right-click: pours the bucket out, or removes it if it is already empty.</summary>
        public void EmptyOrRemoveBucket(PlacedBucket b)
        {
            if (b == null) return;
            if (b.Water > 0.5f)
            {
                int n = (int)(b.Water / 2f) + 4;
                for (int k = 0; k < n; k++)
                {
                    float side = _rand.Next(0, 2) == 0 ? -1f : 1f;
                    SpawnDrop(b.X + side * 14f, b.Y - 30f, side * (1.5f + (float)_rand.NextDouble() * 3f),
                        -(1f + (float)_rand.NextDouble() * 3f), b.Water / n * 0.35f);
                }
                b.Water = 0f;
            }
            else
            {
                _buckets.Remove(b);
                for (int k = 0; k < 6; k++) AddRipple(b.X + (k - 2.5f) * 6f, SurfaceY(b.X), 10f);
            }
        }

        private void PlaceBucket(PlacedBucket b, WindowManager winMgr)
        {
            b.Grabbed = false;
            b.Tilt = 0f;
            b.Window = IntPtr.Zero;
            b.Vy = 0f;
            if (winMgr != null)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    Rectangle r = windows[w].Bounds;
                    if (b.X >= r.Left + 10 && b.X <= r.Right - 10 && b.Y >= r.Top - 40 && b.Y <= r.Top + 20)
                    {
                        b.Y = r.Top;
                        b.Window = windows[w].Handle;
                        b.WinOffsetX = b.X - r.Left;
                        b.Falling = false;
                        return;
                    }
                }
            }
            if (b.Y >= _floorY - 40) { b.Y = _floorY; b.Falling = false; return; }
            b.Falling = true;
            b.PrevY = b.Y;
        }

        // ------------------------------------------------------------------
        // Character mouse interaction (all seasons)
        // ------------------------------------------------------------------

        public bool BeginCharacterInteract(float x, float y)
        {
            CancelCharacterInteract();
            RainCharacter ch = HitCharacter(x, y);
            if (ch == null) return false;
            if (NightMode && !ch.NightMode) SyncCharacterWeather(ch, true);
            _dragChar = ch;
            _charDragging = false;
            _pressX = x; _pressY = y; _prevCharX = x;
            ch.GrabOffsetX = x - ch.X;
            ch.GrabOffsetY = y - ch.Y;
            return true;
        }

        public void MoveCharacterInteract(float x, float y)
        {
            if (_dragChar == null) return;
            float dx = x - _prevCharX;
            _prevCharX = x;
            if (!_charDragging && (Math.Abs(x - _pressX) > 6f || Math.Abs(y - _pressY) > 6f))
            {
                _charDragging = true;
                Unpair(_dragChar);
                LeaveShelter(_dragChar);
                _dragChar.Window = IntPtr.Zero;
                if (_dragChar.InNetAction) _dragChar.NetCooldown = 600 + _rand.Next(0, 400);
                _dragChar.NetTarget = null;
                _dragChar.NetJar = null;
                DropCarriedJar(_dragChar);
                if (_dragChar.InJarAction) _dragChar.JarActCooldown = 1200;
                ClearSnowActivity(_dragChar);
                ClearAutumnActivity(_dragChar);
                ClearSakuraActivity(_dragChar);
                ClearCatActivity(_dragChar);
                if (NightMode && !_dragChar.NightMode) SyncCharacterWeather(_dragChar, true);
                _dragChar.State = RainCharacter.StateHeld;
            }
            if (_charDragging)
            {
                _dragChar.X = x - _dragChar.GrabOffsetX;
                _dragChar.Y = y - _dragChar.GrabOffsetY;
                if (Math.Abs(dx) > 1.5f) _dragChar.Facing = dx > 0 ? 1 : -1;
            }
        }

        public void EndCharacterInteract(float x, float y, WindowManager winMgr)
        {
            if (_dragChar == null) return;
            MoveCharacterInteract(x, y);
            if (_charDragging) PlaceCharacter(_dragChar, winMgr);
            else if (!_dragChar.Leaving) StartWave(_dragChar);
            _dragChar = null;
            _charDragging = false;
        }

        public void CancelCharacterInteract()
        {
            if (_dragChar != null)
            {
                if (_charDragging)
                {
                    _dragChar.State = _dragChar.Y < _floorY - 2f ? RainCharacter.StateFalling : RainCharacter.StateIdle;
                    _dragChar.PrevY = _dragChar.Y;
                    _dragChar.Timer = 60;
                }
                _dragChar = null;
                _charDragging = false;
            }
        }

        /// <summary>Moves a dragged character to another monitor's manager during any season (never blocked by rain fading).</summary>
        public bool TransferCharacterDragTo(RainManager dst, float dstX, float dstY)
        {
            if (dst == null || dst == this || _dragChar == null || !_charDragging) return false;
            RainCharacter c = _dragChar;
            _characters.Remove(c);
            _dragChar = null;
            _charDragging = false;

            c.Window = IntPtr.Zero;
            c.LastBucket = null;
            ClearSnowActivity(c);
            ClearAutumnActivity(c);
            c.HeadLeafTimer = 0;
            ClearSakuraActivity(c);
            c.HeadPetalTimer = 0;
            ClearCatActivity(c);
            c.X = dstX - c.GrabOffsetX;
            c.Y = dstY - c.GrabOffsetY;
            dst.SyncCharacterWeather(c, dst.NightMode);
            dst._characters.Add(c);
            dst._dragChar = c;
            dst._charDragging = true;
            dst._pressX = dstX; dst._pressY = dstY; dst._prevCharX = dstX;
            return true;
        }

        // ------------------------------------------------------------------
        // Tools (mouse hook)
        // ------------------------------------------------------------------

        /// <summary>Left button pressed. Returns true if something started (bucket drag, pour, mop).</summary>
        public bool BeginTool(RainTool tool, float x, float y, WindowManager winMgr)
        {
            CancelTool();
            if (_fadingAll) return false;
            _toolX = x; _toolY = y; _prevToolX = x;

            if (tool == RainTool.Hand)
            {
                PlacedBucket b = HitBucket(x, y);
                if (b == null)
                {
                    BusStop st = HitBusStop(x, y);
                    if (st == null) return false;
                    EvictStop(st);
                    _dragStop = st;
                    st.Grabbed = true;
                    st.Falling = false;
                    st.Window = IntPtr.Zero;
                    st.GrabOffsetX = x - st.X;
                    st.GrabOffsetY = y - st.Y;
                    return true;
                }
                _dragBucket = b;
                b.Grabbed = true;
                b.Falling = false;
                b.Window = IntPtr.Zero;
                b.GrabOffsetX = x - b.X;
                b.GrabOffsetY = y - b.Y;
                _dragVx = 0f;
                return true;
            }
            if (tool == RainTool.Bucket || tool == RainTool.Mop)
            {
                _activeTool = tool;
                _toolDown = true;
                return true;
            }
            return false;
        }

        public void MoveTool(float x, float y, WindowManager winMgr)
        {
            float dx = x - _prevToolX;
            _prevToolX = x;
            _toolX = x;
            _toolY = y;
            if (Math.Abs(dx) > 1.5f) _facing = dx > 0 ? 1 : -1;

            if (_dragBucket != null)
            {
                _dragBucket.X = x - _dragBucket.GrabOffsetX;
                _dragBucket.Y = y - _dragBucket.GrabOffsetY;
                _dragVx = _dragVx * 0.6f + dx * 0.4f;
            }

            if (_dragStop != null)
            {
                _dragStop.X = x - _dragStop.GrabOffsetX;
                _dragStop.Y = y - _dragStop.GrabOffsetY;
            }
        }

        /// <summary>True while a standing bucket or bus stop is being dragged (can move to another monitor).</summary>
        public bool HasTransferableDrag
        {
            get { return _dragBucket != null || _dragStop != null; }
        }

        /// <summary>
        /// The cursor carried a dragged bucket or bus stop onto another monitor: hand it to that monitor's
        /// RainManager, which continues the drag. dstX / dstY are the cursor in the other monitor's coordinates.
        /// </summary>
        public bool TransferDragTo(RainManager dst, float dstX, float dstY)
        {
            if (dst == null || dst == this || dst._fadingAll) return false;

            if (_dragStop != null)
            {
                if (dst._stops.Count >= MaxBusStops) return false;
                BusStop s = _dragStop;
                _stops.Remove(s);
                _dragStop = null;
                _toolDown = false;
                s.Window = IntPtr.Zero;
                s.X = dstX - s.GrabOffsetX;
                s.Y = dstY - s.GrabOffsetY;
                dst._stops.Add(s);
                dst._dragStop = s;
                dst._toolX = dstX; dst._toolY = dstY; dst._prevToolX = dstX;
                return true;
            }

            if (_dragBucket != null)
            {
                if (dst._buckets.Count >= MaxPlacedBuckets) return false;
                PlacedBucket b = _dragBucket;
                _buckets.Remove(b);
                _dragBucket = null;
                _toolDown = false;

                b.Window = IntPtr.Zero;
                b.X = dstX - b.GrabOffsetX;
                b.Y = dstY - b.GrabOffsetY;
                dst._buckets.Add(b);
                dst._dragBucket = b;
                dst._dragVx = _dragVx;
                dst._toolX = dstX; dst._toolY = dstY; dst._prevToolX = dstX;
                return true;
            }
            return false;
        }

        public void EndTool(float x, float y, WindowManager winMgr)
        {
            MoveTool(x, y, winMgr);
            if (_dragBucket != null)
            {
                PlaceBucket(_dragBucket, winMgr);
                _dragBucket = null;
            }
            if (_dragStop != null)
            {
                PlaceBusStop(_dragStop, winMgr);
                _dragStop = null;
            }
            _toolDown = false;
        }

        public void CancelTool()
        {
            if (_dragBucket != null)
            {
                _dragBucket.Grabbed = false;
                _dragBucket.Tilt = 0f;
                _dragBucket.Falling = _dragBucket.Y < _floorY - 2f;
                _dragBucket.PrevY = _dragBucket.Y;
                _dragBucket = null;
            }
            if (_dragStop != null)
            {
                _dragStop.Grabbed = false;
                _dragStop.Falling = _dragStop.Y < _floorY - 2f;
                _dragStop.PrevY = _dragStop.Y;
                _dragStop = null;
            }
            _toolDown = false;
        }

        // ------------------------------------------------------------------
        // Per-frame update
        // ------------------------------------------------------------------

        public void Update(WindowManager winMgr, int mouseX, int mouseY, int screenW, int screenH, int floorY, bool raining)
        {
            _screenW = screenW;
            _screenH = screenH;
            _floorY = floorY;
            EnsureColumns(screenW);
            _tick += 1f;
            if (raining) CharacterSprites.PreloadAsync();   // also covers starting the app in rain (no-op after the first call)

            _cursorOnScreen = mouseX > -9000;
            if (_cursorOnScreen && _dragBucket == null)
            {
                _toolX = mouseX;
                _toolY = mouseY;
            }

            RainTool held = _toolDown ? _activeTool : RainTools.Current;
            if (_fadingAll) held = RainTool.Hand;

            UpdateHeldBucket(held);
            UpdateMop(held);
            UpdateDraggedBucket();
            UpdatePlacedBuckets(winMgr);
            UpdateBusStops(winMgr);
            UpdateCharacters(winMgr);
            UpdateSnowFx();
            UpdateAutumnFx();
            UpdateSakuraFx();
            UpdateDrops(winMgr);
            UpdatePuddles(raining);

            for (int i = _ripples.Count - 1; i >= 0; i--)
            {
                _ripples[i].Age += 1f;
                if (_ripples[i].Age >= _ripples[i].MaxAge) _ripples.RemoveAt(i);
            }

            if (_rainbowFrame >= 0)
            {
                _rainbowFrame++;
                if (_rainbowFrame > RainbowFrames) _rainbowFrame = -1;
            }
        }

        private void HeldBucketGeometry(out float pivotX, out float pivotY)
        {
            pivotX = _toolX;
            pivotY = _toolY;
        }

        /// <summary>Rotates a point of the held bucket (local coords: handle top at 0,-18 is the cursor) by its tilt.</summary>
        private PointF HeldBucketPoint(float lx, float ly)
        {
            double a = _heldTilt * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            float rx = lx, ry = ly + 18f; // relative to the handle pivot
            return new PointF(_toolX + rx * c - ry * s, _toolY + rx * s + ry * c);
        }

        private void UpdateHeldBucket(RainTool held)
        {
            bool pouring = held == RainTool.Bucket && _toolDown && _activeTool == RainTool.Bucket;
            float target = pouring ? _facing * 105f : 0f;
            _heldTilt += (target - _heldTilt) * 0.18f;

            if (held != RainTool.Bucket) return;

            // Pour from the lip on the tilted side
            if (Math.Abs(_heldTilt) > 40f && _heldWater > 0f)
            {
                float flow = Math.Min(_heldWater, (Math.Abs(_heldTilt) - 40f) / 65f * 0.9f + 0.1f);
                _heldWater -= flow;
                PointF lip = HeldBucketPoint(_facing * 17f, 0f);
                SpawnDrop(lip.X + (float)(_rand.NextDouble() - 0.5) * 3f, lip.Y,
                    _facing * (0.8f + (float)_rand.NextDouble() * 0.8f), 0.5f, flow * 0.6f);
            }
            else if (_heldWater >= BucketCapacity && _rand.Next(0, 6) == 0)
            {
                // Overflowing: drips run off the rim
                float side = _rand.Next(0, 2) == 0 ? -1f : 1f;
                PointF rim = HeldBucketPoint(side * 17f, 0f);
                SpawnDrop(rim.X, rim.Y, side * 0.4f, 0.8f, 0.35f);
            }
        }

        private bool MopOnFloor { get { return _toolY >= _floorY - 160; } }

        private void UpdateMop(RainTool held)
        {
            if (held != RainTool.Mop)
            {
                _mopWet = Math.Max(0f, _mopWet - 0.004f);
                return;
            }

            bool mopping = _toolDown && _activeTool == RainTool.Mop && MopOnFloor;
            if (mopping && _mopWet < 1f)
            {
                int c0 = ColOf(_toolX - 28f), c1 = ColOf(_toolX + 28f);
                if (c0 < 0) c0 = 0;
                if (c1 < 0) c1 = _level.Length - 1;
                float absorbed = 0f;
                for (int c = c0; c <= c1 && c < _level.Length; c++)
                {
                    float take = Math.Min(_level[c], 0.22f * (1f - _mopWet));
                    _level[c] -= take;
                    absorbed += take;
                }
                _mopWet = Math.Min(1f, _mopWet + absorbed * 0.006f);
            }

            // Lifting the mop wrings it out faster; a wet mop drips
            float dry = MopOnFloor ? 0.0015f : 0.008f;
            _mopWet = Math.Max(0f, _mopWet - dry);
            if (_mopWet > 0.25f && _rand.Next(0, MopOnFloor ? 18 : 5) == 0)
            {
                float hx = _toolX + (float)(_rand.NextDouble() - 0.5) * 20f;
                float hy = MopOnFloor ? _floorY - 4f : _toolY + 4f;
                SpawnDrop(hx, hy, 0f, 1f, 0.12f);
            }
        }

        private void UpdateDraggedBucket()
        {
            PlacedBucket b = _dragBucket;
            if (b == null) return;
            float target = Math.Max(-70f, Math.Min(70f, _dragVx * 6f));
            b.Tilt += (target - b.Tilt) * 0.25f;
            _dragVx *= 0.85f;
            if (Math.Abs(b.Tilt) > 25f && b.Water > 0f)
            {
                float flow = Math.Min(b.Water, (Math.Abs(b.Tilt) - 25f) * 0.03f);
                b.Water -= flow;
                float side = b.Tilt > 0 ? 1f : -1f;
                SpawnDrop(b.X + side * 16f, b.Y - 28f, side * 1.2f, 0.4f, flow * 0.6f);
            }
        }

        private void UpdatePlacedBuckets(WindowManager winMgr)
        {
            for (int i = _buckets.Count - 1; i >= 0; i--)
            {
                PlacedBucket b = _buckets[i];
                if (_fadingAll)
                {
                    b.Alpha -= 0.03f;
                    if (b.Alpha <= 0f) { _buckets.RemoveAt(i); continue; }
                }
                if (b.Grabbed) continue;

                if (b.Window != IntPtr.Zero)
                {
                    Rectangle r;
                    bool moved;
                    if (winMgr != null && winMgr.TryGetWindowCurrentBounds(b.Window, out r, out moved))
                    {
                        b.X = r.Left + b.WinOffsetX;
                        b.Y = r.Top;
                    }
                    else
                    {
                        b.Window = IntPtr.Zero;
                        b.Falling = true;
                        b.PrevY = b.Y;
                    }
                }
                else if (b.Falling)
                {
                    b.PrevY = b.Y;
                    b.Vy = Math.Min(16f, b.Vy + 0.9f);
                    b.Y += b.Vy;
                    IntPtr hit;
                    int top;
                    float offX;
                    if (winMgr != null && winMgr.CheckLedgeCollision(b.X, b.Y, b.PrevY, out hit, out top, out offX) && b.PrevY <= top)
                    {
                        b.Y = top; b.Falling = false; b.Window = hit; b.WinOffsetX = offX; b.Vy = 0f;
                    }
                    else if (b.Y >= _floorY)
                    {
                        b.Y = _floorY; b.Falling = false; b.Vy = 0f;
                        for (int k = 0; k < 4; k++) AddRipple(b.X + (k - 1.5f) * 8f, SurfaceY(b.X), 12f);
                    }
                }

                if (!b.Falling && b.Water >= BucketCapacity && _rand.Next(0, 7) == 0)
                {
                    float side = _rand.Next(0, 2) == 0 ? -1f : 1f;
                    SpawnDrop(b.X + side * 17f, b.Y - 30f, side * 0.4f, 0.6f, 0.35f);
                }
            }
        }

        private void UpdateDrops(WindowManager winMgr)
        {
            for (int i = _drops.Count - 1; i >= 0; i--)
            {
                WaterDrop d = _drops[i];
                d.PrevY = d.Y;
                d.Vy = Math.Min(14f, d.Vy + 0.45f);
                d.X += d.Vx;
                d.Y += d.Vy;
                d.Vx *= 0.99f;

                if (d.X < -20f || d.X > _screenW + 20f || d.Y > _screenH + 20f) { _drops.RemoveAt(i); continue; }

                // Caught by a standing bucket?
                bool caught = false;
                for (int k = 0; k < _buckets.Count && !caught; k++)
                {
                    PlacedBucket b = _buckets[k];
                    float rimY = b.Y - 30f;
                    if (!b.Grabbed && !b.Falling && Math.Abs(d.X - b.X) < 15f && d.PrevY <= rimY && d.Y >= rimY)
                    {
                        b.Water = Math.Min(BucketCapacity, b.Water + d.Amount * 2.5f);
                        caught = true;
                    }
                }
                if (caught) { _drops.RemoveAt(i); continue; }

                if (winMgr != null)
                {
                    IntPtr hit;
                    int top;
                    float offX;
                    if (winMgr.CheckLedgeCollision(d.X, d.Y, d.PrevY, out hit, out top, out offX) && d.PrevY <= top)
                    {
                        AddRipple(d.X, top, 9f);
                        _drops.RemoveAt(i);
                        continue;
                    }
                }

                if (d.Y >= _floorY - 1f)
                {
                    if (AddWater(d.X, d.Amount) && _rand.Next(0, 3) == 0) AddRipple(d.X, SurfaceY(d.X), 10f + (float)_rand.NextDouble() * 6f);
                    else if (_rand.Next(0, 3) == 0) AddRipple(d.X, _floorY, 7f);
                    _drops.RemoveAt(i);
                }
            }
        }

        private void UpdatePuddles(bool raining)
        {
            int n = _level.Length;
            if (n == 0) return;

            // Water spreads out within each dip, so puddles grow wider as they fill
            for (int c = 0; c < n - 1; c++)
            {
                if (_cap[c] <= 0f || _cap[c + 1] <= 0f) continue;
                float diff = (_level[c] - _level[c + 1]) * 0.12f;
                float nc = _level[c] - diff, nn = _level[c + 1] + diff;
                if (nn > _cap[c + 1]) { nc += nn - _cap[c + 1]; nn = _cap[c + 1]; }
                if (nc > _cap[c]) { nn += nc - _cap[c]; nc = _cap[c]; }
                _level[c] = Math.Max(0f, nc);
                _level[c + 1] = Math.Max(0f, Math.Min(_cap[c + 1], nn));
            }

            float evaporate = _fadingAll ? 0.025f : (raining ? 0.0004f : 0.004f);
            for (int c = 0; c < n; c++)
            {
                if (_level[c] > 0f) _level[c] = Math.Max(0f, _level[c] - evaporate);
            }

            if (_fadingAll && !HasRainProps) _fadingAll = false;
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        /// <summary>Rainbow (behind everything), puddles, ripples, drops, bus stops and standing buckets.</summary>
        public void DrawRainProps(Graphics g)
        {
            if (_rainbowFrame >= 0) DrawRainbow(g);
            DrawPuddles(g);

            using (Pen rp = new Pen(Color.FromArgb(150, 220, 236, 255), 1.1f))
            {
                for (int i = 0; i < _ripples.Count; i++)
                {
                    Ripple r = _ripples[i];
                    float t = r.Age / r.MaxAge;
                    float rx = 2f + t * r.MaxR;
                    rp.Color = Color.FromArgb((int)(170 * (1f - t)), 220, 236, 255);
                    g.DrawEllipse(rp, r.X - rx, r.Y - rx * 0.22f, rx * 2f, rx * 0.44f);
                }
            }

            using (SolidBrush db = new SolidBrush(Color.FromArgb(200, 190, 222, 255)))
            {
                for (int i = 0; i < _drops.Count; i++)
                {
                    WaterDrop d = _drops[i];
                    g.FillEllipse(db, d.X - 1.6f, d.Y - 2.6f, 3.2f, 4.4f);
                }
            }

            DrawBusStops(g);

            for (int i = 0; i < _buckets.Count; i++)
            {
                PlacedBucket b = _buckets[i];
                RainToolArt.DrawBucket(g, b.X, b.Y - 30f, b.Tilt, b.Water / BucketCapacity, b.Alpha, true, _tick);
            }
        }

        /// <summary>Rainbow (behind everything), puddles, ripples, drops, standing buckets and characters.</summary>
        public void Draw(Graphics g)
        {
            DrawRainProps(g);
            DrawCharacters(g);
        }

        private void DrawPuddles(Graphics g)
        {
            int n = _level.Length;
            int c = 0;
            while (c < n)
            {
                if (_level[c] <= 0.25f) { c++; continue; }
                int start = c;
                while (c < n && _level[c] > 0.25f) c++;
                int end = c - 1;
                if (end - start < 1) continue;

                using (GraphicsPath p = new GraphicsPath())
                {
                    List<PointF> top = new List<PointF>();
                    top.Add(new PointF(start * ColWidth - 3f, _floorY));
                    for (int k = start; k <= end; k++) top.Add(new PointF(k * ColWidth, _floorY - _level[k] * PuddleScale));
                    top.Add(new PointF(end * ColWidth + 3f, _floorY));
                    p.AddCurve(top.ToArray(), 0.4f);
                    p.AddLine(end * ColWidth + 3f, _floorY + 1.5f, start * ColWidth - 3f, _floorY + 1.5f);
                    p.CloseFigure();

                    RectangleF bounds = p.GetBounds();
                    using (LinearGradientBrush wb = new LinearGradientBrush(
                        new PointF(0f, bounds.Top - 0.5f), new PointF(0f, bounds.Bottom + 0.5f),
                        Color.FromArgb(185, 165, 210, 250), Color.FromArgb(150, 70, 130, 210)))
                    {
                        g.FillPath(wb, p);
                    }
                }

                // Shiny surface line and sky reflection glints
                using (Pen hi = new Pen(Color.FromArgb(170, 230, 245, 255), 1f))
                {
                    for (int k = start; k < end; k++)
                    {
                        g.DrawLine(hi, k * ColWidth, _floorY - _level[k] * PuddleScale, (k + 1) * ColWidth, _floorY - _level[k + 1] * PuddleScale);
                    }
                }
                using (SolidBrush glint = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                {
                    int mid = (start + end) / 2;
                    float gx = mid * ColWidth + (float)Math.Sin(_tick * 0.02f + start) * (end - start) * ColWidth * 0.25f;
                    g.FillEllipse(glint, gx - 8f, _floorY - _level[mid] * PuddleScale - 0.5f, 16f, 2f);
                }
            }
        }

        private void DrawRainbow(Graphics g)
        {
            float t = _rainbowFrame / 60f; // seconds
            float total = RainbowFrames / 60f;
            float a;
            if (t < 0.6f) a = t / 0.6f;
            else if (t > total - 1.2f) a = Math.Max(0f, (total - t) / 1.2f);
            else a = 1f;
            if (a <= 0.01f || _screenW <= 0) return;

            Color[] bands =
            {
                Color.FromArgb(255, 70, 70), Color.FromArgb(255, 150, 40), Color.FromArgb(255, 230, 60),
                Color.FromArgb(80, 210, 90), Color.FromArgb(60, 150, 255), Color.FromArgb(90, 90, 220), Color.FromArgb(160, 90, 210)
            };
            float cx = _screenW * 0.5f;
            float cy = _screenH * 1.02f;
            float r0 = Math.Min(_screenW * 0.46f, _screenH * 0.92f);
            float bw = Math.Max(7f, r0 * 0.018f);
            for (int i = 0; i < bands.Length; i++)
            {
                float r = r0 - i * bw;
                using (Pen p = new Pen(Color.FromArgb((int)(60 * a), bands[i]), bw + 0.6f))
                {
                    g.DrawArc(p, cx - r, cy - r, r * 2f, r * 2f, 180f, 180f);
                }
            }
        }

        /// <summary>The held bucket / umbrella / mop at the cursor (drawn in front of the rain).</summary>
        public void DrawToolOverlay(Graphics g)
        {
            if (_fadingAll) return;
            RainTool tool = _toolDown ? _activeTool : RainTools.Current;
            if (tool == RainTool.Hand || !_cursorOnScreen && !_toolDown) return;

            if (tool == RainTool.Bucket)
            {
                PointF rim = HeldBucketPoint(0f, 0f);
                RainToolArt.DrawBucket(g, rim.X, rim.Y, _heldTilt, _heldWater / BucketCapacity, 0.97f, false, _tick);
            }
            else if (tool == RainTool.Umbrella)
            {
                RainToolArt.DrawUmbrella(g, _toolX, _toolY, 1f, 0.97f);
            }
            else if (tool == RainTool.Mop)
            {
                float hx = _toolX;
                float hy = MopOnFloor ? _floorY : _toolY + 6f;
                RainToolArt.DrawMop(g, hx, hy, _facing, 1f, 0.97f, _mopWet);
            }
        }
    }

    /// <summary>Vector drawings of the bucket, umbrella and mop (desktop and panel icons).</summary>
    public static class RainToolArt
    {
        private static Color A(float alpha, int r, int g, int b)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255 * alpha))), r, g, b);
        }

        private static Pen RoundPen(Color c, float w)
        {
            Pen p = new Pen(c, w);
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            return p;
        }

        /// <summary>Metal bucket; (x, y) is the centre of the rim. fill 0..1. handleUp draws the handle standing up.</summary>
        public static void DrawBucket(Graphics g, float x, float y, float tilt, float fill, float alpha, bool shadow, float tick)
        {
            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (shadow && Math.Abs(tilt) < 5f)
                {
                    using (SolidBrush sh = new SolidBrush(A(alpha * 0.18f, 10, 20, 40)))
                    {
                        g.FillEllipse(sh, x - 18f, y + 27f, 36f, 6f);
                    }
                }
                g.TranslateTransform(x, y);
                g.RotateTransform(tilt);

                // Handle
                using (Pen handle = RoundPen(A(alpha, 120, 130, 145), 1.8f))
                {
                    g.DrawArc(handle, -17f, -18f, 34f, 34f, 200, 140);
                }

                PointF[] body = { new PointF(-17f, 0f), new PointF(17f, 0f), new PointF(13f, 30f), new PointF(-13f, 30f) };
                using (GraphicsPath bp = new GraphicsPath())
                {
                    bp.AddPolygon(body);
                    using (LinearGradientBrush mb = new LinearGradientBrush(new PointF(-17f, 0f), new PointF(17f, 0f), A(alpha, 120, 130, 145), A(alpha, 120, 130, 145)))
                    {
                        ColorBlend cb = new ColorBlend(4);
                        cb.Colors = new Color[] { A(alpha, 110, 120, 135), A(alpha, 225, 232, 240), A(alpha, 165, 175, 190), A(alpha, 95, 105, 120) };
                        cb.Positions = new float[] { 0f, 0.3f, 0.65f, 1f };
                        mb.InterpolationColors = cb;
                        g.FillPath(mb, bp);
                    }

                    // Water seen through the open top when the bucket is upright
                    if (fill > 0.02f && Math.Abs(tilt) < 60f)
                    {
                        float lvl = 1.2f + (1f - Math.Min(1f, fill)) * 4f;
                        using (SolidBrush water = new SolidBrush(A(alpha * 0.9f, 110, 170, 235)))
                        {
                            g.FillEllipse(water, -15f, lvl - 2.2f, 30f, 5f);
                        }
                        using (Pen hl = new Pen(A(alpha * 0.8f, 220, 240, 255), 0.9f))
                        {
                            float wob = (float)Math.Sin(tick * 0.15f) * 2f;
                            g.DrawArc(hl, -9f + wob, lvl - 1.4f, 14f, 3f, 200, 120);
                        }
                    }
                }

                using (Pen band = new Pen(A(alpha, 95, 105, 120), 1.6f))
                {
                    g.DrawLine(band, -16.2f, 6f, 16.2f, 6f);
                    g.DrawLine(band, -13.8f, 25f, 13.8f, 25f);
                }
                using (Pen rim = RoundPen(A(alpha, 200, 208, 218), 2.2f))
                {
                    g.DrawEllipse(rim, -17f, -2.2f, 34f, 4.4f);
                }

                // Fill gauge stripe so you can see how full it is
                if (fill > 0.02f)
                {
                    float h = 26f * Math.Min(1f, fill);
                    using (SolidBrush gauge = new SolidBrush(A(alpha * 0.55f, 90, 160, 240)))
                    {
                        g.FillRectangle(gauge, 9.5f, 29f - h, 2.4f, h);
                    }
                }
                using (SolidBrush ear = new SolidBrush(A(alpha, 90, 100, 115)))
                {
                    g.FillEllipse(ear, -19f, -1.5f, 4f, 4f);
                    g.FillEllipse(ear, 15f, -1.5f, 4f, 4f);
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Umbrella; (x, y) is the hook of the handle the cursor holds. Canopy rim is 58px above.</summary>
        public static void DrawUmbrella(Graphics g, float x, float y, float scale, float alpha)
        {
            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(x, y);
                g.ScaleTransform(scale, scale);

                using (Pen shaft = RoundPen(A(alpha, 60, 60, 66), 2.4f))
                {
                    g.DrawLine(shaft, 0f, -84f, 0f, -6f);
                }
                using (Pen hook = RoundPen(A(alpha, 140, 80, 40), 3.6f))
                {
                    g.DrawArc(hook, -8f, -10f, 8f, 12f, 0, 180);
                    g.DrawLine(hook, 0f, -14f, 0f, -4f);
                }

                // Canopy: a dome with a scalloped rim and alternating panels
                float r = 46f, rimY = -58f, h = 26f;
                using (GraphicsPath dome = new GraphicsPath())
                {
                    dome.AddArc(-r, rimY - h, r * 2f, h * 2f, 180, 180);
                    int sc = 6;
                    float sw = r * 2f / sc;
                    for (int i = sc - 1; i >= 0; i--)
                    {
                        dome.AddArc(-r + i * sw, rimY - 3.5f, sw, 7f, 0, 180);
                    }
                    dome.CloseFigure();

                    using (LinearGradientBrush cb = new LinearGradientBrush(new PointF(0f, rimY - h), new PointF(0f, rimY + 4f),
                        A(alpha, 245, 80, 80), A(alpha, 175, 25, 35)))
                    {
                        g.FillPath(cb, dome);
                    }

                    Region old = g.Clip;
                    g.SetClip(dome, CombineMode.Intersect);
                    using (SolidBrush panel = new SolidBrush(A(alpha * 0.9f, 255, 250, 245)))
                    {
                        float sw2 = r * 2f / 6f;
                        for (int i = 1; i < 6; i += 2)
                        {
                            using (GraphicsPath pp = new GraphicsPath())
                            {
                                pp.AddPolygon(new PointF[] { new PointF(0f, rimY - h), new PointF(-r + i * sw2, rimY + 4f), new PointF(-r + (i + 1) * sw2, rimY + 4f) });
                                g.FillPath(panel, pp);
                            }
                        }
                    }
                    g.Clip = old;
                    old.Dispose();

                    using (Pen edge = new Pen(A(alpha * 0.6f, 120, 15, 25), 1f)) g.DrawPath(edge, dome);
                }
                using (SolidBrush tip = new SolidBrush(A(alpha, 60, 60, 66)))
                {
                    g.FillEllipse(tip, -2f, rimY - h - 6f, 4f, 7f);
                }
                using (Pen shine = RoundPen(A(alpha * 0.45f, 255, 255, 255), 2f))
                {
                    g.DrawArc(shine, -r + 8f, rimY - h + 5f, r * 1.2f, h * 1.6f, 200, 60);
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>String mop; (x, y) is the bottom of the mop head. wet 0..1 darkens the strands.</summary>
        public static void DrawMop(Graphics g, float x, float y, int facing, float scale, float alpha, float wet)
        {
            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(x, y);
                g.ScaleTransform(scale * (facing < 0 ? -1f : 1f), scale);

                using (LinearGradientBrush wood = new LinearGradientBrush(new PointF(-48f, -98f), new PointF(-2f, -20f),
                    A(alpha, 200, 150, 95), A(alpha, 140, 92, 50)))
                using (Pen handle = new Pen(wood, 4.2f))
                {
                    handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                    g.DrawLine(handle, -2f, -20f, -44f, -96f);
                }
                using (SolidBrush cap = new SolidBrush(A(alpha, 40, 130, 220)))
                {
                    using (GraphicsPath cp = VectorIcons.CreateRoundedRect(new RectangleF(-11f, -24f, 18f, 8f), 3f)) g.FillPath(cap, cp);
                }

                int wr = (int)(235 - wet * 85), wg = (int)(232 - wet * 75), wb = (int)(222 - wet * 40);
                using (Pen strand = RoundPen(A(alpha, wr, wg, wb), 2.4f))
                using (Pen strandDark = RoundPen(A(alpha, wr - 35, wg - 35, wb - 30), 2.4f))
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float sx = -9f + i * 2.1f;
                        float ex = -15f + i * 3.6f;
                        Pen p = (i % 2 == 0) ? strand : strandDark;
                        g.DrawBezier(p, new PointF(sx, -16f), new PointF(sx, -9f), new PointF(ex, -6f), new PointF(ex + (i % 3 - 1), 0f));
                    }
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Draws a rain tool icon fitted into a box (panel tiles).</summary>
        public static void DrawIcon(Graphics g, RainTool tool, RectangleF box, Color handColor)
        {
            RectangleF bounds;
            switch (tool)
            {
                case RainTool.Bucket: bounds = new RectangleF(-21f, -19f, 42f, 52f); break;
                case RainTool.Umbrella: bounds = new RectangleF(-48f, -92f, 96f, 94f); break;
                case RainTool.Mop: bounds = new RectangleF(-48f, -99f, 66f, 101f); break;
                default: bounds = new RectangleF(-10f, -13f, 22f, 28f); break;
            }
            float scale = Math.Min(box.Width / bounds.Width, box.Height / bounds.Height);
            float x = box.X + box.Width * 0.5f - (bounds.X + bounds.Width * 0.5f) * scale;
            float y = box.Y + box.Height * 0.5f - (bounds.Y + bounds.Height * 0.5f) * scale;

            switch (tool)
            {
                case RainTool.Bucket:
                {
                    GraphicsState st = g.Save();
                    g.TranslateTransform(x, y);
                    g.ScaleTransform(scale, scale);
                    DrawBucket(g, 0f, 0f, 0f, 0.7f, 1f, false, 0f);
                    g.Restore(st);
                    break;
                }
                case RainTool.Umbrella: DrawUmbrella(g, x, y, scale, 1f); break;
                case RainTool.Mop: DrawMop(g, x, y, 1, scale, 1f, 0.2f); break;
                default: LeafToolArt.DrawHand(g, x, y, scale, 1f, handColor); break;
            }
        }
    }
}
