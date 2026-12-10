using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    public partial class RainManager
    {
        private class AutumnFx
        {
            public bool IsWindStreak;
            public bool IsSteam;
            public float X, Y, Vx, Vy;
            public float Age, MaxAge;
            public float Size, MaxRadius;
            public Color Tint;
        }

        private readonly List<AutumnFx> _autumnFx = new List<AutumnFx>();
        private const int MaxAutumnFx = 72;

        // ------------------------------------------------------------------
        // Lifecycle & atmospheric particles (warm sparkles & wind gusts)
        // ------------------------------------------------------------------

        private void ClearAutumnActivity(RainCharacter c)
        {
            if (c == null) return;
            c.TargetPile = null;
            c.LastPile = null;
            c.AutumnHeading = false;
            c.LeafJumpPhase = 0;
            c.LeafJumpTick = 0;
            c.CatchLeaf = null;
            c.LeafCatchSmileTimer = 0;
            c.SweepTick = 0;
            c.SweepLeavesGathered = 0;
            if (c.LeafTossPartner != null)
            {
                RainCharacter lp = c.LeafTossPartner;
                c.LeafTossPartner = null;
                c.LeafTossPhase = 0;
                c.LeafTossRounds = 0;
                if (lp.LeafTossPartner == c)
                {
                    lp.LeafTossPartner = null;
                    lp.LeafTossPhase = 0;
                    lp.LeafTossRounds = 0;
                    if (lp.State == RainCharacter.StateLeafToss)
                    {
                        lp.State = RainCharacter.StateWalk;
                        lp.Timer = 200 + _rand.Next(0, 240);
                        lp.FrameTick = 0;
                    }
                    lp.LeafTossCooldown = 600;
                }
            }
            c.LeafTossPhase = 0;
            c.LeafTossRounds = 0;
            if (c.InAutumnAction)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 200 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        private void ClearAllAutumnActivity()
        {
            _autumnFx.Clear();
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter c = _characters[i];
                ClearAutumnActivity(c);
                c.HeadLeafTimer = 0;
            }
        }

        private void AddAutumnFx(AutumnFx fx)
        {
            if (_autumnFx.Count >= MaxAutumnFx) _autumnFx.RemoveAt(0);
            _autumnFx.Add(fx);
        }

        private void UpdateAutumnFx()
        {
            for (int i = _autumnFx.Count - 1; i >= 0; i--)
            {
                AutumnFx fx = _autumnFx[i];
                fx.Age += 1f;
                if (fx.Age >= fx.MaxAge) { _autumnFx.RemoveAt(i); continue; }
                fx.X += fx.Vx;
                fx.Y += fx.Vy;
                if (fx.IsSteam)
                {
                    fx.X += (float)Math.Sin(fx.Age * 0.25f) * 0.35f;
                    fx.Vx *= 0.96f;
                    fx.Vy *= 0.992f;
                }
                else if (!fx.IsWindStreak)
                {
                    fx.Vx *= 0.95f;
                    fx.Vy += 0.02f;
                }
            }
        }

        private void DrawAutumnFx(Graphics g)
        {
            if (_autumnFx.Count == 0) return;
            for (int i = 0; i < _autumnFx.Count; i++)
            {
                AutumnFx fx = _autumnFx[i];
                if (fx.Age < 0f) continue;
                float t = fx.Age / fx.MaxAge;
                if (fx.IsSteam)
                {
                    float r = fx.Size + (fx.MaxRadius - fx.Size) * t;
                    float alpha = t < 0.2f ? (t / 0.2f) : (1f - t) / 0.8f;
                    int a = Math.Max(0, Math.Min(255, (int)(alpha * 118f)));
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
                    continue;
                }
                float pulse = (float)Math.Sin(t * Math.PI);
                if (fx.IsWindStreak)
                {
                    int a = Math.Max(0, Math.Min(255, (int)(pulse * 125f)));
                    if (a <= 2) continue;
                    using (Pen p = new Pen(Color.FromArgb(a, fx.Tint), 1.6f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, fx.X, fx.Y, fx.X - fx.Vx * 3.2f, fx.Y - fx.Vy * 2f);
                    }
                }
                else
                {
                    int a = Math.Max(0, Math.Min(255, (int)(pulse * 225f)));
                    if (a <= 2) continue;
                    float r = fx.Size * (0.65f + 0.5f * pulse);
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

        private void SpawnAutumnSteam(float x, float y)
        {
            AddAutumnFx(new AutumnFx
            {
                IsSteam = true,
                X = x,
                Y = y,
                Vx = (float)(_rand.NextDouble() - 0.5) * 0.16f,
                Vy = -0.58f - (float)_rand.NextDouble() * 0.28f,
                Age = 0f,
                MaxAge = 40f + _rand.Next(0, 18),
                Size = 2.2f,
                MaxRadius = 6.2f,
                Tint = Color.FromArgb(255, 250, 240)
            });
        }

        private void SpawnAutumnSparkle(float x, float y, float size = 4.6f)
        {
            AddAutumnFx(new AutumnFx
            {
                IsWindStreak = false,
                X = x,
                Y = y,
                Vx = (float)(_rand.NextDouble() - 0.5) * 1.1f,
                Vy = -0.65f - (float)_rand.NextDouble() * 0.75f,
                Age = 0f,
                MaxAge = 28f + _rand.Next(0, 16),
                Size = size,
                Tint = Color.FromArgb(255, 212, 95)
            });
        }

        private void SetHeadLeaf(RainCharacter c, int colorIdx)
        {
            c.HeadLeafTimer = 270 + _rand.Next(0, 160);
            c.HeadLeafColorIdx = Math.Max(0, Math.Min(LeafManager.Palette.Length - 1, colorIdx));
            c.HeadLeafAngle = (float)(_rand.NextDouble() * 44.0 - 22.0);
            c.HeadLeafOffsetX = (float)(_rand.NextDouble() * 8.0 - 4.0);
        }

        private void DropHeadLeaf(RainCharacter c, float vx)
        {
            if (c.HeadLeafTimer <= 0) return;
            int ci = c.HeadLeafColorIdx;
            c.HeadLeafTimer = 0;
            if (Leaves != null)
            {
                Leaves.SpawnLooseLeaf(c.X + c.HeadLeafOffsetX, c.Y - 134f, vx, -1.6f, ci, 9.5f);
            }
        }

        private void UpdateHeadLeaf(RainCharacter c)
        {
            if (c.HeadLeafTimer > 0)
            {
                c.HeadLeafTimer--;
                if (c.HeadLeafTimer <= 0)
                {
                    DropHeadLeaf(c, c.Facing * 1.2f + (float)(_rand.NextDouble() - 0.5) * 0.8f);
                }
                return;
            }
            if (FindAutumnLeaf == null || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) return;
            if (((int)_tick + c.Slot * 5) % 12 != 0) return;

            Particle p = FindAutumnLeaf(c.X, c.Y - 132f, 18f, 16f);
            if (p != null)
            {
                p.IsFadingOut = true;
                p.Alpha = 0f;
                SetHeadLeaf(c, LeafManager.ColorIndexOf(p.Color));
                SpawnAutumnSparkle(c.X, c.Y - 136f, 4f);
            }
        }

        // ------------------------------------------------------------------
        // #2 Rustling ground leaves under walking feet
        // ------------------------------------------------------------------

        private void RustleGroundLeaves(RainCharacter c)
        {
            if (Leaves == null) return;
            if (++c.FootRustleTick >= 8)
            {
                c.FootRustleTick = 0;
                Leaves.KickLeavesAt(c.X, c.Y, c.Window, c.Facing, 1f);
            }
        }

        // ------------------------------------------------------------------
        // #1 Jump into big leaf pile & #5 Inspect/rustle smaller leaf pile
        // ------------------------------------------------------------------

        private bool PileStanding(LeafPile p, RainCharacter c)
        {
            return p != null && Leaves != null && Leaves.Piles.Contains(p) && !p.Falling
                && p.Alpha > 0.5f && p.Window == c.Window && p.Count >= 4;
        }

        private RainCharacter OtherPileInspector(RainCharacter c, LeafPile p)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o != c && !o.Leaving && o.State == RainCharacter.StatePileInspect && o.TargetPile == p) return o;
            }
            return null;
        }

        private bool ReactToLeafPile(RainCharacter c, float minX, float maxX)
        {
            if (Leaves == null || Leaves.Piles.Count == 0 || c.Partner != null || c.MeetWith != null) return false;
            IList<LeafPile> piles = Leaves.Piles;
            if (c.LastPile != null && (!piles.Contains(c.LastPile) || Math.Abs(c.LastPile.X - c.X) > 220f)) c.LastPile = null;

            for (int i = 0; i < piles.Count; i++)
            {
                LeafPile p = piles[i];
                if (p == c.LastPile || !PileStanding(p, c)) continue;
                float ahead = (p.X - c.X) * c.Facing;
                if (ahead < 34f || ahead > 145f) continue;

                c.LastPile = p;
                RainCharacter other = OtherPileInspector(c, p);

                // #1 Big pile: playful leap right into the pile!
                if (p.Count >= 18 && other == null && _rand.Next(0, 100) < 68)
                {
                    float takeoffX = Math.Max(minX, Math.Min(maxX, p.X - c.Facing * (p.Radius + 22f)));
                    c.TargetPile = p;
                    c.State = RainCharacter.StateLeafJump;
                    c.LeafJumpPhase = 0;
                    c.LeafJumpTick = 0;
                    c.JumpStartX = takeoffX;
                    c.JumpTargetX = Math.Max(minX, Math.Min(maxX, p.X));
                    c.Timer = 180;
                    return true;
                }

                // #6 Solo leaf toss from medium/big pile (when not jumping into it)
                if (p.Count >= 8 && other == null && c.LeafTossCooldown <= 0 && _rand.Next(0, 100) < 35)
                {
                    c.TargetPile = p;
                    c.LeafTossPartner = null;
                    c.State = RainCharacter.StateLeafToss;
                    c.LeafTossPhase = 0;
                    c.LeafTossRounds = 1;
                    c.AutumnSpotX = Math.Max(minX, Math.Min(maxX, p.X - c.Facing * (p.Radius + 16f)));
                    c.Timer = 140;
                    c.LeafTossCooldown = 700 + _rand.Next(0, 500);
                    return true;
                }

                // #5 Inspect / crouch & rustle pile
                if (_rand.Next(0, 100) >= 75) return false;
                int side;
                if (other != null)
                {
                    int count = 0;
                    for (int k = 0; k < _characters.Count; k++)
                        if (_characters[k].State == RainCharacter.StatePileInspect && _characters[k].TargetPile == p) count++;
                    if (count >= 2) return false;
                    float otherSide = other.AutumnHeading ? other.AutumnSpotX - p.X : other.X - p.X;
                    side = otherSide >= 0f ? -1 : 1;
                }
                else
                {
                    side = -c.Facing;
                }

                c.TargetPile = p;
                c.State = RainCharacter.StatePileInspect;
                c.AutumnHeading = true;
                c.AutumnSpotX = Math.Max(minX, Math.Min(maxX, p.X + side * (p.Radius + 24f)));
                c.Timer = 500;
                return true;
            }
            return false;
        }

        private void UpdateLeafJump(RainCharacter c, float minX, float maxX)
        {
            LeafPile p = c.TargetPile;
            if (c.LeafJumpPhase == 0)
            {
                if (!PileStanding(p, c) || c.Timer <= 0)
                {
                    ClearAutumnActivity(c);
                    return;
                }
                float d = c.JumpStartX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 1.0f)
                {
                    MoveCharacterBy(c, d);
                    c.Facing = p.X >= c.X ? 1 : -1;
                    c.LeafJumpPhase = 1;
                    c.LeafJumpTick = 0;
                    c.JumpStartX = c.X;
                    c.JumpTargetX = Math.Max(minX, Math.Min(maxX, p.X));
                    c.Timer = 40;
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed * 1.15f);
                AnimateWalk(c);
                return;
            }

            if (c.LeafJumpPhase == 1)
            {
                c.LeafJumpTick++;
                float t = Math.Max(0f, Math.Min(1f, c.LeafJumpTick / 28f));
                float nx = c.JumpStartX + (c.JumpTargetX - c.JumpStartX) * t;
                MoveCharacterBy(c, nx - c.X);
                if (c.LeafJumpTick >= 28)
                {
                    if (Leaves != null && p != null && Leaves.Piles.Contains(p))
                    {
                        Leaves.Burst(p);
                    }
                    for (int k = 0; k < 6; k++)
                    {
                        SpawnAutumnSparkle(c.X + (float)(_rand.NextDouble() - 0.5) * 32f,
                            c.Y - 24f - (float)_rand.NextDouble() * 34f, 5.2f);
                    }
                    c.TargetPile = null;
                    c.LeafJumpPhase = 2;
                    c.Timer = 56;
                }
                return;
            }

            if (c.Timer <= 0)
            {
                ClearAutumnActivity(c);
            }
        }

        private void EndPileInspect(RainCharacter c, bool turn)
        {
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 260);
            c.FrameTick = 0;
            c.TargetPile = null;
            c.AutumnHeading = false;
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdatePileInspect(RainCharacter c)
        {
            LeafPile p = c.TargetPile;
            if (!PileStanding(p, c))
            {
                EndPileInspect(c, false);
                return;
            }
            if (c.AutumnHeading)
            {
                float d = c.AutumnSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.AutumnHeading = false;
                    c.Facing = p.X >= c.X ? 1 : -1;
                    c.Timer = 240 + _rand.Next(0, 150);
                    RainCharacter o = OtherPileInspector(c, p);
                    if (o != null && !o.AutumnHeading)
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
                if (c.Timer <= 0) EndPileInspect(c, false);
                return;
            }

            c.Facing = p.X >= c.X ? 1 : -1;
            if (c.Timer % 75 == 25)
            {
                Leaves.RustlePile(p, 2);
                SpawnAutumnSparkle(p.X + (float)(_rand.NextDouble() - 0.5) * 18f, p.Y - p.Height - 10f, 4.4f);
            }
            if (c.Timer <= 0) EndPileInspect(c, _rand.Next(0, 10) < 4);
        }

        // ------------------------------------------------------------------
        // #3 Reacting to active leaf blower wind cone
        // ------------------------------------------------------------------

        private bool CheckBlowerReaction(RainCharacter c, float minX, float maxX)
        {
            if (Leaves == null || c.Window != IntPtr.Zero || c.BlowerCooldown > 0) return false;
            if (c.State == RainCharacter.StateBlowerReact || c.State == RainCharacter.StateWave ||
                c.State == RainCharacter.StateMeet || c.State == RainCharacter.StateHeld ||
                c.State == RainCharacter.StateFalling || (c.State == RainCharacter.StateLeafJump && c.LeafJumpPhase == 1))
            {
                return false;
            }
            float nx, ny;
            int bFacing;
            if (!Leaves.TryGetBlowerCone(out nx, out ny, out bFacing)) return false;
            float str = LeafManager.BlowerStrengthAt(nx, ny, bFacing, c.X, c.Y - 68f);
            if (str <= 0.14f) return false;

            Unpair(c);
            ClearAutumnActivity(c);
            DropHeadLeaf(c, bFacing * 3.8f);
            c.State = RainCharacter.StateBlowerReact;
            c.BlowerWindDir = bFacing;
            c.Facing = -bFacing; // face toward the wind blowing on them
            c.Timer = 26;
            c.BlowerCooldown = 8;
            return true;
        }

        private void UpdateBlowerReact(RainCharacter c, float minX, float maxX)
        {
            float nx, ny;
            int bFacing;
            float str = 0f;
            if (Leaves != null && Leaves.TryGetBlowerCone(out nx, out ny, out bFacing))
            {
                str = LeafManager.BlowerStrengthAt(nx, ny, bFacing, c.X, c.Y - 68f);
                if (str > 0.12f)
                {
                    c.BlowerWindDir = bFacing;
                    c.Facing = -bFacing;
                    c.Timer = 18;
                    float push = bFacing * str * 1.45f;
                    float nPos = Math.Max(minX, Math.Min(maxX, c.X + push));
                    MoveCharacterBy(c, nPos - c.X);
                    DropHeadLeaf(c, bFacing * 3.8f);

                    if (((int)_tick + c.Slot) % 4 == 0)
                    {
                        Leaves.KickLeavesAt(c.X, c.Y, c.Window, -bFacing, 1.5f);
                        AddAutumnFx(new AutumnFx
                        {
                            IsWindStreak = true,
                            X = c.X - bFacing * 18f,
                            Y = c.Y - 35f - (float)_rand.NextDouble() * 82f,
                            Vx = bFacing * (6.0f + str * 4.0f),
                            Vy = (float)(_rand.NextDouble() - 0.5) * 0.8f,
                            Age = 0f,
                            MaxAge = 16f,
                            Size = 1f,
                            Tint = Color.FromArgb(235, 245, 255)
                        });
                    }
                    return;
                }
            }

            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 200 + _rand.Next(0, 220);
                c.FrameTick = 0;
                c.BlowerCooldown = 40;
            }
        }

        // ------------------------------------------------------------------
        // #4 Catching falling autumn leaves (+ perched head leaf)
        // ------------------------------------------------------------------

        private bool TryStartLeafCatch(RainCharacter c)
        {
            if (FindAutumnLeaf == null || c.LeafCatchCooldown > 0 || c.Partner != null || c.MeetWith != null) return false;
            if (((int)_tick + c.Slot * 7) % 28 != 0) return false;
            if (_rand.Next(0, 100) >= 28) return false;

            Particle leaf = FindAutumnLeaf(c.X + c.Facing * 20f, c.Y - 145f, 80f, 80f);
            if (leaf == null) return false;

            c.CatchLeaf = leaf;
            c.LeafCatchSmileTimer = 0;
            c.State = RainCharacter.StateLeafCatch;
            c.Timer = 180 + _rand.Next(0, 70);
            c.LeafCatchCooldown = 480 + _rand.Next(0, 420);
            c.Facing = leaf.X >= c.X ? 1 : -1;
            return true;
        }

        private void CompleteLeafCatch(RainCharacter c, Particle leaf)
        {
            float sx = c.X + c.Facing * 14f;
            float sy = c.Y - 96f;
            int ci = 1;
            if (leaf != null)
            {
                sx = leaf.X;
                sy = leaf.Y;
                ci = LeafManager.ColorIndexOf(leaf.Color);
                leaf.IsFadingOut = true;
                leaf.Alpha = 0f;
            }
            for (int k = 0; k < 5; k++)
            {
                SpawnAutumnSparkle(sx + (float)(_rand.NextDouble() - 0.5) * 14f, sy + (float)(_rand.NextDouble() - 0.5) * 12f, 5f);
            }
            if (c.HeadLeafTimer <= 0 && _rand.Next(0, 2) == 0)
            {
                SetHeadLeaf(c, ci);
            }
            c.CatchLeaf = null;
            c.LeafCatchSmileTimer = 48;
            c.Timer = 48;
        }

        private void UpdateLeafCatch(RainCharacter c)
        {
            if (c.LeafCatchSmileTimer > 0)
            {
                c.LeafCatchSmileTimer--;
                if (c.LeafCatchSmileTimer <= 0 || c.Timer <= 0)
                {
                    c.CatchLeaf = null;
                    c.State = RainCharacter.StateWalk;
                    c.Timer = 220 + _rand.Next(0, 260);
                    c.FrameTick = 0;
                }
                return;
            }

            float catchX = c.X + c.Facing * 14f;
            float catchY = c.Y - 96f;
            Particle p = c.CatchLeaf;
            if (p == null || p.IsFadingOut || p.Effect != EffectType.AutumnLeaves || p.State != ParticleState.Falling || p.Y > c.Y - 40f)
            {
                p = FindAutumnLeaf != null ? FindAutumnLeaf(catchX, catchY - 24f, 44f, 52f) : null;
                c.CatchLeaf = p;
            }
            if (p != null)
            {
                if (Math.Abs(p.X - c.X) > 6f) c.Facing = p.X >= c.X ? 1 : -1;
                catchX = c.X + c.Facing * 14f;
                p.X += (catchX - p.X) * 0.09f;
                p.Y += 0.35f;
                float dx = p.X - catchX, dy = p.Y - catchY;
                if (dx * dx + dy * dy <= 24f * 24f)
                {
                    CompleteLeafCatch(c, p);
                    return;
                }
            }

            if (c.Timer <= 0)
            {
                c.CatchLeaf = null;
                c.State = RainCharacter.StateWalk;
                c.Timer = 220 + _rand.Next(0, 260);
                c.FrameTick = 0;
            }
        }

        // ------------------------------------------------------------------
        // #6 Solo & Paired Leaf Toss (hujan daun)
        // ------------------------------------------------------------------

        private bool TryStartLeafTossPair(RainCharacter c, float minX, float maxX)
        {
            if (Leaves == null || c.LeafTossCooldown > 0 || c.Partner != null || c.MeetWith != null || c.LeafTossPartner != null) return false;
            if (((int)_tick + c.Slot * 11) % 35 != 0) return false;

            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o == c || o.Leaving || o.Window != c.Window || o.Partner != null || o.MeetWith != null ||
                    o.LeafTossPartner != null || o.State != RainCharacter.StateWalk || o.LeafTossCooldown > 0)
                {
                    continue;
                }
                float dx = Math.Abs(o.X - c.X);
                if (dx < 90f || dx > 260f) continue;
                if (_rand.Next(0, 100) >= 34) { c.LeafTossCooldown = 120; return false; }

                int rounds = 2 + _rand.Next(0, 2);
                c.LeafTossPartner = o; o.LeafTossPartner = c;
                c.LeafTossRounds = rounds; o.LeafTossRounds = rounds;
                c.TargetPile = null; o.TargetPile = null;
                c.State = RainCharacter.StateLeafToss;
                o.State = RainCharacter.StateLeafToss;
                c.Facing = o.X >= c.X ? 1 : -1;
                o.Facing = c.X >= o.X ? 1 : -1;

                float mid = (c.X + o.X) * 0.5f;
                float halfGap = 75f;
                c.AutumnSpotX = Math.Max(minX, Math.Min(maxX, mid + (c.X <= o.X ? -halfGap : halfGap)));
                o.AutumnSpotX = Math.Max(minX, Math.Min(maxX, mid + (o.X <= c.X ? -halfGap : halfGap)));
                c.LeafTossPhase = 0;
                o.LeafTossPhase = 0;
                c.Timer = 140;
                o.Timer = 140;
                c.AutumnHeading = true;   // throws first once positioned
                o.AutumnHeading = false;  // waits first
                return true;
            }
            return false;
        }

        private void EndLeafToss(RainCharacter c)
        {
            RainCharacter o = c.LeafTossPartner;
            ClearAutumnActivity(c);
            c.LeafTossCooldown = o != null ? (1200 + _rand.Next(0, 600)) : (700 + _rand.Next(0, 500));
            if (o != null)
            {
                ClearAutumnActivity(o);
                o.LeafTossCooldown = 1200 + _rand.Next(0, 600);
            }
        }

        private void UpdateLeafToss(RainCharacter c, float minX, float maxX)
        {
            RainCharacter o = c.LeafTossPartner;
            if (o != null && (o.Leaving || o.LeafTossPartner != c || o.Window != c.Window || o.State != RainCharacter.StateLeafToss))
            {
                EndLeafToss(c);
                return;
            }

            switch (c.LeafTossPhase)
            {
                case 0: // Walk into position
                {
                    float spot = Math.Max(minX, Math.Min(maxX, c.AutumnSpotX));
                    float d = spot - c.X;
                    if (Math.Abs(d) > WalkSpeed + 0.5f && c.Timer > 0)
                    {
                        c.Facing = d > 0 ? 1 : -1;
                        MoveCharacterBy(c, c.Facing * WalkSpeed * 1.15f);
                        AnimateWalk(c);
                        return;
                    }
                    MoveCharacterBy(c, Math.Max(-WalkSpeed, Math.Min(WalkSpeed, d)));
                    if (o != null)
                    {
                        c.Facing = o.X >= c.X ? 1 : -1;
                        if (Math.Abs(o.AutumnSpotX - o.X) <= 6f || c.Timer <= 0)
                        {
                            if (c.AutumnHeading) { c.LeafTossPhase = 1; c.Timer = 28; }
                            else { c.LeafTossPhase = 4; c.Timer = 160; }
                        }
                    }
                    else
                    {
                        if (c.TargetPile != null) c.Facing = c.TargetPile.X >= c.X ? 1 : -1;
                        c.LeafTossPhase = 1;
                        c.Timer = 28;
                    }
                    return;
                }
                case 1: // Scoop up autumn leaves
                    if (o != null) c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0)
                    {
                        c.LeafTossPhase = 2;
                        c.Timer = o != null ? 24 : 26;
                        if (Leaves != null)
                        {
                            float vxBias = o != null ? c.Facing * 3.2f : 0f;
                            Leaves.SpawnLeafTossShower(c.X + c.Facing * 10f, c.Y - 92f, vxBias, 12, o == null ? c.TargetPile : null);
                        }
                        for (int k = 0; k < 5; k++)
                        {
                            SpawnAutumnSparkle(c.X + c.Facing * 8f + (float)(_rand.NextDouble() - 0.5) * 28f,
                                c.Y - 98f - (float)_rand.NextDouble() * 28f, 4.8f);
                        }
                        if (o != null)
                        {
                            o.LeafTossPhase = 3;
                            o.Timer = 38;
                            if (o.HeadLeafTimer <= 0 && _rand.Next(0, 100) < 45)
                            {
                                SetHeadLeaf(o, _rand.Next(0, LeafManager.Palette.Length));
                            }
                        }
                    }
                    return;
                case 2: // Tossing high into the air
                    if (c.Timer <= 0)
                    {
                        if (o == null)
                        {
                            c.LeafTossPhase = 3;
                            c.Timer = 54;
                            if (c.HeadLeafTimer <= 0 && _rand.Next(0, 2) == 0)
                            {
                                SetHeadLeaf(c, _rand.Next(0, LeafManager.Palette.Length));
                            }
                        }
                        else
                        {
                            c.LeafTossPhase = 4;
                            c.Timer = 160;
                        }
                    }
                    return;
                case 3: // Enjoy the falling leaf shower!
                    if (o != null) c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0)
                    {
                        if (o == null)
                        {
                            EndLeafToss(c);
                            return;
                        }
                        c.LeafTossRounds--;
                        o.LeafTossRounds = c.LeafTossRounds;
                        if (c.LeafTossRounds <= 0)
                        {
                            EndLeafToss(c);
                            return;
                        }
                        c.LeafTossPhase = 1; // Now partner scoops & tosses back!
                        c.Timer = 28;
                        o.LeafTossPhase = 4;
                        o.Timer = 160;
                    }
                    return;
                case 4: // Waiting for partner's toss
                    if (o != null) c.Facing = o.X >= c.X ? 1 : -1;
                    if (c.Timer <= 0) EndLeafToss(c);
                    return;
            }
        }

        // ------------------------------------------------------------------
        // #8 Sweeping floor leaves into a pile with a mini broom
        // ------------------------------------------------------------------

        private bool TryStartLeafSweep(RainCharacter c)
        {
            if (Leaves == null || c.Window != IntPtr.Zero || c.SweepCooldown > 0 ||
                c.Partner != null || c.MeetWith != null || c.LeafTossPartner != null)
            {
                return false;
            }
            if (((int)_tick + c.Slot * 9) % 38 != 0) return false;
            if (_rand.Next(0, 100) >= 32) return false;

            int dir;
            if (!Leaves.TryFindLeafyArea(c.X, 175f, out dir)) return false;

            c.State = RainCharacter.StateLeafSweep;
            c.Facing = dir;
            c.SweepTick = 0;
            c.SweepLeavesGathered = 0;
            c.Timer = 150 + _rand.Next(0, 70);
            c.SweepCooldown = 900 + _rand.Next(0, 500);
            return true;
        }

        private void UpdateLeafSweep(RainCharacter c, float minX, float maxX)
        {
            if (c.SweepTick < 0)
            {
                if (c.Timer <= 0)
                {
                    c.State = RainCharacter.StateWalk;
                    c.Timer = 220 + _rand.Next(0, 240);
                    c.FrameTick = 0;
                    c.SweepTick = 0;
                }
                return;
            }

            float nextX = c.X + c.Facing * WalkSpeed * 0.72f;
            bool hitEdge = nextX < minX + 18f || nextX > maxX - 18f;
            if (!hitEdge)
            {
                MoveCharacterBy(c, nextX - c.X);
                AnimateWalk(c);
            }

            c.SweepTick++;
            if (Leaves != null && c.SweepTick % 6 == 0)
            {
                int gathered = Leaves.SweepStep(c.X + c.Facing * 24f, c.Facing, minX, maxX);
                c.SweepLeavesGathered += gathered;
                if (gathered > 0)
                {
                    SpawnAutumnSparkle(c.X + c.Facing * 24f, c.Y - 10f, 3.8f);
                }
            }

            if (c.Timer <= 0 || hitEdge || c.SweepLeavesGathered >= 16)
            {
                c.SweepTick = -1;
                c.Timer = 34;
            }
        }

        // ------------------------------------------------------------------
        // #7 Cozy breaks: eating warm yaki-imo & sipping hot autumn tea
        // ------------------------------------------------------------------

        private bool TryStartAutumnCozyBreak(RainCharacter c)
        {
            if (c.AutumnCozyCooldown > 0 || c.Partner != null || c.MeetWith != null || c.LeafTossPartner != null) return false;
            if (((int)_tick + c.Slot * 13) % 45 != 0) return false;
            if (_rand.Next(0, 100) >= 24) return false;

            c.AutumnCozyCooldown = 900 + _rand.Next(0, 600);
            if (_rand.Next(0, 2) == 0)
            {
                c.State = RainCharacter.StateYakiImo;
                c.Timer = 240 + _rand.Next(0, 90);
            }
            else
            {
                c.State = RainCharacter.StateHotTea;
                c.Timer = 240 + _rand.Next(0, 90);
            }
            return true;
        }

        private void UpdateYakiImo(RainCharacter c)
        {
            if (c.Timer % 18 == 6)
            {
                SpawnAutumnSteam(c.X + c.Facing * 3f + (float)(_rand.NextDouble() - 0.5) * 4f, c.Y - 94f);
            }
            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        private void UpdateHotTea(RainCharacter c)
        {
            if (c.Timer % 16 == 4)
            {
                SpawnAutumnSteam(c.X + c.Facing * 2f + (float)(_rand.NextDouble() - 0.5) * 3f, c.Y - 92f);
            }
            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        // ------------------------------------------------------------------
        // Autumn indicators (head leaf, blower ! badge, inspect/toss heart, fallback props)
        // ------------------------------------------------------------------

        private void DrawCharacterAutumnIndicators(Graphics g, RainCharacter c, CharacterFrame f, int x, int y, float hop)
        {
            if (c.HeadLeafTimer > 0)
            {
                float hx, hy;
                float lx, ly;
                if (CharacterLooks.TryGetHeadAnchor(c, f, out hx, out hy))
                {
                    lx = x + hx + c.HeadLeafOffsetX;
                    ly = y + hy - 2f;
                }
                else
                {
                    lx = c.X + c.HeadLeafOffsetX;
                    ly = c.Y - f.OffsetY + hop + 14f;
                }
                float fade = c.HeadLeafTimer < 20 ? (c.HeadLeafTimer / 20f) : 1f;
                LeafManager.DrawSingleLeaf(g, lx, ly, c.HeadLeafAngle, 10f, c.HeadLeafColorIdx, fade * c.Alpha);
            }

            if (c.State == RainCharacter.StateBlowerReact)
            {
                float bx = c.X + c.Facing * 16f;
                float by = c.Y - f.OffsetY + hop + 24f;
                int a = Math.Max(0, Math.Min(255, (int)(240f * c.Alpha)));
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(a, 255, 192, 60)))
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
            else if (c.State == RainCharacter.StatePileInspect && !c.AutumnHeading && c.Kind == "girl" && c.TargetPile != null)
            {
                RainCharacter other = OtherPileInspector(c, c.TargetPile);
                if (other != null && other.Kind == "boy" && !other.AutumnHeading)
                {
                    float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                    DrawHeart(g, c.TargetPile.X, c.Y - f.OffsetY + 26f + bob, 6f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StateLeafToss && c.LeafTossPhase == 3 && c.LeafTossPartner != null)
            {
                RainCharacter o = c.LeafTossPartner;
                if (o.LeafTossPhase != 3 || (c.Kind == "girl" && o.Kind == "boy") || (c.Kind == o.Kind && c.Slot <= o.Slot))
                {
                    float bob = (float)Math.Sin(_tick * 0.08f) * 3f;
                    DrawHeart(g, (c.X + o.X) * 0.5f, c.Y - f.OffsetY + 28f + bob, 6f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StateLeafSweep && c.SweepTick >= 0 && !c.Sprites.HasLeafSweep)
            {
                int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
                float sway = (float)Math.Sin(c.SweepTick * 0.25f) * 5f;
                float hx = c.X + c.Facing * 10f, hy = c.Y - 62f;
                float bx = c.X + c.Facing * (22f + sway), by = c.Y - 6f;
                using (Pen handle = new Pen(Color.FromArgb(a, 148, 96, 48), 2.4f))
                using (SolidBrush straw = new SolidBrush(Color.FromArgb(a, 224, 182, 86)))
                using (Pen outline = new Pen(Color.FromArgb(a, 120, 82, 32), 1.1f))
                {
                    handle.StartCap = LineCap.Round; handle.EndCap = LineCap.Round;
                    g.DrawLine(handle, hx, hy, bx, by);
                    PointF[] head = {
                        new PointF(bx - 3f, by - 5f),
                        new PointF(bx + 3f, by - 5f),
                        new PointF(bx + c.Facing * 7f + 5f, by + 5f),
                        new PointF(bx + c.Facing * 7f - 5f, by + 5f)
                    };
                    g.FillPolygon(straw, head);
                    g.DrawPolygon(outline, head);
                }
            }
            else if (c.State == RainCharacter.StateYakiImo && !c.Sprites.HasYakiImo)
            {
                int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
                float mx = c.X + c.Facing * 2f, my = c.Y - 82f;
                using (SolidBrush paper = new SolidBrush(Color.FromArgb(a, 198, 152, 98)))
                using (SolidBrush gold = new SolidBrush(Color.FromArgb(a, 244, 204, 72)))
                using (Pen skin = new Pen(Color.FromArgb(a, 118, 44, 62), 1.6f))
                {
                    g.FillEllipse(gold, mx - 6f, my - 5f, 12f, 8f);
                    g.DrawEllipse(skin, mx - 6f, my - 5f, 12f, 8f);
                    g.FillRectangle(paper, mx - 5f, my + 1f, 10f, 6f);
                }
            }
            else if (c.State == RainCharacter.StateHotTea && !c.Sprites.HasHotTea)
            {
                int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
                float mx = c.X + c.Facing * 2f, my = c.Y - 82f;
                using (SolidBrush cup = new SolidBrush(Color.FromArgb(a, 108, 148, 102)))
                using (Pen rim = new Pen(Color.FromArgb(a, 62, 86, 56), 1.3f))
                {
                    g.FillRectangle(cup, mx - 5f, my - 5f, 10f, 11f);
                    g.DrawRectangle(rim, mx - 5f, my - 5f, 10f, 11f);
                }
            }
        }
    }
}
