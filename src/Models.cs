using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;
using TaleWorlds.Core;

namespace FaceLabClone
{
    /// <summary>One entry the 3D editor and the campaign can show: a built head, or a look saved on one (Look is set: the slider values).</summary>
    public class Model { public string Id, Label, Head, Name, Folder; public BodyProperties? Look; public bool Built => Id != null; public string Race => Head.Substring("model_".Length); }

    /// <summary>The heads the running game knows, and the looks saved on them.</summary>
    public static class Models
    {
        public static string Folder => Paths.Faces; public static List<Model> All { get; private set; } = new List<Model>();

        public static void Load()
        {
            var all = new List<Model>();
            foreach (var h in Installer.Built().Where(x => x.InGame)) { var id = "model_" + h.Race; var m = new Model { Id = id, Head = id, Name = h.Of.Name, Label = h.Of.Name + " - " + h.Name, Folder = h.Folder }; all.Add(m); all.AddRange(Looks(m)); }
            All = all;
        }

        // a saved look = versions\<head's version> edit <n>\look.xml; it holds only slider values and the name of the head they belong to
        private static IEnumerable<Model> Looks(Model head)
        {
            var v = Path.GetDirectoryName(head.Folder); var b = Path.GetFileName(head.Folder); if (!Directory.Exists(v)) yield break;
            foreach (var d in Directory.GetDirectories(v).OrderBy(x => x.Length).ThenBy(x => x))
            {
                BodyProperties p; try { var f = Path.Combine(d, LookFile); if (!File.Exists(f)) continue; var e = XElement.Load(f); if ((string)e.Attribute("head") != b || !BodyProperties.FromString(e.Element("BodyProperties").ToString(), out p)) continue; } catch (Exception) { continue; }
                var y = p.DynamicProperties; if (y.Age < MinAge) p = new BodyProperties(new DynamicBodyProperties(MinAge, y.Weight, y.Build), p.StaticProperties);
                yield return new Model { Id = head.Id + "/" + Path.GetFileName(d), Head = head.Id, Name = head.Name, Label = head.Name + " - " + (Manage.GivenName(d) ?? Path.GetFileName(d)), Folder = head.Folder, Look = p };
            }
        }

        /// <summary>Writes slider values as a new version beside the head they were made on. Never overwrites anything. Returns the new entry.</summary>
        public static Model SaveLook(string id, BodyProperties p)
        {
            var m = Find(id); var v = Path.GetDirectoryName(m.Folder); var b = Path.GetFileName(m.Folder); var n = 1; while (Directory.Exists(Path.Combine(v, $"{b} edit {n}"))) n++;
            var d = Path.Combine(v, $"{b} edit {n}"); Directory.CreateDirectory(d);
            new XElement("Look", new XAttribute("head", b), XElement.Parse(p.ToString())).Save(Path.Combine(d, LookFile)); Load(); return Find(m.Head + "/" + Path.GetFileName(d));
        }
        public const float MinAge = 20f; private const string LookFile = "look.xml";
        public static Model Find(string id) => id == null ? null : All.FirstOrDefault(x => x.Id == id);

        /// <summary>The slider values of an entry: the saved ones, or those the method chose.</summary>
        public static bool Values(Model m, out BodyProperties p)
        {
            p = default; if (m == null) return false; if (m.Look != null) { p = m.Look.Value; return true; }
            try { var j = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(m.Folder, "version.json"))); return BodyProperties.FromString(new XElement("BodyProperties", new XAttribute("version", "4"), new XAttribute("age", (string)j["age"]), new XAttribute("weight", (string)j["weight"]), new XAttribute("build", (string)j["build"]), new XAttribute("key", (string)j["key"])).ToString(), out p); } catch (Exception) { return false; }
        }

        /// <summary>The character of a built model, or null. Needs a running game (the characters load with it).</summary>
        public static BasicCharacterObject Character(string id) { var m = Find(id); var c = m == null ? null : Game.Current?.ObjectManager.GetObject<BasicCharacterObject>(m.Head); return c == null ? null : new ExactFace(c, m.Look); }

        /// <summary>A character whose face is used exactly as written. The game otherwise shifts every slider a little.</summary>
        private class ExactFace : BasicCharacterObject
        {
            private readonly BodyProperties? _look;
            internal ExactFace(BasicCharacterObject c, BodyProperties? look) { _look = look; FillFrom(c); StringId = c.StringId; typeof(BasicCharacterObject).GetField("_isBasicHero", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(this, true); }
            public override BodyProperties GetBodyProperties(Equipment equipment, int seed = -1) => _look ?? GetBodyPropertiesMin();
        }
    }
}
