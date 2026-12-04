using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    public enum FireflyTool
    {
        Hand,
        Jar,
        Net
    }

    /// <summary>The tool picked in the Firefly Tools panel. Shared by every monitor.</summary>
    public static class FireflyTools
    {
        private static volatile FireflyTool _current = FireflyTool.Hand;
        public static FireflyTool Current { get { return _current; } set { _current = value; } }
    }

    /// <summary>A firefly flying around inside a jar or a net.</summary>
    public class JarFly
    {
        public float X, Y, Vx, Vy;      // relative to the container's centre
        public int Palette;
        public float Size;
        public int FlashTimer, FlashPeriod, FlashLen;
        public float Glow;
    }

    /// <summary>A glass jar standing on the taskbar or a window, lit by the fireflies inside.</summary>
    public class FireflyJar
    {
        public float X, Y;              // X = centre, Y = bottom
        public float Vy, PrevY;
        public bool Falling, Grabbed;
        public float GrabOffsetX, GrabOffsetY;
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;
        public float Alpha = 1f;
        public float LidOpen;           // 0 closed .. 1 open (animates when released)
        public bool Carried;            // in a character's hands (drawn by the character, X / Y follow them)
        public readonly List<JarFly> Flies = new List<JarFly>();
    }

    /// <summary>
    /// Firefly season tools: a jar held at the cursor that catches fireflies when swept through them,
    /// a net that catches a wider area (empty it into a standing jar), standing jars that glow like
    /// little lamps, and clicking a firefly to make it flash and flee. Coordinates are local to one
    /// monitor's overlay. Public methods are called while the overlay's interaction lock is held.
    /// </summary>
    public class FireflyJarManager
    {
        public const int MaxJars = 3;
        public const int JarCapacity = 12;
        public const int NetCapacity = 8;

        // Jar shape (relative to the jar's centre-bottom)
        public const float JarHalfW = 17f;
        public const float JarH = 46f;

        private readonly Random _rand = new Random();
        private readonly List<FireflyJar> _jars = new List<FireflyJar>();
        private readonly List<JarFly> _held = new List<JarFly>();     // in the held jar
        private readonly List<JarFly> _net = new List<JarFly>();      // in the net

        private int _screenW = 1920, _screenH = 1080, _floorY = 1040;
        private float _tick;
        private bool _fadingAll;

        private float _toolX = -9999f, _toolY = -9999f, _prevToolX, _prevToolY;
        private bool _cursorOnScreen;
        private bool _toolDown;
        private FireflyTool _activeTool = FireflyTool.Hand;
        private float _tilt;
        private float _swing;            // net swing animation 0..1
        private int _facing = 1;
        private FireflyJar _dragJar;

        /// <summary>Takes up to max free fireflies within radius of (x, y) out of the sky. Set by ParticleSystem.</summary>
        public Func<float, float, float, int, List<Particle>> CatchFromSky;
        /// <summary>Puts a firefly back into the sky at (x, y) with a push (vx, vy). fading = it flies off and disappears.</summary>
        public Action<float, float, int, float, float, float, bool> ReleaseToSky;

        public bool HasItems { get { return _jars.Count > 0 || _held.Count > 0 || _net.Count > 0; } }
        public int JarCount { get { return _jars.Count; } }
        public IList<FireflyJar> Jars { get { return _jars.AsReadOnly(); } }
        public int HeldCount { get { return _held.Count; } }
        public int NetCount { get { return _net.Count; } }
        public bool IsToolActive { get { return _toolDown || _dragJar != null; } }

        // ------------------------------------------------------------------
        // Fireflies inside containers
        // ------------------------------------------------------------------

        private JarFly ToJarFly(Particle p)
        {
            JarFly f = new JarFly();
            f.Palette = p.Variant;
            f.Size = Math.Max(1.4f, Math.Min(2.2f, p.Size));
            f.X = (float)((_rand.NextDouble() - 0.5) * 18.0);
            f.Y = -8f - (float)_rand.NextDouble() * 28f;
            f.Vx = (float)((_rand.NextDouble() - 0.5) * 0.6);
            f.Vy = (float)((_rand.NextDouble() - 0.5) * 0.6);
            f.FlashPeriod = 70 + _rand.Next(0, 90);
            f.FlashLen = 45 + _rand.Next(0, 30);
            f.FlashTimer = _rand.Next(0, f.FlashPeriod);
            return f;
        }

        private void UpdateFly(JarFly f, float halfW, float top, float bottom)
        {
            f.Vx += (float)((_rand.NextDouble() - 0.5) * 0.12);
            f.Vy += (float)((_rand.NextDouble() - 0.5) * 0.12);
            f.Vx *= 0.96f; f.Vy *= 0.96f;
            f.X += f.Vx; f.Y += f.Vy;
            if (f.X < -halfW) { f.X = -halfW; f.Vx = Math.Abs(f.Vx); }
            if (f.X > halfW) { f.X = halfW; f.Vx = -Math.Abs(f.Vx); }
            if (f.Y < top) { f.Y = top; f.Vy = Math.Abs(f.Vy); }
            if (f.Y > bottom) { f.Y = bottom; f.Vy = -Math.Abs(f.Vy); }
            if (++f.FlashTimer >= f.FlashPeriod) { f.FlashTimer = 0; f.FlashPeriod = 70 + _rand.Next(0, 90); }
            float t = f.FlashTimer / (float)f.FlashLen;
            f.Glow = f.FlashTimer >= f.FlashLen ? 0f : (t < 0.25f ? t / 0.25f : (float)Math.Pow(1f - (t - 0.25f) / 0.75f, 1.5));
        }

        private void ReleaseAll(List<JarFly> list, float cx, float mouthY, bool fading)
        {
            if (ReleaseToSky != null)
            {
                foreach (JarFly f in list)
                {
                    float vx = (float)((_rand.NextDouble() - 0.5) * 1.6);
                    float vy = -(1.2f + (float)_rand.NextDouble() * 1.4f);
                    ReleaseToSky(cx + f.X * 0.5f, mouthY, f.Palette, f.Size, vx, vy, fading);
                }
            }
            list.Clear();
        }

        private void Catch(List<JarFly> into, int capacity, float x, float y, float radius)
        {
            if (CatchFromSky == null || into.Count >= capacity) return;
            List<Particle> got = CatchFromSky(x, y, radius, capacity - into.Count);
            foreach (Particle p in got) into.Add(ToJarFly(p));
        }

        // ------------------------------------------------------------------
        // A character's butterfly net (used by the firefly-night characters)
        // ------------------------------------------------------------------

        public bool IsFading { get { return _fadingAll; } }

        /// <summary>Catches free fireflies near (x, y) into a character's net. Returns how many were caught.</summary>
        public int CatchInto(List<JarFly> into, int capacity, float x, float y, float radius)
        {
            if (_fadingAll) return 0;
            int before = into.Count;
            Catch(into, capacity, x, y, radius);
            return into.Count - before;
        }

        public void AnimateNetFlies(List<JarFly> list)
        {
            foreach (JarFly f in list) UpdateFly(f, 9f, -12f, 8f);
        }

        /// <summary>Lets the fireflies in a character's net fly off from (x, y).</summary>
        public void ReleaseFlies(List<JarFly> list, float x, float y, bool fading)
        {
            ReleaseAll(list, x, y, fading);
        }

        /// <summary>Nearest standing jar with room, on the same surface (taskbar or the same window). Null if none.</summary>
        public FireflyJar NearestJarWithRoom(float x, IntPtr window, float maxDist)
        {
            if (_fadingAll) return null;
            FireflyJar best = null;
            float bd = maxDist;
            foreach (FireflyJar j in _jars)
            {
                if (!JarUsable(j, window)) continue;
                float d = Math.Abs(j.X - x);
                if (d < bd) { bd = d; best = j; }
            }
            return best;
        }

        /// <summary>The jar still stands where a character can reach it and has room.</summary>
        public bool JarUsable(FireflyJar j, IntPtr window)
        {
            return j != null && !_fadingAll && _jars.Contains(j) && !j.Grabbed && !j.Carried && !j.Falling && j.Alpha > 0.5f
                && j.Window == window && j.Flies.Count < JarCapacity;
        }

        /// <summary>How brightly a jar is lit right now (about 0.25 per firefly, up to 1 per flashing firefly).</summary>
        public static float JarLight(FireflyJar j)
        {
            return j == null ? 0f : LitAmount(j.Flies) * Math.Max(0f, j.Alpha);
        }

        /// <summary>Someone is looking at the jar: the fireflies inside flash together, as if saying hello.</summary>
        public void GreetJar(FireflyJar j)
        {
            if (j == null) return;
            foreach (JarFly f in j.Flies)
            {
                f.FlashTimer = _rand.Next(0, 4);
                f.FlashLen = 50;
                if (f.FlashPeriod < 70) f.FlashPeriod = 70;
            }
        }

        /// <summary>Puts a firefly back into the sky circling: (x, y, palette, size, turn rate, frames). Set by ParticleSystem.</summary>
        public Action<float, float, int, float, float, int> SwirlToSky;

        /// <summary>A character opened the lid: one firefly flies out and circles before leaving. False if the jar is empty.</summary>
        public bool ReleaseOneSwirling(FireflyJar j, int turnSign)
        {
            if (j == null || !_jars.Contains(j) || j.Flies.Count == 0) return false;
            j.LidOpen = 1f;
            JarFly f = j.Flies[j.Flies.Count - 1];
            j.Flies.RemoveAt(j.Flies.Count - 1);
            float x = j.X + f.X * 0.4f, y = j.Y - JarH + 2f;
            if (SwirlToSky != null) SwirlToSky(x, y, f.Palette, f.Size, turnSign * (0.03f + (float)_rand.NextDouble() * 0.015f), 120 + _rand.Next(0, 90));
            else if (ReleaseToSky != null) ReleaseToSky(x, y, f.Palette, f.Size, 0f, -1.5f, false);
            return true;
        }

        /// <summary>A character picks the jar up (it is drawn in their hands until put down).</summary>
        public bool PickUpJar(FireflyJar j)
        {
            if (!JarUsableAnyFill(j)) return false;
            j.Carried = true;
            j.Window = IntPtr.Zero;
            return true;
        }

        /// <summary>The character puts the jar down at (x, floor), or it falls when they are in the air.</summary>
        public void PutDownJar(FireflyJar j, float x, float y, IntPtr window, float winOffsetX)
        {
            if (j == null) return;
            j.Carried = false;
            j.X = Math.Max(30f, Math.Min(_screenW - 30f, x));
            j.Y = y;
            j.Vy = 0f;
            j.PrevY = y;
            j.Window = window;
            j.WinOffsetX = winOffsetX;
            j.Falling = window == IntPtr.Zero && y < _floorY - 2f;
        }

        private bool JarUsableAnyFill(FireflyJar j)
        {
            return j != null && !_fadingAll && _jars.Contains(j) && !j.Grabbed && !j.Carried && !j.Falling && j.Alpha > 0.5f;
        }

        /// <summary>Fireflies glowing in a jar drawn in a character picture; (x, y) is the middle of the glass.</summary>
        public static void DrawFliesInHeldJar(Graphics g, float x, float y, List<JarFly> flies, float alpha)
        {
            if (flies == null || flies.Count == 0 || alpha <= 0.01f) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float lit = LitAmount(flies);
            ChristmasAssets.DrawSoftGlow(g, x, y, 16f + Math.Min(10f, lit) * 3f, Color.FromArgb(205, 255, 110), (int)(Math.Min(150f, 35f + lit * 18f) * alpha));
            foreach (JarFly f in flies)
            {
                float b = 0.2f + 0.8f * f.Glow;
                float fx = x + f.X * 0.42f, fy = y + (f.Y + JarH * 0.5f) * 0.36f;
                ChristmasAssets.DrawSoftGlow(g, fx, fy, f.Size * (3.5f + 4.5f * b), FlyColors[f.Palette % FlyColors.Length], (int)(200 * b * alpha));
                using (SolidBrush dot = new SolidBrush(Color.FromArgb((int)((110 + 145 * b) * alpha), 255, 255, 215)))
                {
                    g.FillEllipse(dot, fx - f.Size * 0.5f, fy - f.Size * 0.5f, f.Size, f.Size);
                }
            }
            g.SmoothingMode = old;
        }

        /// <summary>Puts one firefly from a net into a standing jar (the lid pops open). False if it doesn't fit.</summary>
        public bool PutInJar(FireflyJar j, JarFly f)
        {
            if (!JarUsable(j, j != null ? j.Window : IntPtr.Zero)) return false;
            f.X = (float)((_rand.NextDouble() - 0.5) * 16.0);
            f.Y = -JarH + 12f;
            f.Vy = 0.5f;
            j.Flies.Add(f);
            j.LidOpen = 1f;
            return true;
        }

        // ------------------------------------------------------------------
        // Standing jars
        // ------------------------------------------------------------------

        public bool AddJar(float x, float y, List<JarFly> contents)
        {
            if (_fadingAll || _jars.Count >= MaxJars) return false;
            FireflyJar j = new FireflyJar();
            int w = _screenW > 0 ? _screenW : 1920;
            if (x < 0f) x = w * (0.28f + _jars.Count * 0.2f);
            j.X = Math.Max(30f, Math.Min(w - 30f, x));
            j.Y = y < 0f ? _floorY : y;
            if (contents != null) { j.Flies.AddRange(contents); contents.Clear(); }
            j.Falling = j.Y < _floorY - 2f;
            j.PrevY = j.Y;
            _jars.Add(j);
            return true;
        }

        public FireflyJar HitJar(float x, float y)
        {
            for (int i = _jars.Count - 1; i >= 0; i--)
            {
                FireflyJar j = _jars[i];
                if (j.Carried) continue;
                if (x >= j.X - JarHalfW - 6f && x <= j.X + JarHalfW + 6f && y >= j.Y - JarH - 12f && y <= j.Y + 4f) return j;
            }
            return null;
        }

        /// <summary>Right-click a standing jar: open it and let the fireflies go, or remove it when empty.</summary>
        public void OpenOrRemoveJar(FireflyJar j)
        {
            if (j == null) return;
            if (j.Flies.Count > 0)
            {
                ReleaseAll(j.Flies, j.X, j.Y - JarH, false);
                j.LidOpen = 1f;
            }
            else
            {
                _jars.Remove(j);
            }
        }

        private void PlaceJar(FireflyJar j, WindowManager winMgr)
        {
            j.Grabbed = false;
            j.Window = IntPtr.Zero;
            j.Vy = 0f;
            if (winMgr != null)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    Rectangle r = windows[w].Bounds;
                    if (j.X >= r.Left + 10 && j.X <= r.Right - 10 && j.Y >= r.Top - 45 && j.Y <= r.Top + 20)
                    {
                        j.Y = r.Top; j.Window = windows[w].Handle; j.WinOffsetX = j.X - r.Left; j.Falling = false;
                        return;
                    }
                }
            }
            if (j.Y >= _floorY - 40) { j.Y = _floorY; j.Falling = false; return; }
            j.Falling = true;
            j.PrevY = j.Y;
        }

        /// <summary>A dragged standing jar moves to another monitor's manager (the drag continues there).</summary>
        public bool TransferDragTo(FireflyJarManager dst, float dstX, float dstY)
        {
            if (_dragJar == null || dst == null || dst == this || dst._fadingAll || dst._jars.Count >= MaxJars) return false;
            FireflyJar j = _dragJar;
            _jars.Remove(j);
            _dragJar = null;
            j.Window = IntPtr.Zero;
            j.X = dstX - j.GrabOffsetX;
            j.Y = dstY - j.GrabOffsetY;
            dst._jars.Add(j);
            dst._dragJar = j;
            dst._toolX = dstX; dst._toolY = dstY;
            return true;
        }

        public bool HasTransferableDrag { get { return _dragJar != null; } }

        // ------------------------------------------------------------------
        // Mouse (hook)
        // ------------------------------------------------------------------

        /// <summary>Left button pressed. Returns true if something started.</summary>
        public bool BeginTool(FireflyTool tool, float x, float y, WindowManager winMgr)
        {
            CancelTool();
            if (_fadingAll) return false;
            _toolX = x; _toolY = y; _prevToolX = x; _prevToolY = y;

            if (tool == FireflyTool.Hand)
            {
                FireflyJar j = HitJar(x, y);
                if (j == null) return false;
                _dragJar = j;
                j.Grabbed = true; j.Falling = false; j.Window = IntPtr.Zero;
                j.GrabOffsetX = x - j.X; j.GrabOffsetY = y - j.Y;
                return true;
            }

            if (tool == FireflyTool.Net)
            {
                // Netted fireflies go into a standing jar when you click it
                FireflyJar j = HitJar(x, y);
                if (j != null && _net.Count > 0)
                {
                    while (_net.Count > 0 && j.Flies.Count < JarCapacity)
                    {
                        JarFly f = _net[_net.Count - 1];
                        _net.RemoveAt(_net.Count - 1);
                        f.X = (float)((_rand.NextDouble() - 0.5) * 18.0);
                        f.Y = -JarH + 6f;
                        j.Flies.Add(f);
                    }
                    j.LidOpen = 0.6f;
                    return true;
                }
                _swing = 1f;
            }

            _activeTool = tool;
            _toolDown = true;
            return true;
        }

        public void MoveTool(float x, float y, WindowManager winMgr)
        {
            float dx = x - _prevToolX;
            _prevToolX = x; _prevToolY = y;
            _toolX = x; _toolY = y;
            if (Math.Abs(dx) > 1.5f) _facing = dx > 0 ? 1 : -1;
            if (_dragJar != null)
            {
                _dragJar.X = x - _dragJar.GrabOffsetX;
                _dragJar.Y = y - _dragJar.GrabOffsetY;
            }
        }

        public void EndTool(float x, float y, WindowManager winMgr)
        {
            MoveTool(x, y, winMgr);
            if (_dragJar != null) { PlaceJar(_dragJar, winMgr); _dragJar = null; }
            _toolDown = false;
        }

        public void CancelTool()
        {
            if (_dragJar != null)
            {
                _dragJar.Grabbed = false;
                _dragJar.Falling = _dragJar.Y < _floorY - 2f;
                _dragJar.PrevY = _dragJar.Y;
                _dragJar = null;
            }
            _toolDown = false;
        }

        /// <summary>
        /// Right-click with a tool. Jar: put it down where the cursor is (a new empty jar appears in the hand),
        /// or let the fireflies go if there is no room for another jar. Net: let the netted fireflies go.
        /// Returns true if it did something.
        /// </summary>
        public bool RightClickTool(FireflyTool tool, float x, float y)
        {
            if (_fadingAll) return false;
            if (tool == FireflyTool.Jar)
            {
                if (_jars.Count < MaxJars)
                {
                    List<JarFly> contents = new List<JarFly>(_held);
                    _held.Clear();
                    return AddJar(x, y + JarH * 0.5f, contents);
                }
                if (_held.Count > 0) { ReleaseAll(_held, x, y - JarH * 0.5f, false); return true; }
                return false;
            }
            if (tool == FireflyTool.Net && _net.Count > 0)
            {
                ReleaseAll(_net, x + _facing * 34f, y - 34f, false);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Leaving the season
        // ------------------------------------------------------------------

        /// <summary>The weather changes: every jar and the net open and the fireflies fly away.</summary>
        public void StartFadingAll()
        {
            CancelTool();
            _fadingAll = true;
            if (_cursorOnScreen) ReleaseAll(_held, _toolX, _toolY - JarH * 0.5f, true);
            else _held.Clear();
            ReleaseAll(_net, _toolX, _toolY - 30f, true);
            foreach (FireflyJar j in _jars)
            {
                ReleaseAll(j.Flies, j.X, j.Y - JarH, true);
                j.LidOpen = 1f;
            }
        }

        public void StopFadingAll()
        {
            _fadingAll = false;
            foreach (FireflyJar j in _jars) j.Alpha = 1f;
        }

        // ------------------------------------------------------------------
        // Per-frame update
        // ------------------------------------------------------------------

        public void Update(WindowManager winMgr, int mouseX, int mouseY, int screenW, int screenH, int floorY)
        {
            _screenW = screenW; _screenH = screenH; _floorY = floorY;
            _tick += 1f;
            _cursorOnScreen = mouseX > -9000;
            if (_cursorOnScreen && _dragJar == null && !_toolDown)
            {
                _prevToolX = _toolX; _prevToolY = _toolY;
                _toolX = mouseX; _toolY = mouseY;
            }

            FireflyTool held = _toolDown ? _activeTool : FireflyTools.Current;

            // Sweeping the held jar or the net through fireflies catches them
            float speed = (float)Math.Sqrt((_toolX - _prevToolX) * (_toolX - _prevToolX) + (_toolY - _prevToolY) * (_toolY - _prevToolY));
            float targetTilt = Math.Max(-28f, Math.Min(28f, (_toolX - _prevToolX) * 2.2f));
            _tilt += (targetTilt - _tilt) * 0.2f;
            if (_toolDown && !_fadingAll)
            {
                if (_activeTool == FireflyTool.Jar) Catch(_held, JarCapacity, _toolX, _toolY - JarH * 0.5f, 24f + Math.Min(12f, speed));
                else if (_activeTool == FireflyTool.Net) Catch(_net, NetCapacity, _toolX + _facing * 30f, _toolY - 30f, 34f + Math.Min(14f, speed));
            }
            if (_swing > 0f) _swing = Math.Max(0f, _swing - 0.06f);

            foreach (JarFly f in _held) UpdateFly(f, JarHalfW - 5f, -JarH + 8f, -5f);
            foreach (JarFly f in _net) UpdateFly(f, 9f, -12f, 8f);

            for (int i = _jars.Count - 1; i >= 0; i--)
            {
                FireflyJar j = _jars[i];
                if (j.LidOpen > 0f) j.LidOpen = Math.Max(0f, j.LidOpen - 0.02f);
                if (_fadingAll)
                {
                    j.Alpha -= 0.025f;
                    if (j.Alpha <= 0f) { _jars.RemoveAt(i); continue; }
                }
                foreach (JarFly f in j.Flies) UpdateFly(f, JarHalfW - 5f, -JarH + 8f, -5f);
                if (j.Grabbed || j.Carried) continue;

                if (j.Window != IntPtr.Zero)
                {
                    Rectangle r;
                    bool moved;
                    if (winMgr != null && winMgr.TryGetWindowCurrentBounds(j.Window, out r, out moved)) { j.X = r.Left + j.WinOffsetX; j.Y = r.Top; }
                    else { j.Window = IntPtr.Zero; j.Falling = true; j.PrevY = j.Y; }
                }
                else if (j.Falling)
                {
                    j.PrevY = j.Y;
                    j.Vy = Math.Min(16f, j.Vy + 0.9f);
                    j.Y += j.Vy;
                    IntPtr hit;
                    int top;
                    float offX;
                    if (winMgr != null && winMgr.CheckLedgeCollision(j.X, j.Y, j.PrevY, out hit, out top, out offX) && j.PrevY <= top)
                    {
                        j.Y = top; j.Window = hit; j.WinOffsetX = offX; j.Falling = false; j.Vy = 0f;
                    }
                    else if (j.Y >= _floorY) { j.Y = _floorY; j.Falling = false; j.Vy = 0f; }
                }
            }
            if (_fadingAll && !HasItems) _fadingAll = false;
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        private static readonly Color[] FlyColors =
        {
            Color.FromArgb(205, 255, 90), Color.FromArgb(160, 255, 110), Color.FromArgb(255, 210, 85), Color.FromArgb(140, 255, 200)
        };

        private static float LitAmount(List<JarFly> flies)
        {
            float s = 0f;
            foreach (JarFly f in flies) s += 0.25f + 0.75f * f.Glow;
            return s;
        }

        /// <summary>Glass jar with a metal lid; (x, y) is the bottom centre. Fireflies inside glow through the glass.</summary>
        public static void DrawJar(Graphics g, float x, float y, float tilt, List<JarFly> flies, float lidOpen, float alpha)
        {
            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(x, y);
                g.RotateTransform(tilt);
                float hw = JarHalfW, h = JarH;

                // Warm light the fireflies give off around the jar
                float lit = flies != null ? LitAmount(flies) : 0f;
                if (lit > 0.05f)
                {
                    ChristmasAssets.DrawSoftGlow(g, 0f, -h * 0.45f, 26f + Math.Min(12f, lit) * 4.5f,
                        Color.FromArgb(205, 255, 110), (int)(Math.Min(170f, 40f + lit * 22f) * alpha));
                }

                using (GraphicsPath body = new GraphicsPath())
                {
                    body.AddArc(-hw, -h + 4f, 8f, 8f, 180, 90);
                    body.AddLine(-hw + 4f, -h + 4f, -hw + 6f, -h);
                    body.AddLine(hw - 6f, -h, hw - 4f, -h + 4f);
                    body.AddArc(hw - 8f, -h + 4f, 8f, 8f, 270, 90);
                    body.AddArc(hw - 10f, -10f, 10f, 10f, 0, 90);
                    body.AddArc(-hw, -10f, 10f, 10f, 90, 90);
                    body.CloseFigure();

                    // Glass tint
                    using (LinearGradientBrush glass = new LinearGradientBrush(new PointF(-hw, 0f), new PointF(hw, 0f),
                        Color.FromArgb((int)(70 * alpha), 200, 230, 255), Color.FromArgb((int)(40 * alpha), 160, 200, 235)))
                    {
                        g.FillPath(glass, body);
                    }

                    // Fireflies inside, clipped to the glass
                    if (flies != null && flies.Count > 0)
                    {
                        Region old = g.Clip;
                        g.SetClip(body, CombineMode.Intersect);
                        foreach (JarFly f in flies)
                        {
                            float b = 0.2f + 0.8f * f.Glow;
                            Color c = FlyColors[f.Palette % FlyColors.Length];
                            ChristmasAssets.DrawSoftGlow(g, f.X, f.Y, f.Size * (5f + 6f * b), c, (int)(200 * b * alpha));
                            using (SolidBrush dot = new SolidBrush(Color.FromArgb((int)((120 + 135 * b) * alpha), 255, 255, 215)))
                            {
                                g.FillEllipse(dot, f.X - f.Size * 0.6f, f.Y - f.Size * 0.6f, f.Size * 1.2f, f.Size * 1.2f);
                            }
                        }
                        g.Clip = old;
                        old.Dispose();
                    }

                    using (Pen rim = new Pen(Color.FromArgb((int)(170 * alpha), 210, 232, 250), 1.3f)) g.DrawPath(rim, body);
                }

                // Glass reflections
                using (Pen shine = new Pen(Color.FromArgb((int)(150 * alpha), 255, 255, 255), 1.8f))
                {
                    shine.StartCap = LineCap.Round; shine.EndCap = LineCap.Round;
                    g.DrawLine(shine, -hw + 5f, -h + 12f, -hw + 5f, -14f);
                }
                using (Pen shine2 = new Pen(Color.FromArgb((int)(70 * alpha), 255, 255, 255), 1.1f))
                {
                    g.DrawLine(shine2, hw - 6f, -h + 14f, hw - 6f, -24f);
                }

                // Lid (tips up when opened)
                GraphicsState ls = g.Save();
                g.TranslateTransform(hw - 4f, -h);
                g.RotateTransform(110f * Math.Max(0f, Math.Min(1f, lidOpen)));   // hinged on the right, swings up and back
                using (LinearGradientBrush lid = new LinearGradientBrush(new PointF(-2f * hw, 0f), new PointF(0f, 0f),
                    Color.FromArgb((int)(255 * alpha), 200, 160, 70), Color.FromArgb((int)(255 * alpha), 130, 95, 35)))
                {
                    using (GraphicsPath lp = VectorIcons.CreateRoundedRect(new RectangleF(-2f * hw + 2f, -7f, 2f * hw - 4f, 8f), 2.5f)) g.FillPath(lid, lp);
                }
                using (Pen ridge = new Pen(Color.FromArgb((int)(120 * alpha), 90, 65, 25), 0.8f))
                {
                    for (float rx = -2f * hw + 6f; rx < -4f; rx += 3.2f) g.DrawLine(ridge, rx, -6f, rx, 0f);
                }
                g.Restore(ls);
            }
            finally { g.Restore(st); }
        }

        /// <summary>Butterfly net; (x, y) is where the cursor holds the handle.</summary>
        public static void DrawNet(Graphics g, float x, float y, int facing, float swing, List<JarFly> flies, float alpha)
        {
            DrawNetAt(g, x, y, facing, -18f + (float)Math.Sin(swing * Math.PI) * 35f, 1f, flies, alpha, false);
        }

        /// <summary>Butterfly net held at (x, y), turned by rotation degrees (negative = raised) and scaled.</summary>
        public static void DrawNetAt(Graphics g, float x, float y, int facing, float rotation, float scale, List<JarFly> flies, float alpha, bool greenRim)
        {
            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(x, y);
                g.ScaleTransform(facing < 0 ? -scale : scale, scale);
                g.RotateTransform(rotation);

                using (Pen handle = new Pen(Color.FromArgb((int)(255 * alpha), 170, 120, 70), 3.4f))
                {
                    handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                    g.DrawLine(handle, -6f, 10f, 22f, -18f);
                }

                float cx = 34f, cy = -30f, rr = 15f;
                // Mesh bag hanging below the ring
                using (GraphicsPath bag = new GraphicsPath())
                {
                    bag.AddArc(cx - rr, cy - rr * 0.4f, rr * 2f, rr * 0.8f, 0, 180);
                    bag.AddBezier(new PointF(cx - rr, cy), new PointF(cx - rr, cy + 16f), new PointF(cx - 3f, cy + 24f), new PointF(cx + 2f, cy + 22f));
                    bag.AddBezier(new PointF(cx + 2f, cy + 22f), new PointF(cx + 8f, cy + 20f), new PointF(cx + rr, cy + 12f), new PointF(cx + rr, cy));
                    bag.CloseFigure();
                    using (SolidBrush mesh = new SolidBrush(Color.FromArgb((int)(60 * alpha), 235, 240, 250))) g.FillPath(mesh, bag);
                    using (Pen line = new Pen(Color.FromArgb((int)(110 * alpha), 235, 240, 250), 0.7f))
                    {
                        Region old = g.Clip;
                        g.SetClip(bag, CombineMode.Intersect);
                        for (float k = -rr; k <= rr + 10f; k += 4f)
                        {
                            g.DrawLine(line, cx + k, cy - 4f, cx + k - 10f, cy + 26f);
                            g.DrawLine(line, cx + k - 10f, cy - 4f, cx + k, cy + 26f);
                        }
                        g.Clip = old;
                        old.Dispose();
                    }

                    if (flies != null)
                    {
                        foreach (JarFly f in flies)
                        {
                            float b = 0.2f + 0.8f * f.Glow;
                            float fx = cx + f.X, fy = cy + 8f + f.Y * 0.8f;
                            ChristmasAssets.DrawSoftGlow(g, fx, fy, f.Size * (5f + 5f * b), FlyColors[f.Palette % FlyColors.Length], (int)(190 * b * alpha));
                        }
                    }
                }
                using (Pen ring = greenRim ? new Pen(Color.FromArgb((int)(255 * alpha), 70, 150, 70), 2.4f) : new Pen(Color.FromArgb((int)(255 * alpha), 90, 95, 105), 2f))
                {
                    g.DrawEllipse(ring, cx - rr, cy - rr * 0.4f, rr * 2f, rr * 0.8f);
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Fireflies glowing inside a net drawn in a character picture; (x, y) is inside the mesh bag.</summary>
        public static void DrawFliesInBag(Graphics g, float x, float y, List<JarFly> flies, float alpha)
        {
            if (flies == null || flies.Count == 0 || alpha <= 0.01f) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float lit = LitAmount(flies);
            ChristmasAssets.DrawSoftGlow(g, x, y, 14f + Math.Min(8f, lit) * 3f, Color.FromArgb(205, 255, 110), (int)(Math.Min(140f, 30f + lit * 20f) * alpha));
            foreach (JarFly f in flies)
            {
                float b = 0.2f + 0.8f * f.Glow;
                float fx = x + f.X * 0.55f, fy = y + 2f + f.Y * 0.45f;
                ChristmasAssets.DrawSoftGlow(g, fx, fy, f.Size * (4f + 5f * b), FlyColors[f.Palette % FlyColors.Length], (int)(200 * b * alpha));
                using (SolidBrush dot = new SolidBrush(Color.FromArgb((int)((110 + 145 * b) * alpha), 255, 255, 215)))
                {
                    g.FillEllipse(dot, fx - f.Size * 0.55f, fy - f.Size * 0.55f, f.Size * 1.1f, f.Size * 1.1f);
                }
            }
            g.SmoothingMode = old;
        }

        /// <summary>Standing jars (drawn behind the free-flying fireflies).</summary>
        public void Draw(Graphics g)
        {
            foreach (FireflyJar j in _jars) if (!j.Carried) DrawJar(g, j.X, j.Y, 0f, j.Flies, j.LidOpen, Math.Max(0f, j.Alpha));
        }

        /// <summary>The held jar or net at the cursor.</summary>
        public void DrawToolOverlay(Graphics g)
        {
            if (_fadingAll || (!_cursorOnScreen && !_toolDown)) return;
            FireflyTool tool = _toolDown ? _activeTool : FireflyTools.Current;
            if (tool == FireflyTool.Jar) DrawJar(g, _toolX, _toolY + JarH * 0.5f, _tilt, _held, 0f, 0.97f);
            else if (tool == FireflyTool.Net) DrawNet(g, _toolX, _toolY, _facing, _swing, _net, 0.97f);
        }

        /// <summary>Draws a tool icon fitted into a box (panel tiles).</summary>
        public static void DrawIcon(Graphics g, FireflyTool tool, RectangleF box, Color handColor, List<JarFly> sample)
        {
            if (tool == FireflyTool.Jar)
            {
                float s = Math.Min(box.Width / 40f, box.Height / 56f);
                GraphicsState st = g.Save();
                g.TranslateTransform(box.X + box.Width * 0.5f, box.Y + box.Height * 0.5f + 25f * s);
                g.ScaleTransform(s, s);
                DrawJar(g, 0f, 0f, 0f, sample, 0f, 1f);
                g.Restore(st);
            }
            else if (tool == FireflyTool.Net)
            {
                float s = Math.Min(box.Width / 58f, box.Height / 56f);
                GraphicsState st = g.Save();
                g.TranslateTransform(box.X + box.Width * 0.5f - 18f * s, box.Y + box.Height * 0.5f + 12f * s);
                g.ScaleTransform(s, s);
                DrawNet(g, 0f, 0f, 1, 0f, null, 1f);
                g.Restore(st);
            }
            else
            {
                float s = Math.Min(box.Width / 22f, box.Height / 28f);
                LeafToolArt.DrawHand(g, box.X + box.Width * 0.5f - s, box.Y + box.Height * 0.5f, s, 1f, handColor);
            }
        }

        /// <summary>A few sample fireflies for the panel icon.</summary>
        public static List<JarFly> SampleFlies()
        {
            List<JarFly> l = new List<JarFly>();
            float[][] pos = { new float[] { -6f, -30f, 1f }, new float[] { 5f, -18f, 0.4f }, new float[] { -2f, -12f, 0.8f }, new float[] { 7f, -34f, 0.2f } };
            for (int i = 0; i < pos.Length; i++)
            {
                JarFly f = new JarFly();
                f.X = pos[i][0]; f.Y = pos[i][1]; f.Glow = pos[i][2]; f.Size = 1.8f; f.Palette = i % 3;
                l.Add(f);
            }
            return l;
        }
    }
}
