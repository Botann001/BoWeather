using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BoWeather.Particles
{
    /// <summary>One colour choice for a part of a character's outfit. Id "" = the original colour.</summary>
    public class LookSwatch
    {
        public string Id, En, Idn;
        public Color Color;
        public LookSwatch(string id, string en, string idn, Color color) { Id = id; En = en; Idn = idn; Color = color; }
    }

    /// <summary>A part of the picture that can be recoloured.</summary>
    public class LookPart
    {
        public string Id, En, Idn;
        public byte Class;               // pixel class in the picture (see CharacterLooks)
        public LookSwatch[] Swatches;
        public bool UniformOnly;         // only on the school uniform (other outfits have other colours there)
        public LookPart(string id, string en, string idn, byte cls, LookSwatch[] swatches, bool uniformOnly = false) { Id = id; En = en; Idn = idn; Class = cls; Swatches = swatches; UniformOnly = uniformOnly; }
    }

    /// <summary>The outfit of one character slot (e.g. schoolgirl 1): part colours and a hat.</summary>
    public class CharacterLook
    {
        public readonly Dictionary<string, string> Colors = new Dictionary<string, string>();
        public string Hat = "";
        public string Outfit = "";       // "" = school uniform, otherwise an outfits/<name> folder

        public string GetColor(string part)
        {
            string v;
            return Colors.TryGetValue(part, out v) ? v : "";
        }

        public void SetColor(string part, string id)
        {
            if (string.IsNullOrEmpty(id)) Colors.Remove(part);
            else Colors[part] = id;
        }

        public void Reset()
        {
            Colors.Clear();
            Hat = "";
            Outfit = "";
        }

        /// <summary>Key of the recolouring (hat not included): the same key gives the same pictures.</summary>
        public string ColorKey
        {
            get
            {
                List<string> keys = new List<string>(Colors.Keys);
                keys.Sort(StringComparer.Ordinal);
                List<string> parts = new List<string>();
                foreach (string k in keys) parts.Add(k + "=" + Colors[k]);
                return string.Join(";", parts.ToArray());
            }
        }

        public string Serialize()
        {
            string s = ColorKey;
            if (!string.IsNullOrEmpty(Hat)) s += (s.Length > 0 ? ";" : "") + "hat=" + Hat;
            if (!string.IsNullOrEmpty(Outfit)) s += (s.Length > 0 ? ";" : "") + "outfit=" + Outfit;
            return s;
        }

        public static CharacterLook Parse(string s)
        {
            CharacterLook l = new CharacterLook();
            if (string.IsNullOrEmpty(s)) return l;
            foreach (string kv in s.Split(';'))
            {
                int eq = kv.IndexOf('=');
                if (eq <= 0) continue;
                string k = kv.Substring(0, eq).Trim(), v = kv.Substring(eq + 1).Trim();
                if (k == "hat") l.Hat = v;
                else if (k == "outfit") l.Outfit = v;
                else if (v.Length > 0) l.Colors[k] = v;
            }
            return l;
        }
    }

    /// <summary>
    /// Outfits for the schoolgirl / schoolboy: recolouring parts of the AI pictures (hair, uniform, ribbon,
    /// socks, shoes, umbrella) and hats drawn on the head. Every character slot (girl 1..4, boy 1..4) keeps
    /// its own outfit in character_looks.txt next to the exe, so it comes back after a restart.
    /// </summary>
    public static class CharacterLooks
    {
        // Pixel classes found in a picture
        public const byte ClsNone = 0, ClsUmbrella = 1, ClsUniform = 2, ClsSocks = 3, ClsRibbon = 4, ClsHair = 5, ClsShoes = 6;

        private static readonly LookSwatch[] HairSwatches =
        {
            new LookSwatch("", "Original", "Asli", Color.FromArgb(78, 46, 36)),
            new LookSwatch("black", "Black", "Hitam", Color.FromArgb(34, 32, 38)),
            new LookSwatch("lightbrown", "Light brown", "Cokelat muda", Color.FromArgb(160, 108, 64)),
            new LookSwatch("blonde", "Blonde", "Pirang", Color.FromArgb(232, 196, 112)),
            new LookSwatch("auburn", "Auburn", "Merah", Color.FromArgb(172, 62, 40)),
            new LookSwatch("pink", "Pink", "Merah muda", Color.FromArgb(240, 150, 192)),
            new LookSwatch("blue", "Blue", "Biru", Color.FromArgb(92, 132, 214)),
            new LookSwatch("silver", "Silver", "Perak", Color.FromArgb(196, 200, 212))
        };

        private static readonly LookSwatch[] UniformSwatches =
        {
            new LookSwatch("", "Original", "Asli", Color.FromArgb(44, 56, 88)),
            new LookSwatch("black", "Black", "Hitam", Color.FromArgb(36, 36, 42)),
            new LookSwatch("gray", "Gray", "Abu-abu", Color.FromArgb(122, 128, 140)),
            new LookSwatch("maroon", "Maroon", "Merah marun", Color.FromArgb(122, 32, 48)),
            new LookSwatch("green", "Dark green", "Hijau tua", Color.FromArgb(42, 94, 64)),
            new LookSwatch("brown", "Brown", "Cokelat", Color.FromArgb(112, 76, 50)),
            new LookSwatch("skyblue", "Sky blue", "Biru muda", Color.FromArgb(112, 162, 222)),
            new LookSwatch("beige", "Beige", "Krem", Color.FromArgb(204, 186, 150))
        };

        private static readonly LookSwatch[] RibbonSwatches =
        {
            new LookSwatch("", "Original", "Asli", Color.FromArgb(190, 44, 56)),
            new LookSwatch("blue", "Blue", "Biru", Color.FromArgb(52, 102, 212)),
            new LookSwatch("green", "Green", "Hijau", Color.FromArgb(52, 152, 84)),
            new LookSwatch("yellow", "Yellow", "Kuning", Color.FromArgb(242, 200, 52)),
            new LookSwatch("pink", "Pink", "Merah muda", Color.FromArgb(242, 122, 172)),
            new LookSwatch("purple", "Purple", "Ungu", Color.FromArgb(132, 72, 192)),
            new LookSwatch("black", "Black", "Hitam", Color.FromArgb(40, 40, 46)),
            new LookSwatch("white", "White", "Putih", Color.FromArgb(244, 244, 246))
        };

        private static readonly LookSwatch[] SocksSwatches =
        {
            new LookSwatch("", "Original", "Asli", Color.FromArgb(44, 56, 88)),
            new LookSwatch("white", "White", "Putih", Color.FromArgb(242, 242, 244)),
            new LookSwatch("black", "Black", "Hitam", Color.FromArgb(36, 36, 42)),
            new LookSwatch("gray", "Gray", "Abu-abu", Color.FromArgb(128, 132, 142)),
            new LookSwatch("red", "Red", "Merah", Color.FromArgb(192, 44, 54)),
            new LookSwatch("pink", "Pink", "Merah muda", Color.FromArgb(242, 150, 186))
        };

        private static readonly LookSwatch[] ShoesSwatches =
        {
            new LookSwatch("", "Original", "Asli", Color.FromArgb(110, 62, 44)),
            new LookSwatch("black", "Black", "Hitam", Color.FromArgb(34, 34, 40)),
            new LookSwatch("white", "White", "Putih", Color.FromArgb(240, 240, 242)),
            new LookSwatch("red", "Red", "Merah", Color.FromArgb(196, 46, 52)),
            new LookSwatch("blue", "Blue", "Biru", Color.FromArgb(52, 92, 184)),
            new LookSwatch("pink", "Pink", "Merah muda", Color.FromArgb(240, 140, 180))
        };

        private static readonly LookSwatch[] UmbrellaSwatches =
        {
            new LookSwatch("", "Original", "Asli", Color.FromArgb(132, 196, 236)),
            new LookSwatch("red", "Red", "Merah", Color.FromArgb(232, 84, 84)),
            new LookSwatch("yellow", "Yellow", "Kuning", Color.FromArgb(250, 212, 72)),
            new LookSwatch("green", "Green", "Hijau", Color.FromArgb(112, 202, 122)),
            new LookSwatch("pink", "Pink", "Merah muda", Color.FromArgb(246, 152, 192)),
            new LookSwatch("purple", "Purple", "Ungu", Color.FromArgb(172, 132, 232)),
            new LookSwatch("orange", "Orange", "Oranye", Color.FromArgb(250, 152, 62)),
            new LookSwatch("navy", "Navy", "Biru tua", Color.FromArgb(52, 72, 132))
        };

        public static readonly LookPart[] GirlParts =
        {
            new LookPart("hair", "Hair", "Rambut", ClsHair, HairSwatches),
            new LookPart("skirt", "Collar & skirt", "Kerah & rok", ClsUniform, UniformSwatches, true),
            new LookPart("ribbon", "Ribbon", "Pita", ClsRibbon, RibbonSwatches, true),
            new LookPart("socks", "Socks", "Kaus kaki", ClsSocks, SocksSwatches, true),
            new LookPart("shoes", "Shoes", "Sepatu", ClsShoes, ShoesSwatches),
            new LookPart("umbrella", "Umbrella", "Payung", ClsUmbrella, UmbrellaSwatches)
        };

        public static readonly LookPart[] BoyParts =
        {
            new LookPart("hair", "Hair", "Rambut", ClsHair, HairSwatches),
            new LookPart("uniform", "Uniform", "Seragam", ClsUniform, UniformSwatches, true),
            new LookPart("shoes", "Shoes", "Sepatu", ClsShoes, ShoesSwatches),
            new LookPart("umbrella", "Umbrella", "Payung", ClsUmbrella, UmbrellaSwatches)
        };

        public static LookPart[] PartsFor(string kind) { return kind == "boy" ? BoyParts : GirlParts; }

        /// <summary>The parts that can be recoloured on an outfit ("" = uniform: all of them).</summary>
        public static LookPart[] PartsFor(string kind, string outfit)
        {
            LookPart[] all = PartsFor(kind);
            if (string.IsNullOrEmpty(outfit)) return all;
            List<LookPart> l = new List<LookPart>();
            foreach (LookPart p in all) if (!p.UniformOnly) l.Add(p);
            return l.ToArray();
        }

        /// <summary>Name shown for an outfit folder.</summary>
        public static string OutfitName(string outfit, bool isId)
        {
            if (string.IsNullOrEmpty(outfit)) return isId ? "Seragam" : "Uniform";
            if (string.Equals(outfit, "winter", StringComparison.OrdinalIgnoreCase)) return isId ? "Mantel Salju" : "Winter coat";
            if (string.Equals(outfit, "autumn", StringComparison.OrdinalIgnoreCase)) return isId ? "Sweter Gugur" : "Autumn knit";
            if (string.Equals(outfit, "spring", StringComparison.OrdinalIgnoreCase)) return isId ? "Pastel Semi" : "Spring pastel";
            if (outfit.Length == 0) return outfit;
            return char.ToUpperInvariant(outfit[0]) + outfit.Substring(1).Replace('_', ' ');
        }

        /// <summary>Hats: id, English, Indonesian. "" = no hat.</summary>
        public static readonly string[][] Hats =
        {
            new[] { "straw", "Straw hat", "Topi jerami" },
            new[] { "beanie", "Beanie", "Kupluk" },
            new[] { "cap", "Cap", "Topi" },
            new[] { "party", "Party hat", "Topi pesta" },
            new[] { "flowers", "Flower crown", "Mahkota bunga" },
            new[] { "catears", "Cat ears", "Telinga kucing" }
        };

        // ------------------------------------------------------------------
        // Slots and saving
        // ------------------------------------------------------------------

        public const int SlotsPerKind = 4;
        private static readonly object _lock = new object();
        private static readonly Dictionary<string, CharacterLook> _looks = new Dictionary<string, CharacterLook>();
        private static readonly HashSet<string> _slotsInUse = new HashSet<string>();
        private static bool _loaded;

        /// <summary>File for the outfits; null = do not save (tests). Defaults to character_looks.txt next to the exe.</summary>
        public static string SavePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "character_looks.txt");

        private static string SlotKey(string kind, int slot) { return kind + slot; }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                if (SavePath == null || !File.Exists(SavePath)) return;
                foreach (string line in File.ReadAllLines(SavePath))
                {
                    int bar = line.IndexOf('|');
                    if (bar <= 0) continue;
                    _looks[line.Substring(0, bar).Trim()] = CharacterLook.Parse(line.Substring(bar + 1));
                }
            }
            catch { }
        }

        /// <summary>A new character takes the lowest free slot of its kind (1..4) and that slot's saved outfit.</summary>
        public static int TakeSlot(string kind)
        {
            lock (_lock)
            {
                EnsureLoaded();
                for (int i = 1; i <= SlotsPerKind; i++)
                {
                    string k = SlotKey(kind, i);
                    if (_slotsInUse.Add(k)) return i;
                }
                return 0;
            }
        }

        public static void ReleaseSlot(string kind, int slot)
        {
            if (slot <= 0) return;
            lock (_lock) _slotsInUse.Remove(SlotKey(kind, slot));
        }

        /// <summary>The outfit of a slot (created empty when there is none yet). Changes to it are kept.</summary>
        public static CharacterLook LookFor(string kind, int slot)
        {
            lock (_lock)
            {
                EnsureLoaded();
                if (slot <= 0) return new CharacterLook();
                string k = SlotKey(kind, slot);
                CharacterLook l;
                if (!_looks.TryGetValue(k, out l)) { l = new CharacterLook(); _looks[k] = l; }
                return l;
            }
        }

        public static void Save()
        {
            if (SavePath == null) return;
            try
            {
                List<string> lines = new List<string>();
                lock (_lock)
                {
                    List<string> keys = new List<string>(_looks.Keys);
                    keys.Sort(StringComparer.Ordinal);
                    foreach (string k in keys)
                    {
                        string s = _looks[k].Serialize();
                        if (s.Length > 0) lines.Add(k + "|" + s);
                    }
                }
                File.WriteAllLines(SavePath, lines.ToArray());
            }
            catch { }
        }

        // ------------------------------------------------------------------
        // Finding the parts in a picture
        // ------------------------------------------------------------------

        private class FrameInfo
        {
            public int W, H;
            public int[] Px;           // straight ARGB
            public byte[] Cls;
            public bool HasHead;
            public float HeadX, HeadTop, HeadW;
        }

        private static void ToHsv(int r, int g, int b, out float h, out float s, out float v)
        {
            int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            v = mx / 255f;
            s = mx == 0 ? 0f : (mx - mn) / (float)mx;
            if (mx == mn) { h = 0f; return; }
            float d = mx - mn;
            if (mx == r) h = 60f * (((g - b) / d) % 6f);
            else if (mx == g) h = 60f * ((b - r) / d + 2f);
            else h = 60f * ((r - g) / d + 4f);
            if (h < 0f) h += 360f;
        }

        private static int FromHsv(float h, float s, float v, int a)
        {
            h = ((h % 360f) + 360f) % 360f;
            s = Math.Max(0f, Math.Min(1f, s));
            v = Math.Max(0f, Math.Min(1f, v));
            float c = v * s, x = c * (1f - Math.Abs((h / 60f) % 2f - 1f)), m = v - c;
            float r, g, b;
            if (h < 60f) { r = c; g = x; b = 0f; }
            else if (h < 120f) { r = x; g = c; b = 0f; }
            else if (h < 180f) { r = 0f; g = c; b = x; }
            else if (h < 240f) { r = 0f; g = x; b = c; }
            else if (h < 300f) { r = x; g = 0f; b = c; }
            else { r = c; g = 0f; b = x; }
            int R = (int)Math.Round((r + m) * 255f), G = (int)Math.Round((g + m) * 255f), B = (int)Math.Round((b + m) * 255f);
            return (a << 24) | (R << 16) | (G << 8) | B;
        }

        private static bool IsUmbrella(float h, float s, float v) { return h >= 185f && h <= 215f && s > 0.25f && v > 0.55f; }
        private static bool IsNavy(float h, float s, float v) { return h >= 195f && h <= 255f && s > 0.12f && v > 0.08f && v < 0.6f; }
        private static bool IsBrown(float h, float s, float v) { return (h >= 330f || h <= 42f) && s >= 0.15f && v >= 0.08f && v <= 0.6f; }
        private static bool IsHairish(float h, float s, float v)
        {
            return v <= 0.62f && v >= 0.06f && (h >= 330f || h <= 42f) && s >= 0.12f;
        }
        private static bool IsRed(float h, float s, float v) { return (h <= 15f || h >= 330f) && s > 0.42f && v > 0.3f; }

        private static FrameInfo Analyze(CharacterFrame f, bool girl)
        {
            FrameInfo fi = f.LookInfo as FrameInfo;
            if (fi != null) return fi;

            int w = f.Image.Width, h = f.Image.Height;
            fi = new FrameInfo();
            fi.W = w; fi.H = h;
            fi.Px = new int[w * h];
            using (Bitmap c = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(c)) g.DrawImageUnscaled(f.Image, 0, 0);
                BitmapData d = c.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, fi.Px, 0, fi.Px.Length);
                c.UnlockBits(d);
            }
            byte[] cls = new byte[w * h];
            float[] hh = new float[w * h], ss = new float[w * h], vv = new float[w * h];
            bool[] solid = new bool[w * h];
            for (int i = 0; i < w * h; i++)
            {
                int p = fi.Px[i];
                if (((p >> 24) & 255) < 60) continue;
                solid[i] = true;
                ToHsv((p >> 16) & 255, (p >> 8) & 255, p & 255, out hh[i], out ss[i], out vv[i]);
            }

            // Umbrella canopy and the navy uniform
            int canopyBottom = -1;
            for (int i = 0; i < w * h; i++)
            {
                if (!solid[i]) continue;
                if (IsUmbrella(hh[i], ss[i], vv[i]))
                {
                    cls[i] = ClsUmbrella;
                    if (i / w < h * 0.45f) canopyBottom = Math.Max(canopyBottom, i / w);
                }
                else if (((fi.Px[i] >> 24) & 255) >= 120 && IsNavy(hh[i], ss[i], vv[i])) cls[i] = ClsUniform;   // not the soft dark shadow under the feet
            }
            // Pale-blue highlights and edges of the canopy right next to it belong to the umbrella too
            for (int pass = 0; pass < 2; pass++)
            {
                List<int> add = new List<int>();
                for (int i = 0; i < w * h; i++)
                {
                    if (!solid[i] || cls[i] != ClsNone) continue;
                    if (!(hh[i] >= 175f && hh[i] <= 230f && ss[i] > 0.06f && vv[i] > 0.5f)) continue;
                    int x = i % w, y = i / w;
                    bool near = false;
                    for (int dy = -1; dy <= 1 && !near; dy++)
                        for (int dx = -1; dx <= 1 && !near; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < w && ny < h && cls[ny * w + nx] == ClsUmbrella) near = true;
                        }
                    if (near) add.Add(i);
                }
                foreach (int i in add) cls[i] = ClsUmbrella;
            }

            // Head: use thick horizontal hair runs (>= 5 px wide) so thin umbrella shafts are excluded from crown size & position
            int limit = (int)(h * 0.8f);
            bool[] thick = new bool[w * h];
            for (int y = 0; y < limit; y++)
            {
                int x = 0;
                while (x < w)
                {
                    if (solid[y * w + x] && cls[y * w + x] == ClsNone && IsHairish(hh[y * w + x], ss[y * w + x], vv[y * w + x]))
                    {
                        int x0 = x;
                        while (x < w && solid[y * w + x] && cls[y * w + x] == ClsNone && IsHairish(hh[y * w + x], ss[y * w + x], vv[y * w + x])) x++;
                        if (x - x0 >= 5) for (int q = x0; q < x; q++) thick[y * w + q] = true;
                    }
                    else x++;
                }
            }
            int hairTop = -1;
            bool[] crownMask = new bool[w * h];
            {
                List<int> biggest = null;
                ForEachComponent(w, h, delegate(int i)
                {
                    return i / w < limit && thick[i];
                }, delegate(List<int> comp)
                {
                    if (biggest == null || comp.Count > biggest.Count) biggest = new List<int>(comp);
                });
                if (biggest != null && biggest.Count >= 30)
                {
                    hairTop = h;
                    foreach (int q in biggest) { crownMask[q] = true; hairTop = Math.Min(hairTop, q / w); }
                }
            }
            int headRows = girl ? 30 : 27;
            int headBottom = hairTop >= 0 ? hairTop + headRows : -1;
            if (hairTop >= 0)
            {
                // Hair = hairish areas in the head rows overlapping the thick crown (excludes thin wooden umbrella shaft)
                int hb = Math.Min(h, headBottom);
                ForEachComponent(w, h, delegate(int i)
                {
                    int y = i / w;
                    return y >= hairTop && y < hb && solid[i] && cls[i] == ClsNone && IsHairish(hh[i], ss[i], vv[i]);
                }, delegate(List<int> comp)
                {
                    if (comp.Count < 24) return;
                    int thickOverlap = 0;
                    foreach (int q in comp) if (thick[q]) thickOverlap++;
                    if (thickOverlap >= 10) foreach (int q in comp) cls[q] = ClsHair;
                });
                int minX = w, maxX = -1;
                for (int y = hairTop; y < Math.Min(hb, hairTop + 8); y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (crownMask[y * w + x]) { minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); }
                    }
                }
                if (maxX > minX)
                {
                    fi.HasHead = true;
                    fi.HeadTop = hairTop;
                    fi.HeadX = (minX + maxX + 1) * 0.5f;
                    fi.HeadW = Math.Max(14f, Math.Min(26f, maxX - minX + 1));
                }
            }

            // Shoes: brown at the feet
            float feet = f.OffsetY;
            for (int y = 0; y < h; y++)
            {
                if (feet - y >= 11f) continue;
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (solid[i] && cls[i] == ClsNone && IsBrown(hh[i], ss[i], vv[i])) cls[i] = ClsShoes;
                }
            }

            if (girl)
            {
                // Ribbon: red below the face, at least a few pixels big (not the mouth)
                int minY = headBottom >= 0 ? hairTop + 18 : 0;
                MarkComponents(cls, w, h, delegate(int i)
                {
                    int y = i / w;
                    return solid[i] && cls[i] == ClsNone && y > minY && feet - y > 14f && IsRed(hh[i], ss[i], vv[i]);
                }, ClsRibbon, 10);

                // Socks: the navy right above each shoe (at most 30 px up)
                for (int x = 0; x < w; x++)
                {
                    int top = -1;
                    for (int y = 0; y < h; y++) if (cls[y * w + x] == ClsShoes) { top = y; break; }
                    if (top < 0) continue;
                    int y2 = top - 1, skipped = 0;
                    while (y2 >= 0 && skipped < 3 && cls[y2 * w + x] != ClsUniform) { y2--; skipped++; }
                    int run = 0;
                    while (y2 >= 0 && run < 30 && cls[y2 * w + x] == ClsUniform)
                    {
                        cls[y2 * w + x] = ClsSocks;
                        y2--; run++;
                    }
                }
            }

            fi.Cls = cls;
            f.LookInfo = fi;
            return fi;
        }

        private static void MarkComponents(byte[] cls, int w, int h, Predicate<int> test, byte mark, int minSize)
        {
            ForEachComponent(w, h, test, delegate(List<int> comp)
            {
                if (comp.Count >= minSize) foreach (int q in comp) cls[q] = mark;
            });
        }

        /// <summary>Calls found for every 8-connected group of pixels that pass test.</summary>
        private static void ForEachComponent(int w, int h, Predicate<int> test, Action<List<int>> found)
        {
            bool[] seen = new bool[w * h];
            List<int> comp = new List<int>();
            Stack<int> st = new Stack<int>();
            for (int i = 0; i < w * h; i++)
            {
                if (seen[i] || !test(i)) continue;
                comp.Clear();
                seen[i] = true;
                st.Push(i);
                while (st.Count > 0)
                {
                    int q = st.Pop();
                    comp.Add(q);
                    int qx = q % w, qy = q / w;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = qx + dx, ny = qy + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int n = ny * w + nx;
                            if (seen[n] || !test(n)) continue;
                            seen[n] = true;
                            st.Push(n);
                        }
                    }
                }
                found(comp);
            }
        }

        /// <summary>Head position in the frame picture (pixels from the picture's top-left). False if no head was found.</summary>
        public static bool HeadOf(CharacterFrame f, string kind, out float headX, out float headTop, out float headW)
        {
            headX = headTop = headW = 0f;
            if (f == null || f.Image == null) return false;
            FrameInfo fi;
            lock (_lock) fi = Analyze(f, kind != "boy");
            if (!fi.HasHead) return false;
            headX = fi.HeadX; headTop = fi.HeadTop; headW = fi.HeadW;
            return true;
        }

        // ------------------------------------------------------------------
        // Recolouring
        // ------------------------------------------------------------------

        private static readonly Dictionary<string, float[]> _refs = new Dictionary<string, float[]>();

        /// <summary>Typical saturation / brightness of a class in this character's pictures (median over a few poses).</summary>
        private static float[] Reference(string kind, CharacterSpriteSet set, byte cls)
        {
            string key = kind + "/" + set.Outfit + cls;
            float[] r;
            if (_refs.TryGetValue(key, out r)) return r;
            List<float> s = new List<float>(), v = new List<float>();
            List<CharacterFrame> sample = new List<CharacterFrame>();
            if (set.WalkRight != null) sample.Add(set.WalkRight[0]);
            if (set.StandNoUmbrellaRight != null) sample.Add(set.StandNoUmbrellaRight);
            if (set.StandFrontRight != null) sample.Add(set.StandFrontRight);
            foreach (CharacterFrame f in sample)
            {
                FrameInfo fi = Analyze(f, kind != "boy");
                for (int i = 0; i < fi.Cls.Length; i++)
                {
                    if (fi.Cls[i] != cls || ((fi.Px[i] >> 24) & 255) < 200) continue;
                    float hh, sv, vv;
                    ToHsv((fi.Px[i] >> 16) & 255, (fi.Px[i] >> 8) & 255, fi.Px[i] & 255, out hh, out sv, out vv);
                    s.Add(sv); v.Add(vv);
                }
            }
            if (s.Count == 0) r = new float[] { 0.4f, 0.3f };
            else { s.Sort(); v.Sort(); r = new float[] { Math.Max(0.05f, s[s.Count / 2]), Math.Max(0.05f, v[v.Count / 2]) }; }
            _refs[key] = r;
            return r;
        }

        private static LookSwatch FindSwatch(LookPart part, string id)
        {
            foreach (LookSwatch sw in part.Swatches) if (sw.Id == id) return sw;
            return null;
        }

        /// <summary>The picture to draw for this character and frame: recoloured for its outfit (cached), or the original.</summary>
        public static Bitmap ImageFor(RainCharacter c, CharacterFrame f)
        {
            if (f == null) return null;
            CharacterLook look = c != null ? c.Look : null;
            if (look == null || look.Colors.Count == 0) return f.Image;
            return Recolored(c.Kind, c.Sprites, f, look);
        }

        public static Bitmap Recolored(string kind, CharacterSpriteSet set, CharacterFrame f, CharacterLook look)
        {
            if (look == null || look.Colors.Count == 0 || f == null) return f != null ? f.Image : null;
            string key = look.ColorKey;
            lock (_lock)
            {
                if (f.LookCache == null) f.LookCache = new Dictionary<string, Bitmap>();
                Bitmap cached;
                if (f.LookCache.TryGetValue(key, out cached)) return cached;

                FrameInfo fi = Analyze(f, kind != "boy");
                LookPart[] parts = PartsFor(kind, set != null ? set.Outfit : "");
                // Per class: target hue / saturation / brightness and the reference it replaces
                float[] th = new float[8], ts = new float[8], tv = new float[8], rs = new float[8], rv = new float[8];
                bool[] on = new bool[8];
                foreach (LookPart p in parts)
                {
                    LookSwatch sw = FindSwatch(p, look.GetColor(p.Id));
                    if (sw == null || sw.Id == "") continue;
                    float h, s, v;
                    ToHsv(sw.Color.R, sw.Color.G, sw.Color.B, out h, out s, out v);
                    float[] r = Reference(kind, set, p.Class);
                    on[p.Class] = true; th[p.Class] = h; ts[p.Class] = s; tv[p.Class] = v; rs[p.Class] = r[0]; rv[p.Class] = r[1];
                }

                int[] outPx = (int[])fi.Px.Clone();
                for (int i = 0; i < outPx.Length; i++)
                {
                    byte k = fi.Cls[i];
                    if (k == 0 || !on[k]) continue;
                    int p = fi.Px[i];
                    int a = (p >> 24) & 255;
                    float h, s, v;
                    ToHsv((p >> 16) & 255, (p >> 8) & 255, p & 255, out h, out s, out v);
                    // Keep the shading: the typical shade becomes the new colour, darker lines stay dark
                    float nv;
                    if (v < rv[k]) { float t = v / rv[k]; nv = v + (tv[k] - rv[k]) * t * t; }
                    else nv = tv[k] + (v - rv[k]) * (1f - tv[k]) / Math.Max(0.05f, 1f - rv[k]);
                    float ns = Math.Min(1f, ts[k] * (s / rs[k]));
                    outPx[i] = FromHsv(th[k], ns, nv, a);
                }

                Bitmap straight = new Bitmap(fi.W, fi.H, PixelFormat.Format32bppArgb);
                BitmapData d = straight.LockBits(new Rectangle(0, 0, fi.W, fi.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(outPx, 0, d.Scan0, outPx.Length);
                straight.UnlockBits(d);
                Bitmap result = new Bitmap(fi.W, fi.H, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImageUnscaled(straight, 0, 0);
                }
                straight.Dispose();

                // Keep only a few outfits per picture
                if (f.LookCache.Count >= 12)
                {
                    foreach (KeyValuePair<string, Bitmap> kv in f.LookCache) if (kv.Value != null) kv.Value.Dispose();
                    f.LookCache.Clear();
                }
                f.LookCache[key] = result;
                return result;
            }
        }

        /// <summary>Hair colour of an outfit (cat ears are drawn in it).</summary>
        public static Color HairColor(CharacterLook look)
        {
            LookSwatch sw = FindSwatch(GirlParts[0], look != null ? look.GetColor("hair") : "");
            return sw != null ? sw.Color : HairSwatches[0].Color;
        }

        // ------------------------------------------------------------------
        // Hats
        // ------------------------------------------------------------------

        /// <summary>Draws the character's hat. (imgX, imgY) is where the frame picture's top-left is drawn.</summary>
        public static void DrawHat(Graphics g, RainCharacter c, CharacterFrame f, float imgX, float imgY, float alpha)
        {
            if (c == null || c.Look == null || string.IsNullOrEmpty(c.Look.Hat) || f == null) return;
            float hx, ht, hw;
            if (!HeadOf(f, c.Kind, out hx, out ht, out hw)) return;
            bool umbrellaBehind = (c.Sprites != null && (f == c.Sprites.UpRight || f == c.Sprites.UpLeft || f == c.Sprites.BackRight || f == c.Sprites.BackLeft))
                || (f.HasCanopy && (ht - (f.OffsetY + f.CanopyRim)) < -16f);

            GraphicsState st = g.Save();
            try
            {
                // Under an open overhead umbrella nothing pokes out above the canopy peak
                if (f.HasCanopy && !umbrellaBehind)
                    g.IntersectClip(new RectangleF(imgX - 200f, imgY + f.OffsetY + f.CanopyTop + 3f, f.Image.Width + 400f, 600f));
                DrawHatShape(g, c.Look.Hat, imgX + hx, imgY + ht, hw, c.Facing, f.Front, HairColor(c.Look), alpha);
            }
            finally { g.Restore(st); }

            if (!f.HasCanopy || umbrellaBehind) return;

            // Redraw only the overhead dome roof over tall hats so wide brims beside the ears aren't sliced by the back underside
            Bitmap canopy = UmbrellaLayer(c.Kind, c.Sprites, f, c.Look);
            if (canopy == null) return;
            GraphicsState st2 = g.Save();
            try
            {
                g.IntersectClip(new RectangleF(imgX - 20f, imgY - 20f, canopy.Width + 40f, ht + 21.5f));
                if (alpha >= 0.99f) g.DrawImage(canopy, imgX, imgY, canopy.Width, canopy.Height);
                else
                {
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix33 = alpha;
                        ia.SetColorMatrix(cm);
                        g.DrawImage(canopy, new Rectangle((int)Math.Round(imgX), (int)Math.Round(imgY), canopy.Width, canopy.Height), 0, 0, canopy.Width, canopy.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            finally { g.Restore(st2); }
        }

        /// <summary>Only the umbrella canopy (incl. dark rib lines and borders) of the (recoloured) picture, or null when absent.</summary>
        private static Bitmap UmbrellaLayer(string kind, CharacterSpriteSet set, CharacterFrame f, CharacterLook look)
        {
            Bitmap src = Recolored(kind, set, f, look);
            string key = "U|" + (look != null ? look.ColorKey : "");
            lock (_lock)
            {
                if (f.LookCache == null) f.LookCache = new Dictionary<string, Bitmap>();
                Bitmap cached;
                if (f.LookCache.TryGetValue(key, out cached)) return cached;
                FrameInfo fi = Analyze(f, kind != "boy");
                int n = 0;
                int canopyMaxY = -1;
                for (int i = 0; i < fi.Cls.Length; i++)
                {
                    if (fi.Cls[i] == ClsUmbrella)
                    {
                        n++;
                        int y = i / fi.W;
                        if (y < fi.H * 0.5f && y > canopyMaxY) canopyMaxY = y;
                    }
                }
                Bitmap layer = null;
                if (n >= 20 && canopyMaxY >= 0)
                {
                    int w = fi.W, h = fi.H;
                    bool[] mask = new bool[fi.Cls.Length];
                    for (int y = 0; y <= Math.Min(h - 1, canopyMaxY + 2); y++)
                    {
                        int row = y * w;
                        for (int x = 0; x < w; x++)
                        {
                            int i = row + x;
                            if (fi.Cls[i] == ClsUmbrella) { mask[i] = true; continue; }
                            if (fi.Cls[i] == ClsHair) continue;
                            int p = fi.Px[i];
                            if (((p >> 24) & 255) < 40) continue;
                            int R = (p >> 16) & 255, G = (p >> 8) & 255, B = p & 255;
                            if (R > 190 && G > 140 && R - B >= 18) continue;
                            bool near = false;
                            for (int dy = -2; dy <= 2 && !near; dy++)
                            {
                                int ny = y + dy;
                                if (ny < 0 || ny >= h) continue;
                                int nrow = ny * w;
                                for (int dx = -2; dx <= 2; dx++)
                                {
                                    int nx = x + dx;
                                    if (nx >= 0 && nx < w && fi.Cls[nrow + nx] == ClsUmbrella) { near = true; break; }
                                }
                            }
                            if (near) mask[i] = true;
                        }
                    }

                    int[] px = new int[fi.W * fi.H];
                    using (Bitmap straight = new Bitmap(fi.W, fi.H, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(straight)) { g.Clear(Color.Transparent); g.DrawImageUnscaled(src, 0, 0); }
                        BitmapData d = straight.LockBits(new Rectangle(0, 0, fi.W, fi.H), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                        Marshal.Copy(d.Scan0, px, 0, px.Length);
                        for (int i = 0; i < px.Length; i++) if (!mask[i]) px[i] = 0;
                        Marshal.Copy(px, 0, d.Scan0, px.Length);
                        straight.UnlockBits(d);
                        layer = new Bitmap(fi.W, fi.H, PixelFormat.Format32bppPArgb);
                        using (Graphics g = Graphics.FromImage(layer)) { g.Clear(Color.Transparent); g.DrawImageUnscaled(straight, 0, 0); }
                    }
                }
                f.LookCache[key] = layer;
                return layer;
            }
        }

        private static Color A(Color c, float alpha) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(c.A * alpha))), c.R, c.G, c.B); }

        /// <summary>
        /// A hat on a head whose hair starts at (cx, top) and is w wide. dir = facing (+1 right).
        /// front = the character faces the viewer.
        /// </summary>
        public static void DrawHatShape(Graphics g, string hat, float cx, float top, float w, int dir, bool front, Color hair, float alpha)
        {
            SmoothingMode oldSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (!front) cx -= dir * w * 0.06f;
            Color line = A(Color.FromArgb(72, 48, 44), alpha);
            using (Pen outline = new Pen(line, Math.Max(0.9f, w * 0.045f)))
            {
                outline.LineJoin = LineJoin.Round;
                switch (hat)
                {
                    case "straw":
                    {
                        Color straw = A(Color.FromArgb(236, 206, 132), alpha), strawDark = A(Color.FromArgb(206, 168, 96), alpha);
                        float by = top + w * 0.16f;
                        RectangleF brim = new RectangleF(cx - w * 0.84f, by - w * 0.14f, w * 1.68f, w * 0.28f);
                        RectangleF dome = new RectangleF(cx - w * 0.48f, top - w * 0.26f, w * 0.96f, w * 0.78f);
                        using (SolidBrush b = new SolidBrush(strawDark)) g.FillEllipse(b, brim);
                        g.DrawEllipse(outline, brim);
                        using (GraphicsPath p = new GraphicsPath())
                        {
                            p.AddArc(dome, 180f, 180f);
                            p.CloseFigure();
                            using (SolidBrush b = new SolidBrush(straw)) g.FillPath(b, p);
                            g.DrawPath(outline, p);
                        }
                        using (SolidBrush band = new SolidBrush(A(Color.FromArgb(206, 60, 64), alpha)))
                        {
                            g.FillRectangle(band, cx - w * 0.46f, by - w * 0.14f, w * 0.92f, w * 0.12f);
                        }
                        break;
                    }
                    case "beanie":
                    {
                        Color knit = A(Color.FromArgb(232, 108, 92), alpha), cuff = A(Color.FromArgb(206, 82, 72), alpha);
                        RectangleF dome = new RectangleF(cx - w * 0.52f, top - w * 0.30f, w * 1.04f, w * 0.84f);
                        using (GraphicsPath p = new GraphicsPath())
                        {
                            p.AddArc(dome, 180f, 180f);
                            p.CloseFigure();
                            using (SolidBrush b = new SolidBrush(knit)) g.FillPath(b, p);
                            g.DrawPath(outline, p);
                        }
                        RectangleF band = new RectangleF(cx - w * 0.54f, top + w * 0.04f, w * 1.08f, w * 0.18f);
                        using (GraphicsPath bp = VectorIcons.CreateRoundedRect(band, w * 0.07f))
                        {
                            using (SolidBrush b = new SolidBrush(cuff)) g.FillPath(b, bp);
                            g.DrawPath(outline, bp);
                        }
                        using (Pen rib = new Pen(A(Color.FromArgb(150, 160, 56, 50), alpha), 0.8f))
                        {
                            for (float rx = band.Left + w * 0.12f; rx < band.Right - 1f; rx += w * 0.14f) g.DrawLine(rib, rx, band.Top + 1.5f, rx, band.Bottom - 1.5f);
                        }
                        float pr = w * 0.14f;
                        RectangleF pom = new RectangleF(cx - pr, top - w * 0.30f - pr * 1.25f, pr * 2f, pr * 2f);
                        using (SolidBrush b = new SolidBrush(A(Color.FromArgb(250, 244, 236), alpha))) g.FillEllipse(b, pom);
                        g.DrawEllipse(outline, pom);
                        break;
                    }
                    case "cap":
                    {
                        Color capC = A(Color.FromArgb(52, 98, 196), alpha), brimC = A(Color.FromArgb(40, 76, 160), alpha);
                        RectangleF dome = new RectangleF(cx - w * 0.50f, top - w * 0.20f, w * 1.00f, w * 0.74f);
                        RectangleF brim = front
                            ? new RectangleF(cx - w * 0.46f, top + w * 0.08f, w * 0.92f, w * 0.20f)
                            : (dir > 0 ? new RectangleF(cx + w * 0.16f, top + w * 0.09f, w * 0.70f, w * 0.16f)
                                       : new RectangleF(cx - w * 0.86f, top + w * 0.09f, w * 0.70f, w * 0.16f));
                        if (!front)
                        {
                            using (SolidBrush b = new SolidBrush(brimC)) g.FillEllipse(b, brim);
                            g.DrawEllipse(outline, brim);
                        }
                        using (GraphicsPath p = new GraphicsPath())
                        {
                            p.AddArc(dome, 180f, 180f);
                            p.CloseFigure();
                            using (SolidBrush b = new SolidBrush(capC)) g.FillPath(b, p);
                            g.DrawPath(outline, p);
                        }
                        if (front)
                        {
                            using (SolidBrush b = new SolidBrush(brimC)) g.FillEllipse(b, brim);
                            g.DrawEllipse(outline, brim);
                        }
                        float br = w * 0.065f;
                        using (SolidBrush b = new SolidBrush(A(Color.White, alpha))) g.FillEllipse(b, cx - br, top - w * 0.20f - br, br * 2f, br * 2f);
                        break;
                    }
                    case "party":
                    {
                        float tilt = front ? 0f : -dir * w * 0.12f;
                        PointF apex = new PointF(cx + tilt, top - w * 0.76f);
                        PointF l = new PointF(cx - w * 0.31f, top + w * 0.08f), r = new PointF(cx + w * 0.31f, top + w * 0.08f);
                        using (GraphicsPath p = new GraphicsPath())
                        {
                            p.AddPolygon(new PointF[] { apex, r, l });
                            using (LinearGradientBrush b = new LinearGradientBrush(new PointF(cx, apex.Y), new PointF(cx, l.Y),
                                A(Color.FromArgb(250, 128, 176), alpha), A(Color.FromArgb(220, 84, 150), alpha)))
                            {
                                g.FillPath(b, p);
                            }
                            Region old = g.Clip.Clone();
                            g.SetClip(p, CombineMode.Intersect);
                            using (Pen stripe = new Pen(A(Color.FromArgb(255, 226, 90), alpha), w * 0.1f))
                            {
                                for (float k = 0.28f; k < 1f; k += 0.3f)
                                {
                                    float yy = apex.Y + (l.Y - apex.Y) * k;
                                    g.DrawLine(stripe, cx - w, yy + w * 0.12f, cx + w, yy - w * 0.12f);
                                }
                            }
                            g.Clip = old;
                            g.DrawPath(outline, p);
                        }
                        float pr = w * 0.12f;
                        RectangleF pom = new RectangleF(apex.X - pr, apex.Y - pr * 1.4f, pr * 2f, pr * 2f);
                        using (SolidBrush b = new SolidBrush(A(Color.FromArgb(255, 226, 90), alpha))) g.FillEllipse(b, pom);
                        g.DrawEllipse(outline, pom);
                        break;
                    }
                    case "flowers":
                    {
                        Color[] petals = { Color.FromArgb(250, 150, 190), Color.FromArgb(255, 255, 255), Color.FromArgb(255, 214, 80), Color.FromArgb(250, 150, 190), Color.FromArgb(190, 150, 240) };
                        float sx = front ? 1f : 0.78f;
                        using (Pen vine = new Pen(A(Color.FromArgb(84, 160, 84), alpha), w * 0.08f))
                        {
                            g.DrawArc(vine, cx - w * 0.48f * sx, top - w * 0.02f, w * 0.96f * sx, w * 0.44f, 180f, 180f);
                        }
                        for (int i = 0; i < 5; i++)
                        {
                            double ang = Math.PI * (0.12 + 0.19 * i);
                            float fx = cx - (float)Math.Cos(ang) * w * 0.48f * sx;
                            float fy = top + w * 0.20f - (float)Math.Sin(ang) * w * 0.24f;
                            float pr = w * 0.115f;
                            using (SolidBrush pb = new SolidBrush(A(petals[i], alpha)))
                            {
                                for (int k = 0; k < 5; k++)
                                {
                                    double a = k * Math.PI * 2 / 5;
                                    g.FillEllipse(pb, fx + (float)Math.Cos(a) * pr * 0.75f - pr * 0.6f, fy + (float)Math.Sin(a) * pr * 0.75f - pr * 0.6f, pr * 1.2f, pr * 1.2f);
                                }
                            }
                            using (SolidBrush cb = new SolidBrush(A(Color.FromArgb(255, 196, 60), alpha))) g.FillEllipse(cb, fx - pr * 0.4f, fy - pr * 0.4f, pr * 0.8f, pr * 0.8f);
                        }
                        break;
                    }
                    case "catears":
                    {
                        Color fur = A(hair, alpha), inner = A(Color.FromArgb(246, 166, 186), alpha);
                        float[] xs = front ? new float[] { cx - w * 0.3f, cx + w * 0.3f } : new float[] { cx - dir * w * 0.02f, cx - dir * w * 0.34f };
                        float bw = w * 0.32f, eh = w * 0.38f, by = top + w * 0.14f;
                        for (int i = 0; i < 2; i++)
                        {
                            float ex = xs[i];
                            float lean = front ? (i == 0 ? -1f : 1f) * w * 0.06f : -dir * w * 0.05f;
                            PointF[] tri = { new PointF(ex - bw * 0.5f, by), new PointF(ex + lean, by - eh), new PointF(ex + bw * 0.5f, by) };
                            using (SolidBrush b = new SolidBrush(fur)) g.FillPolygon(b, tri);
                            g.DrawPolygon(outline, tri);
                            PointF[] tin = { new PointF(ex - bw * 0.25f, by - eh * 0.12f), new PointF(ex + lean * 0.8f, by - eh * 0.72f), new PointF(ex + bw * 0.25f, by - eh * 0.12f) };
                            using (SolidBrush b = new SolidBrush(inner)) g.FillPolygon(b, tin);
                        }
                        break;
                    }
                }
            }
            g.SmoothingMode = oldSm;
        }

        /// <summary>Head anchor (frame-local px) for placing small perched props like an autumn leaf.</summary>
        public static bool TryGetHeadAnchor(RainCharacter c, CharacterFrame f, out float hx, out float hy)
        {
            hx = 0f;
            hy = 0f;
            if (c == null || f == null) return false;
            FrameInfo fi = Analyze(f, c.Kind != "boy");
            if (fi == null || !fi.HasHead) return false;
            hx = fi.HeadX;
            hy = fi.HeadTop;
            return true;
        }
    }
}
