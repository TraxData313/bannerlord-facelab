using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>
    /// Empty places, so that a new model shows without a restart. The game reads the list of races and the table of every pack only while it starts, but the data of a head only when that head is
    /// first shown. So a few races with the game's own plain head are there from the start. Their packs are not compressed, which gives every head the same size: a new model is built under the
    /// name of such a race, and its data is written over the plain one. Each place can be used once. When anything doesn't fit, the model simply comes with the next start.
    /// </summary>
    internal static class Places
    {
        internal const int Usual = 10; internal static readonly int[] Choices = { 0, 5, 10, 20, 30, 50 };
        /// <summary>OFF: the game reads the skin of a head when it is first shown, but it hands the shape of every head to the graphics card while it starts. A head written into a place later shows its own skin on the plain shape
        /// (found 2026-12-25). Until the shape can be renewed too, there are no places, and a new model comes with the next start. The variable is for tests.</summary>
        internal static bool Live => Environment.GetEnvironmentVariable("FACELAB_LIVE") == "1";
        /// <summary>How many there should be for women, and as many for men. The variable is for tests.</summary>
        internal static int Each => !Live ? 0 : int.TryParse(Environment.GetEnvironmentVariable("FACELAB_PLACES"), out var n) ? n : Paths.Places < 0 ? Usual : Math.Min(Paths.Places, Choices[Choices.Length - 1]);
        internal static readonly object Lock = new object(); internal static string Version = "";
        // measured on a laptop with 48 models, where the game took 42 s to its main menu without places: 4 to 5 starts for 5, 10 and 20 each, 2 for 30 and 50
        internal static string Cost(int each) { if (each == 0) return "Every new model then needs 1 restart."; var (s, gb) = each <= 5 ? (2, "0.3") : each <= 10 ? (4, "0.6") : each <= 20 ? (10, "1.1") : each <= 30 ? (18, "1.7") : (25, "2.8"); return $"Takes about {each * 22} MB on the disk and {gb} GB of memory, and the game starts about {s} seconds later."; }
        internal class Place { public string Race; public bool Female; }
        private static List<Place> _free; private static JObject _filled; private static readonly HashSet<string> _taken = new HashSet<string>(); private static volatile bool _busy;
        private static string Dir => Path.Combine(Paths.Module, "ModuleData", "places"); private static string List => Path.Combine(Dir, "places.json"); internal static string Lists(string race, string what) => Path.Combine(Dir, race + "." + what + ".xml"); private static string Pack(string race) => Path.Combine(Installer.Packs, race + ".tpac");

        private static void Read()
        {
            if (_free != null) return; _free = new List<Place>(); _filled = new JObject();
            try { if (!File.Exists(List)) return; var j = JObject.Parse(File.ReadAllText(List)); _filled = j["filled"] as JObject ?? _filled; if ((string)j["game"] != Version) return; /* an update of the game may have changed its heads: the old places go, new ones are made */ foreach (var p in j["free"]) _free.Add(new Place { Race = (string)p["race"], Female = (bool)p["female"] }); } catch (Exception e) { Setup.Log("places: " + e.Message); }
        }
        private static void Save() { Directory.CreateDirectory(Dir); var j = new JObject { ["game"] = Version, ["free"] = new JArray(_free.Select(p => new JObject { ["race"] = p.Race, ["female"] = p.Female })), ["filled"] = _filled }; File.WriteAllText(List + ".new", j.ToString()); if (File.Exists(List)) File.Delete(List); File.Move(List + ".new", List); }
        private static string Stamp(FileInfo f) => f.Length + " " + f.LastWriteTimeUtc.Ticks;

        /// <summary>The empty places whose files are all there.</summary>
        internal static List<Place> Free() { lock (Lock) { Read(); return _free.Where(p => File.Exists(Pack(p.Race)) && File.Exists(Lists(p.Race, "race")) && File.Exists(Lists(p.Race, "monsters"))).ToList(); } }
        /// <summary>Is the pack in the module this head, written into a place?</summary>
        internal static bool Holds(string race, FileInfo head) { lock (Lock) { Read(); return (string)_filled[race] == Stamp(head); } }

        /// <summary>The name for a new head, or null when no place is left that the running game knows.</summary>
        internal static string Take(bool female) { lock (Lock) { if (!Live) return null; var p = Free().FirstOrDefault(x => x.Female == female && Installer.Loaded.Contains(x.Race) && !_taken.Contains(x.Race)); if (p == null) return null; _taken.Add(p.Race); return p.Race.Substring(8); } }
        /// <summary>How many new models of this sex can still open without a restart.</summary>
        internal static int Left(bool female) { lock (Lock) return Free().Count(x => x.Female == female && Installer.Loaded.Contains(x.Race) && !_taken.Contains(x.Race)); }
        /// <summary>At the start: gives back the places the player no longer wants.</summary>
        internal static void Trim() { lock (Lock) { Read(); var n = 0; foreach (var female in new[] { true, false }) foreach (var p in _free.Where(x => x.Female == female).OrderByDescending(x => Installer.Loaded.Contains(x.Race)).Skip(Each).ToList()) { _free.Remove(p); n++; } if (n > 0) { Save(); Setup.Log($"{n} empty places are no longer wanted"); } } }
        /// <summary>A build that was stopped or failed gives its place back.</summary>
        internal static void GiveBack(string key) { lock (Lock) _taken.Remove("facelab_" + key); }

        /// <summary>Writes a finished head into its place while the game runs. False = it doesn't fit or the game already uses the place.</summary>
        internal static bool Fill(string race, string folder)
        {
            lock (Lock)
            {
                if (!Live) return false; Read(); var p = _free.FirstOrDefault(x => x.Race == race); if (p == null) return false; _free.Remove(p);
                try
                {
                    foreach (var w in new[] { "race", "monsters" }) if (!Same(XElement.Load(Lists(race, w)), XElement.Load(Path.Combine(folder, w + ".xml")))) throw new Exception("its " + w + ".xml is different");
                    var head = new FileInfo(Path.Combine(folder, "head.tpac")); var items = Open(Tpac.Read(head.FullName, true)); var why = Differs(Tpac.Read(Pack(race), false), items); if (why != null) throw new Exception(why);
                    var t = Pack(race) + ".new"; try { Tpac.Write(t, "model_facelab" + race.Substring(8), items); var b = File.ReadAllBytes(t); using (var o = new FileStream(Pack(race), FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { if (o.Length != b.Length) throw new Exception("another size"); o.Write(b, 0, b.Length); o.Flush(true); } } finally { File.Delete(t); }
                    _filled[race] = Stamp(head); Save(); Setup.Log("place " + race + " is filled, no restart needed"); TopUp(); return true;
                }
                catch (Exception e) { Setup.Log("place " + race + " can't be used: " + e.Message); try { Save(); } catch (Exception) { } return false; }
            }
        }
        /// <summary>Forgets places that belong to a head by now, and heads that are gone.</summary>
        internal static void Tidy(ICollection<string> heads)
        {
            lock (Lock)
            {
                Read(); var n = _free.RemoveAll(p => heads.Contains(p.Race)); foreach (var x in _filled.Properties().Where(x => !heads.Contains(x.Name)).ToList()) { x.Remove(); n++; } if (n > 0) Save();
                if (!_busy) foreach (var f in Directory.GetFiles(Installer.Packs, "facelab_*.tpac.new")) File.Delete(f);      // the game closed while a place was being made
                if (Directory.Exists(Dir)) foreach (var f in Directory.GetFiles(Dir, "*.xml")) if (!_free.Any(p => Path.GetFileName(f).StartsWith(p.Race + "."))) File.Delete(f);
            }
        }

        /// <summary>Makes missing places in the background, for the next start of the game.</summary>
        internal static void TopUp()
        {
            if (_busy) return; _busy = true; new Thread(() =>
            {
                try { GamePack game = null; foreach (var female in new[] { true, false }) while (true) { lock (Lock) { Read(); if (Free().Count(p => p.Female == female && !_taken.Contains(p.Race)) >= Each) break; } if (Paths.Free(Installer.Packs) < 1000000000) return; game = game ?? new GamePack(Paths.Game); Make(female, game); } }
                catch (Exception e) { Setup.Log("places: " + e.Message); } finally { _busy = false; }
            }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "FaceLab places" }.Start();
        }
        private static void Make(bool female, GamePack game)
        {
            var race = (female ? "facelab_w_" : "facelab_m_") + Guid.NewGuid().ToString("N").Substring(0, 8); var d = Path.Combine(Path.GetTempPath(), "FaceLab", "place_" + race); Directory.CreateDirectory(d);
            try
            {
                ShareFile.Plain(female, race, game, d); var t = Pack(race) + ".new"; Directory.CreateDirectory(Installer.Packs); Tpac.Write(t, "model_facelab" + race.Substring(8), Open(Tpac.Read(Path.Combine(d, "head.tpac"), true)));
                lock (Lock) { Read(); Directory.CreateDirectory(Dir); foreach (var w in new[] { "race", "monsters" }) File.Copy(Path.Combine(d, w + ".xml"), Lists(race, w), true); File.Move(t, Pack(race)); _free.Add(new Place { Race = race, Female = female }); Save(); }
            }
            finally { try { Directory.Delete(d, true); } catch (Exception) { } }
        }

        /// <summary>The same content. The order of attributes and how an empty tag is written don't matter.</summary>
        internal static bool Same(XElement a, XElement b)
        {
            string at(XElement e) => string.Join("\n", e.Attributes().OrderBy(x => x.Name.ToString(), StringComparer.Ordinal).Select(x => x.Name + "=" + x.Value)); List<XElement> c = a.Elements().ToList(), d = b.Elements().ToList();
            return a.Name == b.Name && at(a) == at(b) && c.Count == d.Count && (c.Count > 0 || a.Value.Trim() == b.Value.Trim()) && c.Zip(d, Same).All(x => x);
        }
        /// <summary>The same pack with nothing compressed, so that its size doesn't depend on what is in it.</summary>
        internal static List<Item> Open(List<Item> items) { foreach (var e in items.SelectMany(i => i.Entries)) { e.Stored = e.Data; e.Size = e.Raw; e.Flag = 0; } return items.OrderBy(x => x.Guid, Bytes.Order).ToList(); }
        /// <summary>The running game keeps the table it read at the start. Null when it also fits the new head, else what is different.</summary>
        internal static string Differs(List<Item> a, List<Item> b)
        {
            if (a.Count != b.Count) return $"{b.Count} parts instead of {a.Count}";
            for (var i = 0; i < a.Count; i++)
            {
                Item x = a[i], y = b[i]; if (x.Name != y.Name || !Bytes.Same(x.Guid, y.Guid) || !Bytes.Same(x.Type, y.Type) || x.Flag != y.Flag || x.Record.Length != y.Record.Length || x.Entries.Count != y.Entries.Count) return "another part: " + y.Name; if (Bytes.Same(x.Type, Tpac.Material) && !Bytes.Same(x.Record, y.Record)) return "another material: " + y.Name;
                for (var k = 0; k < x.Entries.Count; k++) { Entry e = x.Entries[k], f = y.Entries[k]; if (e.Raw != f.Raw || e.Size != f.Size || e.Kind != f.Kind || e.Flag != f.Flag || !Bytes.Same(e.Owner, f.Owner) || !Bytes.Same(e.Type, f.Type)) return $"another size: {y.Name}, piece {k}"; }
            }
            return null;
        }
    }
}
