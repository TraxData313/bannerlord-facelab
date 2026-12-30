using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using TaleWorlds.Core;

namespace FaceLabClone
{
    /// <summary>A finished model the running game knows = the whole character: head and skin from the photos, and the final appearance (hair, beard, body, height, age, voice, face sliders).</summary>
    public class Model
    {
        public Face Face; public Head Head; public string Id => Face.Folder; public string Label => Face.Name; public string Race => Head.Race; public bool Female => Face.Female; public string Folder => Head.Folder;
        /// <summary>The final appearance, or null while there is none.</summary>
        public BodyProperties? Look;
    }

    /// <summary>The finished models the running game knows.</summary>
    public static class Models
    {
        public const float MinAge = 20f; private const string LookFile = "look.xml"; public static List<Model> All { get; private set; } = new List<Model>();
        public static void Load() { All = Face.All().Select(f => new Model { Face = f, Head = f.Head() }).Where(m => m.Head != null && m.Head.InGame).ToList(); foreach (var m in All) m.Look = ReadLook(m.Folder); }
        public static Model Find(string id) => id == null ? null : All.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));

        private static BodyProperties? ReadLook(string folder) { try { var f = Path.Combine(folder, LookFile); if (File.Exists(f) && BodyProperties.FromString(XElement.Load(f).Element("BodyProperties").ToString(), out var p)) return Grown(p); } catch (Exception) { } return null; }
        // below this age the game swaps in its own child heads
        internal static BodyProperties Grown(BodyProperties p) { var y = p.DynamicProperties; return y.Age >= MinAge ? p : new BodyProperties(new DynamicBodyProperties(MinAge, y.Weight, y.Build), p.StaticProperties); }

        // The age. Methods write the same number into every head, so a saved look with that number means: the player never chose an age. Then the model shows the age of the person in the photos, and somebody in a campaign keeps their own.
        private static float Made(Model m) => float.TryParse(m.Head.Text("age"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 30f;
        internal static BodyProperties Aged(BodyProperties p, float age) { var y = p.DynamicProperties; return new BodyProperties(new DynamicBodyProperties(age, y.Weight, y.Build), p.StaticProperties); }
        /// <summary>Did the player choose an age in the final appearance?</summary>
        internal static bool OwnAge(Model m) => m.Look != null && Math.Abs(m.Look.Value.Age - Made(m)) > .005f;
        /// <summary>What a look is saved as. at: the age it opened with. If that wasn't touched, the model keeps the age it has.</summary>
        internal static BodyProperties ToSave(Model m, BodyProperties p, float at, bool fresh) => Math.Abs(p.Age - at) < .05f ? Aged(p, OwnAge(m) && !fresh ? m.Look.Value.Age : Made(m)) : Math.Abs(p.Age - Made(m)) <= .005f ? Aged(p, Made(m) + .01f) : p;

        /// <summary>Saves the final appearance into the model. The look before stays beside it as look.xml.before.</summary>
        public static void SaveLook(string folder, BodyProperties p)
        {
            var f = Path.Combine(folder, LookFile); new XElement("Look", XElement.Parse(Grown(p).ToString())).Save(f + ".new"); if (File.Exists(f)) File.Replace(f + ".new", f, f + ".before"); else File.Move(f + ".new", f); Load();
        }

        /// <summary>The whole look of a model: the saved final appearance, or what the method chose.</summary>
        public static bool Values(Model m, out BodyProperties p, bool generated = false)
        {
            p = default; if (m == null) return false; var age = OwnAge(m) && !generated ? m.Look.Value.Age : m.Face.Age > 0 ? m.Face.Age : Made(m); if (m.Look != null && !generated) { p = Grown(Aged(m.Look.Value, age)); return true; }
            try { var j = JObject.Parse(File.ReadAllText(Path.Combine(m.Folder, "version.json"))); return BodyProperties.FromString(new XElement("BodyProperties", new XAttribute("version", "4"), new XAttribute("age", (string)j["age"]), new XAttribute("weight", (string)j["weight"]), new XAttribute("build", (string)j["build"]), new XAttribute("key", (string)j["key"])).ToString(), out p) && (p = Grown(Aged(p, age))).Age > 0; } catch (Exception) { return false; }
        }

        /// <summary>A copy of a finished model under a new name, with its own final appearance. Both use the same head.</summary>
        public static Face Copy(Model m, string name, BodyProperties p)
        {
            var f = Face.Create(name, m.Female); var to = Path.Combine(f.Versions, Path.GetFileName(m.Folder)); foreach (var x in m.Face.Photos()) File.Copy(x, Path.Combine(f.Inputs, Path.GetFileName(x)));
            foreach (var x in Directory.GetFiles(m.Folder, "*", SearchOption.AllDirectories)) { if (Path.GetFileName(x).StartsWith(LookFile) || Snap.Files.Contains(Path.GetFileName(x))) continue; var t = to + x.Substring(m.Folder.Length); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(x, t); }
            if (m.Face.Cover() != "") f.SetCover(m.Face.Cover()); if (m.Face.Age > 0) f.SetAge(m.Face.Age.ToString()); SaveLook(to, p); return f;
        }

        /// <summary>The character for the game's face screen, dressed like c. What the screen's Done button writes goes to save.</summary>
        internal static BasicCharacterObject Character(Model m, BasicCharacterObject c, BodyProperties p, Action<BodyProperties> save) => c == null ? null : new ExactFace(c, m, p, save);

        // the game otherwise shifts every slider a little: here the look is used exactly as written
        private class ExactFace : BasicCharacterObject
        {
            private readonly BodyProperties _look; private readonly Action<BodyProperties> _save;
            internal ExactFace(BasicCharacterObject c, Model m, BodyProperties look, Action<BodyProperties> save)
            {
                FillFrom(c); _look = look; _save = save; StringId = c.StringId; Race = Math.Max(0, Foreign.Race(m.Race)); IsFemale = m.Female; Age = look.Age; typeof(BasicCharacterObject).GetField("_isBasicHero", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(this, true);
            }
            public override BodyProperties GetBodyProperties(Equipment equipment, int seed = -1) => _look;
            public override BodyProperties GetBodyPropertiesMin(bool returnBaseValue = false) => _look;
            public override BodyProperties GetBodyPropertiesMax(bool returnBaseValue = false) => _look;
            public override void UpdatePlayerCharacterBodyProperties(BodyProperties properties, int race, bool isFemale) => _save(properties);
        }
    }
}
