using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BoWeather.Particles
{
    public partial class RainManager
    {
        private class SakuraFx
        {
            public bool IsBreeze;
            public bool IsFlash;
            public bool IsSteam;
            public float X, Y, Vx, Vy;
            public float Age, MaxAge;
            public float Size, MaxRadius;
            public Color Tint;
        }

        private readonly List<SakuraFx> _sakuraFx = new List<SakuraFx>();
        private const int MaxSakuraFx = 72;

        // ------------------------------------------------------------------
        // Lifecycle & atmospheric particles (pink sparkles, breeze arcs, camera flash)
        // ------------------------------------------------------------------

        private void ClearSakuraActivity(RainCharacter c)
        {
            if (c == null) return;
            c.TargetSakuraTree = null;
            c.LastSakuraTree = null;
            c.TargetHanamiMat = null;
            c.LastHanamiMat = null;
            c.SakuraHeading = false;
            c.CatchPetal = null;
            c.PetalCatchSmileTimer = 0;
            c.PhotoPhase = 0;
            c.PhotoTick = 0;
            if (c.PetalTossPartner != null)
            {
                RainCharacter pp = c.PetalTossPartner;
                c.PetalTossPartner = null;
                c.PetalTossPhase = 0;
                c.PetalTossRounds = 0;
                if (pp.PetalTossPartner == c)
                {
                    pp.PetalTossPartner = null;
                    pp.PetalTossPhase = 0;
                    pp.PetalTossRounds = 0;
                    pp.PetalTossCooldown = 540;
                    if (pp.State == RainCharacter.StatePetalToss)
                    {
                        pp.State = RainCharacter.StateWalk;
                        pp.Timer = 200 + _rand.Next(0, 240);
                        pp.FrameTick = 0;
                    }
                }
            }
            c.PetalTossPhase = 0;
            c.PetalTossRounds = 0;
            c.SensuTick = 0;
            if (c.InSakuraAction)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 200 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        private void ClearAllSakuraActivity()
        {
            _sakuraFx.Clear();
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter c = _characters[i];
                ClearSakuraActivity(c);
                c.HeadPetalTimer = 0;
            }
        }

        private void AddSakuraFx(SakuraFx fx)
        {
            if (_sakuraFx.Count >= MaxSakuraFx) _sakuraFx.RemoveAt(0);
            _sakuraFx.Add(fx);
        }

        private void UpdateSakuraFx()
        {
            for (int i = _sakuraFx.Count - 1; i >= 0; i--)
            {
                SakuraFx fx = _sakuraFx[i];
                fx.Age += 1f;
                if (fx.Age >= fx.MaxAge) { _sakuraFx.RemoveAt(i); continue; }
                fx.X += fx.Vx;
                fx.Y += fx.Vy;
                if (fx.IsSteam)
                {
                    fx.X += (float)Math.Sin(fx.Age * 0.25f) * 0.32f;
                    fx.Vx *= 0.96f;
                    fx.Vy *= 0.992f;
                }
                else if (!fx.IsBreeze && !fx.IsFlash)
                {
                    fx.Vx *= 0.95f;
                    fx.Vy += 0.018f;
                }
            }
        }

        private void DrawSakuraFx(Graphics g)
        {
            if (_sakuraFx.Count == 0) return;
            for (int i = 0; i < _sakuraFx.Count; i++)
            {
                SakuraFx fx = _sakuraFx[i];
                float t = fx.Age / fx.MaxAge;
                if (fx.IsFlash)
                {
                    float r = fx.Size + (fx.MaxRadius - fx.Size) * t;
                    int a = Math.Max(0, Math.Min(255, (int)((1f - t) * 210f)));
                    if (a <= 2) continue;
                    using (SolidBrush core = new SolidBrush(Color.FromArgb(a, 255, 252, 246)))
                    using (Pen ring = new Pen(Color.FromArgb(a, 255, 215, 232), 2.0f))
                    {
                        g.FillEllipse(core, fx.X - r * 0.45f, fx.Y - r * 0.45f, r * 0.9f, r * 0.9f);
                        g.DrawEllipse(ring, fx.X - r, fx.Y - r, r * 2f, r * 2f);
                    }
                    continue;
                }
                float pulse = (float)Math.Sin(t * Math.PI);
                if (fx.IsSteam)
                {
                    float r = fx.Size + (fx.MaxRadius - fx.Size) * t;
                    float fade = t < 0.2f ? (t / 0.2f) : (1f - t) / 0.8f;
                    int a = Math.Max(0, Math.Min(255, (int)(fade * 145f)));
                    if (a <= 2) continue;
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(a, fx.Tint)))
                    {
                        g.FillEllipse(sb, fx.X - r, fx.Y - r * 0.72f, r * 2f, r * 1.44f);
                    }
                }
                else if (fx.IsBreeze)
                {
                    int a = Math.Max(0, Math.Min(255, (int)(pulse * 135f)));
                    if (a <= 2) continue;
                    float r = 9f + t * 5f;
                    using (Pen p = new Pen(Color.FromArgb(a, fx.Tint), 1.5f))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.DrawArc(p, fx.X - r, fx.Y - r * 0.72f, r * 2f, r * 1.44f, fx.Vx >= 0f ? -34f : 146f, 68f);
                    }
                }
                else
                {
                    int a = Math.Max(0, Math.Min(255, (int)(pulse * 225f)));
                    if (a <= 2) continue;
                    float r = fx.Size * (0.65f + 0.5f * pulse);
                    using (Pen p = new Pen(Color.FromArgb(a, fx.Tint), 1.5f))
                    {
                        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                        g.DrawLine(p, fx.X - r, fx.Y, fx.X + r, fx.Y);
                        g.DrawLine(p, fx.X, fx.Y - r, fx.X, fx.Y + r);
                        float dr = r * 0.58f;
                        g.DrawLine(p, fx.X - dr, fx.Y - dr, fx.X + dr, fx.Y + dr);
                        g.DrawLine(p, fx.X - dr, fx.Y + dr, fx.X + dr, fx.Y - dr);
                    }
                }
            }
        }

        private void SpawnSakuraSparkle(float x, float y, float size = 4.6f)
        {
            AddSakuraFx(new SakuraFx
            {
                X = x,
                Y = y,
                Vx = (float)(_rand.NextDouble() - 0.5) * 1.1f,
                Vy = -0.60f - (float)_rand.NextDouble() * 0.70f,
                Age = 0f,
                MaxAge = 28f + _rand.Next(0, 16),
                Size = size,
                Tint = Color.FromArgb(255, 198, 222)
            });
        }

        private void SpawnSakuraSteam(float x, float y)
        {
            AddSakuraFx(new SakuraFx
            {
                IsSteam = true,
                X = x,
                Y = y,
                Vx = (float)(_rand.NextDouble() - 0.5) * 0.16f,
                Vy = -(0.38f + (float)_rand.NextDouble() * 0.18f),
                Age = 0f,
                MaxAge = 38f + _rand.Next(0, 15),
                Size = 2.0f,
                MaxRadius = 6.2f,
                Tint = Color.FromArgb(248, 244, 240)
            });
        }

        // ------------------------------------------------------------------
        // Head-perched petal & gentle footstep petal flutter
        // ------------------------------------------------------------------

        private void SetHeadPetal(RainCharacter c, int colorIdx)
        {
            c.HeadPetalTimer = 270 + _rand.Next(0, 160);
            c.HeadPetalColorIdx = Math.Max(0, Math.Min(SakuraManager.Palette.Length - 1, colorIdx));
            c.HeadPetalAngle = (float)(_rand.NextDouble() * 44.0 - 22.0);
            c.HeadPetalOffsetX = (float)(_rand.NextDouble() * 8.0 - 4.0);
        }

        private void DropHeadPetal(RainCharacter c, float vx)
        {
            if (c.HeadPetalTimer <= 0) return;
            int ci = c.HeadPetalColorIdx;
            c.HeadPetalTimer = 0;
            if (Sakura != null)
            {
                Sakura.SpawnSwirlPetal(c.X + c.HeadPetalOffsetX, c.Y - 134f, vx, -1.4f, ci, 7.5f);
            }
        }

        private void UpdateHeadPetal(RainCharacter c)
        {
            if (c.HeadPetalTimer > 0)
            {
                if (c.HeadPetalTimer == 1)
                {
                    DropHeadPetal(c, c.Facing * 1.1f + (float)(_rand.NextDouble() - 0.5) * 0.8f);
                }
                else
                {
                    c.HeadPetalTimer--;
                }
                return;
            }
            if (FindSakuraPetal == null || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) return;
            if (((int)_tick + c.Slot * 5) % 12 != 0) return;

            Particle p = FindSakuraPetal(c.X, c.Y - 132f, 18f, 16f);
            if (p != null)
            {
                p.IsFadingOut = true;
                p.Alpha = 0f;
                SetHeadPetal(c, SakuraManager.ColorIndexOf(p.Color));
                SpawnSakuraSparkle(c.X, c.Y - 136f, 4f);
            }
        }

        private void FlutterGroundPetals(RainCharacter c)
        {
            if (Sakura == null) return;
            if (++c.PetalStepTick >= 8)
            {
                c.PetalStepTick = 0;
                Sakura.KickPetalsAt(c.X, c.Y, c.Window, c.Facing, 1f);
            }
        }

        // ------------------------------------------------------------------
        // #1 Sitting together on Hanami Mat
        // ------------------------------------------------------------------

        private bool MatStanding(HanamiMat m, RainCharacter c)
        {
            return m != null && Sakura != null && Sakura.Mats.Contains(m) && m.Alpha > 0.5f && c.Window == IntPtr.Zero;
        }

        private RainCharacter OtherMatSitter(RainCharacter c, HanamiMat m)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o != c && !o.Leaving && o.State == RainCharacter.StateHanamiSit && o.TargetHanamiMat == m) return o;
            }
            return null;
        }

        private bool ReactToHanamiMat(RainCharacter c, float minX, float maxX)
        {
            if (Sakura == null || Sakura.Mats.Count == 0 || c.Window != IntPtr.Zero || c.Partner != null || c.MeetWith != null) return false;
            IList<HanamiMat> mats = Sakura.Mats;
            if (c.LastHanamiMat != null && (!mats.Contains(c.LastHanamiMat) || Math.Abs(c.LastHanamiMat.X - c.X) > 240f)) c.LastHanamiMat = null;

            for (int i = 0; i < mats.Count; i++)
            {
                HanamiMat m = mats[i];
                if (m == c.LastHanamiMat || !MatStanding(m, c)) continue;
                float ahead = (m.X - c.X) * c.Facing;
                if (ahead < 28f || ahead > 135f) continue;

                c.LastHanamiMat = m;
                if (_rand.Next(0, 100) >= 72) return false;

                RainCharacter other = OtherMatSitter(c, m);
                int side;
                if (other != null)
                {
                    int count = 0;
                    for (int k = 0; k < _characters.Count; k++)
                        if (_characters[k].State == RainCharacter.StateHanamiSit && _characters[k].TargetHanamiMat == m) count++;
                    if (count >= 2) return false;
                    float otherSide = other.SakuraHeading ? other.SakuraSpotX - m.X : other.X - m.X;
                    side = otherSide >= 0f ? -1 : 1;
                }
                else
                {
                    side = -c.Facing;
                }

                c.TargetHanamiMat = m;
                c.State = RainCharacter.StateHanamiSit;
                c.SakuraHeading = true;
                c.SakuraSpotX = Math.Max(minX, Math.Min(maxX, m.X + side * 34f));
                c.Timer = 600;
                return true;
            }
            return false;
        }

        private void EndHanamiSit(RainCharacter c, bool turn)
        {
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 260);
            c.FrameTick = 0;
            c.TargetHanamiMat = null;
            c.SakuraHeading = false;
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdateHanamiSit(RainCharacter c)
        {
            HanamiMat m = c.TargetHanamiMat;
            if (!MatStanding(m, c))
            {
                EndHanamiSit(c, false);
                return;
            }
            if (c.SakuraHeading)
            {
                float d = c.SakuraSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.SakuraHeading = false;
                    c.Facing = m.X >= c.X ? 1 : -1;
                    c.Timer = 280 + _rand.Next(0, 180);
                    RainCharacter o = OtherMatSitter(c, m);
                    if (o != null && !o.SakuraHeading)
                    {
                        int wait = 320 + _rand.Next(0, 150);
                        c.Timer = wait;
                        o.Timer = Math.Max(o.Timer, wait);
                    }
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) EndHanamiSit(c, false);
                return;
            }

            c.Facing = m.X >= c.X ? 1 : -1;
            if (c.Timer % 22 == 8)
            {
                SpawnSakuraSteam(c.X + c.Facing * 15f, c.Y - 14f);
            }
            if (c.Timer % 70 == 20)
            {
                SpawnSakuraSparkle(m.X + (float)(_rand.NextDouble() - 0.5) * 32f, c.Y - 82f - (float)_rand.NextDouble() * 24f, 4.4f);
            }
            if (c.Timer <= 0) EndHanamiSit(c, _rand.Next(0, 10) < 4);
        }

        // ------------------------------------------------------------------
        // #2 & #5 Admiring Sakura Tree + Photo Flash Snap
        // ------------------------------------------------------------------

        private bool SakuraTreeStanding(SakuraTree t, RainCharacter c)
        {
            return t != null && Sakura != null && Sakura.Trees.Contains(t) && t.Alpha > 0.5f && c.Window == IntPtr.Zero;
        }

        private RainCharacter OtherSakuraWatcher(RainCharacter c, SakuraTree t)
        {
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o != c && !o.Leaving && o.State == RainCharacter.StateSakuraTreeWatch && o.TargetSakuraTree == t) return o;
            }
            return null;
        }

        private bool ReactToSakuraTree(RainCharacter c, float minX, float maxX)
        {
            if (Sakura == null || Sakura.Trees.Count == 0 || c.Window != IntPtr.Zero || c.Partner != null || c.MeetWith != null) return false;
            IList<SakuraTree> trees = Sakura.Trees;
            if (c.LastSakuraTree != null && (!trees.Contains(c.LastSakuraTree) || Math.Abs(c.LastSakuraTree.X - c.X) > 240f)) c.LastSakuraTree = null;

            for (int i = 0; i < trees.Count; i++)
            {
                SakuraTree t = trees[i];
                if (t == c.LastSakuraTree || !SakuraTreeStanding(t, c)) continue;
                float ahead = (t.X - c.X) * c.Facing;
                if (ahead < 40f || ahead > 140f) continue;

                c.LastSakuraTree = t;
                if (_rand.Next(0, 100) >= 68) return false;

                RainCharacter other = OtherSakuraWatcher(c, t);
                int side;
                if (other != null)
                {
                    int count = 0;
                    for (int k = 0; k < _characters.Count; k++)
                        if (_characters[k].State == RainCharacter.StateSakuraTreeWatch && _characters[k].TargetSakuraTree == t) count++;
                    if (count >= 2) return false;
                    float otherSide = other.SakuraHeading ? other.SakuraSpotX - t.X : other.X - t.X;
                    side = otherSide >= 0f ? -1 : 1;
                }
                else
                {
                    side = -c.Facing;
                }

                // ~35% take a Hanami photo when solo, ~65% admire looking up
                if (other == null && _rand.Next(0, 100) < 35)
                {
                    c.TargetSakuraTree = t;
                    c.State = RainCharacter.StateSakuraPhoto;
                    c.SakuraHeading = true;
                    c.SakuraSpotX = Math.Max(minX, Math.Min(maxX, t.X + side * 68f));
                    c.PhotoPhase = 0;
                    c.PhotoTick = 0;
                    c.Timer = 220;
                    return true;
                }

                c.TargetSakuraTree = t;
                c.State = RainCharacter.StateSakuraTreeWatch;
                c.SakuraHeading = true;
                c.SakuraSpotX = Math.Max(minX, Math.Min(maxX, t.X + side * 48f));
                c.Timer = 600;
                return true;
            }
            return false;
        }

        private void EndSakuraTreeWatch(RainCharacter c, bool turn)
        {
            c.State = RainCharacter.StateWalk;
            c.Timer = 240 + _rand.Next(0, 260);
            c.FrameTick = 0;
            c.TargetSakuraTree = null;
            c.SakuraHeading = false;
            if (turn) c.Facing = -c.Facing;
        }

        private void UpdateSakuraTreeWatch(RainCharacter c)
        {
            SakuraTree t = c.TargetSakuraTree;
            if (!SakuraTreeStanding(t, c))
            {
                EndSakuraTreeWatch(c, false);
                return;
            }
            if (c.SakuraHeading)
            {
                float d = c.SakuraSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.SakuraHeading = false;
                    c.Facing = t.X >= c.X ? 1 : -1;
                    c.Timer = 260 + _rand.Next(0, 170);
                    RainCharacter o = OtherSakuraWatcher(c, t);
                    if (o != null && !o.SakuraHeading)
                    {
                        int wait = 300 + _rand.Next(0, 140);
                        c.Timer = wait;
                        o.Timer = Math.Max(o.Timer, wait);
                    }
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) EndSakuraTreeWatch(c, false);
                return;
            }

            c.Facing = t.X >= c.X ? 1 : -1;
            if (c.Timer % 60 == 15)
            {
                SpawnSakuraSparkle((c.X + t.X) * 0.5f + (float)(_rand.NextDouble() - 0.5) * 28f,
                    c.Y - 110f - (float)_rand.NextDouble() * 35f, 4.6f);
            }
            if (c.Timer <= 0) EndSakuraTreeWatch(c, _rand.Next(0, 10) < 4);
        }

        private void UpdateSakuraPhoto(RainCharacter c)
        {
            SakuraTree t = c.TargetSakuraTree;
            if (!SakuraTreeStanding(t, c))
            {
                ClearSakuraActivity(c);
                return;
            }
            if (c.SakuraHeading)
            {
                float d = c.SakuraSpotX - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.SakuraHeading = false;
                    c.Facing = t.X >= c.X ? 1 : -1;
                    c.PhotoPhase = 0;
                    c.Timer = 32;
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) ClearSakuraActivity(c);
                return;
            }

            c.Facing = t.X >= c.X ? 1 : -1;
            if (c.PhotoPhase == 0 && c.Timer <= 0)
            {
                c.PhotoPhase = 1;
                c.Timer = 18;
                AddSakuraFx(new SakuraFx
                {
                    IsFlash = true,
                    X = c.X + c.Facing * 18f,
                    Y = c.Y - 94f,
                    Age = 0f,
                    MaxAge = 18f,
                    Size = 5f,
                    MaxRadius = 26f,
                    Tint = Color.White
                });
                for (int k = 0; k < 4; k++)
                {
                    SpawnSakuraSparkle(c.X + c.Facing * 20f + (float)(_rand.NextDouble() - 0.5) * 20f,
                        c.Y - 94f + (float)(_rand.NextDouble() - 0.5) * 16f, 4.6f);
                }
            }
            else if (c.PhotoPhase == 1 && c.Timer <= 0)
            {
                c.PhotoPhase = 2;
                c.Timer = 38;
            }
            else if (c.PhotoPhase == 2 && c.Timer <= 0)
            {
                ClearSakuraActivity(c);
            }
        }

        // ------------------------------------------------------------------
        // #4 Cheerful reaction to Folding Fan (Sensu) breeze
        // ------------------------------------------------------------------

        private bool CheckFanReaction(RainCharacter c)
        {
            if (Sakura == null || c.Window != IntPtr.Zero || c.FanCooldown > 0) return false;
            if (c.State == RainCharacter.StateFanBreeze || c.State == RainCharacter.StateWave ||
                c.State == RainCharacter.StateMeet || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling)
            {
                return false;
            }
            float fx, fy, str;
            int dir;
            if (!Sakura.TryGetFanSwirl(out fx, out fy, out dir, out str)) return false;
            float s = SakuraManager.FanStrengthAt(fx, fy, dir, c.X, c.Y - 68f);
            if (s <= 0.14f) return false;

            Unpair(c);
            ClearSakuraActivity(c);
            DropHeadPetal(c, dir * 3.4f);
            c.State = RainCharacter.StateFanBreeze;
            c.Facing = -dir;
            c.Timer = 30;
            c.FanCooldown = 10;
            return true;
        }

        private void UpdateFanBreeze(RainCharacter c)
        {
            float fx, fy, str;
            int dir;
            if (Sakura != null && Sakura.TryGetFanSwirl(out fx, out fy, out dir, out str))
            {
                float s = SakuraManager.FanStrengthAt(fx, fy, dir, c.X, c.Y - 68f);
                if (s > 0.12f)
                {
                    c.Facing = -dir;
                    c.Timer = 22;
                    DropHeadPetal(c, dir * 3.4f);
                    if (((int)_tick + c.Slot) % 4 == 0)
                    {
                        Sakura.KickPetalsAt(c.X, c.Y, c.Window, -dir, 1.4f);
                        AddSakuraFx(new SakuraFx
                        {
                            IsBreeze = true,
                            X = c.X - dir * 18f,
                            Y = c.Y - 35f - (float)_rand.NextDouble() * 80f,
                            Vx = dir * (5.2f + s * 3.6f),
                            Vy = -0.35f + (float)(_rand.NextDouble() - 0.5) * 0.7f,
                            Age = 0f,
                            MaxAge = 18f,
                            Size = 1f,
                            Tint = Color.FromArgb(255, 198, 222)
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
                c.FanCooldown = 45;
            }
        }

        // ------------------------------------------------------------------
        // #3 Catching falling sakura petals (+ perched head petal)
        // ------------------------------------------------------------------

        private bool TryStartPetalCatch(RainCharacter c)
        {
            if (FindSakuraPetal == null || c.PetalCatchCooldown > 0 || c.Partner != null || c.MeetWith != null) return false;
            if (((int)_tick + c.Slot * 7) % 28 != 0) return false;
            if (_rand.Next(0, 100) >= 30) return false;

            Particle petal = FindSakuraPetal(c.X + c.Facing * 20f, c.Y - 145f, 80f, 80f);
            if (petal == null) return false;

            c.CatchPetal = petal;
            c.PetalCatchSmileTimer = 0;
            c.State = RainCharacter.StatePetalCatch;
            c.Timer = 180 + _rand.Next(0, 70);
            c.PetalCatchCooldown = 480 + _rand.Next(0, 420);
            c.Facing = petal.X >= c.X ? 1 : -1;
            return true;
        }

        private void CompletePetalCatch(RainCharacter c, Particle petal)
        {
            float sx = c.X + c.Facing * 14f;
            float sy = c.Y - 96f;
            int ci = 0;
            if (petal != null)
            {
                sx = petal.X;
                sy = petal.Y;
                ci = SakuraManager.ColorIndexOf(petal.Color);
                petal.IsFadingOut = true;
                petal.Alpha = 0f;
            }
            for (int k = 0; k < 5; k++)
            {
                SpawnSakuraSparkle(sx + (float)(_rand.NextDouble() - 0.5) * 14f, sy + (float)(_rand.NextDouble() - 0.5) * 12f, 5f);
            }
            if (c.HeadPetalTimer <= 0 && _rand.Next(0, 2) == 0)
            {
                SetHeadPetal(c, ci);
            }
            c.CatchPetal = null;
            c.PetalCatchSmileTimer = 48;
            c.Timer = 48;
        }

        private void UpdatePetalCatch(RainCharacter c)
        {
            if (c.PetalCatchSmileTimer > 0)
            {
                c.PetalCatchSmileTimer--;
                if (c.PetalCatchSmileTimer <= 0 || c.Timer <= 0)
                {
                    c.CatchPetal = null;
                    c.State = RainCharacter.StateWalk;
                    c.Timer = 220 + _rand.Next(0, 260);
                    c.FrameTick = 0;
                }
                return;
            }

            float catchX = c.X + c.Facing * 14f;
            float catchY = c.Y - 96f;
            Particle p = c.CatchPetal;
            if (p == null || p.IsFadingOut || p.Effect != EffectType.Sakura || p.State != ParticleState.Falling || p.Y > c.Y - 40f)
            {
                p = FindSakuraPetal != null ? FindSakuraPetal(catchX, catchY - 24f, 44f, 52f) : null;
                c.CatchPetal = p;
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
                    CompletePetalCatch(c, p);
                    return;
                }
            }

            if (c.Timer <= 0)
            {
                c.CatchPetal = null;
                c.State = RainCharacter.StateWalk;
                c.Timer = 220 + _rand.Next(0, 260);
                c.FrameTick = 0;
            }
        }

        // ------------------------------------------------------------------
        // #5 Eating 3-color Hanami Dango skewer / Handheld Sensu fan breeze
        // ------------------------------------------------------------------

        private bool TryStartHanamiDango(RainCharacter c)
        {
            if (c.SakuraBreakCooldown > 0 || c.Partner != null || c.MeetWith != null) return false;
            if (((int)_tick + c.Slot * 13) % 45 != 0) return false;
            if (_rand.Next(0, 100) >= 24) return false;

            c.SakuraBreakCooldown = 900 + _rand.Next(0, 600);
            if (_rand.Next(0, 2) == 0)
            {
                c.State = RainCharacter.StateHanamiDango;
                c.Timer = 210 + _rand.Next(0, 90);
            }
            else
            {
                c.State = RainCharacter.StateSensuWave;
                c.SensuTick = 0;
                c.Timer = 190 + _rand.Next(0, 80);
            }
            return true;
        }

        private void UpdateHanamiDango(RainCharacter c)
        {
            if (c.Timer % 48 == 12)
            {
                SpawnSakuraSparkle(c.X + c.Facing * 6f + (float)(_rand.NextDouble() - 0.5) * 14f, c.Y - 96f, 4.0f);
            }
            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        private void UpdateSensuWave(RainCharacter c)
        {
            c.SensuTick++;
            float hx, hy;
            int handSide;
            CharacterFrame cf = c.CurrentFrame;
            if (cf == null || !CharacterSprites.TryGetWaveHand(cf, out hx, out hy, out handSide))
            {
                handSide = -c.Facing;
            }
            if (c.SensuTick % 18 == 6)
            {
                AddSakuraFx(new SakuraFx
                {
                    IsBreeze = true,
                    X = c.X + handSide * 24f,
                    Y = c.Y - 104f + (float)(_rand.NextDouble() - 0.5) * 10f,
                    Vx = handSide * (1.3f + (float)_rand.NextDouble() * 0.8f),
                    Vy = -0.35f + (float)(_rand.NextDouble() - 0.5) * 0.5f,
                    Age = 0f,
                    MaxAge = 18f,
                    Size = 1f,
                    Tint = Color.FromArgb(255, 224, 236)
                });
                if (Sakura != null) Sakura.KickPetalsAt(c.X + handSide * 18f, c.Y, c.Window, -handSide, 1.0f);
            }
            if (c.Timer % 48 == 18)
            {
                SpawnSakuraSparkle(c.X + handSide * 20f + (float)(_rand.NextDouble() - 0.5) * 12f, c.Y - 110f, 4.0f);
            }
            if (c.Timer <= 0)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 220 + _rand.Next(0, 240);
                c.FrameTick = 0;
            }
        }

        // ------------------------------------------------------------------
        // #6 Paired Sakura Petal Toss (two characters gather & toss petals)
        // ------------------------------------------------------------------

        private bool TryStartPetalTossPair(RainCharacter c, float minX, float maxX)
        {
            if (Sakura == null || c.PetalTossCooldown > 0 || c.Partner != null || c.MeetWith != null || c.InSakuraAction) return false;
            if (maxX - minX < 140f) return false;
            if (((int)_tick + c.Slot * 11) % 36 != 0) return false;
            if (_rand.Next(0, 100) >= 28) return false;

            RainCharacter best = null;
            float bestDist = 250f;
            for (int i = 0; i < _characters.Count; i++)
            {
                RainCharacter o = _characters[i];
                if (o == c || o.Leaving || !o.NightMode || o.Window != c.Window) continue;
                if (o.State != RainCharacter.StateWalk || o.Partner != null || o.MeetWith != null || o.InSakuraAction) continue;
                if (o.PetalTossCooldown > 0 || o.ShelterHeading) continue;
                float d = Math.Abs(o.X - c.X);
                if (d >= 55f && d <= bestDist) { bestDist = d; best = o; }
            }
            if (best == null) return false;

            float mid = Math.Max(minX + 68f, Math.Min(maxX - 68f, (c.X + best.X) * 0.5f));
            bool cLeft = c.X <= best.X;
            c.State = RainCharacter.StatePetalToss;
            best.State = RainCharacter.StatePetalToss;
            c.PetalTossPartner = best;
            best.PetalTossPartner = c;
            c.PetalTossPhase = best.PetalTossPhase = 0;
            c.PetalTossRounds = best.PetalTossRounds = 2;
            c.SakuraSpotX = cLeft ? mid - 62f : mid + 62f;
            best.SakuraSpotX = cLeft ? mid + 62f : mid - 62f;
            c.Timer = best.Timer = 260;
            c.PetalTossCooldown = best.PetalTossCooldown = 780 + _rand.Next(0, 360);
            return true;
        }

        private void UpdatePetalToss(RainCharacter c, float minX, float maxX)
        {
            RainCharacter p = c.PetalTossPartner;
            if (p == null || !_characters.Contains(p) || p.Leaving || p.State != RainCharacter.StatePetalToss || p.PetalTossPartner != c || p.Window != c.Window)
            {
                ClearSakuraActivity(c);
                return;
            }

            if (c.PetalTossPhase == 0)
            {
                float target = Math.Max(minX, Math.Min(maxX, c.SakuraSpotX));
                float d = target - c.X;
                if (Math.Abs(d) <= WalkSpeed + 0.5f)
                {
                    MoveCharacterBy(c, d);
                    c.PetalTossPhase = 4;
                    c.Timer = 180;
                    c.Facing = p.X >= c.X ? 1 : -1;
                    if (p.PetalTossPhase == 4)
                    {
                        c.PetalTossPhase = 1; p.PetalTossPhase = 1;
                        c.Timer = 26; p.Timer = 26;
                        c.Facing = p.X >= c.X ? 1 : -1;
                        p.Facing = -c.Facing;
                    }
                    return;
                }
                c.Facing = d > 0 ? 1 : -1;
                MoveCharacterBy(c, c.Facing * WalkSpeed);
                AnimateWalk(c);
                if (c.Timer <= 0) ClearSakuraActivity(c);
            }
            else if (c.PetalTossPhase == 4)
            {
                c.Facing = p.X >= c.X ? 1 : -1;
                if (c.Timer <= 0) ClearSakuraActivity(c);
            }
            else if (c.PetalTossPhase == 1)
            {
                c.Facing = p.X >= c.X ? 1 : -1;
                if (c.Timer <= 0)
                {
                    c.PetalTossPhase = 2;
                    c.Timer = 24;
                    float sx = c.X + c.Facing * 20f;
                    float sy = c.Y - 106f;
                    if (c.Sprites != null && c.Sprites.LeafTossRight != null)
                    {
                        sx = c.X + c.Facing * 22f;
                        sy = c.Y - 110f;
                    }
                    else if (c.Sprites != null && c.Sprites.HasSnowFight)
                    {
                        sx = c.X + c.Facing * 26f;
                        sy = c.Y - 96f;
                    }
                    else
                    {
                        CharacterFrame tf = c.CurrentFrame;
                        float hx, hy;
                        int handSide;
                        if (tf != null && CharacterSprites.TryGetWaveHand(tf, out hx, out hy, out handSide))
                        {
                            sx = c.X + (hx - tf.OffsetX);
                            sy = c.Y - (tf.OffsetY - hy) - 4f;
                        }
                    }
                    if (Sakura != null)
                    {
                        Sakura.SpawnPetalTossShower(sx, sy, c.Facing * 1.9f, 14);
                        Sakura.KickPetalsAt(c.X, c.Y, c.Window, -c.Facing, 1.4f);
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        SpawnSakuraSparkle(sx + (float)(_rand.NextDouble() - 0.5) * 18f, sy - (float)_rand.NextDouble() * 16f, 4.6f);
                    }
                }
            }
            else if (c.PetalTossPhase == 2)
            {
                c.Facing = p.X >= c.X ? 1 : -1;
                if (c.Timer <= 0)
                {
                    c.PetalTossPhase = 3;
                    c.Timer = 54;
                    if (c.HeadPetalTimer <= 0 && _rand.Next(0, 100) < 45)
                    {
                        SetHeadPetal(c, _rand.Next(0, SakuraManager.Palette.Length));
                    }
                }
            }
            else if (c.PetalTossPhase == 3)
            {
                c.Facing = p.X >= c.X ? 1 : -1;
                if (c.Timer % 18 == 6)
                {
                    SpawnSakuraSparkle(c.X + (float)(_rand.NextDouble() - 0.5) * 20f, c.Y - 88f - (float)_rand.NextDouble() * 20f, 4.2f);
                }
                if (c.Timer <= 0)
                {
                    c.PetalTossRounds--;
                    if (c.PetalTossRounds > 0)
                    {
                        c.PetalTossPhase = 4;
                        c.Timer = 120;
                        if (p.PetalTossPhase == 4)
                        {
                            c.PetalTossPhase = 1; p.PetalTossPhase = 1;
                            c.Timer = 26; p.Timer = 26;
                            c.Facing = p.X >= c.X ? 1 : -1;
                            p.Facing = -c.Facing;
                        }
                    }
                    else
                    {
                        ClearSakuraActivity(c);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Lantern glow & Sakura indicators (head petal, pair heart, dango, camera)
        // ------------------------------------------------------------------

        private void DrawLanternLight(Graphics g, RainCharacter c, CharacterFrame f, int x, int y)
        {
            if (Sakura == null || Sakura.Lanterns.Count == 0 || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) return;
            if (c.Window != IntPtr.Zero) return;
            float best = 0f;
            int side = 1;
            float flicker = 1f;
            IList<SakuraLantern> lanterns = Sakura.Lanterns;
            for (int i = 0; i < lanterns.Count; i++)
            {
                SakuraLantern l = lanterns[i];
                if (l.Alpha < 0.1f) continue;
                float dx = l.HeadX - c.X, dist = Math.Abs(dx);
                if (dist > 165f) continue;
                float near = dist <= 45f ? 1f : 1f - (dist - 45f) / 120f;
                near *= l.Alpha;
                if (near > best)
                {
                    best = near;
                    side = dx >= 0f ? 1 : -1;
                    flicker = 0.88f + 0.12f * (float)Math.Sin(_tick * 0.09f + i * 1.4f);
                }
            }
            best *= flicker * c.Alpha;
            if (best < 0.03f) return;
            Bitmap lit = CharacterSprites.LanternLitOverlay(f, side);
            if (lit == null) return;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix33 = Math.Min(1f, best * 0.90f);
                ia.SetColorMatrix(cm);
                g.DrawImage(lit, new Rectangle(x, y, lit.Width, lit.Height), 0, 0, lit.Width, lit.Height, GraphicsUnit.Pixel, ia);
            }
        }

        /// <summary>Draws handheld Sakura props tucked behind the character's raised waving palm (y already includes hop).</summary>
        private void DrawCharacterSakuraHeldBehind(Graphics g, RainCharacter c, CharacterFrame f, int x, int y)
        {
            if (c == null || c.Sprites == null || !c.Sprites.HasWaveNoUmbrella || f == null) return;
            if (c.State != RainCharacter.StateSensuWave && c.State != RainCharacter.StateHanamiDango) return;
            float hx, hy;
            int handSide;
            if (!CharacterSprites.TryGetWaveHand(f, out hx, out hy, out handSide)) return;
            int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
            if (a <= 2) return;

            if (c.State == RainCharacter.StateSensuWave)
            {
                float tilt = handSide * 14f + (float)Math.Sin(c.SensuTick * 0.24) * 16f;
                SakuraManager.DrawMiniSensu(g, x + hx, y + hy + 1f, handSide, tilt, 0.54f, a);
            }
            else if (c.State == RainCharacter.StateHanamiDango)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(x + hx, y + hy);
                g.RotateTransform(handSide * 16f);
                SakuraManager.DrawDangoSkewer(g, 0f, -9.6f, 3.2f, a, false);
                g.Restore(st);
            }
        }

        private void DrawCharacterSakuraIndicators(Graphics g, RainCharacter c, CharacterFrame f, int x, int y, float hop)
        {
            if (c.HeadPetalTimer > 0)
            {
                float hx, hy, px, py;
                if (CharacterLooks.TryGetHeadAnchor(c, f, out hx, out hy))
                {
                    px = x + hx + c.HeadPetalOffsetX;
                    py = y + hy - 1f;
                }
                else
                {
                    px = c.X + c.HeadPetalOffsetX;
                    py = c.Y - f.OffsetY + hop + 14f;
                }
                float fade = c.HeadPetalTimer < 20 ? (c.HeadPetalTimer / 20f) : 1f;
                SakuraManager.DrawSinglePetal(g, px, py, c.HeadPetalAngle, 7.5f, c.HeadPetalColorIdx, fade * c.Alpha);
            }

            if (c.State == RainCharacter.StateHanamiSit && !c.SakuraHeading)
            {
                int aCup = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
                float tx = c.X + c.Facing * 15f, ty = c.Y - 8f;
                using (SolidBrush cup = new SolidBrush(Color.FromArgb(aCup, 240, 240, 224)))
                using (Pen border = new Pen(Color.FromArgb(aCup, 118, 122, 102), 1.1f))
                using (SolidBrush matcha = new SolidBrush(Color.FromArgb(aCup, 112, 174, 96)))
                {
                    g.FillRectangle(cup, tx - 4.5f, ty - 3f, 9f, 7f);
                    g.FillEllipse(cup, tx - 4.5f, ty + 1f, 9f, 4.5f);
                    g.DrawEllipse(border, tx - 4.5f, ty - 4.2f, 9f, 3.2f);
                    g.FillEllipse(matcha, tx - 3.6f, ty - 3.7f, 7.2f, 2.2f);
                }
                if (c.Kind == "girl" && c.TargetHanamiMat != null)
                {
                    RainCharacter other = OtherMatSitter(c, c.TargetHanamiMat);
                    if (other != null && other.Kind == "boy" && !other.SakuraHeading)
                    {
                        float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                        DrawHeart(g, c.TargetHanamiMat.X, c.Y - f.OffsetY + 34f + bob, 6f, 0.85f * c.Alpha);
                    }
                }
            }
            else if (c.State == RainCharacter.StateSakuraTreeWatch && !c.SakuraHeading && c.Kind == "girl" && c.TargetSakuraTree != null)
            {
                RainCharacter other = OtherSakuraWatcher(c, c.TargetSakuraTree);
                if (other != null && other.Kind == "boy" && !other.SakuraHeading)
                {
                    float bob = (float)Math.Sin(_tick * 0.05f) * 3f;
                    DrawHeart(g, (c.X + other.X) * 0.5f, c.Y - f.OffsetY + 26f + bob, 6f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StatePetalToss && c.PetalTossPhase == 1)
            {
                // Tiny cupped cluster of gathered pink sakura petals right by the crouched hands
                float gx = c.X + c.Facing * 17f, gy = c.Y - 22f;
                float aG = 0.92f * c.Alpha;
                SakuraManager.DrawSinglePetal(g, gx - 4f, gy + 1f, -22f, 6.4f, 0, aG);
                SakuraManager.DrawSinglePetal(g, gx + 1f, gy - 2f, 14f, 6.8f, 1, aG);
                SakuraManager.DrawSinglePetal(g, gx + 5f, gy + 1f, 38f, 6.2f, 2, aG);
            }
            else if (c.State == RainCharacter.StatePetalToss && (c.PetalTossPhase == 2 || c.PetalTossPhase == 3) && c.PetalTossPartner != null)
            {
                RainCharacter p = c.PetalTossPartner;
                if ((c.Kind == "girl" && p.Kind == "boy") || (c.Kind == p.Kind && _characters.IndexOf(c) < _characters.IndexOf(p)))
                {
                    float bob = (float)Math.Sin(_tick * 0.06f) * 3f;
                    DrawHeart(g, (c.X + p.X) * 0.5f, Math.Min(c.Y, p.Y) - f.OffsetY + 22f + bob, 6f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StateSakuraPhoto && !c.SakuraHeading && c.PhotoPhase < 2)
            {
                int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
                float cx = c.X + c.Facing * 11f, cy = c.Y - 94f;
                using (SolidBrush body = new SolidBrush(Color.FromArgb(a, 54, 58, 70)))
                using (SolidBrush silver = new SolidBrush(Color.FromArgb(a, 220, 225, 235)))
                using (SolidBrush lens = new SolidBrush(Color.FromArgb(a, 108, 178, 232)))
                {
                    g.FillRectangle(body, cx - 6f, cy - 4f, 12f, 8f);
                    g.FillRectangle(silver, cx - 6f, cy - 4f, 12f, 2.5f);
                    g.FillEllipse(lens, cx - 2.5f, cy - 1.5f, 5f, 5f);
                }
            }
        }
    }
}
