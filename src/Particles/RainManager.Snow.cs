using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using BoWeather;

namespace BoWeather.Particles
{
    public partial class RainManager
    {
        private class SnowFx
        {
            public bool IsBreath;
            public bool IsSteam;
            public float X, Y, Vx, Vy;
            public float Age, MaxAge;
            public float Radius, MaxRadius;
            public Color Tint;
        }

        private class ThrownSnowball
        {
            public float X, Y, Vx, Vy;
            public RainCharacter Thrower, Target;
            public IntPtr Window;
            public int Life, MaxLife;
        }

        private readonly List<SnowFx> _snowFx = new List<SnowFx>();
        private readonly List<ThrownSnowball> _thrownSnowballs = new List<ThrownSnowball>();
        private const int MaxSnowFx = 72;

        // ------------------------------------------------------------------
        // Lifecycle & atmospheric particles (warm breath puffs, sparkles)
        // ------------------------------------------------------------------

        private void ClearSnowActivity(RainCharacter c)
        {
            if (c == null) return;
            c.WatchSnowman = null;
            c.LastSnowman = null;
            c.WatchTree = null;
            c.LastTree = null;
            c.SnowHeading = false;
            c.CatchFlake = null;
            c.CatchSmileTimer = 0;
            c.PlowPhase = 0;
            c.PlowHopTick = 0;
            if (c.FightPartner != null)
            {
                RainCharacter fp = c.FightPartner;
                c.FightPartner = null;
                c.FightPhase = 0;
                c.FightRounds = 0;
                if (fp.FightPartner == c)
                {
                    fp.FightPartner = null;
                    fp.FightPhase = 0;
                    fp.FightRounds = 0;
                    if (fp.State == RainCharacter.StateSnowFight)
                    {
                        fp.State = RainCharacter.StateWalk;
                        fp.Timer = 200 + _rand.Next(0, 240);
                        fp.FrameTick = 0;
                    }
                    fp.FightCooldown = 600;
                }
            }
            c.FightPhase = 0;
            c.FightRounds = 0;
            if (c.InSnowAction)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 200 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        private void ClearAllSnowActivity()
        {
            _snowFx.Clear();
            _thrownSnowballs.Clear();
            for (int i = 0; i < _characters.Count; i++)
            {
                ClearSnowActivity(_characters[i]);
            }
        }

        private void AddSnowFx(SnowFx fx)
        {
            if (_snowFx.Count >= MaxSnowFx) _snowFx.RemoveAt(0);
            _snowFx.Add(fx);
        }

        private void UpdateSnowFx()
        {
            UpdateThrownSnowballs();
            for (int i = _snowFx.Count - 1; i >= 0; i--)
            {
                SnowFx fx = _snowFx[i];
                fx.Age += 1f;
                if (fx.Age >= fx.MaxAge) { _snowFx.RemoveAt(i); continue; }
                fx.X += fx.Vx;
                fx.Y += fx.Vy;
                if (fx.IsSteam)
                {
                    fx.X += (float)Math.Sin(fx.Age * 0.25f) * 0.35f;
                    fx.Vx *= 0.96f;
                    fx.Vy *= 0.992f;
                }
                else if (fx.IsBreath)
                {
                    fx.Vx *= 0.985f;
                    fx.Vy *= 0.99f;
                }
                else
                {
                    fx.Vx *= 0.95f;
                    fx.Vy += 0.02f;
                }
            }
        }

        private void DrawSnowFx(Graphics g)
        {
            DrawThrownSnowballs(g);
            if (_snowFx.Count == 0) return;
            for (int i = 0; i < _snowFx.Count; i++)
            {
                SnowFx fx = _snowFx[i];
                if (fx.Age < 0f) continue;
                float t = fx.Age / fx.MaxAge;
                if (fx.IsBreath || fx.IsSteam)
                {
                    float r = fx.Radius + (fx.MaxRadius - fx.Radius) * t;
                    float alpha = t < 0.2f ? (t / 0.2f) : (1f - t) / 0.8f;
                    int maxA = fx.IsSteam ? 120 : 102;
                    int a = Math.Max(0, Math.Min(255, (int)(alpha * maxA)));
                    if (a <= 2) continue;
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(a, fx.Tint)))
                    {
                        g.FillEllipse(br, fx.X - r, fx.Y - r * 0.82f, r * 2f, r * 1.64f);
                    }
                    using (SolidBrush core = new SolidBrush(Color.FromArgb(a / 2, 255, 255, 255)))
                    {
                        float cr = r * 0.55f;
                        g.FillEllipse(core, fx.X - cr, fx.Y - cr * 0.82f, cr * 2f, cr * 1.64f);
                    }
                }
                else
                {
                    float pulse = (float)Math.Sin(t * Math.PI);
                    int a = Math.Max(0, Math.Min(255, (int)(pulse * 225f)));
                    if (a <= 2) continue;
                    float r = fx.Radius * (0.65f + 0.5f * pulse);
                    using (Pen p = new Pen(Color.FromArgb(a, fx.Tint), 1.5f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, fx.X - r, fx.Y, fx.X + r, fx.Y);
                        g.DrawLine(p, fx.X, fx.Y - r, fx.X, fx.Y + r);
                        float dr = r * 0.58f;
                        g.DrawLine(p, fx.X - dr, fx.Y - dr, fx.X + dr, fx.Y + dr);
                        g.DrawLine(p, fx.X - dr, fx.Y + dr, fx.X + dr, fx.Y - dr);
                    }
                }
            }
        }

