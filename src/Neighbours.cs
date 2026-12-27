using System.Collections.Generic;
using System.Linq;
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
        private static void Last(List<MbObjectXmlInformation> l) { var own = l.Where(x => x.ModuleName == Me).ToList(); if (own.Count == 0) return; l.RemoveAll(x => x.ModuleName == Me); l.AddRange(own); }
    }
}
