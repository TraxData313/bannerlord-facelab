using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FaceLabClone
{
    /// <summary>1 piece of data of a resource, as it lies in the file (often compressed).</summary>
    internal class Entry
    {
        public byte[] Stored, Owner, Type, Hash; public long Offset, Raw, Size; public uint Kind; public byte Flag;
        public byte[] Data => Size < Raw ? Lz4.Unpack(Stored, checked((int)Raw)) : Stored;
        public static Entry Of(byte[] data, byte[] owner, byte[] type, uint kind, byte flag) { var c = Lz4.Pack(data); if (c.Length >= data.Length) c = data; return new Entry { Stored = c, Raw = data.Length, Size = c.Length, Owner = owner, Type = type, Hash = BitConverter.GetBytes(Hash64.Of(data)), Kind = kind, Flag = flag }; }
    }

    /// <summary>1 mesh, picture or material in a package of the game.</summary>
    internal class Item { public byte[] Type, Guid, Record; public uint Flag; public string Name; public List<Entry> Entries = new List<Entry>(); public Entry Pixels => Entries.First(e => Bytes.Same(e.Type, Tpac.Pixels)); }

    /// <summary>Reads and writes the packages of the game (.tpac): a table of resources, then their data.</summary>
    internal static class Tpac
    {
        public static readonly byte[] Mesh = Bytes.Hex("978b8fa07c19ea4bb95b53846cae834e"), Texture = Bytes.Hex("cbcb74c91c5ff6499a322b5b6c92c2e8"), Material = Bytes.Hex("9313b01d0269194f83bab37a39830717"), Pixels = Bytes.Hex("2c4eee70e4792d4b8d54d53ecd2a559c"),
            Edit = Bytes.Hex("5f98413dd224c14f82e46a6e0da3f4e2"), Stream = Bytes.Hex("97f81dbb4f587047abf2663fe449f247"), Names = Bytes.Hex("f6304064428a864cb9359b9daa9391c2");

        /// <summary>The table of a package. The data itself is read only when all is true: the game's own package has 3 GB.</summary>
        public static List<Item> Read(string file, bool all)
        {
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var h = Take(f, 0, 0x24); if (h[0] != 'T' || h[1] != 'P' || h[2] != 'A' || h[3] != 'C') throw new InvalidDataException("This is not a package of the game."); var n = BitConverter.ToInt32(h, 0x18); var size = BitConverter.ToInt32(h, 0x1c); if (n < 0 || size < 0 || size > f.Length) throw new InvalidDataException("The package is damaged.");
                var r = new Bytes(Take(f, 0x24, size)); var items = new List<Item>(n);
                for (var i = 0; i < n; i++)
                {
                    var t = new Item { Type = r.Raw(16), Guid = r.Raw(16), Flag = r.U32(), Name = r.Text() }; var at = r.At; var len = r.I64(); r.At = at; t.Record = r.Raw(checked((int)len + 8)); r.At += 8;
                    for (var k = r.Count(); k > 0; k--) t.Entries.Add(new Entry { Offset = r.I64(), Raw = r.I64(), Size = r.I64(), Owner = r.Raw(16), Type = r.Raw(16), Hash = r.Raw(8), Kind = r.U32(), Flag = r.U8() });
                    var refs = r.Count(); r.At += 48 * refs; items.Add(t);
                }
                if (all) foreach (var e in items.SelectMany(x => x.Entries)) e.Stored = Take(f, e.Offset, checked((int)e.Size)); return items;
            }
        }
        public static byte[] Take(FileStream f, long at, int n) { var b = new byte[n]; f.Position = at; for (var i = 0; i < n;) { var k = f.Read(b, i, n - i); if (k <= 0) throw new EndOfStreamException("The file ends too early."); i += k; } return b; }

        public static void Write(string file, string package, List<Item> items) => Write(file, Id(package), items);
        public static void Write(string file, byte[] id, List<Item> items)
        {
            items = items.OrderBy(x => x.Guid, Bytes.Order).ToList(); var body = new MemoryStream(); var w = new BinaryWriter(body); long off = 0x24 + items.Sum(i => 40L + Encoding.UTF8.GetByteCount(i.Name) + i.Record.Length + 12 + 69 * i.Entries.Count + 4);
            foreach (var i in items)
            {
                w.Write(i.Type); w.Write(i.Guid); w.Write(i.Flag); w.Text(i.Name); w.Write(i.Record); w.Write(Hash64.Of(i.Record)); w.Write(i.Entries.Count);
                foreach (var e in i.Entries) { w.Write(off); w.Write(e.Raw); w.Write(e.Size); w.Write(e.Owner); w.Write(e.Type); w.Write(e.Hash); w.Write(e.Kind); w.Write(e.Flag); off += e.Size; } w.Write(0);
            }
            using (var f = File.Create(file)) { var o = new BinaryWriter(f); o.Write(Encoding.ASCII.GetBytes("TPAC")); o.Write(2); o.Write(id); o.Write(items.Count); o.Write((int)body.Length); o.Write(0); body.WriteTo(f); foreach (var e in items.SelectMany(x => x.Entries)) f.Write(e.Stored, 0, e.Stored.Length); }
        }

        /// <summary>The same name always gets the same id (a version 5 UUID), as in the Python part.</summary>
        public static byte[] Id(string name)
        {
            byte[] h; using (var s = SHA1.Create()) h = s.ComputeHash(Bytes.Hex("6f1c1a526a1e4a539a77facef00d0001").Concat(Encoding.UTF8.GetBytes(name)).ToArray()); h[6] = (byte)(h[6] & 15 | 0x50); h[8] = (byte)(h[8] & 63 | 128); return new[] { 3, 2, 1, 0, 5, 4, 7, 6, 8, 9, 10, 11, 12, 13, 14, 15 }.Select(i => h[i]).ToArray();
        }
    }

    /// <summary>What FaceLab needs from the player's own game: always read there, never shipped or shared.</summary>
    internal class GamePack
    {
        private readonly string _file; private readonly Dictionary<string, Item> _items = new Dictionary<string, Item>();
        public readonly string Game;
        internal static string FileOf(string game) => Path.Combine(game, "Modules", "Native", "AssetPackages", "core_game.tpac");
        public GamePack(string game) { Game = game; _file = FileOf(game); foreach (var i in Tpac.Read(_file, false)) _items[Bytes.ToHex(i.Type) + i.Name] = i; }
        public Item Get(string name, byte[] type)
        {
            if (!_items.TryGetValue(Bytes.ToHex(type) + name, out var i)) throw new InvalidDataException("Your game has no part named " + name + ".");
            if (i.Entries.Any(e => e.Stored == null)) using (var f = new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) foreach (var e in i.Entries) e.Stored = Tpac.Take(f, e.Offset, checked((int)e.Size)); return i;
        }
        public Picture Picture(string name)
        {
            var i = Get(name, Tpac.Texture); var t = TextureInfo.Read(i.Record); var p = i.Entries[0].Data; var k = 0; while (Dxt.Size(t.W >> k, t.H >> k, t.Mips - k, t.Format) > p.Length) k++; return Dxt.Decode(p, Math.Max(1, t.W >> k), Math.Max(1, t.H >> k), t.Format);
        }
        /// <summary>Changes when an update of the game changes this head. Then the shifts in a shared file don't fit any more.</summary>
        public string Fingerprint(string mesh) { using (var s = SHA256.Create()) return Bytes.ToHex(s.ComputeHash(Get(mesh, Tpac.Mesh).Entries.SelectMany(e => e.Data).ToArray())).Substring(0, 16); }
    }

    /// <summary>A reader over bytes that never goes past their end.</summary>
    internal class Bytes
    {
        public readonly byte[] B; public int At; public Bytes(byte[] b, int at = 0) { B = b; At = at; }
        private int Go(int n) { if (n < 0 || At < 0 || n > B.Length - At) throw new InvalidDataException("The data ends too early."); var a = At; At += n; return a; }
        public byte U8() => B[Go(1)]; public uint U32() => BitConverter.ToUInt32(B, Go(4)); public int I32() => BitConverter.ToInt32(B, Go(4)); public long I64() => BitConverter.ToInt64(B, Go(8)); public float F() => BitConverter.ToSingle(B, Go(4));
        public byte[] Raw(int n) { var a = Go(n); var r = new byte[n]; Buffer.BlockCopy(B, a, r, 0, n); return r; }
        public int Count() { var n = I32(); if (n < 0 || n > B.Length) throw new InvalidDataException("The data is damaged."); return n; }
        public string Text() { var n = Count(); return Encoding.UTF8.GetString(B, Go(n), n); }
        public float[] Floats(int n) { if (n < 0 || n > (B.Length - At) / 4) throw new InvalidDataException("The data ends too early."); var r = new float[n]; Buffer.BlockCopy(B, Go(4 * n), r, 0, 4 * n); return r; }
        public int[] Ints(int n) { if (n < 0 || n > (B.Length - At) / 4) throw new InvalidDataException("The data ends too early."); var r = new int[n]; Buffer.BlockCopy(B, Go(4 * n), r, 0, 4 * n); return r; }
        public static byte[] Of(Array a, int size) { var r = new byte[a.Length * size]; Buffer.BlockCopy(a, 0, r, 0, r.Length); return r; }
        public static byte[] Hex(string s) => Enumerable.Range(0, s.Length / 2).Select(i => Convert.ToByte(s.Substring(2 * i, 2), 16)).ToArray();
        public static string ToHex(byte[] b) => BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
        public static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (var i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
        public static readonly IComparer<byte[]> Order = Comparer<byte[]>.Create((a, b) => { for (var i = 0; i < a.Length && i < b.Length; i++) if (a[i] != b[i]) return a[i] - b[i]; return a.Length - b.Length; });
    }
    internal static class WriterText { public static void Text(this BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s); w.Write(b.Length); w.Write(b); } }

    /// <summary>XXH64, the checksum of the packages (by Yann Collet).</summary>
    internal static class Hash64
    {
        private const ulong A = 11400714785074694791, B = 14029467366897019727, C = 1609587929392839161, D = 9650029242287828579, E = 2870177450012600261;
        private static ulong Rot(ulong x, int r) => (x << r) | (x >> (64 - r)); private static ulong Round(ulong a, ulong v) => Rot(a + v * B, 31) * A;
        public static ulong Of(byte[] d, ulong seed = 0)
        {
            unchecked
            {
                var n = d.Length; var i = 0; ulong h;
                if (n >= 32) { ulong p = seed + A + B, q = seed + B, r = seed, s = seed - A; for (; i + 32 <= n; i += 32) { p = Round(p, BitConverter.ToUInt64(d, i)); q = Round(q, BitConverter.ToUInt64(d, i + 8)); r = Round(r, BitConverter.ToUInt64(d, i + 16)); s = Round(s, BitConverter.ToUInt64(d, i + 24)); } h = Rot(p, 1) + Rot(q, 7) + Rot(r, 12) + Rot(s, 18); foreach (var v in new[] { p, q, r, s }) h = (h ^ Round(0, v)) * A + D; }
                else h = seed + E; h += (ulong)n;
                for (; i + 8 <= n; i += 8) h = Rot(h ^ Round(0, BitConverter.ToUInt64(d, i)), 27) * A + D; if (i + 4 <= n) { h = Rot(h ^ BitConverter.ToUInt32(d, i) * A, 23) * B + C; i += 4; } for (; i < n; i++) h = Rot(h ^ d[i] * E, 11) * A;
                h ^= h >> 33; h *= B; h ^= h >> 29; h *= C; return h ^ (h >> 32);
            }
        }
    }

    /// <summary>LZ4 blocks (the format is by Yann Collet).</summary>
    internal static class Lz4
    {
        public static byte[] Unpack(byte[] s, int size)
        {
            var d = new byte[size]; int i = 0, o = 0;
            while (i < s.Length)
            {
                int t = s[i++], n = t >> 4, b; if (n == 15) do { b = s[i++]; n += b; } while (b == 255); Buffer.BlockCopy(s, i, d, o, n); i += n; o += n; if (i >= s.Length) break;
                var back = s[i] | s[i + 1] << 8; i += 2; n = t & 15; if (n == 15) do { b = s[i++]; n += b; } while (b == 255); n += 4; var p = o - back; if (back == 0 || p < 0 || o + n > size) throw new InvalidDataException("The compressed data is damaged."); while (n-- > 0) d[o++] = d[p++];
            }
            if (o != size) throw new InvalidDataException("The compressed data is damaged."); return d;
        }
        public static byte[] Pack(byte[] s)
        {
            var o = new MemoryStream(s.Length / 2 + 64); var n = s.Length; int start = 0, i = 0; var seen = new int[1 << 16];
            void More(int r) { for (; r >= 255; r -= 255) o.WriteByte(255); o.WriteByte((byte)r); }
            void Put(int from, int to, int len, int back) { var l = to - from; o.WriteByte((byte)(Math.Min(l, 15) << 4 | (len > 0 ? Math.Min(len - 4, 15) : 0))); if (l >= 15) More(l - 15); o.Write(s, from, l); if (len > 0) { o.WriteByte((byte)back); o.WriteByte((byte)(back >> 8)); if (len - 4 >= 15) More(len - 19); } }
            uint At(int k) => (uint)(s[k] | s[k + 1] << 8 | s[k + 2] << 16 | s[k + 3] << 24); int Slot(uint v) => (int)(unchecked(v * 2654435761u) >> 16);
            if (n >= 13)
                while (i <= n - 12)      // no match starts in the last 12 bytes, and the last 5 stay as they are
                {
                    var v = At(i); var h = Slot(v); var j = seen[h] - 1; seen[h] = i + 1; if (j < 0 || i - j > 65535 || At(j) != v) { i++; continue; }
                    var a = i; while (a > start && j > 0 && s[a - 1] == s[j - 1]) { a--; j--; } var e = i + 4; var k = j + (e - a); while (e < n - 5 && s[e] == s[k]) { e++; k++; } Put(start, a, e - a, a - j); start = i = e; seen[Slot(At(i - 2))] = i - 1;
                }
            Put(start, n, 0, 0); return o.ToArray();
        }
    }
}
