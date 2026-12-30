using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>The built head of a model = versions\&lt;name&gt;\ with head.tpac, race.xml, monsters.xml, version.json and the pictures of every step.</summary>
    public class Head
    {
        public Face Of; public string Folder, Race; public JObject Info; /* the same head with an older skin */ internal bool IsOlder;
        public bool InGame => Installer.Loaded.Contains(Race) && Trouble == "";
        /// <summary>Why the game doesn't get this head, or "".</summary>
        public string Trouble => Installer.Bad.TryGetValue(Folder, out var w) ? w : "";
        public string Text(string k) => (string)Info[k] ?? "";
    }

    /// <summary>One model = faces\female or male\&lt;name&gt;\ with the photos in inputs\.</summary>
    public class Face
    {
        public string Folder; public bool Female;
        // model.json is what the player says about the model. The name is normally the name of the folder, so it is easy to find in Windows; it stands in here only when the folder can't have it (another model has the same name, or the folder is in use).
        // Nothing points to the name: a campaign and the game know a model by the id of its head (the race), and the id here tells apart 2 models with the same head
        private string CardFile => Path.Combine(Folder, "model.json"); private JObject _card; private JObject Card { get { if (_card == null) try { _card = File.Exists(CardFile) ? JObject.Parse(File.ReadAllText(CardFile)) : new JObject(); } catch (Exception) { _card = new JObject(); } return _card; } }
        private void Write(params (string k, string v)[] all) { _card = null; var c = Card; foreach (var x in all) if (string.IsNullOrEmpty(x.v)) c.Remove(x.k); else c[x.k] = x.v; if (c.Count == 0) { File.Delete(CardFile); return; } File.WriteAllText(CardFile + ".new", c.ToString()); File.Delete(CardFile); File.Move(CardFile + ".new", CardFile); }
        public string Name { get { var f = Path.GetFileName(Folder); return (string)Card["folder"] == f && !string.IsNullOrEmpty((string)Card["name"]) ? (string)Card["name"] : f; } }
        public string Id => (string)Card["id"] ?? ""; public string NeedId() { if (Id == "") Write(("id", Guid.NewGuid().ToString("N").Substring(0, 12))); return Id; }
        /// <param name="move">false = the folder is in use, only the name changes</param>
        public void Rename(string name, bool move = true)
        {
            name = name.Trim(); var to = FreeFolder(name, Female, Folder); if (move && !string.Equals(to, Folder, StringComparison.OrdinalIgnoreCase)) try { Directory.Move(Folder, to); Folder = to; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            Named(name);
        }
        private void Named(string name) { var f = Path.GetFileName(Folder); if (f == name) Write(("name", null), ("folder", null)); else Write(("name", name), ("folder", f)); }
        /// <summary>The folder for a model of this name: the name itself, or with a number behind it.</summary>
        internal static string FreeFolder(string name, bool female, string mine = null) { var d = Path.Combine(Paths.Faces, female ? "female" : "male"); var r = Path.Combine(d, name); for (var n = 2; Directory.Exists(r) && !string.Equals(r, mine, StringComparison.OrdinalIgnoreCase); n++) r = Path.Combine(d, $"{name} ({n})"); return r; }
        /// <summary>What came with a model from a file. id: only when nobody here has it.</summary>
        internal void Came(string name, string id) { Named(name); Write(("id", id)); }
        /// <summary>How old the person looks in the photos, as the player says. 0 = not said.</summary>
        public int Age => int.TryParse((string)Card["age"], out var n) && n >= Youngest && n <= Oldest ? n : 0; internal const int Youngest = 18, Oldest = 100;
        /// <summary>Empty takes the age away.</summary>
        internal void SetAge(string s) { if (AgeProblem(s) == null) Write(("age", (s ?? "").Trim())); }
        internal static string AgeProblem(string s) { s = (s ?? "").Trim(); return s == "" || s.Length < 4 && s.All(c => c >= '0' && c <= '9') && int.Parse(s) >= Youngest && int.Parse(s) <= Oldest ? null : $"A number from {Youngest} to {Oldest}, or empty."; }
        /// <summary>The name with the age beside it.</summary>
        public string NameAge => Age == 0 ? Name : $"{Name}, {Age}";
        public string Inputs => Path.Combine(Folder, "inputs"); public string Versions => Path.Combine(Folder, "versions");
        /// <summary>When the model was added, to the minute. Renaming and building keep it, so a model stays at its place in the lists.</summary>
        public DateTime Made { get { try { var t = Directory.GetCreationTime(Folder); return new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0); } catch (Exception) { return DateTime.MinValue; } } }
        public string MadeText => Made.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        public static readonly string[] Pictures = { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };
        public List<string> Photos() { try { return Directory.GetFiles(Inputs).Where(x => Pictures.Contains(Path.GetExtension(x).ToLowerInvariant())).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(); } catch (Exception) { return new List<string>(); } }
        private string CoverFile => Path.Combine(Folder, "picture.txt");
        /// <summary>The photo that stands for the model in the lists: the one the player chose, or the first. "" when there is none. Only its name is kept, and it never goes into a shared file.</summary>
        public string Cover(List<string> photos = null) { photos = photos ?? Photos(); try { if (File.Exists(CoverFile)) { var n = File.ReadAllText(CoverFile).Trim(); var p = photos.FirstOrDefault(x => string.Equals(Path.GetFileName(x), n, StringComparison.OrdinalIgnoreCase)); if (p != null) return p; } } catch (Exception) { } return photos.FirstOrDefault() ?? ""; }
        public void SetCover(string photo) { try { File.WriteAllText(CoverFile, Path.GetFileName(photo)); } catch (Exception) { } }
        /// <summary>The method and the number of photos, as they were written down when the model was built.</summary>
        public string MadeWith(Head h, int photos) { string n(string c) => c + (c == "1" ? " photo" : " photos"); if (h == null) return photos == 0 ? "no photos yet" : "not built yet, " + n(photos.ToString()); var m = h.Text("method"); var c1 = h.Text("photos"); return (m == "" ? "method unknown" : m) + (c1 == "" ? "" : ", " + n(c1)); }
        /// <summary>The finished head, or null. One build makes one model; for another try there is a new model.</summary>
        public Head Head() => Heads().LastOrDefault();
        /// <summary>What is wrong with a folder that was put here by hand, in plain words, or "".</summary>
        public string Trouble()
        {
            try
            {
                if (Heads(out var why).LastOrDefault() is Head h) return h.Trouble; if (why != "") return $"The finished head of {Name} can't be read: {why} Copy the whole folder again, or build it again from the photos.";
                if (Photos().Count == 0 && !Directory.Exists(Versions) && Directory.GetDirectories(Folder).FirstOrDefault(x => Directory.Exists(Path.Combine(x, "versions")) || Directory.Exists(Path.Combine(x, "inputs")) && Path.GetFileName(x) != "inputs") is string d) return $"The character is 1 folder too deep. Move \"{Path.GetFileName(d)}\" out of \"{Path.GetFileName(Folder)}\", right into \"{(Female ? "female" : "male")}\".";
            }
            catch (Exception e) { return $"The folder of {Name} can't be read: {e.Message}"; }
            return "";
        }
        /// <summary>Folders that lie beside female and male, where FaceLab can't know who it is.</summary>
        public static List<string> Astray() { try { return Directory.Exists(Paths.Faces) ? Directory.GetDirectories(Paths.Faces).Select(Path.GetFileName).Where(x => !x.Equals("female", StringComparison.OrdinalIgnoreCase) && !x.Equals("male", StringComparison.OrdinalIgnoreCase)).ToList() : new List<string>(); } catch (Exception) { return new List<string>(); } }
        /// <summary>A copied folder brings the id of the first one along. A campaign tells models apart by it, so the newer folder gives it up.</summary>
        internal static void Twins() { foreach (var g in All().Where(x => x.Id != "").GroupBy(x => x.Id).Where(x => x.Count() > 1)) foreach (var f in g.OrderBy(x => x.Exactly).Skip(1)) try { f.Write(("id", null)); } catch (Exception) { } }
        private DateTime Exactly { get { try { return Directory.GetCreationTimeUtc(Folder); } catch (Exception) { return DateTime.MaxValue; } } }
        private List<Head> Heads() => Heads(out _);
        private List<Head> Heads(out string why)
        {
            why = ""; var r = new List<Head>(); if (!Directory.Exists(Versions)) return r;
            foreach (var d in Directory.GetDirectories(Versions).OrderBy(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase))
                try
                {
                    if (d.EndsWith(".part")) continue; if (new[] { "head.tpac", "race.xml", "monsters.xml", "version.json" }.FirstOrDefault(x => !File.Exists(Path.Combine(d, x))) is string gone) { why = gone + " is missing."; continue; }
                    var j = JObject.Parse(File.ReadAllText(Path.Combine(d, "version.json"))); var race = (string)j["race"]; if (race == null || !race.All(c => c == '_' || c < 128 && char.IsLetterOrDigit(c)) || j["key"] == null) { why = "version.json is damaged."; continue; } r.Add(new Head { Of = this, Folder = d, Race = race, Info = j });
                }
                catch (Exception e) { why = e is Newtonsoft.Json.JsonException ? "version.json is damaged." : e.Message; }
            return r;
        }
        public string NextVersion() { var n = 1; while (Directory.Exists(Path.Combine(Versions, "version " + n))) n++; return "version " + n; }

        /// <summary>Goes into the race of the head, which other mods show: letters and digits of the name, and 8 characters that make it unique.</summary>
        public string Key()
        {
            var s = new string(Name.ToLowerInvariant().Select(c => c < 128 && char.IsLetterOrDigit(c) ? c : '_').ToArray()); while (s.Contains("__")) s = s.Replace("__", "_"); s = s.Trim('_'); if (s.Length > 20) s = s.Substring(0, 20).Trim('_'); return (s == "" ? "face" : s) + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }
        /// <summary>A free name for another try: Alba, Alba v2, Alba v3.</summary>
        public string NextName() { var m = System.Text.RegularExpressions.Regex.Match(Name, @"^(.*?)(?: v(\d{1,4}))?$"); var n = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) + 1 : 2; var all = new HashSet<string>(All().Where(x => x.Female == Female).Select(x => x.Name), StringComparer.OrdinalIgnoreCase); while (all.Contains($"{m.Groups[1].Value} v{n}")) n++; return $"{m.Groups[1].Value} v{n}"; }
        /// <summary>A new model with the same photos and no head yet.</summary>

        /// <summary>Newest first, then by name.</summary>
        public static List<Face> All()
        {
            var r = new List<Face>();
            foreach (var s in new[] { "female", "male" }) { var d = Path.Combine(Paths.Faces, s); if (Directory.Exists(d)) r.AddRange(Directory.GetDirectories(d).Select(x => new Face { Folder = x, Female = s == "female" })); }
            return r.OrderByDescending(x => x.Made).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
        internal const int LongestName = 60;
        /// <summary>Null = the name is fine. 2 models may have the same one.</summary>
        public static string NameProblem(string s)
        {
            s = (s ?? "").Trim(); if (s == "") return "Please type a name."; if (s.Length > LongestName) return $"At most {LongestName} characters."; if (s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || s.EndsWith(".")) return "These characters can't be in a name: \\ / : * ? \" < > |";
            if (new[] { "con", "prn", "aux", "nul" }.Contains(s.ToLowerInvariant())) return "Windows doesn't allow this name."; return null;
        }
        public static Face Create(string name, bool female) { name = name.Trim(); var f = new Face { Folder = FreeFolder(name, female), Female = female }; Directory.CreateDirectory(f.Inputs); f.Named(name); return f; }
    }

    /// <summary>Puts every built head into this module, where the game reads them when it starts.</summary>
    public static class Installer
    {
        /// <summary>The heads the running game knows: the packs that lay in the module when it started. The game reads the packs before our code runs, and the list of races (skins.xml) after it. So a race may only be listed when its pack was already there, or the game crashes at the start.</summary>
        public static HashSet<string> Loaded { get; private set; } = new HashSet<string>();
        private static HashSet<string> _known = new HashSet<string>(); private static string Mark => Data("starting.txt"); private static string _paused;
        public static string Problem { get; private set; }
        private static string Data(string f) => Path.Combine(Paths.Module, "ModuleData", f);
        internal static string Packs => Path.Combine(Paths.Module, "AssetPackages");
        public static void ReadLoaded()
        {
            try { Loaded = new HashSet<string>(Directory.GetFiles(Packs, "facelab_*.tpac").Select(Path.GetFileNameWithoutExtension)); } catch (Exception) { Loaded = new HashSet<string>(); } _known = new HashSet<string>(Loaded);
            // the last start never reached the main menu: leave the faces out once, so that a broken one can't lock the player out of the game
            try { if (File.Exists(Mark)) { File.Delete(Mark); Loaded.Clear(); _paused = "The last start of the game didn't finish, so the faces were left out this time. Restart to use them again. If the game then closes by itself, delete the newest model first."; } } catch (Exception) { }
        }
        internal static void Starting() { try { if (Loaded.Count > 0) File.WriteAllText(Mark, "The game is starting with these faces: " + string.Join(", ", Loaded)); } catch (Exception) { } }
        internal static void Started() { try { File.Delete(Mark); } catch (Exception) { } }
        /// <summary>Heads that are here but can't go into the game: the folder of the head, and why.</summary>
        internal static readonly Dictionary<string, string> Bad = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); private static readonly object _lock = new object();
        /// <summary>1 head for every id. A folder that was copied has the same one twice, which is fine. Of 2 different heads with 1 id, the one the game already has stays.</summary>
        private static List<Head> Built()
        {
            var r = new List<Head>(); foreach (var g in Face.All().OrderBy(x => x.Folder, StringComparer.OrdinalIgnoreCase).Select(x => x.Head()).Where(x => x != null).GroupBy(x => x.Race))
            {
                var pack = new FileInfo(Path.Combine(Packs, g.Key + ".tpac")); FileInfo f(Head h) => new FileInfo(Path.Combine(h.Folder, "head.tpac")); var one = g.FirstOrDefault(h => pack.Exists && Same(f(h), pack)) ?? g.First(); r.Add(one);
                foreach (var h in g) if (h != one && f(h).Length != f(one).Length) Bad[h.Folder] = $"{h.Of.Name} has the same id as {one.Of.Name}, but another head. The game can only have 1 of them. Move the folder of 1 of them somewhere else.";
            }
            return r;
        }
        /// <summary>b in the game was made from a. Before v0.3.1 it was a plain copy, now it is the one with hair that follows (Hair), which says so with its date.</summary>
        private static bool Same(FileInfo a, FileInfo b) => Plain(a, b) || b.LastWriteTimeUtc == Hair.Mark(a);
        private static bool Plain(FileInfo a, FileInfo b) => a.Length == b.Length && a.LastWriteTimeUtc == b.LastWriteTimeUtc;
        private static void Put(FileInfo s, FileInfo t) { var n = t.FullName + ".new"; if (!Hair.Fit(s.FullName, n)) File.Copy(s.FullName, n, true); if (t.Exists) t.Delete(); File.Move(n, t.FullName); }
        /// <summary>While the game closes: a head that was on the screen can still be in use. Then the new one lies beside it, and a helper swaps them as soon as the game is gone, so that 1 restart is enough. True = swapped now.</summary>
        private static bool PutLast(FileInfo s, FileInfo t) { try { Put(s, t); return true; } catch (Exception e) { if (!File.Exists(t.FullName + ".new")) throw; Setup.Log(t.Name + " is swapped after the game has closed: " + e.Message); return false; } }
        private static void SwapLater()
        {
            string q(string x) => "'" + x.Replace("'", "''") + "'";
            var c = $"Wait-Process -Id {System.Diagnostics.Process.GetCurrentProcess().Id} -Timeout 120 -ErrorAction SilentlyContinue; foreach($i in 1..20){{ $l=@(Get-ChildItem -LiteralPath {q(Packs)} -Filter 'facelab_*.new'); if(-not $l){{ break }}; $l | ForEach-Object {{ Move-Item -LiteralPath $_.FullName -Destination $_.FullName.Substring(0,$_.FullName.Length-4) -Force -ErrorAction SilentlyContinue }}; Start-Sleep -Milliseconds 200 }}";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -WindowStyle Hidden -Command \"" + c + "\"") { UseShellExecute = false, CreateNoWindow = true });
        }
        /// <summary>A broken file must never reach the game, which would close at the start. Null = it can be used.</summary>
        private static string Wrong(Head h, XElement race, bool read)
        {
            string mesh(string g) => (string)race.Elements("skin").FirstOrDefault(x => (string)x.Attribute("gender") == g)?.Attribute("face_meta_mesh") ?? ""; bool ours(string x) => x.StartsWith("facelab"); var mine = mesh(h.Of.Female ? "1" : "0"); var name = h.Of.Name;
            if (!ours(mine)) return ours(mesh(h.Of.Female ? "0" : "1")) ? $"{name} is a {(h.Of.Female ? "man" : "woman")}. Move the folder into \"{(h.Of.Female ? "male" : "female")}\"." : $"race.xml of {name} doesn't belong to this head. Copy the whole folder again."; if (!read) return null;
            try { if (Tpac.Read(Path.Combine(h.Folder, "head.tpac"), true).Any(x => x.Name == mine)) return null; return $"head.tpac of {name} is another head than its race.xml says. Copy the whole folder again."; } catch (Exception) { return $"The finished head of {name} is damaged (head.tpac). Copy the whole folder again, or build it again from the photos."; }
        }
        /// <summary>New heads the game will only know after a restart.</summary>
        public static int Waiting { get; private set; } private static bool _ran;

        /// <param name="last">the game is closing: now packs it has read may be replaced too</param>
        public static void Sync(bool last = false)
        {
            Problem = _paused; var all = new List<Head>();
            var later = false; lock (_lock) try
            {
                Bad.Clear(); if (!last) Face.Twins(); Directory.CreateDirectory(Packs); Directory.CreateDirectory(Path.Combine(Paths.Module, "ModuleData")); var skins = new XElement("skins"); var mons = new XElement("Monsters"); var npc = new XElement("NPCCharacters"); var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in Built().SelectMany(x => new[] { x }.Concat(Older.Heads(x))).ToList())
                {
                    try
                    {
                        XElement race; List<XElement> m; try { race = XElement.Load(Path.Combine(h.Folder, "race.xml")); m = XElement.Load(Path.Combine(h.Folder, "monsters.xml")).Elements().ToList(); if ((string)race.Attribute("id") != h.Race || m.Count == 0) throw new System.Xml.XmlException(); } catch (System.Xml.XmlException) { Bad[h.Folder] = $"race.xml or monsters.xml of {h.Of.Name} is damaged. Copy the whole folder again, or build it again from the photos."; continue; }
                        var s = new FileInfo(Path.Combine(h.Folder, "head.tpac")); var t = new FileInfo(Path.Combine(Packs, h.Race + ".tpac")); var other = !t.Exists || !Same(s, t); if (Wrong(h, race, other) is string w) { Bad[h.Folder] = w; continue; }
                        // another head under an id the game has read (a model came back from a file): the running game would mix up both, so it counts as new and comes with the next start
                        if (other && _known.Contains(h.Race)) Loaded.Remove(h.Race); if (other && t.Exists && _known.Contains(h.Race) && _ran && !last) { keep.Add(t.Name); all.Add(h); continue; }
                        if (other || last && Plain(s, t)) { if (!last) Put(s, t); else if (!PutLast(s, t)) { keep.Add(t.Name + ".new"); later = true; } }      // a plain copy from before v0.3.1 is replaced when the game closes. 
                        keep.Add(t.Name); all.Add(h); if (h.InGame) { Neighbours.Follow(race); Beards.Use(race, Packs); skins.Add(race); mons.Add(m); if (!h.IsOlder) npc.Add(Npc(h)); }
                    }
                    catch (Exception e) { Problem = h.Of.Name + ": " + e.Message; }
                }
                if (all.Count > 0 && Beards.Sync(Packs, Sharing.Game, !last && _known.Contains(Beards.Pack))) keep.Add(Beards.Pack + ".tpac");
                Write(Data("skins.xml"), skins); Write(Data("monsters.xml"), mons); Write(Data("facelab_models.xml"), npc);
                foreach (var f in Directory.GetFiles(Packs, "facelab_*.tpac").Concat(Directory.GetFiles(Packs, "facelab_*.tpac.new"))) if (!keep.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch (Exception) { }      // still in use: next time
                if (later) SwapLater();
            }
            catch (UnauthorizedAccessException) { Problem = "Windows doesn't let the game write into its own folder. Start the game once as administrator, or move it out of a protected folder."; }
            catch (Exception e) { Problem = e.Message; }
            Hair.Forget(); Waiting = all.Where(x => !x.InGame).Select(x => x.Of.Folder).Distinct().Count(); _ran = true;
        }
        private static void Write(string f, XElement e) { var t = new XDocument(new XDeclaration("1.0", "utf-8", null), e); var n = t.Declaration + "\r\n" + e + "\r\n"; if (File.Exists(f) && File.ReadAllText(f) == n) return; File.WriteAllText(f, n, new UTF8Encoding(false)); }
        private static XElement Npc(Head h)
        {
            string race = h.Race, name = h.Of.Name; var female = h.Of.Female; var i = h.Info;
            string v(string k, string d) => (string)i[k] ?? d;
            var c = new XElement("NPCCharacter", new XAttribute("id", "model_" + race), new XAttribute("name", "{=!}" + name.Replace("{", "").Replace("}", "")), new XAttribute("default_group", "Infantry"), new XAttribute("age", v("age", "30")), new XAttribute("race", race), new XAttribute("culture", "Culture.empire"), new XAttribute("occupation", "Lord"), new XAttribute("skill_template", "SkillSet.custombattle_commander_1_template_skills"), new XAttribute("is_hero", "true"), new XAttribute("voice", v("voice", "earnest")));
            if (female) c.Add(new XAttribute("is_female", "true"));
            c.Add(new XElement("face", new XElement("BodyProperties", new XAttribute("version", "4"), new XAttribute("age", v("age", "30")), new XAttribute("weight", v("weight", ".35")), new XAttribute("build", v("build", ".35")), new XAttribute("key", v("key", "")))));
            c.Add(new XElement("Equipments", new XElement("EquipmentRoster", new[] { "Body:leather_scale_armor", "Gloves:decorated_imperial_gauntlets", "Leg:decorated_imperial_boots" }.Select(x => x.Split(':')).Select(x => new XElement("equipment", new XAttribute("slot", x[0]), new XAttribute("id", "Item." + x[1])))))); return c;
        }
    }
}
