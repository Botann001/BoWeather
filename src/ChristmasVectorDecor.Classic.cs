using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather
{
    /// <summary>
    /// Vector redraws of the original 16 decorations, in the same glossy cartoon
    /// style as the newer vector items. Same local ~50x50 design box centred on (0,0).
    /// </summary>
    public static partial class ChristmasVectorDecor
    {
        private static bool IsClassic(string id)
        {
            switch (id)
            {
                case "lights": case "candle": case "redbauble": case "goldbauble":
                case "star": case "wreath": case "stocking": case "candycane":
                case "gift": case "bells": case "gingerbread": case "holly":
                case "santahat": case "snowglobe": case "cocoa": case "boat":
                    return true;
            }
            return false;
        }

        private static void DrawClassic(Graphics g, string id, float animTick)
        {
            switch (id)
            {
                case "lights": DrawLightsIcon(g, animTick); break;
                case "candle": DrawCandle(g, animTick); break;
                case "redbauble": DrawBauble(g, true, animTick); break;
                case "goldbauble": DrawBauble(g, false, animTick); break;
                case "star": DrawStar(g); break;
                case "wreath": DrawWreath(g); break;
                case "stocking": DrawStocking(g); break;
                case "candycane": DrawCandyCane(g); break;
                case "gift": DrawGiftLocal(g, Color.FromArgb(220, 38, 38), Color.FromArgb(255, 205, 40), 1f); break;
                case "bells": DrawBells(g, animTick); break;
                case "gingerbread": DrawGingerbread(g); break;
                case "holly": DrawHolly(g); break;
                case "santahat": DrawSantaHat(g); break;
                case "snowglobe": DrawSnowGlobe(g, animTick); break;
                case "cocoa": DrawCocoa(g, animTick); break;
                case "boat": DrawBoat(g, animTick); break;
            }
        }

        /// <summary>Gift box in any box/ribbon colour, with fade alpha (0..1) for falling/fading gifts.</summary>
        public static void DrawGift(Graphics g, float cx, float cy, float w, float h, Color box, Color ribbon, float alpha)
        {
            float s = Math.Min(w, h) / DESIGN_SIZE;
            if (s <= 0.01f || alpha <= 0.01f) return;

            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(cx, cy);
                g.ScaleTransform(s, s);
                DrawGiftLocal(g, box, ribbon, Math.Min(1f, alpha));
            }
            finally
            {
                g.Restore(state);
            }
        }

        // ------------------------------------------------------------------
        // Shared helpers
        // ------------------------------------------------------------------

        private static int Clamp255(float v)
        {
            return v < 0f ? 0 : (v > 255f ? 255 : (int)v);
        }

        private static Color Lighten(Color c, float t)
        {
            return Color.FromArgb(c.A, Clamp255(c.R + (255 - c.R) * t), Clamp255(c.G + (255 - c.G) * t), Clamp255(c.B + (255 - c.B) * t));
        }

        private static Color Darken(Color c, float f)
        {
            return Color.FromArgb(c.A, Clamp255(c.R * f), Clamp255(c.G * f), Clamp255(c.B * f));
        }

        private static Color Fade(Color c, float alpha)
        {
            return Color.FromArgb(Clamp255(c.A * alpha), c.R, c.G, c.B);
        }

        private static Pen RoundPen(Color c, float width)
        {
            Pen p = new Pen(c, width);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        /// <summary>Sphere-like fill: light highlight up-left, fading to a dark edge.</summary>
        private static void GlossyEllipse(Graphics g, RectangleF r, Color light, Color dark)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(r);
                using (PathGradientBrush pg = new PathGradientBrush(p))
                {
                    pg.CenterPoint = new PointF(r.X + r.Width * 0.36f, r.Y + r.Height * 0.32f);
                    pg.CenterColor = light;
                    pg.SurroundColors = new Color[] { dark };
                    g.FillPath(pg, p);
                }
            }
        }

        private static void Glint(Graphics g, float x, float y, float w, float h, int alpha)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
            {
                g.FillEllipse(b, x, y, w, h);
            }
        }

        private static void Sparkle(Graphics g, float x, float y, float r, int alpha)
        {
            if (alpha <= 4 || r <= 0.2f) return;
            using (Pen sp = RoundPen(Color.FromArgb(Math.Min(255, alpha), 255, 255, 255), 1.2f))
            {
                g.DrawLine(sp, x - r, y, x + r, y);
                g.DrawLine(sp, x, y - r, x, y + r);
            }
        }

        private static void FillCylinder(Graphics g, RectangleF r, Color baseColor)
        {
            using (LinearGradientBrush b = new LinearGradientBrush(
                new PointF(r.Left - 0.5f, 0f), new PointF(r.Right + 0.5f, 0f), baseColor, baseColor))
            {
                ColorBlend cb = new ColorBlend(4);
                cb.Colors = new Color[] { Darken(baseColor, 0.78f), Lighten(baseColor, 0.35f), baseColor, Darken(baseColor, 0.6f) };
                cb.Positions = new float[] { 0f, 0.3f, 0.65f, 1f };
                b.InterpolationColors = cb;
                g.FillRectangle(b, r);
            }
        }

        private static void FillFlame(Graphics g, float baseY, float fh, float hw, Color inner, Color outer)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBezier(new PointF(0f, baseY - fh), new PointF(hw * 0.55f, baseY - fh * 0.55f), new PointF(hw * 1.15f, baseY - fh * 0.12f), new PointF(0f, baseY));
                p.AddBezier(new PointF(0f, baseY), new PointF(-hw * 1.15f, baseY - fh * 0.12f), new PointF(-hw * 0.55f, baseY - fh * 0.55f), new PointF(0f, baseY - fh));
                p.CloseFigure();
                using (PathGradientBrush pg = new PathGradientBrush(p))
                {
                    pg.CenterPoint = new PointF(0f, baseY - fh * 0.28f);
                    pg.CenterColor = inner;
                    pg.SurroundColors = new Color[] { outer };
                    g.FillPath(pg, p);
                }
            }
        }

        private static GraphicsPath CreateHollyLeafPath(float len)
        {
            float k = len / 22f;
            PointF[] pts = new PointF[]
            {
                new PointF(0f, 0f),
                new PointF(3f * k, -3.2f * k), new PointF(5.5f * k, -6f * k),
                new PointF(8f * k, -3.8f * k), new PointF(11f * k, -6.4f * k),
                new PointF(14f * k, -3.8f * k), new PointF(17f * k, -5.4f * k),
                new PointF(19.5f * k, -2.6f * k), new PointF(22f * k, 0f),
                new PointF(19.5f * k, 2.6f * k), new PointF(17f * k, 5.4f * k),
                new PointF(14f * k, 3.8f * k), new PointF(11f * k, 6.4f * k),
                new PointF(8f * k, 3.8f * k), new PointF(5.5f * k, 6f * k),
                new PointF(3f * k, 3.2f * k)
            };
            GraphicsPath p = new GraphicsPath();
            p.AddPolygon(pts);
            return p;
        }

        private static void DrawHollyLeaf(Graphics g, float x, float y, float angle, float len, Color light, Color dark)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            using (GraphicsPath leaf = CreateHollyLeafPath(len))
            {
                using (LinearGradientBrush lb = new LinearGradientBrush(new PointF(0f, -len * 0.3f), new PointF(len, len * 0.3f), light, dark))
                {
                    g.FillPath(lb, leaf);
                }
                using (Pen soft = RoundPen(dark, 1.1f))
                {
                    g.DrawPath(soft, leaf);
                }
            }
            using (Pen rib = RoundPen(Color.FromArgb(170, 170, 230, 160), 0.9f))
            {
                g.DrawLine(rib, len * 0.06f, 0f, len * 0.9f, 0f);
            }
            g.Restore(st);
        }

        private static void DrawBerry(Graphics g, float cx, float cy, float r)
        {
            GlossyEllipse(g, new RectangleF(cx - r, cy - r, r * 2f, r * 2f), Color.FromArgb(255, 255, 120, 120), Color.FromArgb(255, 165, 12, 28));
            Glint(g, cx - r * 0.55f, cy - r * 0.6f, r * 0.6f, r * 0.5f, 220);
        }

        private static void FillFluffyBand(Graphics g, RectangleF r)
        {
            using (LinearGradientBrush fb = new LinearGradientBrush(
                new PointF(0f, r.Top), new PointF(0f, r.Bottom + 2f),
                Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, 206, 220, 238)))
            {
                using (GraphicsPath band = VectorIcons.CreateRoundedRect(r, r.Height * 0.5f))
                {
                    g.FillPath(fb, band);
                }
                float step = 4.2f;
                for (float x = r.Left + 2.5f; x <= r.Right - 2.5f; x += step)
                {
                    g.FillEllipse(fb, x - 2.4f, r.Top - 1.4f, 4.8f, 4f);
                    g.FillEllipse(fb, x - 2.4f, r.Bottom - 2.8f, 4.8f, 4f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Decorations
        // ------------------------------------------------------------------

        private static PointF Bezier(PointF p0, PointF p1, PointF p2, PointF p3, float t)
        {
            float u = 1f - t;
            float a = u * u * u, b = 3f * u * u * t, c = 3f * u * t * t, d = t * t * t;
            return new PointF(a * p0.X + b * p1.X + c * p2.X + d * p3.X, a * p0.Y + b * p1.Y + c * p2.Y + d * p3.Y);
        }

        private static void DrawLightsIcon(Graphics g, float animTick)
        {
            g.TranslateTransform(0f, -2.5f);

            PointF p0 = new PointF(-23f, -10f), p1 = new PointF(-8f, 10f), p2 = new PointF(8f, 10f), p3 = new PointF(23f, -10f);
            using (Pen wire = RoundPen(Color.FromArgb(255, 32, 80, 44), 1.8f))
            {
                g.DrawBezier(wire, p0, p1, p2, p3);
            }

            Color[] cols = new Color[]
            {
                Color.FromArgb(255, 239, 68, 68),
                Color.FromArgb(255, 250, 190, 30),
                Color.FromArgb(255, 34, 197, 94),
                Color.FromArgb(255, 56, 160, 248),
                Color.FromArgb(255, 236, 72, 153)
            };
            for (int i = 0; i < cols.Length; i++)
            {
                PointF p = Bezier(p0, p1, p2, p3, 0.1f + i * 0.2f);
                float on = animTick >= 0f ? (float)(0.55 + 0.45 * Math.Sin(animTick * 3.0 + i * 1.7)) : 1f;

                ChristmasAssets.DrawSoftGlow(g, p.X, p.Y + 6.5f, 8.5f, cols[i], (int)(160 * on));
                using (SolidBrush sock = new SolidBrush(Color.FromArgb(255, 44, 96, 56)))
                {
                    g.FillRectangle(sock, p.X - 2f, p.Y - 0.8f, 4f, 3.6f);
                }
                GlossyEllipse(g, new RectangleF(p.X - 3.5f, p.Y + 2.2f, 7f, 9.2f), Lighten(cols[i], 0.5f * on + 0.1f), Darken(cols[i], 0.72f));
                Glint(g, p.X - 2.1f, p.Y + 3.6f, 2.2f, 3f, 220);
            }
        }

        private static void DrawCandle(Graphics g, float animTick)
        {
            g.TranslateTransform(0f, 2.5f);
            float flick = animTick >= 0f ? (float)(0.75 + 0.25 * Math.Sin(animTick * 6.5) * Math.Cos(animTick * 4.1)) : 0.9f;

            ChristmasAssets.DrawSoftGlow(g, 0f, -17f, 15f, Color.FromArgb(255, 200, 70), (int)(150 * flick));

            // Gold holder dish
            Color gold = Color.FromArgb(255, 236, 178, 40);
            using (GraphicsPath dish = new GraphicsPath())
            {
                dish.AddEllipse(-15f, 11.5f, 30f, 9f);
                using (LinearGradientBrush db = new LinearGradientBrush(new PointF(-15f, 0f), new PointF(15f, 0f), Lighten(gold, 0.45f), Darken(gold, 0.7f)))
                {
                    g.FillPath(db, dish);
                }
            }
            using (SolidBrush inner = new SolidBrush(Darken(gold, 0.8f)))
            {
                g.FillEllipse(inner, -10.5f, 12.5f, 21f, 5f);
            }

            // Red pillar
            FillCylinder(g, new RectangleF(-6.5f, -9f, 13f, 23f), Color.FromArgb(255, 220, 34, 48));

            // Melted wax top with drips
            using (SolidBrush wax = new SolidBrush(Color.FromArgb(255, 255, 246, 236)))
            {
                g.FillEllipse(wax, -6.5f, -11f, 13f, 4.5f);
                using (GraphicsPath d1 = VectorIcons.CreateRoundedRect(new RectangleF(-5.2f, -9.5f, 3f, 7f), 1.5f)) g.FillPath(wax, d1);
                using (GraphicsPath d2 = VectorIcons.CreateRoundedRect(new RectangleF(1.8f, -9.5f, 2.6f, 4.5f), 1.3f)) g.FillPath(wax, d2);
            }

            // Wick and flame
            using (Pen wick = RoundPen(Color.FromArgb(255, 60, 40, 30), 1.2f))
            {
                g.DrawLine(wick, 0f, -10f, 0f, -12.5f);
            }
            float fh = 12f * (0.88f + 0.12f * flick);
            FillFlame(g, -11.5f, fh, 4.2f, Color.FromArgb(255, 255, 248, 200), Color.FromArgb(255, 255, 140, 20));
            FillFlame(g, -12f, fh * 0.5f, 1.8f, Color.FromArgb(255, 255, 255, 255), Color.FromArgb(230, 255, 230, 140));

            // Holly at the foot of the candle
            Color leafL = Color.FromArgb(255, 60, 175, 80), leafD = Color.FromArgb(255, 22, 110, 48);
            DrawHollyLeaf(g, 6f, 13f, -20f, 10f, leafL, leafD);
            DrawHollyLeaf(g, -6f, 13f, 200f, 10f, leafL, leafD);
            DrawBerry(g, -1.6f, 13.2f, 2.1f);
            DrawBerry(g, 2.0f, 13.8f, 2.1f);
        }

        private static void DrawBauble(Graphics g, bool red, float animTick)
        {
            g.TranslateTransform(0f, 3f);

            Color light = red ? Color.FromArgb(255, 255, 125, 125) : Color.FromArgb(255, 255, 244, 170);
            Color mid = red ? Color.FromArgb(255, 222, 30, 46) : Color.FromArgb(255, 236, 172, 26);
            Color dark = red ? Color.FromArgb(255, 118, 8, 20) : Color.FromArgb(255, 140, 84, 6);
            Color bandCol = red ? Color.FromArgb(255, 255, 208, 70) : Color.FromArgb(255, 210, 32, 44);

            // Hanger loop and cap
            using (Pen loop = RoundPen(Color.FromArgb(255, 205, 165, 70), 1.4f))
            {
                g.DrawEllipse(loop, -2.5f, -25.5f, 5f, 5f);
            }
            using (LinearGradientBrush capB = new LinearGradientBrush(new PointF(-4.5f, 0f), new PointF(4.5f, 0f),
                Color.FromArgb(255, 255, 236, 150), Color.FromArgb(255, 176, 124, 20)))
            {
                using (GraphicsPath cap = VectorIcons.CreateRoundedRect(new RectangleF(-4.5f, -21.5f, 9f, 6.5f), 1.5f))
                {
                    g.FillPath(capB, cap);
                }
            }
            using (Pen rib = new Pen(Color.FromArgb(150, 150, 100, 15), 0.7f))
            {
                for (float x = -2.6f; x <= 2.7f; x += 1.8f) g.DrawLine(rib, x, -21f, x, -15.5f);
            }

            // Glass sphere
            using (GraphicsPath sp = new GraphicsPath())
            {
                sp.AddEllipse(-17f, -17f, 34f, 34f);
                using (PathGradientBrush pg = new PathGradientBrush(sp))
                {
                    pg.CenterPoint = new PointF(-6f, -8f);
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new Color[] { dark, mid, light };
                    cb.Positions = new float[] { 0f, 0.55f, 1f };
                    pg.InterpolationColors = cb;
                    g.FillPath(pg, sp);
                }

                // Decorative band clipped to the sphere
                Region oldClip = g.Clip;
                g.SetClip(sp, CombineMode.Intersect);
                using (Pen bandPen = new Pen(bandCol, 1.8f))
                {
                    g.DrawArc(bandPen, -18f, -8f, 36f, 9f, 0, 180);
                    g.DrawArc(bandPen, -18f, -1.5f, 36f, 9f, 0, 180);
                }
                using (SolidBrush dot = new SolidBrush(red ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 255, 250, 235)))
                {
                    for (int k = 0; k < 6; k++)
                    {
                        double a = (18 + k * 28.8) * Math.PI / 180.0;
                        float dx = (float)(Math.Cos(a) * 17f);
                        float dy = -0.25f + (float)(Math.Sin(a) * 4.5f) + 3.25f;
                        g.FillEllipse(dot, dx - 1.3f, dy - 1.3f, 2.6f, 2.6f);
                    }
                }
                g.Clip = oldClip;
                oldClip.Dispose();
            }

            // Reflections
            using (Pen rimLight = new Pen(Color.FromArgb(80, 255, 255, 255), 1.4f))
            {
                g.DrawArc(rimLight, -14.5f, -14.5f, 29f, 29f, 25, 110);
            }
            Glint(g, -11.5f, -11.5f, 9f, 6f, 200);
            Glint(g, -4f, -13.5f, 2.4f, 2.4f, 210);

            float tw = animTick >= 0f ? (float)(0.5 + 0.5 * Math.Sin(animTick * 2.4)) : 0.8f;
            if (tw > 0.35f) Sparkle(g, -8f, -9f, 4f * tw, (int)(230 * tw));
        }

        private static void DrawStar(Graphics g)
        {
            g.TranslateTransform(0f, 1.5f);

            float ro = 22.5f, ri = 10f;
            PointF[] outer = new PointF[5];
            PointF[] inner = new PointF[5];
            PointF[] outline = new PointF[10];
            for (int i = 0; i < 5; i++)
            {
                double ao = -Math.PI / 2.0 + i * 2.0 * Math.PI / 5.0;
                double ai = ao + Math.PI / 5.0;
                outer[i] = new PointF((float)(Math.Cos(ao) * ro), (float)(Math.Sin(ao) * ro));
                inner[i] = new PointF((float)(Math.Cos(ai) * ri), (float)(Math.Sin(ai) * ri));
                outline[i * 2] = outer[i];
                outline[i * 2 + 1] = inner[i];
            }

            Color rim = Color.FromArgb(255, 214, 140, 18);
            using (Pen rimPen = RoundPen(rim, 3.2f))
            {
                g.DrawPolygon(rimPen, outline);
            }

            PointF c = new PointF(0f, 0f);
            using (SolidBrush lightB = new SolidBrush(Color.FromArgb(255, 255, 236, 120)))
            using (SolidBrush darkB = new SolidBrush(Color.FromArgb(255, 245, 178, 34)))
            {
                for (int i = 0; i < 5; i++)
                {
                    int prev = (i + 4) % 5;
                    g.FillPolygon(lightB, new PointF[] { c, outer[i], inner[prev] });
                    g.FillPolygon(darkB, new PointF[] { c, outer[i], inner[i] });
                }
            }

            ChristmasAssets.DrawSoftGlow(g, -2f, -3f, 9f, Color.White, 120);
            Glint(g, -6.5f, -9f, 3.2f, 2.4f, 210);
        }

        private static void DrawWreath(Graphics g)
        {
            g.TranslateTransform(0f, -1.5f);

            using (Pen ringPen = new Pen(Color.FromArgb(255, 20, 92, 44), 9f))
            {
                g.DrawEllipse(ringPen, -15f, -15f, 30f, 30f);
            }

            Color[] greens = new Color[]
            {
                Color.FromArgb(255, 40, 150, 66),
                Color.FromArgb(255, 26, 120, 52),
                Color.FromArgb(255, 64, 178, 84)
            };
            for (int layer = 0; layer < 2; layer++)
            {
                float rad = layer == 0 ? 17.5f : 12.5f;
                for (int i = 0; i < 14; i++)
                {
                    GraphicsState st = g.Save();
                    g.RotateTransform(i * (360f / 14f) + layer * 12.8f);
                    g.TranslateTransform(0f, -rad);
                    g.RotateTransform(layer == 0 ? 35f : -35f);
                    using (SolidBrush lb = new SolidBrush(greens[(i + layer) % 3]))
                    {
                        g.FillEllipse(lb, -5.5f, -2.6f, 11f, 5.2f);
                    }
                    using (Pen vein = new Pen(Color.FromArgb(90, 200, 255, 200), 0.7f))
                    {
                        g.DrawLine(vein, -4f, 0f, 4f, 0f);
                    }
                    g.Restore(st);
                }
            }

            // Gold baubles and berry clusters around the ring
            float[] baubleAngles = new float[] { 40f, 150f, 300f };
            foreach (float a in baubleAngles)
            {
                double r = a * Math.PI / 180.0;
                float x = (float)(Math.Cos(r) * 15f), y = (float)(Math.Sin(r) * 15f);
                GlossyEllipse(g, new RectangleF(x - 2.8f, y - 2.8f, 5.6f, 5.6f), Color.FromArgb(255, 255, 244, 170), Color.FromArgb(255, 176, 116, 10));
            }
            float[] berryAngles = new float[] { 200f, 245f, 350f, 100f };
            foreach (float a in berryAngles)
            {
                double r = a * Math.PI / 180.0;
                float x = (float)(Math.Cos(r) * 15f), y = (float)(Math.Sin(r) * 15f);
                DrawBerry(g, x - 1.6f, y, 1.9f);
                DrawBerry(g, x + 1.6f, y + 0.6f, 1.9f);
                DrawBerry(g, x, y - 2f, 1.9f);
            }

            // Red bow at the bottom
            Color bowL = Color.FromArgb(255, 255, 100, 105), bowD = Color.FromArgb(255, 165, 14, 30);
            using (SolidBrush tail = new SolidBrush(Color.FromArgb(255, 196, 22, 38)))
            {
                g.FillPolygon(tail, new PointF[] { new PointF(-1.5f, 16f), new PointF(-7.5f, 24.5f), new PointF(-4f, 24f), new PointF(-2.5f, 25.5f), new PointF(1f, 17f) });
                g.FillPolygon(tail, new PointF[] { new PointF(1.5f, 16f), new PointF(7.5f, 24.5f), new PointF(4f, 24f), new PointF(2.5f, 25.5f), new PointF(-1f, 17f) });
            }
            for (int side = -1; side <= 1; side += 2)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(side * 5.5f, 15f);
                g.RotateTransform(side * 22f);
                GlossyEllipse(g, new RectangleF(-6f, -4f, 12f, 8f), bowL, bowD);
                g.Restore(st);
            }
            GlossyEllipse(g, new RectangleF(-3f, 12.3f, 6f, 5.6f), bowL, bowD);
        }

        private static void DrawStocking(Graphics g)
        {
            g.TranslateTransform(-1.5f, 2f);

            using (GraphicsPath sock = new GraphicsPath())
            {
                sock.AddLine(-10f, -12f, 5f, -12f);
                sock.AddLine(5f, -12f, 5f, 4f);
                sock.AddBezier(new PointF(5f, 4f), new PointF(9f, 5f), new PointF(16f, 8f), new PointF(16f, 13f));
                sock.AddBezier(new PointF(16f, 13f), new PointF(16f, 19f), new PointF(8f, 21f), new PointF(0f, 20f));
                sock.AddBezier(new PointF(0f, 20f), new PointF(-7f, 19f), new PointF(-10.5f, 15f), new PointF(-10.5f, 9f));
                sock.CloseFigure();

                using (LinearGradientBrush body = new LinearGradientBrush(new PointF(-10f, -12f), new PointF(16f, 20f),
                    Color.FromArgb(255, 240, 56, 66), Color.FromArgb(255, 150, 14, 28)))
                {
                    g.FillPath(body, sock);
                }

                // Green heel and toe, plus a knit stripe, clipped to the sock
                Region oldClip = g.Clip;
                g.SetClip(sock, CombineMode.Intersect);
                using (SolidBrush patch = new SolidBrush(Color.FromArgb(255, 30, 140, 60)))
                {
                    g.FillEllipse(patch, -16f, 9f, 12f, 14f);
                    g.FillEllipse(patch, 8f, 6f, 13f, 16f);
                }
                using (SolidBrush stripe = new SolidBrush(Color.FromArgb(255, 255, 250, 245)))
                {
                    g.FillRectangle(stripe, -11f, -4f, 17f, 2.4f);
                }
                using (SolidBrush stripe2 = new SolidBrush(Color.FromArgb(255, 30, 140, 60)))
                {
                    g.FillRectangle(stripe2, -11f, -1.6f, 17f, 1.6f);
                }
                g.Clip = oldClip;
                oldClip.Dispose();

                using (Pen rim = RoundPen(Color.FromArgb(140, 110, 8, 20), 1f))
                {
                    g.DrawPath(rim, sock);
                }
            }

            // Little snowflake motif
            using (Pen flake = RoundPen(Color.FromArgb(235, 255, 255, 255), 1f))
            {
                for (int i = 0; i < 3; i++)
                {
                    double a = i * Math.PI / 3.0;
                    float dx = (float)(Math.Cos(a) * 3.2f), dy = (float)(Math.Sin(a) * 3.2f);
                    g.DrawLine(flake, -2.5f - dx, 8f - dy, -2.5f + dx, 8f + dy);
                }
            }

            // Hanging loop and fluffy cuff
            using (Pen loop = RoundPen(Color.FromArgb(255, 214, 160, 40), 1.5f))
            {
                g.DrawArc(loop, -14.5f, -26f, 6f, 8f, 90, 270);
            }
            FillFluffyBand(g, new RectangleF(-13f, -21f, 21f, 9.5f));
        }

        private static void DrawCandyCane(Graphics g)
        {
            g.TranslateTransform(-4f, -3f);

            using (GraphicsPath cane = new GraphicsPath())
            {
                cane.AddLine(-4f, 22f, -4f, -8f);
                cane.AddArc(-4f, -16f, 16f, 16f, 180f, 180f);
                cane.AddLine(12f, -8f, 12f, -4f);

                using (Pen rim = RoundPen(Color.FromArgb(170, 150, 20, 32), 9f))
                {
                    g.DrawPath(rim, cane);
                }
                using (Pen white = RoundPen(Color.FromArgb(255, 255, 250, 248), 7.4f))
                {
                    g.DrawPath(white, cane);
                }
                using (Pen stripes = new Pen(Color.FromArgb(255, 226, 32, 46), 7.4f))
                {
                    stripes.DashPattern = new float[] { 0.8f, 0.8f };
                    g.DrawPath(stripes, cane);
                }

                GraphicsState st = g.Save();
                g.TranslateTransform(-1.6f, -0.8f);
                using (Pen shine = RoundPen(Color.FromArgb(150, 255, 255, 255), 1.6f))
                {
                    g.DrawPath(shine, cane);
                }
                g.Restore(st);
            }

            // Green satin bow
            Color bowL = Color.FromArgb(255, 110, 210, 120), bowD = Color.FromArgb(255, 20, 110, 46);
            using (SolidBrush tail = new SolidBrush(Color.FromArgb(255, 30, 135, 58)))
            {
                g.FillPolygon(tail, new PointF[] { new PointF(-4.5f, 7f), new PointF(-9f, 14f), new PointF(-6f, 13.5f), new PointF(-3f, 8f) });
                g.FillPolygon(tail, new PointF[] { new PointF(-3.5f, 7f), new PointF(1f, 14f), new PointF(-2f, 13.5f), new PointF(-5f, 8f) });
            }
            for (int side = -1; side <= 1; side += 2)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(-4f + side * 4.5f, 5.5f);
                g.RotateTransform(side * 20f);
                GlossyEllipse(g, new RectangleF(-4.5f, -3f, 9f, 6f), bowL, bowD);
                g.Restore(st);
            }
            GlossyEllipse(g, new RectangleF(-6.3f, 3.3f, 4.6f, 4.4f), bowL, bowD);
        }

        private static void DrawGiftLocal(Graphics g, Color box, Color ribbon, float alpha)
        {
            g.TranslateTransform(0f, 1.5f);

            Color boxL = Fade(Lighten(box, 0.28f), alpha);
            Color boxD = Fade(Darken(box, 0.7f), alpha);
            Color ribL = Fade(Lighten(ribbon, 0.35f), alpha);
            Color ribD = Fade(Darken(ribbon, 0.72f), alpha);
            Color rimC = Fade(Color.FromArgb(110, Darken(box, 0.45f)), alpha);

            // Body
            RectangleF body = new RectangleF(-19f, -6f, 38f, 26f);
            using (GraphicsPath bp = VectorIcons.CreateRoundedRect(body, 2.5f))
            {
                using (LinearGradientBrush bb = new LinearGradientBrush(new PointF(-19f, -6f), new PointF(19f, 20f), boxL, boxD))
                {
                    g.FillPath(bb, bp);
                }
                using (Pen rp = new Pen(rimC, 0.9f)) g.DrawPath(rp, bp);
            }
            using (SolidBrush underLid = new SolidBrush(Fade(Color.FromArgb(45, 0, 0, 0), alpha)))
            {
                g.FillRectangle(underLid, -19f, -6f, 38f, 3f);
            }

            // Vertical ribbon on body
            using (LinearGradientBrush rb = new LinearGradientBrush(new PointF(-3.5f, 0f), new PointF(3.5f, 0f), ribL, ribD))
            {
                g.FillRectangle(rb, -3.5f, -6f, 7f, 26f);
            }

            // Lid
            RectangleF lid = new RectangleF(-21f, -13f, 42f, 8f);
            using (GraphicsPath lp = VectorIcons.CreateRoundedRect(lid, 2.5f))
            {
                using (LinearGradientBrush lb = new LinearGradientBrush(new PointF(0f, -13f), new PointF(0f, -5f), Fade(Lighten(box, 0.4f), alpha), Fade(box, alpha)))
                {
                    g.FillPath(lb, lp);
                }
                using (LinearGradientBrush rb = new LinearGradientBrush(new PointF(-3.5f, 0f), new PointF(3.5f, 0f), ribL, ribD))
                {
                    g.FillRectangle(rb, -3.5f, -13f, 7f, 8f);
                }
                using (Pen rp = new Pen(rimC, 0.9f)) g.DrawPath(rp, lp);
            }
            using (SolidBrush shine = new SolidBrush(Fade(Color.FromArgb(90, 255, 255, 255), alpha)))
            {
                g.FillRectangle(shine, -19f, -12f, 12f, 2f);
            }

            // Bow
            using (SolidBrush tail = new SolidBrush(Fade(ribbon, alpha)))
            {
                g.FillPolygon(tail, new PointF[] { new PointF(-1.5f, -15f), new PointF(-8f, -8.5f), new PointF(-4.5f, -8f), new PointF(0.5f, -13.5f) });
                g.FillPolygon(tail, new PointF[] { new PointF(1.5f, -15f), new PointF(8f, -8.5f), new PointF(4.5f, -8f), new PointF(-0.5f, -13.5f) });
            }
            for (int side = -1; side <= 1; side += 2)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(side * 6.5f, -17.5f);
                g.RotateTransform(side * 20f);
                GlossyEllipse(g, new RectangleF(-7f, -4.5f, 14f, 9f), ribL, ribD);
                using (SolidBrush hole = new SolidBrush(Fade(Darken(ribbon, 0.55f), alpha)))
                {
                    g.FillEllipse(hole, -3.5f + side * 0.5f, -1.8f, 6f, 3.6f);
                }
                g.Restore(st);
            }
            GlossyEllipse(g, new RectangleF(-3.5f, -20f, 7f, 6.5f), ribL, ribD);
        }

        private static GraphicsPath CreateBellPath()
        {
            GraphicsPath p = new GraphicsPath();
            p.AddLine(-2.5f, -11f, -2.5f, -11f);
            p.AddBezier(new PointF(-2.5f, -11f), new PointF(-8f, -10f), new PointF(-7f, 0f), new PointF(-9f, 6f));
            p.AddLine(-9f, 6f, -10.5f, 9f);
            p.AddLine(-10.5f, 9f, 10.5f, 9f);
            p.AddLine(10.5f, 9f, 9f, 6f);
            p.AddBezier(new PointF(9f, 6f), new PointF(7f, 0f), new PointF(8f, -10f), new PointF(2.5f, -11f));
            p.CloseFigure();
            return p;
        }

        private static void DrawOneBell(Graphics g, float x, float y, float angle)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);

            Color gold = Color.FromArgb(255, 238, 180, 36);
            using (GraphicsPath bell = CreateBellPath())
            {
                using (LinearGradientBrush bb = new LinearGradientBrush(new PointF(-10.5f, 0f), new PointF(10.5f, 0f), gold, gold))
                {
                    ColorBlend cb = new ColorBlend(4);
                    cb.Colors = new Color[] { Darken(gold, 0.75f), Lighten(gold, 0.55f), gold, Darken(gold, 0.6f) };
                    cb.Positions = new float[] { 0f, 0.32f, 0.62f, 1f };
                    bb.InterpolationColors = cb;
                    g.FillPath(bb, bell);
                }
                using (Pen rim = RoundPen(Color.FromArgb(150, 150, 95, 10), 0.8f)) g.DrawPath(rim, bell);
            }
            using (SolidBrush mouth = new SolidBrush(Color.FromArgb(255, 130, 80, 10)))
            {
                g.FillEllipse(mouth, -9.5f, 7.5f, 19f, 3.2f);
            }
            GlossyEllipse(g, new RectangleF(-2.6f, 8.5f, 5.2f, 5.2f), Color.FromArgb(255, 255, 230, 130), Color.FromArgb(255, 160, 100, 10));
            using (Pen shine = RoundPen(Color.FromArgb(160, 255, 255, 255), 1.4f))
            {
                g.DrawBezier(shine, new PointF(-3.5f, -8.5f), new PointF(-5.5f, -6f), new PointF(-5.2f, -1f), new PointF(-6.8f, 4f));
            }
            g.Restore(st);
        }

        private static void DrawBells(Graphics g, float animTick)
        {
            g.TranslateTransform(0f, 0.5f);
            float swing = animTick >= 0f ? (float)(Math.Sin(animTick * 2.6) * 7.0) : 0f;

            // Holly behind the bow
            Color leafL = Color.FromArgb(255, 60, 175, 80), leafD = Color.FromArgb(255, 22, 110, 48);
            DrawHollyLeaf(g, 1f, -12f, -35f, 13f, leafL, leafD);
            DrawHollyLeaf(g, -1f, -12f, 215f, 13f, leafL, leafD);

            DrawOneBell(g, -8.5f, 4f, -16f + swing);
            DrawOneBell(g, 8.5f, 4f, 16f + swing);

            // Red ribbon and bow joining the bells
            Color bowL = Color.FromArgb(255, 255, 100, 105), bowD = Color.FromArgb(255, 165, 14, 30);
            using (Pen strand = RoundPen(Color.FromArgb(255, 205, 26, 42), 1.6f))
            {
                g.DrawLine(strand, 0f, -10f, -6f, -7f);
                g.DrawLine(strand, 0f, -10f, 6f, -7f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                GraphicsState st = g.Save();
                g.TranslateTransform(side * 5f, -12.5f);
                g.RotateTransform(side * 18f);
                GlossyEllipse(g, new RectangleF(-5.5f, -3.6f, 11f, 7.2f), bowL, bowD);
                g.Restore(st);
            }
            GlossyEllipse(g, new RectangleF(-2.8f, -15f, 5.6f, 5.4f), bowL, bowD);
            DrawBerry(g, 0f, -17.5f, 1.8f);
        }

        private static GraphicsPath CreateLegPath(float x, float y, float angle)
        {
            GraphicsPath leg = VectorIcons.CreateRoundedRect(new RectangleF(-4.5f, 0f, 9f, 14f), 4.5f);
            using (Matrix m = new Matrix())
            {
                m.Translate(x, y);
                m.Rotate(angle);
                leg.Transform(m);
            }
            return leg;
        }

        private static void DrawGingerbread(Graphics g)
        {
            g.TranslateTransform(0f, 1f);

            GraphicsPath[] parts = new GraphicsPath[5];
            parts[0] = new GraphicsPath();
            parts[0].AddEllipse(-8.5f, -23f, 17f, 16f);
            parts[1] = VectorIcons.CreateRoundedRect(new RectangleF(-8f, -9.5f, 16f, 19f), 6f);
            parts[2] = VectorIcons.CreateRoundedRect(new RectangleF(-19f, -7.5f, 38f, 8.5f), 4.25f);
            parts[3] = CreateLegPath(-4.5f, 6.5f, 18f);
            parts[4] = CreateLegPath(4.5f, 6.5f, -18f);

            try
            {
                using (Pen outline = RoundPen(Color.FromArgb(255, 125, 68, 26), 2.4f))
                {
                    foreach (GraphicsPath p in parts) g.DrawPath(outline, p);
                }
                using (LinearGradientBrush cookie = new LinearGradientBrush(new PointF(-15f, -22f), new PointF(15f, 22f),
                    Color.FromArgb(255, 222, 150, 78), Color.FromArgb(255, 172, 100, 42)))
                {
                    foreach (GraphicsPath p in parts) g.FillPath(cookie, p);
                }
            }
            finally
            {
                foreach (GraphicsPath p in parts) p.Dispose();
            }

            // Icing zigzags on wrists and ankles
            using (Pen icing = RoundPen(Color.FromArgb(255, 255, 255, 255), 1.3f))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 15f;
                    g.DrawLines(icing, new PointF[] {
                        new PointF(x, -6.5f), new PointF(x + side * 1.2f, -5f), new PointF(x, -3.5f),
                        new PointF(x + side * 1.2f, -2f), new PointF(x, -0.5f) });

                    GraphicsState st = g.Save();
                    g.TranslateTransform(side * 4.5f, 6.5f);
                    g.RotateTransform(-side * 18f);
                    g.DrawLines(icing, new PointF[] {
                        new PointF(-3.5f, 10f), new PointF(-1.75f, 11.2f), new PointF(0f, 10f),
                        new PointF(1.75f, 11.2f), new PointF(3.5f, 10f) });
                    g.Restore(st);
                }
                g.DrawArc(icing, -3.5f, -16.5f, 7f, 5f, 20, 140);
            }

            // Face
            using (SolidBrush eye = new SolidBrush(Color.FromArgb(255, 70, 34, 14)))
            {
                g.FillEllipse(eye, -4.5f, -18.5f, 2.8f, 3.2f);
                g.FillEllipse(eye, 1.7f, -18.5f, 2.8f, 3.2f);
            }
            Glint(g, -3.9f, -18f, 1f, 1f, 230);
            Glint(g, 2.3f, -18f, 1f, 1f, 230);
            using (SolidBrush cheek = new SolidBrush(Color.FromArgb(110, 255, 120, 120)))
            {
                g.FillEllipse(cheek, -7f, -15f, 3.4f, 2.4f);
                g.FillEllipse(cheek, 3.6f, -15f, 3.4f, 2.4f);
            }

            // Red bow tie
            using (SolidBrush tie = new SolidBrush(Color.FromArgb(255, 220, 34, 48)))
            {
                g.FillPolygon(tie, new PointF[] { new PointF(-4.5f, -10.5f), new PointF(0f, -8.3f), new PointF(-4.5f, -6f) });
                g.FillPolygon(tie, new PointF[] { new PointF(4.5f, -10.5f), new PointF(0f, -8.3f), new PointF(4.5f, -6f) });
            }
            DrawBerry(g, 0f, -8.3f, 1.4f);

            // Gumdrop buttons
            GlossyEllipse(g, new RectangleF(-1.9f, -3.8f, 3.8f, 3.8f), Color.FromArgb(255, 140, 230, 150), Color.FromArgb(255, 20, 130, 50));
            GlossyEllipse(g, new RectangleF(-1.9f, 1.2f, 3.8f, 3.8f), Color.FromArgb(255, 255, 140, 140), Color.FromArgb(255, 190, 20, 36));
        }

        private static void DrawHolly(Graphics g)
        {
            g.TranslateTransform(0f, 3.5f);

            Color leafL = Color.FromArgb(255, 70, 185, 90), leafD = Color.FromArgb(255, 20, 104, 46);
            DrawHollyLeaf(g, 1f, -1f, -72f, 20f, Darken(leafL, 0.85f), Darken(leafD, 0.85f));
            DrawHollyLeaf(g, 1.5f, 0f, 28f, 22f, leafL, leafD);
            DrawHollyLeaf(g, -1.5f, 0f, 152f, 22f, leafL, leafD);

            DrawBerry(g, -3.8f, -3f, 4.3f);
            DrawBerry(g, 3.8f, -3.6f, 4.3f);
            DrawBerry(g, 0f, 2.6f, 4.3f);
        }

        private static void DrawSantaHat(Graphics g)
        {
            g.TranslateTransform(-2f, 2f);

            using (GraphicsPath hat = new GraphicsPath())
            {
                hat.AddLine(-15f, 8f, -15f, 8f);
                hat.AddBezier(new PointF(-15f, 8f), new PointF(-14f, -6f), new PointF(-6f, -20f), new PointF(8f, -19f));
                hat.AddBezier(new PointF(8f, -19f), new PointF(14f, -18f), new PointF(18f, -12f), new PointF(17f, -5f));
                hat.AddBezier(new PointF(17f, -5f), new PointF(14f, -10f), new PointF(10f, -13f), new PointF(6f, -11f));
                hat.AddBezier(new PointF(6f, -11f), new PointF(10f, -4f), new PointF(14f, 2f), new PointF(15f, 8f));
                hat.CloseFigure();

                using (LinearGradientBrush hb = new LinearGradientBrush(new PointF(-15f, -20f), new PointF(17f, 8f),
                    Color.FromArgb(255, 246, 64, 72), Color.FromArgb(255, 156, 14, 28)))
                {
                    g.FillPath(hb, hat);
                }
                using (Pen rim = RoundPen(Color.FromArgb(150, 120, 8, 20), 1f)) g.DrawPath(rim, hat);
            }
            using (Pen crease = RoundPen(Color.FromArgb(120, 110, 6, 18), 1.3f))
            {
                g.DrawBezier(crease, new PointF(6f, -11f), new PointF(2f, -12f), new PointF(-2f, -8f), new PointF(-5f, -2f));
            }
            using (Pen shine = RoundPen(Color.FromArgb(90, 255, 255, 255), 1.6f))
            {
                g.DrawBezier(shine, new PointF(-11f, 3f), new PointF(-10f, -5f), new PointF(-6f, -12f), new PointF(1f, -16f));
            }

            FillFluffyBand(g, new RectangleF(-19f, 5f, 38f, 10.5f));

            // Pom-pom
            GlossyEllipse(g, new RectangleF(11f, -11f, 12f, 12f), Color.White, Color.FromArgb(255, 200, 216, 236));
            using (SolidBrush fluff = new SolidBrush(Color.FromArgb(255, 246, 250, 255)))
            {
                g.FillEllipse(fluff, 10.5f, -8f, 4f, 4f);
                g.FillEllipse(fluff, 15f, -12f, 4f, 4f);
                g.FillEllipse(fluff, 19.5f, -7.5f, 4f, 4f);
            }
        }

        private static void DrawSnowGlobe(Graphics g, float animTick)
        {
            g.TranslateTransform(0f, -0.5f);

            // Wooden base with gold trim
            PointF[] basePts = new PointF[] { new PointF(-13f, 9f), new PointF(13f, 9f), new PointF(16f, 21f), new PointF(-16f, 21f) };
            using (LinearGradientBrush wood = new LinearGradientBrush(new PointF(-16f, 0f), new PointF(16f, 0f),
                Color.FromArgb(255, 184, 106, 52), Color.FromArgb(255, 104, 52, 22)))
            {
                g.FillPolygon(wood, basePts);
                using (Pen soft = RoundPen(Color.FromArgb(255, 130, 70, 32), 1.5f)) g.DrawPolygon(soft, basePts);
            }
            using (LinearGradientBrush trim = new LinearGradientBrush(new PointF(-15f, 0f), new PointF(15f, 0f),
                Color.FromArgb(255, 255, 230, 120), Color.FromArgb(255, 190, 130, 20)))
            {
                g.FillRectangle(trim, -14.5f, 13f, 29f, 2.6f);
            }

            // Glass dome contents
            using (GraphicsPath dome = new GraphicsPath())
            {
                dome.AddEllipse(-15f, -20f, 30f, 30f);
                using (LinearGradientBrush sky = new LinearGradientBrush(new PointF(0f, -20f), new PointF(0f, 10f),
                    Color.FromArgb(235, 120, 180, 245), Color.FromArgb(235, 215, 236, 255)))
                {
                    g.FillPath(sky, dome);
                }

                Region oldClip = g.Clip;
                g.SetClip(dome, CombineMode.Intersect);

                using (SolidBrush snow = new SolidBrush(Color.White))
                {
                    g.FillEllipse(snow, -19f, 1f, 38f, 14f);
                }

                // Little house
                using (SolidBrush wall = new SolidBrush(Color.FromArgb(255, 210, 40, 50)))
                {
                    g.FillRectangle(wall, 4f, -3.5f, 7f, 6f);
                }
                using (SolidBrush roof = new SolidBrush(Color.FromArgb(255, 250, 252, 255)))
                {
                    g.FillPolygon(roof, new PointF[] { new PointF(2.8f, -3.2f), new PointF(7.5f, -8f), new PointF(12.2f, -3.2f) });
                }
                using (SolidBrush window = new SolidBrush(Color.FromArgb(255, 255, 220, 110)))
                {
                    g.FillRectangle(window, 6.4f, -1.8f, 2.4f, 2.4f);
                }

                // Pine tree
                using (SolidBrush pine = new SolidBrush(Color.FromArgb(255, 30, 140, 64)))
                using (SolidBrush pineL = new SolidBrush(Color.FromArgb(255, 50, 170, 80)))
                {
                    g.FillPolygon(pine, new PointF[] { new PointF(-3f, -7f), new PointF(-9.5f, 1.5f), new PointF(3.5f, 1.5f) });
                    g.FillPolygon(pineL, new PointF[] { new PointF(-3f, -11f), new PointF(-8.5f, -3f), new PointF(2.5f, -3f) });
                    g.FillPolygon(pine, new PointF[] { new PointF(-3f, -14.5f), new PointF(-7f, -7.5f), new PointF(1f, -7.5f) });
                }
                using (SolidBrush trunk = new SolidBrush(Color.FromArgb(255, 120, 70, 30)))
                {
                    g.FillRectangle(trunk, -4f, 1.5f, 2f, 2.5f);
                }
                using (SolidBrush star = new SolidBrush(Color.FromArgb(255, 255, 215, 40)))
                {
                    g.FillEllipse(star, -4.3f, -16.5f, 2.6f, 2.6f);
                }

                // Falling snow
                using (SolidBrush flake = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                {
                    for (int k = 0; k < 8; k++)
                    {
                        float fx, fy;
                        if (animTick >= 0f)
                        {
                            float phase = animTick * (0.9f + k * 0.16f) + k * 1.3f;
                            fx = (float)Math.Sin(phase * 1.3f + k) * 11f;
                            fy = -18f + ((phase * 7f) % 20f);
                        }
                        else
                        {
                            fx = -10f + (k * 37 % 21);
                            fy = -17f + (k * 13 % 16);
                        }
                        float sz = (k % 2 == 0) ? 2.2f : 1.6f;
                        g.FillEllipse(flake, fx - sz * 0.5f, fy - sz * 0.5f, sz, sz);
                    }
                }

                g.Clip = oldClip;
                oldClip.Dispose();

                using (Pen glassRim = new Pen(Color.FromArgb(150, 235, 248, 255), 1.2f)) g.DrawPath(glassRim, dome);
            }
            using (Pen glare = RoundPen(Color.FromArgb(200, 255, 255, 255), 2f))
            {
                g.DrawArc(glare, -12f, -17f, 24f, 24f, 200, 55);
            }
            Glint(g, 6.5f, -15f, 3f, 3f, 200);
        }

        private static void DrawCocoa(Graphics g, float animTick)
        {
            g.TranslateTransform(-2.5f, 3.5f);

            // Steam
            for (int k = 0; k < 3; k++)
            {
                float t = animTick >= 0f ? ((animTick * 0.5f + k * 0.33f) % 1f) : 0.35f + k * 0.15f;
                int a = (int)(Math.Sin(t * Math.PI) * 150);
                float sx = -8f + k * 6f + (float)Math.Sin(t * 6.28f + k) * 1.5f;
                float sy = -17f - t * 9f;
                using (Pen steam = RoundPen(Color.FromArgb(Math.Max(0, a), 255, 255, 255), 1.4f))
                {
                    g.DrawBezier(steam, new PointF(sx, sy + 5f), new PointF(sx - 2.5f, sy + 2.5f), new PointF(sx + 2.5f, sy - 0.5f), new PointF(sx, sy - 3f));
                }
            }

            Color red = Color.FromArgb(255, 222, 36, 48);

            // Handle
            using (Pen handleOuter = new Pen(Darken(red, 0.72f), 4.6f))
            {
                g.DrawArc(handleOuter, 6f, -3f, 11f, 14f, -90, 180);
            }
            using (Pen handleInner = new Pen(Lighten(red, 0.25f), 1.8f))
            {
                g.DrawArc(handleInner, 6.4f, -2.6f, 10f, 13f, -80, 120);
            }

            // Mug body
            RectangleF body = new RectangleF(-13f, -8f, 22f, 25f);
            using (GraphicsPath mug = VectorIcons.CreateRoundedRect(body, 4f))
            {
                Region oldClip = g.Clip;
                g.SetClip(mug, CombineMode.Intersect);
                FillCylinder(g, body, red);
                g.Clip = oldClip;
                oldClip.Dispose();
            }

            // Snowflake motif
            using (Pen flake = RoundPen(Color.FromArgb(235, 255, 255, 255), 1.1f))
            {
                for (int i = 0; i < 3; i++)
                {
                    double a = i * Math.PI / 3.0 + Math.PI / 6.0;
                    float dx = (float)(Math.Cos(a) * 4f), dy = (float)(Math.Sin(a) * 4f);
                    g.DrawLine(flake, -2f - dx, 5f - dy, -2f + dx, 5f + dy);
                }
            }

            // Rim and cocoa
            using (SolidBrush rim = new SolidBrush(Lighten(red, 0.15f)))
            {
                g.FillEllipse(rim, -13f, -10.5f, 22f, 6f);
            }
            using (SolidBrush cocoa = new SolidBrush(Color.FromArgb(255, 112, 62, 30)))
            {
                g.FillEllipse(cocoa, -11.5f, -9.5f, 19f, 4f);
            }

            // Candy cane stirrer
            using (GraphicsPath stick = new GraphicsPath())
            {
                stick.AddLine(3f, -10f, 6.5f, -21f);
                stick.AddArc(6.5f - 0.6f, -25.5f, 6f, 6f, 200f, 200f);
                using (Pen w = RoundPen(Color.FromArgb(255, 255, 250, 248), 2.4f)) g.DrawPath(w, stick);
                using (Pen r = new Pen(Color.FromArgb(255, 226, 32, 46), 2.4f))
                {
                    r.DashPattern = new float[] { 0.9f, 0.9f };
                    g.DrawPath(r, stick);
                }
            }

            // Whipped cream with a marshmallow
            Color creamL = Color.White, creamD = Color.FromArgb(255, 214, 224, 238);
            GlossyEllipse(g, new RectangleF(-12f, -14f, 9.5f, 7.5f), creamL, creamD);
            GlossyEllipse(g, new RectangleF(-1.5f, -14f, 9.5f, 7.5f), creamL, creamD);
            GlossyEllipse(g, new RectangleF(-7.5f, -17.5f, 11f, 9.5f), creamL, creamD);
            using (SolidBrush mallow = new SolidBrush(Color.FromArgb(255, 255, 196, 214)))
            {
                using (GraphicsPath m = VectorIcons.CreateRoundedRect(new RectangleF(-10.5f, -12.5f, 4.2f, 3.6f), 1.2f)) g.FillPath(mallow, m);
            }
        }

        private static void DrawBoat(Graphics g, float animTick)
        {
            g.TranslateTransform(0f, 1f);

            float bob = animTick >= 0f ? (float)(Math.Sin(animTick * 1.8) * 1.2) : 0f;
            float rock = animTick >= 0f ? (float)(Math.Sin(animTick * 1.8 + 0.6) * 3.0) : 0f;

            // Water
            using (GraphicsPath water = new GraphicsPath())
            {
                water.AddBezier(new PointF(-24f, 15f), new PointF(-18f, 12f), new PointF(-14f, 18f), new PointF(-8f, 15f));
                water.AddBezier(new PointF(-8f, 15f), new PointF(-2f, 12f), new PointF(2f, 18f), new PointF(8f, 15f));
                water.AddBezier(new PointF(8f, 15f), new PointF(14f, 12f), new PointF(18f, 18f), new PointF(24f, 15f));
                water.AddLine(24f, 15f, 22f, 21f);
                water.AddLine(22f, 21f, -22f, 21f);
                water.CloseFigure();
                using (LinearGradientBrush wb = new LinearGradientBrush(new PointF(0f, 12f), new PointF(0f, 21f),
                    Color.FromArgb(230, 96, 176, 240), Color.FromArgb(200, 36, 104, 190)))
                {
                    g.FillPath(wb, water);
                }
            }

            GraphicsState st = g.Save();
            g.TranslateTransform(0f, bob);
            g.RotateTransform(rock);

            // Mast, sail and pennant
            using (Pen mast = RoundPen(Color.FromArgb(255, 150, 92, 44), 1.8f))
            {
                g.DrawLine(mast, 4f, 0f, 4f, -22f);
            }
            using (LinearGradientBrush sail = new LinearGradientBrush(new PointF(5f, -18f), new PointF(16f, -3f),
                Color.White, Color.FromArgb(255, 210, 224, 240)))
            {
                g.FillPolygon(sail, new PointF[] { new PointF(5f, -18f), new PointF(5f, -3f), new PointF(16f, -3f) });
            }
            using (SolidBrush flag = new SolidBrush(Color.FromArgb(255, 226, 32, 46)))
            {
                g.FillPolygon(flag, new PointF[] { new PointF(4.5f, -22f), new PointF(12.5f, -19.5f), new PointF(4.5f, -17f) });
            }

            // String of lights from the masthead
            Color[] bulbs = new Color[]
            {
                Color.FromArgb(255, 250, 200, 40), Color.FromArgb(255, 239, 68, 68),
                Color.FromArgb(255, 34, 197, 94), Color.FromArgb(255, 56, 160, 248)
            };
            using (Pen line = new Pen(Color.FromArgb(200, 40, 50, 60), 0.7f))
            {
                g.DrawLine(line, 4f, -21f, 21f, -1f);
                g.DrawLine(line, 4f, -21f, -21f, 1f);
            }
            for (int i = 1; i <= 4; i++)
            {
                float t = i / 5f;
                Color c = bulbs[i % bulbs.Length];
                float bx = 4f + (21f - 4f) * t, by = -21f + 20f * t;
                float ax = 4f + (-21f - 4f) * t, ay = -21f + 22f * t;
                using (SolidBrush b = new SolidBrush(c))
                {
                    g.FillEllipse(b, bx - 1.3f, by - 1.3f, 2.6f, 2.6f);
                    g.FillEllipse(b, ax - 1.3f, ay - 1.3f, 2.6f, 2.6f);
                }
            }

            // Christmas tree on deck
            using (SolidBrush pine = new SolidBrush(Color.FromArgb(255, 30, 140, 64)))
            using (SolidBrush pineL = new SolidBrush(Color.FromArgb(255, 50, 170, 80)))
            {
                g.FillPolygon(pine, new PointF[] { new PointF(-11f, -8f), new PointF(-19f, 0.5f), new PointF(-3f, 0.5f) });
                g.FillPolygon(pineL, new PointF[] { new PointF(-11f, -13f), new PointF(-17.5f, -4f), new PointF(-4.5f, -4f) });
                g.FillPolygon(pine, new PointF[] { new PointF(-11f, -17f), new PointF(-16f, -9f), new PointF(-6f, -9f) });
            }
            DrawBerry(g, -13.5f, -2.5f, 1.2f);
            DrawBerry(g, -8f, -6f, 1.2f);
            using (SolidBrush star = new SolidBrush(Color.FromArgb(255, 255, 215, 40)))
            {
                g.FillEllipse(star, -12.6f, -19.5f, 3.2f, 3.2f);
            }

            // Hull
            using (GraphicsPath hull = new GraphicsPath())
            {
                hull.AddLine(-22f, 1f, 22f, -1f);
                hull.AddBezier(new PointF(22f, -1f), new PointF(19f, 8f), new PointF(14f, 13f), new PointF(8f, 14f));
                hull.AddLine(8f, 14f, -14f, 14f);
                hull.AddBezier(new PointF(-14f, 14f), new PointF(-18f, 12f), new PointF(-21f, 7f), new PointF(-22f, 1f));
                hull.CloseFigure();

                using (LinearGradientBrush hb = new LinearGradientBrush(new PointF(0f, -1f), new PointF(0f, 14f),
                    Color.FromArgb(255, 240, 60, 70), Color.FromArgb(255, 150, 14, 28)))
                {
                    g.FillPath(hb, hull);
                }

                Region oldClip = g.Clip;
                g.SetClip(hull, CombineMode.Intersect);
                using (SolidBrush stripe = new SolidBrush(Color.FromArgb(255, 255, 250, 240)))
                {
                    g.FillRectangle(stripe, -23f, 4.5f, 46f, 2.4f);
                }
                g.Clip = oldClip;
                oldClip.Dispose();

                using (Pen rim = RoundPen(Color.FromArgb(150, 110, 8, 20), 0.9f)) g.DrawPath(rim, hull);
            }
            using (Pen rail = RoundPen(Color.FromArgb(255, 252, 244, 230), 1.6f))
            {
                g.DrawLine(rail, -22f, 1f, 22f, -1f);
            }
            for (int i = 0; i < 3; i++)
            {
                float px = -9f + i * 8f;
                using (SolidBrush glass = new SolidBrush(Color.FromArgb(255, 255, 226, 120)))
                {
                    g.FillEllipse(glass, px - 1.8f, 8.2f, 3.6f, 3.6f);
                }
                using (Pen ring = new Pen(Color.FromArgb(255, 214, 160, 40), 0.9f))
                {
                    g.DrawEllipse(ring, px - 1.8f, 8.2f, 3.6f, 3.6f);
                }
            }

            g.Restore(st);
        }
    }
}
