using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FaceLabClone
{
    /// <summary>The same head with the skin of about 45 and 65, for people who grow old in a campaign. Only when the player asks for it. The game greys the hair and bends the face by itself with age, so only the skin changes (generator\lib\older.py).
    /// The game knows 1 skin for every head, so each age is a head of its own, with an id of its own, in versions\...\older\45 and \65. It belongs to its model: it is never shown or shared, and a campaign only remembers the model.</summary>
    internal static partial class Older
    {
        internal static readonly int[] Ages = { 45, 65 }; private const int From45 = 36, From65 = 55, Unknown = 25;
        private static string Of(Head h) => Path.Combine(h.Folder, "older"); private static string Id(string race, int age) => race + "_a" + age;
        private static bool Whole(string d) => new[] { "head.tpac", "race.xml", "monsters.xml" }.All(x => File.Exists(Path.Combine(d, x)));
        /// <summary>The ages that are worth it: clearly older than the person in the photos.</summary>
        private static int[] For(Face f) => Ages.Where(a => a - (f.Age > 0 ? f.Age : Unknown) >= 10).ToArray();
        internal static bool Has(Head h) => Ages.Any(a => Whole(Path.Combine(Of(h), a.ToString())));
        internal static IEnumerable<Head> Heads(Head h) => Ages.Select(a => new { a, d = Path.Combine(Of(h), a.ToString()) }).Where(x => Whole(x.d)).Select(x => new Head { Of = h.Of, Folder = x.d, Race = Id(h.Race, x.a), Info = h.Info, IsOlder = true });

        /// <summary>Is this the head of the model, at any age?</summary>
        internal static bool Same(string race, string worn) => worn == race || Ages.Any(a => worn == Id(race, a));

        /// <summary>The head of the model itself, without the age.</summary>
        internal static string Model(string race) { foreach (var a in Ages) if (race.EndsWith("_a" + a)) return race.Substring(0, race.Length - ("_a" + a).Length); return race; }

        internal static void Remove(Head h) { var d = Of(h); if (Directory.Exists(d) && Paths.Inside(d, h.Folder)) Directory.Delete(d, true); }
    }
}
