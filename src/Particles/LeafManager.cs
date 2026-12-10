using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    public enum LeafTool
    {
        Hand,
        Rake,
        Shovel,
        Blower
    }

    /// <summary>The tool picked in the autumn toolbar. Shared by every monitor.</summary>
    public static class LeafTools
    {
        private static volatile LeafTool _current = LeafTool.Hand;
        public static LeafTool Current { get { return _current; } set { _current = value; } }
    }

    /// <summary>A single leaf lying on the ground / a window, or flying after being blown or burst.</summary>
    public class GroundLeaf
    {
        public float X, Y, PrevY, Vx, Vy;
        public float Angle, Spin, Size, Phase;
        public int ColorIdx;
        public float Alpha = 1f;
        public bool Flying;
        public bool Fading;
        public bool FromPile;           // blown / burst leaves never auto-join a pile when they land
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;
        public int Age;
    }

    /// <summary>A leaf inside a pile, stored in normalised mound coordinates so the pile can grow.</summary>
    public struct PileLeaf
    {
        public float U;      // -1..1 across the mound
        public float V;      // 0..1 from the ground up to the mound surface
        public float Angle;
        public float Size;
        public int ColorIdx;
    }

    public class LeafPile
    {
        public float X, Y, PrevY, Vy;   // Y = ground line under the pile
        public bool Falling;
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;
        public float Alpha = 1f;
        public readonly List<PileLeaf> Leaves = new List<PileLeaf>();

        public int Count { get { return Leaves.Count; } }
        public float Radius { get { return 12f + (float)Math.Sqrt(Math.Max(1, Leaves.Count)) * 4.6f; } }
        public float Height { get { return Radius * 0.62f; } }

        public RectangleF GetBounds()
        {
            float r = Radius, h = Height;
            return new RectangleF(X - r, Y - h - 6f, r * 2f, h + 10f);
        }

        /// <summary>Adds a leaf at a random spot in the mound, keeping higher leaves drawn last.</summary>
        public void AddLeaf(Random rand, int colorIdx, float size)
        {
            PileLeaf pl = new PileLeaf();
            pl.U = (float)(rand.NextDouble() * 2.0 - 1.0);
            pl.V = (float)Math.Sqrt(rand.NextDouble());
            pl.Angle = (float)(rand.NextDouble() * 360.0);
            pl.Size = size;
            pl.ColorIdx = colorIdx;
            int idx = Leaves.Count;
            while (idx > 0 && Leaves[idx - 1].V > pl.V) idx--;
            Leaves.Insert(idx, pl);
        }

        /// <summary>Removes and returns the top-most leaf (the one on the surface).</summary>
        public PileLeaf TakeTopLeaf()
        {
            PileLeaf top = Leaves[Leaves.Count - 1];
            Leaves.RemoveAt(Leaves.Count - 1);
            return top;
        }

        public PointF LeafPosition(PileLeaf pl)
        {
            float r = Radius, h = Height;
            float surface = (float)Math.Sqrt(Math.Max(0.0, 1.0 - pl.U * pl.U));
            return new PointF(X + pl.U * r * 0.94f, Y - 2f - pl.V * surface * h * 0.92f);
        }
    }

    /// <summary>
    /// Autumn ground leaves, leaf piles and the rake / shovel / leaf-blower tools.
    /// Coordinates are local to one monitor's overlay. All public methods are called
    /// while the overlay's interaction lock is held (hook thread or render thread).
    /// </summary>
    public class LeafManager
    {
        public const int MaxLooseLeaves = 240;
        public const int MaxPileLeaves = 160;
        public const int MaxPiles = 10;
        public const int MaxTotalPileLeaves = 600;   // falling leaves stop growing piles past this (keeps drawing fast)
        private const int MaxFlyingLeaves = 420;

        // Same four colours as the falling autumn leaves
        public static readonly Color[] Palette = new Color[]
        {
            Color.FromArgb(205, 55, 30),
            Color.FromArgb(235, 120, 25),
            Color.FromArgb(240, 175, 35),
            Color.FromArgb(180, 70, 35)
        };

        private static readonly PointF[] UnitLeaf = new PointF[]
        {
            new PointF(0f, -0.6f), new PointF(0.25f, -0.35f), new PointF(0.6f, -0.4f), new PointF(0.35f, -0.1f),
            new PointF(0.5f, 0.2f), new PointF(0.2f, 0.2f), new PointF(0f, 0.55f), new PointF(-0.2f, 0.2f),
            new PointF(-0.5f, 0.2f), new PointF(-0.35f, -0.1f), new PointF(-0.6f, -0.4f), new PointF(-0.25f, -0.35f)
        };

        private readonly List<GroundLeaf> _leaves = new List<GroundLeaf>();
        private readonly List<LeafPile> _piles = new List<LeafPile>();
        private readonly Random _rand = new Random();
        private readonly PointF[] _polyBuf = new PointF[12];
        private SolidBrush[] _brushes;     // [colour * 3 + shade]
        private Pen _veinPen;

        private bool _fadingAll = false;
        private int _screenW = 1920;
        private int _screenH = 1080;
        private int _floorY = 1040;
        private float _tick = 0f;

        // Tool state
        private LeafTool _activeTool = LeafTool.Hand;
        private bool _toolDown = false;
        private float _toolX = -9999f, _toolY = -9999f;
        private float _prevToolX = 0f;
        private bool _cursorOnScreen = false;
        private int _facing = 1;
        private LeafPile _carried = null;       // rake load or shovel load
        private float _rakeHeadX, _rakeHeadY;
        private float _rakeHeapX;
        private bool _rakeOnGround = false;

        public bool HasItems
        {
            get { return _leaves.Count > 0 || _piles.Count > 0 || _carried != null; }
        }

        public int LooseLeafCount { get { return _leaves.Count; } }
        public IList<LeafPile> Piles { get { return _piles.AsReadOnly(); } }
        public LeafPile CarriedPile { get { return _carried; } }
        public bool IsToolActive { get { return _toolDown; } }

        // ------------------------------------------------------------------
        // Leaves arriving and leaving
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

        /// <summary>A falling autumn leaf reached the floor: it stays there (or joins a pile it landed on).</summary>
        public void AddLanded(float x, float floorY, float size, float angle, Color color)
        {
            if (_fadingAll) return;
            if (x < 0f || x > _screenW) return;
            int ci = ColorIndexOf(color);

            int inPiles = 0;
            for (int i = 0; i < _piles.Count; i++) inPiles += _piles[i].Count;

            for (int i = 0; i < _piles.Count && inPiles < MaxTotalPileLeaves; i++)
            {
                LeafPile p = _piles[i];
                if (p.Falling || p.Window != IntPtr.Zero) continue;
                if (Math.Abs(x - p.X) < p.Radius * 0.8f && p.Count < MaxPileLeaves)
                {
                    p.AddLeaf(_rand, ci, size);
                    return;
                }
            }

            GroundLeaf g = new GroundLeaf();
            g.X = x;
            g.Y = floorY - (float)(1.0 + _rand.NextDouble() * 5.0);
            g.Size = size;
            g.Angle = angle;
            g.ColorIdx = ci;
            _leaves.Add(g);
            TrimLooseLeaves();
        }

        /// <summary>A falling autumn leaf landed on top of a window (titlebar / tabs): it stays there until the window moves.</summary>
        public void AddOnWindow(float x, int windowTop, IntPtr hwnd, float offsetX, float size, float angle, Color color)
        {
            if (_fadingAll || hwnd == IntPtr.Zero) return;
            GroundLeaf g = new GroundLeaf();
            g.X = x;
            g.Y = windowTop - size * 0.3f;
            g.Size = size;
            g.Angle = angle;
            g.ColorIdx = ColorIndexOf(color);
            g.Window = hwnd;
            g.WinOffsetX = offsetX;
            _leaves.Add(g);
            TrimLooseLeaves();
        }

        /// <summary>True if leaves are lying on a window ledge near the point (so the shovel / blower may start there).</summary>
        public bool HasWindowLeavesNear(float x, float y)
        {
            for (int i = 0; i < _leaves.Count; i++)
            {
                GroundLeaf g = _leaves[i];
                if (g.Flying || g.Fading || g.Window == IntPtr.Zero) continue;
                if (Math.Abs(g.X - x) < 60f && y >= g.Y - 40f && y <= g.Y + 30f) return true;
            }
            for (int i = 0; i < _piles.Count; i++)
            {
                LeafPile p = _piles[i];
                if (p.Window == IntPtr.Zero) continue;
                if (Math.Abs(p.X - x) < p.Radius + 40f && y >= p.Y - p.Height - 40f && y <= p.Y + 30f) return true;
            }
            return false;
        }

        private void TrimLooseLeaves()
        {
            int resting = 0;
            for (int i = 0; i < _leaves.Count; i++) if (!_leaves[i].Fading) resting++;
            for (int i = 0; i < _leaves.Count && resting > MaxLooseLeaves; i++)
            {
                if (!_leaves[i].Fading && !_leaves[i].Flying)
                {
                    _leaves[i].Fading = true;
                    resting--;
                }
            }
        }

        /// <summary>Leaving autumn: every leaf and pile fades out.</summary>
        public void StartFadingAll()
        {
            CancelTool();
            _fadingAll = true;
        }

        /// <summary>Back to autumn before the fade finished: keep what is left.</summary>
        public void StopFadingAll()
        {
            _fadingAll = false;
            for (int i = 0; i < _leaves.Count; i++) { _leaves[i].Alpha = 1f; _leaves[i].Fading = false; }
            for (int i = 0; i < _piles.Count; i++) _piles[i].Alpha = 1f;
            TrimLooseLeaves();
        }

        public void Clear()
        {
            CancelTool();
            _leaves.Clear();
            _piles.Clear();
        }

        // ------------------------------------------------------------------
        // Hit testing and bursting
        // ------------------------------------------------------------------

        public LeafPile HitPile(float x, float y)
        {
            for (int i = _piles.Count - 1; i >= 0; i--)
            {
                RectangleF b = _piles[i].GetBounds();
                b.Inflate(8f, 8f);
                if (b.Contains(x, y)) return _piles[i];
            }
            return null;
        }

        /// <summary>Kicks up nearby resting ground leaves along the taskbar or a window (footsteps / wind).</summary>
        public void KickLeavesAt(float x, float y, IntPtr window, int moveDir, float strength = 1f)
        {
            int kicked = 0;
            int maxKick = strength > 1.2f ? 3 : 2;
            for (int i = 0; i < _leaves.Count && kicked < maxKick; i++)
            {
                GroundLeaf g = _leaves[i];
                if (g.Flying || g.Fading || g.Window != window) continue;
                if (Math.Abs(g.X - x) >= 22f || Math.Abs(g.Y - y) >= 24f) continue;
                int dir = moveDir != 0 ? moveDir : (_rand.Next(0, 2) == 0 ? 1 : -1);
                float vx = (-dir * (0.9f + (float)_rand.NextDouble() * 1.2f) + (float)(_rand.NextDouble() - 0.5) * 0.8f) * strength;
                float vy = -(1.3f + (float)_rand.NextDouble() * 1.3f) * strength;
                LiftLeaf(g, vx, vy);
                kicked++;
            }
        }

        /// <summary>Lifts a couple of top leaves off a resting pile into a gentle flutter.</summary>
        public void RustlePile(LeafPile p, int count)
        {
            if (p == null || !_piles.Contains(p) || p.Count <= 4) return;
            int n = Math.Min(count, p.Count - 4);
            for (int k = 0; k < n; k++)
            {
                PileLeaf pl = p.TakeTopLeaf();
                PointF pos = p.LeafPosition(pl);
                float vx = (float)((_rand.NextDouble() - 0.5) * 2.8);
                float vy = -(2.0f + (float)_rand.NextDouble() * 1.8f);
                SpawnFlying(pos.X, pos.Y, vx, vy, pl.ColorIdx, pl.Size, pl.Angle);
            }
        }

        /// <summary>Spawns one flying maple leaf (e.g. a leaf fluttering off a character's head).</summary>
        public void SpawnLooseLeaf(float x, float y, float vx, float vy, int colorIdx, float size = 9.5f)
        {
            int ci = Math.Max(0, Math.Min(Palette.Length - 1, colorIdx));
            SpawnFlying(x, y, vx, vy, ci, size, (float)(_rand.NextDouble() * 360.0));
        }

        /// <summary>Checks whether enough resting floor leaves lie near x, picking a sweep direction.</summary>
        public bool TryFindLeafyArea(float x, float radius, out int sweepDir)
        {
            sweepDir = 1;
            int left = 0, right = 0;
            for (int i = 0; i < _leaves.Count; i++)
            {
                GroundLeaf g = _leaves[i];
                if (g.Flying || g.Fading || g.Window != IntPtr.Zero) continue;
                float dx = g.X - x;
                if (Math.Abs(dx) > radius) continue;
                if (dx >= 0f) right++;
                else left++;
            }
            if (left + right < 6) return false;
            float bestPileDx = 0f, bestDist = 200f;
            for (int i = 0; i < _piles.Count; i++)
            {
                LeafPile p = _piles[i];
                if (p.Falling || p.Window != IntPtr.Zero) continue;
                float d = Math.Abs(p.X - x);
                if (d < bestDist) { bestDist = d; bestPileDx = p.X - x; }
            }
            if (Math.Abs(bestPileDx) > 20f) sweepDir = bestPileDx >= 0f ? 1 : -1;
            else sweepDir = right >= left ? 1 : -1;
            return true;
        }

        /// <summary>Mini broom sweep step: gathers nearby floor leaves into a floor pile ahead of the broom.</summary>
        public int SweepStep(float broomX, int facing, float minX, float maxX)
        {
            if (_fadingAll) return 0;
            float dir = facing >= 0 ? 1f : -1f;
            float targetX = Math.Max(minX, Math.Min(maxX, broomX + dir * 22f));
            LeafPile dst = null;
            float bestD = 52f;
            for (int i = 0; i < _piles.Count; i++)
            {
                LeafPile p = _piles[i];
                if (p.Falling || p.Window != IntPtr.Zero || p.Count >= MaxPileLeaves) continue;
                float d = Math.Abs(p.X - targetX);
                if (d < bestD) { bestD = d; dst = p; }
            }

            int gathered = 0;
            for (int i = _leaves.Count - 1; i >= 0 && gathered < 2; i--)
            {
                GroundLeaf g = _leaves[i];
                if (g.Flying || g.Fading || g.Window != IntPtr.Zero) continue;
                if (Math.Abs(g.X - broomX) > 36f) continue;
                if (dst == null)
                {
                    dst = new LeafPile();
                    dst.X = targetX;
                    dst.Y = _floorY;
                }
                if (dst.Count >= MaxPileLeaves) break;
                dst.AddLeaf(_rand, g.ColorIdx, g.Size);
                _leaves.RemoveAt(i);
                gathered++;
            }

            if (dst != null && dst.Count > 0)
            {
                dst.X = Math.Max(minX, Math.Min(maxX, dst.X + dir * 0.7f));
                dst.Y = _floorY;
                MergeOrAddFloorPile(dst);
            }
            return gathered;
        }

        /// <summary>Tosses a bright shower of autumn leaves upward into the air.</summary>
        public void SpawnLeafTossShower(float x, float y, float vxBias, int count, LeafPile sourcePile = null)
        {
            int fromPile = 0;
            if (sourcePile != null && _piles.Contains(sourcePile) && sourcePile.Count > 4)
            {
                fromPile = Math.Min(count / 2, sourcePile.Count - 4);
            }
            for (int k = 0; k < count; k++)
            {
                int ci;
                float size = 9.0f + (float)(_rand.NextDouble() * 2.5);
                if (k < fromPile && sourcePile.Count > 4)
                {
                    PileLeaf pl = sourcePile.TakeTopLeaf();
                    ci = pl.ColorIdx;
                    size = pl.Size;
                }
                else
                {
                    ci = _rand.Next(0, Palette.Length);
                }
                float vx = vxBias + (float)((_rand.NextDouble() - 0.5) * 5.6);
                float vy = -(4.8f + (float)(_rand.NextDouble() * 3.4));
                SpawnFlying(x + (float)((_rand.NextDouble() - 0.5) * 14.0), y, vx, vy, ci, size, (float)(_rand.NextDouble() * 360.0));
            }
        }

        /// <summary>Draws a single crisp autumn leaf at (x, y) for head-perched details.</summary>
        public static void DrawSingleLeaf(Graphics g, float x, float y, float angleDeg, float size, int colorIdx, float alpha)
        {
            int ci = Math.Max(0, Math.Min(Palette.Length - 1, colorIdx));
            int a = Math.Max(0, Math.Min(255, (int)(238f * alpha)));
            if (a <= 2) return;
            double rad = angleDeg * Math.PI / 180.0;
            float cos = (float)Math.Cos(rad), sin = (float)Math.Sin(rad);
            PointF[] pts = new PointF[UnitLeaf.Length];
            for (int i = 0; i < UnitLeaf.Length; i++)
            {
                float ux = UnitLeaf[i].X * size;
                float uy = UnitLeaf[i].Y * size;
                pts[i] = new PointF(x + ux * cos - uy * sin, y + ux * sin + uy * cos);
            }
            using (SolidBrush br = new SolidBrush(Color.FromArgb(a, Palette[ci])))
            using (Pen outline = new Pen(Color.FromArgb(a / 2, 75, 32, 12), 1f))
            using (Pen vein = new Pen(Color.FromArgb((int)(110f * alpha), 90, 40, 12), 1f))
            {
                g.FillPolygon(br, pts);
                g.DrawPolygon(outline, pts);
                g.DrawLine(vein, x + 0.55f * size * sin, y - 0.55f * size * cos, x - 0.5f * size * sin, y + 0.5f * size * cos);
            }
        }

        /// <summary>Right-click on a pile: all its leaves explode into the air.</summary>
        public void Burst(LeafPile p)
        {
            if (p == null) return;
            _piles.Remove(p);
            float h = p.Height;
            foreach (PileLeaf pl in p.Leaves)
            {
                PointF pos = p.LeafPosition(pl);
                double ang = -Math.PI / 2.0 + (_rand.NextDouble() - 0.5) * 2.4;
                double speed = 4.0 + _rand.NextDouble() * 7.5 + h * 0.03;
                SpawnFlying(pos.X, pos.Y, (float)(Math.Cos(ang) * speed), (float)(Math.Sin(ang) * speed), pl.ColorIdx, pl.Size, pl.Angle);
            }
        }

        private void SpawnFlying(float x, float y, float vx, float vy, int colorIdx, float size, float angle)
        {
            GroundLeaf g = new GroundLeaf();
            g.X = x; g.Y = y; g.PrevY = y;
            g.Vx = vx; g.Vy = vy;
            g.ColorIdx = colorIdx;
            g.Size = size;
            g.Angle = angle;
            g.Spin = (float)((_rand.NextDouble() - 0.5) * 22.0);
            g.Phase = (float)(_rand.NextDouble() * Math.PI * 2.0);
            g.Flying = true;
            g.FromPile = true;
            _leaves.Add(g);

            // Keep the total bounded even after many bursts
            if (_leaves.Count > MaxLooseLeaves + MaxFlyingLeaves)
            {
                for (int i = 0; i < _leaves.Count && _leaves.Count > MaxLooseLeaves + MaxFlyingLeaves; i++)
                {
                    if (!_leaves[i].Flying) { _leaves.RemoveAt(i); i--; }
                }
            }
        }

        // ------------------------------------------------------------------
        // Tools (called from the mouse hook)
        // ------------------------------------------------------------------

        /// <summary>Starts using a tool at the cursor. Returns false if there is nothing to do there.</summary>
        public bool BeginTool(LeafTool tool, float x, float y, WindowManager winMgr)
        {
            CancelTool();
            if (tool == LeafTool.Hand || _fadingAll) return false;

            _activeTool = tool;
            _toolX = x; _toolY = y; _prevToolX = x;

            if (tool == LeafTool.Shovel)
            {
                LeafPile hit = HitPile(x, y);
                if (hit != null)
                {
                    _piles.Remove(hit);
                    hit.Window = IntPtr.Zero;
                    hit.Falling = false;
                    _carried = hit;
                }
                else if (HasWindowLeavesNear(x, y))
                {
                    // Scoop up leaves lying on top of a window (titlebar / tabs)
                    LeafPile scoop = new LeafPile();
                    for (int i = _leaves.Count - 1; i >= 0 && scoop.Count < 70; i--)
                    {
                        GroundLeaf g = _leaves[i];
                        if (g.Flying || g.Fading || g.Window == IntPtr.Zero) continue;
                        if (Math.Abs(g.X - x) < 46f && Math.Abs(g.Y - y) < 45f)
                        {
                            scoop.AddLeaf(_rand, g.ColorIdx, g.Size);
                            _leaves.RemoveAt(i);
                        }
                    }
                    if (scoop.Count == 0) return false;
                    _carried = scoop;
                }
                else if (y >= _floorY - 140)
                {
                    // Scoop up loose leaves under the shovel
                    LeafPile scoop = new LeafPile();
                    for (int i = _leaves.Count - 1; i >= 0 && scoop.Count < 70; i--)
                    {
                        GroundLeaf g = _leaves[i];
                        if (g.Flying || g.Fading || g.Window != IntPtr.Zero) continue;
                        if (Math.Abs(g.X - x) < 46f)
                        {
                            scoop.AddLeaf(_rand, g.ColorIdx, g.Size);
                            _leaves.RemoveAt(i);
                        }
                    }
                    if (scoop.Count == 0) return false;
                    _carried = scoop;
                }
                else
                {
                    return false;
                }
                _carried.X = x;
                _carried.Y = y + 1f;
                _toolDown = true;
                return true;
            }

            if (tool == LeafTool.Rake)
            {
                if (y < _floorY - 160) return false;
                _toolDown = true;
                _rakeOnGround = true;
                _rakeHeadX = x;
                _rakeHeadY = _floorY - 1f;
                _rakeHeapX = x;
                return true;
            }

            if (tool == LeafTool.Blower)
            {
                _toolDown = true;
                return true;
            }
            return false;
        }

        public void MoveTool(float x, float y, WindowManager winMgr)
        {
            if (!_toolDown) return;
            float dx = x - _prevToolX;
            _prevToolX = x;
            _toolX = x;
            _toolY = y;
            if (Math.Abs(dx) > 1.5f) _facing = dx > 0 ? 1 : -1;

            if (_activeTool == LeafTool.Shovel && _carried != null)
            {
                _carried.X = x;
                _carried.Y = y + 1f;
            }
            else if (_activeTool == LeafTool.Rake)
            {
                MoveRake(x, y, winMgr);
            }
        }

        private void MoveRake(float x, float y, WindowManager winMgr)
        {
            bool onGround = y >= _floorY - 160;
            float prevHead = _rakeHeadX;
            _rakeHeadX = x;
            _rakeHeadY = onGround ? _floorY - 1f : y;

            if (!onGround)
            {
                // Lifted the rake off the ground: leave the gathered leaves where they were
                if (_rakeOnGround && _carried != null)
                {
                    _carried.Y = _floorY;
                    PlacePile(_carried, winMgr);
                    _carried = null;
                }
                _rakeOnGround = false;
                return;
            }
            _rakeOnGround = true;

            if (_carried == null) _carried = new LeafPile();

            float r = _carried.Radius;
            float targetHeap = x + _facing * (r * 0.55f + 8f);
            _rakeHeapX += (targetHeap - _rakeHeapX) * 0.45f;
            _carried.X = _rakeHeapX;
            _carried.Y = _floorY;

            float minX = Math.Min(prevHead, x) - 22f;
            float maxX = Math.Max(prevHead, x) + 22f;

            // Gather loose floor leaves the rake passes over
            for (int i = _leaves.Count - 1; i >= 0 && _carried.Count < MaxPileLeaves; i--)
            {
                GroundLeaf g = _leaves[i];
                if (g.Flying || g.Fading || g.Window != IntPtr.Zero) continue;
                bool inSweep = g.X >= minX && g.X <= maxX;
                bool inHeap = Math.Abs(g.X - _carried.X) < r * 0.8f;
                if (inSweep || inHeap)
                {
                    _carried.AddLeaf(_rand, g.ColorIdx, g.Size);
                    _leaves.RemoveAt(i);
                }
            }

            // Push existing floor piles into the heap
            for (int i = _piles.Count - 1; i >= 0 && _carried.Count < MaxPileLeaves; i--)
            {
                LeafPile p = _piles[i];
                if (p.Falling || p.Window != IntPtr.Zero) continue;
                bool touches = (p.X + p.Radius * 0.6f >= minX && p.X - p.Radius * 0.6f <= maxX) ||
                               Math.Abs(p.X - _carried.X) < (p.Radius + _carried.Radius) * 0.6f;
                if (!touches) continue;
                while (p.Count > 0 && _carried.Count < MaxPileLeaves)
                {
                    PileLeaf pl = p.TakeTopLeaf();
                    _carried.AddLeaf(_rand, pl.ColorIdx, pl.Size);
                }
                if (p.Count == 0) _piles.RemoveAt(i);
            }
        }

        public void EndTool(float x, float y, WindowManager winMgr)
        {
            if (!_toolDown) return;
            MoveTool(x, y, winMgr);
            _toolDown = false;

            if (_carried != null)
            {
                if (_activeTool == LeafTool.Rake) _carried.Y = _floorY;
                if (_carried.Count > 0) PlacePile(_carried, winMgr);
                _carried = null;
            }
        }

        /// <summary>Drops whatever is being carried right where it is (used when switching weather or tools).</summary>
        public void CancelTool()
        {
            if (_carried != null && _carried.Count > 0)
            {
                _carried.Falling = _carried.Y < _floorY - 2f;
                _piles.Add(_carried);
            }
            _carried = null;
            _toolDown = false;
        }

        /// <summary>Puts a carried pile down: on a window ledge, on the floor, or falling.</summary>
        private void PlacePile(LeafPile p, WindowManager winMgr)
        {
            p.Falling = false;
            p.Window = IntPtr.Zero;
            p.Vy = 0f;

            if (winMgr != null && p.Y < _floorY - 30)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    Rectangle b = windows[w].Bounds;
                    if (p.X >= b.Left + 8 && p.X <= b.Right - 8 && p.Y >= b.Top - 50 && p.Y <= b.Top + 25)
                    {
                        p.Y = b.Top;
                        p.Window = windows[w].Handle;
                        p.WinOffsetX = p.X - b.Left;
                        AddPile(p);
                        return;
                    }
                }
            }

            if (p.Y >= _floorY - 40)
            {
                p.Y = _floorY;
                MergeOrAddFloorPile(p);
                return;
            }

            p.Falling = true;
            p.PrevY = p.Y;
            AddPile(p);
        }

        private void MergeOrAddFloorPile(LeafPile p)
        {
            for (int i = 0; i < _piles.Count; i++)
            {
                LeafPile o = _piles[i];
                if (o == p || o.Falling || o.Window != IntPtr.Zero) continue;
                if (Math.Abs(o.X - p.X) < (o.Radius + p.Radius) * 0.5f)
                {
                    while (p.Count > 0 && o.Count < MaxPileLeaves)
                    {
                        PileLeaf pl = p.TakeTopLeaf();
                        o.AddLeaf(_rand, pl.ColorIdx, pl.Size);
                    }
                    if (p.Count == 0)
                    {
                        _piles.Remove(p);
                        return;
                    }
                }
            }
            AddPile(p);
        }

        private void AddPile(LeafPile p)
        {
            if (!_piles.Contains(p)) _piles.Add(p);
            while (_piles.Count > MaxPiles) Burst(_piles[0]);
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
            if (!_toolDown && _cursorOnScreen)
            {
                _toolX = mouseX;
                _toolY = mouseY;
            }

            if (_toolDown && _activeTool == LeafTool.Blower)
            {
                if (_cursorOnScreen) { _toolX = mouseX; _toolY = mouseY; }
                ApplyBlower();
            }

            UpdateLeaves(winMgr, wind);
            UpdatePiles(winMgr);

            if (_fadingAll && _leaves.Count == 0 && _piles.Count == 0)
            {
                _fadingAll = false;
            }
        }

        private bool GetNozzle(out float nx, out float ny)
        {
            nx = _toolX + _facing * 61f;
            ny = _toolY + 24f;
            return _toolDown && _activeTool == LeafTool.Blower;
        }

        /// <summary>Blower cone in local coordinates, so falling weather leaves can be pushed too.</summary>
        public bool TryGetBlowerCone(out float nozzleX, out float nozzleY, out int facing)
        {
            facing = _facing;
            return GetNozzle(out nozzleX, out nozzleY);
        }

        /// <summary>Force (0..1) the blower applies at a point, 0 outside the air stream.</summary>
        public static float BlowerStrengthAt(float nx, float ny, int facing, float x, float y)
        {
            const float reach = 240f;
            float along = (x - nx) * facing;
            if (along < -10f || along > reach) return 0f;
            float spread = 34f + Math.Max(0f, along) * 0.42f;
            float off = Math.Abs(y - ny);
            if (off > spread) return 0f;
            float a = 1f - Math.Max(0f, along) / reach;
            float b = 1f - off / spread * 0.6f;
            return a * b;
        }

        private void ApplyBlower()
        {
            float nx, ny;
            GetNozzle(out nx, out ny);

            for (int i = 0; i < _leaves.Count; i++)
            {
                GroundLeaf g = _leaves[i];
                float s = BlowerStrengthAt(nx, ny, _facing, g.X, g.Y);
                if (s <= 0f) continue;
                if (!g.Flying)
                {
                    g.Flying = true;
                    g.FromPile = true;
                    g.Window = IntPtr.Zero;
                    g.PrevY = g.Y;
                    g.Spin = (float)((_rand.NextDouble() - 0.5) * 24.0);
                }
                g.Vx += _facing * s * 2.1f;
                g.Vy -= s * (0.9f + (float)_rand.NextDouble() * 0.6f);
            }

            // Strip leaves off the surface of piles caught in the air stream
            for (int i = _piles.Count - 1; i >= 0; i--)
            {
                LeafPile p = _piles[i];
                float s = BlowerStrengthAt(nx, ny, _facing, p.X, p.Y - p.Height * 0.5f);
                if (s <= 0f) s = BlowerStrengthAt(nx, ny, _facing, p.X - _facing * p.Radius * 0.7f, p.Y - p.Height * 0.4f);
                if (s <= 0f) continue;
                int n = 1 + (int)(s * 3f);
                for (int k = 0; k < n && p.Count > 0; k++)
                {
                    PileLeaf pl = p.TakeTopLeaf();
                    PointF pos = p.LeafPosition(pl);
                    SpawnFlying(pos.X, pos.Y, _facing * (2.5f + s * 5f), -(1.5f + s * 3.5f + (float)_rand.NextDouble() * 1.5f), pl.ColorIdx, pl.Size, pl.Angle);
                }
                if (p.Count == 0) _piles.RemoveAt(i);
            }
        }

        private void UpdateLeaves(WindowManager winMgr, float wind)
        {
            bool windy = Math.Abs(wind) > 1.8f;

            for (int i = _leaves.Count - 1; i >= 0; i--)
            {
                GroundLeaf g = _leaves[i];
                g.Age++;

                if (_fadingAll || g.Fading)
                {
                    g.Alpha -= _fadingAll ? 0.025f : 0.02f;
                    if (g.Alpha <= 0f) { _leaves.RemoveAt(i); continue; }
                }

                if (!g.Flying)
                {
                    if (g.Window != IntPtr.Zero)
                    {
                        Rectangle b;
                        bool moved;
                        if (winMgr != null && winMgr.TryGetWindowCurrentBounds(g.Window, out b, out moved) && !moved)
                        {
                            g.X = b.Left + g.WinOffsetX;
                            g.Y = b.Top - g.Size * 0.3f;
                        }
                        else
                        {
                            LiftLeaf(g, (float)((_rand.NextDouble() - 0.5) * 2.0), 1f);
                        }
                    }
                    else if (windy && _rand.Next(0, 900) == 0)
                    {
                        // A gust makes a loose leaf skitter along the ground
                        LiftLeaf(g, wind * (0.8f + (float)_rand.NextDouble()), -(1f + (float)_rand.NextDouble() * 1.5f));
                    }
                    continue;
                }

                // Flying leaf physics: gravity, air drag and flutter
                g.PrevY = g.Y;
                g.Phase += 0.12f;
                g.Vy += 0.16f;
                g.Vx *= 0.965f;
                g.Vy *= 0.985f;
                if (g.Vy > 3.2f) g.Vy = 3.2f;
                g.X += g.Vx + (float)Math.Sin(g.Phase) * 0.7f + wind * 0.25f;
                g.Y += g.Vy;
                g.Angle += g.Spin;
                g.Spin *= 0.99f;

                if (g.X < -60f || g.X > _screenW + 60f || g.Y > _screenH + 40f)
                {
                    _leaves.RemoveAt(i);
                    continue;
                }

                if (g.Vy > 0f && winMgr != null)
                {
                    IntPtr hit;
                    int top;
                    float offX;
                    if (winMgr.CheckLedgeCollision(g.X, g.Y, g.PrevY, out hit, out top, out offX) && g.PrevY <= top)
                    {
                        g.Flying = false;
                        g.Window = hit;
                        g.WinOffsetX = offX;
                        g.Y = top - g.Size * 0.3f;
                        g.Vx = g.Vy = 0f;
                        continue;
                    }
                }

                if (g.Vy > 0f && g.Y >= _floorY - 2f)
                {
                    g.Flying = false;
                    g.Window = IntPtr.Zero;
                    g.Y = _floorY - (float)(1.0 + _rand.NextDouble() * 5.0);
                    g.Vx = g.Vy = 0f;
                    TrimLooseLeaves();
                }
            }
        }

        private void LiftLeaf(GroundLeaf g, float vx, float vy)
        {
            g.Flying = true;
            g.Window = IntPtr.Zero;
            g.PrevY = g.Y;
            g.Vx = vx;
            g.Vy = vy;
            g.Spin = (float)((_rand.NextDouble() - 0.5) * 16.0);
        }

        private void UpdatePiles(WindowManager winMgr)
        {
            for (int i = _piles.Count - 1; i >= 0; i--)
            {
                LeafPile p = _piles[i];

                if (_fadingAll)
                {
                    p.Alpha -= 0.025f;
                    if (p.Alpha <= 0f) { _piles.RemoveAt(i); continue; }
                }

                if (p.Window != IntPtr.Zero)
                {
                    Rectangle b;
                    bool moved;
                    if (winMgr != null && winMgr.TryGetWindowCurrentBounds(p.Window, out b, out moved))
                    {
                        // Rides along with the window, like a snowman
                        p.X = b.Left + p.WinOffsetX;
                        p.Y = b.Top;
                    }
                    else
                    {
                        p.Window = IntPtr.Zero;
                        p.Falling = true;
                        p.PrevY = p.Y;
                        p.Vy = 0f;
                    }
                    continue;
                }

                if (!p.Falling) continue;

                p.PrevY = p.Y;
                p.Vy = Math.Min(14f, p.Vy + 0.8f);
                p.Y += p.Vy;

                if (winMgr != null)
                {
                    IntPtr hit;
                    int top;
                    float offX;
                    if (winMgr.CheckLedgeCollision(p.X, p.Y, p.PrevY, out hit, out top, out offX) && p.PrevY <= top)
                    {
                        p.Falling = false;
                        p.Window = hit;
                        p.WinOffsetX = offX;
                        p.Y = top;
                        SpillOnLanding(p);
                        continue;
                    }
                }

                if (p.Y >= _floorY)
                {
                    p.Y = _floorY;
                    p.Falling = false;
                    SpillOnLanding(p);
                    if (p.Count == 0) { _piles.RemoveAt(i); continue; }
                    MergeOrAddFloorPile(p);
                }
            }
        }

        private void SpillOnLanding(LeafPile p)
        {
            int n = Math.Min(p.Count - 1, 3 + (int)(p.Vy * 0.4f));
            for (int k = 0; k < n; k++)
            {
                PileLeaf pl = p.TakeTopLeaf();
                PointF pos = p.LeafPosition(pl);
                float side = _rand.Next(0, 2) == 0 ? -1f : 1f;
                SpawnFlying(pos.X, pos.Y, side * (1.5f + (float)_rand.NextDouble() * 2.5f), -(1.5f + (float)_rand.NextDouble() * 2f), pl.ColorIdx, pl.Size, pl.Angle);
            }
            p.Vy = 0f;
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        private void EnsureBrushes()
        {
            if (_brushes != null) return;
            _brushes = new SolidBrush[Palette.Length * 3];
            float[] shades = new float[] { 0.62f, 0.8f, 1f };
            for (int c = 0; c < Palette.Length; c++)
            {
                for (int s = 0; s < 3; s++)
                {
                    Color b = Palette[c];
                    _brushes[c * 3 + s] = new SolidBrush(Color.FromArgb(235, (int)(b.R * shades[s]), (int)(b.G * shades[s]), (int)(b.B * shades[s])));
                }
            }
            _veinPen = new Pen(Color.FromArgb(95, 90, 40, 12), 1f);
        }

        private void FillLeaf(Graphics g, float x, float y, float angleDeg, float size, float tumble, int colorIdx, int shade, float alpha, bool vein)
        {
            double a = angleDeg * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            for (int i = 0; i < UnitLeaf.Length; i++)
            {
                float ux = UnitLeaf[i].X * tumble * size;
                float uy = UnitLeaf[i].Y * size;
                _polyBuf[i] = new PointF(x + ux * c - uy * s, y + ux * s + uy * c);
            }

            if (alpha >= 0.99f)
            {
                g.FillPolygon(_brushes[colorIdx * 3 + shade], _polyBuf);
            }
            else
            {
                Color bc = _brushes[colorIdx * 3 + shade].Color;
                using (SolidBrush fb = new SolidBrush(Color.FromArgb((int)(bc.A * Math.Max(0f, alpha)), bc)))
                {
                    g.FillPolygon(fb, _polyBuf);
                }
            }

            if (vein && alpha > 0.5f)
            {
                g.DrawLine(_veinPen, x + 0.55f * size * s, y - 0.55f * size * c, x - 0.5f * size * s, y + 0.5f * size * c);
            }
        }

        /// <summary>Ground leaves, piles and flying leaves (drawn behind the falling weather leaves).</summary>
        public void Draw(Graphics g)
        {
            if (!HasItems) return;
            EnsureBrushes();

            for (int i = 0; i < _piles.Count; i++) DrawPile(g, _piles[i]);

            for (int i = 0; i < _leaves.Count; i++)
            {
                GroundLeaf l = _leaves[i];
                float tumble = l.Flying ? (float)Math.Cos(l.Phase * 1.3f) : 1f;
                if (Math.Abs(tumble) < 0.2f) tumble = tumble < 0 ? -0.2f : 0.2f;
                // Ground leaves lie flat: squash them vertically a little
                float size = l.Size;
                FillLeaf(g, l.X, l.Y, l.Angle, size, l.Flying ? tumble : 0.95f, l.ColorIdx, l.Flying ? 2 : 1, l.Alpha, !l.Flying);
            }
        }

        private void DrawPile(Graphics g, LeafPile p)
        {
            if (p.Count == 0) return;
            float r = p.Radius, h = p.Height;
            float alpha = Math.Max(0f, Math.Min(1f, p.Alpha));

            // Soft shadow and a dark mound so gaps between leaves look like depth
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb((int)(45 * alpha), 30, 18, 8)))
            {
                g.FillEllipse(shadow, p.X - r * 1.05f, p.Y - 4f, r * 2.1f, 8f);
            }
            using (GraphicsPath mound = new GraphicsPath())
            {
                mound.AddArc(p.X - r * 0.95f, p.Y - h * 0.95f, r * 1.9f, h * 1.9f, 180, 180);
                mound.CloseFigure();
                using (LinearGradientBrush mb = new LinearGradientBrush(
                    new PointF(p.X, p.Y - h), new PointF(p.X, p.Y + 1f),
                    Color.FromArgb((int)(200 * alpha), 150, 70, 25), Color.FromArgb((int)(220 * alpha), 90, 40, 15)))
                {
                    g.FillPath(mb, mound);
                }
            }

            for (int i = 0; i < p.Leaves.Count; i++)
            {
                PileLeaf pl = p.Leaves[i];
                PointF pos = p.LeafPosition(pl);
                int shade = pl.V < 0.35f ? 0 : (pl.V < 0.7f ? 1 : 2);
                FillLeaf(g, pos.X, pos.Y, pl.Angle, pl.Size, 0.9f, pl.ColorIdx, shade, alpha, false);
            }
        }

        /// <summary>The held tool at the cursor (drawn on top of everything).</summary>
        public void DrawToolOverlay(Graphics g)
        {
            LeafTool tool = _toolDown ? _activeTool : LeafTools.Current;
            if (tool == LeafTool.Hand || _fadingAll) return;
            if (!_toolDown && !_cursorOnScreen) return;
            EnsureBrushes();

            if (tool == LeafTool.Rake)
            {
                if (_toolDown && _carried != null && _carried.Count > 0) DrawPile(g, _carried);
                float hx = _toolDown ? _rakeHeadX : _toolX;
                float hy = _toolDown ? _rakeHeadY : _toolY + 6f;
                LeafToolArt.DrawRake(g, hx, hy, _facing, 1f, 0.95f);
            }
            else if (tool == LeafTool.Shovel)
            {
                LeafToolArt.DrawShovel(g, _toolX, _toolY + 1f, _facing, 1f, 0.95f, false);
                if (_toolDown && _carried != null) DrawPile(g, _carried);
                LeafToolArt.DrawShovel(g, _toolX, _toolY + 1f, _facing, 1f, 0.95f, true);
            }
            else if (tool == LeafTool.Blower)
            {
                bool blowing = _toolDown;
                LeafToolArt.DrawBlower(g, _toolX, _toolY, _facing, 1f, 0.95f, blowing, _tick);
            }
        }
    }

    /// <summary>Vector drawings of the hand, rake, shovel and leaf blower (desktop and toolbar icons).</summary>
    public static class LeafToolArt
    {
        private static Pen RoundPen(Color c, float w)
        {
            Pen p = new Pen(c, w);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        private static Color A(float alpha, int r, int g, int b)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255 * alpha))), r, g, b);
        }

        private static void Begin(Graphics g, float x, float y, int facing, float scale, out GraphicsState st)
        {
            st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(x, y);
            g.ScaleTransform(scale * (facing < 0 ? -1f : 1f), scale);
        }

        /// <summary>Leaf rake; (x, y) is the bottom of the tines.</summary>
        public static void DrawRake(Graphics g, float x, float y, int facing, float scale, float alpha)
        {
            GraphicsState st;
            Begin(g, x, y, facing, scale, out st);
            try
            {
                using (LinearGradientBrush wood = new LinearGradientBrush(new PointF(-50f, -96f), new PointF(-2f, -22f),
                    A(alpha, 200, 150, 95), A(alpha, 140, 92, 50)))
                using (Pen handle = new Pen(wood, 4.2f))
                {
                    handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                    g.DrawLine(handle, -4f, -24f, -46f, -96f);
                }
                using (Pen tine = RoundPen(A(alpha, 40, 150, 70), 2.2f))
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float tx = -19f + i * 4.75f;
                        g.DrawBezier(tine, new PointF(-4f, -22f), new PointF(-4f + (tx + 4f) * 0.3f, -14f),
                            new PointF(tx, -6f), new PointF(tx + 1.5f, 0f));
                    }
                }
                using (Pen bar = RoundPen(A(alpha, 30, 120, 55), 2.4f))
                {
                    g.DrawArc(bar, -17f, -14f, 30f, 10f, 200, 140);
                }
                using (SolidBrush collar = new SolidBrush(A(alpha, 220, 60, 40)))
                {
                    g.FillEllipse(collar, -8f, -28f, 8f, 8f);
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Shovel; (x, y) is the centre of the blade's top. Draw the back first, then the front lip over a carried pile.</summary>
        public static void DrawShovel(Graphics g, float x, float y, int facing, float scale, float alpha, bool frontOnly)
        {
            GraphicsState st;
            Begin(g, x, y, facing, scale, out st);
            try
            {
                if (!frontOnly)
                {
                    using (LinearGradientBrush wood = new LinearGradientBrush(new PointF(-64f, -60f), new PointF(-16f, -4f),
                        A(alpha, 200, 150, 95), A(alpha, 140, 92, 50)))
                    using (Pen handle = new Pen(wood, 4.2f))
                    {
                        handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                        g.DrawLine(handle, -18f, -3f, -58f, -54f);
                    }
                    using (Pen grip = RoundPen(A(alpha, 40, 40, 46), 3.4f))
                    {
                        g.DrawLine(grip, -66f, -50f, -52f, -60f);
                    }
                    using (SolidBrush back = new SolidBrush(A(alpha, 120, 30, 30)))
                    {
                        g.FillPolygon(back, new PointF[] { new PointF(-21f, -4f), new PointF(21f, -4f), new PointF(19f, -1f), new PointF(-19f, -1f) });
                    }
                }
                else
                {
                    using (GraphicsPath blade = new GraphicsPath())
                    {
                        blade.AddPolygon(new PointF[] { new PointF(-21f, -2f), new PointF(22f, -2f), new PointF(17f, 6f), new PointF(-17f, 6f) });
                        using (LinearGradientBrush bb = new LinearGradientBrush(new PointF(0f, -2f), new PointF(0f, 7f),
                            A(alpha, 235, 70, 60), A(alpha, 150, 25, 25)))
                        {
                            g.FillPath(bb, blade);
                        }
                    }
                    using (Pen shine = RoundPen(A(alpha * 0.7f, 255, 200, 190), 1.2f))
                    {
                        g.DrawLine(shine, -16f, 0f, 14f, 0f);
                    }
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Leaf blower; (x, y) is the handle the cursor holds. The nozzle is ~61px ahead.</summary>
        public static void DrawBlower(Graphics g, float x, float y, int facing, float scale, float alpha, bool blowing, float tick)
        {
            GraphicsState st;
            Begin(g, x, y, facing, scale, out st);
            try
            {
                float shake = blowing ? (float)Math.Sin(tick * 2.7f) * 0.6f : 0f;
                g.TranslateTransform(0f, shake);

                // Air stream
                if (blowing)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float t = ((tick * 0.08f) + k * 0.25f) % 1f;
                        float sx = 64f + t * 150f;
                        float sy = 24f + (k - 1.5f) * (6f + t * 22f);
                        int a = (int)(150 * alpha * (1f - t));
                        using (Pen air = RoundPen(Color.FromArgb(Math.Max(0, a), 235, 245, 255), 1.6f))
                        {
                            g.DrawBezier(air, new PointF(sx, sy), new PointF(sx + 12f, sy - 4f), new PointF(sx + 22f, sy + 4f), new PointF(sx + 34f, sy));
                        }
                    }
                }

                // Tube and nozzle
                using (Pen tube = RoundPen(A(alpha, 70, 74, 84), 7f))
                {
                    g.DrawLine(tube, 12f, 16f, 58f, 24f);
                }
                using (Pen tubeHi = RoundPen(A(alpha * 0.6f, 150, 156, 170), 1.6f))
                {
                    g.DrawLine(tubeHi, 14f, 14f, 56f, 21.5f);
                }
                using (SolidBrush nozzle = new SolidBrush(A(alpha, 40, 42, 50)))
                {
                    g.FillPolygon(nozzle, new PointF[] { new PointF(55f, 19f), new PointF(62f, 19.5f), new PointF(62f, 28.5f), new PointF(55f, 28f) });
                }

                // Handle loop (held by the cursor)
                using (Pen loop = RoundPen(A(alpha, 30, 32, 38), 3.6f))
                {
                    g.DrawArc(loop, -11f, -2f, 22f, 16f, 180, 180);
                }

                // Engine body
                using (GraphicsPath body = VectorIcons.CreateRoundedRect(new RectangleF(-17f, 5f, 34f, 22f), 7f))
                using (LinearGradientBrush bb = new LinearGradientBrush(new PointF(0f, 5f), new PointF(0f, 27f),
                    A(alpha, 255, 150, 50), A(alpha, 210, 90, 20)))
                {
                    g.FillPath(bb, body);
                }
                using (SolidBrush vent = new SolidBrush(A(alpha, 60, 40, 30)))
                {
                    for (int i = 0; i < 3; i++) g.FillRectangle(vent, -11f + i * 5f, 13f, 2.6f, 8f);
                }
                using (SolidBrush cap = new SolidBrush(A(alpha, 245, 245, 240)))
                {
                    g.FillEllipse(cap, 6f, 9f, 7f, 7f);
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Simple open hand (toolbar icon for "no tool").</summary>
        public static void DrawHand(Graphics g, float x, float y, float scale, float alpha, Color color)
        {
            GraphicsState st;
            Begin(g, x, y, 1, scale, out st);
            try
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(255 * alpha), color)))
                {
                    using (GraphicsPath palm = VectorIcons.CreateRoundedRect(new RectangleF(-9f, -2f, 18f, 16f), 6f)) g.FillPath(b, palm);
                    float[] fx = new float[] { -8.5f, -4f, 0.5f, 5f };
                    float[] fh = new float[] { 11f, 14f, 13f, 10f };
                    for (int i = 0; i < 4; i++)
                    {
                        using (GraphicsPath f = VectorIcons.CreateRoundedRect(new RectangleF(fx[i], 2f - fh[i], 3.8f, fh[i] + 2f), 1.9f)) g.FillPath(b, f);
                    }
                    GraphicsState ts = g.Save();
                    g.TranslateTransform(9f, 6f);
                    g.RotateTransform(-40f);
                    using (GraphicsPath th = VectorIcons.CreateRoundedRect(new RectangleF(-2f, -9f, 4f, 11f), 2f)) g.FillPath(b, th);
                    g.Restore(ts);
                }
            }
            finally { g.Restore(st); }
        }

        /// <summary>Draws a tool icon fitted into a box (toolbar).</summary>
        public static void DrawIcon(Graphics g, LeafTool tool, RectangleF box, Color handColor)
        {
            RectangleF bounds;
            switch (tool)
            {
                case LeafTool.Rake: bounds = new RectangleF(-50f, -99f, 70f, 101f); break;
                case LeafTool.Shovel: bounds = new RectangleF(-68f, -62f, 92f, 70f); break;
                case LeafTool.Blower: bounds = new RectangleF(-18f, -4f, 82f, 33f); break;
                default: bounds = new RectangleF(-10f, -13f, 22f, 28f); break;
            }
            float scale = Math.Min(box.Width / bounds.Width, box.Height / bounds.Height);
            float x = box.X + box.Width * 0.5f - (bounds.X + bounds.Width * 0.5f) * scale;
            float y = box.Y + box.Height * 0.5f - (bounds.Y + bounds.Height * 0.5f) * scale;

            switch (tool)
            {
                case LeafTool.Rake: DrawRake(g, x, y, 1, scale, 1f); break;
                case LeafTool.Shovel:
                    DrawShovel(g, x, y, 1, scale, 1f, false);
                    DrawShovel(g, x, y, 1, scale, 1f, true);
                    break;
                case LeafTool.Blower: DrawBlower(g, x, y, 1, scale, 1f, false, 0f); break;
                default: DrawHand(g, x, y, scale, 1f, handColor); break;
            }
        }
    }
}
