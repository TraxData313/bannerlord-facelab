using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace FaceLabClone
{
    /// <summary>
    /// Beards that lie closer to the skin. The game draws a beard as a thin layer 1 to 3 mm above the skin, on its own heads too, and on a face made from photos that gap is easy to see from the side.
    /// These are copies of the game's own beards with that gap made smaller. They are made on the player's computer from the game that is installed there (nothing of the game is shipped), into 1 pack of their own, and only our heads use them.
    /// The list of beards keeps its order, so a saved look keeps its beard. Without the pack our heads have the game's beards, as before.
    /// </summary>
    internal static class Beards
    {
        internal const string Pack = "facelab_beards"; private const string Own = "facelab_"; private const int Version = 1;      // another number = the pack is made again
        /// <summary>The short ones, where the gap shows. Long and full beards hang free or are thick, and gain nothing.</summary>
        internal static readonly string[] Short = new[] { "k", "r", "v", "l", "i", "o", "x", "s", "t", "m" }.Select(x => "beards_c_" + x).Concat(new[] { "a", "b", "c", "e", "f", "g", "h" }.Select(x => "beards_d_" + x)).ToArray();
        private const double Near = .010, Air = .0006, Most = .004, Hang = .010;      // metres: how far around a point the free room is looked for, what stays free, the furthest a point goes, and from where on a beard hangs free and stays

        private static DateTime Mark(string game) => File.GetLastWriteTimeUtc(GamePack.FileOf(game)).AddSeconds(Version);
        /// <summary>Makes the pack when it is missing or the game was updated. True = it may stay in the folder.</summary>
        internal static bool Sync(string packs, string game, bool inUse)
        {
            var f = Path.Combine(packs, Pack + ".tpac"); var n = f + ".new";
            try
            {
                if (File.Exists(f) && (inUse || File.GetLastWriteTimeUtc(f) == Mark(game))) return true;
                var t = System.Diagnostics.Stopwatch.StartNew(); var made = Make(Hair.Game(game), n); File.SetLastWriteTimeUtc(n, Mark(game)); if (File.Exists(f)) File.Delete(f); File.Move(n, f); Setup.Log($"closer beards: {made} made in {t.ElapsedMilliseconds} ms"); return true;
            }
            catch (Exception e) { Setup.Log("closer beards: " + e.Message); try { File.Delete(n); } catch (Exception) { } return File.Exists(f); }
        }

        private static HashSet<string> _have;
        /// <summary>Our heads take the closer copies, also the ones under a helmet. Only for a pack the running game has read at its start, or the beard would be missing.</summary>
        internal static void Use(XElement race, string packs)
        {
            try
            {
                if (!Installer.Loaded.Contains(Pack)) return; _have = _have ?? new HashSet<string>(Tpac.Read(Path.Combine(packs, Pack + ".tpac"), false).Select(x => x.Name));
                foreach (var a in race.Elements("skin").Elements("beard_meshes").Elements("beard_mesh").Attributes()) if (_have.Contains(Own + a.Value)) a.Value = Own + a.Value;
            }
            catch (Exception e) { Setup.Log("closer beards are not used: " + e.Message); }
        }

        internal static int Make(GamePack game, string to)
        {
            var skin = new Skin(Head(game)); var done = new Item[Short.Length]; for (var i = 0; i < Short.Length; i++) try { done[i] = game.Get(Short[i], Tpac.Mesh); } catch (InvalidDataException e) { Setup.Log("closer beards: " + e.Message); }
            Parallel.For(0, done.Length, i => { if (done[i] != null) try { done[i] = Closer(done[i], skin); } catch (Exception e) { Setup.Log($"closer beards, {Short[i]} stays as it is: {e.Message}"); done[i] = null; } });
            var l = done.Where(x => x != null).ToList(); if (l.Count == 0) throw new InvalidDataException("none could be made"); Tpac.Write(to, "facelab/beards", l); Tpac.Read(to, true); return l.Count;
        }
        private static EditData Head(GamePack game)
        {
            var m = game.Get("head_male_a", Tpac.Mesh); var s = Shape.Subs(m.Record, m.Name).Values.First(x => x.Tags.Contains("face_base_mesh") && !x.Name.Contains(".lod")); return EditData.Read(m.Entries.First(e => Bytes.Same(e.Type, Tpac.Edit) && Bytes.Same(e.Owner, s.Guid)).Data);
        }

        /// <summary>1 beard, closer. The layers of a beard lie over each other, so all of them move together by what is free under the lowest one. That keeps their order. Copies for further away than about 15 m stay, nobody sees 1 mm there.</summary>
        internal static Item Closer(Item beard, Skin skin)
        {
            var subs = Shape.Subs(beard.Record, beard.Name); var all = beard.Entries.Where(e => Bytes.Same(e.Type, Tpac.Edit) && subs.ContainsKey(Bytes.ToHex(e.Owner))).Select(e => (Name: subs[Bytes.ToHex(e.Owner)].Name, Data: EditData.Read(e.Data))).ToList(); var shape = new Shape();
            string Copy(string n) { var i = n.IndexOf(".lod", StringComparison.Ordinal); return i < 0 ? "" : n.Substring(i, Math.Min(5, n.Length - i)); }
            foreach (var g in all.GroupBy(x => Copy(x.Name)))
            {
                var parts = g.ToList(); var move = g.Key == "" || g.Key == ".lod1" ? Pull(parts.Select(x => x.Data).ToList(), skin) : parts.Select(x => new int[3 * x.Data.Points]).ToList();
                for (var i = 0; i < parts.Count; i++) shape.Parts.Add(new Shape.Part { Mesh = beard.Name, Name = parts[i].Name, Kind = "shift", Time = 0, Cols = 3, V = move[i] });
            }
            return shape.Build(beard, Own + beard.Name);
        }
        private static List<int[]> Pull(List<EditData> parts, Skin skin)
        {
            var at = new List<int>(); var n = 0; foreach (var p in parts) { at.Add(n); n += p.Points; } var q = new double[3 * n]; for (var k = 0; k < parts.Count; k++) for (var i = 0; i < parts[k].Points; i++) for (var c = 0; c < 3; c++) q[3 * (at[k] + i) + c] = parts[k].P[4 * i + c];
            skin.Follow(q);
            // the free room, measured all over the triangles of the beard and not only at their corners
            var s = new List<double>(); for (var k = 0; k < parts.Count; k++) { var p = parts[k]; for (var t = 0; t < p.F.Length; t += 3) for (var i = 0; i <= 4; i++) for (var j = 0; j <= 4 - i; j++) for (var c = 0; c < 3; c++) s.Add((q[3 * (at[k] + p.Pi[p.F[t]]) + c] * i + q[3 * (at[k] + p.Pi[p.F[t + 1]]) + c] * j + q[3 * (at[k] + p.Pi[p.F[t + 2]]) + c] * (4 - i - j)) / 4); }
            var S = s.ToArray(); var free = new double[S.Length / 3]; for (var i = 0; i < free.Length; i++) free[i] = skin.Above(S, i, out _);
            var on = new Grid(S, Near); var pull = new double[n]; for (var i = 0; i < n; i++) { var f = double.MaxValue; on.Around(q, i, Near, j => { if (free[j] < f) f = free[j]; }); pull[i] = Math.Max(0, Math.Min(Most, f - Air)) * Math.Max(0, Math.Min(1, (Hang - f) / (Hang - Most))); }
            var own = new Grid(q, .7 * Near); for (var r = 0; r < 3; r++) { var o = new double[n]; for (var i = 0; i < n; i++) { double sum = 0; var m = 0; own.Around(q, i, .7 * Near, j => { sum += pull[j]; m++; }); o[i] = Math.Min(pull[i], sum / m); } pull = o; }
            // the way in is the mean of the neighbours, so that a tip under the chin can't be torn apart where the nearest skin changes sides
            var under = new int[n]; for (var i = 0; i < n; i++) skin.Above(q, i, out under[i]);
            var res = new List<int[]>(); for (var k = 0; k < parts.Count; k++) { var v = new int[3 * parts[k].Points]; for (var i = 0; i < parts[k].Points; i++) { var a = at[k] + i; double x = 0, y = 0, z = 0; var m = 0; own.Around(q, a, .7 * Near, j => { x += skin.Out(under[j], 0); y += skin.Out(under[j], 1); z += skin.Out(under[j], 2); m++; }); var g = -pull[a] / m / Shape.Step; v[3 * i] = (int)Math.Round(g * x); v[3 * i + 1] = (int)Math.Round(g * y); v[3 * i + 2] = (int)Math.Round(g * z); } res.Add(v); } return res;
        }

        /// <summary>The game's own head as it shows it, and how far a place is above its skin.</summary>
        internal class Skin
        {
            private const int N = 8; private readonly double[] _rest, _move, _n, _p; private readonly int[] _of; private readonly Grid _on, _points;
            public Skin(EditData h)
            {
                var f = h.FrameP[Array.FindIndex(h.Times, x => (int)Math.Round(x) == Hair.Always)]; var c = h.Points; _rest = new double[3 * c]; _move = new double[3 * c]; for (var i = 0; i < c; i++) for (var k = 0; k < 3; k++) { _rest[3 * i + k] = h.P[4 * i + k]; _move[3 * i + k] = (double)f[4 * i + k] - h.P[4 * i + k]; }
                double X(int t, int k, int a) { var i = 3 * h.Pi[h.F[3 * t + k]] + a; return _rest[i] + _move[i]; } var tris = h.F.Length / 3; _n = new double[3 * tris]; var p = new List<double>(); var of = new List<int>(); double side = 0;
                for (var t = 0; t < tris; t++)
                {
                    double ux = X(t, 1, 0) - X(t, 0, 0), uy = X(t, 1, 1) - X(t, 0, 1), uz = X(t, 1, 2) - X(t, 0, 2), vx = X(t, 2, 0) - X(t, 0, 0), vy = X(t, 2, 1) - X(t, 0, 1), vz = X(t, 2, 2) - X(t, 0, 2), x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx, l = Math.Sqrt(x * x + y * y + z * z); if (l < 1e-14) continue;
                    _n[3 * t] = x / l; _n[3 * t + 1] = y / l; _n[3 * t + 2] = z / l; double m(int a) => (X(t, 0, a) + X(t, 1, a) + X(t, 2, a)) / 3; side += (x * m(0) + y * (m(1) - .04) + z * (m(2) - 1.68)) / l;
                    for (var i = 0; i <= N; i++) for (var j = 0; j <= N - i; j++) { for (var a = 0; a < 3; a++) p.Add((X(t, 0, a) * i + X(t, 1, a) * j + X(t, 2, a) * (N - i - j)) / N); of.Add(t); }
                }
                if (side < 0) for (var i = 0; i < _n.Length; i++) _n[i] = -_n[i]; _p = p.ToArray(); _of = of.ToArray(); _on = new Grid(_p, .004); _points = new Grid(_rest, .008);
            }
            public double Out(int t, int c) => _n[3 * t + c];
            /// <summary>Metres above the skin (below: less than 0), and the triangle under it.</summary>
            public double Above(double[] q, int i, out int t) { var j = _on.Nearest(q, i); t = _of[j]; double d = 0; for (var c = 0; c < 3; c++) d += (q[3 * i + c] - _p[3 * j + c]) * _n[3 * t + c]; return d; }
            /// <summary>A beard goes with the points of the skin it belongs to, as in the game.</summary>
            public void Follow(double[] q)
            {
                var o = (double[])q.Clone(); for (var i = 0; i < q.Length / 3; i++)
                {
                    var best = new List<(double D, int J)>(); for (var r = .008; best.Count < 3; r *= 2) { best.Clear(); _points.Around(o, i, r, (j, d) => best.Add((d, j))); }
                    best = best.OrderBy(x => x.D).Take(3).ToList(); double sum = 0; var w = new double[3]; for (var k = 0; k < 3; k++) sum += w[k] = 1 / Math.Pow(Math.Sqrt(best[k].D) + 1e-5, 2); for (var k = 0; k < 3; k++) for (var c = 0; c < 3; c++) q[3 * i + c] += w[k] / sum * _move[3 * best[k].J + c];
                }
            }
        }

        /// <summary>Finds the points around a place quickly.</summary>
        internal class Grid
        {
            private readonly double[] _p; private readonly double _s; private readonly int[] _next; private readonly Dictionary<long, int> _first = new Dictionary<long, int>();
            public Grid(double[] p, double size) { _p = p; _s = size; _next = new int[p.Length / 3]; for (var i = 0; i < _next.Length; i++) { var k = Key(C(p[3 * i]), C(p[3 * i + 1]), C(p[3 * i + 2])); _next[i] = _first.TryGetValue(k, out var f) ? f : -1; _first[k] = i; } }
            private int C(double v) => (int)Math.Floor(v / _s); private static long Key(int x, int y, int z) => ((long)(x & 0x1fffff) << 42) | ((long)(y & 0x1fffff) << 21) | (long)(z & 0x1fffff);
            public void Around(double[] q, int i, double r, Action<int> hit) => Around(q, i, r, (j, d) => hit(j));
            public void Around(double[] q, int i, double r, Action<int, double> hit)
            {
                double a = q[3 * i], b = q[3 * i + 1], c = q[3 * i + 2]; for (int x = C(a - r), X = C(a + r); x <= X; x++) for (int y = C(b - r), Y = C(b + r); y <= Y; y++) for (int z = C(c - r), Z = C(c + r); z <= Z; z++) if (_first.TryGetValue(Key(x, y, z), out var j))
                    for (; j >= 0; j = _next[j]) { double dx = _p[3 * j] - a, dy = _p[3 * j + 1] - b, dz = _p[3 * j + 2] - c, d = dx * dx + dy * dy + dz * dz; if (d <= r * r) hit(j, d); }
            }
            public int Nearest(double[] q, int i) { for (var r = _s; r < 10; r *= 2) { var n = -1; var m = double.MaxValue; Around(q, i, r, (j, d) => { if (d < m) { m = d; n = j; } }); if (n >= 0) return n; } throw new InvalidDataException("a beard lies far away from the head"); }
        }
    }
}
