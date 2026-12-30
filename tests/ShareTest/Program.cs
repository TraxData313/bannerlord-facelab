using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace FaceLabClone
{
    internal static class Setup { internal static void Log(string s) => Console.WriteLine("log: " + s); }
    internal static class Neighbours { internal static void Follow(System.Xml.Linq.XElement race) { } }      // the lists of other mods come from the running game
    internal static class Snap { internal static readonly string[] Files = { "in_game_front.png", "in_game_half.png" }; }

    /// <summary>ShareTest take [folder of 1 finished head] [file]  |  ShareTest make [file] [empty folder] [game folder]. The head's folder is versions\version 1 of a model.
    /// With FACELAB_HOME set to a folder of copies also: share [name] [file] [photos steps]  |  backup [file] [photos steps]  |  import [file] [Skip|Replace|Both]  |  list
    /// beards [new file]: the beards that lie closer to the skin.
    /// start [close]: what the mod does with its own folder when the game starts (and closes). The folder is 2 above the program, so copy the program into an empty folder\bin\x first.
    /// held [name]: like start and close, with the head of 1 model changed in between and its old one in use.
    /// hair [head.tpac] [new file]: the head as the game gets it, with hair and beards that follow it.</summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] a)
        {
            var t = Stopwatch.StartNew(); var g = new GamePack(a[0] == "make" && a.Length > 3 ? a[3] : @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord");
            try
            {
                if (a[0] == "hair") { Sharing.Game = g.Game; Console.WriteLine(Hair.Fit(a[1], a[2]) ? "hair fits" : "NOT CHANGED"); }
                else if (a[0] == "beards") Console.WriteLine($"{Beards.Make(g, a[1])} beards in {t.ElapsedMilliseconds} ms");
                else if (a[0] == "start") { Sharing.Game = g.Game; Installer.ReadLoaded(); Installer.Sync(); if (a.Contains("close")) Installer.Sync(true); Console.WriteLine($"loaded {Installer.Loaded.Count}, waiting {Installer.Waiting}, problem: {Installer.Problem ?? "none"}, {t.ElapsedMilliseconds} ms"); }
                else if (a[0] == "held")      // held [name]: the head of a model changes while the game holds its old one open until the very end
                {
                    Sharing.Game = g.Game; Installer.ReadLoaded(); Installer.Sync(); var h = Face.All().First(x => x.Name == a[1]).Head(); var head = Path.Combine(h.Folder, "head.tpac"); var pack = Path.Combine(Installer.Packs, h.Race + ".tpac");
                    var held = File.Open(pack, FileMode.Open, FileAccess.Read, FileShare.Read); File.SetLastWriteTimeUtc(head, DateTime.UtcNow); Installer.Sync(); Console.WriteLine($"waiting {Installer.Waiting}"); Installer.Sync(true); Console.WriteLine($"closing, problem: {Installer.Problem ?? "none"}, new one beside it: {File.Exists(pack + ".new")}"); GC.KeepAlive(held);
                }
                else if (a[0] == "take") { var j = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(a[1], "version.json"))); var woman = Tpac.Read(Path.Combine(a[1], "head.tpac"), false).Any(x => x.Name.EndsWith("_head_f")); ShareFile.Write(a[2], new List<ShareFile.Source> { new ShareFile.Source { Name = "Test", Made = "", Head = a[1], Female = woman } }, false, "Tester", "test", g, null, null, _ => true); Console.WriteLine($"taken apart in {t.ElapsedMilliseconds} ms, {new FileInfo(a[2]).Length / 1000} KB"); }
                else if (new[] { "share", "backup", "import", "list" }.Contains(a[0]))
                {
                    if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FACELAB_HOME"))) { Console.WriteLine("Set FACELAB_HOME to a folder with copies first."); return 1; }
                    Sharing.Game = g.Game; bool Say(string s, float p) => true; bool Has(string w) => a.Skip(1).Contains(w);
                    if (a[0] == "share") Sharing.Share(Face.All().First(x => x.Name == a[1]), a[2], Has("photos"), Has("steps"), Environment.GetEnvironmentVariable("FACELAB_BY") ?? "Tester", "v0.1.0", Say); if (a[0] == "backup") Sharing.BackUp(a[1], Has("photos"), Has("steps"), "v0.1.0", Say);
                    if (a[0] == "import") { var bad = new List<string>(); var l = Sharing.Look(a[1], out var b); foreach (var p in l) { p.Do = (Sharing.Twice)Enum.Parse(typeof(Sharing.Twice), a[2]); if (l.Count < 5) Console.WriteLine($"  in the file: {p.M.Name}, by '{p.M.By}', {p.M.Photos} photos, {p.M.Steps} steps, here: {p.Here?.Name ?? "no"}"); } Console.WriteLine($"  added {Sharing.Import(l, b, Say, bad).Count}, trouble {bad.Count} {string.Join("; ", bad.Take(3))}"); }
                    foreach (var f in Face.All()) { var h = f.Head(); if (a[0] == "list" || a[0] == "import" && Face.All().Count < 8) Console.WriteLine($"  {(f.Female ? "woman" : "man")} {f.Name} | {f.MadeText} | {f.Photos().Count} photos | {h?.Race ?? "no head"} | shared {h?.Text("shared")} by {h?.Text("by")}"); } Console.WriteLine($"{a[0]}: {t.ElapsedMilliseconds} ms"); return 0;
                }
                else { var m = ShareFile.Open(a[1], out _)[0]; ShareFile.Make(m, a[2], a.Length > 4 ? a[4] : m.Race, null, g); Console.WriteLine($"built again in {t.ElapsedMilliseconds} ms"); }
                return 0;
            }
            catch (ShareError e) { Console.WriteLine("REFUSED: " + e.Message); return 2; }
        }
    }
}
