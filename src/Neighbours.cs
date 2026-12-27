using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using TaleWorlds.ObjectSystem;

namespace FaceLabClone
{
    /// <summary>FaceLab next to big mods. The game puts the lists of all mods together in load order, and a mod can change or throw out everything that came before it.</summary>
    internal static class Neighbours
    {
        private const string Me = "FaceLabClone";
        /// <summary>Our heads and characters come last, wherever FaceLab stands in the launcher. The game has read which lists there are when our code starts, but not yet the lists.</summary>
        internal static void GoLast() { Last(XmlResource.MbprojXmls); Last(XmlResource.XmlInformationList); }
        private static void Last(List<MbObjectXmlInformation> l) { var own = l.Where(x => x.ModuleName == Me).ToList(); if (own.Count == 0) return; l.RemoveAll(x => x.ModuleName == Me); l.AddRange(own); }
        /// <summary>The human of the running game, with the changes of all other mods. Null: it can't be read.</summary>
        internal static XElement Human()
        {
            var l = XmlResource.MbprojXmls; var own = l.Where(x => x.ModuleName == Me).ToList(); l.RemoveAll(x => x.ModuleName == Me);
            try { return MBObjectManager.ToXDocument(MBObjectManager.GetMergedXmlForNative("soln_skins", out _)).Root.Elements("race").LastOrDefault(x => (string)x.Attribute("id") == "human"); }
            catch (Exception e) { Setup.Log("bodies of other mods: " + e.Message); return null; }
            finally { l.AddRange(own); }
        }
        private static readonly string[] Parts = { "body_meta_mesh", "body_meta_mesh_shoulders", "body_meta_mesh_upperbody", "legs_mesh", "hands_mesh", "body_mesh_suffix", "underwear_bottom_mesh", "underwear_top_mesh" };
        /// <summary>Gives a head the bodies of this human. The head itself stays ours, and underwear is only swapped for other underwear, never for none. Returns what changed.</summary>
        internal static List<string> Follow(XElement race, XElement human)
        {
            var r = new List<string>(); if (human == null) return r;
            foreach (var s in race.Elements("skin"))
            {
                var h = human.Elements("skin").LastOrDefault(x => (string)x.Attribute("name") == (string)s.Attribute("name")); if (h == null) continue;
                foreach (var p in Parts)
                {
                    var n = (string)h.Attribute(p); if (n == null || n == (string)s.Attribute(p) || n == "" && p != "body_mesh_suffix") continue;
                    r.Add($"{(string)s.Attribute("name")} {p} {n}"); s.SetAttributeValue(p, n);
                }
            }
            return r;
        }
    }
}
