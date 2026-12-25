using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>
    /// The second way to every file FaceLab downloads (generator/spare.json): copies on our own release page, or files the player puts into the folder "by hand" of the downloads.
    /// Used only when the maker's own address fails. Every file is checked against its sha256, wherever it comes from.
    /// </summary>
    internal static class Spare
    {
        internal class Item { public string Name, Sha, Group, Url; public long Size; public List<string> Parts; }
        internal static string ByHand => Path.Combine(Paths.Downloads, "by hand");
        private static JObject _j; private static JObject J => _j ?? (_j = JObject.Parse(File.ReadAllText(Path.Combine(Paths.Generator, "spare.json"))));
        /// <summary>For tests: FACELAB_SPARE is the address of tools/spare_server.py. With it all makers count as gone.</summary>
        internal static readonly string Test = Environment.GetEnvironmentVariable("FACELAB_SPARE") ?? "";
        internal static List<string> Homes => Test == "" ? J["homes"].Select(x => (string)x).ToList() : new List<string> { Test };
        internal static List<Item> All => J["files"].Select(x => new Item { Name = (string)x["name"], Sha = (string)x["sha256"], Size = (long)x["size"], Group = (string)x["group"] ?? "", Url = (string)x["url"], Parts = (x["parts"] as JArray)?.Select(p => (string)p).ToList() ?? new List<string> { (string)x["name"] } }).ToList();
        internal static Item Of(string name) => All.FirstOrDefault(x => x.Name == name);
        /// <summary>The file in the folder "by hand", whole or in parts, or null.</summary>
        internal static List<string> Put(Item i)
        {
            var whole = Path.Combine(ByHand, i.Name); if (File.Exists(whole) && new FileInfo(whole).Length == i.Size) return new List<string> { whole };
            var p = i.Parts.Select(x => Path.Combine(ByHand, x)).ToList(); return p.All(File.Exists) && p.Sum(x => new FileInfo(x).Length) == i.Size ? p : null;
        }
    }
}
