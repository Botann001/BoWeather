using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace BoWeather.Particles
{
    /// <summary>
    /// Fireflies: three depth layers, each firefly with its own flash rhythm (quick glow-up, slow fade,
    /// a faint ember in between), wandering flight that stays mostly in the lower part of the screen,
    /// a little rise while lit, a short light trail, and a tiny body on the closest ones.
    /// The glow (bloom + bright core) is pre-rendered per colour and brightness level, so each firefly
    /// is a single DrawImage with no per-frame colour matrix.
    /// </summary>
    public class FireflyRenderer
    {
        private static readonly Color[] Palette =
        {
            Color.FromArgb(205, 255, 90),   // classic yellow-green
            Color.FromArgb(160, 255, 110),  // lime
            Color.FromArgb(255, 210, 85),   // warm amber
            Color.FromArgb(140, 255, 200)   // cool mint
        };

        private const int TrailLen = 4;
        private const int SpriteSize = 64;
        private const int Levels = 16;               // brightness steps baked into sprites

        private readonly Bitmap[,] _glow = new Bitmap[4, Levels];   // [colour, brightness]
        private readonly SolidBrush[,] _trailBrush = new SolidBrush[4, 4];
        private readonly SolidBrush _bodyBrush = new SolidBrush(Color.FromArgb(170, 36, 30, 24));
        private readonly SolidBrush _wingBrush = new SolidBrush(Color.FromArgb(38, 200, 215, 235));
        private int _frame = 0;
        private int _groupPeriod = 160;

        public FireflyRenderer()
        {
            for (int c = 0; c < Palette.Length; c++)
            {
                for (int l = 0; l < Levels; l++)
                {
                    _glow[c, l] = MakeGlow(Palette[c], (l + 1) / (float)Levels);
                }
                for (int k = 0; k < 4; k++)
                {
                    _trailBrush[c, k] = new SolidBrush(Color.FromArgb(40 + k * 35, Palette[c]));
                }
            }
        }

        /// <summary>Bloom + hot core in one sprite. The halo grows a little with brightness.</summary>
        private static Bitmap MakeGlow(Color c, float b)
        {
            Bitmap bmp = new Bitmap(SpriteSize, SpriteSize, PixelFormat.Format32bppPArgb);
            float half = SpriteSize * 0.5f;
            Color hot = Color.FromArgb((c.R + 255 * 2) / 3, (c.G + 255 * 2) / 3, (c.B + 225 * 2) / 3);
            for (int y = 0; y < SpriteSize; y++)
            {
                for (int x = 0; x < SpriteSize; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) { bmp.SetPixel(x, y, Color.Transparent); continue; }

                    float halo = (float)Math.Pow(1f - d, 2.2f) * 0.9f * b;           // wide soft bloom
                    float core = (float)Math.Pow(Math.Max(0f, 1f - d * 7f), 1.3f) * Math.Min(1f, 0.35f + b);  // hot centre
                    float a = Math.Min(1f, halo + core);
                    if (a <= 0.003f) { bmp.SetPixel(x, y, Color.Transparent); continue; }

                    float mix = core / Math.Max(0.0001f, halo + core);               // centre is whiter
                    int R = (int)(c.R + (hot.R - c.R) * mix);
                    int G = (int)(c.G + (hot.G - c.G) * mix);
                    int B = (int)(c.B + (hot.B - c.B) * mix);
                    bmp.SetPixel(x, y, Color.FromArgb((int)(a * 255f), R, G, B));
                }
            }
            return bmp;
        }

        /// <summary>Sets up a new firefly. randomY spreads them over the screen (otherwise they drift in from below).</summary>
        public void Init(Particle p, Random rand, int w, int h, bool randomY)
        {
            double r = rand.NextDouble();
            p.Depth = r < 0.35 ? 0 : (r < 0.78 ? 1 : 2);
            p.Size = p.Depth == 0 ? 1.1f + (float)rand.NextDouble() * 0.4f
                   : p.Depth == 1 ? 1.6f + (float)rand.NextDouble() * 0.5f
                   : 2.2f + (float)rand.NextDouble() * 0.6f;
            p.Speed = (p.Depth == 0 ? 0.22f : p.Depth == 1 ? 0.38f : 0.55f) * (0.75f + (float)rand.NextDouble() * 0.5f);
            p.Heading = (float)(rand.NextDouble() * Math.PI * 2);
            p.Turn = 0f;

            int ci = rand.Next(0, 100);
            int pal = ci < 50 ? 0 : (ci < 78 ? 1 : (ci < 91 ? 2 : 3));
            p.Variant = pal;
            p.Color = Palette[pal];

            // Mostly hover in the lower two thirds, like over grass; some roam higher
            p.X = (float)(rand.NextDouble() * w);
            if (randomY)
            {
                bool high = rand.Next(0, 100) < 18;
                p.Y = high ? (float)(rand.NextDouble() * h * 0.4) : (float)(h * (0.35 + rand.NextDouble() * 0.6));
            }
            else
            {
                p.Y = h + 20f;
            }
            p.PrevY = p.Y;

            p.SyncGroup = rand.Next(0, 100) < 22;
            p.FlashPeriod = 75 + rand.Next(0, 110);           // 1.3 - 3 s between flashes
            p.FlashLen = 55 + rand.Next(0, 35);               // a flash lasts 0.9 - 1.5 s
            p.FlashTimer = rand.Next(0, p.FlashPeriod);
            p.Glow = 0f;
            p.FlutterSpeed = 0.35f + (float)rand.NextDouble() * 0.2f;   // wing beat (advanced by the particle loop)
            p.TrailX = new float[TrailLen];
            p.TrailY = new float[TrailLen];
            for (int i = 0; i < TrailLen; i++) { p.TrailX[i] = p.X; p.TrailY[i] = p.Y; }
            p.TrailHead = 0;
        }

        /// <summary>Brightness through one flash: fast glow-up, slower fade.</summary>
        private static float FlashCurve(int t, int len)
        {
            if (t < 0 || t >= len) return 0f;
            float x = t / (float)len;
            if (x < 0.25f)
            {
                float u = x / 0.25f;
                return u * u * (3f - 2f * u);
            }
            float d = 1f - (x - 0.25f) / 0.75f;
            return (float)Math.Pow(d, 1.5);
        }

        /// <summary>Clicked: flash brightly right now and dart away from (fromX, fromY).</summary>
        public static void Startle(Particle p, float fromX, float fromY)
        {
            p.SyncGroup = false;
            p.FlashLen = 60;
            p.FlashTimer = 15;                               // at the peak of a flash
            p.Heading = (float)Math.Atan2(p.Y - fromY, p.X - fromX);
            p.Turn = 0f;
            p.Boost = 4f;
        }

        /// <summary>A nearby firefly answers with a flash after a short delay.</summary>
        public static void Answer(Particle p, int delayFrames)
        {
            p.SyncGroup = false;
            p.FlashLen = 50;
            p.FlashTimer = -delayFrames;
        }

        /// <summary>Called once per frame before the fireflies are updated.</summary>
        public void BeginFrame(Random rand)
        {
            _frame++;
            if (_frame % _groupPeriod == 0) _groupPeriod = 140 + rand.Next(0, 60);
        }

        public void Update(Particle p, Random rand, int w, int h, float wind)
        {
            // Flash rhythm: most flash on their own; a group flashes together in a gentle ripple
            int t;
            if (p.SyncGroup)
            {
                t = (_frame + (int)(p.X * 0.02f)) % _groupPeriod;
            }
            else
            {
                if (++p.FlashTimer >= p.FlashPeriod)
                {
                    p.FlashTimer = 0;
                    p.FlashPeriod = 75 + rand.Next(0, 110);
                }
                t = p.FlashTimer;
            }
            p.Glow = FlashCurve(t, p.FlashLen);

            // Wandering flight: the turn rate drifts smoothly
            bool swirling = p.SwirlFrames > 0;
            if (swirling) p.SwirlFrames--;          // circling around the character who let it out
            else
            {
                p.Turn += (float)((rand.NextDouble() - 0.5) * 0.012);
                p.Turn *= 0.965f;
            }
            p.Heading += p.Turn;

            // Stay mostly in the lower part of the screen
            float steer = 0f;
            if (p.Y < h * 0.32f && p.Depth > 0) steer = 0.012f;
            else if (p.Y > h * 0.97f) steer = -0.03f;

            float sp = p.Speed * (1f + p.Boost);
            if (!swirling) p.Boost *= 0.975f;
            float vx = (float)Math.Cos(p.Heading) * sp + wind * 0.12f;
            float vy = (float)Math.Sin(p.Heading) * sp * 0.7f + steer * 30f
                     + (float)Math.Sin(p.FlutterPhase * 0.15f) * 0.08f
                     - p.Glow * 0.2f;                           // a small rise while glowing

            p.PrevY = p.Y;
            p.X += vx;
            p.Y += vy;

            if (p.X < -40) p.X = w + 30;
            else if (p.X > w + 40) p.X = -30;
            if (p.Y < -40) p.Y = h + 20;
            else if (p.Y > h + 40) p.Y = h * 0.6f;

            // Trail of recent positions (every 3rd frame, so it spreads out a little)
            if (_frame % 3 == 0)
            {
                p.TrailHead = (p.TrailHead + 1) % TrailLen;
                p.TrailX[p.TrailHead] = p.X;
                p.TrailY[p.TrailHead] = p.Y;
            }
        }

        public void Draw(Graphics g, Particle p)
        {
            float fade = Math.Max(0f, Math.Min(1f, p.Alpha));
            if (fade <= 0.01f) return;
            float depthDim = p.Depth == 0 ? 0.62f : (p.Depth == 1 ? 0.9f : 1f);
            float b = Math.Max(0.12f, p.Glow) * depthDim * fade;       // a faint ember between flashes
            int pal = p.Variant;
            float s = p.Size;

            // Short fading light trail while lit (middle and near layers)
            if (p.Depth > 0 && p.Glow > 0.4f && p.TrailX != null && fade > 0.5f)
            {
                for (int k = 1; k < TrailLen; k++)
                {
                    int idx = (p.TrailHead - k + TrailLen) % TrailLen;
                    float tr = s * (1.1f - k * 0.18f);
                    g.FillEllipse(_trailBrush[pal, TrailLen - 1 - k], p.TrailX[idx] - tr, p.TrailY[idx] - tr, tr * 2f, tr * 2f);
                }
            }

            // Glow: one pre-rendered sprite picked by brightness
            int level = Math.Max(0, Math.Min(Levels - 1, (int)(b * Levels)));
            float radius = s * (p.Depth == 2 ? 19f : 15f) * (0.22f + 0.78f * b);   // dim embers stay small and cheap
            int d = (int)(radius * 2f);
            g.DrawImage(_glow[pal, level], (int)(p.X - radius), (int)(p.Y - radius), d, d);

            // Tiny body with fluttering wings on the closest fireflies
            if (p.Depth == 2 && fade > 0.5f)
            {
                double a = p.Heading;
                float cx = (float)Math.Cos(a), sy = (float)Math.Sin(a);
                float bx = p.X + cx * s * 1.1f, by = p.Y + sy * s * 1.1f;          // body ahead of the light
                float flap = (float)Math.Abs(Math.Sin(p.FlutterPhase));
                float wr = s * (0.5f + flap * 0.9f);
                g.FillEllipse(_wingBrush, bx - wr - sy * s * 0.6f, by - wr + cx * s * 0.6f, wr * 2f, wr * 2f);
                g.FillEllipse(_wingBrush, bx - wr + sy * s * 0.6f, by - wr - cx * s * 0.6f, wr * 2f, wr * 2f);
                g.FillEllipse(_bodyBrush, bx - s * 0.7f, by - s * 0.7f, s * 1.4f, s * 1.4f);
            }
        }
    }
}
