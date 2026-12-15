using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    public enum SakuraTool
    {
        Hand,
        Fan
    }

    /// <summary>The tool picked in the Sakura toolbar. Shared across monitors.</summary>
    public static class SakuraTools
    {
        private static volatile SakuraTool _current = SakuraTool.Hand;
        public static SakuraTool Current { get { return _current; } set { _current = value; } }
    }

    public class GroundPetal
    {
        public float X, Y, PrevY, Vx, Vy;
        public float Angle, Spin, Size, Phase;
        public int ColorIdx;
        public float Alpha = 1f;
        public bool Flying;
        public bool Fading;
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;
        public int Age;
    }

    public class SakuraTree
    {
        public float X, Y;      // Y = ground baseline
        public float Scale = 1f;
        public float Alpha = 1f;
        public float SwayPhase;
        public int ShakeTimer;
        public int ShedTimer = 24;

        public RectangleF GetBounds()
        {
            float w = 120f * Scale, h = 175f * Scale;
            return new RectangleF(X - w * 0.5f, Y - h, w, h + 4f);
        }
    }

    public class HanamiMat
    {
        public float X, Y;      // Y = ground baseline
        public float Width = 128f;
        public float Alpha = 1f;

        public RectangleF GetBounds()
        {
            return new RectangleF(X - Width * 0.5f, Y - 34f, Width, 38f);
        }
    }

    public class SakuraLantern
    {
        public float X, Y;      // Y = ground baseline
        public float PoleHeight = 126f;
        public float Alpha = 1f;
        public float SwingAngle;
        public float SwingVel;

        public float HeadX { get { return X + 18f; } }
        public float HeadY { get { return Y - PoleHeight + 24f; } }

        public RectangleF GetBounds()
        {
            return new RectangleF(X - 14f, Y - PoleHeight - 4f, 48f, PoleHeight + 8f);
        }
    }

    /// <summary>
    /// Sakura ground/window petals, folding Sensu fan, sakura trees, Hanami picnic mats,
    /// and swinging Chochin paper lanterns. Called under overlay's interaction lock.
    /// </summary>
    public class SakuraManager
    {
        public const int MaxLoosePetals = 180;
        public const int MaxFlyingPetals = 240;
        public const int MaxTrees = 2;
        public const int MaxMats = 2;
        public const int MaxLanterns = 3;

        public static readonly Color[] Palette = new Color[]
        {
            Color.FromArgb(255, 183, 207),
            Color.FromArgb(255, 209, 225),
            Color.FromArgb(255, 156, 188),
            Color.FromArgb(255, 240, 245)
        };

        private readonly List<GroundPetal> _petals = new List<GroundPetal>();
        private readonly List<SakuraTree> _trees = new List<SakuraTree>();
        private readonly List<HanamiMat> _mats = new List<HanamiMat>();
        private readonly List<SakuraLantern> _lanterns = new List<SakuraLantern>();
        private readonly Random _rand = new Random();

        private bool _fadingAll = false;
        private int _screenW = 1920, _screenH = 1080, _floorY = 1040;
        private float _tick = 0f;

        // Fan tool & prop dragging state
        private SakuraTool _activeTool = SakuraTool.Hand;
        private bool _fanDown = false;
        private float _toolX = -9999f, _toolY = -9999f, _prevToolX = 0f;
        private int _fanDir = 1;
        private float _fanSpeed = 0f;
        private float _fanWave = 0f;
        private bool _cursorOnScreen = false;

        private SakuraTree _dragTree = null;
        private HanamiMat _dragMat = null;
        private SakuraLantern _dragLantern = null;
        private float _dragOffsetX = 0f;

        public IList<SakuraTree> Trees { get { return _trees.AsReadOnly(); } }
        public IList<HanamiMat> Mats { get { return _mats.AsReadOnly(); } }
        public IList<SakuraLantern> Lanterns { get { return _lanterns.AsReadOnly(); } }
        public int TreeCount { get { return _trees.Count; } }
        public int MatCount { get { return _mats.Count; } }
        public int LanternCount { get { return _lanterns.Count; } }
        public int LoosePetalCount { get { return _petals.Count; } }
        public bool IsToolActive { get { return _fanDown || _dragTree != null || _dragMat != null || _dragLantern != null; } }
        public bool HasItems { get { return _petals.Count > 0 || _trees.Count > 0 || _mats.Count > 0 || _lanterns.Count > 0; } }

        // ------------------------------------------------------------------
        // Palette & single petal rendering
        // ------------------------------------------------------------------

        public static int ColorIndexOf(Color c)
        {
            int best = 0, bestD = int.MaxValue;
            for (int i = 0; i < Palette.Length; i++)
            {
                int d = Math.Abs(Palette[i].R - c.R) + Math.Abs(Palette[i].G - c.G) + Math.Abs(Palette[i].B - c.B);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        public static void DrawSinglePetal(Graphics g, float x, float y, float angleDeg, float size, int colorIdx, float alpha)
        {
            int ci = Math.Max(0, Math.Min(Palette.Length - 1, colorIdx));
            int a = Math.Max(0, Math.Min(255, (int)(235f * alpha)));
            if (a <= 2) return;
            double rad = angleDeg * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad), sin = (float)Math.Sin(rad);

            // Notched sakura petal shape (rounded sides, pointed base, subtle V notch at tip)
            float[] ux = { 0f, 0.36f, 0.56f, 0.42f, 0.14f, 0f, -0.14f, -0.42f, -0.56f, -0.36f };
            float[] uy = { 0.58f, 0.25f, -0.18f, -0.55f, -0.58f, -0.38f, -0.58f, -0.55f, -0.18f, 0.25f };
            PointF[] pts = new PointF[ux.Length];
            for (int i = 0; i < ux.Length; i++)
            {
                float px = ux[i] * size;
                float py = uy[i] * size;
                pts[i] = new PointF(x + px * cos - py * sin, y + px * sin + py * cos);
            }

            Color col = Palette[ci];
            using (SolidBrush br = new SolidBrush(Color.FromArgb(a, col)))
            using (Pen vein = new Pen(Color.FromArgb(Math.Max(0, Math.Min(255, (int)(110f * alpha))), 228, 118, 152), 0.9f))
            {
                g.FillPolygon(br, pts);
                g.DrawLine(vein, x + 0.45f * size * (-sin), y + 0.45f * size * cos,
                    x - 0.2f * size * (-sin), y - 0.2f * size * cos);
            }
        }

        // ------------------------------------------------------------------
        // Landed, window-ledge, and swirling petals
        // ------------------------------------------------------------------

        public void AddLanded(float x, float floorY, float size, float angle, Color color)
        {
            if (_fadingAll || x < 0f || x > _screenW) return;
            if (_rand.Next(0, 100) >= 45) return; // keep a natural scattered pink drift
            GroundPetal p = new GroundPetal();
            p.X = x;
            p.Y = floorY - (float)(0.8 + _rand.NextDouble() * 4.5);
            p.Size = Math.Max(6.5f, Math.Min(10.5f, size * 0.55f));
            p.Angle = angle;
            p.ColorIdx = ColorIndexOf(color);
            _petals.Add(p);
            TrimPetals();
        }

        public void AddOnWindow(float x, int windowTop, IntPtr hwnd, float offsetX, float size, float angle, Color color)
        {
            if (_fadingAll || hwnd == IntPtr.Zero) return;
            if (_rand.Next(0, 100) >= 42) return;
            GroundPetal p = new GroundPetal();
            p.X = x;
            p.Y = windowTop - 2.5f;
            p.Size = Math.Max(6.5f, Math.Min(10.5f, size * 0.55f));
            p.Angle = angle;
            p.ColorIdx = ColorIndexOf(color);
            p.Window = hwnd;
            p.WinOffsetX = offsetX;
            _petals.Add(p);
            TrimPetals();
        }

        public bool HasWindowPetalsNear(float x, float y)
        {
            for (int i = 0; i < _petals.Count; i++)
            {
                GroundPetal p = _petals[i];
                if (p.Flying || p.Fading || p.Window == IntPtr.Zero) continue;
                if (Math.Abs(p.X - x) < 70f && y >= p.Y - 45f && y <= p.Y + 35f) return true;
            }
            return false;
        }

        public void KickPetalsAt(float x, float y, IntPtr window, int moveDir, float strength = 1f)
        {
            int kicked = 0;
            int maxKick = strength > 1.2f ? 3 : 2;
            for (int i = 0; i < _petals.Count && kicked < maxKick; i++)
            {
                GroundPetal p = _petals[i];
                if (p.Flying || p.Fading || p.Window != window) continue;
                if (Math.Abs(p.X - x) >= 24f || Math.Abs(p.Y - y) >= 24f) continue;
                int dir = moveDir != 0 ? moveDir : (_rand.Next(0, 2) == 0 ? 1 : -1);
                float vx = (-dir * (0.85f + (float)_rand.NextDouble() * 1.15f) + (float)(_rand.NextDouble() - 0.5) * 0.8f) * strength;
                float vy = -(1.4f + (float)_rand.NextDouble() * 1.4f) * strength;
                LiftPetal(p, vx, vy);
                kicked++;
            }
        }

        public void SpawnSwirlPetal(float x, float y, float vx, float vy, int colorIdx = -1, float size = 7.5f)
        {
            int ci = (colorIdx >= 0 && colorIdx < Palette.Length) ? colorIdx : _rand.Next(0, Palette.Length);
            GroundPetal p = new GroundPetal();
            p.X = x; p.Y = y; p.PrevY = y;
            p.Vx = vx; p.Vy = vy;
            p.ColorIdx = ci;
            p.Size = size;
            p.Angle = (float)(_rand.NextDouble() * 360.0);
            p.Spin = (float)((_rand.NextDouble() - 0.5) * 18.0);
            p.Phase = (float)(_rand.NextDouble() * Math.PI * 2.0);
            p.Flying = true;
            _petals.Add(p);

            if (_petals.Count > MaxLoosePetals + MaxFlyingPetals)
            {
                for (int i = 0; i < _petals.Count && _petals.Count > MaxLoosePetals + MaxFlyingPetals; i++)
                {
                    if (!_petals[i].Flying) { _petals.RemoveAt(i); i--; }
                }
            }
        }

        public void SpawnPetalTossShower(float x, float y, float vxBias, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float px = x + (float)(_rand.NextDouble() * 28.0 - 14.0);
                float py = y + (float)(_rand.NextDouble() * 20.0 - 10.0);
                float vx = vxBias + (float)(_rand.NextDouble() * 4.4 - 2.2);
                float vy = -(3.0f + (float)(_rand.NextDouble() * 2.4));
                float sz = 7.0f + (float)(_rand.NextDouble() * 2.4);
                SpawnSwirlPetal(px, py, vx, vy, -1, sz);
            }
        }

        private void LiftPetal(GroundPetal p, float vx, float vy)
        {
            p.Flying = true;
            p.Window = IntPtr.Zero;
            p.PrevY = p.Y;
            p.Vx = vx;
            p.Vy = vy;
            p.Spin = (float)((_rand.NextDouble() - 0.5) * 18.0);
            p.Phase = (float)(_rand.NextDouble() * Math.PI * 2.0);
        }

        private void TrimPetals()
        {
            int resting = 0;
            for (int i = 0; i < _petals.Count; i++) if (!_petals[i].Fading) resting++;
            for (int i = 0; i < _petals.Count && resting > MaxLoosePetals; i++)
            {
                if (!_petals[i].Fading && !_petals[i].Flying)
                {
                    _petals[i].Fading = true;
                    resting--;
                }
            }
        }

        // ------------------------------------------------------------------
        // Sakura Trees, Hanami Mats & Paper Lanterns
        // ------------------------------------------------------------------

        public bool AddTree(float x = -1f)
        {
            if (_trees.Count >= MaxTrees || _fadingAll) return false;
            int w = _screenW > 0 ? _screenW : 1920;
            if (x < 0f) x = w * (_trees.Count == 0 ? 0.28f : 0.72f);
            SakuraTree t = new SakuraTree();
            t.X = Math.Max(75f, Math.Min(w - 75f, x));
            t.Y = _floorY;
            t.SwayPhase = (float)(_rand.NextDouble() * Math.PI * 2.0);
            _trees.Add(t);
            return true;
        }

        public SakuraTree HitTree(float x, float y)
        {
            for (int i = _trees.Count - 1; i >= 0; i--)
            {
                if (_trees[i].GetBounds().Contains(x, y)) return _trees[i];
            }
            return null;
        }

        public void ShakeTree(SakuraTree t)
        {
            if (t == null) return;
            t.ShakeTimer = 44;
            for (int k = 0; k < 28; k++)
            {
                float px = t.X + (float)((_rand.NextDouble() - 0.5) * 96.0 * t.Scale);
                float py = t.Y - (95f + (float)_rand.NextDouble() * 68f) * t.Scale;
                float vx = (float)((_rand.NextDouble() - 0.5) * 5.2);
                float vy = -(0.6f + (float)_rand.NextDouble() * 2.4f);
                SpawnSwirlPetal(px, py, vx, vy, -1, 7.2f + (float)_rand.NextDouble() * 2.4f);
            }
        }

        public void ShakeOrRemoveTree(SakuraTree t)
        {
            if (t == null) return;
            if (t.ShakeTimer > 0)
            {
                _trees.Remove(t);
                for (int k = 0; k < 14; k++)
                {
                    SpawnSwirlPetal(t.X + (float)(_rand.NextDouble() - 0.5) * 55f,
                        t.Y - 60f - (float)_rand.NextDouble() * 70f,
                        (float)(_rand.NextDouble() - 0.5) * 4f,
                        -(1.0f + (float)_rand.NextDouble() * 2f), -1, 7.5f);
                }
            }
            else
            {
                ShakeTree(t);
            }
        }

        public bool AddMat(float x = -1f)
        {
            if (_mats.Count >= MaxMats || _fadingAll) return false;
            int w = _screenW > 0 ? _screenW : 1920;
            if (x < 0f)
            {
                if (_mats.Count < _trees.Count) x = _trees[_mats.Count].X + 12f;
                else x = w * (_mats.Count == 0 ? 0.36f : 0.64f);
            }
            HanamiMat m = new HanamiMat();
            m.X = Math.Max(80f, Math.Min(w - 80f, x));
            m.Y = _floorY;
            _mats.Add(m);
            return true;
        }

        public HanamiMat HitMat(float x, float y)
        {
            for (int i = _mats.Count - 1; i >= 0; i--)
            {
                RectangleF r = _mats[i].GetBounds();
                r.Inflate(6f, 6f);
                if (r.Contains(x, y)) return _mats[i];
            }
            return null;
        }

        public void RemoveMat(HanamiMat m)
        {
            if (m == null) return;
            _mats.Remove(m);
            for (int k = 0; k < 8; k++)
            {
                SpawnSwirlPetal(m.X + (float)(_rand.NextDouble() - 0.5) * 70f, m.Y - 12f,
                    (float)(_rand.NextDouble() - 0.5) * 3f, -(1.2f + (float)_rand.NextDouble() * 1.5f), -1, 7f);
            }
        }

        public bool AddLantern(float x = -1f)
        {
            if (_lanterns.Count >= MaxLanterns || _fadingAll) return false;
            int w = _screenW > 0 ? _screenW : 1920;
            if (x < 0f) x = w * (0.20f + _lanterns.Count * 0.28f);
            SakuraLantern l = new SakuraLantern();
            l.X = Math.Max(45f, Math.Min(w - 45f, x));
            l.Y = _floorY;
            l.SwingVel = 0.04f;
            _lanterns.Add(l);
            return true;
        }

        public SakuraLantern HitLantern(float x, float y)
        {
            for (int i = _lanterns.Count - 1; i >= 0; i--)
            {
                RectangleF r = _lanterns[i].GetBounds();
                r.Inflate(6f, 6f);
                if (r.Contains(x, y)) return _lanterns[i];
            }
            return null;
        }

        public void RemoveLantern(SakuraLantern l)
        {
            if (l == null) return;
            _lanterns.Remove(l);
        }

        public void NudgeLantern(SakuraLantern l, float impulse)
        {
            if (l == null) return;
            l.SwingVel = Math.Max(-0.22f, Math.Min(0.22f, l.SwingVel + impulse));
        }

        // ------------------------------------------------------------------
        // Lifecycle
        // ------------------------------------------------------------------

        public void StartFadingAll()
        {
            CancelTool();
            _fadingAll = true;
        }

        public void StopFadingAll()
        {
            _fadingAll = false;
            for (int i = 0; i < _petals.Count; i++) { _petals[i].Alpha = 1f; _petals[i].Fading = false; }
            for (int i = 0; i < _trees.Count; i++) _trees[i].Alpha = 1f;
            for (int i = 0; i < _mats.Count; i++) _mats[i].Alpha = 1f;
            for (int i = 0; i < _lanterns.Count; i++) _lanterns[i].Alpha = 1f;
            TrimPetals();
        }

        public void Clear()
        {
            CancelTool();
            _petals.Clear();
            _trees.Clear();
            _mats.Clear();
            _lanterns.Clear();
        }

        // ------------------------------------------------------------------
        // Mouse tools (Hand drag / Folding Sensu fan)
        // ------------------------------------------------------------------

        public bool BeginTool(SakuraTool tool, float x, float y, WindowManager winMgr)
        {
            CancelTool();
            if (_fadingAll) return false;
            _activeTool = tool;
            _toolX = x; _toolY = y; _prevToolX = x;

            if (tool == SakuraTool.Hand)
            {
                SakuraLantern l = HitLantern(x, y);
                if (l != null) { _dragLantern = l; _dragOffsetX = x - l.X; NudgeLantern(l, 0.06f); return true; }
                HanamiMat m = HitMat(x, y);
                if (m != null) { _dragMat = m; _dragOffsetX = x - m.X; return true; }
                SakuraTree t = HitTree(x, y);
                if (t != null) { _dragTree = t; _dragOffsetX = x - t.X; ShakeTree(t); return true; }
                return false;
            }

            if (tool == SakuraTool.Fan)
            {
                _fanDown = true;
                _fanSpeed = 1f;
                return true;
            }
            return false;
        }

        public void MoveTool(float x, float y, WindowManager winMgr)
        {
            float dx = x - _prevToolX;
            _prevToolX = x;
            _toolX = x; _toolY = y;
            if (Math.Abs(dx) > 1.2f) _fanDir = dx > 0 ? 1 : -1;

            int w = _screenW > 0 ? _screenW : 1920;
            if (_dragLantern != null)
            {
                _dragLantern.X = Math.Max(45f, Math.Min(w - 45f, x - _dragOffsetX));
                _dragLantern.Y = _floorY;
                _dragLantern.SwingVel = Math.Max(-0.18f, Math.Min(0.18f, -dx * 0.008f));
            }
            else if (_dragMat != null)
            {
                _dragMat.X = Math.Max(80f, Math.Min(w - 80f, x - _dragOffsetX));
                _dragMat.Y = _floorY;
            }
            else if (_dragTree != null)
            {
                _dragTree.X = Math.Max(75f, Math.Min(w - 75f, x - _dragOffsetX));
                _dragTree.Y = _floorY;
            }
            else if (_fanDown)
            {
                _fanSpeed = Math.Min(1.6f, 0.9f + Math.Min(25f, Math.Abs(dx)) * 0.03f);
            }
        }

        public void EndTool(float x, float y, WindowManager winMgr)
        {
            MoveTool(x, y, winMgr);
            CancelTool();
        }

        public void CancelTool()
        {
            _fanDown = false;
            _fanSpeed = 0f;
            _dragTree = null;
            _dragMat = null;
            _dragLantern = null;
        }

        public bool TryGetFanSwirl(out float fx, out float fy, out int dir, out float strength)
        {
            fx = _toolX;
            fy = _toolY;
            dir = _fanDir;
            strength = _fanDown ? Math.Max(0.8f, _fanSpeed) : 0f;
            return _fanDown && _activeTool == SakuraTool.Fan;
        }

        public static float FanStrengthAt(float fx, float fy, int dir, float x, float y)
        {
            const float reach = 250f;
            float along = (x - fx) * dir;
            if (along < -25f || along > reach) return 0f;
            float spread = 52f + Math.Max(0f, along) * 0.48f;
            float off = Math.Abs(y - fy);
            if (off > spread) return 0f;
            float a = 1f - Math.Max(0f, along) / reach;
            float b = 1f - off / spread * 0.55f;
            return a * b;
        }

        private void ApplyFan()
        {
            float str = Math.Max(0.85f, _fanSpeed);
            for (int i = 0; i < _petals.Count; i++)
            {
                GroundPetal p = _petals[i];
                float s = FanStrengthAt(_toolX, _toolY, _fanDir, p.X, p.Y);
                if (s <= 0f) continue;
                if (!p.Flying) LiftPetal(p, _fanDir * s * 1.4f * str, -s * 2.2f);
                p.Vx += _fanDir * s * 1.35f * str;
                p.Vy -= s * (1.1f + (float)_rand.NextDouble() * 0.5f);
            }
            for (int i = 0; i < _lanterns.Count; i++)
            {
                SakuraLantern l = _lanterns[i];
                float s = FanStrengthAt(_toolX, _toolY, _fanDir, l.HeadX, l.HeadY);
                if (s > 0.1f) NudgeLantern(l, _fanDir * s * 0.025f);
            }
            for (int i = 0; i < _trees.Count; i++)
            {
                SakuraTree t = _trees[i];
                float s = FanStrengthAt(_toolX, _toolY, _fanDir, t.X, t.Y - 105f);
                if (s > 0.25f && _rand.Next(0, 6) == 0)
                {
                    SpawnSwirlPetal(t.X + (float)(_rand.NextDouble() - 0.5) * 80f, t.Y - 95f - (float)_rand.NextDouble() * 55f,
                        _fanDir * (1.8f + s * 2.5f), -(0.4f + (float)_rand.NextDouble() * 1.2f), -1, 7.5f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Per-frame update
        // ------------------------------------------------------------------

        public void Update(WindowManager winMgr, int mouseX, int mouseY, int screenW, int screenH, int floorY, float wind)
        {
            _screenW = screenW;
            _screenH = screenH;
            _floorY = floorY;
            _tick += 1f;
            _cursorOnScreen = mouseX > -9000;

            if (!_fanDown && _cursorOnScreen && _dragTree == null && _dragMat == null && _dragLantern == null)
            {
                _toolX = mouseX;
                _toolY = mouseY;
            }
            if (_fanDown && _activeTool == SakuraTool.Fan)
            {
                if (_cursorOnScreen) { _toolX = mouseX; _toolY = mouseY; }
                _fanWave += 0.26f;
                ApplyFan();
            }

            if (_fadingAll)
            {
                for (int i = _trees.Count - 1; i >= 0; i--) { _trees[i].Alpha -= 0.025f; if (_trees[i].Alpha <= 0f) _trees.RemoveAt(i); }
                for (int i = _mats.Count - 1; i >= 0; i--) { _mats[i].Alpha -= 0.025f; if (_mats[i].Alpha <= 0f) _mats.RemoveAt(i); }
                for (int i = _lanterns.Count - 1; i >= 0; i--) { _lanterns[i].Alpha -= 0.025f; if (_lanterns[i].Alpha <= 0f) _lanterns.RemoveAt(i); }
            }

            for (int i = 0; i < _trees.Count; i++)
            {
                SakuraTree t = _trees[i];
                if (_dragTree != t) t.Y = floorY;
                t.SwayPhase += 0.03f;
                if (t.ShakeTimer > 0) t.ShakeTimer--;
                if (!_fadingAll && --t.ShedTimer <= 0)
                {
                    t.ShedTimer = 18 + _rand.Next(0, 20);
                    SpawnSwirlPetal(t.X + (float)(_rand.NextDouble() - 0.5) * 90f,
                        t.Y - (95f + (float)_rand.NextDouble() * 65f),
                        wind * 0.4f + (float)(_rand.NextDouble() - 0.5) * 1.1f, 0.35f, -1, 7.2f);
                }
            }
            for (int i = 0; i < _mats.Count; i++)
            {
                if (_dragMat != _mats[i]) _mats[i].Y = floorY;
            }
            for (int i = 0; i < _lanterns.Count; i++)
            {
                SakuraLantern l = _lanterns[i];
                if (_dragLantern != l) l.Y = floorY;
                float windForce = wind * 0.0014f + (float)Math.Sin(_tick * 0.035f + i * 1.3f) * 0.0022f;
                l.SwingVel += (-0.038f * l.SwingAngle + windForce);
                l.SwingVel *= 0.94f;
                l.SwingAngle = Math.Max(-0.48f, Math.Min(0.48f, l.SwingAngle + l.SwingVel));
            }

            UpdatePetals(winMgr, wind);

            if (_fadingAll && !HasItems) _fadingAll = false;
        }

        private void UpdatePetals(WindowManager winMgr, float wind)
        {
            for (int i = _petals.Count - 1; i >= 0; i--)
            {
                GroundPetal p = _petals[i];
                p.Age++;
                if (_fadingAll || p.Fading || (!p.Flying && p.Age > 1600))
                {
                    p.Fading = true;
                    p.Alpha -= 0.022f;
                    if (p.Alpha <= 0f) { _petals.RemoveAt(i); continue; }
                }

                if (!p.Flying)
                {
                    if (p.Window != IntPtr.Zero)
                    {
                        Rectangle wb; bool moved;
                        if (winMgr != null && winMgr.TryGetWindowCurrentBounds(p.Window, out wb, out moved) && !moved)
                        {
                            p.X = wb.Left + p.WinOffsetX;
                            p.Y = wb.Top - 2.5f;
                        }
                        else
                        {
                            LiftPetal(p, (float)(_rand.NextDouble() - 0.5) * 1.6f, 0.5f);
                        }
                    }
                    else
                    {
                        p.Y = _floorY - 1.8f;
                    }
                    continue;
                }

                p.PrevY = p.Y;
                p.Phase += 0.10f;
                p.Vx = p.Vx * 0.96f + (float)Math.Sin(p.Phase) * 0.24f + wind * 0.04f;
                p.Vy = Math.Min(3.2f, p.Vy + 0.075f);
                p.X += p.Vx;
                p.Y += p.Vy;
                p.Angle += p.Spin;

                if (p.Vy > 0f && winMgr != null && p.Y < _floorY - 20f)
                {
                    IntPtr hit; int top; float offX;
                    if (winMgr.CheckLedgeCollision(p.X, p.Y, p.PrevY, out hit, out top, out offX))
                    {
                        p.Flying = false;
                        p.Window = hit;
                        p.WinOffsetX = offX;
                        p.Y = top - 2.5f;
                        p.Age = 0;
                        continue;
                    }
                }

                if (p.Y >= _floorY - 1.8f)
                {
                    if (p.X < -20f || p.X > _screenW + 20f) { _petals.RemoveAt(i); continue; }
                    p.Y = _floorY - 1.8f;
                    p.Flying = false;
                    p.Window = IntPtr.Zero;
                    p.Vx = p.Vy = 0f;
                    p.Age = 0;
                }
            }
        }

        // ------------------------------------------------------------------
        // Rendering
        // ------------------------------------------------------------------

        private static void DrawSoftGlow(Graphics g, float x, float y, float radius, Color color, int alpha)
        {
            if (alpha <= 2 || radius <= 1f) return;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(x - radius, y - radius, radius * 2f, radius * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = Color.FromArgb(alpha, color);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, color) };
                    g.FillEllipse(pgb, x - radius, y - radius, radius * 2f, radius * 2f);
                }
            }
        }

        public void Draw(Graphics g)
        {
            for (int i = 0; i < _trees.Count; i++) DrawTree(g, _trees[i]);
            for (int i = 0; i < _mats.Count; i++) DrawMat(g, _mats[i]);
            for (int i = 0; i < _lanterns.Count; i++) DrawLantern(g, _lanterns[i]);
            for (int i = 0; i < _petals.Count; i++)
            {
                GroundPetal p = _petals[i];
                DrawSinglePetal(g, p.X, p.Y, p.Angle, p.Size, p.ColorIdx, p.Alpha);
            }
        }

        private void DrawTree(Graphics g, SakuraTree t)
        {
            int a = Math.Max(0, Math.Min(255, (int)(255f * t.Alpha)));
            if (a <= 2) return;
            float shakeX = t.ShakeTimer > 0 ? (float)Math.Sin(t.ShakeTimer * 0.9f) * 3.5f * (t.ShakeTimer / 44f) : 0f;
            float swayX = (float)Math.Sin(t.SwayPhase) * 1.2f + shakeX;

            // Ground shadow
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(a * 55 / 255, 18, 12, 22)))
            {
                g.FillEllipse(sh, t.X - 36f, t.Y - 4f, 72f, 9f);
            }

            // Trunk & branches (warm dark bark)
            Color bark = Color.FromArgb(a, 92, 62, 54);
            Color barkLight = Color.FromArgb(a, 122, 84, 74);
            using (Pen trunk = new Pen(bark, 12f))
            using (Pen barkHi = new Pen(barkLight, 4f))
            using (Pen branch = new Pen(bark, 5.5f))
            {
                trunk.StartCap = LineCap.Round; trunk.EndCap = LineCap.Round;
                branch.StartCap = LineCap.Round; branch.EndCap = LineCap.Round;
                barkHi.StartCap = LineCap.Round; barkHi.EndCap = LineCap.Round;
                g.DrawBezier(trunk, t.X - 3f, t.Y - 1f, t.X + 4f, t.Y - 38f, t.X - 5f + swayX * 0.4f, t.Y - 78f, t.X + swayX * 0.7f, t.Y - 110f);
                g.DrawLine(barkHi, t.X - 1f, t.Y - 16f, t.X - 2f + swayX * 0.5f, t.Y - 82f);
                g.DrawLine(branch, t.X + swayX * 0.5f, t.Y - 84f, t.X - 30f + swayX, t.Y - 122f);
                g.DrawLine(branch, t.X + swayX * 0.6f, t.Y - 94f, t.X + 32f + swayX, t.Y - 124f);
            }

            // Soft floral halo
            DrawSoftGlow(g, t.X + swayX, t.Y - 124f, 72f, Color.FromArgb(255, 195, 220), a * 42 / 255);

            // Layered blossom canopy clusters (back -> mid -> highlight)
            DrawCanopyLayer(g, t.X + swayX, t.Y, Color.FromArgb(a, 240, 148, 180),
                new float[,] { { -34, -120, 26 }, { 34, -120, 26 }, { 0, -142, 30 }, { -18, -134, 24 }, { 20, -134, 24 } });
            DrawCanopyLayer(g, t.X + swayX, t.Y, Color.FromArgb(a, 255, 188, 212),
                new float[,] { { -28, -122, 22 }, { 28, -122, 22 }, { 0, -145, 25 }, { -12, -114, 19 }, { 14, -115, 19 }, { 0, -128, 24 } });
            DrawCanopyLayer(g, t.X + swayX, t.Y, Color.FromArgb(a, 255, 224, 236),
                new float[,] { { -22, -128, 12 }, { 20, -126, 12 }, { -4, -148, 14 }, { 6, -134, 11 } });
        }

        private static void DrawCanopyLayer(Graphics g, float cx, float cy, Color col, float[,] puffs)
        {
            using (SolidBrush br = new SolidBrush(col))
            {
                for (int i = 0; i < puffs.GetLength(0); i++)
                {
                    float r = puffs[i, 2];
                    g.FillEllipse(br, cx + puffs[i, 0] - r, cy + puffs[i, 1] - r, r * 2f, r * 1.75f);
                }
            }
        }

        private void DrawMat(Graphics g, HanamiMat m)
        {
            int a = Math.Max(0, Math.Min(255, (int)(255f * m.Alpha)));
            if (a <= 2) return;
            float hw = m.Width * 0.5f;
            float y = m.Y;

            // Blue plaid Japanese Hanami sheet perspective trapezoid
            PointF[] sheet = {
                new PointF(m.X - hw + 10f, y - 16f),
                new PointF(m.X + hw - 10f, y - 16f),
                new PointF(m.X + hw, y + 1f),
                new PointF(m.X - hw, y + 1f)
            };
            using (SolidBrush br = new SolidBrush(Color.FromArgb(a, 78, 144, 212)))
            using (Pen edge = new Pen(Color.FromArgb(a, 238, 246, 255), 1.6f))
            using (Pen plaid = new Pen(Color.FromArgb(a * 90 / 255, 200, 228, 255), 1.1f))
            {
                g.FillPolygon(br, sheet);
                g.DrawLine(plaid, m.X - hw + 5f, y - 8f, m.X + hw - 5f, y - 8f);
                for (float dx = -36f; dx <= 36f; dx += 18f)
                {
                    g.DrawLine(plaid, m.X + dx * 0.85f, y - 15f, m.X + dx, y);
                }
                g.DrawPolygon(edge, sheet);
            }

            // Center picnic bento box, thermos & 3-color Hanami Dango
            using (SolidBrush bento = new SolidBrush(Color.FromArgb(a, 184, 52, 68)))
            using (Pen bentoRim = new Pen(Color.FromArgb(a, 110, 26, 36), 1.1f))
            using (SolidBrush thermos = new SolidBrush(Color.FromArgb(a, 236, 226, 208)))
            using (SolidBrush cap = new SolidBrush(Color.FromArgb(a, 212, 92, 128)))
            {
                g.FillRectangle(bento, m.X - 14f, y - 15f, 18f, 9f);
                g.DrawRectangle(bentoRim, m.X - 14f, y - 15f, 18f, 9f);
                g.FillRectangle(thermos, m.X + 9f, y - 20f, 8f, 13f);
                g.FillRectangle(cap, m.X + 9.5f, y - 22.5f, 7f, 3.5f);
            }
            // Three dango balls on diagonal skewer
            DrawDangoSkewer(g, m.X - 24f, y - 10f, 3.2f, a, true);
        }

        public static void DrawDangoSkewer(Graphics g, float x, float y, float r, int alpha, bool horizontal)
        {
            Color[] cols = { Color.FromArgb(alpha, 255, 168, 198), Color.FromArgb(alpha, 250, 246, 240), Color.FromArgb(alpha, 148, 206, 132) };
            using (Pen stick = new Pen(Color.FromArgb(alpha, 168, 122, 74), 1.5f))
            {
                stick.StartCap = LineCap.Round; stick.EndCap = LineCap.Round;
                if (horizontal) g.DrawLine(stick, x - r * 2.2f, y, x + r * 3.8f, y - r * 1.4f);
                else g.DrawLine(stick, x, y + r * 3.4f, x, y - r * 3.2f);
            }
            for (int k = 0; k < 3; k++)
            {
                float bx = horizontal ? (x + (k - 1) * r * 1.75f) : x;
                float by = horizontal ? (y - k * r * 0.45f) : (y - k * r * 1.7f + r * 0.6f);
                using (SolidBrush db = new SolidBrush(cols[k]))
                using (Pen outline = new Pen(Color.FromArgb(alpha / 2, 110, 74, 68), 0.9f))
                {
                    g.FillEllipse(db, bx - r, by - r, r * 2f, r * 2f);
                    g.DrawEllipse(outline, bx - r, by - r, r * 2f, r * 2f);
                }
            }
        }

        private void DrawLantern(Graphics g, SakuraLantern l)
        {
            int a = Math.Max(0, Math.Min(255, (int)(255f * l.Alpha)));
            if (a <= 2) return;
            float baseTop = l.Y - l.PoleHeight;
            float pivotX = l.HeadX, pivotY = baseTop + 4f;

            // Stand pole & curved hook
            using (Pen pole = new Pen(Color.FromArgb(a, 78, 56, 52), 3.6f))
            using (SolidBrush baseDisk = new SolidBrush(Color.FromArgb(a, 72, 50, 46)))
            {
                pole.StartCap = LineCap.Round; pole.EndCap = LineCap.Round;
                g.FillEllipse(baseDisk, l.X - 10f, l.Y - 4f, 20f, 6f);
                g.DrawLine(pole, l.X, l.Y - 2f, l.X, baseTop + 4f);
                g.DrawArc(pole, l.X, baseTop, 18f, 12f, 180, 180);
            }

            // Warm pink-gold lantern halo
            float tipX = pivotX + (float)Math.Sin(l.SwingAngle) * 20f;
            float tipY = pivotY + (float)Math.Cos(l.SwingAngle) * 20f;
            DrawSoftGlow(g, tipX, tipY, 54f, Color.FromArgb(255, 198, 210), a * 125 / 255);

            // Swinging Chochin paper body
            GraphicsState st = g.Save();
            g.TranslateTransform(pivotX, pivotY);
            g.RotateTransform((float)(l.SwingAngle * 180.0 / Math.PI));
            using (Pen cord = new Pen(Color.FromArgb(a, 95, 70, 62), 1.4f))
            using (SolidBrush body = new SolidBrush(Color.FromArgb(a, 255, 214, 224)))
            using (Pen rib = new Pen(Color.FromArgb(a * 165 / 255, 228, 120, 152), 1.0f))
            using (SolidBrush cap = new SolidBrush(Color.FromArgb(a, 70, 48, 44)))
            using (Pen tassel = new Pen(Color.FromArgb(a, 232, 92, 134), 2.0f))
            {
                g.DrawLine(cord, 0f, 0f, 0f, 7f);
                g.FillEllipse(body, -10f, 8f, 20f, 24f);
                g.DrawArc(rib, -9.5f, 11f, 19f, 5f, 0, 180);
                g.DrawArc(rib, -9.5f, 16.5f, 19f, 5f, 0, 180);
                g.DrawArc(rib, -9.5f, 22f, 19f, 5f, 0, 180);
                g.DrawEllipse(rib, -10f, 8f, 20f, 24f);
                g.FillRectangle(cap, -5.5f, 6.5f, 11f, 3f);
                g.FillRectangle(cap, -5f, 30.5f, 10f, 3f);
                tassel.StartCap = LineCap.Round; tassel.EndCap = LineCap.Round;
                g.DrawLine(tassel, 0f, 33.5f, 0f, 41f);
            }
            g.Restore(st);
        }

        public void DrawToolOverlay(Graphics g)
        {
            if (SakuraTools.Current != SakuraTool.Fan || (!_cursorOnScreen && !_fanDown)) return;

            float fx = _toolX, fy = _toolY;
            float swing = _fanDown ? (float)Math.Sin(_fanWave) * 14f : 0f;
            GraphicsState st = g.Save();
            g.TranslateTransform(fx, fy);
            g.RotateTransform((_fanDir > 0 ? -18f : 18f) + swing);
            g.ScaleTransform(_fanDir, 1f);

            // Japanese folding fan (Sensu)
            using (GraphicsPath fanPath = new GraphicsPath())
            {
                fanPath.AddArc(-26f, -34f, 52f, 52f, 212f, 116f);
                fanPath.AddLine(18f, -15f, 0f, 0f);
                fanPath.CloseFigure();
                using (LinearGradientBrush fill = new LinearGradientBrush(new PointF(0, -34f), new PointF(0, 0f),
                    Color.FromArgb(240, 255, 196, 218), Color.FromArgb(245, 255, 240, 246)))
                {
                    g.FillPath(fill, fanPath);
                }
                using (Pen rim = new Pen(Color.FromArgb(220, 218, 108, 146), 1.4f)) g.DrawPath(rim, fanPath);
            }
            using (Pen rib = new Pen(Color.FromArgb(220, 168, 118, 72), 1.5f))
            {
                rib.StartCap = LineCap.Round; rib.EndCap = LineCap.Round;
                for (int a = -44; a <= 44; a += 22)
                {
                    double r = (a - 90) * Math.PI / 180.0;
                    g.DrawLine(rib, 0f, 2f, (float)Math.Cos(r) * 24f, -8f + (float)Math.Sin(r) * 24f);
                }
            }
            DrawSinglePetal(g, -4f, -20f, 15f, 7f, 2, 0.9f);
            g.Restore(st);

            // Pink breeze arcs while active
            if (_fanDown)
            {
                using (Pen arc = new Pen(Color.FromArgb(145, 255, 185, 210), 2.0f))
                {
                    arc.StartCap = LineCap.Round; arc.EndCap = LineCap.Round;
                    for (int k = 1; k <= 3; k++)
                    {
                        float d = k * 24f;
                        float r = 16f + k * 7f;
                        g.DrawArc(arc, fx + _fanDir * d - r, fy - r * 0.7f, r * 2f, r * 1.4f,
                            _fanDir > 0 ? -42f : 138f, 84f);
                    }
                }
            }
        }

        public static void DrawMiniSensu(Graphics g, float pivotX, float pivotY, int dir, float tiltDeg, float scale, int alpha)
        {
            if (alpha <= 2) return;
            int a = Math.Max(0, Math.Min(255, alpha));
            GraphicsState st = g.Save();
            g.TranslateTransform(pivotX, pivotY);
            g.RotateTransform(tiltDeg);
            g.ScaleTransform(dir * scale, scale);
            using (GraphicsPath fanPath = new GraphicsPath())
            {
                fanPath.AddArc(-26f, -34f, 52f, 52f, 212f, 116f);
                fanPath.AddLine(18f, -15f, 0f, 0f);
                fanPath.CloseFigure();
                using (LinearGradientBrush fill = new LinearGradientBrush(new PointF(0, -34f), new PointF(0, 0f),
                    Color.FromArgb(a, 255, 190, 215), Color.FromArgb(a, 255, 242, 247)))
                {
                    g.FillPath(fill, fanPath);
                }
                using (Pen rim = new Pen(Color.FromArgb(a, 218, 102, 144), 1.5f)) g.DrawPath(rim, fanPath);
            }
            using (Pen rib = new Pen(Color.FromArgb(a * 220 / 255, 162, 112, 68), 1.4f))
            {
                rib.StartCap = LineCap.Round; rib.EndCap = LineCap.Round;
                for (int ang = -44; ang <= 44; ang += 22)
                {
                    double rad = (ang - 90) * Math.PI / 180.0;
                    g.DrawLine(rib, 0f, 2f, (float)Math.Cos(rad) * 24f, -8f + (float)Math.Sin(rad) * 24f);
                }
            }
            DrawSinglePetal(g, -4f, -20f, 15f, 6.8f, 2, a / 255f * 0.92f);
            g.Restore(st);
        }

        /// <summary>Draws crisp panel icons for SakuraToolsForm tiles ("hand", "fan", "tree", "mat", "lantern").</summary>
        public static void DrawIcon(Graphics g, string kind, RectangleF r, Color fg)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            if (kind == "hand")
            {
                using (Pen p = new Pen(fg, 2.2f))
                using (SolidBrush br = new SolidBrush(Color.FromArgb(35, fg)))
                {
                    p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                    g.FillEllipse(br, cx - 12f, cy - 8f, 24f, 24f);
                    g.DrawArc(p, cx - 10f, cy - 4f, 20f, 18f, 0, 180);
                    g.DrawLine(p, cx - 8f, cy + 4f, cx - 8f, cy - 12f);
                    g.DrawLine(p, cx - 2f, cy + 2f, cx - 2f, cy - 16f);
                    g.DrawLine(p, cx + 4f, cy + 2f, cx + 4f, cy - 14f);
                    g.DrawLine(p, cx + 9f, cy + 4f, cx + 9f, cy - 9f);
                }
            }
            else if (kind == "fan")
            {
                using (GraphicsPath fp = new GraphicsPath())
                {
                    fp.AddArc(cx - 22f, cy - 18f, 44f, 44f, 210f, 120f);
                    fp.AddLine(cx + 15f, cy - 2f, cx, cy + 14f);
                    fp.CloseFigure();
                    using (SolidBrush fb = new SolidBrush(Color.FromArgb(235, 255, 184, 210))) g.FillPath(fb, fp);
                    using (Pen rim = new Pen(Color.FromArgb(220, 212, 92, 134), 1.6f)) g.DrawPath(rim, fp);
                }
                using (Pen rib = new Pen(Color.FromArgb(220, 150, 102, 62), 1.4f))
                {
                    for (int a = -40; a <= 40; a += 20)
                    {
                        double rad = (a - 90) * Math.PI / 180.0;
                        g.DrawLine(rib, cx, cy + 14f, cx + (float)Math.Cos(rad) * 20f, cy + 10f + (float)Math.Sin(rad) * 24f);
                    }
                }
                DrawSinglePetal(g, cx + 3f, cy - 6f, 20f, 6.5f, 2, 0.95f);
            }
            else if (kind == "tree")
            {
                using (Pen trunk = new Pen(Color.FromArgb(230, 96, 66, 56), 4.5f))
                {
                    trunk.StartCap = LineCap.Round; trunk.EndCap = LineCap.Round;
                    g.DrawLine(trunk, cx, cy + 20f, cx, cy - 2f);
                    g.DrawLine(trunk, cx, cy + 2f, cx - 8f, cy - 7f);
                    g.DrawLine(trunk, cx, cy + 1f, cx + 8f, cy - 7f);
                }
                using (SolidBrush p1 = new SolidBrush(Color.FromArgb(245, 255, 174, 204)))
                using (SolidBrush p2 = new SolidBrush(Color.FromArgb(245, 255, 216, 232)))
                {
                    g.FillEllipse(p1, cx - 18f, cy - 18f, 20f, 16f);
                    g.FillEllipse(p1, cx - 2f, cy - 18f, 20f, 16f);
                    g.FillEllipse(p1, cx - 12f, cy - 25f, 24f, 18f);
                    g.FillEllipse(p2, cx - 7f, cy - 20f, 14f, 11f);
                }
            }
            else if (kind == "mat")
            {
                PointF[] sheet = {
                    new PointF(cx - 18f, cy - 4f), new PointF(cx + 18f, cy - 4f),
                    new PointF(cx + 24f, cy + 14f), new PointF(cx - 24f, cy + 14f)
                };
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(240, 82, 148, 218)))
                using (Pen border = new Pen(Color.White, 1.5f))
                {
                    g.FillPolygon(sb, sheet);
                    g.DrawPolygon(border, sheet);
                }
                DrawDangoSkewer(g, cx - 3f, cy + 2f, 3.6f, 245, true);
            }
            else if (kind == "lantern")
            {
                using (Pen pole = new Pen(Color.FromArgb(220, 90, 68, 62), 2.2f))
                {
                    g.DrawLine(pole, cx - 10f, cy + 20f, cx - 10f, cy - 14f);
                    g.DrawArc(pole, cx - 10f, cy - 18f, 14f, 8f, 180, 180);
                }
                DrawSoftGlow(g, cx + 4f, cy - 2f, 16f, Color.FromArgb(255, 198, 212), 140);
                using (SolidBrush body = new SolidBrush(Color.FromArgb(245, 255, 210, 222)))
                using (Pen rib = new Pen(Color.FromArgb(210, 224, 116, 148), 1.1f))
                using (Pen tassel = new Pen(Color.FromArgb(240, 232, 92, 134), 2.0f))
                {
                    g.FillEllipse(body, cx - 3f, cy - 11f, 14f, 17f);
                    g.DrawEllipse(rib, cx - 3f, cy - 11f, 14f, 17f);
                    g.DrawLine(rib, cx - 2.5f, cy - 5f, cx + 10.5f, cy - 5f);
                    g.DrawLine(rib, cx - 2.5f, cy + 0f, cx + 10.5f, cy + 0f);
                    g.DrawLine(tassel, cx + 4f, cy + 6f, cx + 4f, cy + 14f);
                }
            }
        }
    }
}
