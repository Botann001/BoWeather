using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using BoWeather.Particles;

namespace BoWeather
{
    public class ChristmasLightsItem
    {
        private static readonly Color[] BulbPalette = new Color[]
        {
            Color.FromArgb(32, 210, 145),
            Color.FromArgb(42, 193, 225),
            Color.FromArgb(239, 119, 187),
            Color.FromArgb(255, 235, 151),
            Color.FromArgb(181, 112, 244),
            Color.FromArgb(255, 86, 91),
            Color.FromArgb(255, 184, 54)
        };

        public float X1;
        public float Y1;
        public float X2;
        public float Y2;
        public float SagDepth;
        public bool IsGrabbedHandle1 = false;
        public bool IsGrabbedHandle2 = false;
        public bool IsGrabbedBody = false;
        public bool IsHovered = false;
        public int HoverPart = 0; // 0=none, 1=delete, 2=handle1, 3=handle2, 4=body

        public ChristmasLightsItem(float x1, float y1, float x2, float y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            RecalculateSag();
        }

        public void RecalculateSag()
        {
            float dx = X2 - X1;
            float dy = Y2 - Y1;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            SagDepth = Math.Min(90f, Math.Max(16f, dist * 0.08f));
        }

        public PointF GetMidpoint()
        {
            return new PointF((X1 + X2) * 0.5f, (Y1 + Y2) * 0.5f);
        }

        public RectangleF GetDeleteButtonBounds()
        {
            PointF mid = GetMidpoint();
            float my = mid.Y + SagDepth + 18f;
            return new RectangleF(mid.X - 10f, my - 10f, 20f, 20f);
        }

        public RectangleF GetHandle1Bounds()
        {
            return new RectangleF(X1 - 14f, Y1 - 14f, 28f, 28f);
        }

        public RectangleF GetHandle2Bounds()
        {
            return new RectangleF(X2 - 14f, Y2 - 14f, 28f, 28f);
        }

        public PointF GetBezierPoint(float t)
        {
            float u = 1f - t;
            PointF mid = GetMidpoint();
            float ctrl1X = X1 + (mid.X - X1) * 0.55f;
            float ctrl1Y = mid.Y + SagDepth;
            float ctrl2X = mid.X + (X2 - mid.X) * 0.45f;
            float ctrl2Y = mid.Y + SagDepth;

            float x = u * u * u * X1 + 3f * u * u * t * ctrl1X + 3f * u * t * t * ctrl2X + t * t * t * X2;
            float y = u * u * u * Y1 + 3f * u * u * t * ctrl1Y + 3f * u * t * t * ctrl2Y + t * t * t * Y2;
            return new PointF(x, y);
        }

        public bool IsNearWire(float px, float py, float maxDist = 20f)
        {
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                PointF pt = GetBezierPoint(t);
                float dx = px - pt.X;
                float dy = py - pt.Y;
                if (dx * dx + dy * dy <= maxDist * maxDist)
                {
                    return true;
                }
            }
            return false;
        }

        public void Draw(Graphics g, float animTick, bool isDarkMode)
        {

            PointF mid = GetMidpoint();
            float ctrl1X = X1 + (mid.X - X1) * 0.55f;
            float ctrl1Y = mid.Y + SagDepth;
            float ctrl2X = mid.X + (X2 - mid.X) * 0.45f;
            float ctrl2Y = mid.Y + SagDepth;

            // 1. Draw Catenary Wire
            using (GraphicsPath wirePath = new GraphicsPath())
            {
                wirePath.AddBezier(
                    new PointF(X1, Y1),
                    new PointF(ctrl1X, ctrl1Y),
                    new PointF(ctrl2X, ctrl2Y),
                    new PointF(X2, Y2));

                using (Pen shadowPen = new Pen(Color.FromArgb(65, 10, 23, 18), 3.6f))
                using (Pen wirePen = new Pen(Color.FromArgb(245, 30, 53, 43), 1.8f))
                using (Pen highlightPen = new Pen(Color.FromArgb(110, 150, 174, 145), 0.6f))
                {
                    shadowPen.StartCap = shadowPen.EndCap = LineCap.Round;
                    wirePen.StartCap = wirePen.EndCap = LineCap.Round;
                    g.DrawPath(shadowPen, wirePath);
                    g.DrawPath(wirePen, wirePath);
                    g.DrawPath(highlightPen, wirePath);
                }
            }

            // 2. Hanging Colored Bulbs along wire
            float dx = X2 - X1;
            float dy = Y2 - Y1;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            int bulbCount = Math.Max(4, (int)(dist / 30f));

            for (int b = 1; b < bulbCount; b++)
            {
                float t = (float)b / bulbCount;
                PointF pt = GetBezierPoint(t);
                Color bulbCol = BulbPalette[(b - 1) % BulbPalette.Length];
                // Twinkle: each bulb fades between dim and full brightness on its own offset phase
                float wave = (float)(0.5 + 0.5 * Math.Sin(animTick * 2.2f + b * 2.4f));
                float pulse = 0.18f + 0.82f * wave * wave * (3f - 2f * wave);
                DrawBulb(g, pt, bulbCol, pulse, isDarkMode);
            }

            // 3. Handles & Delete Button
            // Following reference video: When hovered or interacted, show handles and delete (X) button
            bool showControls = IsHovered || IsGrabbedHandle1 || IsGrabbedHandle2 || IsGrabbedBody;

            if (showControls)
            {
                // Resize/Stretch Handles (Left & Right)
                DrawHandle(g, X1, Y1, IsGrabbedHandle1, HoverPart == 2);
                DrawHandle(g, X2, Y2, IsGrabbedHandle2, HoverPart == 3);

                // Delete Button (X) above center
                RectangleF delRect = GetDeleteButtonBounds();
                bool isDelHover = (HoverPart == 1);
                ChristmasManager.DrawDeleteButton(g, delRect.X + delRect.Width * 0.5f, delRect.Y + delRect.Height * 0.5f, isDelHover);
            }
            else
            {
                // When not hovered, draw subtle unobtrusive anchor pins so lights look clean on desktop!
                using (SolidBrush pinBrush = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                {
                    g.FillEllipse(pinBrush, X1 - 3f, Y1 - 3f, 6f, 6f);
                    g.FillEllipse(pinBrush, X2 - 3f, Y2 - 3f, 6f, 6f);
                }
            }
        }

        private static void DrawBulb(Graphics g, PointF anchor, Color color, float pulse, bool isDarkMode)
        {
            float centerY = anchor.Y + 7.5f;
            float glowRadius = 20f;

            // Velvety smooth radial optical bloom (zero hard edges, cached sprite!)
            int glowAlpha = (int)((isDarkMode ? 145 : 105) * pulse);
            ChristmasAssets.DrawSoftGlow(g, anchor.X, centerY, glowRadius, color, glowAlpha);

            // Tiny dark socket & cord stem
            using (Pen stem = new Pen(Color.FromArgb(245, 33, 57, 44), 1.5f))
            using (SolidBrush socket = new SolidBrush(Color.FromArgb(255, 34, 54, 42)))
            {
                g.DrawLine(stem, anchor.X, anchor.Y, anchor.X, anchor.Y + 2.5f);
                g.FillRectangle(socket, anchor.X - 2.0f, anchor.Y + 0.8f, 4.0f, 3.0f);
            }

            // Round-oval glowing glass bulb matching modern festive fairy lights
            float bw = 10.6f;
            float bh = 11.4f;
            float bx = anchor.X - bw * 0.5f;
            float by = anchor.Y + 2.8f;
            // pulse 0..1: dim (unlit glass) -> fully lit
            float lit = Math.Max(0f, Math.Min(1f, pulse));
            float dimF = 0.42f + 0.58f * lit;
            Color baseColor = Color.FromArgb(255, (int)(color.R * dimF), (int)(color.G * dimF), (int)(color.B * dimF));
            int boost = (int)(30 + 80 * lit);
            Color brightColor = Color.FromArgb(255,
                Math.Min(255, baseColor.R + boost), Math.Min(255, baseColor.G + boost), Math.Min(255, baseColor.B + boost));
            using (LinearGradientBrush fill = new LinearGradientBrush(
                new PointF(bx, by), new PointF(bx + bw, by + bh), brightColor, baseColor))
            {
                g.FillEllipse(fill, bx, by, bw, bh);
            }

            // Soft bright white-gold inner core & specular gleam
            using (SolidBrush core = new SolidBrush(Color.FromArgb((int)(160 * pulse), 255, 255, 240)))
            using (SolidBrush glint = new SolidBrush(Color.FromArgb((int)(110 + 120 * lit), 255, 255, 255)))
            {
                g.FillEllipse(core, anchor.X - 2.4f, centerY - 2.0f, 4.8f, 4.8f);
                g.FillEllipse(glint, anchor.X - 2.5f, by + 1.5f, 2.2f, 2.8f);
            }
        }

        private void DrawHandle(Graphics g, float hx, float hy, bool isGrabbed, bool isHover)
        {
            float baseR = isGrabbed ? 14f : (isHover ? 13f : 10f);

            // Outer golden glow
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(isGrabbed ? 120 : (isHover ? 90 : 50), 250, 204, 21)))
            {
                g.FillEllipse(halo, hx - baseR * 1.5f, hy - baseR * 1.5f, baseR * 3f, baseR * 3f);
            }

