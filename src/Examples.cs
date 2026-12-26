using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>
    /// The finished models that come with FaceLab (folder examples, 1 .facelab file each, with photos and the pictures of the steps), so that a new player sees how a model comes to be before downloading anything.
    /// Each is added once, through the same import as a shared model: the head is built from the player's own game. The settings remember it, so a deleted example never comes back, and an update only brings new ones.
    /// </summary>
    internal static class Examples
    {
        internal const string Text = "An example that comes with FaceLab. An AI tool made its photos, they show nobody real. ";
        private static bool _tried, _adding;
        internal static bool Is(Head h) => (bool?)h?.Info["example"] == true;
        internal static void Start()
        {
            if (_tried || Work.Running) return; _tried = true; var d = Path.Combine(Paths.Module, "examples"); if (!Directory.Exists(d)) return;
            var had = Paths.Examples; var todo = Directory.GetFiles(d, "*.facelab").Where(f => !had.Contains(Path.GetFileNameWithoutExtension(f))).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(); if (todo.Count == 0) return;
            _adding = true; Work.Start("Adding the example models", () =>
            {
                var done = new List<string>(); foreach (var f in todo)
                    try
                    {
                        var l = Sharing.Look(f, out _); foreach (var p in l) p.Do = Sharing.Twice.Skip;      // one that is here already, from a backup, stays as it is
                        foreach (var to in Sharing.Import(l, false, Work.Say, new List<string>())) { var v = Path.Combine(to, "versions", "version 1", "version.json"); var j = JObject.Parse(File.ReadAllText(v)); j["example"] = true; File.WriteAllText(v, j.ToString());
                            // the pictures from the game lie beside the file, so Outputs has something to show before the restart
                            for (var i = 0; i < Snap.Files.Length; i++) { var p = f.Substring(0, f.Length - 8) + (i == 0 ? "_front.jpg" : "_half.jpg"); if (File.Exists(p)) Thumbs.Convert(p, Path.Combine(Path.GetDirectoryName(v), Snap.Files[i]), 0); } }
                        done.Add(Path.GetFileNameWithoutExtension(f));
                    }
                    catch (Exception e) { Setup.Log("example " + Path.GetFileName(f) + ": " + e.Message); }      // tried again at the next start
                return () => { _adding = false; if (done.Count == 0) return; Paths.Examples = Paths.Examples.Union(done).ToList(); Installer.Sync(); Models.Load(); Setup.Log("examples added: " + string.Join(", ", done)); };
            }, e => { _adding = false; Setup.Log("examples: " + e); });
        }
        /// <summary>Our own screen ends its work by itself. Outside of it, this does.</summary>
        internal static void Tick() { if (_adding) Work.Tick(); }
    }
}