        private void SpawnSparkle(float x, float y, Color tint, float size)
        {
            AddSnowFx(new SnowFx
            {
                IsBreath = false,
                X = x,
                Y = y,
                Vx = (float)(_rand.NextDouble() - 0.5) * 0.9f,
                Vy = -0.55f - (float)_rand.NextDouble() * 0.65f,
                Age = 0f,
                MaxAge = 28f + _rand.Next(0, 18),
                Radius = size,
                MaxRadius = size,
                Tint = tint
            });
        }

        private void SpawnBreathPuff(RainCharacter c)
        {
            CharacterFrame f = c.CurrentFrame;
            bool front = f != null && f.Front;
            bool up = c.State == RainCharacter.StateLookUp || c.State == RainCharacter.StateTreeWatch || c.State == RainCharacter.StateSnowCatch;
            float mx = c.X + c.Facing * (front ? 3f : 10f);
            float my = c.Y - (up ? 112f : 107f);
            int puffs = 2 + _rand.Next(0, 2);
            for (int k = 0; k < puffs; k++)
            {
                AddSnowFx(new SnowFx
                {
                    IsBreath = true,
                    X = mx + c.Facing * k * 2.5f + (float)(_rand.NextDouble() - 0.5) * 2f,
                    Y = my - k * 1.5f + (float)(_rand.NextDouble() - 0.5) * 2f,
                    Vx = c.Facing * (0.24f + (float)_rand.NextDouble() * 0.24f),
                    Vy = -(0.30f + (float)_rand.NextDouble() * 0.22f),
                    Age = -k * 2f,
                    MaxAge = 44f + _rand.Next(0, 18),
                    Radius = 2.6f + (float)_rand.NextDouble() * 1.2f,
                    MaxRadius = 7.4f + (float)_rand.NextDouble() * 2.4f,
                    Tint = Color.FromArgb(242, 248, 255)
                });
            }
        }

        /// <summary>#7 Gentle warm white breath puffs when outside in cold snow weather.</summary>
        private void UpdateCharacterBreath(RainCharacter c)
        {
            if (c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) return;
            if (--c.BreathTimer <= 0)
            {
                bool calm = c.State != RainCharacter.StateWalk || c.InSnowAction;
                c.BreathTimer = calm ? (95 + _rand.Next(0, 60)) : (180 + _rand.Next(0, 80));
                SpawnBreathPuff(c);
            }
        }

        // ------------------------------------------------------------------
        // #1 Admiring snowmen
        // ------------------------------------------------------------------

        private const float SnowmanWatchGap = 38f;

        private static bool SnowmanStanding(Snowball b, RainCharacter c)
        {
            return b != null && b.IsSnowman && !b.IsGrabbed && !b.IsFalling && !b.IsMelting
                && b.Alpha > 0.5f && b.AttachedWindow == c.Window;
        }

