using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace FaceLabClone
{
    /// <summary>1 part of a head (face, eyeballs, lashes, the simpler copies for far away) as the game's editor keeps it.</summary>
    internal class EditData
    {
        private const int S = 23;      // numbers per corner: position, normal 4, tangent 4, bitangent 4, second normal 4, uv 2, uv 2, colour, colour
        public float[] P, U, V; public int[] Pi, F, Masks; public float[] Times; public float[][] FrameP, FrameN; public byte[] W; public int Points => P.Length / 4; public int Corners => Pi.Length;
        public static EditData Read(byte[] d)
        {
            var r = new Bytes(d); var e = new EditData { P = r.Floats(4 * r.Count()), U = r.Floats(4 * r.Count()) }; var m = r.Count(); var at = r.At; e.V = r.Floats(S * m); e.Pi = new int[m]; for (var i = 0; i < m; i++) e.Pi[i] = BitConverter.ToInt32(d, at + 4 * S * i); e.F = r.Ints(3 * r.Count()); var n = r.Count(); e.Times = r.Floats(n); e.FrameP = new float[n][]; e.FrameN = new float[n][];
            for (var i = 0; i < n; i++) { e.FrameP[i] = r.Floats(4 * r.Count()); e.FrameN[i] = r.Floats(4 * r.Count()); } e.W = r.Raw(20 * r.Count()); e.Masks = r.Ints(r.Count()); if (r.At != d.Length) throw new InvalidDataException("The head has another layout than expected."); return e;
        }
        public byte[] Write()
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m); void A(Array a, int per) { w.Write(a.Length / per); w.Write(Bytes.Of(a, 4)); } A(P, 4); A(U, 4); A(V, S); A(F, 3); A(Times, 1); for (var i = 0; i < Times.Length; i++) { A(FrameP[i], 4); A(FrameN[i], 4); } w.Write(W.Length / 20); w.Write(W); A(Masks, 1); return m.ToArray();
        }
        public float Uv(int i, int c) => V[S * i + 17 + c];
        public void MoveUv(int[] by) { V = (float[])V.Clone(); for (var i = 0; i < Corners; i++) for (var c = 0; c < 2; c++) V[S * i + 17 + c] = (float)(V[S * i + 17 + c] + by[2 * i + c] * Shape.Step); }

        /// <summary>The smooth normal of every point. Points at the same place share 1.</summary>
        private double[] Normals(double[] p, int[] same, int groups)
        {
            var g = new double[3 * groups]; for (var t = 0; t < F.Length; t += 3)
            {
                int a = 3 * Pi[F[t]], b = 3 * Pi[F[t + 1]], c = 3 * Pi[F[t + 2]]; double ux = p[b] - p[a], uy = p[b + 1] - p[a + 1], uz = p[b + 2] - p[a + 2], vx = p[c] - p[a], vy = p[c + 1] - p[a + 1], vz = p[c + 2] - p[a + 2], x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
                for (var k = 0; k < 3; k++) { var q = 3 * same[Pi[F[t + k]]]; g[q] += x; g[q + 1] += y; g[q + 2] += z; }
            }
            var n = new double[p.Length]; for (var i = 0; i < same.Length; i++) { var q = 3 * same[i]; var l = Math.Max(1e-20, Math.Sqrt(g[q] * g[q] + g[q + 1] * g[q + 1] + g[q + 2] * g[q + 2])); for (var c = 0; c < 3; c++) n[3 * i + c] = g[q + c] / l; } return n;
        }
        private double[] Smooth(double[] p) { var d = new Dictionary<(double, double, double), int>(); var s = new int[p.Length / 3]; double R(double v) => Math.Round(v * 1e5) + 0.0; for (var i = 0; i < s.Length; i++) { var k = (R(p[3 * i]), R(p[3 * i + 1]), R(p[3 * i + 2])); if (!d.TryGetValue(k, out s[i])) d[k] = s[i] = d.Count; } return Normals(p, s, d.Count); }
        /// <summary>Turns v by the shortest turn that takes a to b. keep: v keeps its length, else it becomes 1 long.</summary>
        private static bool Turn(double[] a, double[] b, int i, float[] v, int at, bool keep)
        {
            double ax = a[i], ay = a[i + 1], az = a[i + 2], bx = b[i], by = b[i + 1], bz = b[i + 2], dx = ax - bx, dy = ay - by, dz = az - bz; if (dx * dx + dy * dy + dz * dz <= 1e-14) return false; double x = v[at], y = v[at + 1], z = v[at + 2], l = Math.Sqrt(x * x + y * y + z * z), rx = x, ry = y, rz = z;
            if (ax * ax + ay * ay + az * az >= .25 && bx * bx + by * by + bz * bz >= .25) { double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx, d = ax * bx + ay * by + az * bz, k = (cx * x + cy * y + cz * z) / (1 + Math.Max(d, -.999)); rx = x * d + cy * z - cz * y + cx * k; ry = y * d + cz * x - cx * z + cy * k; rz = z * d + cx * y - cy * x + cz * k; }
            var m = (keep ? l : 1) / Math.Max(1e-20, Math.Sqrt(rx * rx + ry * ry + rz * rz)); v[at] = (float)(rx * m); v[at + 1] = (float)(ry * m); v[at + 2] = (float)(rz * m); return true;
        }
        /// <summary>Moves every point, in all slider frames alike, and turns the normals with the surface. Returns how many points moved.</summary>
        public int Morph(int[] move)
        {
            if (move.Length != 3 * Points) throw new InvalidDataException("The head has another number of points."); var o = move.Select(x => x * Shape.Step).ToArray(); if (move.All(x => x == 0)) return 0;
            double[] At(float[] p, bool moved) { var r = new double[3 * Points]; for (var i = 0; i < Points; i++) for (var c = 0; c < 3; c++) r[3 * i + c] = p[4 * i + c] + (moved ? o[3 * i + c] : 0); return r; } float[] Go(float[] p) { p = (float[])p.Clone(); for (var i = 0; i < Points; i++) for (var c = 0; c < 3; c++) p[4 * i + c] = (float)(p[4 * i + c] + o[3 * i + c]); return p; }
            double[] a = Smooth(At(P, false)), b = Smooth(At(P, true)); V = (float[])V.Clone(); Parallel.For(0, Corners, i => { for (var k = 1; k <= 13; k += 4) if (!Turn(a, b, 3 * Pi[i], V, S * i + k, false)) break; }); P = Go(P);
            Parallel.For(0, Times.Length, f => { double[] c = Smooth(At(FrameP[f], false)), d = Smooth(At(FrameP[f], true)); FrameP[f] = Go(FrameP[f]); var n = FrameN[f] = (float[])FrameN[f].Clone(); if (n.Length != 4 * Corners) throw new InvalidDataException("The head has another layout than expected."); for (var i = 0; i < Corners; i++) Turn(c, d, 3 * Pi[i], n, 4 * i, true); });
            var hit = 0; for (var i = 0; i < Points; i++) if (Math.Abs(move[3 * i]) > 1 || Math.Abs(move[3 * i + 1]) > 1 || Math.Abs(move[3 * i + 2]) > 1) hit++; return hit;
        }

        /// <summary>Gives the resting mesh other places. What the points were away from them goes into 1 slider frame, every other frame keeps its own movement. The normals stay, so the light on the skin does too.</summary>
        public void Rest(float[] to, int frame)
        {
            var old = P; P = (float[])to.Clone(); for (var i = 3; i < P.Length; i += 4) P[i] = old[i];
            for (var f = 0; f < Times.Length; f++) if ((int)Math.Round(Times[f]) != frame) { var p = FrameP[f] = (float[])FrameP[f].Clone(); for (var i = 0; i < p.Length; i++) if (i % 4 != 3) p[i] = (float)((double)p[i] - old[i] + to[i]); }
        }

        /// <summary>The same part the way the graphics card wants it. The order of the triangles comes from the game's own stream.</summary>
        public byte[] Stream(byte[] old)
        {
            var nv = Corners; var ni = BitConverter.ToInt32(old, 0); if (ni != F.Length) throw new InvalidDataException("The head has another layout than expected."); var s = Enumerable.Range(0, 14).Select(_ => new MemoryStream()).ToArray(); var w = s.Select(x => new BinaryWriter(x)).ToArray();
            for (var i = 0; i < nv; i++)
            {
                var v = S * i; float N(int k) => V[v + 1 + k]; float T(int k) => V[v + 5 + k]; float B(int k) => V[v + 9 + k]; var p = 4 * Pi[i]; double n0 = N(0), n1 = N(1), n2 = N(2), d = (n1 * T(2) - n2 * T(1)) * B(0) + (n2 * T(0) - n0 * T(2)) * B(1) + (n0 * T(1) - n1 * T(0)) * B(2);
                w[0].Write(V[v + 21]); w[1].Write(V[v + 22]); w[2].Write(V[v + 17]); w[2].Write(1 - V[v + 18]); w[3].Write(V[v + 19]); w[3].Write(1 - V[v + 20]); for (var c = 0; c < 3; c++) { w[4].Write(P[p + c]); w[5].Write(P[p + c]); w[6].Write(N(c)); w[7].Write(T(c)); } w[7].Write(d > 0 ? 1f : -1f);
                if (W.Length > 0) { var q = 20 * Pi[i]; for (var c = 0; c < 3; c++) w[8].Write((byte)(BitConverter.ToSingle(W, q + 4 * c) * 255f)); w[8].Write((byte)0); w[9].Write(W, q + 16, 4); } else { w[8].Write(0); w[9].Write(0); }
                w[10].Write(Pack(N(0), N(1), N(2), 11)); for (var c = 0; c < 4; c++) w[11].Write(Half(P[p + c])); w[12].Write(Pack(T(0), T(1), T(2), 10) | (d < 0 ? 0x80000000u : 0)); foreach (var q in Quat(N(0), N(1), N(2), T(0), T(1), T(2), B(0), B(1), B(2), d < 0 ? -1f : 1f)) w[13].Write(q);
            }
            var o = new MemoryStream(); var r = new BinaryWriter(o); r.Write(old, 0, 4 + 2 * ni); long at = 0xe0; foreach (var x in s) { r.Write(at); r.Write(x.Length); at += x.Length; } foreach (var x in s) x.WriteTo(o); return o.ToArray();
        }
        private static uint Pack(float x, float y, float z, int bits) { uint F(float v, float m) => (uint)Math.Max(0, Math.Min(m, Math.Floor((float)((float)(v * .5f + .5f) * m)))); return F(x, (1 << bits) - 1) << 21 | F(y, 2047) << 10 | F(z, 1023); }
        private static short[] Quat(float n0, float n1, float n2, float t0, float t1, float t2, float b0, float b1, float b2, float hand)
        {
            b0 *= hand; b1 *= hand; b2 *= hand; float tr = n0 + t1 + b2, s, x, y, z, w; float R(float v) => (float)Math.Sqrt(v) * 2;
            if (tr > 0) { s = R(tr + 1); x = (t2 - b1) / s; y = (b0 - n2) / s; z = (n1 - t0) / s; w = s / 4; } else if (n0 >= t1 && n0 >= b2) { s = R(1 + n0 - t1 - b2); x = s / 4; y = (t0 + n1) / s; z = (b0 + n2) / s; w = (t2 - b1) / s; } else if (t1 >= b2) { s = R(1 + t1 - n0 - b2); x = (t0 + n1) / s; y = s / 4; z = (b1 + t2) / s; w = (b0 - n2) / s; } else { s = R(1 + b2 - n0 - t1); x = (b0 + n2) / s; y = (b1 + t2) / s; z = s / 4; w = (n1 - t0) / s; }
            var l = (float)Math.Sqrt(x * x + y * y + z * z + w * w); if (w < 0) l = -l; x /= l; y /= l; z /= l; w /= l; if (w < 1f / 32767) w = 1f / 32767; var k = hand > 0 ? -32767f : 32767f; return new[] { (short)(x * k), (short)(y * k), (short)(z * k), (short)(w * k) };
        }
        /// <summary>A 16 bit float, rounded to the nearest.</summary>
        private static ushort Half(float f)
        {
            var b = BitConverter.ToInt32(BitConverter.GetBytes(f), 0); var s = b >> 16 & 0x8000; var a = Math.Abs((double)f); if (a >= 65520) return (ushort)(s | 0x7c00); if (a < 6.103515625e-5) return (ushort)(s | (int)Math.Round(a * 16777216)); var e = (b >> 23 & 255) - 127; return (ushort)(s | ((e + 15) << 10) + (int)Math.Round((a / Math.Pow(2, e) - 1) * 1024));
        }
    }

    /// <summary>What a person's head has that the game's own head doesn't: how far every point is moved. In steps of 0.001 mm.</summary>
    internal class Shape
    {
        public const double Step = 1e-6;
        /// <summary>1 list of numbers. Kind: shift (all points), uv (where the skin picture sits), which + extra (points that move further in 1 slider frame).</summary>
        internal class Part { public string Mesh, Name, Kind; public int Time, Cols; public int[] V; public string Key => Mesh + "|" + Name + "|" + Kind + "|" + Time; }
        public List<Part> Parts = new List<Part>();

        /// <summary>The names of the submeshes inside a mesh, by id.</summary>
        internal static Dictionary<string, Sub> Subs(byte[] rec, string mesh) { var d = new Dictionary<string, Sub>(); foreach (var s in Read(rec)) { if (!s.Name.StartsWith(mesh)) throw new InvalidDataException("A part of the head has an unknown name."); s.Name = s.Name.Substring(mesh.Length); d.Add(Bytes.ToHex(s.Guid), s); } return d; }
        internal class Sub { public int GuidAt, BoxAt; public byte[] Guid; public string Name; public List<string> Tags = new List<string>(); }
        private static List<Sub> Read(byte[] rec)
        {
            void Flags(Bytes b) { b.At += 4; for (var n = b.Count(); n > 0; n--) b.Text(); } var r = new Bytes(rec, 8 + 4 + 16 + 4); r.Text(); r.At += 16; Flags(r); var l = new List<Sub>();
            for (var n = r.Count(); n > 0; n--) { r.At += 29; var s = new Sub { GuidAt = r.At, Guid = r.Raw(16), Name = r.Text() }; Flags(r); r.At += 16 + 32 + 36 + 20; s.BoxAt = r.At; r.At += 56; for (var k = r.Count(); k > 0; k--) s.Tags.Add(r.Text()); r.At += 4; r.Text(); r.At += 51; l.Add(s); } return l;
        }
        private static Dictionary<string, EditData> Edits(Item i) { var n = Subs(i.Record, i.Name); return i.Entries.Where(e => Bytes.Same(e.Type, Tpac.Edit) && n.ContainsKey(Bytes.ToHex(e.Owner))).ToDictionary(e => n[Bytes.ToHex(e.Owner)].Name, e => EditData.Read(e.Data)); }

        /// <summary>Compares a finished mesh with the game's own one.</summary>
        public void Add(Item mine, Item game)
        {
            Dictionary<string, EditData> A = Edits(mine), B = Edits(game); if (!A.Keys.OrderBy(x => x).SequenceEqual(B.Keys.OrderBy(x => x))) throw new InvalidDataException("This head was not made from the head of your game.");
            foreach (var p in B.Keys)
            {
                EditData a = A[p], b = B[p]; if (a.Points != b.Points || a.Corners != b.Corners || a.Times.Length != b.Times.Length) throw new InvalidDataException("This head was not made from the head of your game."); void Put(string kind, int time, int cols, int[] v) => Parts.Add(new Part { Mesh = game.Name, Name = p, Kind = kind, Time = time, Cols = cols, V = v });
                int[] Move(float[] x, float[] y) { var r = new int[3 * a.Points]; for (var i = 0; i < a.Points; i++) for (var c = 0; c < 3; c++) r[3 * i + c] = checked((int)Math.Round(((double)x[4 * i + c] - y[4 * i + c]) / Step)); return r; }
                var s = Move(a.P, b.P); Put("shift", 0, 3, s); var uv = new int[2 * a.Corners]; for (var i = 0; i < uv.Length; i++) uv[i] = checked((int)Math.Round(((double)a.Uv(i / 2, i % 2) - b.Uv(i / 2, i % 2)) / Step)); if (uv.Any(x => x != 0)) Put("uv", 0, 2, uv);
                for (var f = 0; f < a.Times.Length; f++) { var e = Move(a.FrameP[f], b.FrameP[f]); for (var i = 0; i < e.Length; i++) e[i] -= s[i]; var w = Enumerable.Range(0, a.Points).Where(i => Math.Abs(e[3 * i]) > 3 || Math.Abs(e[3 * i + 1]) > 3 || Math.Abs(e[3 * i + 2]) > 3).ToArray(); if (w.Length == 0) continue; Put("which", (int)Math.Round(a.Times[f]), 1, w); Put("extra", (int)Math.Round(a.Times[f]), 3, w.SelectMany(i => new[] { e[3 * i], e[3 * i + 1], e[3 * i + 2] }).ToArray()); }
            }
        }

        /// <summary>The game's own mesh, moved to the shape of the person, under a new name.</summary>
        public Item Build(Item game, string name)
        {
            var subs = Subs(game.Record, game.Name); var edits = new Dictionary<string, EditData>(); var moved = new HashSet<string>(); var by = Parts.Where(x => x.Mesh == game.Name).ToDictionary(x => x.Key); Part Get(string part, string kind, int time) => by.TryGetValue(game.Name + "|" + part + "|" + kind + "|" + time, out var p) ? p : null;
            foreach (var e in game.Entries.Where(e => Bytes.Same(e.Type, Tpac.Edit)))
            {
                var o = Bytes.ToHex(e.Owner); var n = subs[o].Name; var d = EditData.Read(e.Data); var s = Get(n, "shift", 0) ?? throw new InvalidDataException("The shape of the head is not complete."); if (d.Morph(s.V) > 0) moved.Add(o);
                var uv = Get(n, "uv", 0); if (uv != null) { if (uv.V.Length != 2 * d.Corners) throw new InvalidDataException("The head has another number of points."); d.MoveUv(uv.V); moved.Add(o); }
                for (var f = 0; f < d.Times.Length; f++) { var t = (int)Math.Round(d.Times[f]); var w = Get(n, "which", t); if (w == null) continue; var x = Get(n, "extra", t); if (x == null || x.V.Length != 3 * w.V.Length || w.V.Any(i => i < 0 || i >= d.Points)) throw new InvalidDataException("The shape of the head is damaged."); d.FrameP[f] = (float[])d.FrameP[f].Clone(); for (var i = 0; i < w.V.Length; i++) for (var c = 0; c < 3; c++) d.FrameP[f][4 * w.V[i] + c] += (float)(x.V[3 * i + c] * Step); }
                edits[o] = d;
            }
            byte[] Own(string part) => Tpac.Id(name + part + "/submesh"); var meta = Tpac.Id(name + "/meta"); var r = new Item { Type = game.Type, Guid = meta, Name = name, Flag = game.Flag };
            foreach (var e in game.Entries)
            {
                var o = Bytes.ToHex(e.Owner);
                if (Bytes.Same(e.Type, Tpac.Edit)) r.Entries.Add(Entry.Of(edits[o].Write(), Own(subs[o].Name), e.Type, e.Kind, e.Flag));
                else if (Bytes.Same(e.Type, Tpac.Stream)) { if (subs.TryGetValue(o, out var s)) r.Entries.Add(Entry.Of(moved.Contains(o) ? edits[o].Stream(e.Data) : e.Data, Own(s.Name), e.Type, e.Kind, e.Flag)); }      // a stream without an owner is a leftover in the game's file
                else if (Bytes.Same(e.Type, Tpac.Names)) { var b = new Bytes(e.Data); var m = new MemoryStream(); var w = new BinaryWriter(m); var n = b.Count(); w.Write(n); for (; n > 0; n--) { w.Text(name + b.Text().Substring(game.Name.Length)); w.Text(b.Text()); } r.Entries.Add(Entry.Of(m.ToArray(), meta, e.Type, e.Kind, e.Flag)); }
                else throw new InvalidDataException("The head of your game has a part FaceLab doesn't know.");
            }
            var rec = game.Record; var q = new MemoryStream(); var k = new BinaryWriter(q); k.Write(rec, 0, 12); k.Write(Tpac.Id(name + "/source")); var at = 28;
            foreach (var s in Read(rec))
            {
                var o = Bytes.ToHex(s.Guid); k.Write(rec, at, s.GuidAt - at); k.Write(Own(subs[o].Name)); k.Text(name + subs[o].Name); at = s.GuidAt + 20 + Encoding.UTF8.GetByteCount(s.Name); k.Write(rec, at, s.BoxAt - at); at = s.BoxAt + 52; var p = edits[o].P; var lo = new float[3]; var hi = new float[3]; for (var c = 0; c < 3; c++) { lo[c] = float.MaxValue; hi[c] = float.MinValue; for (var i = c; i < p.Length; i += 4) { lo[c] = Math.Min(lo[c], p[i]); hi[c] = Math.Max(hi[c], p[i]); } }
                bool Near(float[] v, int a) => Enumerable.Range(0, 3).All(c => { double w = BitConverter.ToSingle(rec, a + 4 * c); return Math.Abs(v[c] - w) <= 1e-7 + 1e-5 * Math.Abs(w); }); if (p.Length == 0 || Near(lo, s.BoxAt) && Near(hi, s.BoxAt + 16)) { k.Write(rec, s.BoxAt, 52); continue; }
                var mid = Enumerable.Range(0, 3).Select(c => (float)((float)(lo[c] + hi[c]) * .5f)).ToArray(); var rr = 0f; for (var c = 0; c < 3; c++) { var d = (float)(hi[c] - mid[c]); rr = (float)(rr + (float)(d * d)); } foreach (var v in new[] { lo, hi, mid }) { foreach (var x in v) k.Write(x); k.Write(1f); } k.Write((float)Math.Sqrt(rr));
            }
            k.Write(rec, at, rec.Length - at); r.Record = q.ToArray(); BitConverter.GetBytes((long)r.Record.Length - 8).CopyTo(r.Record, 0); return r;
        }

        /// <summary>All numbers in 1 piece: differences to the number before, the 4 bytes of each apart, because that packs well.</summary>
        public byte[] Pack() { var m = new MemoryStream(); foreach (var p in Parts) { var n = p.V.Length; var b = new byte[4 * n]; var k = 0; for (var c = 0; c < p.Cols; c++) { var last = 0; for (var i = c; i < n; i += p.Cols, k++) { var d = unchecked(p.V[i] - last); last = p.V[i]; var z = unchecked((uint)(d << 1 ^ d >> 31)); for (var j = 0; j < 4; j++) b[j * n + k] = (byte)(z >> 8 * j); } } m.Write(b, 0, b.Length); } return m.ToArray(); }
        public void Unpack(byte[] b)
        {
            var at = 0; foreach (var p in Parts) { var n = p.V.Length; if (at > b.Length - 4L * n) throw new InvalidDataException("The shape of the head is not complete."); var k = 0; for (var c = 0; c < p.Cols; c++) { var last = 0; for (var i = c; i < n; i += p.Cols, k++) { uint z = 0; for (var j = 0; j < 4; j++) z |= (uint)b[at + j * n + k] << 8 * j; last = unchecked(last + ((int)(z >> 1) ^ -(int)(z & 1))); p.V[i] = last; } } at += 4 * n; } if (at != b.Length) throw new InvalidDataException("The shape of the head is damaged.");
        }
    }

    /// <summary>The 2 lists of the game a new head needs: a race with this head, and its bodies. Made from the lists of the player's own game, like build_module.py.</summary>
    internal static class Lists
    {
        private static XElement Load(string game, string f) => XElement.Load(Path.Combine(game, "Modules", "Native", "ModuleData", f));
        private static void NoRemarks(XElement e) { foreach (var c in e.DescendantNodes().OfType<XComment>().ToList()) c.Remove(); }
        private static bool Is(XElement s, string head) => (string)s.Attribute("mesh_maturity_type") == "adult" && (string)s.Attribute("face_meta_mesh") == head;
        internal static List<string> Brows(string game, string head) => Load(game, "skins.xml").Elements().First(x => (string)x.Attribute("id") == "human").Elements("skin").Where(s => Is(s, head)).SelectMany(s => s.Descendants("eyebrow_mesh")).Select(b => (string)b.Attribute("name")).Distinct().ToList();
        internal static XElement Race(string game, string race, string head, Dictionary<string, string> own, string skin, string far)
        {
            var r = new XElement(Load(game, "skins.xml").Elements().First(x => (string)x.Attribute("id") == "human")); NoRemarks(r); r.SetAttributeValue("id", race); var done = false;
            foreach (var s in r.Elements("skin").Where(x => Is(x, head)).ToList()) { done = true; s.SetAttributeValue("face_meta_mesh", own[head]); foreach (var b in s.Descendants("eyebrow_mesh")) if (own.TryGetValue((string)b.Attribute("name") ?? "", out var n)) b.SetAttributeValue("name", n); var f = s.Element("face_textures"); foreach (var x in f.Elements().Skip(1).ToList()) x.Remove(); f.Add(new XElement("face_texture", new XAttribute("name", skin), new XAttribute("lod_material", far), new XAttribute("color", "0xFFFFFFFF"), new XAttribute("tags", "face_texture5"))); }
            if (!done) throw new InvalidDataException("The list of heads of your game has changed."); return r;
        }
        internal static XElement Monsters(string game, string race)
        {
            var all = new Dictionary<string, XElement>(); foreach (var m in Load(game, "monsters.xml").Descendants("Monster")) all[(string)m.Attribute("id")] = m; var o = new XElement("Monsters", new XElement("Monster", new XAttribute("id", race), new XAttribute("base_monster", "human")));
            foreach (var suf in new[] { "_child", "_settlement", "_settlement_slow", "_settlement_fast" })
            {
                var chain = new List<XElement>(); for (var id = "human" + suf; id != null && id != "human" && chain.Count < 20;) { var m = all[id]; chain.Insert(0, m); id = (string)m.Attribute("base_monster"); }
                var e = new XElement("Monster"); foreach (var m in chain) { foreach (var a in m.Attributes()) e.SetAttributeValue(a.Name, a.Value); if (m.HasElements) { e.RemoveNodes(); e.Add(m.Elements()); } } NoRemarks(e); e.SetAttributeValue("id", race + suf); e.SetAttributeValue("base_monster", "human"); o.Add(e);
            }
            return o;
        }
    }
}
