using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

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
    public class RainManager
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
        private float _pressX, _pressY;

        public bool HasItems
        {
            get
            {
                if (_rainbowFrame >= 0 || _drops.Count > 0 || _ripples.Count > 0 || _buckets.Count > 0 || _characters.Count > 0) return true;
                for (int i = 0; i < _level.Length; i++) if (_level[i] > 0.05f) return true;
                return false;
            }
        }

        public int PlacedBucketCount { get { return _buckets.Count; } }
        public IList<PlacedBucket> Buckets { get { return _buckets.AsReadOnly(); } }
        public bool IsToolActive { get { return _toolDown || _dragBucket != null || _dragChar != null; } }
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
            if (_fadingAll || CharacterCount >= MaxCharacters) return false;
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
            _characters.Add(c);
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

        /// <summary>Right-click: the character goes home (fades away).</summary>
        public void SendHome(RainCharacter c)
        {
            if (c == null) return;
            Unpair(c);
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

                // Fading in / out. When the rain stops they stay to point at the rainbow, then go home.
                if (c.Leaving)
                {
                    c.Alpha -= 0.03f;
                    if (c.Alpha <= 0f) { _characters.RemoveAt(i); continue; }
                }
                else if (_fadingAll)
                {
                    if (rainbowShowing && c.State != RainCharacter.StateHeld)
                    {
                        if (c.State != RainCharacter.StateRainbow && c.State != RainCharacter.StateFalling)
                        {
                            Unpair(c);
                            c.State = RainCharacter.StateRainbow;
                        }
                    }
                    else
                    {
                        c.Alpha -= 0.03f;
                        if (c.Alpha <= 0f) { _characters.RemoveAt(i); continue; }
                    }
                }
                else if (c.Alpha < 1f)
                {
                    c.Alpha = Math.Min(1f, c.Alpha + 0.04f);
                }

                if (c.MeetCooldown > 0) c.MeetCooldown--;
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
                        for (int k = 0; k < 4; k++) AddRipple(c.X + (k - 1.5f) * 9f, SurfaceY(c.X), 12f);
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
                if (c.State == RainCharacter.StatePairStand)
                {
                    if (c.Timer <= 0) { c.State = RainCharacter.StateWalk; c.Timer = 300 + _rand.Next(0, 300); }
                    continue;
                }
                if (c.State == RainCharacter.StateWalk)
                {
                    MoveCharacterBy(c, c.Facing * WalkSpeed);
                    if (++c.FrameTick >= WalkFrameTicks)
                    {
                        c.FrameTick = 0;
                        c.Frame = (c.Frame + 1) % CharacterSprites.WalkFrames;
                    }
                    if ((c.X < minX && c.Facing < 0) || (c.X > maxX && c.Facing > 0)) c.Facing = -c.Facing;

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
                    if (c.Window == IntPtr.Zero && ReactToBucket(c)) continue;
                    if (TryMeet(c)) continue;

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
            if (c.MeetCooldown > 0 || c.Partner != null || c.MeetWith != null) return false;
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o == c || o.Kind == c.Kind || o.Leaving || o.Partner != null || o.MeetWith != null || o.MeetCooldown > 0) continue;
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

        private void DrawCharacters(Graphics g)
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
                    CharacterFrame f = c.CurrentFrame;
                    if (f == null || c.Alpha <= 0.01f) continue;

                    float hop = 0f;
                    if (c.State == RainCharacter.StateWave && !c.Sprites.HasWave)
                    {
                        hop = -Math.Abs((float)Math.Sin(c.Timer * 0.22f)) * 7f;  // little happy hops until a wave image exists
                    }
                    int x = (int)Math.Round(c.X - f.OffsetX);
                    int y = (int)Math.Round(c.Y - f.OffsetY + hop);

                    if (c.Alpha >= 0.99f)
                    {
                        g.DrawImage(f.Image, x, y, f.Image.Width, f.Image.Height);
                    }
                    else
                    {
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ColorMatrix cm = new ColorMatrix();
                            cm.Matrix33 = c.Alpha;
                            ia.SetColorMatrix(cm);
                            g.DrawImage(f.Image, new Rectangle(x, y, f.Image.Width, f.Image.Height), 0, 0, f.Image.Width, f.Image.Height, GraphicsUnit.Pixel, ia);
                        }
                    }

                    // A small heart rises when clicked, and between the two when they meet
                    if (c.State == RainCharacter.StateWave)
                    {
                        float t = 1f - c.Timer / 100f;
                        DrawHeart(g, c.X + c.Facing * 14f, c.Y - f.OffsetY + 52f - t * 26f, 6f, Math.Min(1f, (1f - t) * 2f) * c.Alpha);
                    }
                    else if (c.State == RainCharacter.StateMeet && c.MeetWith != null && c.Kind == "girl")
                    {
                        float mx = (c.X + c.MeetWith.X) * 0.5f;
                        float t = 1f - c.Timer / 110f;
                        DrawHeart(g, mx, c.Y - f.OffsetY + 46f - t * 18f, 6.5f, Math.Min(1f, (1f - t) * 2.5f) * c.Alpha);
                    }
                }
            }
            g.InterpolationMode = oldMode;
        }
        // ------------------------------------------------------------------
        // Leaving rain / rainbow
        // ------------------------------------------------------------------

        public void StartFadingAll()
        {
            CancelTool();
            _fadingAll = true;
            _rainbowFrame = 0;
        }

        public void StopFadingAll()
        {
            _fadingAll = false;
            _rainbowFrame = -1;
            for (int i = 0; i < _buckets.Count; i++) _buckets[i].Alpha = 1f;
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
                    // A character: a click makes it wave, a drag picks it up
                    RainCharacter ch = HitCharacter(x, y);
                    if (ch == null) return false;
                    _dragChar = ch;
                    _charDragging = false;
                    _pressX = x; _pressY = y;
                    ch.GrabOffsetX = x - ch.X;
                    ch.GrabOffsetY = y - ch.Y;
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

            if (_dragChar != null)
            {
                if (!_charDragging && (Math.Abs(x - _pressX) > 6f || Math.Abs(y - _pressY) > 6f))
                {
                    _charDragging = true;
                    Unpair(_dragChar);
                    _dragChar.Window = IntPtr.Zero;
                    _dragChar.State = RainCharacter.StateHeld;
                }
                if (_charDragging)
                {
                    _dragChar.X = x - _dragChar.GrabOffsetX;
                    _dragChar.Y = y - _dragChar.GrabOffsetY;
                    if (Math.Abs(dx) > 1.5f) _dragChar.Facing = dx > 0 ? 1 : -1;
                }
            }
        }

        /// <summary>True while a character or standing bucket is being dragged (can move to another monitor).</summary>
        public bool HasTransferableDrag
        {
            get { return (_dragChar != null && _charDragging) || _dragBucket != null; }
        }

        /// <summary>
        /// The cursor carried a dragged character or bucket onto another monitor: hand it to that monitor's
        /// RainManager, which continues the drag. dstX / dstY are the cursor in the other monitor's coordinates.
        /// </summary>
        public bool TransferDragTo(RainManager dst, float dstX, float dstY)
        {
            if (dst == null || dst == this || dst._fadingAll) return false;

            if (_dragChar != null && _charDragging)
            {
                if (dst.CharacterCount >= MaxCharacters) return false;
                RainCharacter c = _dragChar;
                _characters.Remove(c);
                _dragChar = null;
                _charDragging = false;
                _toolDown = false;

                c.Window = IntPtr.Zero;
                c.LastBucket = null;
                c.X = dstX - c.GrabOffsetX;
                c.Y = dstY - c.GrabOffsetY;
                dst._characters.Add(c);
                dst._dragChar = c;
                dst._charDragging = true;
                dst._pressX = dstX; dst._pressY = dstY;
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
            if (_dragChar != null)
            {
                if (_charDragging) PlaceCharacter(_dragChar, winMgr);
                else if (!_dragChar.Leaving && !_fadingAll) StartWave(_dragChar);
                _dragChar = null;
                _charDragging = false;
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
            UpdateCharacters(winMgr);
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

            if (_fadingAll && !HasItems) _fadingAll = false;
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        /// <summary>Rainbow (behind everything), puddles, ripples, drops and standing buckets.</summary>
        public void Draw(Graphics g)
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

            for (int i = 0; i < _buckets.Count; i++)
            {
                PlacedBucket b = _buckets[i];
                RainToolArt.DrawBucket(g, b.X, b.Y - 30f, b.Tilt, b.Water / BucketCapacity, b.Alpha, true, _tick);
            }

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