            // Outer ring
            using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(240, 30, 36, 45)))
            {
                g.FillEllipse(bgBrush, hx - baseR, hy - baseR, baseR * 2f, baseR * 2f);
            }

            using (Pen ringPen = new Pen(isHover || isGrabbed ? Color.FromArgb(255, 255, 215, 0) : Color.White, 2f))
            {
                g.DrawEllipse(ringPen, hx - baseR, hy - baseR, baseR * 2f, baseR * 2f);
            }

            // Center gold core
            float coreR = baseR * 0.42f;
            using (SolidBrush coreBrush = new SolidBrush(Color.FromArgb(255, 250, 204, 21)))
            {
                g.FillEllipse(coreBrush, hx - coreR, hy - coreR, coreR * 2f, coreR * 2f);
            }
        }
    }

    public class ChristmasStarItem
    {
        public float X;
        public float Y;
        public float Size = 48f;
        public float Scale = 1.0f;
        public bool IsGrabbed = false;
        public float GrabOffsetX = 0f;
        public float GrabOffsetY = 0f;
        public IntPtr AttachedWindow = IntPtr.Zero;
        public float WindowOffsetX = 0f;
        public float WindowOffsetY = 0f;
        public bool IsHovered = false;
        public bool HoverDelete = false;

        public ChristmasStarItem(float x, float y, float size = 48f)
        {
            X = x;
            Y = y;
            Size = size;
        }

        public RectangleF GetBounds()
        {
            float s = Size * Scale;
            return new RectangleF(X - s * 0.5f, Y - s * 0.5f, s, s);
        }

        public RectangleF GetDeleteButtonBounds()
        {
            float s = Size * Scale;
            return new RectangleF(X + s * 0.5f - 8f, Y - s * 0.5f - 8f, 18f, 18f);
        }

        public void Draw(Graphics g, float animTick)
        {
            float size = Size * Scale * 1.25f;
            float twinkle = (float)(0.75 + 0.25 * Math.Sin(animTick * 2.2f + X * 0.015f));

            // Warm velvety golden aura behind the star
            ChristmasAssets.DrawSoftGlow(g, X, Y, size * 0.72f, Color.FromArgb(255, 215, 45), (int)(110 * twinkle));

            // Draw vector star (same style as the picker icon)
            if (!ChristmasVectorDecor.Draw(g, "star", X, Y, size, size, animTick))
            {
                float rOut = Size * Scale * 0.5f;
                float rIn = rOut * 0.42f;
                ChristmasManager.DrawStarPolygon(g, X, Y, rOut, rIn, Color.FromArgb(255, 255, 235, 110), Color.FromArgb(255, 235, 145, 20));
            }

            // Animated 4-point sparkle glint
            float sx = X - size * 0.14f;
            float sy = Y - size * 0.16f;
            float ray = 4.5f * twinkle * Scale;
            using (Pen sp = new Pen(Color.FromArgb((int)(220 * twinkle), 255, 255, 240), 1.4f))
            {
                sp.StartCap = LineCap.Round;
                sp.EndCap = LineCap.Round;
                g.DrawLine(sp, sx - ray, sy, sx + ray, sy);
                g.DrawLine(sp, sx, sy - ray, sx, sy + ray);
            }

            // Delete (X) button on hover
            if (IsHovered || HoverDelete)
            {
                RectangleF delRect = GetDeleteButtonBounds();
                ChristmasManager.DrawDeleteButton(g, delRect.X + delRect.Width * 0.5f, delRect.Y + delRect.Height * 0.5f, HoverDelete);
            }
        }
    }

    public class ChristmasTreeItem
    {
        public float X;
        public float Y;
        public float Width = 132f;
        public float Height = 180f;
        public float Scale = 1.0f;
        public bool IsGrabbed = false;
        public float GrabOffsetX = 0f;
        public float GrabOffsetY = 0f;
        public IntPtr AttachedWindow = IntPtr.Zero;
        public float WindowOffsetX = 0f;
        public float WindowOffsetY = 0f;
        public bool IsHovered = false;
        public bool HoverDelete = false;

        private struct BaubleInfo
        {
            public float XRel, YRel, Radius;
            public Color Color;
            public BaubleInfo(float xr, float yr, float r, Color c) { XRel = xr; YRel = yr; Radius = r; Color = c; }
        }

        private struct LightInfo
        {
            public float XRel, YRel;
            public Color Color;
            public float Phase;
            public LightInfo(float xr, float yr, Color c, float p) { XRel = xr; YRel = yr; Color = c; Phase = p; }
        }

        private static readonly BaubleInfo[] _baubles = new BaubleInfo[]
        {
            new BaubleInfo(0.04f,  -0.67f, 6.2f, Color.FromArgb(255, 85, 145)),  // Candy Pink (top cone)
            new BaubleInfo(-0.14f, -0.56f, 5.8f, Color.FromArgb(125, 215, 255)), // Sky Blue (upper left)
            new BaubleInfo(-0.22f, -0.39f, 6.8f, Color.FromArgb(242, 34, 52)),   // Ruby Red (mid left)
            new BaubleInfo(0.26f,  -0.37f, 7.0f, Color.FromArgb(255, 185, 15)),  // Shiny Gold (mid right)
            new BaubleInfo(-0.28f, -0.22f, 6.5f, Color.FromArgb(125, 215, 255)), // Sky Blue (lower left)
            new BaubleInfo(-0.07f, -0.15f, 7.0f, Color.FromArgb(255, 185, 15)),  // Shiny Gold (lower mid-left)
            new BaubleInfo(0.30f,  -0.20f, 6.5f, Color.FromArgb(255, 85, 145)),  // Candy Pink (lower right)
            new BaubleInfo(0.06f,  -0.07f, 7.0f, Color.FromArgb(242, 34, 52))    // Ruby Red (bottom center)
        };

        private static readonly LightInfo[] _fairyLights = new LightInfo[]
        {
            new LightInfo(0.17f,  -0.65f, Color.FromArgb(255, 240, 130), 0.0f),
            new LightInfo(-0.04f, -0.60f, Color.FromArgb(255, 215, 75),  1.3f),
            new LightInfo(0.09f,  -0.54f, Color.FromArgb(255, 175, 65),  2.6f),
            new LightInfo(-0.03f, -0.44f, Color.FromArgb(255, 248, 155), 0.9f),
            new LightInfo(0.12f,  -0.42f, Color.FromArgb(255, 215, 75),  3.2f),
            new LightInfo(-0.13f, -0.31f, Color.FromArgb(255, 240, 130), 1.8f),
            new LightInfo(0.09f,  -0.29f, Color.FromArgb(255, 185, 85),  4.1f),
            new LightInfo(0.20f,  -0.30f, Color.FromArgb(255, 248, 165), 2.5f),
            new LightInfo(-0.30f, -0.14f, Color.FromArgb(255, 215, 75),  0.6f),
            new LightInfo(-0.17f, -0.13f, Color.FromArgb(255, 248, 165), 3.7f),
            new LightInfo(0.22f,  -0.11f, Color.FromArgb(255, 240, 130), 1.5f),
            new LightInfo(0.34f,  -0.14f, Color.FromArgb(255, 215, 75),  4.8f)
        };

        public ChristmasTreeItem(float x, float y)
        {
            X = x;
            Y = y;
        }

        public RectangleF GetBounds()
        {
            float w = Width * Scale;
            float h = Height * Scale;
            return new RectangleF(X - w * 0.5f, Y - h, w, h);
        }

        public RectangleF GetDeleteButtonBounds()
        {
            float w = Width * Scale;
            float h = Height * Scale;
            return new RectangleF(X + w * 0.42f - 10f, Y - h + 10f - 10f, 20f, 20f);
        }

        public void Draw(Graphics g, float animTick)
        {
            float cx = X;
            float cy = Y;
            float w = Width * Scale;
            float h = Height * Scale;

            // 0. Soft contact shadow on ground / taskbar (fast concentric alpha)
            float shadowW = w * 0.88f;
            float shadowH = 12f * Scale;
            using (SolidBrush shOuter = new SolidBrush(Color.FromArgb(42, 15, 25, 40)))
            using (SolidBrush shInner = new SolidBrush(Color.FromArgb(62, 15, 25, 40)))
            {
                g.FillEllipse(shOuter, cx - shadowW * 0.5f, cy - shadowH * 0.5f, shadowW, shadowH);
                g.FillEllipse(shInner, cx - shadowW * 0.34f, cy - shadowH * 0.36f, shadowW * 0.68f, shadowH * 0.72f);
            }

            // 1. Trunk (rounded warm wood with vertical grain lines)
            float trunkW = w * 0.17f;
            float trunkH = h * 0.13f;
            RectangleF trunkRect = new RectangleF(cx - trunkW * 0.5f, cy - trunkH, trunkW, trunkH);
            using (GraphicsPath tp = VectorIcons.CreateRoundedRect(trunkRect, 4f))
            {
                using (LinearGradientBrush tGrad = new LinearGradientBrush(
                    new PointF(trunkRect.Left, trunkRect.Top),
                    new PointF(trunkRect.Right, trunkRect.Top),
                    Color.FromArgb(255, 205, 125, 58),
                    Color.FromArgb(255, 145, 78, 30)))
                {
                    g.FillPath(tGrad, tp);
                }
                using (Pen grain = new Pen(Color.FromArgb(50, 255, 255, 255), 1f))
                {
                    g.DrawLine(grain, cx - trunkW * 0.18f, cy - trunkH + 2f, cx - trunkW * 0.18f, cy - 1f);
                    g.DrawLine(grain, cx + trunkW * 0.15f, cy - trunkH + 2f, cx + trunkW * 0.15f, cy - 2f);
                }
                using (Pen tRim = new Pen(Color.FromArgb(90, 85, 42, 15), 1f))
                {
                    g.DrawPath(tRim, tp);
                }
            }

            // 2. The 4 Cascading Pine Tiers (Bottom Tier 4 up to Top Tier 1)
            float baseCy = cy - trunkH * 0.42f;

            DrawTier(g, cx, baseCy, w * 1.00f, h * 0.38f, 5, 4);
            DrawTier(g, cx, baseCy - h * 0.18f, w * 0.84f, h * 0.35f, 4, 3);
            DrawTier(g, cx, baseCy - h * 0.35f, w * 0.67f, h * 0.33f, 3, 2);
            DrawTier(g, cx, baseCy - h * 0.52f, w * 0.48f, h * 0.35f, 3, 1);

            // 3. Snow mounds resting naturally on branch tips & shoulders
            DrawTreeSnow(g, cx, baseCy, w, h);

            // 4. Fairy Light Garlands with twinkling warm glow
            DrawFairyLights(g, cx, cy, w, h, animTick);

            // 5. Glossy Colorful Baubles
            DrawBaubles(g, cx, cy, w, h);

            // 6. Radiant Golden Star on peak
            float starCy = baseCy - h * 0.84f;
            DrawPeakStar(g, cx, starCy, 12.5f, animTick);

            // 7. Delete Button (X) on hover
            if (IsHovered || HoverDelete)
            {
                RectangleF delRect = GetDeleteButtonBounds();
                ChristmasManager.DrawDeleteButton(g, delRect.X + delRect.Width * 0.5f, delRect.Y + delRect.Height * 0.5f, HoverDelete);
            }
        }

        private void DrawTier(Graphics g, float cx, float cy, float tw, float th, int lobes, int tierIdx)
        {
            float halfW = tw * 0.5f;
            float topY = cy - th;
            float botY = cy;

            using (GraphicsPath path = new GraphicsPath())
            {
                PointF topPt = new PointF(cx, topY);
                PointF rightTip = new PointF(cx + halfW, botY - th * 0.08f);
                PointF leftTip = new PointF(cx - halfW, botY - th * 0.08f);

                PointF ctrlR1 = new PointF(cx + halfW * 0.22f, topY + th * 0.22f);
                PointF ctrlR2 = new PointF(cx + halfW * 0.96f, topY + th * 0.68f);
                path.AddBezier(topPt, ctrlR1, ctrlR2, rightTip);

                float lobeW = tw / lobes;
                for (int i = lobes - 1; i >= 0; i--)
                {
                    float xRight = (cx - halfW) + (i + 1) * lobeW;
                    float xLeft = (cx - halfW) + i * lobeW;

                    float yOuterR = (i == lobes - 1) ? (botY - th * 0.08f) : (botY - 2.5f);
                    float yOuterL = (i == 0) ? (botY - th * 0.08f) : (botY - 2.5f);
                    float yDip = botY + th * 0.16f;

                    path.AddBezier(
                        new PointF(xRight, yOuterR),
                        new PointF(xRight - lobeW * 0.15f, yDip),
                        new PointF(xLeft + lobeW * 0.15f, yDip),
                        new PointF(xLeft, yOuterL)
                    );
                }

                PointF ctrlL2 = new PointF(cx - halfW * 0.96f, topY + th * 0.68f);
                PointF ctrlL1 = new PointF(cx - halfW * 0.22f, topY + th * 0.22f);
                path.AddBezier(leftTip, ctrlL2, ctrlL1, topPt);
                path.CloseFigure();

                Color cTop = Color.FromArgb(255, 96, 226, 118);
                Color cMid = Color.FromArgb(255, 62, 198, 92);
                Color cBot = Color.FromArgb(255, 38, 154, 68);

                using (LinearGradientBrush grad = new LinearGradientBrush(
                    new PointF(cx, topY),
                    new PointF(cx, botY + 8f),
                    cTop, cBot))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new Color[] { cTop, cMid, cBot };
                    cb.Positions = new float[] { 0f, 0.45f, 1f };
                    grad.InterpolationColors = cb;
                    g.FillPath(grad, path);
                }

                using (Pen rim = new Pen(Color.FromArgb(95, 24, 115, 50), 1f))
                {
                    g.DrawPath(rim, path);
                }

                if (tierIdx < 4)
                {
                    using (GraphicsPath shadowPath = new GraphicsPath())
                    {
                        shadowPath.AddEllipse(cx - halfW * 0.88f, botY - 2f, tw * 0.88f, 12f);
                        using (SolidBrush sBrush = new SolidBrush(Color.FromArgb(70, 18, 80, 35)))
                        {
                            g.FillPath(sBrush, shadowPath);
                        }
                    }
                }
            }
        }

        private void DrawTreeSnow(Graphics g, float cx, float cy, float w, float h)
        {
            DrawSnowPuff(g, cx - w * 0.46f, cy - 2f, 14f, 7f);
            DrawSnowPuff(g, cx + w * 0.46f, cy - 2f, 14f, 7f);
            DrawSnowPuff(g, cx - w * 0.18f, cy + 2f, 12f, 6f);
            DrawSnowPuff(g, cx + w * 0.18f, cy + 2f, 12f, 6f);

            float t3Y = cy - h * 0.18f;
            DrawSnowPuff(g, cx - w * 0.38f, t3Y - 2f, 13f, 6.5f);
            DrawSnowPuff(g, cx + w * 0.38f, t3Y - 2f, 13f, 6.5f);
            DrawSnowPuff(g, cx, t3Y + 1.5f, 11f, 5.5f);

            float t2Y = cy - h * 0.35f;
            DrawSnowPuff(g, cx - w * 0.30f, t2Y - 2f, 12f, 6f);
            DrawSnowPuff(g, cx + w * 0.30f, t2Y - 2f, 12f, 6f);

            float t1Y = cy - h * 0.52f;
            DrawSnowPuff(g, cx - w * 0.21f, t1Y - 1.5f, 10f, 5f);
            DrawSnowPuff(g, cx + w * 0.21f, t1Y - 1.5f, 10f, 5f);
        }

        private void DrawSnowPuff(Graphics g, float px, float py, float pw, float ph)
        {
            float hw = pw * 0.5f;
            float hh = ph * 0.5f;

            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(75, 20, 70, 32)))
            {
                g.FillEllipse(shadow, px - hw - 1f, py - hh + 1.5f, pw + 2f, ph);
            }
            using (SolidBrush blueBase = new SolidBrush(Color.FromArgb(255, 220, 238, 252)))
            {
                g.FillEllipse(blueBase, px - hw, py - hh, pw, ph);
                g.FillEllipse(blueBase, px - hw * 0.4f, py - hh * 1.3f, pw * 0.55f, ph * 0.9f);
                g.FillEllipse(blueBase, px + hw * 0.1f, py - hh * 1.2f, pw * 0.50f, ph * 0.85f);
            }
            using (SolidBrush whiteTop = new SolidBrush(Color.FromArgb(255, 255, 255, 255)))
            {
                g.FillEllipse(whiteTop, px - hw + 0.8f, py - hh - 1f, pw - 1.6f, ph * 0.85f);
                g.FillEllipse(whiteTop, px - hw * 0.35f, py - hh * 1.3f, pw * 0.50f, ph * 0.80f);
                g.FillEllipse(whiteTop, px + hw * 0.15f, py - hh * 1.2f, pw * 0.45f, ph * 0.75f);
            }
        }

        private void DrawBaubles(Graphics g, float cx, float cy, float w, float h)
        {
            for (int i = 0; i < _baubles.Length; i++)
            {
                BaubleInfo b = _baubles[i];
                float bx = cx + b.XRel * w;
                float by = cy + b.YRel * h;
                float br = b.Radius;
                Color c = b.Color;

                // Gold hanger cap
                using (SolidBrush cap = new SolidBrush(Color.FromArgb(255, 252, 212, 85)))
                {
                    g.FillRectangle(cap, bx - br * 0.30f, by - br - 3f, br * 0.60f, 3.2f);
                }
                using (Pen capWire = new Pen(Color.FromArgb(210, 165, 125, 25), 1f))
                {
                    g.DrawArc(capWire, bx - br * 0.22f, by - br - 4.5f, br * 0.44f, 3.2f, 180, 180);
                }

                // Glossy spherical body (fast LinearGradientBrush instead of PathGradientBrush)
                Color darkC = Color.FromArgb(
                    (int)(c.R * 0.42f),
                    (int)(c.G * 0.42f),
                    (int)(c.B * 0.42f));
                Color lightC = Color.FromArgb(255,
                    Math.Min(255, (int)(c.R * 1.35f)),
                    Math.Min(255, (int)(c.G * 1.35f)),
                    Math.Min(255, (int)(c.B * 1.35f)));

                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new PointF(bx - br, by - br),
                    new PointF(bx + br, by + br),
                    lightC, darkC))
                {
                    g.FillEllipse(lgb, bx - br, by - br, br * 2f, br * 2f);
                }

                // Glossy highlights
                using (SolidBrush glint = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
                {
                    g.FillEllipse(glint, bx - br * 0.58f, by - br * 0.58f, br * 0.62f, br * 0.44f);
                }
                using (SolidBrush bounce = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
                {
                    g.FillEllipse(bounce, bx + br * 0.20f, by + br * 0.20f, br * 0.45f, br * 0.45f);
                }
            }
        }

        private void DrawFairyLights(Graphics g, float cx, float cy, float w, float h, float animTick)
        {
            for (int i = 0; i < _fairyLights.Length; i++)
            {
                LightInfo l = _fairyLights[i];
                float lx = cx + l.XRel * w;
                float ly = cy + l.YRel * h;

                float pulse = (float)(0.75 + 0.25 * Math.Sin(animTick * 3.2f + l.Phase));
                int alpha = (int)(255 * pulse);

                // Velvety warm fairy light bloom
                ChristmasAssets.DrawSoftGlow(g, lx, ly, 11f, l.Color, (int)(125 * pulse));
                // Bright white-gold core
                using (SolidBrush core = new SolidBrush(Color.FromArgb(alpha, 255, 255, 245)))
                {
                    g.FillEllipse(core, lx - 1.8f, ly - 1.8f, 3.6f, 3.6f);
                }
            }
        }

        private void DrawPeakStar(Graphics g, float cx, float cy, float r, float animTick)
        {
            float pulse = (float)(0.80 + 0.20 * Math.Sin(animTick * 2.8f));

            ChristmasAssets.DrawSoftGlow(g, cx, cy, r * 2.4f, Color.FromArgb(255, 220, 45), (int)(145 * pulse));

            ChristmasManager.DrawStarPolygon(g, cx, cy, r, r * 0.46f,
                Color.FromArgb(255, 255, 242, 85),
                Color.FromArgb(255, 248, 175, 18));
        }
    }

    public class ChristmasGiftItem
    {
        public float X;
        public float Y;
        public float Width = 48f;
        public float Height = 44f;
        public float Scale = 1.0f;
        public Color BoxColor;
        public Color RibbonColor;
        public bool IsGrabbed = false;
        public bool IsFalling = false;
        public float Vx = 0f;
        public float Vy = 0f;
        public float GrabOffsetX = 0f;
        public float GrabOffsetY = 0f;
        public IntPtr AttachedWindow = IntPtr.Zero;
        public float WindowOffsetX = 0f;
        public float WindowOffsetY = 0f;
        public bool IsHovered = false;
        public bool HoverDelete = false;

        public ChristmasGiftItem(float x, float y, Color boxColor, Color ribbonColor)
        {
            X = x;
            Y = y;
            BoxColor = boxColor;
            RibbonColor = ribbonColor;
        }

        public RectangleF GetBounds()
        {
            float w = Width * Scale;
            float h = Height * Scale;
            return new RectangleF(X - w * 0.5f, Y - h, w, h);
        }

        public RectangleF GetDeleteButtonBounds()
        {
            float w = Width * Scale;
            float h = Height * Scale;
            return new RectangleF(X + w * 0.5f + 2f - 9f, Y - h - 2f - 9f, 18f, 18f);
        }

        public void Draw(Graphics g, float alpha = 1.0f)
        {
            if (alpha <= 0.01f) return;
            alpha = Math.Max(0f, Math.Min(1f, alpha));

            float w = Width * Scale;
            float h = Height * Scale;
            // 1. Soft contact shadow under the gift box
            float shadowW = w * 1.18f;
            float shadowH = Math.Max(4f, h * 0.22f);
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb((int)(52 * alpha), 15, 25, 40)))
            {
                g.FillEllipse(shadowBrush, X - shadowW * 0.5f, Y - shadowH * 0.45f, shadowW, shadowH);
            }

            // 2. Gift box in this gift's own box/ribbon colours (same vector style as the picker icon)
            ChristmasVectorDecor.DrawGift(g, X, Y - h * 0.5f, w * 1.12f, h * 1.12f, BoxColor, RibbonColor, alpha);

            // 3. Delete Button (X) on hover
            if (IsHovered || HoverDelete)
            {
                RectangleF delRect = GetDeleteButtonBounds();
                ChristmasManager.DrawDeleteButton(g, delRect.X + delRect.Width * 0.5f, delRect.Y + delRect.Height * 0.5f, HoverDelete);
            }
        }
    }

    public class ChristmasOrnamentItem
    {
        public string Type;
        public float X;
        public float Y;
        public float Width = 58f;
        public float Height = 58f;
        public float Scale = 1.0f;
        public bool IsGrabbed = false;
        public float GrabOffsetX = 0f;
        public float GrabOffsetY = 0f;
        public IntPtr AttachedWindow = IntPtr.Zero;
        public float WindowOffsetX = 0f;
        public float WindowOffsetY = 0f;
        public bool IsHovered = false;
        public bool HoverDelete = false;

        public ChristmasOrnamentItem(string type, float x, float y)
        {
            Type = type;
            X = x;
            Y = y;
            if (type == "wreath" || type == "snowglobe") { Width = 66f; Height = 66f; }
            else if (type == "boat") { Width = 68f; Height = 60f; }
            else if (type == "candycane") { Width = 54f; Height = 68f; }
            else if (type == "stocking") { Width = 56f; Height = 66f; }
            else if (type == "candle") { Width = 52f; Height = 68f; }
            else if (type == "cocoa") { Width = 62f; Height = 60f; }
            else if (type == "bells") { Width = 68f; Height = 60f; }
            else if (type == "gingerbread") { Width = 58f; Height = 66f; }
            else if (type == "holly") { Width = 64f; Height = 56f; }
            else if (type == "santahat") { Width = 64f; Height = 58f; }
            else if (type == "redbauble" || type == "goldbauble") { Width = 56f; Height = 64f; }
            else if (type == "star") { Width = 64f; Height = 64f; }
            else if (type == "gift") { Width = 58f; Height = 58f; }
            else if (type == "snowman") { Width = 62f; Height = 68f; }
            else if (type == "reindeer") { Width = 64f; Height = 62f; }
            else if (type == "snowflake") { Width = 60f; Height = 60f; }
            else if (type == "lantern") { Width = 54f; Height = 66f; }
            else { Width = 58f; Height = 58f; }
        }

        public RectangleF GetBounds()
        {
            float w = Width * Scale;
            float h = Height * Scale;
            return new RectangleF(X - w * 0.5f, Y - h, w, h);
        }

        public RectangleF GetDeleteButtonBounds()
        {
            float w = Width * Scale;
            float h = Height * Scale;
            return new RectangleF(X + w * 0.5f - 8f, Y - h - 6f, 18f, 18f);
        }

        public void Draw(Graphics g, float animTick)
        {
            float w = Width * Scale;
            float h = Height * Scale;
            float cx = X;
            float cy = Y - h * 0.5f;

            // Subtle contact shadow flush beneath grounded items
            if (Type == "candle" || Type == "snowglobe" || Type == "cocoa" || Type == "boat" || Type == "santahat" || Type == "gingerbread" || Type == "snowman" || Type == "lantern")
            {
                float sw = w * 0.72f;
                float sh = 7f * Scale;
                using (SolidBrush shBrush = new SolidBrush(Color.FromArgb(40, 15, 25, 40)))
                {
                    g.FillEllipse(shBrush, cx - sw * 0.5f, Y - sh * 0.65f, sw, sh);
                }
            }

            // 1. Draw Crisp HD Ornament Graphic + Live Festive Animations
            DrawOrnamentGraphic(g, Type, cx, cy, w, h, animTick);

            // 2. Delete Button (X) on hover
            if (IsHovered || HoverDelete)
            {
                RectangleF delRect = GetDeleteButtonBounds();
                ChristmasManager.DrawDeleteButton(g, delRect.X + delRect.Width * 0.5f, delRect.Y + delRect.Height * 0.5f, HoverDelete);
            }
        }

        private static void DrawOrnamentGraphic(Graphics g, string type, float cx, float cy, float w, float h, float animTick)
        {
            // Vector decorations (animated, sharp at any scale) take priority over PNG assets
            if (ChristmasVectorDecor.Draw(g, type, cx, cy, w, h, animTick)) return;

            if (ChristmasAssets.DrawIcon(g, type, cx, cy, w, h))
            {
                // Layer live subtle animations on top of the 3D assets!
                if (type == "candle")
                {
                    float flicker = (float)(0.75 + 0.25 * Math.Sin(animTick * 6.5f + cx * 0.1f) * Math.Cos(animTick * 4.1f));
                    float fy = cy - h * 0.34f;
                    ChristmasAssets.DrawSoftGlow(g, cx, fy, Math.Max(w, h) * 0.38f, Color.FromArgb(255, 210, 65), (int)(135 * flicker));
                }
                else if (type == "snowglobe")
                {
                    // Gentle swirling snow inside the crystal dome
                    float domeCy = cy - h * 0.08f;
                    float domeR = Math.Min(w, h) * 0.30f;
                    using (SolidBrush sf = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
                    {
                        for (int k = 0; k < 6; k++)
                        {
                            float phase = animTick * (0.9f + k * 0.18f) + k * 1.3f;
                            float fx = cx + (float)Math.Sin(phase * 1.4f + k) * domeR * 0.72f;
                            float fy = domeCy - domeR * 0.65f + ((phase * 8f) % (domeR * 1.25f));
                            float sz = (k % 2 == 0) ? 2.4f : 1.8f;
                            g.FillEllipse(sf, fx - sz * 0.5f, fy - sz * 0.5f, sz, sz);
                        }
                    }
                }
                else if (type == "cocoa")
                {
                    // Soft rising steam wisps above mug
                    float steamBaseY = cy - h * 0.36f;
                    for (int k = 0; k < 2; k++)
                    {
                        float t = ((animTick * 0.55f + k * 0.5f) % 1.0f);
                        int a = (int)(Math.Sin(t * Math.PI) * 125);
                        float sx = cx - w * 0.14f + k * w * 0.16f + (float)Math.Sin(t * 6.28f + k) * 3f;
                        float sy = steamBaseY - t * (h * 0.22f);
                        float sr = 3.2f + t * 3.0f;
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(Math.Max(0, a), 255, 255, 255)))
                        {
                            g.FillEllipse(sb, sx - sr, sy - sr * 0.7f, sr * 2f, sr * 1.4f);
                        }
                    }
                }
                else if (type == "redbauble" || type == "goldbauble")
                {
                    // Shimmering twinkle glint on the glossy bauble highlight
                    float tw = (float)(0.5 + 0.5 * Math.Sin(animTick * 2.4f + cx * 0.05f));
                    if (tw > 0.35f)
                    {
                        float gx = cx - w * 0.16f;
                        float gy = cy - h * 0.08f;
                        float ray = 4.0f * tw;
                        using (Pen gp = new Pen(Color.FromArgb((int)(210 * tw), 255, 255, 255), 1.3f))
                        {
                            gp.StartCap = LineCap.Round;
                            gp.EndCap = LineCap.Round;
                            g.DrawLine(gp, gx - ray, gy, gx + ray, gy);
                            g.DrawLine(gp, gx, gy - ray, gx, gy + ray);
                        }
                    }
                }
                return;
            }

            float r = Math.Min(w, h) * 0.5f;
            switch (type)
            {
                case "candle":
                    // Saucer base
                    using (SolidBrush saucer = new SolidBrush(Color.FromArgb(255, 230, 180, 50)))
                    {
                        g.FillEllipse(saucer, cx - 12f, cy + 10f, 24f, 8f);
                    }
                    using (Pen saucerRim = new Pen(Color.FromArgb(180, 160, 110, 20), 1f))
                    {
                        g.DrawEllipse(saucerRim, cx - 12f, cy + 10f, 24f, 8f);
                    }
                    // Red candle pillar
                    using (LinearGradientBrush cb = new LinearGradientBrush(
                        new PointF(cx - 6f, cy - 8f), new PointF(cx + 6f, cy - 8f),
                        Color.FromArgb(255, 235, 50, 60), Color.FromArgb(255, 160, 20, 30)))
                    {
                        g.FillRectangle(cb, cx - 6f, cy - 8f, 12f, 19f);
                    }
                    // Wax drips
                    using (SolidBrush drip = new SolidBrush(Color.FromArgb(245, 255, 245, 230)))
                    {
                        g.FillEllipse(drip, cx - 6f, cy - 10f, 12f, 5f);
                        g.FillEllipse(drip, cx - 4f, cy - 8f, 3.5f, 7f);
                    }
                    // Wick
                    using (Pen wick = new Pen(Color.FromArgb(50, 30, 20), 1.2f))
                    {
                        g.DrawLine(wick, cx, cy - 9f, cx, cy - 12f);
                    }
                    // Pulsing golden flame & halo
                    float flamePulse = (float)(0.80 + 0.20 * Math.Sin(animTick * 4.2f));
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb((int)(90 * flamePulse), 255, 215, 0)))
                    {
                        g.FillEllipse(glow, cx - 11f, cy - 24f, 22f, 22f);
                    }
                    using (SolidBrush flame = new SolidBrush(Color.FromArgb(255, 255, 215, 20)))
                    {
                        g.FillEllipse(flame, cx - 4.5f, cy - 22f, 9f, 13f);
                    }
                    using (SolidBrush core = new SolidBrush(Color.FromArgb(255, 255, 255, 240)))
                    {
                        g.FillEllipse(core, cx - 2f, cy - 18f, 4f, 7f);
                    }
                    break;

                case "redbauble":
                case "goldbauble":
                    bool isRed = (type == "redbauble");
                    Color ballColor = isRed ? Color.FromArgb(235, 35, 50) : Color.FromArgb(255, 195, 20);
                    Color darkColor = isRed ? Color.FromArgb(100, 10, 20) : Color.FromArgb(140, 95, 10);

                    // Hanger cap
                    using (SolidBrush cap = new SolidBrush(Color.FromArgb(255, 250, 212, 85)))
                    {
                        g.FillRectangle(cap, cx - 4f, cy - r * 0.82f - 4f, 8f, 4.5f);
                    }
                    using (Pen capWire = new Pen(Color.FromArgb(200, 160, 120, 25), 1.1f))
                    {
                        g.DrawArc(capWire, cx - 3f, cy - r * 0.82f - 7.5f, 6f, 5f, 180, 180);
                    }

                    // 3D Glass Sphere
                    float br = r * 0.82f;
                    using (GraphicsPath bp = new GraphicsPath())
                    {
                        bp.AddEllipse(cx - br, cy - br + 2f, br * 2f, br * 2f);
                        using (PathGradientBrush pgb = new PathGradientBrush(bp))
                        {
                            pgb.CenterPoint = new PointF(cx - br * 0.35f, cy - br * 0.35f + 2f);
                            pgb.CenterColor = Color.FromArgb(255,
                                Math.Min(255, (int)(ballColor.R * 1.55f)),
                                Math.Min(255, (int)(ballColor.G * 1.55f)),
                                Math.Min(255, (int)(ballColor.B * 1.55f)));
                            pgb.SurroundColors = new Color[] { darkColor };
                            g.FillPath(pgb, bp);
                        }
                    }
                    // Specular glint
                    using (SolidBrush glint = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
                    {
                        g.FillEllipse(glint, cx - br * 0.58f, cy - br * 0.58f + 2f, br * 0.62f, br * 0.44f);
                    }
                    using (SolidBrush bounce = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
                    {
                        g.FillEllipse(bounce, cx + br * 0.20f, cy + br * 0.20f + 2f, br * 0.45f, br * 0.45f);
                    }
                    break;

                case "wreath":
                    float wr = r * 0.85f;
                    using (Pen wp = new Pen(Color.FromArgb(255, 32, 145, 60), 6f))
                    {
                        g.DrawEllipse(wp, cx - wr, cy - wr - 1f, wr * 2f, wr * 2f);
                    }
                    using (Pen wp2 = new Pen(Color.FromArgb(255, 62, 198, 92), 2.5f))
                    {
                        g.DrawEllipse(wp2, cx - wr, cy - wr - 1f, wr * 2f, wr * 2f);
                    }
                    // Red berries
                    using (SolidBrush berry = new SolidBrush(Color.FromArgb(240, 35, 50)))
                    {
                        g.FillEllipse(berry, cx - wr * 0.7f, cy - wr * 0.7f - 1f, 5f, 5f);
                        g.FillEllipse(berry, cx + wr * 0.6f, cy - wr * 0.7f - 1f, 5f, 5f);
                        g.FillEllipse(berry, cx - wr * 0.85f, cy + 2f, 5f, 5f);
                        g.FillEllipse(berry, cx + wr * 0.75f, cy + 2f, 5f, 5f);
                    }
                    // Red bow at bottom
                    using (SolidBrush bow = new SolidBrush(Color.FromArgb(235, 30, 48)))
                    {
                        g.FillEllipse(bow, cx - 8f, cy + wr - 5f, 7f, 6f);
                        g.FillEllipse(bow, cx + 1f, cy + wr - 5f, 7f, 6f);
                        g.FillEllipse(bow, cx - 3f, cy + wr - 4f, 6f, 6f);
                        PointF[] ribL = new PointF[] { new PointF(cx - 2f, cy + wr), new PointF(cx - 7f, cy + wr + 8f), new PointF(cx - 4f, cy + wr + 7f) };
                        PointF[] ribR = new PointF[] { new PointF(cx + 2f, cy + wr), new PointF(cx + 7f, cy + wr + 8f), new PointF(cx + 4f, cy + wr + 7f) };
                        g.FillPolygon(bow, ribL);
                        g.FillPolygon(bow, ribR);
                    }
                    break;

                case "stocking":
                    using (SolidBrush sock = new SolidBrush(Color.FromArgb(235, 35, 50)))
                    {
                        g.FillRectangle(sock, cx - 7f, cy - 14f, 13f, 20f);
                        g.FillEllipse(sock, cx - 7f, cy - 3f, 21f, 16f);
                    }
                    // Green heel and toe
                    using (SolidBrush patch = new SolidBrush(Color.FromArgb(34, 160, 68)))
                    {
                        g.FillEllipse(patch, cx - 8f, cy + 2f, 8f, 9f);
                        g.FillEllipse(patch, cx + 5f, cy + 2f, 8f, 9f);
                    }
                    // Fluffy white cuff
                    using (SolidBrush cuff = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(cuff, cx - 9f, cy - 17f, 17f, 7f);
                    }
                    // Gold loop
                    using (Pen loopPen = new Pen(Color.FromArgb(255, 215, 0), 1.2f))
                    {
                        g.DrawArc(loopPen, cx - 11f, cy - 20f, 6f, 6f, 180, 180);
                    }
                    break;

                case "candycane":
                    using (Pen canePen = new Pen(Color.FromArgb(235, 35, 50), 6f))
                    {
                        canePen.StartCap = LineCap.Round;
                        canePen.EndCap = LineCap.Round;
                        GraphicsPath cp = new GraphicsPath();
                        cp.AddArc(cx - 5f, cy - 16f, 14f, 14f, 180, 180);
                        cp.AddLine(cx - 5f, cy - 9f, cx - 5f, cy + 16f);
                        g.DrawPath(canePen, cp);
                    }
                    // White spiral stripes
                    using (Pen stripePen = new Pen(Color.White, 2.2f))
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            float sy = cy - 6f + i * 5f;
                            g.DrawLine(stripePen, cx - 8f, sy + 1.5f, cx - 2f, sy - 1.5f);
                        }
                    }
                    // Green ribbon accent
                    using (SolidBrush greenRib = new SolidBrush(Color.FromArgb(34, 160, 68)))
                    {
                        g.FillEllipse(greenRib, cx - 9f, cy - 7f, 8f, 5f);
                    }
                    break;

                case "bells":
                    // Twin golden bells
                    using (LinearGradientBrush bGrad = new LinearGradientBrush(
                        new PointF(cx - 10f, cy - 8f), new PointF(cx + 10f, cy + 10f),
                        Color.FromArgb(255, 255, 230, 80), Color.FromArgb(255, 210, 140, 15)))
                    {
                        // Left bell
                        GraphicsPath b1 = new GraphicsPath();
                        b1.AddEllipse(cx - 13f, cy - 5f, 12f, 14f);
                        g.FillPath(bGrad, b1);
                        // Right bell
                        GraphicsPath b2 = new GraphicsPath();
                        b2.AddEllipse(cx + 1f, cy - 5f, 12f, 14f);
                        g.FillPath(bGrad, b2);
                    }
                    // Clappers
                    using (SolidBrush clap = new SolidBrush(Color.FromArgb(245, 175, 20)))
                    {
                        g.FillEllipse(clap, cx - 9f, cy + 6f, 5f, 5f);
                        g.FillEllipse(clap, cx + 4f, cy + 6f, 5f, 5f);
                    }
                    // Red satin bow
                    using (SolidBrush bow = new SolidBrush(Color.FromArgb(235, 35, 50)))
                    {
                        g.FillEllipse(bow, cx - 6f, cy - 10f, 12f, 7f);
                    }
                    break;

                case "gingerbread":
                    using (SolidBrush cookie = new SolidBrush(Color.FromArgb(205, 125, 55)))
                    {
                        g.FillEllipse(cookie, cx - 6f, cy - 16f, 12f, 12f); // head
                        g.FillRectangle(cookie, cx - 5f, cy - 5f, 10f, 15f); // body
                        g.FillRectangle(cookie, cx - 13f, cy - 3f, 26f, 6f); // arms
                        g.FillRectangle(cookie, cx - 7f, cy + 8f, 5f, 9f); // left leg
                        g.FillRectangle(cookie, cx + 2f, cy + 8f, 5f, 9f); // right leg
                    }
                    // White icing details
                    using (Pen icing = new Pen(Color.White, 1.2f))
                    {
                        g.DrawArc(icing, cx - 3.5f, cy - 12f, 7f, 5f, 20, 140); // smile
                        g.DrawLine(icing, cx - 12f, cy - 1f, cx - 12f, cy + 2f);
                        g.DrawLine(icing, cx + 12f, cy - 1f, cx + 12f, cy + 2f);
                        g.DrawLine(icing, cx - 6f, cy + 15f, cx - 3f, cy + 15f);
                        g.DrawLine(icing, cx + 3f, cy + 15f, cx + 6f, cy + 15f);
                    }
                    using (SolidBrush btn = new SolidBrush(Color.FromArgb(240, 35, 50)))
                    {
                        g.FillEllipse(btn, cx - 1.5f, cy - 2f, 3f, 3f);
                        g.FillEllipse(btn, cx - 1.5f, cy + 3f, 3f, 3f);
                    }
                    break;

                case "holly":
                    using (SolidBrush leaf = new SolidBrush(Color.FromArgb(32, 145, 60)))
                    {
                        g.FillEllipse(leaf, cx - 15f, cy - 9f, 15f, 12f);
                        g.FillEllipse(leaf, cx, cy - 9f, 15f, 12f);
                        g.FillEllipse(leaf, cx - 8f, cy + 1f, 16f, 12f);
                    }
                    using (Pen vein = new Pen(Color.FromArgb(75, 210, 105), 1f))
                    {
                        g.DrawLine(vein, cx - 12f, cy - 3f, cx - 3f, cy);
                        g.DrawLine(vein, cx + 12f, cy - 3f, cx + 3f, cy);
                    }
                    // 3 Red berries
                    using (SolidBrush berry = new SolidBrush(Color.FromArgb(235, 35, 50)))
                    {
                        g.FillEllipse(berry, cx - 5.5f, cy - 3f, 6.5f, 6.5f);
                        g.FillEllipse(berry, cx + 0.5f, cy - 3f, 6.5f, 6.5f);
                        g.FillEllipse(berry, cx - 2.5f, cy + 2.5f, 6.5f, 6.5f);
                    }
                    using (SolidBrush shine = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(shine, cx - 4f, cy - 2f, 2f, 2f);
                        g.FillEllipse(shine, cx + 2f, cy - 2f, 2f, 2f);
                    }
                    break;

                case "snowglobe":
                    // Wooden pedestal
                    using (SolidBrush baseB = new SolidBrush(Color.FromArgb(160, 95, 45)))
                    {
                        g.FillRectangle(baseB, cx - 12f, cy + 8f, 24f, 8f);
                    }
                    using (Pen baseRim = new Pen(Color.FromArgb(105, 55, 20), 1f))
                    {
                        g.DrawRectangle(baseRim, cx - 12f, cy + 8f, 24f, 8f);
                    }
                    // Glass dome
                    using (SolidBrush glass = new SolidBrush(Color.FromArgb(160, 205, 235, 255)))
                    {
                        g.FillEllipse(glass, cx - 13f, cy - 13f, 26f, 26f);
                    }
                    // Mini pine tree inside
                    using (SolidBrush tree = new SolidBrush(Color.FromArgb(32, 145, 60)))
                    {
                        PointF[] mpts = new PointF[] { new PointF(cx, cy - 7f), new PointF(cx + 6f, cy + 4f), new PointF(cx - 6f, cy + 4f) };
                        g.FillPolygon(tree, mpts);
                    }
                    // Falling snow flakes
                    using (SolidBrush flake = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(flake, cx - 7f, cy - 6f, 2.5f, 2.5f);
                        g.FillEllipse(flake, cx + 6f, cy - 4f, 2f, 2f);
                        g.FillEllipse(flake, cx - 4f, cy + 1f, 2f, 2f);
                        g.FillEllipse(flake, cx + 4f, cy + 2f, 2.5f, 2.5f);
                        // Snow floor
                        g.FillEllipse(flake, cx - 10f, cy + 4f, 20f, 6f);
                    }
                    // Glass shine reflection
                    using (Pen gPen = new Pen(Color.FromArgb(180, 255, 255, 255), 1.5f))
                    {
                        g.DrawArc(gPen, cx - 11f, cy - 11f, 22f, 22f, 200, 60);
                    }
                    break;

                case "cocoa":
                    // Red Mug
                    using (SolidBrush mug = new SolidBrush(Color.FromArgb(220, 38, 38)))
                    {
                        g.FillRectangle(mug, cx - 10f, cy - 5f, 20f, 19f);
                    }
                    using (Pen hand = new Pen(Color.FromArgb(220, 38, 38), 3f))
                    {
                        g.DrawArc(hand, cx + 6f, cy - 2f, 10f, 13f, 270, 180);
                    }
                    // Snowflake pattern on mug
                    using (SolidBrush snowDeco = new SolidBrush(Color.FromArgb(220, 255, 255, 255)))
                    {
                        g.FillEllipse(snowDeco, cx - 2f, cy + 4f, 4f, 4f);
                    }
                    // Whipped cream & marshmallows
                    using (SolidBrush cream = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(cream, cx - 10f, cy - 9f, 20f, 8f);
                        g.FillEllipse(cream, cx - 5f, cy - 12f, 10f, 7f);
                    }
                    // Rising steam swirls
                    using (Pen steam = new Pen(Color.FromArgb(140, 255, 255, 255), 1.2f))
                    {
                        g.DrawArc(steam, cx - 5f, cy - 19f, 5f, 8f, 90, 180);
                        g.DrawArc(steam, cx + 2f, cy - 21f, 5f, 8f, 270, 180);
                    }
                    break;

                case "santahat":
                    PointF[] hatPts = new PointF[] {
                        new PointF(cx + 9f, cy - 14f),
                        new PointF(cx + 14f, cy + 5f),
                        new PointF(cx - 14f, cy + 5f)
                    };
                    using (SolidBrush hat = new SolidBrush(Color.FromArgb(235, 35, 50)))
                    {
                        g.FillPolygon(hat, hatPts);
                    }
                    using (SolidBrush fluff = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(fluff, cx - 16f, cy + 5f, 32f, 7f);
                        g.FillEllipse(fluff, cx + 7f, cy - 18f, 9f, 9f);
                    }
                    break;

                case "boat":
                    // Hull (red bottom, cream upper)
                    PointF[] hullPts = new PointF[] {
                        new PointF(cx - 20f, cy + 2f),
                        new PointF(cx + 20f, cy + 2f),
                        new PointF(cx + 14f, cy + 14f),
                        new PointF(cx - 14f, cy + 14f)
                    };
                    using (SolidBrush hullRed = new SolidBrush(Color.FromArgb(220, 38, 38)))
                    {
                        g.FillPolygon(hullRed, hullPts);
                    }
                    using (SolidBrush hullWhite = new SolidBrush(Color.FromArgb(250, 245, 235)))
                    {
                        g.FillRectangle(hullWhite, cx - 18f, cy + 2f, 36f, 4f);
                    }
                    // Yellow portholes
                    using (SolidBrush portHole = new SolidBrush(Color.FromArgb(254, 240, 138)))
                    {
                        g.FillEllipse(portHole, cx - 10f, cy + 8f, 4f, 4f);
                        g.FillEllipse(portHole, cx - 2f, cy + 8f, 4f, 4f);
                        g.FillEllipse(portHole, cx + 6f, cy + 8f, 4f, 4f);
                    }
                    // Mast and flag
                    using (Pen mastPen = new Pen(Color.FromArgb(180, 110, 50), 2f))
                    {
                        g.DrawLine(mastPen, cx + 5f, cy + 2f, cx + 5f, cy - 16f);
                    }
                    using (SolidBrush flagB = new SolidBrush(Color.FromArgb(239, 68, 68)))
                    {
                        g.FillPolygon(flagB, new PointF[] { new PointF(cx + 6f, cy - 16f), new PointF(cx + 15f, cy - 12f), new PointF(cx + 6f, cy - 8f) });
                    }
                    // Mini Christmas Tree on deck
                    using (SolidBrush treeB = new SolidBrush(Color.FromArgb(34, 155, 65)))
                    {
                        g.FillPolygon(treeB, new PointF[] { new PointF(cx - 8f, cy - 12f), new PointF(cx - 1f, cy + 2f), new PointF(cx - 15f, cy + 2f) });
                    }
                    using (SolidBrush starB = new SolidBrush(Color.FromArgb(255, 215, 0)))
                    {
                        g.FillEllipse(starB, cx - 9.5f, cy - 14f, 3.5f, 3.5f);
                    }
                    break;
            }
        }
    }

    public class ChristmasManager
    {
        public const int PART_NONE = 0;
        public const int PART_DELETE = 1;
        public const int PART_HANDLE1 = 2;
        public const int PART_HANDLE2 = 3;
        public const int PART_BODY = 4;

        public List<ChristmasTreeItem> Trees { get; private set; }
        public List<ChristmasGiftItem> Gifts { get; private set; }
        public List<ChristmasLightsItem> Lights { get; private set; }
        public List<ChristmasStarItem> Stars { get; private set; }
        public List<ChristmasOrnamentItem> Ornaments { get; private set; }
        // Multi-monitor: every monitor's overlay has its own ChristmasManager (items in that monitor's
        // local coordinates). The primary manager is the "owner": it holds the shared settings and
        // saves the items of all linked monitors to one file, in screen coordinates.
        private ChristmasManager _owner = null;
        private readonly List<ChristmasManager> _linked = new List<ChristmasManager>();
        private bool _behindActiveWindows;

        /// <summary>Screen-space bounds of the monitor this manager draws on.</summary>
        public Rectangle ScreenBounds { get; set; }

        public bool BehindActiveWindows
        {
            get { return _owner != null ? _owner.BehindActiveWindows : _behindActiveWindows; }
            set { if (_owner != null) _owner.BehindActiveWindows = value; else _behindActiveWindows = value; }
        }

        /// <summary>Items on this monitor only.</summary>
        public int LocalItemCount
        {
            get { return Trees.Count + Gifts.Count + Lights.Count + Stars.Count + Ornaments.Count; }
        }

        /// <summary>Items on all monitors (the 30-item limit applies to the total).</summary>
        public int TotalItemCount
        {
            get
            {
                if (_owner != null) return _owner.TotalItemCount;
                int n = LocalItemCount;
                for (int i = 0; i < _linked.Count; i++) n += _linked[i].LocalItemCount;
                return n;
            }
        }

        private object _grabbedItem = null;
        private int _grabbedPart = PART_NONE;
        private int _prevMouseX = -1;
        private int _prevMouseY = -1;
        private float _animTick = 0f;
        private readonly Random _rand = new Random();
        private readonly string _settingsPath;

        public ChristmasManager() : this(true)
        {
        }

        /// <param name="loadSettings">False for secondary-monitor managers: the primary loads the file and hands them their items.</param>
        public ChristmasManager(bool loadSettings)
        {
            Trees = new List<ChristmasTreeItem>();
            Gifts = new List<ChristmasGiftItem>();
            Lights = new List<ChristmasLightsItem>();
            Stars = new List<ChristmasStarItem>();
            Ornaments = new List<ChristmasOrnamentItem>();
            _behindActiveWindows = true;

            _settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "christmas_settings.txt");
            if (loadSettings) LoadSettings();
        }

        // ------------------------------------------------------------------
        // Multi-monitor linking and item hand-off
        // ------------------------------------------------------------------

        /// <summary>Links a secondary monitor's manager to this (primary) manager.</summary>
        public void LinkSecondary(ChristmasManager sec, Rectangle secScreenBounds)
        {
            if (sec == null || sec == this || _owner != null) return;
            sec._owner = this;
            sec.ScreenBounds = secScreenBounds;
            if (!_linked.Contains(sec)) _linked.Add(sec);
        }

        /// <summary>
        /// Pulls every linked monitor's items back into this manager (converted to this monitor's
        /// coordinates) and unlinks them. Called before secondary overlays are destroyed so nothing is lost.
        /// </summary>
        public void UnlinkAllSecondaries()
        {
            for (int i = 0; i < _linked.Count; i++)
            {
                ChristmasManager sec = _linked[i];
                foreach (object item in sec.AllItems())
                {
                    sec.MoveItemTo(item, this);
                }
                sec._grabbedItem = null;
                sec._grabbedPart = PART_NONE;
                sec._owner = null;
            }
            _linked.Clear();
        }

        /// <summary>Moves items whose position lies on a linked monitor onto that monitor's manager.</summary>
        /// Items that are on no connected monitor (e.g. that monitor was unplugged) are pulled back onto this one.
        public void RedistributeToSecondaries()
        {
            if (ScreenBounds.Width <= 0 || ScreenBounds.Height <= 0) return;
            bool changed = false;
            foreach (object item in AllItems())
            {
                PointF p = GetItemAnchor(item);
                Point screenPt = new Point((int)(p.X + ScreenBounds.Left), (int)(p.Y + ScreenBounds.Top));
                if (ScreenBounds.Contains(screenPt)) continue;

                bool moved = false;
                for (int i = 0; i < _linked.Count; i++)
                {
                    if (_linked[i].ScreenBounds.Contains(screenPt))
                    {
                        MoveItemTo(item, _linked[i]);
                        moved = true;
                        break;
                    }
                }

                if (!moved)
                {
                    const float margin = 60f;
                    float cx = Math.Max(margin, Math.Min(ScreenBounds.Width - margin, p.X));
                    float cy = Math.Max(margin, Math.Min(ScreenBounds.Height - margin, p.Y));
                    ShiftItem(item, cx - p.X, cy - p.Y);
                    changed = true;
                }
            }
            if (changed) SaveSettings();
        }

        /// <summary>The item currently being dragged, or null.</summary>
        public object GrabbedItem { get { return _grabbedItem; } }

        /// <summary>
        /// True if the current drag can be carried to another monitor (light strings only when dragged by the wire,
        /// not by one of their end handles).
        /// </summary>
        public bool CanTransferGrabbedItem
        {
            get
            {
                if (_grabbedItem == null) return false;
                if (_grabbedItem is ChristmasLightsItem) return _grabbedPart == PART_BODY;
                return true;
            }
        }

        /// <summary>Hands the item being dragged over to another monitor's manager, which continues the drag.</summary>
        public bool TransferGrabbedItemTo(ChristmasManager dst, float dstMouseX, float dstMouseY)
        {
            if (dst == null || dst == this || !CanTransferGrabbedItem) return false;
            object item = _grabbedItem;
            int part = _grabbedPart;
            _grabbedItem = null;
            _grabbedPart = PART_NONE;
            _prevMouseX = -1;
            _prevMouseY = -1;

            MoveItemTo(item, dst);
            dst._grabbedItem = item;
            dst._grabbedPart = part;
            dst._prevMouseX = (int)dstMouseX;
            dst._prevMouseY = (int)dstMouseY;
            return true;
        }

        private List<object> AllItems()
        {
            List<object> all = new List<object>();
            all.AddRange(Trees.ToArray());
            all.AddRange(Gifts.ToArray());
            all.AddRange(Lights.ToArray());
            all.AddRange(Stars.ToArray());
            all.AddRange(Ornaments.ToArray());
            return all;
        }

        private static PointF GetItemAnchor(object item)
        {
            if (item is ChristmasTreeItem) { ChristmasTreeItem t = (ChristmasTreeItem)item; return new PointF(t.X, t.Y); }
            if (item is ChristmasGiftItem) { ChristmasGiftItem g = (ChristmasGiftItem)item; return new PointF(g.X, g.Y); }
            if (item is ChristmasLightsItem) { return ((ChristmasLightsItem)item).GetMidpoint(); }
            if (item is ChristmasStarItem) { ChristmasStarItem s = (ChristmasStarItem)item; return new PointF(s.X, s.Y); }
            if (item is ChristmasOrnamentItem) { ChristmasOrnamentItem o = (ChristmasOrnamentItem)item; return new PointF(o.X, o.Y); }
            return PointF.Empty;
        }

        /// <summary>Removes an item from this manager and adds it to dst, converting to dst's local coordinates.</summary>
        private void MoveItemTo(object item, ChristmasManager dst)
        {
            if (item is ChristmasTreeItem) { Trees.Remove((ChristmasTreeItem)item); dst.Trees.Add((ChristmasTreeItem)item); }
            else if (item is ChristmasGiftItem) { Gifts.Remove((ChristmasGiftItem)item); dst.Gifts.Add((ChristmasGiftItem)item); }
            else if (item is ChristmasLightsItem) { Lights.Remove((ChristmasLightsItem)item); dst.Lights.Add((ChristmasLightsItem)item); }
            else if (item is ChristmasStarItem) { Stars.Remove((ChristmasStarItem)item); dst.Stars.Add((ChristmasStarItem)item); }
            else if (item is ChristmasOrnamentItem) { Ornaments.Remove((ChristmasOrnamentItem)item); dst.Ornaments.Add((ChristmasOrnamentItem)item); }
            else return;

            ShiftItem(item, ScreenBounds.Left - dst.ScreenBounds.Left, ScreenBounds.Top - dst.ScreenBounds.Top);
        }

        /// <summary>Moves an item by (dx, dy) and detaches it from any window it was sitting on.</summary>
        private static void ShiftItem(object item, float dx, float dy)
        {
            if (item is ChristmasTreeItem)
            {
                ChristmasTreeItem t = (ChristmasTreeItem)item;
                t.X += dx; t.Y += dy; t.AttachedWindow = IntPtr.Zero;
            }
            else if (item is ChristmasGiftItem)
            {
                ChristmasGiftItem g = (ChristmasGiftItem)item;
                g.X += dx; g.Y += dy; g.AttachedWindow = IntPtr.Zero;
            }
            else if (item is ChristmasLightsItem)
            {
                ChristmasLightsItem l = (ChristmasLightsItem)item;
                l.X1 += dx; l.Y1 += dy; l.X2 += dx; l.Y2 += dy;
            }
            else if (item is ChristmasStarItem)
            {
                ChristmasStarItem s = (ChristmasStarItem)item;
                s.X += dx; s.Y += dy; s.AttachedWindow = IntPtr.Zero;
            }
            else if (item is ChristmasOrnamentItem)
            {
                ChristmasOrnamentItem o = (ChristmasOrnamentItem)item;
                o.X += dx; o.Y += dy; o.AttachedWindow = IntPtr.Zero;
            }
        }

        public ChristmasTreeItem AddTree(float x, float y)
        {
            ChristmasTreeItem item = new ChristmasTreeItem(x, y);
            Trees.Add(item);
            SaveSettings();
            return item;
        }

        public ChristmasOrnamentItem AddOrnament(string type, float x, float y)
        {
            ChristmasOrnamentItem item = new ChristmasOrnamentItem(type, x, y);
            item.IsHovered = true;
            Ornaments.Add(item);
            SaveSettings();
            return item;
        }

        public ChristmasGiftItem AddGift(float x, float y, Color? boxCol = null, Color? ribCol = null)
        {
            Color bCol = boxCol.HasValue ? boxCol.Value : Color.FromArgb(220, 38, 38);
            Color rCol = ribCol.HasValue ? ribCol.Value : Color.FromArgb(255, 215, 0);

            ChristmasGiftItem item = new ChristmasGiftItem(x, y, bCol, rCol);
            Gifts.Add(item);
            SaveSettings();
            return item;
        }

        public ChristmasLightsItem AddLights(float x1, float y1, float x2, float y2)
        {
            ChristmasLightsItem item = new ChristmasLightsItem(x1, y1, x2, y2);
            item.IsHovered = true; // Show handles immediately when placed
            Lights.Add(item);
            SaveSettings();
            return item;
        }

        public ChristmasStarItem AddStar(float x, float y, float size = 38f)
        {
            ChristmasStarItem item = new ChristmasStarItem(x, y, size);
            item.IsHovered = true;
            Stars.Add(item);
            SaveSettings();
            return item;
        }

        public void RemoveItem(object item)
        {
            if (item is ChristmasTreeItem)
            {
                Trees.Remove((ChristmasTreeItem)item);
                SaveSettings();
            }
            else if (item is ChristmasGiftItem)
            {
                Gifts.Remove((ChristmasGiftItem)item);
                SaveSettings();
            }
            else if (item is ChristmasLightsItem)
            {
                Lights.Remove((ChristmasLightsItem)item);
                SaveSettings();
            }
            else if (item is ChristmasStarItem)
            {
                Stars.Remove((ChristmasStarItem)item);
                SaveSettings();
            }
            else if (item is ChristmasOrnamentItem)
            {
                Ornaments.Remove((ChristmasOrnamentItem)item);
                SaveSettings();
            }
        }

        public void ClearAll()
        {
            if (_owner != null)
            {
                _owner.ClearAll();
                return;
            }
            ClearLocalItems();
            for (int i = 0; i < _linked.Count; i++) _linked[i].ClearLocalItems();
            SaveSettings();
        }

        private void ClearLocalItems()
        {
            Trees.Clear();
            Gifts.Clear();
            Lights.Clear();
            Stars.Clear();
            Ornaments.Clear();
            _grabbedItem = null;
            _grabbedPart = PART_NONE;
        }

        public void UpdateHover(float mouseX, float mouseY)
        {
            // Update hover flags for visual affordances (delete buttons, stretch handles)
            for (int i = 0; i < Lights.Count; i++)
            {
                ChristmasLightsItem l = Lights[i];
                l.IsHovered = false;
                l.HoverPart = PART_NONE;

                if (l.GetDeleteButtonBounds().Contains(mouseX, mouseY))
                {
                    l.IsHovered = true;
                    l.HoverPart = PART_DELETE;
                }
                else if (l.GetHandle1Bounds().Contains(mouseX, mouseY))
                {
                    l.IsHovered = true;
                    l.HoverPart = PART_HANDLE1;
                }
                else if (l.GetHandle2Bounds().Contains(mouseX, mouseY))
                {
                    l.IsHovered = true;
                    l.HoverPart = PART_HANDLE2;
                }
                else if (l.IsNearWire(mouseX, mouseY, 24f))
                {
                    l.IsHovered = true;
                    l.HoverPart = PART_BODY;
                }
            }

            for (int i = 0; i < Stars.Count; i++)
            {
                ChristmasStarItem s = Stars[i];
                RectangleF b = s.GetBounds();
                b.Inflate(8f, 8f);
                s.IsHovered = b.Contains(mouseX, mouseY);
                s.HoverDelete = s.GetDeleteButtonBounds().Contains(mouseX, mouseY);
            }

            for (int i = 0; i < Trees.Count; i++)
            {
                ChristmasTreeItem t = Trees[i];
                t.IsHovered = t.GetBounds().Contains(mouseX, mouseY);
                t.HoverDelete = t.GetDeleteButtonBounds().Contains(mouseX, mouseY);
            }

            for (int i = 0; i < Gifts.Count; i++)
            {
                ChristmasGiftItem g = Gifts[i];
                g.IsHovered = g.GetBounds().Contains(mouseX, mouseY);
                g.HoverDelete = g.GetDeleteButtonBounds().Contains(mouseX, mouseY);
            }

            for (int i = 0; i < Ornaments.Count; i++)
            {
                ChristmasOrnamentItem o = Ornaments[i];
                o.IsHovered = o.GetBounds().Contains(mouseX, mouseY);
                o.HoverDelete = o.GetDeleteButtonBounds().Contains(mouseX, mouseY);
            }
        }

        public object HitTest(float mouseX, float mouseY, out int hitPart)
        {
            hitPart = PART_NONE;

            // 1. Check Delete Buttons FIRST across all items so (X) click always succeeds
            for (int i = Lights.Count - 1; i >= 0; i--)
            {
                if (Lights[i].IsHovered && Lights[i].GetDeleteButtonBounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_DELETE;
                    return Lights[i];
                }
            }

            for (int i = Stars.Count - 1; i >= 0; i--)
            {
                if (Stars[i].GetDeleteButtonBounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_DELETE;
                    return Stars[i];
                }
            }

            for (int i = Trees.Count - 1; i >= 0; i--)
            {
                if (Trees[i].GetDeleteButtonBounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_DELETE;
                    return Trees[i];
                }
            }

            for (int i = Gifts.Count - 1; i >= 0; i--)
            {
                if (Gifts[i].GetDeleteButtonBounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_DELETE;
                    return Gifts[i];
                }
            }

            for (int i = Ornaments.Count - 1; i >= 0; i--)
            {
                if (Ornaments[i].GetDeleteButtonBounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_DELETE;
                    return Ornaments[i];
                }
            }

            // 2. Check Lights Handles (Left & Right stretch anchors)
            for (int i = Lights.Count - 1; i >= 0; i--)
            {
                ChristmasLightsItem l = Lights[i];
                if (l.GetHandle1Bounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_HANDLE1;
                    return l;
                }
                if (l.GetHandle2Bounds().Contains(mouseX, mouseY))
                {
                    hitPart = PART_HANDLE2;
                    return l;
                }
            }

            // 3. Check Stars (clickable / draggable)
            for (int i = Stars.Count - 1; i >= 0; i--)
            {
                ChristmasStarItem s = Stars[i];
                RectangleF b = s.GetBounds();
                b.Inflate(8f, 8f);
                if (b.Contains(mouseX, mouseY))
                {
                    hitPart = PART_BODY;
                    return s;
                }
            }

            // 4. Check Gifts (clickable / draggable)
            for (int i = Gifts.Count - 1; i >= 0; i--)
            {
                ChristmasGiftItem g = Gifts[i];
                RectangleF b = g.GetBounds();
                b.Inflate(6f, 6f);
                if (b.Contains(mouseX, mouseY))
                {
                    hitPart = PART_BODY;
                    return g;
                }
            }

            // 5. Check Trees
            for (int i = Trees.Count - 1; i >= 0; i--)
            {
                ChristmasTreeItem t = Trees[i];
                RectangleF tb = t.GetBounds();
                tb.Inflate(4f, 4f);
                if (tb.Contains(mouseX, mouseY))
                {
                    hitPart = PART_BODY;
                    return t;
                }
            }

            // 6. Check Ornaments
            for (int i = Ornaments.Count - 1; i >= 0; i--)
            {
                ChristmasOrnamentItem o = Ornaments[i];
                RectangleF ob = o.GetBounds();
                ob.Inflate(5f, 5f);
                if (ob.Contains(mouseX, mouseY))
                {
                    hitPart = PART_BODY;
                    return o;
                }
            }

            // 7. Check Lights Wire Body
            for (int i = Lights.Count - 1; i >= 0; i--)
            {
                ChristmasLightsItem l = Lights[i];
                if (l.IsNearWire(mouseX, mouseY, 18f))
                {
                    hitPart = PART_BODY;
                    return l;
                }
            }

            return null;
        }

        public bool AdjustScaleAt(float mouseX, float mouseY, int wheelDelta)
        {
            int unused;
            object hit = HitTest(mouseX, mouseY, out unused);
            if (hit == null) return false;

            float step = (wheelDelta > 0) ? 0.12f : -0.12f;
            if (hit is ChristmasTreeItem)
            {
                ChristmasTreeItem t = (ChristmasTreeItem)hit;
                t.Scale = Math.Max(0.60f, Math.Min(2.20f, t.Scale + step));
                return true;
            }
            if (hit is ChristmasStarItem)
            {
                ChristmasStarItem s = (ChristmasStarItem)hit;
                s.Scale = Math.Max(0.60f, Math.Min(2.20f, s.Scale + step));
                return true;
            }
            if (hit is ChristmasGiftItem)
            {
                ChristmasGiftItem g = (ChristmasGiftItem)hit;
                g.Scale = Math.Max(0.60f, Math.Min(2.20f, g.Scale + step));
                return true;
            }
            if (hit is ChristmasOrnamentItem)
            {
                ChristmasOrnamentItem o = (ChristmasOrnamentItem)hit;
                o.Scale = Math.Max(0.60f, Math.Min(2.20f, o.Scale + step));
                return true;
            }
            return false;
        }

        public void StartDrag(object hit, int hitPart, float mouseX, float mouseY)
        {
            _grabbedItem = hit;
            _grabbedPart = hitPart;
            _prevMouseX = (int)mouseX;
            _prevMouseY = (int)mouseY;

            if (hit is ChristmasLightsItem)
            {
                ChristmasLightsItem l = (ChristmasLightsItem)hit;
                if (hitPart == PART_HANDLE1)
                {
                    l.IsGrabbedHandle1 = true;
                }
                else if (hitPart == PART_HANDLE2)
                {
                    l.IsGrabbedHandle2 = true;
                }
                else
                {
                    l.IsGrabbedBody = true;
                }
            }
            else if (hit is ChristmasStarItem)
            {
                ChristmasStarItem s = (ChristmasStarItem)hit;
                s.IsGrabbed = true;
                s.AttachedWindow = IntPtr.Zero;
                s.GrabOffsetX = mouseX - s.X;
                s.GrabOffsetY = mouseY - s.Y;
            }
            else if (hit is ChristmasTreeItem)
            {
                ChristmasTreeItem t = (ChristmasTreeItem)hit;
                t.IsGrabbed = true;
                t.AttachedWindow = IntPtr.Zero;
                t.GrabOffsetX = mouseX - t.X;
                t.GrabOffsetY = mouseY - t.Y;
            }
            else if (hit is ChristmasGiftItem)
            {
                ChristmasGiftItem g = (ChristmasGiftItem)hit;
                g.IsGrabbed = true;
                g.IsFalling = false;
                g.AttachedWindow = IntPtr.Zero;
                g.GrabOffsetX = mouseX - g.X;
                g.GrabOffsetY = mouseY - g.Y;
                g.Vx = 0f;
                g.Vy = 0f;
            }
            else if (hit is ChristmasOrnamentItem)
            {
                ChristmasOrnamentItem o = (ChristmasOrnamentItem)hit;
                o.IsGrabbed = true;
                o.AttachedWindow = IntPtr.Zero;
                o.GrabOffsetX = mouseX - o.X;
                o.GrabOffsetY = mouseY - o.Y;
            }
        }

        public void OnMouseMove(float mouseX, float mouseY, WindowManager winMgr, int screenWidth, int floorY, Action<float, float, int> onSnowPuff)
        {
            float dx = (_prevMouseX >= 0) ? (mouseX - _prevMouseX) : 0f;
            float dy = (_prevMouseY >= 0) ? (mouseY - _prevMouseY) : 0f;
            _prevMouseX = (int)mouseX;
            _prevMouseY = (int)mouseY;

            if (_grabbedItem is ChristmasLightsItem)
            {
                ChristmasLightsItem l = (ChristmasLightsItem)_grabbedItem;
                if (_grabbedPart == PART_HANDLE1)
                {
                    l.X1 = mouseX;
                    l.Y1 = mouseY;
                    l.RecalculateSag();
                }
                else if (_grabbedPart == PART_HANDLE2)
                {
                    l.X2 = mouseX;
                    l.Y2 = mouseY;
                    l.RecalculateSag();
                }
                else if (_grabbedPart == PART_BODY)
                {
                    l.X1 += dx;
                    l.Y1 += dy;
                    l.X2 += dx;
                    l.Y2 += dy;
                }
            }
            else if (_grabbedItem is ChristmasStarItem)
            {
                ChristmasStarItem s = (ChristmasStarItem)_grabbedItem;
                s.X = mouseX - s.GrabOffsetX;
                s.Y = mouseY - s.GrabOffsetY;

                if (Math.Abs(dx) > 4f && onSnowPuff != null && _rand.Next(3) == 0)
                {
                    onSnowPuff(s.X, s.Y, 2);
                }
            }
            else if (_grabbedItem is ChristmasTreeItem)
            {
                ChristmasTreeItem t = (ChristmasTreeItem)_grabbedItem;
                t.X = mouseX - t.GrabOffsetX;
                t.Y = mouseY - t.GrabOffsetY;

                if (Math.Abs(dx) > 4f && onSnowPuff != null && _rand.Next(3) == 0)
                {
                    onSnowPuff(t.X, t.Y, 3);
                }
            }
            else if (_grabbedItem is ChristmasGiftItem)
            {
                ChristmasGiftItem g = (ChristmasGiftItem)_grabbedItem;
                g.X = mouseX - g.GrabOffsetX;
                g.Y = mouseY - g.GrabOffsetY;
                g.Vx = dx * 0.85f;
                g.Vy = dy * 0.85f;

                if (Math.Abs(dx) > 4f && onSnowPuff != null && _rand.Next(4) == 0)
                {
                    onSnowPuff(g.X, g.Y, 2);
                }
            }
            else if (_grabbedItem is ChristmasOrnamentItem)
            {
                ChristmasOrnamentItem o = (ChristmasOrnamentItem)_grabbedItem;
                o.X = mouseX - o.GrabOffsetX;
                o.Y = mouseY - o.GrabOffsetY;

                if (Math.Abs(dx) > 4f && onSnowPuff != null && _rand.Next(3) == 0)
                {
                    onSnowPuff(o.X, o.Y, 2);
                }
            }
        }

        public void OnMouseUp(float mouseX, float mouseY, WindowManager winMgr, int floorY, Action<float, float, int> onSnowPuff)
        {
            if (_grabbedItem is ChristmasLightsItem)
            {
                ChristmasLightsItem l = (ChristmasLightsItem)_grabbedItem;
                l.IsGrabbedHandle1 = false;
                l.IsGrabbedHandle2 = false;
                l.IsGrabbedBody = false;
                SaveSettings();
            }
            else if (_grabbedItem is ChristmasStarItem)
            {
                ChristmasStarItem s = (ChristmasStarItem)_grabbedItem;
                s.IsGrabbed = false;

                // Attachment to active window
                if (winMgr != null)
                {
                    List<WindowInfo> windows = winMgr.ActiveWindows;
                    for (int w = 0; w < windows.Count; w++)
                    {
                        WindowInfo win = windows[w];
                        Rectangle r = win.Bounds;
                        if (s.X >= r.Left && s.X <= r.Right &&
                            s.Y >= r.Top - 30f && s.Y <= r.Bottom)
                        {
                            s.AttachedWindow = win.Handle;
                            s.WindowOffsetX = s.X - r.Left;
                            s.WindowOffsetY = s.Y - r.Top;
                            if (onSnowPuff != null) onSnowPuff(s.X, s.Y, 6);
                            break;
                        }
                    }
                }
                SaveSettings();
            }
            else if (_grabbedItem is ChristmasTreeItem)
            {
                ChristmasTreeItem t = (ChristmasTreeItem)_grabbedItem;
                t.IsGrabbed = false;
                bool placed = false;

                // Attach to window if released on or near active window
                if (winMgr != null)
                {
                    List<WindowInfo> windows = winMgr.ActiveWindows;
                    for (int w = 0; w < windows.Count; w++)
                    {
                        WindowInfo win = windows[w];
                        Rectangle r = win.Bounds;
                        if (t.X >= r.Left && t.X <= r.Right &&
                            t.Y >= r.Top - 35f && t.Y <= r.Bottom)
                        {
                            t.AttachedWindow = win.Handle;
                            t.WindowOffsetX = t.X - r.Left;
                            t.WindowOffsetY = t.Y - r.Top;
                            placed = true;
                            if (onSnowPuff != null) onSnowPuff(t.X, t.Y, 8);
                            break;
                        }
                    }
                }

                // Snap to Taskbar snow floor only if placed near taskbar
                if (!placed && t.Y >= floorY - 35f)
                {
                    t.Y = floorY - 6f;
                    t.AttachedWindow = IntPtr.Zero;
                    placed = true;
                    if (onSnowPuff != null) onSnowPuff(t.X, t.Y, 8);
                }

                // Free placement on desktop: stays exactly at (t.X, t.Y)
                if (!placed)
                {
                    t.AttachedWindow = IntPtr.Zero;
                    if (onSnowPuff != null) onSnowPuff(t.X, t.Y, 6);
                }

                SaveSettings();
            }
            else if (_grabbedItem is ChristmasGiftItem)
            {
                ChristmasGiftItem g = (ChristmasGiftItem)_grabbedItem;
                g.IsGrabbed = false;
                bool placed = false;

                if (winMgr != null)
                {
                    List<WindowInfo> windows = winMgr.ActiveWindows;
                    for (int w = 0; w < windows.Count; w++)
                    {
                        WindowInfo win = windows[w];
                        Rectangle r = win.Bounds;
                        if (g.X >= r.Left && g.X <= r.Right &&
                            g.Y >= r.Top - 30f && g.Y <= r.Bottom)
                        {
                            g.Vx = 0f;
                            g.Vy = 0f;
                            g.IsFalling = false;
                            g.AttachedWindow = win.Handle;
                            g.WindowOffsetX = g.X - r.Left;
                            g.WindowOffsetY = g.Y - r.Top;
                            placed = true;
                            if (onSnowPuff != null) onSnowPuff(g.X, g.Y, 5);
                            break;
                        }
                    }
                }

                if (!placed && g.Y >= floorY - 25f)
                {
                    g.Y = floorY - 6f;
                    g.Vx = 0f;
                    g.Vy = 0f;
                    g.IsFalling = false;
                    g.AttachedWindow = IntPtr.Zero;
                    placed = true;
                    if (onSnowPuff != null) onSnowPuff(g.X, g.Y, 5);
                }

                // Free placement on desktop
                if (!placed)
                {
                    g.Vx = 0f;
                    g.Vy = 0f;
                    g.IsFalling = false;
                    g.AttachedWindow = IntPtr.Zero;
                    if (onSnowPuff != null) onSnowPuff(g.X, g.Y, 5);
                }

                SaveSettings();
            }
            else if (_grabbedItem is ChristmasOrnamentItem)
            {
                ChristmasOrnamentItem o = (ChristmasOrnamentItem)_grabbedItem;
                o.IsGrabbed = false;
                bool placed = false;

                if (winMgr != null)
                {
                    List<WindowInfo> windows = winMgr.ActiveWindows;
                    for (int w = 0; w < windows.Count; w++)
                    {
                        WindowInfo win = windows[w];
                        Rectangle r = win.Bounds;
                        if (o.X >= r.Left && o.X <= r.Right &&
                            o.Y >= r.Top - 30f && o.Y <= r.Bottom)
                        {
                            o.AttachedWindow = win.Handle;
                            o.WindowOffsetX = o.X - r.Left;
                            o.WindowOffsetY = o.Y - r.Top;
                            placed = true;
                            if (onSnowPuff != null) onSnowPuff(o.X, o.Y, 5);
                            break;
                        }
                    }
                }

                if (!placed && o.Y >= floorY - 25f)
                {
                    o.Y = floorY - 6f;
                    o.AttachedWindow = IntPtr.Zero;
                    placed = true;
                    if (onSnowPuff != null) onSnowPuff(o.X, o.Y, 5);
                }

                // Free placement on desktop: stays exactly at (o.X, o.Y)
                if (!placed)
                {
                    o.AttachedWindow = IntPtr.Zero;
                    if (onSnowPuff != null) onSnowPuff(o.X, o.Y, 5);
                }

                SaveSettings();
            }

            _grabbedItem = null;
            _grabbedPart = PART_NONE;
        }

        public void Update(WindowManager winMgr, int screenWidth, int screenHeight, int floorY, Action<float, float, int> onSnowPuff)
        {
            _animTick += 0.045f;

            // 1. Update Stars Window Attachment
            for (int i = 0; i < Stars.Count; i++)
            {
                ChristmasStarItem s = Stars[i];
                if (!s.IsGrabbed && s.AttachedWindow != IntPtr.Zero && winMgr != null)
                {
                    Rectangle curBounds;
                    bool hasMoved;
                    if (winMgr.TryGetWindowCurrentBounds(s.AttachedWindow, out curBounds, out hasMoved))
                    {
                        s.X = curBounds.Left + s.WindowOffsetX;
                        s.Y = curBounds.Top + s.WindowOffsetY;
                    }
                    else
                    {
                        s.AttachedWindow = IntPtr.Zero;
                    }
                }
            }

            // 2. Update Trees Window Attachment
            for (int i = 0; i < Trees.Count; i++)
            {
                ChristmasTreeItem t = Trees[i];
                if (!t.IsGrabbed && t.AttachedWindow != IntPtr.Zero && winMgr != null)
                {
                    Rectangle curBounds;
                    bool hasMoved;
                    if (winMgr.TryGetWindowCurrentBounds(t.AttachedWindow, out curBounds, out hasMoved))
                    {
                        t.X = curBounds.Left + t.WindowOffsetX;
                        t.Y = curBounds.Top + t.WindowOffsetY;
                    }
                    else
                    {
                        t.AttachedWindow = IntPtr.Zero;
                    }
                }
            }

            // 3. Update Gifts Physics & Window Attachment
            for (int i = Gifts.Count - 1; i >= 0; i--)
            {
                ChristmasGiftItem g = Gifts[i];
                if (g.IsGrabbed) continue;

                if (g.IsFalling)
                {
                    g.Vy += 0.95f;
                    g.X += g.Vx;
                    g.Y += g.Vy;
                    g.Vx *= 0.98f;

                    // Landing on Taskbar
                    if (g.Y >= floorY - 6f)
                    {
                        g.Y = floorY - 6f;
                        g.Vy = 0f;
                        g.Vx = 0f;
                        g.IsFalling = false;
                        g.AttachedWindow = IntPtr.Zero;
                        if (onSnowPuff != null) onSnowPuff(g.X, g.Y, 5);
                    }
                }
                else if (g.AttachedWindow != IntPtr.Zero && winMgr != null)
                {
                    Rectangle curBounds;
                    bool hasMoved;
                    if (winMgr.TryGetWindowCurrentBounds(g.AttachedWindow, out curBounds, out hasMoved))
                    {
                        g.X = curBounds.Left + g.WindowOffsetX;
                        g.Y = curBounds.Top + g.WindowOffsetY;
                    }
                    else
                    {
                        g.AttachedWindow = IntPtr.Zero;
                        g.IsFalling = false;
                    }
                }
            }

            // 4. Update Ornaments Window Attachment
            for (int i = 0; i < Ornaments.Count; i++)
            {
                ChristmasOrnamentItem o = Ornaments[i];
                if (!o.IsGrabbed && o.AttachedWindow != IntPtr.Zero && winMgr != null)
                {
                    Rectangle curBounds;
                    bool hasMoved;
                    if (winMgr.TryGetWindowCurrentBounds(o.AttachedWindow, out curBounds, out hasMoved))
                    {
                        o.X = curBounds.Left + o.WindowOffsetX;
                        o.Y = curBounds.Top + o.WindowOffsetY;
                    }
                    else
                    {
                        o.AttachedWindow = IntPtr.Zero;
                    }
                }
            }
        }

        public void Draw(Graphics g, WindowManager winMgr, int screenWidth, int screenHeight, int floorY)
        {
            GraphicsState gState = g.Save();
            try
            {
                if (BehindActiveWindows && winMgr != null)
                {
                    List<Rectangle> appBounds = winMgr.AllAppBounds;
                    if (appBounds != null)
                    {
                        for (int b = 0; b < appBounds.Count; b++)
                        {
                            Rectangle r = appBounds[b];
                            if (r.Width > 50 && r.Height > 50)
                            {
                                g.ExcludeClip(r);
                            }
                        }
                    }
                }

                // 1. Draw String Lights (Pure string with hanging bulbs, no star attached)
                for (int i = 0; i < Lights.Count; i++)
                {
                    Lights[i].Draw(g, _animTick, true);
                }

                // 2. Draw Trees
                for (int i = 0; i < Trees.Count; i++)
                {
                    Trees[i].Draw(g, _animTick);
                }

                // 3. Draw Gifts
                for (int i = 0; i < Gifts.Count; i++)
                {
                    Gifts[i].Draw(g);
                }

                // 4. Draw Stars (Independent radiant golden Christmas stars)
                for (int i = 0; i < Stars.Count; i++)
                {
                    Stars[i].Draw(g, _animTick);
                }

                // 5. Draw Ornaments (Candles, Baubles, Wreaths, Stockings, etc.)
                for (int i = 0; i < Ornaments.Count; i++)
                {
                    Ornaments[i].Draw(g, _animTick);
                }
            }
            finally
            {
                g.Restore(gState);
            }
        }

        public static void DrawStarPolygon(Graphics g, float cx, float cy, float outerR, float innerR, Color cTop, Color cBot)
        {
            PointF[] pts = new PointF[10];
            double angleStep = Math.PI / 5.0;
            double startAngle = -Math.PI / 2.0;

            for (int i = 0; i < 10; i++)
            {
                double a = startAngle + i * angleStep;
                float r = (i % 2 == 0) ? outerR : innerR;
                pts[i] = new PointF(cx + (float)(Math.Cos(a) * r), cy + (float)(Math.Sin(a) * r));
            }

            using (GraphicsPath sp = new GraphicsPath())
            {
                sp.AddPolygon(pts);
                using (LinearGradientBrush sg = new LinearGradientBrush(
                    new PointF(cx, cy - outerR),
                    new PointF(cx, cy + outerR),
                    cTop, cBot))
                {
                    g.FillPath(sg, sp);
                }
                using (Pen spPen = new Pen(Color.FromArgb(90, 160, 100, 10), 1f))
                {
                    g.DrawPath(spPen, sp);
                }
            }
        }

        public static void DrawDeleteButton(Graphics g, float cx, float cy, bool isHover)
        {
            float r = isHover ? 11f : 9f;
            Color bg = isHover ? Color.FromArgb(239, 68, 68) : Color.FromArgb(200, 220, 38, 38);

            if (isHover)
            {
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(80, 239, 68, 68)))
                {
                    g.FillEllipse(halo, cx - r * 1.4f, cy - r * 1.4f, r * 2.8f, r * 2.8f);
                }
            }

            using (SolidBrush bBrush = new SolidBrush(bg))
            {
                g.FillEllipse(bBrush, cx - r, cy - r, r * 2f, r * 2f);
            }
            using (Pen borderPen = new Pen(Color.White, 1.2f))
            {
                g.DrawEllipse(borderPen, cx - r, cy - r, r * 2f, r * 2f);
            }

            float xSize = r * 0.45f;
            using (Pen xPen = new Pen(Color.White, 1.8f))
            {
                xPen.StartCap = LineCap.Round;
                xPen.EndCap = LineCap.Round;
                g.DrawLine(xPen, cx - xSize, cy - xSize, cx + xSize, cy + xSize);
                g.DrawLine(xPen, cx + xSize, cy - xSize, cx - xSize, cy + xSize);
            }
        }

        public void SaveSettings()
        {
            // Secondary monitors save through the primary so all monitors share one file
            if (_owner != null)
            {
                _owner.SaveSettings();
                return;
            }

            try
            {
                List<string> lines = new List<string>();
                lines.Add("behindwindows=" + BehindActiveWindows.ToString().ToLower());

                // Positions are written in screen coordinates. The primary monitor's top-left is (0,0),
                // so files written before multi-monitor support load unchanged.
                AppendItemLines(lines, this);
                for (int i = 0; i < _linked.Count; i++)
                {
                    AppendItemLines(lines, _linked[i]);
                }

                File.WriteAllLines(_settingsPath, lines.ToArray());
            }
            catch { }
        }

        private static void AppendItemLines(List<string> lines, ChristmasManager m)
        {
            System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
            float ox = m.ScreenBounds.Left;
            float oy = m.ScreenBounds.Top;

            foreach (ChristmasTreeItem t in m.Trees.ToArray())
            {
                lines.Add(string.Format(inv, "tree={0:F1},{1:F1}", t.X + ox, t.Y + oy));
            }

            foreach (ChristmasGiftItem g in m.Gifts.ToArray())
            {
                lines.Add(string.Format(inv, "gift={0:F1},{1:F1},#{2:X2}{3:X2}{4:X2},#{5:X2}{6:X2}{7:X2}",
                    g.X + ox, g.Y + oy, g.BoxColor.R, g.BoxColor.G, g.BoxColor.B, g.RibbonColor.R, g.RibbonColor.G, g.RibbonColor.B));
            }

            foreach (ChristmasLightsItem l in m.Lights.ToArray())
            {
                lines.Add(string.Format(inv, "lights={0:F1},{1:F1},{2:F1},{3:F1}",
                    l.X1 + ox, l.Y1 + oy, l.X2 + ox, l.Y2 + oy));
            }

            foreach (ChristmasStarItem s in m.Stars.ToArray())
            {
                lines.Add(string.Format(inv, "star={0:F1},{1:F1}", s.X + ox, s.Y + oy));
            }

            foreach (ChristmasOrnamentItem o in m.Ornaments.ToArray())
            {
                lines.Add(string.Format(inv, "ornament={0},{1:F1},{2:F1}", o.Type, o.X + ox, o.Y + oy));
            }
        }

        public void LoadSettings()
        {
            try
            {
                Trees.Clear();
                Gifts.Clear();
                Lights.Clear();
                Stars.Clear();
                Ornaments.Clear();

                if (!File.Exists(_settingsPath)) return;
                string[] lines = File.ReadAllLines(_settingsPath);
                foreach (string rawLine in lines)
                {
                    if (string.IsNullOrEmpty(rawLine)) continue;
                    string line = rawLine.Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = line.Substring(0, eq).Trim().ToLower();
                    string val = line.Substring(eq + 1).Trim();

                    // (older files may still contain "santahat=..."; snowman hats are now chosen per snowman)
                    if (key == "behindwindows")
                    {
                        BehindActiveWindows = (val.ToLower() == "true");
                    }
                    else if (key == "tree")
                    {
                        string[] parts = val.Split(',');
                        if (parts.Length >= 2)
                        {
                            float tx, ty;
                            if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tx) &&
                                float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ty))
                            {
                                Trees.Add(new ChristmasTreeItem(tx, ty));
                            }
                        }
                    }
                    else if (key == "gift")
                    {
                        string[] parts = val.Split(',');
                        if (parts.Length >= 2)
                        {
                            float gx, gy;
                            if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gx) &&
                                float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gy))
                            {
                                Color bCol = Color.FromArgb(220, 38, 38);
                                Color rCol = Color.FromArgb(255, 215, 0);
                                if (parts.Length >= 3)
                                {
                                    try { bCol = ColorTranslator.FromHtml(parts[2]); } catch { }
                                }
                                if (parts.Length >= 4)
                                {
                                    try { rCol = ColorTranslator.FromHtml(parts[3]); } catch { }
                                }
                                Gifts.Add(new ChristmasGiftItem(gx, gy, bCol, rCol));
                            }
                        }
                    }
                    else if (key == "lights")
                    {
                        string[] parts = val.Split(',');
                        if (parts.Length >= 4)
                        {
                            float x1, y1, x2, y2;
                            if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x1) &&
                                float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y1) &&
                                float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x2) &&
                                float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y2))
                            {
                                Lights.Add(new ChristmasLightsItem(x1, y1, x2, y2));
                            }
                        }
                    }
                    else if (key == "star")
                    {
                        string[] parts = val.Split(',');
                        if (parts.Length >= 2)
                        {
                            float sx, sy;
                            if (float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sx) &&
                                float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sy))
                            {
                                Stars.Add(new ChristmasStarItem(sx, sy));
                            }
                        }
                    }
                    else if (key == "ornament")
                    {
                        string[] parts = val.Split(',');
                        if (parts.Length >= 3)
                        {
                            string oType = parts[0];
                            float ox, oy;
                            if (float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ox) &&
                                float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out oy))
                            {
                                Ornaments.Add(new ChristmasOrnamentItem(oType, ox, oy));
                            }
                        }
                    }
                }
            }
            catch { }
        }
    }
}
