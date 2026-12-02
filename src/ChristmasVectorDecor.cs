using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather
{
    /// <summary>
    /// Vector-drawn decorations. Each shape is designed in a local ~50x50 box centred
    /// on (0,0) and scaled to fit the requested size, so the same code renders the
    /// picker tile icon and the scroll-resizable desktop item (sharp at any size).
    /// </summary>
    public static partial class ChristmasVectorDecor
    {
        private const float DESIGN_SIZE = 50f;

        public static bool Has(string id)
        {
            return id == "snowman" || id == "reindeer" || id == "snowflake" || id == "lantern" || IsClassic(id);
        }

        /// <param name="animTick">Animation clock in seconds; pass a negative value for a static (non-animated) pose.</param>
        public static bool Draw(Graphics g, string id, float cx, float cy, float w, float h, float animTick)
        {
            if (!Has(id)) return false;

            float s = Math.Min(w, h) / DESIGN_SIZE;
            if (s <= 0.01f) return true;

            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(cx, cy);
                g.ScaleTransform(s, s);

                switch (id)
                {
                    case "snowman": DrawSnowman(g); break;
                    case "reindeer": DrawReindeer(g, animTick); break;
                    case "snowflake": DrawSnowflake(g, animTick); break;
                    case "lantern": DrawLantern(g, animTick); break;
                    default: DrawClassic(g, id, animTick); break;
                }
            }
            finally
            {
                g.Restore(state);
            }
            return true;
        }

        private static void FillSnowBall(Graphics g, float x, float y, float bw, float bh)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddEllipse(x, y, bw, bh);
                using (PathGradientBrush pg = new PathGradientBrush(p))
                {
                    pg.CenterPoint = new PointF(x + bw * 0.38f, y + bh * 0.32f);
                    pg.CenterColor = Color.FromArgb(255, 255, 255, 255);
                    pg.SurroundColors = new Color[] { Color.FromArgb(255, 196, 218, 240) };
                    g.FillPath(pg, p);
                }
                using (Pen rim = new Pen(Color.FromArgb(90, 120, 150, 190), 0.8f))
                {
                    g.DrawPath(rim, p);
                }
            }
        }

        private static void DrawSnowman(Graphics g)
        {
            // Content spans y -29..24; shift so it is vertically centred.
            g.TranslateTransform(0f, 2.5f);

            // Stick arms (behind body)
            using (Pen arm = new Pen(Color.FromArgb(255, 120, 72, 36), 1.8f))
            {
                arm.StartCap = LineCap.Round;
                arm.EndCap = LineCap.Round;
                g.DrawLine(arm, -7f, -4f, -19f, -12f);
                g.DrawLine(arm, -15f, -9.5f, -17f, -15f);
                g.DrawLine(arm, 7f, -4f, 19f, -12f);
                g.DrawLine(arm, 15f, -9.5f, 20f, -8f);
            }

            FillSnowBall(g, -12f, 1f, 24f, 23f);   // bottom
            FillSnowBall(g, -9f, -12f, 18f, 17f);  // middle
            FillSnowBall(g, -7f, -21f, 14f, 13f);  // head

            // Coal buttons
            using (SolidBrush coal = new SolidBrush(Color.FromArgb(255, 40, 44, 52)))
            {
                g.FillEllipse(coal, -1.4f, -5.5f, 2.8f, 2.8f);
                g.FillEllipse(coal, -1.4f, -0.5f, 2.8f, 2.8f);
                g.FillEllipse(coal, -1.4f, 7f, 2.8f, 2.8f);
                // Eyes
                g.FillEllipse(coal, -4.2f, -17.5f, 2.4f, 2.4f);
                g.FillEllipse(coal, 1.8f, -17.5f, 2.4f, 2.4f);
                // Smile
                g.FillEllipse(coal, -3.4f, -11.6f, 1.3f, 1.3f);
                g.FillEllipse(coal, -1.2f, -10.9f, 1.3f, 1.3f);
                g.FillEllipse(coal, 1.0f, -11.6f, 1.3f, 1.3f);
            }

            // Carrot nose
            using (SolidBrush carrot = new SolidBrush(Color.FromArgb(255, 245, 130, 30)))
            {
                g.FillPolygon(carrot, new PointF[] { new PointF(-0.5f, -15.5f), new PointF(7f, -13.6f), new PointF(-0.5f, -12.6f) });
            }

            // Red knitted scarf with hanging tail
            using (LinearGradientBrush scarf = new LinearGradientBrush(
                new PointF(-8f, -10f), new PointF(8f, -6f),
                Color.FromArgb(255, 235, 45, 55), Color.FromArgb(255, 165, 20, 30)))
            {
                using (GraphicsPath band = VectorIcons.CreateRoundedRect(new RectangleF(-8.5f, -10f, 17f, 4f), 2f))
                {
                    g.FillPath(scarf, band);
                }
                g.FillPolygon(scarf, new PointF[] { new PointF(3f, -7f), new PointF(7.5f, -7f), new PointF(8.5f, 3f), new PointF(4.5f, 3f) });
            }
            using (Pen stripe = new Pen(Color.FromArgb(220, 255, 255, 255), 1f))
            {
                g.DrawLine(stripe, 4.2f, -2f, 8.0f, -2f);
                g.DrawLine(stripe, -5f, -10f, -5f, -6f);
                g.DrawLine(stripe, 0f, -10f, 0f, -6f);
            }

            // Top hat
            using (SolidBrush hat = new SolidBrush(Color.FromArgb(255, 32, 36, 46)))
            {
                using (GraphicsPath brim = VectorIcons.CreateRoundedRect(new RectangleF(-9.5f, -21.5f, 19f, 3f), 1.5f))
                {
                    g.FillPath(hat, brim);
                }
                g.FillRectangle(hat, -5.5f, -29f, 11f, 8f);
            }
            using (SolidBrush band = new SolidBrush(Color.FromArgb(255, 220, 38, 38)))
            {
                g.FillRectangle(band, -5.5f, -24f, 11f, 2.2f);
            }
            using (SolidBrush berry = new SolidBrush(Color.FromArgb(255, 34, 160, 68)))
            {
                g.FillEllipse(berry, 1.5f, -25f, 4f, 3f);
            }
        }

        private static void DrawReindeer(Graphics g, float animTick)
        {
            // Content spans y -27..18; shift so it is vertically centred.
            g.TranslateTransform(0f, 4.5f);

            // Antlers
            using (Pen antler = new Pen(Color.FromArgb(255, 150, 100, 55), 2.6f))
            {
                antler.StartCap = LineCap.Round;
                antler.EndCap = LineCap.Round;
                antler.LineJoin = LineJoin.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    g.DrawLine(antler, side * 5f, -10f, side * 11f, -24f);
                    g.DrawLine(antler, side * 8.4f, -18f, side * 16f, -20f);
                    g.DrawLine(antler, side * 10.2f, -22f, side * 7.5f, -27f);
                    g.DrawLine(antler, side * 14f, -19.6f, side * 15.5f, -25f);
                }
            }

            Color furLight = Color.FromArgb(255, 176, 112, 62);
            Color furDark = Color.FromArgb(255, 122, 70, 34);

            // Ears
            using (SolidBrush ear = new SolidBrush(furDark))
            {
                g.FillEllipse(ear, -21f, -10f, 11f, 6f);
                g.FillEllipse(ear, 10f, -10f, 11f, 6f);
            }
            using (SolidBrush inner = new SolidBrush(Color.FromArgb(255, 238, 160, 150)))
            {
                g.FillEllipse(inner, -18.5f, -8.8f, 6.5f, 3.4f);
                g.FillEllipse(inner, 12f, -8.8f, 6.5f, 3.4f);
            }

            // Head
            using (GraphicsPath head = new GraphicsPath())
            {
                head.AddEllipse(-11.5f, -13f, 23f, 25f);
                using (PathGradientBrush pg = new PathGradientBrush(head))
                {
                    pg.CenterPoint = new PointF(-3f, -6f);
                    pg.CenterColor = furLight;
                    pg.SurroundColors = new Color[] { furDark };
                    g.FillPath(pg, head);
                }
            }

            // Muzzle
            using (SolidBrush muzzle = new SolidBrush(Color.FromArgb(255, 232, 198, 158)))
            {
                g.FillEllipse(muzzle, -8.5f, 0f, 17f, 13f);
            }

            // Eyes
            using (SolidBrush white = new SolidBrush(Color.White))
            using (SolidBrush pupil = new SolidBrush(Color.FromArgb(255, 30, 28, 34)))
            {
                g.FillEllipse(white, -7.5f, -7.5f, 5.5f, 6f);
                g.FillEllipse(white, 2f, -7.5f, 5.5f, 6f);
                g.FillEllipse(pupil, -6f, -6f, 3.4f, 4f);
                g.FillEllipse(pupil, 3.4f, -6f, 3.4f, 4f);
                g.FillEllipse(white, -5.2f, -5.4f, 1.3f, 1.3f);
                g.FillEllipse(white, 4.2f, -5.4f, 1.3f, 1.3f);
            }

            // Glowing red nose (pulses on the desktop)
            float pulse = animTick >= 0f ? (float)(0.6 + 0.4 * Math.Sin(animTick * 3.2f)) : 0.8f;
            ChristmasAssets.DrawSoftGlow(g, 0f, 3.5f, 9f, Color.FromArgb(255, 70, 70), (int)(150 * pulse));
            using (GraphicsPath nose = new GraphicsPath())
            {
                nose.AddEllipse(-4.5f, 0.5f, 9f, 6.5f);
                using (PathGradientBrush pg = new PathGradientBrush(nose))
                {
                    pg.CenterPoint = new PointF(-1.5f, 2f);
                    pg.CenterColor = Color.FromArgb(255, 255, 110, 110);
                    pg.SurroundColors = new Color[] { Color.FromArgb(255, 190, 18, 30) };
                    g.FillPath(pg, nose);
                }
            }
            using (SolidBrush glint = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
            {
                g.FillEllipse(glint, -2.8f, 1.5f, 2.6f, 1.6f);
            }

            // Smile
            using (Pen mouth = new Pen(Color.FromArgb(255, 110, 62, 32), 1f))
            {
                mouth.StartCap = LineCap.Round;
                mouth.EndCap = LineCap.Round;
                g.DrawArc(mouth, -3.5f, 5.5f, 7f, 5f, 20, 140);
            }

            // Collar with a little gold bell
            using (Pen collar = new Pen(Color.FromArgb(255, 34, 150, 64), 2.4f))
            {
                collar.StartCap = LineCap.Round;
                collar.EndCap = LineCap.Round;
                g.DrawArc(collar, -9f, 4f, 18f, 11f, 30, 120);
            }
            using (LinearGradientBrush bell = new LinearGradientBrush(
                new PointF(-3f, 12f), new PointF(3f, 18f),
                Color.FromArgb(255, 255, 232, 110), Color.FromArgb(255, 205, 140, 15)))
            {
                g.FillEllipse(bell, -3f, 12.5f, 6f, 5.5f);
            }
        }

        private static void DrawSnowflake(Graphics g, float animTick)
        {
            // Slow gentle spin on the desktop
            if (animTick >= 0f) g.RotateTransform((animTick * 12f) % 360f);

            using (Pen outer = new Pen(Color.FromArgb(255, 125, 190, 245), 3.4f))
            using (Pen inner = new Pen(Color.FromArgb(255, 235, 248, 255), 1.4f))
            {
                outer.StartCap = LineCap.Round; outer.EndCap = LineCap.Round;
                inner.StartCap = LineCap.Round; inner.EndCap = LineCap.Round;

                for (int pass = 0; pass < 2; pass++)
                {
                    Pen p = pass == 0 ? outer : inner;
                    for (int i = 0; i < 6; i++)
                    {
                        GraphicsState arm = g.Save();
                        g.RotateTransform(i * 60f);
                        g.DrawLine(p, 0f, 0f, 0f, -21f);
                        g.DrawLine(p, 0f, -11f, -6f, -16f);
                        g.DrawLine(p, 0f, -11f, 6f, -16f);
                        g.DrawLine(p, 0f, -17f, -3.5f, -20f);
                        g.DrawLine(p, 0f, -17f, 3.5f, -20f);
                        g.Restore(arm);
                    }
                }
            }

            // Crystal hexagon core
            PointF[] hex = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI / 3.0;
                hex[i] = new PointF((float)(Math.Sin(a) * 5f), (float)(-Math.Cos(a) * 5f));
            }
            using (SolidBrush core = new SolidBrush(Color.FromArgb(255, 200, 232, 255)))
            {
                g.FillPolygon(core, hex);
            }
            using (Pen rim = new Pen(Color.FromArgb(255, 110, 175, 235), 1f))
            {
                g.DrawPolygon(rim, hex);
            }

            // Twinkle sparkle at an arm tip
            float tw = animTick >= 0f ? (float)(0.5 + 0.5 * Math.Sin(animTick * 2.6f)) : 0.9f;
            if (tw > 0.3f)
            {
                using (Pen sp = new Pen(Color.FromArgb((int)(230 * tw), 255, 255, 255), 1.2f))
                {
                    sp.StartCap = LineCap.Round; sp.EndCap = LineCap.Round;
                    float r = 3.5f * tw;
                    g.DrawLine(sp, -r, -21f, r, -21f);
                    g.DrawLine(sp, 0f, -21f - r, 0f, -21f + r);
                }
            }
        }

        private static void DrawLantern(Graphics g, float animTick)
        {
            // Content spans y -24..15; shift so it is vertically centred.
            g.TranslateTransform(0f, 4.5f);

            float flicker = animTick >= 0f
                ? (float)(0.75 + 0.25 * Math.Sin(animTick * 6.5f) * Math.Cos(animTick * 4.1f))
                : 0.9f;

            Color goldLight = Color.FromArgb(255, 252, 220, 110);
            Color goldDark = Color.FromArgb(255, 190, 130, 25);

            // Warm glow behind the glass
            ChristmasAssets.DrawSoftGlow(g, 0f, -3f, 24f, Color.FromArgb(255, 200, 80), (int)(140 * flicker));

            // Handle ring
            using (Pen ring = new Pen(goldDark, 1.8f))
            {
                g.DrawArc(ring, -5f, -24f, 10f, 9f, 180, 180);
            }

            // Glass panel with warm light
            using (LinearGradientBrush glass = new LinearGradientBrush(
                new PointF(0f, -14f), new PointF(0f, 10f),
                Color.FromArgb(235, 255, 236, 170), Color.FromArgb(235, 255, 190, 90)))
            {
                g.FillRectangle(glass, -8f, -14f, 16f, 24f);
            }

            // Candle and flame inside
            using (SolidBrush wax = new SolidBrush(Color.FromArgb(255, 255, 250, 240)))
            {
                g.FillRectangle(wax, -2.5f, 1f, 5f, 9f);
            }
            float fh = 7f * (0.85f + 0.15f * flicker);
            using (SolidBrush flame = new SolidBrush(Color.FromArgb(255, 255, 175, 20)))
            {
                g.FillEllipse(flame, -2.4f, 1f - fh, 4.8f, fh);
            }
            using (SolidBrush coreB = new SolidBrush(Color.FromArgb(255, 255, 255, 230)))
            {
                g.FillEllipse(coreB, -1.1f, 1f - fh * 0.6f, 2.2f, fh * 0.5f);
            }

            // Red iron frame
            using (Pen frame = new Pen(Color.FromArgb(255, 185, 28, 40), 2.2f))
            {
                g.DrawRectangle(frame, -8f, -14f, 16f, 24f);
            }
            using (Pen bar = new Pen(Color.FromArgb(200, 185, 28, 40), 1.1f))
            {
                g.DrawLine(bar, -4f, -14f, -4f, 10f);
                g.DrawLine(bar, 4f, -14f, 4f, 10f);
            }

            // Gold cap and base
            using (LinearGradientBrush gold = new LinearGradientBrush(
                new PointF(-12f, 0f), new PointF(12f, 0f), goldLight, goldDark))
            {
                g.FillPolygon(gold, new PointF[] { new PointF(-5.5f, -19f), new PointF(5.5f, -19f), new PointF(10.5f, -14f), new PointF(-10.5f, -14f) });
                g.FillPolygon(gold, new PointF[] { new PointF(-10f, 10f), new PointF(10f, 10f), new PointF(12f, 15f), new PointF(-12f, 15f) });
            }

            // Holly sprig on the cap
            using (SolidBrush leaf = new SolidBrush(Color.FromArgb(255, 30, 140, 58)))
            {
                g.FillEllipse(leaf, -9f, -19.5f, 7f, 4f);
                g.FillEllipse(leaf, -3f, -19.5f, 7f, 4f);
            }
            using (SolidBrush berry = new SolidBrush(Color.FromArgb(255, 230, 30, 45)))
            {
                g.FillEllipse(berry, -3.6f, -20.5f, 3.4f, 3.4f);
                g.FillEllipse(berry, -1.0f, -19.0f, 3f, 3f);
            }
        }
    }
}
