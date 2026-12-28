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
        /// <summary>Our heads and characters come last, wherever FaceLab stands in the launcher. The game has read which lists there are when our code starts, but not yet the lists.
        /// Our heads keep the bodies and the underwear of the game itself. That is on purpose: FaceLab makes faces of real people, and body mods can be nude.</summary>
        internal static void GoLast() { Last(XmlResource.MbprojXmls); Last(XmlResource.XmlInformationList); }
        /// <summary>The hairstyles, beards and markings a normal person can have right now, from the game, War Sails and every other mod that is on. Read at every start, so our heads follow when a mod comes or goes.
        /// Only these 3 lists: bodies and underwear stay the game's own.</summary>
        internal static readonly string[] Shared = { "hair_meshes", "beard_meshes", "tattoo_materials" };
        private static XElement _people; private static bool _asked;
        /// <summary>If the lists of the other mods can't be read, our heads keep the ones of the game.</summary>
        internal static void Follow(XElement race)
        {
            try
            {
                if (!_asked) { _asked = true; var t = System.Diagnostics.Stopwatch.StartNew(); _people = People(); Setup.Log("hair, beards and markings: " + string.Join(", ", _people.Elements("race").Where(x => (string)x.Attribute("id") == "human").Elements("skin").Where(x => (string)x.Attribute("name") == "man" || (string)x.Attribute("name") == "woman").Select(x => (string)x.Attribute("name") + " " + string.Join("+", Shared.Select(n => x.Elements(n).Elements().Count())))) + $", read in {t.ElapsedMilliseconds} ms"); }
                if (_people != null) Follow(race, _people);
            }
            catch (Exception e) { _people = null; Setup.Log("hair, beards and markings of other mods: " + e); }
        }
        private static XElement People()
        {
            var l = XmlResource.MbprojXmls; var own = l.Where(x => x.ModuleName == Me).ToList(); l.RemoveAll(x => x.ModuleName == Me);
            try { return MBObjectManager.ToXDocument(MBObjectManager.GetMergedXmlForNative("soln_skins", out _)).Root; } finally { l.AddRange(own); }
        }
        /// <summary>Gives a race of ours the lists of the normal people. New entries come after the ones it has, so a saved hairstyle keeps its number.</summary>
        internal static int Follow(XElement race, XElement people)
        {
            var add = 0; var human = people.Elements("race").Where(x => (string)x.Attribute("id") == "human").Elements("skin").ToList();
            foreach (var s in race.Elements("skin")) foreach (var name in Shared)
            {
                var from = human.Where(x => (string)x.Attribute("name") == (string)s.Attribute("name")).Elements(name).ToList(); var mine = s.Element(name); if (from.Count == 0 || mine == null) continue;
                var all = new XElement(from[0]); foreach (var more in from.Skip(1)) foreach (var x in more.Elements()) if (!all.Elements().Any(y => XNode.DeepEquals(x, y))) all.Add(x);
                add += all.Elements().Count() - mine.Elements().Count(); mine.ReplaceWith(all);
            }
            return add;
        }
        private static void Last(List<MbObjectXmlInformation> l) { var own = l.Where(x => x.ModuleName == Me).ToList(); if (own.Count == 0) return; l.RemoveAll(x => x.ModuleName == Me); l.AddRange(own); }
    }
}
