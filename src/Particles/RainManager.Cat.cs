using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    public partial class RainManager
    {
        private void ClearCatActivity(RainCharacter c, bool happyEnd = false)
        {
            if (c == null) return;
            if (Cat != null) Cat.EndCharacterInteraction(c, happyEnd);
            c.CatHeading = false;
            c.CatPhase = 0;
            c.CatTick = 0;
            if (c.InCatAction)
            {
                c.State = RainCharacter.StateWalk;
                c.Timer = 240 + _rand.Next(0, 220);
                c.FrameTick = 0;
            }
        }

        // ------------------------------------------------------------------
        // Triggering Character <-> Cat interactions (all 5 seasons)
        // ------------------------------------------------------------------

        private bool TryStartCatInteraction(RainCharacter c, float minX, float maxX)
        {
            if (Cat == null || !Cat.HasCat || !Cat.IsCatAvailableForInteraction) return false;
            if (c.CatCooldown > 0 || c.Partner != null || c.MeetWith != null || c.Shelter != null) return false;
            if (Cat.CatWindow != c.Window) return false;
            if (Cat.SocialPartner != null && Cat.SocialPartner != c) return false;

            float dx = Cat.CatX - c.X;
            float absDx = Math.Abs(dx);
            if (absDx < 24f || absDx > 155f) return false;
            if (((int)_tick + c.Slot * 11) % 24 != 0) return false;
            if (_rand.Next(0, 100) >= 34) return false;

            int side = (c.X <= Cat.CatX) ? -1 : 1;
            int chosenState;
            if (Cat.IsCatSleeping)
            {
                // Never startle a sleeping cat: quietly crouch/shelter and admire
                chosenState = RainCharacter.StateCatPet;
            }
            else if (!c.NightMode)
            {
                // Rain mode: pet under umbrella or share a fish treat bowl under the umbrella
                chosenState = (_rand.Next(0, 100) < 60) ? RainCharacter.StateCatPet : RainCharacter.StateCatFeed;
            }
            else
            {
                int roll = _rand.Next(0, 100);
                if (roll < 38) chosenState = RainCharacter.StateCatPet;
                else if (roll < 70) chosenState = RainCharacter.StateCatFeed;
                else chosenState = RainCharacter.StateCatPlay;
            }

            float gap = chosenState == RainCharacter.StateCatPet ? 46f
                : (chosenState == RainCharacter.StateCatFeed ? 68f : 78f);
            float spotX = Cat.CatX + side * gap;
            if (spotX < minX || spotX > maxX)
            {
                side = -side;
                spotX = Cat.CatX + side * gap;
            }
            spotX = Math.Max(minX, Math.Min(maxX, spotX));

            c.State = chosenState;
            c.CatHeading = Math.Abs(spotX - c.X) > 8f;
            c.CatSpotX = spotX;
            c.CatBowlX = spotX + (-side) * 24f;
            c.CatPhase = 0;
            c.CatTick = 0;
            c.Facing = c.CatHeading ? (spotX >= c.X ? 1 : -1) : (Cat.CatX >= c.X ? 1 : -1);
            c.Timer = c.CatHeading ? 210 : (chosenState == RainCharacter.StateCatPet ? 210 : 250);
            c.CatCooldown = 520 + _rand.Next(0, 380);

            if (!c.CatHeading)
            {
                StartEngagedCatPhase(c);
            }
            return true;
        }

        private void StartEngagedCatPhase(RainCharacter c)
        {
            if (Cat == null || !Cat.HasCat || Cat.IsCatLeaving || Cat.CatWindow != c.Window)
            {
                ClearCatActivity(c, false);
                return;
            }
            c.CatHeading = false;
            c.CatPhase = 0;
            c.CatTick = 0;
            c.Facing = Cat.CatX >= c.X ? 1 : -1;

            int mode = c.State == RainCharacter.StateCatPet ? 0
                : (c.State == RainCharacter.StateCatFeed ? 1 : 2);
            if (mode == 1)
            {
                c.CatBowlX = c.X + c.Facing * 24f;
            }
            float focusX = mode == 1 ? c.CatBowlX : (mode == 2 ? (c.X + c.Facing * 56f) : c.X);
            if (!Cat.BeginCharacterInteraction(c, mode, focusX))
            {
                ClearCatActivity(c, false);
                return;
            }
            if (mode == 0) c.Timer = Cat.IsCatSleeping ? 185 : 215;
            else if (mode == 1) c.Timer = 42; // brief crouch to place bowl, then watch cat eat
            else c.Timer = 250;
        }

        // ------------------------------------------------------------------
        // Updating active Character <-> Cat states
        // ------------------------------------------------------------------

        private void StepHeadingToCat(RainCharacter c, float minX, float maxX, float desiredGap)
        {
            if (Cat == null || !Cat.HasCat || Cat.IsCatLeaving || Cat.CatWindow != c.Window ||
                (Cat.SocialPartner != null && Cat.SocialPartner != c) || !Cat.IsCatAvailableForInteraction)
            {
                ClearCatActivity(c, false);
                return;
            }
            if (Cat.IsCatSleeping && c.State != RainCharacter.StateCatPet)
            {
                c.State = RainCharacter.StateCatPet;
                desiredGap = 46f;
            }

            int side = (c.X <= Cat.CatX) ? -1 : 1;
            float target = Math.Max(minX, Math.Min(maxX, Cat.CatX + side * desiredGap));
            c.CatSpotX = target;
            float dx = target - c.X;
            if (Math.Abs(dx) <= WalkSpeed + 4f)
            {
                MoveCharacterBy(c, dx);
                StartEngagedCatPhase(c);
                return;
            }
            c.Facing = dx >= 0f ? 1 : -1;
            MoveCharacterBy(c, c.Facing * WalkSpeed);
            if (AutumnActive && c.NightMode) RustleGroundLeaves(c);
            if (SakuraActive && c.NightMode) FlutterGroundPetals(c);
            if (++c.FrameTick >= WalkFrameTicks)
            {
                c.FrameTick = 0;
                c.Frame = (c.Frame + 1) % CharacterSprites.WalkFrames;
            }
            if (c.Timer <= 0)
            {
                ClearCatActivity(c, false);
            }
        }

        private void UpdateCatPet(RainCharacter c, float minX, float maxX)
        {
            if (c.CatHeading)
            {
                StepHeadingToCat(c, minX, maxX, 46f);
                return;
            }
            if (Cat == null || !Cat.HasCat || Cat.IsCatLeaving || Cat.CatWindow != c.Window ||
                (Cat.SocialPartner != c && c.CatPhase == 0))
            {
                ClearCatActivity(c, false);
                return;
            }

            c.CatTick++;
            c.Facing = Cat.CatX >= c.X ? 1 : -1;
            if (c.CatPhase == 0)
            {
                Cat.KeepCharacterInteraction(c, 0, c.X);
                if (c.Timer <= 0)
                {
                    if (c.NightMode && !Cat.IsCatSleeping)
                    {
                        // Happy little goodbye wave after petting
                        c.CatPhase = 1;
                        c.Timer = 38;
                        Cat.EndCharacterInteraction(c, true);
                    }
                    else
                    {
                        ClearCatActivity(c, true);
                    }
                }
            }
            else if (c.Timer <= 0)
            {
                ClearCatActivity(c, false);
            }
        }

        private void UpdateCatFeed(RainCharacter c, float minX, float maxX)
        {
            if (c.CatHeading)
            {
                StepHeadingToCat(c, minX, maxX, 68f);
                return;
            }
            if (Cat == null || !Cat.HasCat || Cat.IsCatLeaving || Cat.CatWindow != c.Window || Cat.SocialPartner != c)
            {
                ClearCatActivity(c, false);
                return;
            }

            c.CatTick++;
            c.Facing = Cat.CatX >= c.X ? 1 : -1;
            Cat.KeepCharacterInteraction(c, 1, c.CatBowlX);

            if (c.CatPhase == 0)
            {
                // Setting the ceramic fish treat bowl down on the floor
                if (c.Timer <= 0)
                {
                    c.CatPhase = 1;
                    c.Timer = 225;
                }
            }
            else if (c.Timer <= 0)
            {
                ClearCatActivity(c, true);
            }
        }

        private void UpdateCatPlay(RainCharacter c, float minX, float maxX)
        {
            if (!c.NightMode)
            {
                // Teaser wand requires dry weather (no umbrella)
                ClearCatActivity(c, false);
                return;
            }
            if (c.CatHeading)
            {
                StepHeadingToCat(c, minX, maxX, 78f);
                return;
            }
            if (Cat == null || !Cat.HasCat || Cat.IsCatLeaving || Cat.CatWindow != c.Window || Cat.SocialPartner != c)
            {
                ClearCatActivity(c, false);
                return;
            }

            c.CatTick++;
            c.Facing = Cat.CatX >= c.X ? 1 : -1;
            float lureX = c.X + c.Facing * 56f;
            Cat.KeepCharacterInteraction(c, 2, lureX);

            if (c.Timer <= 0)
            {
                ClearCatActivity(c, true);
            }
        }

        // ------------------------------------------------------------------
        // Drawing: palm-anchored teaser wand (behind hand) & floor treat bowl / petting FX
        // ------------------------------------------------------------------

        private bool TryGetTeaserWandPoints(RainCharacter c, CharacterFrame f, int x, int y,
            out float handX, out float handY, out float tipX, out float tipY, out float lureX, out float lureY)
        {
            handX = handY = tipX = tipY = lureX = lureY = 0f;
            if (c == null || f == null || !c.NightMode || c.State != RainCharacter.StateCatPlay || c.CatHeading) return false;
            float hx, hy;
            int handSide;
            if (!CharacterSprites.TryGetWaveHand(f, out hx, out hy, out handSide)) return false;

            handX = x + hx;
            handY = y + hy;

            int dir = c.Facing >= 0 ? 1 : -1;
            float flick = (float)Math.Sin(c.CatTick * 0.14f);
            float swing = (float)Math.Sin(c.CatTick * 0.14f - 0.85f);

            tipX = handX + dir * (34f + flick * 4.5f);
            tipY = handY - 22f + flick * 7.5f;

            // Dangling lure stays invitingly in front of the cat's paws
            lureX = tipX + dir * (5f + swing * 7.5f);
            lureY = Math.Min(c.Y - 28f, tipY + 34f + (float)Math.Abs(flick) * 5.5f);
            return true;
        }

        /// <summary>Draws the bamboo cat teaser wand (nekojarashi) tucked cleanly behind the raised palm.</summary>
        private void DrawCharacterCatHeldBehind(Graphics g, RainCharacter c, CharacterFrame f, int x, int y)
        {
            float handX, handY, tipX, tipY, lureX, lureY;
            if (!TryGetTeaserWandPoints(c, f, x, y, out handX, out handY, out tipX, out tipY, out lureX, out lureY)) return;

            int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
            if (a <= 2) return;

            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int dir = c.Facing >= 0 ? 1 : -1;
            float buttX = handX - dir * 8f;
            float buttY = handY + 5f;
            float ctrlX = (handX + tipX) * 0.5f + dir * 2f;
            float ctrlY = (handY + tipY) * 0.5f - 6f;

            // Slim curved bamboo wand rod
            using (GraphicsPath rodPath = new GraphicsPath())
            {
                rodPath.AddBezier(buttX, buttY, handX, handY, ctrlX, ctrlY, tipX, tipY);
                using (Pen outline = new Pen(Color.FromArgb(a, 118, 82, 48), 3.4f))
                using (Pen bamboo = new Pen(Color.FromArgb(a, 224, 184, 122), 1.9f))
                {
                    outline.StartCap = outline.EndCap = LineCap.Round;
                    bamboo.StartCap = bamboo.EndCap = LineCap.Round;
                    g.DrawPath(outline, rodPath);
                    g.DrawPath(bamboo, rodPath);
                }
            }

            // Delicate curving string from rod tip to dangling feather lure
            float strCtrlX = (tipX + lureX) * 0.5f - dir * 3f;
            float strCtrlY = (tipY + lureY) * 0.5f + 5f;
            using (GraphicsPath strPath = new GraphicsPath())
            {
                strPath.AddBezier(tipX, tipY, strCtrlX, strCtrlY, strCtrlX, lureY - 8f, lureX, lureY);
                using (Pen cord = new Pen(Color.FromArgb((int)(a * 0.80f), 245, 240, 232), 1.2f))
                {
                    g.DrawPath(cord, strPath);
                }
            }

            // Tiny golden bell + fluffy coral-pink & cream feather tuft at lure end
            using (SolidBrush bell = new SolidBrush(Color.FromArgb(a, 248, 206, 86)))
            using (Pen bellEdge = new Pen(Color.FromArgb(a, 168, 126, 36), 0.9f))
            {
                g.FillEllipse(bell, lureX - 2.6f, lureY - 2.2f, 5.2f, 5.2f);
                g.DrawEllipse(bellEdge, lureX - 2.6f, lureY - 2.2f, 5.2f, 5.2f);
            }

            DrawFeatherPlume(g, lureX, lureY + 2f, -24f, 11f, Color.FromArgb(a, 255, 132, 162));
            DrawFeatherPlume(g, lureX, lureY + 2f, 18f, 10f, Color.FromArgb(a, 255, 212, 152));
            DrawFeatherPlume(g, lureX, lureY + 3f, -2f, 12f, Color.FromArgb(a, 255, 168, 192));

            g.Restore(st);
        }

        private static void DrawFeatherPlume(Graphics g, float ox, float oy, float deg, float len, Color col)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(ox, oy);
            g.RotateTransform(deg);
            using (SolidBrush b = new SolidBrush(col))
            {
                g.FillEllipse(b, -2.5f, 0f, 5f, len);
            }
            g.Restore(st);
        }

        private void DrawCharacterCatIndicators(Graphics g, RainCharacter c, CharacterFrame f, int x, int y, float hop)
        {
            if (c == null || !c.InCatAction || c.CatHeading) return;
            int a = Math.Max(0, Math.Min(255, (int)(245f * c.Alpha)));
            if (a <= 2) return;

            if (c.State == RainCharacter.StateCatPet && c.CatPhase == 0)
            {
                float catX = (Cat != null && Cat.HasCat) ? Cat.CatX : (c.X + c.Facing * 44f);
                float catY = (Cat != null && Cat.HasCat) ? Cat.CatY : c.Y;
                float bob = (float)Math.Sin(_tick * 0.08f) * 3f;

                // Soft pink heart between character & cat
                float midX = (c.X + catX) * 0.5f;
                DrawHeart(g, midX, catY - 72f + bob, 6f, 0.88f * c.Alpha);

                // Gentle petting shimmer arcs over an awake cat's head
                if (Cat == null || !Cat.IsCatSleeping)
                {
                    float stroke = (float)Math.Sin(c.CatTick * 0.18f) * 5f;
                    int arcA = (int)(a * 0.72f);
                    GraphicsState st = g.Save();
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (Pen pen = new Pen(Color.FromArgb(arcA, 255, 198, 218), 1.6f))
                    {
                        pen.StartCap = pen.EndCap = LineCap.Round;
                        g.DrawArc(pen, catX - 13f + stroke, catY - 56f, 26f, 11f, 200f, 140f);
                        g.DrawArc(pen, catX - 9f + stroke * 0.6f, catY - 62f, 18f, 9f, 205f, 130f);
                    }
                    g.Restore(st);
                }
            }
            else if (c.State == RainCharacter.StateCatFeed)
            {
                // Cute ceramic fish treat bowl resting squarely on the ground (c.Y)
                float bx = c.CatBowlX;
                float by = c.Y;
                float eatRatio = c.CatPhase == 0 ? 1f : Math.Max(0.15f, c.Timer / 225f);
                DrawCatTreatBowl(g, bx, by, eatRatio, a);

                if (c.CatPhase == 1 && (c.CatTick % 90) < 55)
                {
                    float bob = (float)Math.Sin(_tick * 0.07f) * 2.5f;
                    DrawHeart(g, bx, by - 58f + bob, 5.5f, 0.85f * c.Alpha);
                }
            }
            else if (c.State == RainCharacter.StateCatPlay)
            {
                float handX, handY, tipX, tipY, lureX, lureY;
                if (TryGetTeaserWandPoints(c, f, x, y, out handX, out handY, out tipX, out tipY, out lureX, out lureY))
                {
                    if ((c.CatTick % 24) < 14)
                    {
                        float pulse = 0.75f + 0.25f * (float)Math.Sin(c.CatTick * 0.3f);
                        int spA = Math.Max(0, Math.Min(255, (int)(a * 0.85f * pulse)));
                        GraphicsState st = g.Save();
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (Pen p = new Pen(Color.FromArgb(spA, 255, 238, 168), 1.4f))
                        {
                            float sx = lureX + c.Facing * 8f;
                            float sy = lureY - 2f;
                            g.DrawLine(p, sx - 3.5f, sy, sx + 3.5f, sy);
                            g.DrawLine(p, sx, sy - 3.5f, sx, sy + 3.5f);
                        }
                        g.Restore(st);
                    }
                }
            }
        }

        private static void DrawCatTreatBowl(Graphics g, float cx, float groundY, float fillRatio, int alpha)
        {
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Soft ground shadow directly on taskbar/window surface
            using (SolidBrush sh = new SolidBrush(Color.FromArgb((int)(alpha * 0.30f), 10, 14, 24)))
            {
                g.FillEllipse(sh, cx - 15f, groundY - 3.2f, 30f, 5.4f);
            }

            // Little mound of fish-shaped kibble nuggets inside the bowl (shrinks as cat eats!)
            if (fillRatio > 0.05f)
            {
                using (SolidBrush kibble = new SolidBrush(Color.FromArgb(alpha, 168, 114, 68)))
                using (SolidBrush kibbleHi = new SolidBrush(Color.FromArgb(alpha, 198, 142, 88)))
                {
                    int nuggets = fillRatio > 0.65f ? 5 : (fillRatio > 0.35f ? 3 : 2);
                    float[] nx = { -5.5f, -1.5f, 2.5f, -3.5f, 1.0f };
                    float[] ny = { -10.5f, -11.8f, -10.4f, -12.6f, -12.4f };
                    for (int i = 0; i < nuggets; i++)
                    {
                        g.FillEllipse(i % 2 == 0 ? kibble : kibbleHi, cx + nx[i] - 2.3f, groundY + ny[i] - 1.6f, 4.6f, 3.2f);
                    }
                }
            }

            // Ceramic bowl body (trapezoid with rounded base resting cleanly at groundY)
            PointF[] body = new PointF[]
            {
                new PointF(cx - 11.5f, groundY - 9.5f),
                new PointF(cx + 11.5f, groundY - 9.5f),
                new PointF(cx + 14.0f, groundY - 1.2f),
                new PointF(cx - 14.0f, groundY - 1.2f)
            };
            using (SolidBrush ceramic = new SolidBrush(Color.FromArgb(alpha, 248, 244, 236)))
            using (SolidBrush mintRim = new SolidBrush(Color.FromArgb(alpha, 146, 214, 196)))
            using (Pen edge = new Pen(Color.FromArgb(alpha, 96, 128, 122), 1.2f))
            {
                g.FillPolygon(ceramic, body);
                g.FillRectangle(mintRim, cx - 12.2f, groundY - 10.6f, 24.4f, 3.0f);
                g.DrawPolygon(edge, body);
                g.DrawEllipse(edge, cx - 11.5f, groundY - 11.4f, 23f, 3.6f);
            }

            // Tiny coral fish emblem painted on the front of the ceramic bowl
            using (SolidBrush fish = new SolidBrush(Color.FromArgb(alpha, 242, 134, 122)))
            {
                g.FillEllipse(fish, cx - 3.6f, groundY - 6.8f, 5.8f, 3.4f);
                PointF[] tail = new PointF[]
                {
                    new PointF(cx + 1.8f, groundY - 5.1f),
                    new PointF(cx + 4.4f, groundY - 6.8f),
                    new PointF(cx + 4.4f, groundY - 3.4f)
                };
                g.FillPolygon(fish, tail);
            }

            g.Restore(st);
        }
    }
}
