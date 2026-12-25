using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>What goes wrong with a shared file, in words for the player.</summary>
    internal class ShareError : Exception { public ShareError(string s) : base(s) { } }

    /// <summary>1 model inside a .facelab file.</summary>
    internal class SharedModel
    {
        internal string Path, Prefix; internal JObject J;
        public string Name => (string)J["name"]; public bool Female => (string)J["sex"] == "female"; public string By => (string)J["by"] ?? ""; public string Method => (string)J["method"] ?? ""; public string Race => (string)J["race"] ?? ""; public bool HasHead => Race != ""; public string Print => (string)J["print"] ?? ""; public int Photos, Steps; public bool HasPicture; public string Made => (string)J["made"] ?? "";
    }

    /// <summary>
    /// The .facelab file: a zip with a fixed list of parts, only numbers, text and pictures. It holds what FaceLab made (how far every point moves, the skin without the game's own detail,
    /// the look) and nothing of the game: the head is built again from the player's own game. Nothing in it is ever run, and every name in it is checked. docs/SHARING.md describes it.
    /// </summary>
    internal static class ShareFile
    {
        public const int Format = 1; private const int MostModels = 2000, MostPictures = 400; private const long MostPicture = 60L << 20;
        internal static readonly string[] Pictures = { ".jpg", ".jpeg", ".png", ".webp", ".bmp" }; private static readonly Regex Races = new Regex(@"^facelab_[a-z0-9_]{1,40}$"), Hex = new Regex("^[0-9A-Fa-f]{128}$"), Word = new Regex("^[A-Za-z0-9_]{0,40}$");
        private static readonly CultureInfo C = CultureInfo.InvariantCulture;

        /// <summary>A model on its way into a file.</summary>
        internal class Source { public string Note = "", Id = "", Cover = "", Name, Made, Head /* folder of the finished head, or null */, Picture; public bool Female; public List<string> Photos = new List<string>(); public bool Steps; }

        // ---- writing
        /// <param name="clean">makes a copy of a photo without its hidden details (place, date, camera). Null = the photos as they are, for the player's own backup</param>
        /// <param name="say">called with the number of finished models; returns false to stop</param>
        public static void Write(string file, List<Source> all, bool backup, string by, string version, GamePack game, Func<string, byte[]> clean, Func<string, byte[]> preview, Func<int, bool> say)
        {
            var temp = file + ".new"; try
            {
                using (var f = File.Create(temp)) using (var z = new ZipArchive(f, ZipArchiveMode.Create))
                {
                    if (backup) Put(z, "backup.json", Encoding.UTF8.GetBytes(new JObject { ["format"] = Format, ["facelab"] = version, ["models"] = all.Count }.ToString()));
                    for (var i = 0; i < all.Count; i++) { if (!say(i)) throw new ShareError("Stopped."); try { One(z, backup, backup ? (i + 1).ToString("0000", C) + "/" : "", all[i], by, version, game, clean, preview); } catch (Exception e) when (backup && !(e is ShareError)) { throw new ShareError(all[i].Name + ": " + e.Message); } }
                }
                if (File.Exists(file)) File.Delete(file); File.Move(temp, file);
            }
            finally { try { File.Delete(temp); } catch (Exception) { } }
        }
        private static void One(ZipArchive z, bool backup, string at, Source s, string by, string version, GamePack game, Func<string, byte[]> clean, Func<string, byte[]> preview)
        {
            var j = new JObject { ["format"] = Format, ["facelab"] = version, ["name"] = s.Name, ["sex"] = s.Female ? "female" : "male", ["made"] = s.Made }; if (s.Note != "") j["note"] = Plain(s.Note, Face.LongestNote); if (backup && s.Id != "") j["id"] = s.Id; if (backup && s.Cover != "") j["cover"] = Plain(Path.GetFileName(s.Cover), 120);
            if (s.Head != null)
            {
                var v = JObject.Parse(File.ReadAllText(Path.Combine(s.Head, "version.json"))); foreach (var k in new[] { "race", "method", "method_id", "photos", "seconds", "built" }) if (v[k] != null) j[k] = v[k]; var made = (bool?)v["shared"] == true ? (string)v["by"] : by; if (!string.IsNullOrWhiteSpace(made)) j["by"] = Plain(made, 40); if ((bool?)v["shared"] == true) j["shared"] = true; /* passed on: the name of who made it stays */ j["look"] = new JObject(new[] { "age", "weight", "build", "voice", "key" }.Select(k => new JProperty(k, (string)v[k] ?? "")));
                var l = Path.Combine(s.Head, "look.xml"); if (File.Exists(l)) { var b = XElement.Load(l).Element("BodyProperties"); if (b != null) j["final"] = new JObject(new[] { "age", "weight", "build", "key" }.Select(k => new JProperty(k, (string)b.Attribute(k) ?? ""))); }
                Take(Path.Combine(s.Head, "head.tpac"), s.Female, game, j, out var shape, out var skin, out var map); Put(z, at + "shape.bin", shape); Put(z, at + "skin.bin", skin); Put(z, at + "game.bin", map); if (s.Picture != null) { var p = preview(s.Picture); if (p != null) Put(z, at + "picture.jpg", p); }
                if (s.Steps && File.Exists(Path.Combine(s.Head, "stages.json"))) { var n = 0; var list = JArray.Parse(File.ReadAllText(Path.Combine(s.Head, "stages.json"))); foreach (var p in list.SelectMany(x => x["pictures"] ?? new JArray())) { var f = Path.GetFullPath(Path.Combine(s.Head, (string)p["file"] ?? "")); if (!File.Exists(f) || !f.StartsWith(Path.GetFullPath(s.Head) + "\\", StringComparison.OrdinalIgnoreCase) || n >= MostPictures) continue; var q = "steps/" + (++n).ToString("000", C) + (clean == null ? Path.GetExtension(f).ToLowerInvariant() : ".jpg"); Put(z, at + q, clean == null ? File.ReadAllBytes(f) : clean(f)); p["file"] = q; } Put(z, at + "steps.json", Encoding.UTF8.GetBytes(list.ToString(Formatting.None))); }
            }
            var c = 0; foreach (var p in s.Photos.Take(MostPictures)) { c++; if (clean == null) Put(z, at + "photos/" + c.ToString("000", C) + " " + Plain(Path.GetFileName(p), 120), File.ReadAllBytes(p)); else Put(z, at + "photos/" + c.ToString("000", C) + ".jpg", clean(p)); }
            Put(z, at + "model.json", Encoding.UTF8.GetBytes(j.ToString(Formatting.None)));
        }
        private static void Put(ZipArchive z, string name, byte[] b) { using (var s = z.CreateEntry(name, CompressionLevel.Optimal).Open()) s.Write(b, 0, b.Length); }
        private static string Plain(string s, int most) { s = new string((s ?? "").Where(c => !char.IsControl(c) && "{}<>".IndexOf(c) < 0).ToArray()).Trim(); return s.Length > most ? s.Substring(0, most) : s; }
        private static string HeadOf(bool female) => female ? "head_female_a" : "head_male_a";
        private static string OwnName(string n, string mesh) => mesh.StartsWith("head_female") ? n + "_head_f" : mesh.StartsWith("head_male") ? n + "_head_m" : n + "_brow_" + mesh.Substring(mesh.LastIndexOf('_') + 1);

        /// <summary>Everything of a finished head that is not the game's.</summary>
        internal static void Take(string head, bool female, GamePack game, JObject j, out byte[] shape, out byte[] skin, out byte[] map)
        {
            var items = Tpac.Read(head, true); var race = (string)j["race"] ?? ""; if (!Races.IsMatch(race)) throw new ShareError("The id of this model is not one FaceLab makes: " + race); var n = "facelab" + race.Substring(8); var vh = HeadOf(female); var s = new Shape(); var prints = new JObject();
            foreach (var m in new[] { vh }.Concat(Lists.Brows(game.Game, vh))) { var mine = items.FirstOrDefault(x => x.Name == OwnName(n, m) && Bytes.Same(x.Type, Tpac.Mesh)); if (mine == null) if (m == vh) throw new ShareError("This head was not made by FaceLab."); else continue; s.Add(mine, game.Get(m, Tpac.Mesh)); prints[m] = game.Fingerprint(m); }
            var t = items.FirstOrDefault(x => x.Name == n + "_skin_d") ?? throw new ShareError("This head has no skin picture of its own."); var i = TextureInfo.Read(t.Record); if (i.Format != "DXT1" || i.W != i.H || !Sizes.Contains(i.W)) throw new ShareError("The skin picture of this head has a size FaceLab doesn't know."); var top = t.Pixels.Data.Take(i.W * i.W / 2).ToArray();
            var d = Skin.Detail(game, vh); map = Skin.Find(top, i.W, d); skin = Planes(Skin.Apply(top, i.W, map, d, -1), 8); shape = s.Pack();
            j["game_heads"] = prints; j["skin"] = i.W; j["shine"] = items.Any(x => x.Name == n + "_skin_s"); j["parts"] = new JArray(s.Parts.Select(p => new JArray(p.Mesh, p.Name, p.Kind, p.Time, p.V.Length))); using (var h = SHA256.Create()) j["print"] = Bytes.ToHex(h.ComputeHash(shape.Concat(skin).Concat(map).ToArray())).Substring(0, 32);
        }
        private static readonly int[] Sizes = { 1024, 2048, 4096 };
        private static byte[] Planes(byte[] b, int n) { var r = new byte[b.Length]; var m = b.Length / n; for (var i = 0; i < b.Length; i++) r[i % n * m + i / n] = b[i]; return r; } private static byte[] Whole(byte[] b, int n) { var r = new byte[b.Length]; var m = b.Length / n; for (var i = 0; i < b.Length; i++) r[i] = b[i % n * m + i / n]; return r; }

        // ---- reading
        /// <summary>Looks into a file and checks its list of parts. Nothing is written yet.</summary>
        public static List<SharedModel> Open(string file, out bool backup)
        {
            try
            {
                using (var z = ZipFile.OpenRead(file))
                {
                    if (z.Entries.Count > 1000000) throw new ShareError("This file has too many parts."); backup = z.Entries.Any(x => x.FullName == "backup.json"); if (backup) Newer(Json(Need(z, "backup.json"))); var r = new List<SharedModel>(); var part = new Regex(backup ? @"^(\d{4}/)(model\.json|steps\.json|shape\.bin|skin\.bin|game\.bin|picture\.jpg|(photos|steps)/[^/\\:]{1,200})$" : @"^()(model\.json|steps\.json|shape\.bin|skin\.bin|game\.bin|picture\.jpg|(photos|steps)/[^/\\:]{1,200})$"); var by = new Dictionary<string, SharedModel>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var e in z.Entries)
                    {
                        if (e.FullName == "backup.json") { if (!seen.Add(e.FullName)) throw new ShareError("This file is damaged."); continue; }
                        var m = part.Match(e.FullName); if (!m.Success || !seen.Add(e.FullName)) throw new ShareError("This file has a part that doesn't belong into a FaceLab file. It is not opened."); var p = m.Groups[1].Value; if (!by.TryGetValue(p, out var s)) { if (by.Count >= MostModels) throw new ShareError("This file has too many models."); by[p] = s = new SharedModel { Path = file, Prefix = p }; }
                        if (m.Groups[3].Success && !Pictures.Contains(Path.GetExtension(e.Name).ToLowerInvariant())) throw new ShareError("This file has something among its pictures that is no picture. It is not opened."); if (m.Groups[3].Value == "photos") s.Photos++; if (m.Groups[3].Value == "steps") s.Steps++; if (m.Groups[2].Value == "picture.jpg") s.HasPicture = true; if (s.Photos > MostPictures || s.Steps > MostPictures) throw new ShareError("This file has too many pictures.");
                    }
                    foreach (var s in by.OrderBy(x => x.Key).Select(x => x.Value)) { s.J = Checked(Json(Need(z, s.Prefix + "model.json"))); if (s.HasHead) foreach (var n in new[] { "shape.bin", "skin.bin", "game.bin" }) Need(z, s.Prefix + n); r.Add(s); } if (r.Count == 0) throw new ShareError("There is no model in this file."); return r;
                }
            }
            catch (InvalidDataException) { throw new ShareError("This is not a FaceLab file, or it is damaged."); } catch (JsonException) { throw new ShareError("This file is damaged."); }
        }
        private static ZipArchiveEntry Need(ZipArchive z, string n) => z.GetEntry(n) ?? throw new ShareError("This file is not complete.");
        /// <summary>Unpacks 1 part, but never more than allowed, whatever the file says about its size.</summary>
        private static byte[] Get(ZipArchiveEntry e, long most) { using (var s = e.Open()) { var m = new MemoryStream(); var b = new byte[65536]; for (int n; (n = s.Read(b, 0, b.Length)) > 0;) { m.Write(b, 0, n); if (m.Length > most) throw new ShareError("A part of this file is bigger than a FaceLab file ever has it. It is not opened."); } return m.ToArray(); } }
        private static JObject Json(ZipArchiveEntry e) { using (var r = new JsonTextReader(new StringReader(Encoding.UTF8.GetString(Get(e, 4 << 20)))) { MaxDepth = 16, DateParseHandling = DateParseHandling.None }) return JObject.Load(r); }
        private static void Newer(JObject j) { if (j["format"]?.Type != JTokenType.Integer) throw new ShareError("This file is damaged."); if ((long)j["format"] > Format) throw new ShareError($"This file was made with a newer FaceLab ({Plain(j["facelab"]?.ToString(), 20)}). Please update FaceLab, then import it again."); }
        /// <summary>Keeps only what is known, and only values that make sense.</summary>
        private static JObject Checked(JObject j)
        {
            Newer(j); string T(JToken t, int most) => t is JValue v && v.Value != null ? Plain(Convert.ToString(v.Value, C), most) : ""; Exception Bad() => new ShareError("This file is damaged."); var o = new JObject { ["name"] = T(j["name"], 40), ["sex"] = T(j["sex"], 10) }; if ((string)o["sex"] != "female" && (string)o["sex"] != "male") throw Bad();
            foreach (var k in new[] { "facelab", "by", "made", "method", "photos", "seconds", "built" }) if (j[k] != null) o[k] = T(j[k], 40); if (j["cover"] != null) o["cover"] = T(j["cover"], 120); if (j["note"] != null) o["note"] = T(j["note"], Face.LongestNote); if (j["id"] != null && Word.IsMatch(T(j["id"], 40))) o["id"] = T(j["id"], 40); var race = T(j["race"], 60); if (race == "") return o; if (!Races.IsMatch(race)) throw Bad(); o["race"] = race; if (j["shared"]?.Type == JTokenType.Boolean) o["shared"] = j["shared"]; var id = T(j["method_id"], 40); o["method_id"] = Word.IsMatch(id) ? id : "";
            string Num(JToken t, double lo, double hi) => double.TryParse(T(t, 30), NumberStyles.Float, C, out var d) && d >= -1e6 && d <= 1e6 ? Math.Max(lo, Math.Min(hi, d)).ToString("0.######", C) : throw Bad(); JObject Look(JToken t) { if (!(t is JObject l) || !Hex.IsMatch(T(l["key"], 200))) throw Bad(); var voice = T(l["voice"], 40); return new JObject { ["age"] = Num(l["age"], 18, 128), ["weight"] = Num(l["weight"], 0, 1), ["build"] = Num(l["build"], 0, 1), ["voice"] = Word.IsMatch(voice) ? voice : "", ["key"] = T(l["key"], 200) }; }
            o["look"] = Look(j["look"]); if (j["final"] != null) o["final"] = Look(j["final"]); if (j["skin"]?.Type != JTokenType.Integer || !Sizes.Contains((int)j["skin"])) throw Bad(); o["skin"] = (int)j["skin"]; o["shine"] = j["shine"]?.Type == JTokenType.Boolean && (bool)j["shine"]; if (!(j["game_heads"] is JObject g) || g.Count > 60 || !(j["parts"] is JArray a) || a.Count > 20000) throw Bad(); o["game_heads"] = new JObject(g.Properties().Select(p => new JProperty(p.Name, T(p.Value, 16)))); o["parts"] = a; o["print"] = T(j["print"], 32); return o;
        }
        public static byte[] Preview(SharedModel m) { using (var z = ZipFile.OpenRead(m.Path)) { var e = z.GetEntry(m.Prefix + "picture.jpg"); if (e == null) return null; var b = Get(e, 8 << 20); return IsPicture(b, ".jpg") ? b : null; } }
        private static bool IsPicture(byte[] b, string end) { bool S(int at, string s) => b.Length >= at + s.Length && s.Select((c, i) => b[at + i] == c).All(x => x); switch (end) { case ".jpg": case ".jpeg": return S(0, "\u00ff\u00d8\u00ff"); case ".png": return S(1, "PNG"); case ".webp": return S(0, "RIFF") && S(8, "WEBP"); case ".bmp": return S(0, "BM"); default: return false; } }

        /// <summary>Builds a shared model into an empty folder: inputs\ and versions\version 1\. race: the id it gets here. same: a folder with exactly this head that is here already, or null.</summary>
        public static void Make(SharedModel m, string folder, string race, string same, GamePack game)
        {
            try
            {
                using (var z = ZipFile.OpenRead(m.Path))
                {
                    var inputs = Path.Combine(folder, "inputs"); Directory.CreateDirectory(inputs); foreach (var e in z.Entries.Where(x => x.FullName.StartsWith(m.Prefix + "photos/", StringComparison.Ordinal))) Save(e, inputs, Regex.Replace(e.Name, @"^\d{3} (?=.)", "")); var cover = (string)m.J["cover"] ?? ""; if (Directory.GetFiles(inputs).Any(x => Path.GetFileName(x) == cover)) File.WriteAllText(Path.Combine(folder, "picture.txt"), cover); if (!m.HasHead) return;
                    var o = Path.Combine(folder, "versions", "version 1"); Directory.CreateDirectory(o); if (same != null && m.Race == race) foreach (var f in new[] { "head.tpac", "race.xml", "monsters.xml" }) File.Copy(Path.Combine(same, f), Path.Combine(o, f)); else Head(z, m, o, race, game);
                    var j = m.J; var v = new JObject(((JObject)j["look"]).Properties()) { ["photos"] = j["photos"], ["race"] = race, ["method"] = j["method"], ["method_id"] = j["method_id"], ["notes"] = new JArray(), ["seconds"] = j["seconds"], ["built"] = j["built"] }; if (m.Prefix == "" || (bool?)j["shared"] == true) v["shared"] = true; if (m.By != "") v["by"] = m.By; File.WriteAllText(Path.Combine(o, "version.json"), v.ToString());
                    if (j["final"] is JObject l) new XElement("Look", new XElement("BodyProperties", new XAttribute("version", "4"), new[] { "age", "weight", "build", "key" }.Select(k => new XAttribute(k, (string)l[k])))).Save(Path.Combine(o, "look.xml"));
                    var t = z.GetEntry(m.Prefix + "steps.json"); if (t == null && m.HasPicture) { Save(z.GetEntry(m.Prefix + "picture.jpg"), o, "picture.jpg"); File.WriteAllText(Path.Combine(o, "stages.json"), new JArray(new JObject { ["title"] = "The picture in the file", ["what"] = "This picture came with the model. The pictures of the single steps were not in the file.", ["tech"] = "", ["small"] = "", ["pictures"] = new JArray(new JObject { ["file"] = "picture.jpg", ["caption"] = "From the file" }) }).ToString()); } if (t == null) return; JArray steps; using (var r = new JsonTextReader(new StringReader(Encoding.UTF8.GetString(Get(t, 4 << 20)))) { MaxDepth = 16, DateParseHandling = DateParseHandling.None }) steps = JArray.Load(r); var known = new HashSet<string>(); foreach (var e in z.Entries.Where(x => x.FullName.StartsWith(m.Prefix + "steps/", StringComparison.Ordinal))) if (Regex.IsMatch(e.Name, @"^\d{3}\.(png|jpg|jpeg)$")) { Save(e, Path.Combine(o, "steps"), e.Name); known.Add("steps/" + e.Name); }
                    foreach (var p in steps.OfType<JObject>().SelectMany(x => x["pictures"] as JArray ?? new JArray()).OfType<JObject>().ToList()) if (!known.Contains(p["file"]?.ToString() ?? "")) p.Remove(); File.WriteAllText(Path.Combine(o, "stages.json"), steps.ToString());
                }
            }
            catch (Exception e) when (e is InvalidDataException || e is JsonException || e is ArgumentException || e is IndexOutOfRangeException || e is OverflowException || e is FormatException || e is InvalidCastException) { throw new ShareError("This model can't be read. " + e.Message); }
        }
        private static void Save(ZipArchiveEntry e, string folder, string name)
        {
            var end = Path.GetExtension(name).ToLowerInvariant(); var b = Get(e, MostPicture); if (!Pictures.Contains(end) || !IsPicture(b, end)) throw new ShareError("This file has something among its pictures that is no picture. It is not opened."); var stem = Path.GetFileNameWithoutExtension(name); if (stem.Trim(' ', '.') == "" || stem.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Regex.IsMatch(stem, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) stem = "photo"; Directory.CreateDirectory(folder); var f = Path.Combine(folder, stem + end); for (var i = 2; File.Exists(f); i++) f = Path.Combine(folder, $"{stem} ({i}){end}"); File.WriteAllBytes(f, b);
        }

        private static void Head(ZipArchive z, SharedModel m, string to, string race, GamePack game)
        {
            var j = m.J; var vh = HeadOf(m.Female); var may = new HashSet<string>(Lists.Brows(game.Game, vh)) { vh }; var heads = ((JObject)j["game_heads"]).Properties().ToDictionary(p => p.Name, p => (string)p.Value); if (!heads.ContainsKey(vh) || heads.Keys.Any(k => !may.Contains(k))) throw new ShareError("This file is damaged.");
            foreach (var h in heads) if (game.Fingerprint(h.Key) != h.Value) throw new ShareError("This model was made with another version of the game, whose heads are different from yours. Bring the game to the same version on both computers, or ask for a new file.");
            var s = new Shape(); long total = 0; foreach (var p in (JArray)j["parts"]) { if (!(p is JArray a) || a.Count != 5) throw new ShareError("This file is damaged."); var q = new Shape.Part { Mesh = (string)a[0], Name = (string)a[1], Kind = (string)a[2], Time = (int)a[3] }; var n = (int)a[4]; q.Cols = q.Kind == "shift" || q.Kind == "extra" ? 3 : q.Kind == "uv" ? 2 : q.Kind == "which" ? 1 : 0; if (q.Cols == 0 || n < 0 || n % q.Cols != 0 || !heads.ContainsKey(q.Mesh) || (total += n) > 16 << 20) throw new ShareError("This file is damaged."); q.V = new int[n]; s.Parts.Add(q); }
            s.Unpack(Get(Need(z, m.Prefix + "shape.bin"), 4 * total)); foreach (var p in s.Parts) { var most = p.Kind == "uv" ? 4000000 : 200000; if (p.V.Any(x => x > most || x < -most)) throw new ShareError("The shape of this head makes no sense. It is not opened."); }
            var size = (int)j["skin"]; var skin = Get(Need(z, m.Prefix + "skin.bin"), size * size / 2); var map = Get(Need(z, m.Prefix + "game.bin"), 512 * 512); if (skin.Length != size * size / 2 || map.Length != 512 * 512 || map.Any(x => x > 15)) throw new ShareError("This file is damaged.");
            Build(s, heads.Keys, Skin.Apply(Whole(skin, 8), size, map, Skin.Detail(game, vh), 1), size, (bool)j["shine"], m.Female, race, game, to);
        }
        /// <summary>The game's own head with plain skin under a name of ours, for an empty place.</summary>
        internal static void Plain(bool female, string race, GamePack game, string to)
        {
            var vh = HeadOf(female); var s = new Shape(); var all = new[] { vh }.Concat(Lists.Brows(game.Game, vh)).ToList(); foreach (var m in all) { var i = game.Get(m, Tpac.Mesh); s.Add(i, i); }
            const int size = 2048; var top = new byte[size * size / 2]; for (var k = 0; k < top.Length; k += 8) { top[k] = top[k + 2] = 0x31; top[k + 1] = top[k + 3] = 0xDD; } Build(s, all, top, size, true, female, race, game, to);
        }
        /// <summary>The finished files of a head, made from the player's own game: head.tpac, race.xml and monsters.xml.</summary>
        internal static void Build(Shape s, IEnumerable<string> meshes, byte[] top, int size, bool shine, bool female, string race, GamePack game, string to)
        {
            var n = "facelab" + race.Substring(8); var vh = HeadOf(female); var own = meshes.ToDictionary(m => m, m => OwnName(n, m)); var items = own.AsParallel().Select(m => s.Build(game.Get(m.Key, Tpac.Mesh), m.Value)).ToList();
            var d = TextureInfo.Make(n + "_skin_d", top, size, size); var b = TextureInfo.Make(n + "_skin_n", Skin.Bumps(game, vh), "BC5"); var slots = new Dictionary<int, byte[]> { [0] = d.Guid, [1] = d.Guid, [2] = b.Guid, [3] = b.Guid }; items.Add(d); items.Add(b);
            if (shine) { var h = TextureInfo.Make(n + "_skin_s", Skin.Shine(game, vh, Dxt.Decode(top, size, size, "DXT1")), "DXT1"); slots[4] = h.Guid; items.Add(h); }
            items.Add(Material(game, vh, n + "_skin", slots)); items.Add(Material(game, vh + ".lod", n + "_skin_lod", slots)); Tpac.Write(Path.Combine(to, "head.tpac"), "model_" + n, items);
            Lists.Race(game.Game, race, vh, own, n + "_skin", n + "_skin_lod").Save(Path.Combine(to, "race.xml")); Lists.Monsters(game.Game, race).Save(Path.Combine(to, "monsters.xml"));
        }
        private static Item Material(GamePack game, string from, string name, Dictionary<int, byte[]> slots)
        {
            var v = game.Get(from, Tpac.Material); var rec = (byte[])v.Record.Clone(); var r = new Bytes(rec, 36); for (var n = r.Count(); n > 0; n--) r.Text(); r.At += 4; for (var n = r.Count(); n > 0; n--) r.Text(); r.Text(); r.At += 16;
            for (var n = r.Count(); n > 0; n--) { var k = r.I32(); if (slots.TryGetValue(k, out var g)) g.CopyTo(rec, r.At); r.At += 16; } return new Item { Type = Tpac.Material, Guid = Tpac.Id(name + "/mtl"), Name = name, Record = rec };
        }
    }
}
