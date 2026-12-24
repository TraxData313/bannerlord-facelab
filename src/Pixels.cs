using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FaceLabClone
{
    /// <summary>A picture with 3 colours of 8 bits.</summary>
    internal class Picture { public readonly int W, H; public readonly byte[] P; public Picture(int w, int h, byte[] p = null) { W = w; H = h; P = p ?? new byte[3 * w * h]; } }

    /// <summary>A picture in floats, with any number of layers. The filters give what OpenCV and Pillow give, because the Python part uses those.</summary>
    internal class Plane
    {
        public readonly int W, H, N; public readonly float[] P; public Plane(int w, int h, int n) { W = w; H = h; N = n; P = new float[w * h * n]; }
        public static Plane Of(Picture p, Func<byte, float> f) { var r = new Plane(p.W, p.H, 3); var t = new float[256]; for (var i = 0; i < 256; i++) t[i] = f((byte)i); Parallel.For(0, p.H, y => { for (int i = 3 * p.W * y, e = i + 3 * p.W; i < e; i++) r.P[i] = t[p.P[i]]; }); return r; }
        public static Plane Make(int w, int h, int n, Func<int, float> f) { var r = new Plane(w, h, n); Parallel.For(0, h, y => { for (int i = y * w * n, e = i + w * n; i < e; i++) r.P[i] = f(i); }); return r; }
        public Plane Map(Func<float, float> f) => Make(W, H, N, i => f(P[i]));
        /// <summary>Weights along 1 side, then along the other. at[i] = the first source line of line i.</summary>
        private Plane Filter(int w, int h, Func<int, KeyValuePair<int[], float[]>> xs, Func<int, KeyValuePair<int[], float[]>> ys, bool whole = false)
        {
            var a = new Plane(w, H, N); var kx = Enumerable.Range(0, w).Select(xs).ToArray(); Parallel.For(0, H, y => { for (var x = 0; x < w; x++) { var k = kx[x]; for (var c = 0; c < N; c++) { var s = 0f; for (var i = 0; i < k.Key.Length; i++) s += k.Value[i] * P[(y * W + k.Key[i]) * N + c]; a.P[(y * w + x) * N + c] = whole ? Byte(s) : s; } } });
            var b = new Plane(w, h, N); var ky = Enumerable.Range(0, h).Select(ys).ToArray(); Parallel.For(0, h, y => { var k = ky[y]; var l = w * N; for (var i = 0; i < k.Key.Length; i++) { var o = k.Key[i] * l; var v = k.Value[i]; for (var x = 0; x < l; x++) b.P[y * l + x] += v * a.P[o + x]; } if (whole) for (var x = 0; x < l; x++) b.P[y * l + x] = Byte(b.P[y * l + x]); }); return b;
        }
        private static float Byte(float v) => (float)Math.Floor(Math.Max(0, Math.Min(255, v)) + .5f);
        private static KeyValuePair<int[], float[]> K(int[] i, float[] w) => new KeyValuePair<int[], float[]>(i, w);
        public Plane Blur(double sigma)
        {
            var r = ((int)Math.Round(sigma * 8 + 1) | 1) / 2; var g = Enumerable.Range(-r, 2 * r + 1).Select(i => Math.Exp(-i * i / (2 * sigma * sigma))).ToArray(); var s = g.Sum(); var f = g.Select(x => (float)(x / s)).ToArray();
            int Edge(int i, int n) { while (i < 0 || i >= n) i = i < 0 ? -i : 2 * n - 2 - i; return i; } KeyValuePair<int[], float[]> At(int x, int n) => K(Enumerable.Range(x - r, 2 * r + 1).Select(i => Edge(i, n)).ToArray(), f); return Filter(W, H, x => At(x, W), y => At(y, H));
        }
        /// <summary>k times bigger or smaller: cubic or straight lines between the pixels, or the average of k x k.</summary>
        public Plane Bigger(int k, bool cubic)
        {
            KeyValuePair<int[], float[]> At(int x, int n) { var p = (x + .5) / k - .5; var i = (int)Math.Floor(p); var t = p - i; int C(int j) => Math.Max(0, Math.Min(n - 1, j)); if (!cubic) return K(new[] { C(i), C(i + 1) }, new[] { (float)(1 - t), (float)t }); const double A = -.75; double w0 = ((A * (t + 1) - 5 * A) * (t + 1) + 8 * A) * (t + 1) - 4 * A, w1 = ((A + 2) * t - (A + 3)) * t * t + 1, u = 1 - t, w2 = ((A + 2) * u - (A + 3)) * u * u + 1; return K(new[] { C(i - 1), C(i), C(i + 1), C(i + 2) }, new[] { (float)w0, (float)w1, (float)w2, (float)(1 - w0 - w1 - w2) }); }
            return Filter(W * k, H * k, x => At(x, W), y => At(y, H));
        }
        public Plane Smaller(int k) { KeyValuePair<int[], float[]> At(int x) => K(Enumerable.Range(x * k, k).ToArray(), Enumerable.Repeat(1f / k, k).ToArray()); return Filter(W / k, H / k, At, At); }
        /// <summary>Pillow's Lanczos on whole numbers.</summary>
        public Plane Lanczos(int w, int h)
        {
            double Sinc(double x) => x == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x); double L(double x) => Math.Abs(x) < 3 ? Sinc(x) * Sinc(x / 3) : 0;
            KeyValuePair<int[], float[]> At(int x, int n, int m) { var s = (double)n / m; var f = Math.Max(1, s); var c = (x + .5) * s; int a = Math.Max(0, (int)(c - 3 * f + .5)), b = Math.Min(n, (int)(c + 3 * f + .5)); var q = Enumerable.Range(a, b - a).ToArray(); var v = q.Select(i => L((i + .5 - c) / f)).ToArray(); var t = v.Sum(); return K(q, v.Select(i => (float)(i / t)).ToArray()); }
            return Filter(w, h, x => At(x, W, w), y => At(y, H, h), true);
        }
        public static float Quantile(IEnumerable<float> v, double q) { var a = v.ToArray(); Array.Sort(a); var p = q * (a.Length - 1); var i = (int)p; return i + 1 < a.Length ? (float)(a[i] + (p - i) * (a[i + 1] - a[i])) : a[i]; }
    }

    /// <summary>The fields of a picture's record that matter here.</summary>
    internal class TextureInfo
    {
        public int W, H, Mips; public string Format;
        public static TextureInfo Read(byte[] rec) { var r = new Bytes(rec, 32); r.Text(); r.At += 13; for (var n = r.Count(); n > 0; n--) r.Text(); r.At += 5; var t = new TextureInfo { W = r.I32(), H = r.I32() }; r.I32(); t.Mips = r.U8(); r.At += 2; t.Format = r.Text(); return t; }
        /// <summary>A picture as a resource of ours, with all its smaller copies.</summary>
        public static Item Make(string name, int w, int h, int mips, string format, byte[] pixels)
        {
            var m = new MemoryStream(); var o = new BinaryWriter(m); o.Write(0L); o.Write(3); o.Write(new byte[20]); o.Text("$BASE/Modules/MyModule/AssetSources/mymod/" + name + ".png"); o.Write(Hash64.Of(pixels)); o.Write(new byte[5]); o.Write(0); o.Write(new byte[] { 2, 0, 0, 0, 2 }); o.Write(w); o.Write(h); o.Write(1); o.Write((byte)mips); o.Write((short)1); o.Text(format); o.Write(0); o.Write(0); o.Text("none"); o.Write(new byte[5]); o.Write(Hash64.Of(pixels, 0x41c64e6d)); foreach (var v in new[] { 0f, 0, 0, 1, 0, 0, 0, 1 }) o.Write(v);
            var rec = m.ToArray(); BitConverter.GetBytes(rec.Length - 8).CopyTo(rec, 0); var g = Tpac.Id(name + "/tex"); return new Item { Type = Tpac.Texture, Guid = g, Name = name, Record = rec, Entries = { Entry.Of(pixels, g, Tpac.Pixels, 0, 1) } };
        }
        public static Item Make(string name, Picture p, string format) { var m = new MemoryStream(); var n = 0; for (var k = 1; ; k *= 2, n++) { if (k > Math.Max(p.W, p.H)) break; var b = Dxt.Encode(Dxt.Half(p, k), format); m.Write(b, 0, b.Length); } return Make(name, p.W, p.H, n, format, m.ToArray()); }
        /// <summary>The same, but the biggest copy is there already.</summary>
        public static Item Make(string name, byte[] top, int w, int h) { var p = Dxt.Decode(top, w, h, "DXT1"); var m = new MemoryStream(); m.Write(top, 0, top.Length); var n = 1; for (var k = 2; k <= Math.Max(w, h); k *= 2, n++) { var b = Dxt.Encode(Dxt.Half(p, k), "DXT1"); m.Write(b, 0, b.Length); } return Make(name, w, h, n, "DXT1", m.ToArray()); }
    }

    /// <summary>The block formats of graphics cards: DXT1 (colour), the colour of DXT5, and BC5 (2 channels).</summary>
    internal static class Dxt
    {
        private static int Block(string f) => f == "DXT1" ? 8 : f == "DXT5" || f == "BC5" ? 16 : throw new InvalidDataException("Unknown picture format " + f + ".");
        public static long Size(int w, int h, int mips, string f) { long n = 0; for (var k = 0; k < mips; k++) n += (long)((Math.Max(1, w >> k) + 3) / 4) * ((Math.Max(1, h >> k) + 3) / 4) * Block(f); return n; }
        private static void Rgb(int c, float[] o, int at) { o[at] = (c >> 11 & 31) * 255 / 31; o[at + 1] = (c >> 5 & 63) * 255 / 63; o[at + 2] = (c & 31) * 255 / 31; }
        private static void Palette(int c0, int c1, bool four, float[] p) { Rgb(c0, p, 0); Rgb(c1, p, 3); for (var i = 0; i < 3; i++) { int a = (int)p[i], b = (int)p[3 + i]; p[6 + i] = four ? (2 * a + b) / 3 : (a + b) / 2; p[9 + i] = four ? (a + 2 * b) / 3 : 0; } }
        private static void Steps(int a, int b, int[] p) { p[0] = a; p[1] = b; if (a > b) for (var k = 1; k < 7; k++) p[1 + k] = ((7 - k) * a + k * b) / 7; else { for (var k = 1; k < 5; k++) p[1 + k] = ((5 - k) * a + k * b) / 5; p[6] = 0; p[7] = 255; } }
        public static Picture Decode(byte[] d, int w, int h, string f)
        {
            var r = new Picture(w, h); int bw = (w + 3) / 4, bh = (h + 3) / 4, s = Block(f); if (d.Length < (long)bw * bh * s) throw new InvalidDataException("The picture is damaged.");
            Parallel.For(0, bh, by =>
            {
                var p = new float[12]; var q = new int[8];
                for (var bx = 0; bx < bw; bx++)
                {
                    var o = (by * bw + bx) * s;
                    if (f == "BC5") for (var c = 0; c < 2; c++) { var a = o + 8 * c; Steps(d[a], d[a + 1], q); ulong bits = 0; for (var k = 0; k < 6; k++) bits |= (ulong)d[a + 2 + k] << (8 * k); for (var t = 0; t < 16; t++) Set(r, bx * 4 + t % 4, by * 4 + t / 4, c, (byte)q[(int)(bits >> (3 * t) & 7)]); }
                    else { if (s == 16) o += 8; int c0 = d[o] | d[o + 1] << 8, c1 = d[o + 2] | d[o + 3] << 8; Palette(c0, c1, c0 > c1, p); var bits = BitConverter.ToUInt32(d, o + 4); for (var t = 0; t < 16; t++) { var i = (int)(bits >> (2 * t) & 3) * 3; for (var c = 0; c < 3; c++) Set(r, bx * 4 + t % 4, by * 4 + t / 4, c, (byte)p[i + c]); } }
                }
            }); if (f == "BC5") for (var i = 2; i < r.P.Length; i += 3) r.P[i] = 255; return r;
        }
        private static void Set(Picture r, int x, int y, int c, byte v) { if (x < r.W && y < r.H) r.P[(y * r.W + x) * 3 + c] = v; }
        /// <summary>k times smaller: the average of k x k pixels.</summary>
        public static Picture Half(Picture p, int k) { if (k == 1) return p; int w = Math.Max(1, p.W / k), h = Math.Max(1, p.H / k), kx = p.W / w, ky = p.H / h, n = kx * ky; var r = new Picture(w, h); Parallel.For(0, h, y => { for (var x = 0; x < w; x++) for (var c = 0; c < 3; c++) { long s = 0; for (var j = 0; j < ky; j++) for (var i = 0; i < kx; i++) s += p.P[((y * ky + j) * p.W + x * kx + i) * 3 + c]; r.P[(y * w + x) * 3 + c] = (byte)((2 * s + n) / (2 * n)); } }); return r; }
        public static byte[] Encode(Picture p, string f)
        {
            int bw = (p.W + 3) / 4, bh = (p.H + 3) / 4, s = Block(f); var o = new byte[bw * bh * s];
            Parallel.For(0, bh, by => { var x = new float[48]; var e = new Fit(); for (var bx = 0; bx < bw; bx++) { for (var t = 0; t < 16; t++) { var i = (Math.Min(p.H - 1, by * 4 + t / 4) * p.W + Math.Min(p.W - 1, bx * 4 + t % 4)) * 3; for (var c = 0; c < 3; c++) x[t * 3 + c] = p.P[i + c]; } var a = (by * bw + bx) * s; if (f == "DXT1") e.Colour(x, o, a); else { One(x, 0, o, a); One(x, 1, o, a + 8); } } }); return o;
        }
        private static void One(float[] x, int c, byte[] o, int at)
        {
            int a = 0, b = 255; for (var t = 0; t < 16; t++) { a = Math.Max(a, (int)x[3 * t + c]); b = Math.Min(b, (int)x[3 * t + c]); } o[at] = (byte)a; o[at + 1] = (byte)b; if (a == b) return; var p = new int[8]; Steps(a, b, p); ulong bits = 0;
            for (var t = 0; t < 16; t++) { var m = 0; for (var k = 1; k < 8; k++) if (Math.Abs(p[k] - x[3 * t + c]) < Math.Abs(p[m] - x[3 * t + c])) m = k; bits |= (ulong)m << (3 * t); } for (var k = 0; k < 6; k++) o[at + 2 + k] = (byte)(bits >> (8 * k));
        }
        /// <summary>2 end colours for a block of 16 pixels: along its longest direction, then twice better by least squares.</summary>
        private class Fit
        {
            private readonly float[] _p = new float[12]; private readonly int[] _i = new int[16], _best = new int[16]; private int _c0, _c1; private static readonly double[] W = { 0, 1, 1 / 3.0, 2 / 3.0 };
            private static int To565(double r, double g, double b) { int F(double v, int n) => (int)Math.Round(Math.Max(0, Math.Min(255, v)) * n / 255); return F(r, 31) << 11 | F(g, 63) << 5 | F(b, 31); }
            private float Try(float[] x, int a, int b) { _c0 = Math.Max(a, b); _c1 = Math.Min(a, b); Palette(_c0, _c1, true, _p); var e = 0f; for (var t = 0; t < 16; t++) { var m = float.MaxValue; var n = _c0 == _c1 ? 1 : 4; for (var k = 0; k < n; k++) { float r = x[3 * t] - _p[3 * k], g = x[3 * t + 1] - _p[3 * k + 1], u = x[3 * t + 2] - _p[3 * k + 2], d = r * r + g * g + u * u; if (d < m) { m = d; _i[t] = k; } } e += m; } return e; }
            public void Colour(float[] x, byte[] o, int at)
            {
                double mr = 0, mg = 0, mb = 0; for (var t = 0; t < 16; t++) { mr += x[3 * t]; mg += x[3 * t + 1]; mb += x[3 * t + 2]; } mr /= 16; mg /= 16; mb /= 16; double rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0, far = -1, vr = 0, vg = 0, vb = 0;
                for (var t = 0; t < 16; t++) { double r = x[3 * t] - mr, g = x[3 * t + 1] - mg, b = x[3 * t + 2] - mb, d = r * r + g * g + b * b; rr += r * r; rg += r * g; rb += r * b; gg += g * g; gb += g * b; bb += b * b; if (d > far) { far = d; vr = r + 1e-3; vg = g + 1e-3; vb = b + 1e-3; } }
                for (var k = 0; k < 8; k++) { double r = rr * vr + rg * vg + rb * vb, g = rg * vr + gg * vg + gb * vb, b = rb * vr + gb * vg + bb * vb, l = Math.Max(1e-12, Math.Sqrt(r * r + g * g + b * b)); vr = r / l; vg = g / l; vb = b / l; }
                double hi = double.MinValue, lo = double.MaxValue; for (var t = 0; t < 16; t++) { var d = (x[3 * t] - mr) * vr + (x[3 * t + 1] - mg) * vg + (x[3 * t + 2] - mb) * vb; hi = Math.Max(hi, d); lo = Math.Min(lo, d); }
                var err = Try(x, To565(mr + vr * hi, mg + vg * hi, mb + vb * hi), To565(mr + vr * lo, mg + vg * lo, mb + vb * lo)); int c0 = _c0, c1 = _c1; Array.Copy(_i, _best, 16); var X = new double[3]; var Y = new double[3];
                for (var n = 0; n < 2 && err > 0; n++)
                {
                    double A = 0, B = 0, C = 0; for (var c = 0; c < 3; c++) X[c] = Y[c] = 0; for (var t = 0; t < 16; t++) { double w = W[_best[t]], u = 1 - w; A += u * u; B += u * w; C += w * w; for (var c = 0; c < 3; c++) { X[c] += u * x[3 * t + c]; Y[c] += w * x[3 * t + c]; } }
                    var d = A * C - B * B; if (Math.Abs(d) < 1e-6) break; double P(int c) => (C * X[c] - B * Y[c]) / d; double Q(int c) => (A * Y[c] - B * X[c]) / d; var e = Try(x, To565(P(0), P(1), P(2)), To565(Q(0), Q(1), Q(2))); if (e >= err) break; err = e; c0 = _c0; c1 = _c1; Array.Copy(_i, _best, 16);
                }
                uint bits = 0; for (var t = 0; t < 16; t++) bits |= (uint)_best[t] << (2 * t); o[at] = (byte)c0; o[at + 1] = (byte)(c0 >> 8); o[at + 2] = (byte)c1; o[at + 3] = (byte)(c1 >> 8); BitConverter.GetBytes(bits).CopyTo(o, at + 4);
            }
        }
    }

    /// <summary>The skin pictures: what is made again from the player's own game, and how the game's part is cut out of a skin before it is shared.</summary>
    internal static class Skin
    {
        private const int N = 512; private const float Most = 1.1f;
        private static float Log(byte v) => (float)Math.Log(Math.Max(1e-3, Math.Min(1, Math.Pow(v / 255.0, 2.2)))); private static float Clip(float v, float a, float b) => v < a ? a : v > b ? b : v;
        /// <summary>The fine detail of the game's own skin: pores, the ear, the shaved scalp.</summary>
        internal static Plane Detail(GamePack g, string head) { var p = g.Picture(head + "_d"); if (p.W != N || p.H != N) throw new InvalidDataException("The skin of the game's head has another size than expected."); var l = Plane.Of(p, Log); var b = l.Blur(N / 60.0); return Plane.Make(N, N, 3, i => Clip(l.P[i] - b.P[i], -.25f, .25f)); }
        /// <summary>Where, and how strongly, the game's fine detail sits in a finished skin: 1 number from 0 to 15 for every block of 4 x 4 pixels (at 2048). The methods fill every place that no photo shows with it.</summary>
        internal static byte[] Find(byte[] blocks, int size, Plane d)
        {
            var s = Plane.Of(Dxt.Decode(blocks, size, size, "DXT1"), v => v).Smaller(size / N); var l = s.Map(v => Log((byte)(v + .5f))); var lb = l.Blur(N / 60.0); Plane Grey(Func<int, float> f) => Plane.Make(N, N, 1, i => (f(3 * i) + f(3 * i + 1) + f(3 * i + 2)) / 3);
            Plane h = Grey(i => l.P[i] - lb.P[i]), g = Grey(i => d.P[i]); const double R = 3.5; Plane mh = h.Blur(R), mg = g.Blur(R), hg = Plane.Make(N, N, 1, i => h.P[i] * g.P[i]).Blur(R), hh = Plane.Make(N, N, 1, i => h.P[i] * h.P[i]).Blur(R), gg = Plane.Make(N, N, 1, i => g.P[i] * g.P[i]).Blur(R);
            var w = Plane.Make(N, N, 1, i => { double c = hg.P[i] - mh.P[i] * mg.P[i], a = Math.Max(0, hh.P[i] - mh.P[i] * mh.P[i]) + 1e-7, b = Math.Max(0, gg.P[i] - mg.P[i] * mg.P[i]); var alike = c / Math.Sqrt(a * (b + 1e-7)); return Clip((float)(c / (b + 2e-6)), 0, Most) * Clip((float)((alike - .45) / .25), 0, 1); }).Blur(1);
            return w.P.Select(v => (byte)Math.Round(Clip(v, 0, Most) / Most * 15)).ToArray();
        }
        /// <summary>Takes the game's detail out (-1) or puts it in (+1). Blocks without any of it stay exactly as they are.</summary>
        internal static byte[] Apply(byte[] blocks, int size, byte[] map, Plane d, int sign)
        {
            var k = size / N; var p = Dxt.Decode(blocks, size, size, "DXT1"); Plane w = Plane.Make(N, N, 1, i => map[i] / 15f * Most).Bigger(k, true), b = d.Bigger(k, true); var o = new Picture(size, size); Parallel.For(0, size, y => { for (var x = 0; x < size; x++) { var i = y * size + x; var v = Clip(w.P[i], 0, Most) * sign / 2.2; for (var c = 0; c < 3; c++) o.P[3 * i + c] = (byte)Math.Max(0, Math.Min(255, p.P[3 * i + c] * Math.Exp(v * b.P[3 * i + c]) + .5)); } });
            var e = Dxt.Encode(o, "DXT1"); var n = size / 4; Parallel.For(0, n, y => { for (var x = 0; x < n; x++) { int mx = x * N / n, my = y * N / n; var any = false; for (var j = Math.Max(0, my - 2); j <= Math.Min(N - 1, my + 2) && !any; j++) for (var i = Math.Max(0, mx - 2); i <= Math.Min(N - 1, mx + 2); i++) if (map[j * N + i] > 0) { any = true; break; } if (!any) Buffer.BlockCopy(blocks, (y * n + x) * 8, e, (y * n + x) * 8, 8); } }); return e;
        }

        /// <summary>The bumps of the skin: only the pores of the game's own map, without its face. The same recipe as skin.py, with its own grain.</summary>
        internal static Picture Bumps(GamePack g, string head)
        {
            const int S = 1024; var p = g.Picture(head + "_n"); var big = Plane.Of(p, v => v).Lanczos(S, S); var n = Plane.Make(S, S, 2, i => big.P[i / 2 * 3 + i % 2] / 255 * 2 - 1); var b = n.Blur(5); var hi = Plane.Make(S, S, 2, i => n.P[i] - b.P[i]); var amp = Plane.Make(S, S, 1, i => Math.Abs(hi.P[2 * i]) + Math.Abs(hi.P[2 * i + 1])).Blur(8); var lim = Plane.Quantile(amp.P, .6);
            hi = Plane.Make(S, S, 2, i => hi.P[i] * Math.Min(1, lim / Math.Max(amp.P[i / 2], 1e-4f))); var k = (float)Math.Min(1, .022 / Spread(hi.P)); var r = new Random(0); var q = new Plane(S, S, 1); for (var i = 0; i < q.P.Length; i++) q.P[i] = (float)(Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble())); q = q.Blur(1.1); var z = (float)Spread(q.P);
            float Q(int x, int y) => q.P[y * S + x] / z; float Slope(int i, int c) { int x = i % S, y = i / S; if (c == 0) return x == 0 ? Q(1, y) - Q(0, y) : x == S - 1 ? Q(x, y) - Q(x - 1, y) : (Q(x + 1, y) - Q(x - 1, y)) / 2; return y == 0 ? Q(x, 1) - Q(x, 0) : y == S - 1 ? Q(x, y) - Q(x, y - 1) : (Q(x, y + 1) - Q(x, y - 1)) / 2; }
            var o = new Picture(S, S); Parallel.For(0, S * S, i => { for (var c = 0; c < 2; c++) o.P[3 * i + c] = (byte)Math.Round(Clip((Clip(hi.P[2 * i + c] * k, -.08f, .08f) + Slope(i, c) * .018f + 1) * 127.5f, 0, 255)); o.P[3 * i + 2] = 255; }); return o;
        }
        private static double Spread(float[] v) { double m = 0, s = 0; foreach (var x in v) m += x; m /= v.Length; foreach (var x in v) s += (x - m) * (x - m); return Math.Sqrt(s / v.Length); }

        /// <summary>The shine of the game's skin, softer on the nose, the brows and the beard. The same recipe as gentle() in shine.py.</summary>
        internal static Picture Shine(GamePack g, string head, Picture skin)
        {
            const float Soft = .5f; var m = g.Picture(head + "_s"); var n = m.W; if (m.H != n || n % 128 != 0 || skin.W % n != 0) throw new InvalidDataException("The shine of the game's head has another size than expected."); float S(double t) { t = Math.Max(0, Math.Min(1, t)); return (float)(t * t * (3 - 2 * t)); } double Far(int i, double x, double y, double a, double b) { double u = (i % n * 512.0 / n - x) / a, v = (i / n * 512.0 / n - y) / b; return 1 - Math.Sqrt(u * u + v * v); }
            Plane face = Plane.Make(n, n, 1, i => S(Far(i, 265, 280, 215, 165) / .25)), nose = Plane.Make(n, n, 1, i => S(Far(i, 265, 290, 48, 75) / .6)); var grey = Plane.Make(skin.W, skin.H, 1, i => (skin.P[3 * i] * 19595 + skin.P[3 * i + 1] * 38470 + skin.P[3 * i + 2] * 7471 + 0x8000) >> 16).Lanczos(n, n); var low = grey.Smaller(n / 128).Map(v => (float)Math.Floor(v)); var mid = Median(low, 41).Bigger(n / 128, false);
            var hair = Plane.Make(n, n, 1, i => S((mid.P[i] - grey.P[i] - 14) / 40)).Blur(1.5 * n / 512); hair = Plane.Make(n, n, 1, i => hair.P[i] * (1 - S(Far(i, 257, 381, 75, 36) / .35))); var o = new Picture(n, n, (byte[])m.P.Clone());
            for (var c = 0; c < 2; c++) { var a = Plane.Make(n, n, 1, i => m.P[3 * i + c]); var md = Plane.Quantile(a.P.Where((_, i) => face.P[i] > .9f), .5); var b = a.Blur(9.0 * n / 512); var kn = c == 0 ? .5f : .25f; Parallel.For(0, n * n, i => { var v = a.P[i] - Soft * Math.Max(b.P[i] - md, 0) * face.P[i]; o.P[3 * i + c] = (byte)Clip(v * (1 - .7f * Soft * hair.P[i] * face.P[i]) * (1 - kn * Soft * nose.P[i]) + .5f, 0, 255); }); }
            return o;
        }
        private static Plane Median(Plane p, int size)
        {
            var r = size / 2; var o = new Plane(p.W, p.H, 1); Parallel.For(0, p.H, y => { for (var x = 0; x < p.W; x++) { var h = new int[256]; for (var j = -r; j <= r; j++) for (var i = -r; i <= r; i++) h[(int)p.P[Math.Max(0, Math.Min(p.H - 1, y + j)) * p.W + Math.Max(0, Math.Min(p.W - 1, x + i))]]++; int n = 0, k = 0; for (; ; k++) { n += h[k]; if (n > size * size / 2) break; } o.P[y * p.W + x] = k; } }); return o;
        }
    }
}