        private RainCharacter OtherSnowmanWatcher(RainCharacter c, Snowball b)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o != c && !o.Leaving && o.State == RainCharacter.StateSnowmanWatch && o.WatchSnowman == b) return o;
            }
            return null;
        }

        private bool ReactToSnowman(RainCharacter c, float minX, float maxX)
        {
            if (Snowballs == null || c.Partner != null || c.MeetWith != null) return false;
            List<Snowball> balls = Snowballs.Snowballs;
            if (c.LastSnowman != null && (!balls.Contains(c.LastSnowman) || Math.Abs(c.LastSnowman.X - c.X) > 200f)) c.LastSnowman = null;

            for (int i = 0; i < balls.Count; i++)
            {
                Snowball b = balls[i];
                if (b == c.LastSnowman || !SnowmanStanding(b, c)) continue;
                float ahead = (b.X - c.X) * c.Facing;
                if (ahead < 28f || ahead > 95f) continue;

                c.LastSnowman = b;
                if (_rand.Next(0, 100) >= 75) return false;

                RainCharacter other = OtherSnowmanWatcher(c, b);
                int side;
                if (other != null)
                {
                    int count = 0;
                    for (int k = 0; k < _characters.Count; k++)
                        if (_characters[k].State == RainCharacter.StateSnowmanWatch && _characters[k].WatchSnowman == b) count++;
                    if (count >= 2) return false;
                    float otherSide = other.SnowHeading ? other.SnowSpotX - b.X : other.X - b.X;
                    side = otherSide >= 0f ? -1 : 1;
                }
                else
                {
                    side = -c.Facing;
                }

                c.WatchSnowman = b;
                c.State = RainCharacter.StateSnowmanWatch;
                c.SnowHeading = true;
                c.SnowSpotX = Math.Max(minX, Math.Min(maxX, b.X + side * (b.BaseRadius + SnowmanWatchGap)));
                c.Timer = 600;
                return true;
            }
            return false;
        }

        private void EndSnowmanWatch(RainCharacter c, bool turn)
        {
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 260);
            c.FrameTick = 0;
            c.WatchSnowman = null;
            c.SnowHeading = false;
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdateSnowmanWatch(RainCharacter c)
        {
            Snowball b = c.WatchSnowman;
            if (Snowballs == null || !Snowballs.Snowballs.Contains(b) || !SnowmanStanding(b, c))
            {
                EndSnowmanWatch(c, false);
                return;
            }
            if (c.SnowHeading)
            {
                float d = c.SnowSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.SnowHeading = false;
                    c.Facing = b.X >= c.X ? 1 : -1;
                    c.Timer = 240 + _rand.Next(0, 180);
                    RainCharacter o = OtherSnowmanWatcher(c, b);
                    if (o != null && !o.SnowHeading)
                    {
                        int t = 280 + _rand.Next(0, 140);
                        c.Timer = t;
                        o.Timer = Math.Max(o.Timer, t);
                    }
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) EndSnowmanWatch(c, false);
                return;
            }

            c.Facing = b.X >= c.X ? 1 : -1;
            if (c.Timer % 70 == 20)
            {
                SpawnSparkle((c.X + b.X) * 0.5f + (float)(_rand.NextDouble() - 0.5) * 20f,
                    c.Y - 95f - (float)_rand.NextDouble() * 25f, Color.FromArgb(205, 236, 255), 4.5f);
            }
            if (c.Timer <= 0) EndSnowmanWatch(c, _rand.Next(0, 10) < 4);
        }

        // ------------------------------------------------------------------
        // #2 Admiring Christmas trees & warm fairy-light illumination
        // ------------------------------------------------------------------

        private static bool TreeStanding(ChristmasTreeItem t, RainCharacter c)
        {
            return t != null && !t.IsGrabbed && t.AttachedWindow == c.Window && Math.Abs(t.Y - c.Y) < 42f;
        }

        private RainCharacter OtherTreeWatcher(RainCharacter c, ChristmasTreeItem t)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o != c && !o.Leaving && o.State == RainCharacter.StateTreeWatch && o.WatchTree == t) return o;
            }
            return null;
        }

        private bool ReactToTree(RainCharacter c, float minX, float maxX)
        {
            if (Christmas == null || Christmas.Trees.Count == 0 || c.Partner != null || c.MeetWith != null) return false;
            List<ChristmasTreeItem> trees = Christmas.Trees;
            if (c.LastTree != null && (!trees.Contains(c.LastTree) || Math.Abs(c.LastTree.X - c.X) > 240f)) c.LastTree = null;

            for (int i = 0; i < trees.Count; i++)
            {
                ChristmasTreeItem t = trees[i];
                if (t == c.LastTree || !TreeStanding(t, c)) continue;
                float ahead = (t.X - c.X) * c.Facing;
                if (ahead < 40f || ahead > 125f) continue;

                c.LastTree = t;
                if (_rand.Next(0, 100) >= 65) return false;

                RainCharacter other = OtherTreeWatcher(c, t);
                int side;
                if (other != null)
                {
                    int count = 0;
                    for (int k = 0; k < _characters.Count; k++)
                        if (_characters[k].State == RainCharacter.StateTreeWatch && _characters[k].WatchTree == t) count++;
                    if (count >= 2) return false;
                    float otherSide = other.SnowHeading ? other.SnowSpotX - t.X : other.X - t.X;
                    side = otherSide >= 0f ? -1 : 1;
                }
                else
                {
                    side = -c.Facing;
                }

                float standGap = t.Width * t.Scale * 0.42f + 26f;
                c.WatchTree = t;
                c.State = RainCharacter.StateTreeWatch;
                c.SnowHeading = true;
                c.SnowSpotX = Math.Max(minX, Math.Min(maxX, t.X + side * standGap));
                c.Timer = 600;
                return true;
            }
            return false;
        }

        private void EndTreeWatch(RainCharacter c, bool turn)
        {
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 260);
            c.FrameTick = 0;
            c.WatchTree = null;
            c.SnowHeading = false;
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdateTreeWatch(RainCharacter c)
        {
            ChristmasTreeItem t = c.WatchTree;
            if (Christmas == null || !Christmas.Trees.Contains(t) || !TreeStanding(t, c))
            {
                EndTreeWatch(c, false);
                return;
            }
            if (c.SnowHeading)
            {
                float d = c.SnowSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.SnowHeading = false;
                    c.Facing = t.X >= c.X ? 1 : -1;
                    c.Timer = 270 + _rand.Next(0, 180);
                    RainCharacter o = OtherTreeWatcher(c, t);
                    if (o != null && !o.SnowHeading)
                    {
                        int wait = 310 + _rand.Next(0, 150);
                        c.Timer = wait;
                        o.Timer = Math.Max(o.Timer, wait);
                    }
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) EndTreeWatch(c, false);
                return;
            }

            c.Facing = t.X >= c.X ? 1 : -1;
            if (c.Timer % 65 == 15)
            {
                SpawnSparkle((c.X + t.X) * 0.5f + (float)(_rand.NextDouble() - 0.5) * 28f,
                    c.Y - 115f - (float)_rand.NextDouble() * 35f, Color.FromArgb(255, 224, 125), 4.6f);
            }
            if (c.Timer <= 0) EndTreeWatch(c, _rand.Next(0, 10) < 4);
        }

        /// <summary>Warm twinkling light a Christmas tree casts onto nearby characters.</summary>
        private void DrawTreeLight(Graphics g, RainCharacter c, CharacterFrame f, int x, int y)
        {
            if (Christmas == null || Christmas.Trees.Count == 0 || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) return;
            float best = 0f;
            int side = 1;
            float twinkle = 1f;
            List<ChristmasTreeItem> trees = Christmas.Trees;
            for (int i = 0; i < trees.Count; i++)
            {
                ChristmasTreeItem t = trees[i];
                if (t.IsGrabbed || t.AttachedWindow != c.Window || Math.Abs(t.Y - c.Y) > 85f) continue;
                float dx = t.X - c.X, dist = Math.Abs(dx);
                float maxRange = 165f + t.Width * t.Scale * 0.35f;
                if (dist > maxRange) continue;
                float inner = 55f + t.Width * t.Scale * 0.25f;
                float near = dist <= inner ? 1f : 1f - (dist - inner) / Math.Max(40f, maxRange - inner);
                if (near > best)
                {
                    best = near;
                    side = dx >= 0f ? 1 : -1;
                    twinkle = 0.84f + 0.16f * (float)Math.Sin(_tick * 0.11f + t.X * 0.05f);
                }
            }
            best *= twinkle * c.Alpha;
            if (best < 0.03f) return;
            Bitmap lit = CharacterSprites.TreeLitOverlay(f, side);
            if (lit == null) return;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = Math.Min(1f, best * 0.92f);
                ia.SetColorMatrix(cm);
                g.DrawImage(lit, new Rectangle(x, y, lit.Width, lit.Height), 0, 0, lit.Width, lit.Height, GraphicsUnit.Pixel, ia);
            }
        }

        // ------------------------------------------------------------------
        // #3 Startled hop & wave when the snowplow drives past
        // ------------------------------------------------------------------

        private bool CheckSnowplowReaction(RainCharacter c, float minX, float maxX)
        {
            if (Snowplow == null || !Snowplow.IsActive || c.Window != IntPtr.Zero || c.PlowCooldown > 0) return false;
            if (c.State == RainCharacter.StatePlowReact || c.State == RainCharacter.StateWave ||
                c.State == RainCharacter.StateMeet || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling)
            {
                return false;
            }
            float pdx = Snowplow.X - c.X;
            bool headingToward = (Snowplow.Direction > 0 && pdx < 0f && -pdx < 135f)
                || (Snowplow.Direction < 0 && pdx > 0f && pdx < 135f);
            if (!headingToward) return false;

            Unpair(c);
            ClearSnowActivity(c);
            c.State = RainCharacter.StatePlowReact;
            c.PlowPhase = 0;
            c.PlowHopTick = 0;
            c.Timer = 108;
            c.PlowCooldown = 260;
            c.Facing = pdx >= 0f ? 1 : -1;
            return true;
        }

        private void UpdatePlowReact(RainCharacter c, float minX, float maxX)
        {
            if (c.PlowPhase == 0)
            {
                c.PlowHopTick++;
                if (Snowplow != null && Snowplow.IsActive)
                {
                    float push = Snowplow.Direction * 1.1f;
                    float nx = Math.Max(minX, Math.Min(maxX, c.X + push));
                    c.X = nx;
                }
                if (c.PlowHopTick >= 24)
                {
                    c.PlowPhase = 1;
                }
                return;
            }

            if (Snowplow == null || !Snowplow.IsActive || Math.Abs(Snowplow.X - c.X) > 220f || c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 200 + _rand.Next(0, 220);
                c.FrameTick = 0;
                return;
            }
            c.Facing = Snowplow.X >= c.X ? 1 : -1;
        }

        // ------------------------------------------------------------------
        // #8 Looking up & catching falling snowflakes
        // ------------------------------------------------------------------

        private bool TryStartSnowCatch(RainCharacter c)
        {
            if (FindSnowflake == null || c.SnowCatchCooldown > 0 || c.Partner != null || c.MeetWith != null) return false;
            if (((int)_tick + c.Slot * 7) % 25 != 0) return false;
            if (_rand.Next(0, 100) >= 32) return false;

            Particle flake = FindSnowflake(c.X + c.Facing * 20f, c.Y - 145f, 80f, 80f);
            if (flake == null) return false;

            c.CatchFlake = flake;
            c.CatchSmileTimer = 0;
            c.State = RainCharacter.StateSnowCatch;
            c.Timer = 180 + _rand.Next(0, 70);
            c.SnowCatchCooldown = 480 + _rand.Next(0, 420);
            c.Facing = flake.X >= c.X ? 1 : -1;
            return true;
        }

        private void CompleteSnowCatch(RainCharacter c, Particle flake)
        {
            float sx = c.X + c.Facing * 14f;
            float sy = c.Y - 96f;
            if (flake != null)
            {
                sx = flake.X;
                sy = flake.Y;
                flake.IsFadingOut = true;
                flake.Alpha = 0f;
            }
            for (int k = 0; k < 5; k++)
            {
                SpawnSparkle(sx + (float)(_rand.NextDouble() - 0.5) * 14f, sy + (float)(_rand.NextDouble() - 0.5) * 12f,
                    Color.FromArgb(215, 244, 255), 5f);
            }
            SpawnBreathPuff(c);
            c.CatchFlake = null;
            c.CatchSmileTimer = 48;
            c.Timer = 48;
        }

        private void UpdateSnowCatch(RainCharacter c)
        {
            if (c.CatchSmileTimer > 0)
            {
                c.CatchSmileTimer--;
                if (c.CatchSmileTimer <= 0 || c.Timer <= 0)
                {
                    c.CatchFlake = null;
                    c.State = RainCharacter.StateWalk;
                    c.Timer = 220 + _rand.Next(0, 260);
                    c.FrameTick = 0;
                }
                return;
            }

            float catchX = c.X + c.Facing * 14f;
            float catchY = c.Y - 96f;
            Particle f = c.CatchFlake;
            if (f == null || f.IsFadingOut || f.Effect != EffectType.Snow || f.State != ParticleState.Falling || f.Y > c.Y - 40f)
            {
                f = FindSnowflake != null ? FindSnowflake(catchX, catchY - 24f, 44f, 52f) : null;
                c.CatchFlake = f;
            }
            if (f != null)
            {
                if (Math.Abs(f.X - c.X) > 6f) c.Facing = f.X >= c.X ? 1 : -1;
                catchX = c.X + c.Facing * 14f;
                f.X += (catchX - f.X) * 0.09f;
                f.Y += 0.35f;
                float dx = f.X - catchX, dy = f.Y - catchY;
                if (dx * dx + dy * dy <= 24f * 24f)
                {
                    CompleteSnowCatch(c, f);
                    return;
                }
            }

            if (c.Timer <= 0)
            {
                c.CatchFlake = null;
                c.State = RainCharacter.StateWalk;
                c.Timer = 220 + _rand.Next(0, 260);
                c.FrameTick = 0;
            }
        }

        // ------------------------------------------------------------------
        // Snow indicators (! alert badge & pair hearts)
        // ------------------------------------------------------------------

        private void DrawCharacterSnowIndicators(Graphics g, RainCharacter c, CharacterFrame f, float hop)
        {
            if (c.State == RainCharacter.StatePlowReact && c.PlowPhase == 0)
            {
                float bx = c.X + c.Facing * 16f;
                float by = c.Y - f.OffsetY + hop + 24f;
                int a = Math.Max(0, Math.Min(255, (int)(240f * c.Alpha)));
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(a, 255, 210, 64)))
                using (Pen border = new Pen(Color.FromArgb(a, 255, 255, 255), 1.4f))
                {
                    g.FillEllipse(bg, bx - 9f, by - 9f, 18f, 18f);
                    g.DrawEllipse(border, bx - 9f, by - 9f, 18f, 18f);
                }
                using (Pen ex = new Pen(Color.FromArgb(a, 55, 36, 12), 2.3f))
                {
                    ex.StartCap = LineCap.Round;
                    ex.EndCap = LineCap.Round;
                    g.DrawLine(ex, bx, by - 5f, bx, by + 1f);
                }
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(a, 55, 36, 12)))
                {
                    g.FillEllipse(dot, bx - 1.3f, by + 3.4f, 2.6f, 2.6f);
                }
            }
            else if (c.State == RainCharacter.StateSnowmanWatch && !c.SnowHeading && c.Kind == "girl" && c.WatchSnowman != null)
            {
                RainCharacter other = OtherSnowmanWatcher(c, c.WatchSnowman);
                if (other != null && other.Kind == "boy" && !other.SnowHeading)
                {
                    float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                    DrawHeart(g, c.WatchSnowman.X, c.Y - f.OffsetY + 26f + bob, 6f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StateTreeWatch && !c.SnowHeading && c.Kind == "girl" && c.WatchTree != null)
            {
                RainCharacter other = OtherTreeWatcher(c, c.WatchTree);
                if (other != null && other.Kind == "boy" && !other.SnowHeading)
                {
                    float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                    DrawHeart(g, (c.X + other.X) * 0.5f, c.Y - f.OffsetY + 24f + bob, 6f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StateHotCocoa && !c.Sprites.HasHotCocoa)
            {
                // Clean small cocoa mug overlay when an outfit (e.g. yukata) uses stand-in standing pose
                float mx = c.X + c.Facing * 2f, my = c.Y - 82f;
                int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
                using (SolidBrush mug = new SolidBrush(Color.FromArgb(a, 198, 48, 48)))
                using (Pen rim = new Pen(Color.FromArgb(a, 110, 26, 26), 1.4f))
                {
                    g.FillRectangle(mug, mx - 5.5f, my - 6f, 11f, 12f);
                    g.DrawRectangle(rim, mx - 5.5f, my - 6f, 11f, 12f);
                    g.DrawArc(rim, mx + 3.5f, my - 4f, 5f, 7f, -90, 180);
                }
            }
        }

        // ------------------------------------------------------------------
        // #5 Playful snowball fight between two characters
        // ------------------------------------------------------------------

        private const float SnowFightGravity = 0.28f;

        private bool TryStartSnowFight(RainCharacter c, float minX, float maxX)
        {
            if (c.FightCooldown > 0 || c.Partner != null || c.MeetWith != null || c.FightPartner != null) return false;
            if (((int)_tick + c.Slot * 11) % 35 != 0) return false;

            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o == c || o.Leaving || o.Window != c.Window || o.Partner != null || o.MeetWith != null ||
                    o.FightPartner != null || o.State != RainCharacter.StateWalk || o.FightCooldown > 0)
                {
                    continue;
                }
                float dx = Math.Abs(o.X - c.X);
                if (dx < 85f || dx > 280f) continue;
                if (_rand.Next(0, 100) >= 36) { c.FightCooldown = 120; return false; }

                int rounds = 2 + _rand.Next(0, 2);
                c.FightPartner = o; o.FightPartner = c;
                c.FightRounds = rounds; o.FightRounds = rounds;
                c.State = RainCharacter.StateSnowFight;
                o.State = RainCharacter.StateSnowFight;
                c.Facing = o.X >= c.X ? 1 : -1;
                o.Facing = c.X >= o.X ? 1 : -1;

                // Ensure comfortable throwing gap (140..220 px)
                float mid = (c.X + o.X) * 0.5f;
                float halfGap = 86f;
                c.SnowSpotX = Math.Max(minX, Math.Min(maxX, mid + (c.X <= o.X ? -halfGap : halfGap)));
                o.SnowSpotX = Math.Max(minX, Math.Min(maxX, mid + (o.X <= c.X ? -halfGap : halfGap)));
                c.FightPhase = 0;
                o.FightPhase = 0;
                c.Timer = 140;
                o.Timer = 140;
                // Mark c as first attacker by assigning slightly shorter position/hold
                c.SnowHeading = true;   // true = throws next once both reach spots
                o.SnowHeading = false;  // false = waits / dodges first
                return true;
            }
            return false;
        }

        private void EndSnowFightPair(RainCharacter c)
        {
            RainCharacter o = c.FightPartner;
            ClearSnowActivity(c);
            c.FightCooldown = 1400 + _rand.Next(0, 600);
            if (o != null)
            {
                ClearSnowActivity(o);
                o.FightCooldown = 1400 + _rand.Next(0, 600);
            }
        }

        private void SpawnThrownSnowball(RainCharacter thrower, RainCharacter target)
        {
            float sx = thrower.X + thrower.Facing * 20f;
            float sy = thrower.Y - 96f;
            float tx = target.X;
            float ty = target.Y - 82f;
            float dx = tx - sx;
            int flight = Math.Max(18, Math.Min(30, (int)(Math.Abs(dx) / 7.5f)));
            float vx = dx / flight;
            float vy = (ty - sy - 0.5f * SnowFightGravity * flight * flight) / flight;
            _thrownSnowballs.Add(new ThrownSnowball
            {
                X = sx,
                Y = sy,
                Vx = vx,
                Vy = vy,
                Thrower = thrower,
                Target = target,
                Window = thrower.Window,
                Life = 0,
                MaxLife = flight + 10
            });
        }

        private void UpdateSnowFight(RainCharacter c, float minX, float maxX)
        {
            RainCharacter o = c.FightPartner;
            if (o == null || o.Leaving || o.FightPartner != c || o.Window != c.Window || o.State != RainCharacter.StateSnowFight)
            {
                EndSnowFightPair(c);
                return;
            }

            switch (c.FightPhase)
            {
                case 0: // Step cleanly into throwing stance positions
                {
                    float d = Math.Max(minX, Math.Min(maxX, c.SnowSpotX)) - c.X;
                    if (Math.Abs(d) > WalkSpeed + 0.5f && c.Timer > 0)
                    {
                        c.Facing = d > 0 ? 1 : -1;
                        MoveCharacterBy(c, c.Facing * WalkSpeed * 1.15f);
                        AnimateWalk(c);
                    }
                    else
                    {
                        c.Facing = o.X >= c.X ? 1 : -1;
                        if (Math.Abs(o.SnowSpotX - o.X) <= 6f || c.Timer <= 0)
                        {
                            if (c.SnowHeading)
                            {
                                c.FightPhase = 1;
                                c.Timer = 34;
                            }
                            else
                            {
                                c.FightPhase = 4;
                                c.Timer = 180;
                            }
                        }
                    }
                    return;
                }
                case 1: // Crouch & scoop snowball
                    c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0)
                    {
                        c.FightPhase = 2;
                        c.Timer = 18;
                    }
                    return;
                case 2: // Wind up
                    c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0)
                    {
                        c.FightPhase = 3;
                        c.Timer = 24;
                        SpawnThrownSnowball(c, o);
                    }
                    return;
                case 3: // Follow-through
                    if (c.Timer <= 0)
                    {
                        c.FightPhase = 4;
                        c.Timer = 200;
                    }
                    return;
                case 4: // Waiting for opponent's throw / impact
                    c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0) EndSnowFightPair(c);
                    return;
                case 5: // Startled happy flinch after getting hit!
                    c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0)
                    {
                        c.FightRounds--;
                        o.FightRounds = c.FightRounds;
                        if (c.FightRounds <= 0)
                        {
                            EndSnowFightPair(c);
                            return;
                        }
                        c.FightPhase = 1; // Now I throw back!
                        c.Timer = 34;
                        o.FightPhase = 4;
                        o.Timer = 200;
                    }
                    return;
            }
        }

        private void UpdateThrownSnowballs()
        {
            for (int i = _thrownSnowballs.Count - 1; i >= 0; i--)
            {
                ThrownSnowball b = _thrownSnowballs[i];
                b.Life++;
                b.Vy += SnowFightGravity;
                b.X += b.Vx;
                b.Y += b.Vy;

                if (b.Life % 2 == 0)
                {
                    AddSnowFx(new SnowFx
                    {
                        IsBreath = true,
                        X = b.X,
                        Y = b.Y,
                        Vx = -b.Vx * 0.1f,
                        Vy = -0.15f,
                        Age = 0f,
                        MaxAge = 16f,
                        Radius = 2.4f,
                        MaxRadius = 4.6f,
                        Tint = Color.FromArgb(245, 250, 255)
                    });
                }

                RainCharacter t = b.Target;
                if (t != null && !t.Leaving && t.Window == b.Window)
                {
                    float tx = t.X, ty = t.Y - 82f;
                    float dx = b.X - tx, dy = b.Y - ty;
                    if (dx * dx + dy * dy <= 28f * 28f || b.Life >= b.MaxLife - 10)
                    {
                        // Snow impact splash + sparkles + trigger flinch
                        for (int k = 0; k < 7; k++)
                        {
                            AddSnowFx(new SnowFx
                            {
                                IsBreath = false,
                                X = tx + (float)(_rand.NextDouble() - 0.5) * 18f,
                                Y = ty - 8f + (float)(_rand.NextDouble() - 0.5) * 20f,
                                Vx = (float)(_rand.NextDouble() - 0.5) * 3.0f,
                                Vy = -1.2f - (float)_rand.NextDouble() * 1.6f,
                                Age = 0f,
                                MaxAge = 24f + _rand.Next(0, 12),
                                Radius = 4.6f,
                                MaxRadius = 4.6f,
                                Tint = Color.FromArgb(235, 248, 255)
                            });
                        }
                        if (t.State == RainCharacter.StateSnowFight)
                        {
                            t.FightPhase = 5;
                            t.Timer = 34;
                        }
                        _thrownSnowballs.RemoveAt(i);
                        continue;
                    }
                }

                if (b.Life >= b.MaxLife || b.Y > _floorY + 12f)
                {
                    _thrownSnowballs.RemoveAt(i);
                }
            }
        }

        private void DrawThrownSnowballs(Graphics g)
        {
            if (_thrownSnowballs.Count == 0) return;
            for (int i = 0; i < _thrownSnowballs.Count; i++)
            {
                ThrownSnowball b = _thrownSnowballs[i];
                float r = 6.2f;
                using (SolidBrush body = new SolidBrush(Color.FromArgb(245, 248, 255)))
                using (SolidBrush shade = new SolidBrush(Color.FromArgb(140, 195, 225, 250)))
                using (Pen outline = new Pen(Color.FromArgb(180, 125, 145, 175), 1.1f))
                {
                    g.FillEllipse(body, b.X - r, b.Y - r, r * 2f, r * 2f);
                    g.FillEllipse(shade, b.X - r * 0.5f, b.Y, r * 1.1f, r * 0.8f);
                    g.DrawEllipse(outline, b.X - r, b.Y - r, r * 2f, r * 2f);
                }
            }
        }

        // ------------------------------------------------------------------
        // #9 Warming cold hands & sipping steaming hot cocoa
        // ------------------------------------------------------------------

        private bool TryStartCozyBreak(RainCharacter c)
        {
            if (c.CozyCooldown > 0 || c.Partner != null || c.MeetWith != null || c.FightPartner != null) return false;
            if (((int)_tick + c.Slot * 13) % 45 != 0) return false;
            if (_rand.Next(0, 100) >= 24) return false;

            c.CozyCooldown = 900 + _rand.Next(0, 700);
            if (_rand.Next(0, 2) == 0)
            {
                c.State = RainCharacter.StateWarmHands;
                c.Timer = 190 + _rand.Next(0, 70);
            }
            else
            {
                c.State = RainCharacter.StateHotCocoa;
                c.Timer = 260 + _rand.Next(0, 120);
            }
            return true;
        }

        private void UpdateWarmHands(RainCharacter c)
        {
            if (c.Timer % 52 == 10)
            {
                SpawnBreathPuff(c);
            }
            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        private void UpdateHotCocoa(RainCharacter c)
        {
            if (c.Timer % 18 == 5)
            {
                float mx = c.X + c.Facing * 2f + (float)(_rand.NextDouble() - 0.5) * 4f;
                float my = c.Y - 94f;
                AddSnowFx(new SnowFx
                {
                    IsSteam = true,
                    X = mx,
                    Y = my,
                    Vx = (float)(_rand.NextDouble() - 0.5) * 0.16f,
                    Vy = -0.58f - (float)_rand.NextDouble() * 0.28f,
                    Age = 0f,
                    MaxAge = 40f + _rand.Next(0, 18),
                    Radius = 2.2f,
                    MaxRadius = 6.2f,
                    Tint = Color.FromArgb(255, 250, 244)
                });
            }
            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }
    }
}
