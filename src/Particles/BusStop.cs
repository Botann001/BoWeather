using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BoWeather.Particles
{
    /// <summary>A bus stop standing on the taskbar or a window. Rain stops at its roof; characters shelter in it.</summary>
    public class BusStop
    {
        public float X, Y;              // X = centre, Y = ground line
        public float Vy, PrevY;
        public bool Falling, Grabbed;
        public float GrabOffsetX, GrabOffsetY;
        public IntPtr Window = IntPtr.Zero;
        public float WinOffsetX;
        public float Alpha = 1f;
        public float Hits;
        public readonly RainCharacter[] Seats = new RainCharacter[2];

        public int FreeSeat()
        {
            for (int i = 0; i < Seats.Length; i++) if (Seats[i] == null) return i;
            return -1;
        }

        public void ClearSeat(RainCharacter c)
        {
            for (int i = 0; i < Seats.Length; i++) if (Seats[i] == c) Seats[i] = null;
        }
    }

    /// <summary>
    /// The bus stop picture (assets/rain/bus_stop.png), scaled so its bench matches the sitting characters,
    /// with the glass back panel made see-through. Geometry is measured from the image when it loads.
    /// All positions are relative to the stop's centre X and ground line Y.
    /// </summary>
    public class BusStopSprite
    {
        public Bitmap Image;
        public float OffsetX, OffsetY;          // where (X, Y) is inside Image
        public float RoofLeft, RoofRight;       // roof extent (relative x)
        public float RoofTop, RoofBottom;       // relative y (negative = above ground)
        public float BenchLeft, BenchRight;     // bench extent (relative x)
        public float[] SeatX = new float[2];    // where sitting characters are placed

        // Rows in the source picture, as fractions of its height (measured on the provided image)
        private const float GroundRow = 640f / 671f;   // middle of the pavement slab: where feet stand
        private const float SeatRow = 540f / 671f;     // bench seat surface
        private const float RoofBottomRow = 107f / 671f;

        /// <summary>Height of a sitting character's seat above the feet, in display pixels.</summary>
        public const float SeatHeightPx = 36f;

        private static BusStopSprite _sprite;
        private static bool _tried;
        private static readonly object _lock = new object();

        public static BusStopSprite Get()
        {
            lock (_lock)
            {
                if (_tried) return _sprite;
                _tried = true;
                try { _sprite = Load(); } catch { _sprite = null; }
                return _sprite;
            }
        }

        private static string FindFile()
        {
            string asmDir = "";
            try { asmDir = Path.GetDirectoryName(typeof(BusStopSprite).Assembly.Location) ?? ""; } catch { }
            string[] candidates =
            {
                Path.Combine(asmDir, "assets", "rain", "bus_stop.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "rain", "bus_stop.png"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "assets", "rain", "bus_stop.png"),
                Path.Combine(Environment.CurrentDirectory, "assets", "rain", "bus_stop.png")
            };
            foreach (string c in candidates) { try { if (File.Exists(c)) return c; } catch { } }
            return null;
        }

        private static BusStopSprite Load()
        {
            string file = FindFile();
            if (file == null) return null;

            using (Bitmap src = new Bitmap(file))
            {
                int w = src.Width, h = src.Height;
                int[] px = new int[w * h];
                using (Bitmap b = src.Clone(new Rectangle(0, 0, w, h), PixelFormat.Format32bppArgb))
                {
                    BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    Marshal.Copy(d.Scan0, px, 0, px.Length);
                    b.UnlockBits(d);
                }

                // Opaque extent, roof extent (a row just under the roof top) and bench extent (brown wood)
                int top = h, left = w, right = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (((px[y * w + x] >> 24) & 255) > 40) { if (y < top) top = y; if (x < left) left = x; if (x > right) right = x; }
                int roofRow = Math.Min(h - 1, top + Math.Max(4, (int)(h * 0.03f)));
                int rl = w, rr = -1;
                for (int x = 0; x < w; x++) if (((px[roofRow * w + x] >> 24) & 255) > 40) { if (x < rl) rl = x; if (x > rr) rr = x; }
                int bl = w, br = -1;
                int seatY = (int)(h * SeatRow);
                for (int y = seatY - 20; y <= seatY + 5 && y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int p = px[y * w + x];
                        int A = (p >> 24) & 255, R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                        if (A > 200 && R > 120 && G > 70 && G < 125 && B < 90 && R - B > 50) { if (x < bl) bl = x; if (x > br) br = x; }
                    }
                if (br < 0) { bl = (int)(w * 0.25f); br = (int)(w * 0.6f); }

                // Make the light-blue glass see-through so the wallpaper shows behind the stop
                for (int i = 0; i < px.Length; i++)
                {
                    int p = px[i];
                    int A = (p >> 24) & 255;
                    if (A < 200) continue;
                    int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                    if (B > 200 && G > 190 && B - R > 12 && R > 150)
                    {
                        px[i] = (95 << 24) | (R << 16) | (G << 8) | B;
                    }
                }

                float groundSrc = h * GroundRow;
                float s = SeatHeightPx / Math.Max(1f, groundSrc - h * SeatRow);
                int dw = (int)Math.Ceiling(w * s), dh = (int)Math.Ceiling(h * s);

                BusStopSprite sp = new BusStopSprite();
                using (Bitmap fixedSrc = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                {
                    BitmapData d = fixedSrc.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    Marshal.Copy(px, 0, d.Scan0, px.Length);
                    fixedSrc.UnlockBits(d);

                    sp.Image = new Bitmap(dw, dh, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(sp.Image))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.DrawImage(fixedSrc, new Rectangle(0, 0, dw, dh), 0, 0, w, h, GraphicsUnit.Pixel);
                    }
                }

                float cx = (left + right) * 0.5f;
                sp.OffsetX = cx * s;
                sp.OffsetY = groundSrc * s;
                sp.RoofLeft = (rl - cx) * s;
                sp.RoofRight = (rr - cx) * s;
                sp.RoofTop = (top - groundSrc) * s;
                sp.RoofBottom = (h * RoofBottomRow - groundSrc) * s;
                sp.BenchLeft = (bl - cx) * s;
                sp.BenchRight = (br - cx) * s;
                float bw = sp.BenchRight - sp.BenchLeft;
                sp.SeatX[0] = sp.BenchLeft + bw * 0.3f;
                sp.SeatX[1] = sp.BenchLeft + bw * 0.72f;
                return sp;
            }
        }
    }
}
