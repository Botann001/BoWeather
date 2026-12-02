using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    /// <summary>
    /// What a snowman is wearing. Every snowman has its own look; a new snowman is plain
    /// (coal eyes, smile and carrot nose only). Empty string = nothing in that slot.
    /// </summary>
    public class SnowmanLook
    {
        public const string DefaultExpression = "smile";
        public const string DefaultNose = "carrot";

        public string Hat = "";
        public string Expression = DefaultExpression;
        public string Eyewear = "";
        public string Nose = DefaultNose;
        public string Arms = "";
        public string Buttons = "";
        public string Clothes = "";

        public void Reset()
        {
            Hat = "";
            Expression = DefaultExpression;
            Eyewear = "";
            Nose = DefaultNose;
            Arms = "";
            Buttons = "";
            Clothes = "";
        }

        public SnowmanLook Clone()
        {
            return (SnowmanLook)MemberwiseClone();
        }
    }

    /// <summary>Draws snowmen and their accessories. All sizes scale with the ball radii.</summary>
    public static class SnowmanRenderer
    {
        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static Color A(float alpha, int r, int g, int b)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255 * alpha))), r, g, b);
        }

        private static Color A(float alpha, int a, int r, int g, int b)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(a * alpha))), r, g, b);
        }

        private static Pen RoundPen(Color c, float w)
        {
            Pen p = new Pen(c, w);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        private static void Glossy(Graphics g, RectangleF r, Color light, Color dark)
        {
            if (r.Width < 0.5f || r.Height < 0.5f) return;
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

        private static void FillLinear(Graphics g, GraphicsPath path, Color c1, Color c2, bool vertical)
        {
            RectangleF b = path.GetBounds();
            if (b.Width < 0.5f || b.Height < 0.5f) return;
            PointF p1 = new PointF(b.Left, b.Top);
            PointF p2 = vertical ? new PointF(b.Left, b.Bottom + 0.5f) : new PointF(b.Right + 0.5f, b.Bottom);
            using (LinearGradientBrush lb = new LinearGradientBrush(p1, p2, c1, c2))
            {
                g.FillPath(lb, path);
            }
        }

        // ------------------------------------------------------------------
        // Spheres and full figure
        // ------------------------------------------------------------------

        public static void DrawSphere(Graphics g, float cx, float cy, float radius, float alpha, bool shadow)
        {
            if (radius <= 2f) return;
            alpha = Math.Max(0f, Math.Min(1f, alpha));
            if (alpha <= 0.01f) return;

            RectangleF rect = new RectangleF(cx - radius, cy - radius, radius * 2f, radius * 2f);

            if (shadow)
            {
                float shadowW = radius * 1.7f;
                float shadowH = Math.Max(4f, radius * 0.30f);
                using (SolidBrush shadowBrush = new SolidBrush(A(alpha, 40, 15, 30, 50)))
                {
                    g.FillEllipse(shadowBrush, cx - shadowW * 0.5f, cy + radius - shadowH * 0.5f, shadowW, shadowH);
                }
            }

            using (GraphicsPath spherePath = new GraphicsPath())
            {
                spherePath.AddEllipse(rect);
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    new PointF(cx - radius * 0.65f, cy - radius * 0.65f),
                    new PointF(cx + radius * 0.65f, cy + radius * 0.65f),
                    A(alpha, 255, 255, 255),
                    A(alpha, 218, 232, 246)))
                {
                    g.FillPath(grad, spherePath);
                }

                float hlRadius = radius * 0.45f;
                using (SolidBrush hlBrush = new SolidBrush(A(alpha, 180, 255, 255, 255)))
                {
                    g.FillEllipse(hlBrush, cx - radius * 0.30f - hlRadius, cy - radius * 0.30f - hlRadius, hlRadius * 2f, hlRadius * 2f);
                }

                using (Pen rimPen = new Pen(A(alpha, 55, 135, 165, 195), 1.0f))
                {
                    g.DrawEllipse(rimPen, rect);
                }
            }
        }

        /// <summary>
        /// Draws a snowman standing with the bottom of its base ball at y1 + r1.
        /// y1 is the centre of the base ball. When drawBase is false only torso and head are drawn
        /// (used by the panel previews).
        /// </summary>
        public static void DrawFigure(Graphics g, SnowmanLook look, float x, float y1, float r1, float r2, float r3, float alpha, bool drawBase)
        {
            alpha = Math.Max(0f, Math.Min(1f, alpha));
            if (alpha <= 0.01f) return;
            if (look == null) look = new SnowmanLook();

            float overlap12 = Math.Max(2f, Math.Min(r1, r2) * 0.18f);
            float overlap23 = Math.Max(2f, Math.Min(r2, r3) * 0.18f);
            float y2 = y1 - r1 - r2 + overlap12;
            float y3 = y2 - r2 - r3 + overlap23;
            float neckY = y3 + r3 - overlap23 * 0.4f;

            // Behind the body
            DrawArms(g, look.Arms, x, y2, r2, alpha);
            if (look.Clothes == "cape") DrawCape(g, x, neckY, r2, r3, y2, alpha, drawBase ? r1 : 0f);

            if (drawBase) DrawSphere(g, x, y1, r1, alpha, true);
            DrawSphere(g, x, y2, r2, alpha, !drawBase);
            DrawSphere(g, x, y3, r3, alpha, false);

            // On the torso
            if (look.Clothes == "vest") DrawVest(g, x, y2, r2, alpha);
            DrawButtons(g, look.Buttons, x, y2, r2, alpha);
            DrawClothesFront(g, look.Clothes, x, neckY, y2, r2, r3, alpha);

            // Head
            DrawFace(g, look, x, y3, r3, alpha);
            DrawHat(g, look.Hat, x, y3, r3, alpha);
        }

        /// <summary>Head only (panel previews for the Hat and Face tabs).</summary>
        public static void DrawHead(Graphics g, SnowmanLook look, float hx, float hy, float r, float alpha)
        {
            DrawSphere(g, hx, hy, r, alpha, false);
            DrawFace(g, look, hx, hy, r, alpha);
            DrawHat(g, look.Hat, hx, hy, r, alpha);
        }

        // ------------------------------------------------------------------
        // Face: expression, eyewear and nose
        // ------------------------------------------------------------------

        public static void DrawFace(Graphics g, SnowmanLook look, float hx, float hy, float r, float alpha)
        {
            float eyeDist = r * 0.35f;
            float eyeR = Math.Max(1.4f, r * 0.15f);
            float eyeY = hy - r * 0.12f;
            float lineW = Math.Max(1.2f, r * 0.085f);
            string ex = string.IsNullOrEmpty(look.Expression) ? SnowmanLook.DefaultExpression : look.Expression;

            using (SolidBrush coal = new SolidBrush(A(alpha, 35, 40, 45)))
            using (SolidBrush gleam = new SolidBrush(A(alpha, 255, 255, 255)))
            using (Pen coalPen = RoundPen(A(alpha, 35, 40, 45), lineW))
            {
                // Eyes
                for (int side = -1; side <= 1; side += 2)
                {
                    float ex0 = hx + side * eyeDist;
                    bool closedHappy = (ex == "happy") || (ex == "wink" && side == 1);
                    if (closedHappy)
                    {
                        // ^ shaped happy eye
                        g.DrawArc(coalPen, ex0 - eyeR * 1.05f, eyeY - eyeR * 0.6f, eyeR * 2.1f, eyeR * 1.9f, 200, 140);
                    }
                    else if (ex == "sleepy")
                    {
                        // closed, drooping eye
                        g.DrawArc(coalPen, ex0 - eyeR * 1.05f, eyeY - eyeR * 1.2f, eyeR * 2.1f, eyeR * 1.9f, 20, 140);
                    }
                    else
                    {
                        float er = (ex == "surprised") ? eyeR * 1.3f : eyeR;
                        g.FillEllipse(coal, ex0 - er, eyeY - er, er * 2f, er * 2f);
                        g.FillEllipse(gleam, ex0 - er * 0.45f, eyeY - er * 0.65f, er * 0.65f, er * 0.65f);
                    }

                    if (ex == "grumpy")
                    {
                        // slanted angry brows
                        float bx = ex0;
                        float by = eyeY - eyeR * 2.1f;
                        g.DrawLine(coalPen, bx - side * eyeR * 1.3f, by - eyeR * 0.5f, bx + side * eyeR * 1.0f, by + eyeR * 0.6f);
                    }
                }

                // Mouth
                float smileR = Math.Max(1.0f, r * 0.07f);
                float spread = r * 0.45f;
                float mouthY = hy + r * 0.36f;
                if (ex == "happy")
                {
                    // Open "D" grin with tongue
                    using (GraphicsPath mouth = new GraphicsPath())
                    {
                        mouth.AddArc(hx - spread * 0.8f, mouthY - r * 0.28f, spread * 1.6f, r * 0.5f, 0, 180);
                        mouth.CloseFigure();
                        g.FillPath(coal, mouth);
                        RectangleF mb = mouth.GetBounds();
                        Region old = g.Clip;
                        g.SetClip(mouth, CombineMode.Intersect);
                        using (SolidBrush tongue = new SolidBrush(A(alpha, 240, 110, 120)))
                        {
                            g.FillEllipse(tongue, hx - spread * 0.4f, mb.Bottom - r * 0.14f, spread * 0.8f, r * 0.3f);
                        }
                        g.Clip = old;
                        old.Dispose();
                    }
                }
                else if (ex == "surprised")
                {
                    using (Pen o = new Pen(A(alpha, 35, 40, 45), lineW * 1.2f))
                    {
                        g.DrawEllipse(o, hx - r * 0.13f, mouthY - r * 0.12f, r * 0.26f, r * 0.3f);
                    }
                }
                else if (ex == "sleepy")
                {
                    g.DrawLine(coalPen, hx - spread * 0.35f, mouthY, hx + spread * 0.35f, mouthY);
                    DrawZzz(g, hx + r * 0.75f, hy - r * 0.85f, r, alpha);
                }
                else
                {
                    // Coal dot mouth: smile (curving up) or frown (curving down)
                    float curve = (ex == "grumpy") ? 1f : -1f;
                    float[] xs = new float[] { -spread, -spread * 0.38f, spread * 0.38f, spread };
                    float[] ys = new float[] { r * 0.08f * curve, 0f, 0f, r * 0.08f * curve };
                    float yShift = (ex == "grumpy") ? r * 0.06f : 0f;
                    for (int i = 0; i < 4; i++)
                    {
                        g.FillEllipse(coal, hx + xs[i] - smileR, mouthY + yShift + ys[i] - smileR, smileR * 2f, smileR * 2f);
                    }
                }

                if (ex == "blush" || ex == "happy")
                {
                    using (SolidBrush cheek = new SolidBrush(A(alpha, 120, 255, 120, 130)))
                    {
                        g.FillEllipse(cheek, hx - r * 0.72f, hy + r * 0.08f, r * 0.34f, r * 0.2f);
                        g.FillEllipse(cheek, hx + r * 0.38f, hy + r * 0.08f, r * 0.34f, r * 0.2f);
                    }
                }
            }

            DrawEyewear(g, look.Eyewear, hx, eyeY, eyeDist, eyeR, r, alpha);
            DrawNose(g, look.Nose, hx, hy, r, alpha);
        }

        private static void DrawZzz(Graphics g, float x, float y, float r, float alpha)
        {
            using (Pen z = RoundPen(A(alpha, 200, 120, 160, 210), Math.Max(1f, r * 0.06f)))
            {
                float s = r * 0.22f;
                for (int i = 0; i < 2; i++)
                {
                    float zx = x + i * s * 1.1f;
                    float zy = y - i * s * 1.2f;
                    float zs = s * (1f - i * 0.3f);
                    g.DrawLines(z, new PointF[] { new PointF(zx, zy), new PointF(zx + zs, zy), new PointF(zx, zy + zs), new PointF(zx + zs, zy + zs) });
                }
            }
        }

        private static void DrawEyewear(Graphics g, string id, float hx, float eyeY, float eyeDist, float eyeR, float r, float alpha)
        {
            if (string.IsNullOrEmpty(id)) return;
            float lw = Math.Max(1f, r * 0.07f);

            if (id == "sunglasses")
            {
                float gw = r * 0.46f, gh = r * 0.32f;
                using (SolidBrush lens = new SolidBrush(A(alpha, 25, 28, 36)))
                using (Pen frame = RoundPen(A(alpha, 20, 20, 24), lw))
                using (SolidBrush shine = new SolidBrush(A(alpha, 150, 255, 255, 255)))
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        RectangleF lr = new RectangleF(hx + side * eyeDist - gw * 0.5f, eyeY - gh * 0.55f, gw, gh);
                        using (GraphicsPath p = VectorIcons.CreateRoundedRect(lr, gh * 0.45f))
                        {
                            g.FillPath(lens, p);
                        }
                        g.FillEllipse(shine, lr.X + gw * 0.15f, lr.Y + gh * 0.15f, gw * 0.3f, gh * 0.25f);
                    }
                    g.DrawLine(frame, hx - eyeDist + gw * 0.5f, eyeY - gh * 0.25f, hx + eyeDist - gw * 0.5f, eyeY - gh * 0.25f);
                    g.DrawLine(frame, hx - eyeDist - gw * 0.5f, eyeY - gh * 0.3f, hx - r * 0.92f, eyeY - gh * 0.55f);
                    g.DrawLine(frame, hx + eyeDist + gw * 0.5f, eyeY - gh * 0.3f, hx + r * 0.92f, eyeY - gh * 0.55f);
                }
            }
            else if (id == "roundglasses")
            {
                float gr = r * 0.22f;
                using (Pen frame = new Pen(A(alpha, 160, 110, 40), lw))
                using (SolidBrush glass = new SolidBrush(A(alpha, 60, 200, 230, 255)))
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        RectangleF lr = new RectangleF(hx + side * eyeDist - gr, eyeY - gr, gr * 2f, gr * 2f);
                        g.FillEllipse(glass, lr);
                        g.DrawEllipse(frame, lr);
                    }
                    g.DrawArc(frame, hx - eyeDist + gr, eyeY - gr * 0.7f, (eyeDist - gr) * 2f, gr * 0.8f, 180, 180);
                }
            }
            else if (id == "monocle")
            {
                float gr = r * 0.25f;
                float mx = hx + eyeDist;
                using (Pen frame = new Pen(A(alpha, 212, 160, 40), lw * 1.2f))
                using (SolidBrush glass = new SolidBrush(A(alpha, 60, 200, 230, 255)))
                using (Pen chain = new Pen(A(alpha, 212, 160, 40), Math.Max(0.8f, lw * 0.6f)))
                {
                    g.FillEllipse(glass, mx - gr, eyeY - gr, gr * 2f, gr * 2f);
                    g.DrawEllipse(frame, mx - gr, eyeY - gr, gr * 2f, gr * 2f);
                    g.DrawBezier(chain, new PointF(mx + gr * 0.7f, eyeY + gr * 0.7f), new PointF(mx + r * 0.5f, eyeY + r * 0.5f),
                        new PointF(mx + r * 0.3f, eyeY + r * 0.9f), new PointF(mx + r * 0.45f, eyeY + r * 1.15f));
                }
            }
        }

        private static void DrawNose(Graphics g, string id, float hx, float hy, float r, float alpha)
        {
            if (string.IsNullOrEmpty(id)) return;

            if (id == "carrot")
            {
                float carrotH = Math.Max(2.4f, r * 0.24f);
                float carrotL = Math.Max(6f, r * 0.72f);
                float noseX = hx - r * 0.05f;
                float noseY = hy + r * 0.06f;
                using (SolidBrush carrotBrush = new SolidBrush(A(alpha, 255, 115, 0)))
                {
                    g.FillPolygon(carrotBrush, new PointF[]
                    {
                        new PointF(noseX, noseY - carrotH * 0.5f),
                        new PointF(noseX, noseY + carrotH * 0.5f),
                        new PointF(noseX + carrotL, noseY + carrotH * 0.08f)
                    });
                }
                using (Pen ridge = new Pen(A(alpha, 120, 200, 80, 0), Math.Max(0.7f, r * 0.03f)))
                {
                    g.DrawLine(ridge, noseX + carrotL * 0.3f, noseY - carrotH * 0.32f, noseX + carrotL * 0.3f, noseY + carrotH * 0.1f);
                    g.DrawLine(ridge, noseX + carrotL * 0.55f, noseY - carrotH * 0.18f, noseX + carrotL * 0.55f, noseY + carrotH * 0.12f);
                }
            }
            else if (id == "rednose")
            {
                float nr = Math.Max(2.2f, r * 0.18f);
                float pulse = (float)(0.65 + 0.35 * Math.Sin(Environment.TickCount / 1000.0 * 3.2));
                ChristmasAssets.DrawSoftGlow(g, hx, hy + r * 0.05f, nr * 2.6f, Color.FromArgb(255, 70, 70), (int)(150 * pulse * alpha));
                Glossy(g, new RectangleF(hx - nr, hy + r * 0.05f - nr, nr * 2f, nr * 2f), A(alpha, 255, 120, 120), A(alpha, 190, 18, 30));
                using (SolidBrush glint = new SolidBrush(A(alpha, 220, 255, 255, 255)))
                {
                    g.FillEllipse(glint, hx - nr * 0.55f, hy + r * 0.05f - nr * 0.6f, nr * 0.6f, nr * 0.45f);
                }
            }
            else if (id == "button")
            {
                float nr = Math.Max(1.6f, r * 0.11f);
                Glossy(g, new RectangleF(hx - nr, hy + r * 0.04f - nr, nr * 2f, nr * 2f), A(alpha, 150, 100, 70), A(alpha, 70, 40, 25));
            }
        }

        // ------------------------------------------------------------------
        // Body: arms and buttons
        // ------------------------------------------------------------------

        private static void DrawArms(Graphics g, string id, float x, float y2, float r2, float alpha)
        {
            if (id != "twig" && id != "mittens") return;

            float armPenW = Math.Max(1.6f, r2 * 0.10f);
            float armLen = r2 * 0.85f;
            float forkLen = armLen * 0.45f;
            using (Pen armPen = RoundPen(A(alpha, 95, 65, 45), armPenW))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float sx = x + side * (r2 - r2 * 0.12f);
                    float sy = y2 - r2 * 0.10f;
                    float ex = x + side * (r2 + armLen);
                    float ey = y2 - armLen * 0.45f;
                    g.DrawLine(armPen, sx, sy, ex, ey);

                    float fx = x + side * (r2 + armLen * 0.50f);
                    float fy = y2 - armLen * 0.25f;
                    g.DrawLine(armPen, fx, fy, fx + side * forkLen * 0.5f, fy - forkLen * 0.75f);

                    if (id == "mittens")
                    {
                        float mr = Math.Max(3f, r2 * 0.2f);
                        Color mL = A(alpha, 255, 110, 110), mD = A(alpha, 190, 20, 36);
                        Glossy(g, new RectangleF(ex - mr, ey - mr * 1.1f, mr * 2f, mr * 2.2f), mL, mD);
                        Glossy(g, new RectangleF(ex - side * mr * 1.35f - mr * 0.4f, ey - mr * 0.9f, mr * 0.8f, mr * 1.1f), mL, mD);
                        using (SolidBrush cuff = new SolidBrush(A(alpha, 255, 255, 255)))
                        {
                            g.FillEllipse(cuff, ex - mr * 0.95f, ey + mr * 0.55f, mr * 1.9f, mr * 0.75f);
                        }
                    }
                }
            }
        }

        private static void DrawButtons(Graphics g, string id, float x, float y2, float r2, float alpha)
        {
            if (id != "coal" && id != "colorful") return;

            float br = Math.Max(1.6f, r2 * 0.11f);
            float[] offsets = new float[] { -r2 * 0.22f, r2 * 0.16f, r2 * 0.54f };
            Color[][] colors = new Color[][]
            {
                new Color[] { A(alpha, 255, 120, 120), A(alpha, 190, 20, 36) },
                new Color[] { A(alpha, 140, 230, 150), A(alpha, 20, 130, 50) },
                new Color[] { A(alpha, 255, 236, 140), A(alpha, 210, 150, 20) }
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                float by = y2 + offsets[i];
                RectangleF rr = new RectangleF(x - br, by - br, br * 2f, br * 2f);
                if (id == "coal")
                {
                    using (SolidBrush coal = new SolidBrush(A(alpha, 35, 40, 45))) g.FillEllipse(coal, rr);
                    using (SolidBrush gleam = new SolidBrush(A(alpha, 255, 255, 255)))
                    {
                        g.FillEllipse(gleam, x - br * 0.45f, by - br * 0.65f, br * 0.65f, br * 0.65f);
                    }
                }
                else
                {
                    Glossy(g, rr, colors[i][0], colors[i][1]);
                }
            }
        }

        // ------------------------------------------------------------------
        // Clothes
        // ------------------------------------------------------------------

        private static void DrawCape(Graphics g, float x, float neckY, float r2, float r3, float y2, float alpha, float r1)
        {
            float bottom = (r1 > 0f) ? y2 + r2 + r1 * 1.1f : y2 + r2 * 1.05f;
            float spread = (r1 > 0f) ? Math.Max(r1, r2) * 1.25f : r2 * 1.3f;
            using (GraphicsPath cape = new GraphicsPath())
            {
                cape.AddBezier(new PointF(x - r3 * 0.8f, neckY), new PointF(x - r2 * 1.2f, neckY + r2 * 0.4f),
                    new PointF(x - spread, bottom - r2 * 0.6f), new PointF(x - spread, bottom));
                cape.AddLine(x - spread, bottom, x + spread, bottom);
                cape.AddBezier(new PointF(x + spread, bottom), new PointF(x + spread, bottom - r2 * 0.6f),
                    new PointF(x + r2 * 1.2f, neckY + r2 * 0.4f), new PointF(x + r3 * 0.8f, neckY));
                cape.CloseFigure();
                FillLinear(g, cape, A(alpha, 210, 30, 50), A(alpha, 120, 10, 28), false);
            }
            using (Pen hem = new Pen(A(alpha, 245, 200, 60), Math.Max(1.2f, r2 * 0.08f)))
            {
                g.DrawLine(hem, x - spread, bottom - 1f, x + spread, bottom - 1f);
            }
        }

        private static void DrawVest(Graphics g, float x, float y2, float r2, float alpha)
        {
            using (GraphicsPath torso = new GraphicsPath())
            {
                torso.AddEllipse(x - r2, y2 - r2, r2 * 2f, r2 * 2f);
                Region old = g.Clip;
                g.SetClip(torso, CombineMode.Intersect);
                for (int side = -1; side <= 1; side += 2)
                {
                    using (GraphicsPath panel = new GraphicsPath())
                    {
                        panel.AddPolygon(new PointF[]
                        {
                            new PointF(x + side * r2 * 1.1f, y2 - r2 * 1.1f),
                            new PointF(x + side * r2 * 0.32f, y2 - r2 * 1.1f),
                            new PointF(x + side * r2 * 0.2f, y2 + r2 * 0.15f),
                            new PointF(x + side * r2 * 0.2f, y2 + r2 * 1.1f),
                            new PointF(x + side * r2 * 1.1f, y2 + r2 * 1.1f)
                        });
                        FillLinear(g, panel, A(alpha, 60, 150, 80), A(alpha, 20, 95, 45), false);
                        using (Pen edge = new Pen(A(alpha, 245, 200, 60), Math.Max(1f, r2 * 0.06f)))
                        {
                            g.DrawLine(edge, x + side * r2 * 0.32f, y2 - r2 * 1.1f, x + side * r2 * 0.2f, y2 + r2 * 0.15f);
                            g.DrawLine(edge, x + side * r2 * 0.2f, y2 + r2 * 0.15f, x + side * r2 * 0.2f, y2 + r2 * 1.1f);
                        }
                    }
                }
                g.Clip = old;
                old.Dispose();
            }
        }

        private static void DrawClothesFront(Graphics g, string id, float x, float neckY, float y2, float r2, float r3, float alpha)
        {
            if (string.IsNullOrEmpty(id) || id == "cape" || id == "vest") return;

            if (id == "scarf_red" || id == "scarf_green" || id == "scarf_striped")
            {
                Color main = (id == "scarf_green") ? A(alpha, 34, 150, 64) : A(alpha, 230, 42, 42);
                DrawScarf(g, x, neckY, r2, r3, main, id == "scarf_striped", alpha);
            }
            else if (id == "bowtie")
            {
                float bw = r3 * 0.55f, bh = r3 * 0.38f;
                using (SolidBrush b = new SolidBrush(A(alpha, 210, 30, 48)))
                {
                    g.FillPolygon(b, new PointF[] { new PointF(x, neckY), new PointF(x - bw, neckY - bh * 0.6f), new PointF(x - bw, neckY + bh * 0.6f) });
                    g.FillPolygon(b, new PointF[] { new PointF(x, neckY), new PointF(x + bw, neckY - bh * 0.6f), new PointF(x + bw, neckY + bh * 0.6f) });
                }
                Glossy(g, new RectangleF(x - bh * 0.35f, neckY - bh * 0.35f, bh * 0.7f, bh * 0.7f), A(alpha, 255, 120, 130), A(alpha, 160, 14, 30));
            }
            else if (id == "tie")
            {
                float kw = r3 * 0.22f;
                float len = r2 * 1.15f;
                using (GraphicsPath tie = new GraphicsPath())
                {
                    tie.AddPolygon(new PointF[]
                    {
                        new PointF(x - kw * 0.6f, neckY + kw * 0.8f),
                        new PointF(x + kw * 0.6f, neckY + kw * 0.8f),
                        new PointF(x + kw * 1.3f, neckY + len * 0.82f),
                        new PointF(x, neckY + len),
                        new PointF(x - kw * 1.3f, neckY + len * 0.82f)
                    });
                    FillLinear(g, tie, A(alpha, 70, 120, 230), A(alpha, 25, 60, 160), false);
                }
                Glossy(g, new RectangleF(x - kw, neckY - kw * 0.5f, kw * 2f, kw * 1.5f), A(alpha, 120, 165, 255), A(alpha, 25, 60, 160));
                using (Pen stripe = new Pen(A(alpha, 160, 255, 255, 255), Math.Max(0.8f, r2 * 0.05f)))
                {
                    g.DrawLine(stripe, x - kw * 0.9f, neckY + len * 0.35f, x + kw * 0.9f, neckY + len * 0.25f);
                    g.DrawLine(stripe, x - kw * 1.05f, neckY + len * 0.6f, x + kw * 1.05f, neckY + len * 0.5f);
                }
            }
            else if (id == "lights")
            {
                float w = r3 * 1.15f;
                using (Pen wire = new Pen(A(alpha, 40, 90, 50), Math.Max(1f, r3 * 0.05f)))
                {
                    g.DrawArc(wire, x - w, neckY - r3 * 0.35f, w * 2f, r3 * 0.9f, 10, 160);
                }
                Color[] cols = new Color[]
                {
                    Color.FromArgb(239, 68, 68), Color.FromArgb(250, 190, 30), Color.FromArgb(34, 197, 94),
                    Color.FromArgb(56, 160, 248), Color.FromArgb(236, 72, 153)
                };
                double t = Environment.TickCount / 1000.0;
                for (int i = 0; i < 7; i++)
                {
                    double ang = (15 + i * (150.0 / 6.0)) * Math.PI / 180.0;
                    float bx = x + (float)Math.Cos(ang) * w;
                    float by = neckY - r3 * 0.35f + r3 * 0.45f + (float)Math.Sin(ang) * r3 * 0.45f;
                    float on = (float)(0.5 + 0.5 * Math.Sin(t * 3.0 + i * 1.9));
                    Color c = cols[i % cols.Length];
                    float br = Math.Max(1.8f, r3 * 0.12f);
                    ChristmasAssets.DrawSoftGlow(g, bx, by + br, br * 3f, c, (int)(150 * on * alpha));
                    Color lit = Color.FromArgb(Math.Min(255, c.R + 60), Math.Min(255, c.G + 60), Math.Min(255, c.B + 60));
                    Glossy(g, new RectangleF(bx - br, by, br * 2f, br * 2.4f),
                        A(alpha, (int)(lit.R * (0.6f + 0.4f * on)), (int)(lit.G * (0.6f + 0.4f * on)), (int)(lit.B * (0.6f + 0.4f * on))),
                        A(alpha, (int)(c.R * 0.6f), (int)(c.G * 0.6f), (int)(c.B * 0.6f)));
                }
            }
        }

        private static void DrawScarf(Graphics g, float x, float neckY, float r2, float r3, Color main, bool striped, float alpha)
        {
            float collarW = Math.Min(r3 * 2.2f, (r2 + r3) * 1.15f);
            float collarH = Math.Max(4f, Math.Min(r2, r3) * 0.42f);
            float tailW = Math.Max(4f, Math.Min(r2, r3) * 0.32f);
            float tailL = Math.Min(r2 * 0.95f, r3 * 1.25f);
            float tx = x + r3 * 0.10f;

            using (GraphicsPath scarf = new GraphicsPath())
            {
                scarf.AddEllipse(x - collarW * 0.5f, neckY - collarH * 0.45f, collarW, collarH);
                scarf.AddPolygon(new PointF[]
                {
                    new PointF(tx, neckY), new PointF(tx + tailW, neckY),
                    new PointF(tx + tailW * 0.88f, neckY + tailL), new PointF(tx, neckY + tailL)
                });
                scarf.FillMode = FillMode.Winding;
                using (SolidBrush sb = new SolidBrush(main)) g.FillPath(sb, scarf);

                if (striped)
                {
                    Region old = g.Clip;
                    g.SetClip(scarf, CombineMode.Intersect);
                    float sw = Math.Max(1.5f, collarH * 0.28f);
                    using (Pen stripe = new Pen(A(alpha, 255, 255, 255), sw))
                    {
                        for (float sx = x - collarW * 0.5f; sx < x + collarW * 0.5f; sx += sw * 2.6f)
                        {
                            g.DrawLine(stripe, sx, neckY - collarH, sx + collarH * 0.6f, neckY + collarH);
                        }
                        for (float sy = neckY + sw * 2f; sy < neckY + tailL; sy += sw * 2.6f)
                        {
                            g.DrawLine(stripe, tx - 2f, sy, tx + tailW + 2f, sy);
                        }
                    }
                    g.Clip = old;
                    old.Dispose();
                }
            }

            float fringePenW = Math.Max(1.0f, r3 * 0.08f);
            using (Pen fringePen = new Pen(A(alpha, 255, 255, 255), fringePenW))
            {
                float tailBot = neckY + tailL;
                float fringeH = Math.Max(2f, r3 * 0.15f);
                float fStep = tailW * 0.28f;
                for (int i = 0; i < 3; i++)
                {
                    float fx = tx + fStep * (0.5f + i);
                    g.DrawLine(fringePen, fx, tailBot - fringeH * 0.5f, fx, tailBot + fringeH * 0.5f);
                }
            }
        }

        // ------------------------------------------------------------------
        // Hats (hx, hy = head centre, r = head radius)
        // ------------------------------------------------------------------

        public static void DrawHat(Graphics g, string id, float hx, float hy, float r, float alpha)
        {
            if (string.IsNullOrEmpty(id)) return;
            switch (id)
            {
                case "tophat": DrawTopHat(g, hx, hy, r, alpha); break;
                case "bobble": DrawBobbleHat(g, hx, hy, r, alpha); break;
                case "crown": DrawCrown(g, hx, hy, r, alpha); break;
                case "cowboy": DrawCowboyHat(g, hx, hy, r, alpha); break;
                case "party": DrawPartyHat(g, hx, hy, r, alpha); break;
                case "earmuffs": DrawEarmuffs(g, hx, hy, r, alpha); break;
                case "viking": DrawVikingHelmet(g, hx, hy, r, alpha); break;
                case "santa": DrawStockingCap(g, hx, hy, r, alpha, A(alpha, 235, 45, 55), A(alpha, 170, 20, 25), false); break;
                case "elf": DrawStockingCap(g, hx, hy, r, alpha, A(alpha, 60, 175, 75), A(alpha, 20, 110, 45), true); break;
                case "antlers": DrawAntlers(g, hx, hy, r, alpha); break;
                case "headphones": DrawHeadphones(g, hx, hy, r, alpha); break;
                case "pirate": DrawPirateHat(g, hx, hy, r, alpha); break;
            }
        }

        private static void DrawTopHat(Graphics g, float hx, float hy, float r, float alpha)
        {
            float brimY = hy - r * 0.72f;
            float cw = r * 1.05f, ch = r * 1.05f;
            using (SolidBrush black = new SolidBrush(A(alpha, 32, 36, 46)))
            {
                g.FillEllipse(black, hx - r * 0.95f, brimY - r * 0.14f, r * 1.9f, r * 0.3f);
                using (GraphicsPath crown = VectorIcons.CreateRoundedRect(new RectangleF(hx - cw * 0.5f, brimY - ch, cw, ch), r * 0.08f))
                {
                    FillLinear(g, crown, A(alpha, 70, 76, 92), A(alpha, 26, 28, 36), false);
                }
            }
            using (SolidBrush band = new SolidBrush(A(alpha, 210, 32, 44)))
            {
                g.FillRectangle(band, hx - cw * 0.5f, brimY - r * 0.3f, cw, r * 0.2f);
            }
            Glossy(g, new RectangleF(hx + cw * 0.12f, brimY - r * 0.36f, r * 0.26f, r * 0.26f), A(alpha, 140, 230, 150), A(alpha, 20, 130, 50));
        }

        private static void DrawBobbleHat(Graphics g, float hx, float hy, float r, float alpha)
        {
            float baseY = hy - r * 0.38f;
            using (GraphicsPath dome = new GraphicsPath())
            {
                dome.AddArc(hx - r * 0.98f, hy - r * 1.18f, r * 1.96f, r * 1.6f, 180, 180);
                dome.CloseFigure();
                FillLinear(g, dome, A(alpha, 80, 150, 240), A(alpha, 30, 80, 180), false);
                Region old = g.Clip;
                g.SetClip(dome, CombineMode.Intersect);
                using (Pen stripe = new Pen(A(alpha, 235, 245, 255), Math.Max(1.2f, r * 0.12f)))
                {
                    g.DrawLine(stripe, hx - r, hy - r * 0.78f, hx + r, hy - r * 0.78f);
                }
                g.Clip = old;
                old.Dispose();
            }
            using (GraphicsPath cuff = VectorIcons.CreateRoundedRect(new RectangleF(hx - r * 1.02f, baseY - r * 0.12f, r * 2.04f, r * 0.34f), r * 0.15f))
            {
                FillLinear(g, cuff, A(alpha, 245, 250, 255), A(alpha, 200, 215, 235), true);
            }
            using (Pen rib = new Pen(A(alpha, 120, 150, 175, 205), Math.Max(0.7f, r * 0.04f)))
            {
                for (float x = hx - r * 0.85f; x <= hx + r * 0.86f; x += r * 0.17f)
                {
                    g.DrawLine(rib, x, baseY - r * 0.08f, x, baseY + r * 0.18f);
                }
            }
            float pr = r * 0.27f;
            Glossy(g, new RectangleF(hx - pr, hy - r * 1.38f - pr, pr * 2f, pr * 2f), A(alpha, 255, 255, 255), A(alpha, 200, 216, 236));
        }

        private static void DrawCrown(Graphics g, float hx, float hy, float r, float alpha)
        {
            float baseY = hy - r * 0.62f;
            float w = r * 1.25f, h = r * 0.62f;
            PointF[] pts = new PointF[]
            {
                new PointF(hx - w * 0.5f, baseY),
                new PointF(hx - w * 0.5f, baseY - h),
                new PointF(hx - w * 0.25f, baseY - h * 0.5f),
                new PointF(hx, baseY - h * 1.12f),
                new PointF(hx + w * 0.25f, baseY - h * 0.5f),
                new PointF(hx + w * 0.5f, baseY - h),
                new PointF(hx + w * 0.5f, baseY)
            };
            using (GraphicsPath crown = new GraphicsPath())
            {
                crown.AddPolygon(pts);
                FillLinear(g, crown, A(alpha, 255, 236, 120), A(alpha, 210, 140, 20), false);
                using (Pen rim = RoundPen(A(alpha, 180, 120, 15), Math.Max(0.8f, r * 0.04f))) g.DrawPath(rim, crown);
            }
            using (SolidBrush band = new SolidBrush(A(alpha, 200, 140, 20)))
            {
                g.FillRectangle(band, hx - w * 0.5f, baseY - h * 0.28f, w, h * 0.28f);
            }
            float jr = r * 0.09f;
            Glossy(g, new RectangleF(hx - jr, baseY - h * 0.25f - jr * 0.4f, jr * 2f, jr * 2f), A(alpha, 255, 120, 130), A(alpha, 170, 10, 30));
            Glossy(g, new RectangleF(hx - w * 0.3f - jr, baseY - h * 0.25f - jr * 0.4f, jr * 2f, jr * 2f), A(alpha, 120, 180, 255), A(alpha, 20, 70, 170));
            Glossy(g, new RectangleF(hx + w * 0.3f - jr, baseY - h * 0.25f - jr * 0.4f, jr * 2f, jr * 2f), A(alpha, 140, 230, 150), A(alpha, 20, 130, 50));
            float tr = r * 0.07f;
            using (SolidBrush tip = new SolidBrush(A(alpha, 255, 244, 170)))
            {
                g.FillEllipse(tip, pts[1].X - tr, pts[1].Y - tr, tr * 2f, tr * 2f);
                g.FillEllipse(tip, pts[3].X - tr, pts[3].Y - tr, tr * 2f, tr * 2f);
                g.FillEllipse(tip, pts[5].X - tr, pts[5].Y - tr, tr * 2f, tr * 2f);
            }
        }

        private static void DrawCowboyHat(Graphics g, float hx, float hy, float r, float alpha)
        {
            float brimY = hy - r * 0.52f;
            Color brownL = A(alpha, 190, 130, 75), brownD = A(alpha, 120, 72, 36);
            using (GraphicsPath crown = new GraphicsPath())
            {
                crown.AddBezier(new PointF(hx - r * 0.62f, brimY), new PointF(hx - r * 0.7f, brimY - r * 0.9f),
                    new PointF(hx - r * 0.3f, brimY - r * 0.95f), new PointF(hx, brimY - r * 0.75f));
                crown.AddBezier(new PointF(hx, brimY - r * 0.75f), new PointF(hx + r * 0.3f, brimY - r * 0.95f),
                    new PointF(hx + r * 0.7f, brimY - r * 0.9f), new PointF(hx + r * 0.62f, brimY));
                crown.CloseFigure();
                FillLinear(g, crown, brownL, brownD, false);
            }
            using (SolidBrush band = new SolidBrush(A(alpha, 70, 40, 20)))
            {
                g.FillRectangle(band, hx - r * 0.64f, brimY - r * 0.22f, r * 1.28f, r * 0.16f);
            }
            using (GraphicsPath brim = new GraphicsPath())
            {
                brim.AddBezier(new PointF(hx - r * 1.35f, brimY - r * 0.4f), new PointF(hx - r * 1.1f, brimY + r * 0.12f),
                    new PointF(hx + r * 1.1f, brimY + r * 0.12f), new PointF(hx + r * 1.35f, brimY - r * 0.4f));
                brim.AddBezier(new PointF(hx + r * 1.35f, brimY - r * 0.4f), new PointF(hx + r * 1.0f, brimY - r * 0.05f),
                    new PointF(hx - r * 1.0f, brimY - r * 0.05f), new PointF(hx - r * 1.35f, brimY - r * 0.4f));
                brim.CloseFigure();
                FillLinear(g, brim, brownL, brownD, true);
            }
        }

        private static void DrawPartyHat(Graphics g, float hx, float hy, float r, float alpha)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(hx + r * 0.15f, hy - r * 0.78f);
            g.RotateTransform(14f);
            float bw = r * 0.95f, h = r * 1.15f;
            using (GraphicsPath cone = new GraphicsPath())
            {
                cone.AddPolygon(new PointF[] { new PointF(-bw * 0.5f, 0f), new PointF(0f, -h), new PointF(bw * 0.5f, 0f) });
                FillLinear(g, cone, A(alpha, 190, 120, 245), A(alpha, 120, 50, 200), false);
                Region old = g.Clip;
                g.SetClip(cone, CombineMode.Intersect);
                using (Pen stripe = new Pen(A(alpha, 255, 220, 60), Math.Max(1.2f, r * 0.1f)))
                {
                    for (int i = 1; i <= 3; i++)
                    {
                        float y = -h * i * 0.25f;
                        g.DrawLine(stripe, -bw, y + bw * 0.25f, bw, y - bw * 0.25f);
                    }
                }
                g.Clip = old;
                old.Dispose();
            }
            float pr = r * 0.18f;
            Glossy(g, new RectangleF(-pr, -h - pr, pr * 2f, pr * 2f), A(alpha, 255, 150, 190), A(alpha, 220, 40, 120));
            g.Restore(st);
        }

        private static void DrawEarmuffs(Graphics g, float hx, float hy, float r, float alpha)
        {
            using (Pen band = RoundPen(A(alpha, 230, 70, 120), Math.Max(1.5f, r * 0.14f)))
            {
                g.DrawArc(band, hx - r * 1.0f, hy - r * 1.12f, r * 2.0f, r * 1.9f, 195, 150);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float mx = hx + side * r * 0.92f;
                float my = hy - r * 0.15f;
                Glossy(g, new RectangleF(mx - r * 0.26f, my - r * 0.32f, r * 0.52f, r * 0.64f), A(alpha, 255, 190, 215), A(alpha, 220, 80, 140));
                using (SolidBrush fluff = new SolidBrush(A(alpha, 140, 255, 255, 255)))
                {
                    g.FillEllipse(fluff, mx - r * 0.14f, my - r * 0.2f, r * 0.2f, r * 0.2f);
                }
            }
        }

        private static void DrawVikingHelmet(Graphics g, float hx, float hy, float r, float alpha)
        {
            Color horn1 = A(alpha, 250, 244, 225), horn2 = A(alpha, 200, 185, 150);
            for (int side = -1; side <= 1; side += 2)
            {
                using (GraphicsPath horn = new GraphicsPath())
                {
                    float bx = hx + side * r * 0.72f, by = hy - r * 0.62f;
                    horn.AddBezier(new PointF(bx, by - r * 0.12f), new PointF(bx + side * r * 0.55f, by - r * 0.2f),
                        new PointF(bx + side * r * 0.7f, by - r * 0.7f), new PointF(bx + side * r * 0.55f, by - r * 1.1f));
                    horn.AddBezier(new PointF(bx + side * r * 0.55f, by - r * 1.1f), new PointF(bx + side * r * 0.5f, by - r * 0.6f),
                        new PointF(bx + side * r * 0.25f, by - r * 0.35f), new PointF(bx - side * r * 0.05f, by - r * 0.4f));
                    horn.CloseFigure();
                    FillLinear(g, horn, horn1, horn2, false);
                }
            }
            using (GraphicsPath dome = new GraphicsPath())
            {
                dome.AddArc(hx - r * 0.95f, hy - r * 1.12f, r * 1.9f, r * 1.4f, 180, 180);
                dome.CloseFigure();
                FillLinear(g, dome, A(alpha, 225, 232, 240), A(alpha, 130, 140, 155), false);
            }
            using (GraphicsPath band = VectorIcons.CreateRoundedRect(new RectangleF(hx - r * 0.98f, hy - r * 0.52f, r * 1.96f, r * 0.24f), r * 0.1f))
            {
                FillLinear(g, band, A(alpha, 220, 170, 80), A(alpha, 150, 100, 30), true);
            }
            using (SolidBrush rivet = new SolidBrush(A(alpha, 255, 236, 160)))
            {
                for (int i = -2; i <= 2; i++) g.FillEllipse(rivet, hx + i * r * 0.36f - r * 0.05f, hy - r * 0.45f, r * 0.1f, r * 0.1f);
            }
            using (GraphicsPath ridge = VectorIcons.CreateRoundedRect(new RectangleF(hx - r * 0.1f, hy - r * 1.12f, r * 0.2f, r * 0.62f), r * 0.08f))
            {
                FillLinear(g, ridge, A(alpha, 220, 170, 80), A(alpha, 150, 100, 30), false);
            }
        }

        private static void DrawStockingCap(Graphics g, float hx, float hy, float r, float alpha, Color c1, Color c2, bool elf)
        {
            float brimW = r * 1.55f;
            float brimH = Math.Max(5f, r * 0.36f);
            float brimY = hy - r * 0.82f;
            float tipX = hx + r * (elf ? 1.3f : 1.15f);
            float tipY = brimY - r * (elf ? 0.55f : 0.25f);
            float peak = elf ? 1.75f : 1.55f;

            using (GraphicsPath hatPath = new GraphicsPath())
            {
                hatPath.AddBezier(new PointF(hx - brimW * 0.44f, brimY - 2f), new PointF(hx - brimW * 0.48f, brimY - r * 0.85f),
                    new PointF(hx - r * 0.35f, brimY - r * peak), new PointF(hx - r * 0.05f, brimY - r * peak));
                hatPath.AddBezier(new PointF(hx - r * 0.05f, brimY - r * peak), new PointF(hx + r * 0.55f, brimY - r * peak),
                    new PointF(tipX + r * 0.2f, brimY - r * 0.95f), new PointF(tipX, tipY));
                hatPath.AddBezier(new PointF(tipX, tipY), new PointF(tipX - r * 0.3f, tipY - r * 0.4f),
                    new PointF(hx + r * 0.65f, brimY - r * 0.85f), new PointF(hx + brimW * 0.44f, brimY - 2f));
                hatPath.CloseFigure();
                FillLinear(g, hatPath, c1, c2, false);
            }

            RectangleF brimRect = new RectangleF(hx - brimW * 0.5f, brimY - brimH * 0.5f, brimW, brimH);
            using (GraphicsPath brimPath = VectorIcons.CreateRoundedRect(brimRect, brimH * 0.5f))
            {
                if (elf)
                {
                    FillLinear(g, brimPath, A(alpha, 235, 50, 60), A(alpha, 170, 20, 30), true);
                    using (Pen zig = new Pen(A(alpha, 255, 220, 80), Math.Max(1f, r * 0.06f)))
                    {
                        int n = 6;
                        PointF[] zz = new PointF[n + 1];
                        for (int i = 0; i <= n; i++)
                        {
                            zz[i] = new PointF(brimRect.Left + brimRect.Width * i / n, brimRect.Top + brimH * ((i % 2 == 0) ? 0.3f : 0.7f));
                        }
                        g.DrawLines(zig, zz);
                    }
                }
                else
                {
                    FillLinear(g, brimPath, A(alpha, 255, 255, 255), A(alpha, 225, 230, 240), true);
                }
            }

            float pomR = Math.Max(4f, r * (elf ? 0.24f : 0.32f));
            if (elf)
            {
                Glossy(g, new RectangleF(tipX - pomR, tipY - pomR, pomR * 2f, pomR * 2f), A(alpha, 255, 240, 140), A(alpha, 200, 140, 20));
                using (SolidBrush slot = new SolidBrush(A(alpha, 120, 80, 10)))
                {
                    g.FillEllipse(slot, tipX - pomR * 0.25f, tipY + pomR * 0.2f, pomR * 0.5f, pomR * 0.5f);
                }
            }
            else
            {
                Glossy(g, new RectangleF(tipX - pomR, tipY - pomR, pomR * 2f, pomR * 2f), A(alpha, 255, 255, 255), A(alpha, 215, 222, 235));
            }
        }

        private static void DrawAntlers(Graphics g, float hx, float hy, float r, float alpha)
        {
            using (Pen antler = RoundPen(A(alpha, 150, 100, 55), Math.Max(1.6f, r * 0.13f)))
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float bx = hx + side * r * 0.38f, by = hy - r * 0.85f;
                    g.DrawLine(antler, bx, by, bx + side * r * 0.45f, by - r * 0.8f);
                    g.DrawLine(antler, bx + side * r * 0.2f, by - r * 0.36f, bx + side * r * 0.62f, by - r * 0.42f);
                    g.DrawLine(antler, bx + side * r * 0.36f, by - r * 0.62f, bx + side * r * 0.18f, by - r * 0.98f);
                    g.DrawLine(antler, bx + side * r * 0.55f, by - r * 0.43f, bx + side * r * 0.72f, by - r * 0.75f);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Glossy(g, new RectangleF(hx + side * r * 0.62f - r * 0.18f, hy - r * 0.98f, r * 0.36f, r * 0.24f), A(alpha, 255, 120, 130), A(alpha, 170, 14, 30));
            }
        }

        private static void DrawHeadphones(Graphics g, float hx, float hy, float r, float alpha)
        {
            using (Pen band = RoundPen(A(alpha, 50, 54, 66), Math.Max(1.6f, r * 0.16f)))
            {
                g.DrawArc(band, hx - r * 1.02f, hy - r * 1.14f, r * 2.04f, r * 1.9f, 190, 160);
            }
            using (Pen bandHi = RoundPen(A(alpha, 120, 200, 200, 210), Math.Max(0.8f, r * 0.05f)))
            {
                g.DrawArc(bandHi, hx - r * 0.98f, hy - r * 1.1f, r * 1.96f, r * 1.82f, 215, 60);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float cx = hx + side * r * 0.95f;
                RectangleF cup = new RectangleF(cx - r * 0.24f, hy - r * 0.42f, r * 0.48f, r * 0.72f);
                using (GraphicsPath p = VectorIcons.CreateRoundedRect(cup, r * 0.2f))
                {
                    FillLinear(g, p, A(alpha, 245, 70, 80), A(alpha, 170, 20, 34), false);
                }
                using (SolidBrush pad = new SolidBrush(A(alpha, 40, 42, 50)))
                {
                    g.FillEllipse(pad, cx - side * r * 0.16f - r * 0.1f, hy - r * 0.32f, r * 0.2f, r * 0.52f);
                }
            }
        }

        private static void DrawPirateHat(Graphics g, float hx, float hy, float r, float alpha)
        {
            float baseY = hy - r * 0.62f;
            using (GraphicsPath hat = new GraphicsPath())
            {
                hat.AddBezier(new PointF(hx - r * 1.25f, baseY - r * 0.25f), new PointF(hx - r * 0.9f, baseY - r * 1.25f),
                    new PointF(hx + r * 0.9f, baseY - r * 1.25f), new PointF(hx + r * 1.25f, baseY - r * 0.25f));
                hat.AddBezier(new PointF(hx + r * 1.25f, baseY - r * 0.25f), new PointF(hx + r * 0.7f, baseY + r * 0.1f),
                    new PointF(hx - r * 0.7f, baseY + r * 0.1f), new PointF(hx - r * 1.25f, baseY - r * 0.25f));
                hat.CloseFigure();
                FillLinear(g, hat, A(alpha, 60, 62, 72), A(alpha, 20, 20, 26), false);
            }
            using (Pen trim = new Pen(A(alpha, 230, 180, 60), Math.Max(1f, r * 0.07f)))
            {
                g.DrawBezier(trim, new PointF(hx + r * 1.2f, baseY - r * 0.22f), new PointF(hx + r * 0.7f, baseY + r * 0.05f),
                    new PointF(hx - r * 0.7f, baseY + r * 0.05f), new PointF(hx - r * 1.2f, baseY - r * 0.22f));
            }
            // Skull and crossbones
            float sx = hx, sy = baseY - r * 0.55f, sr = r * 0.17f;
            using (Pen bone = RoundPen(A(alpha, 245, 245, 240), Math.Max(1f, r * 0.07f)))
            {
                g.DrawLine(bone, sx - sr * 1.6f, sy + sr * 1.7f, sx + sr * 1.6f, sy + sr * 0.5f);
                g.DrawLine(bone, sx - sr * 1.6f, sy + sr * 0.5f, sx + sr * 1.6f, sy + sr * 1.7f);
            }
            using (SolidBrush skull = new SolidBrush(A(alpha, 245, 245, 240)))
            {
                g.FillEllipse(skull, sx - sr, sy - sr, sr * 2f, sr * 1.9f);
            }
            using (SolidBrush eye = new SolidBrush(A(alpha, 20, 20, 26)))
            {
                g.FillEllipse(eye, sx - sr * 0.6f, sy - sr * 0.2f, sr * 0.5f, sr * 0.5f);
                g.FillEllipse(eye, sx + sr * 0.1f, sy - sr * 0.2f, sr * 0.5f, sr * 0.5f);
            }
        }
    }
}
