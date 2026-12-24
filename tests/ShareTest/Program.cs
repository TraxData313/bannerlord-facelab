using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace FaceLabClone
{
    /// <summary>ShareTest take [folder of 1 finished head] [file]  |  ShareTest make [file] [empty folder] [game folder]. The head's folder is versions\version 1 of a model.</summary>
    internal static class Program
    {
        private static int Main(string[] a)
        {
            var t = Stopwatch.StartNew(); var g = new GamePack(a.Length > 3 ? a[3] : @"C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord");
            try
            {
                if (a[0] == "take") { var j = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(a[1], "version.json"))); var woman = Tpac.Read(Path.Combine(a[1], "head.tpac"), false).Any(x => x.Name.EndsWith("_head_f")); ShareFile.Write(a[2], new List<ShareFile.Source> { new ShareFile.Source { Name = "Test", Made = "", Head = a[1], Female = woman } }, false, "Tester", "test", g, null, null, _ => true); Console.WriteLine($"taken apart in {t.ElapsedMilliseconds} ms, {new FileInfo(a[2]).Length / 1000} KB"); }
                else { var m = ShareFile.Open(a[1], out _)[0]; ShareFile.Make(m, a[2], a.Length > 4 ? a[4] : m.Race, null, g); Console.WriteLine($"built again in {t.ElapsedMilliseconds} ms"); }
                return 0;
            }
            catch (ShareError e) { Console.WriteLine("REFUSED: " + e.Message); return 2; }
        }
    }
}
