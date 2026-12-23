using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>One built head of a person = versions\&lt;name&gt;\ with head.tpac, race.xml, monsters.xml, version.json and the pictures of every step.</summary>
    public class Head
    {
        public Face Of; public string Folder, Race; public JObject Info; public string Name => Manage.GivenName(Folder) ?? Path.GetFileName(Folder);
        public bool InGame => Installer.Loaded.Contains(Race);
        public string Text(string k) => (string)Info[k] ?? "";
    }

    /// <summary>One person = faces\female or male\&lt;name&gt;\ with the photos in inputs\.</summary>
    public class Face
    {
        public string Folder; public bool Female; public string Name => Path.GetFileName(Folder); public string Inputs => Path.Combine(Folder, "inputs"); public string Versions => Path.Combine(Folder, "versions");
        public static readonly string[] Pictures = { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };
        public List<string> Photos() { try { return Directory.GetFiles(Inputs).Where(x => Pictures.Contains(Path.GetExtension(x).ToLowerInvariant())).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(); } catch (Exception) { return new List<string>(); } }
        public List<Head> Heads()
        {
            var r = new List<Head>(); if (!Directory.Exists(Versions)) return r;
            foreach (var d in Directory.GetDirectories(Versions).OrderBy(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase))
                try
                {
                    if (d.EndsWith(".part") || new[] { "head.tpac", "race.xml", "monsters.xml", "version.json" }.Any(x => !File.Exists(Path.Combine(d, x)))) continue;
                    var j = JObject.Parse(File.ReadAllText(Path.Combine(d, "version.json"))); var race = (string)j["race"]; if (race == null || !race.All(c => c == '_' || c < 128 && char.IsLetterOrDigit(c)) || j["key"] == null) continue; r.Add(new Head { Of = this, Folder = d, Race = race, Info = j });
                }
                catch (Exception) { }
            return r;
        }
        public string NextVersion() { var n = 1; while (Directory.Exists(Path.Combine(Versions, "version " + n))) n++; return "version " + n; }

        public static List<Face> All()
        {
            var r = new List<Face>();
            foreach (var s in new[] { "female", "male" }) { var d = Path.Combine(Paths.Faces, s); if (Directory.Exists(d)) r.AddRange(Directory.GetDirectories(d).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Select(x => new Face { Folder = x, Female = s == "female" })); }
            return r;
        }
        public static string NameProblem(string s, bool female)
        {
            s = (s ?? "").Trim(); if (s == "") return "Please type a name."; if (s.Length > 40) return "At most 40 characters."; if (s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || s.EndsWith(".")) return "These characters can't be in a name: \\ / : * ? \" < > |";
            if (new[] { "con", "prn", "aux", "nul" }.Contains(s.ToLowerInvariant())) return "Windows doesn't allow this name."; return Directory.Exists(Path.Combine(Paths.Faces, female ? "female" : "male", s)) ? "This name is already there." : null;
        }
        public static Face Create(string name, bool female) { var f = new Face { Folder = Path.Combine(Paths.Faces, female ? "female" : "male", name.Trim()), Female = female }; Directory.CreateDirectory(f.Inputs); return f; }
    }

    /// <summary>Puts every built head into this module, where the game reads them when it starts.</summary>
    public static class Installer
    {
        /// <summary>The heads the running game knows: the packs that lay in the module when it started. The game reads the packs before our code runs, and the list of races (skins.xml) after it. So a race may only be listed when its pack was already there, or the game crashes at the start.</summary>
        public static HashSet<string> Loaded { get; private set; } = new HashSet<string>();
        private static string Mark => Data("starting.txt"); private static string _paused;
        public static string Problem { get; private set; }
        private static string Data(string f) => Path.Combine(Paths.Module, "ModuleData", f);
        internal static string Packs => Path.Combine(Paths.Module, "AssetPackages");
        public static void ReadLoaded()
        {
            try { Loaded = new HashSet<string>(Directory.GetFiles(Packs, "facelab_*.tpac").Select(Path.GetFileNameWithoutExtension)); } catch (Exception) { Loaded = new HashSet<string>(); }
            // the last start never reached the main menu: leave the faces out once, so that a broken one can't lock the player out of the game
            try { if (File.Exists(Mark)) { File.Delete(Mark); Loaded.Clear(); _paused = "The last start of the game didn't finish, so the faces were left out this time. Restart to use them again. If the game then closes by itself, delete the newest version first."; } } catch (Exception) { }
        }
        internal static void Starting() { try { if (Loaded.Count > 0) File.WriteAllText(Mark, "The game is starting with these faces: " + string.Join(", ", Loaded)); } catch (Exception) { } }
        internal static void Started() { try { File.Delete(Mark); } catch (Exception) { } }
        public static List<Head> Built() { var seen = new HashSet<string>(); return Face.All().SelectMany(x => x.Heads()).Where(x => seen.Add(x.Race)).ToList(); }
        /// <summary>New heads the game will only know after a restart.</summary>
        public static int Waiting { get; private set; }

        public static void Sync()
        {
            Problem = _paused; var all = new List<Head>();
            try
            {
                Directory.CreateDirectory(Packs); Directory.CreateDirectory(Path.Combine(Paths.Module, "ModuleData")); var skins = new XElement("skins"); var mons = new XElement("Monsters"); var npc = new XElement("NPCCharacters"); var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in Built())
                {
                    try
                    {
                        var race = XElement.Load(Path.Combine(h.Folder, "race.xml")); var m = XElement.Load(Path.Combine(h.Folder, "monsters.xml")).Elements().ToList(); if ((string)race.Attribute("id") != h.Race || m.Count == 0) continue;
                        var s = new FileInfo(Path.Combine(h.Folder, "head.tpac")); var t = new FileInfo(Path.Combine(Packs, h.Race + ".tpac")); if (!t.Exists || t.Length != s.Length || t.LastWriteTimeUtc != s.LastWriteTimeUtc) { File.Copy(s.FullName, t.FullName + ".new", true); if (t.Exists) t.Delete(); File.Move(t.FullName + ".new", t.FullName); }
                        keep.Add(t.Name); all.Add(h); if (h.InGame) { skins.Add(race); mons.Add(m); npc.Add(Npc(h)); }
                    }
                    catch (Exception e) { Problem = h.Of.Name + ": " + e.Message; }
                }
                Write(Data("skins.xml"), skins); Write(Data("monsters.xml"), mons); Write(Data("facelab_models.xml"), npc);
                foreach (var f in Directory.GetFiles(Packs, "facelab_*.tpac")) if (!keep.Contains(Path.GetFileName(f))) try { File.Delete(f); } catch (Exception) { }      // still in use: next time
            }
            catch (UnauthorizedAccessException) { Problem = "Windows doesn't let the game write into its own folder. Start the game once as administrator, or move it out of a protected folder."; }
            catch (Exception e) { Problem = e.Message; }
            Waiting = all.Count(x => !x.InGame);
        }
        private static void Write(string f, XElement e) { var t = new XDocument(new XDeclaration("1.0", "utf-8", null), e); var n = t.Declaration + "\r\n" + e + "\r\n"; if (File.Exists(f) && File.ReadAllText(f) == n) return; File.WriteAllText(f, n, new UTF8Encoding(false)); }
        private static XElement Npc(Head h)
        {
            var i = h.Info; string v(string k, string d) => (string)i[k] ?? d;
            var c = new XElement("NPCCharacter", new XAttribute("id", "model_" + h.Race), new XAttribute("name", "{=!}" + h.Of.Name.Replace("{", "").Replace("}", "")), new XAttribute("default_group", "Infantry"), new XAttribute("age", v("age", "30")), new XAttribute("race", h.Race), new XAttribute("culture", "Culture.empire"), new XAttribute("occupation", "Lord"), new XAttribute("skill_template", "SkillSet.custombattle_commander_1_template_skills"), new XAttribute("is_hero", "true"), new XAttribute("voice", v("voice", "earnest")));
            if (h.Of.Female) c.Add(new XAttribute("is_female", "true"));
            c.Add(new XElement("face", new XElement("BodyProperties", new XAttribute("version", "4"), new XAttribute("age", v("age", "30")), new XAttribute("weight", v("weight", ".35")), new XAttribute("build", v("build", ".35")), new XAttribute("key", v("key", "")))));
            c.Add(new XElement("Equipments", new XElement("EquipmentRoster", new[] { "Body:leather_scale_armor", "Gloves:decorated_imperial_gauntlets", "Leg:decorated_imperial_boots" }.Select(x => x.Split(':')).Select(x => new XElement("equipment", new XAttribute("slot", x[0]), new XAttribute("id", "Item." + x[1])))))); return c;
        }
    }
}
