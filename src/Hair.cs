using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FaceLabClone
{
    /// <summary>
    /// Makes hair and beards sit on the head. The game bends them with the movement of its face sliders, and never sees a shape that lies in the resting mesh. So hair went to where the game's own head would be, up to 17 mm away:
    /// skin came through short hair, short beards sank in or floated. On the way into the game the shape moves into the slider "eyebump", which is always fully on and moves hair. The face looks exactly the same.
    /// Only the copy in the module is changed, never the player's own file: sharing, backups and everything in the generator keep working with the shape in the resting mesh.
    /// </summary>
    internal static class Hair
    {
        internal const int Always = 59; private static GamePack _game;
        /// <summary>The copy in the game says with its date, 1 second later, that it is done.</summary>
        internal static DateTime Mark(FileInfo head) => head.LastWriteTimeUtc.AddSeconds(1);
        internal static void Forget() => _game = null; internal static GamePack Game(string folder) => _game = _game ?? new GamePack(folder);

        /// <summary>Writes the head for the game. False = this head can't be changed, nothing was written.</summary>
        internal static bool Fit(string from, string to)
        {
            try
            {
                var items = Tpac.Read(from, true); var mine = items.Single(x => Bytes.Same(x.Type, Tpac.Mesh) && (x.Name.EndsWith("_head_f") || x.Name.EndsWith("_head_m"))); var game = Game(Sharing.Game).Get(mine.Name.EndsWith("_f") ? "head_female_a" : "head_male_a", Tpac.Mesh);
                Move(mine, game); byte[] id; using (var f = File.OpenRead(from)) id = Tpac.Take(f, 8, 16); Tpac.Write(to, id, items); Tpac.Read(to, true); File.SetLastWriteTimeUtc(to, Mark(new FileInfo(from))); return true;
            }
            catch (Exception e) { Setup.Log("hair doesn't follow " + Path.GetFileName(to) + ": " + e.Message); try { File.Delete(to); } catch (Exception) { } return false; }
        }

        internal static void Move(Item mine, Item game)
        {
            var a = Shape.Subs(mine.Record, mine.Name); var b = Shape.Subs(game.Record, game.Name).Values.ToDictionary(x => x.Name); var rec = (byte[])mine.Record.Clone(); var done = new Dictionary<string, EditData>();
            for (var i = 0; i < mine.Entries.Count; i++)
            {
                var e = mine.Entries[i]; var o = Bytes.ToHex(e.Owner); if (!Bytes.Same(e.Type, Tpac.Edit) || !a.TryGetValue(o, out var s)) continue; var skin = s.Tags.Contains("face_base_mesh") && !s.Name.Contains(".lod");
                if (!skin && !s.Name.StartsWith(".lod1") && !s.Name.StartsWith(".lod2")) continue;      // the game bends the skin and its first 2 simpler copies (up to about 35 m). Copies 3 to 5 stay as they lie in the file, so they keep the shape
                var g = b[s.Name]; var d = EditData.Read(e.Data); var v = EditData.Read(game.Entries.First(x => Bytes.Same(x.Type, Tpac.Edit) && Bytes.Same(x.Owner, g.Guid)).Data); if (d.Points != v.Points || skin && !d.Times.Any(t => (int)Math.Round(t) == Always)) throw new InvalidDataException("not made from the head of this game");
                d.Rest(v.P, Always); done[o] = d; mine.Entries[i] = Entry.Of(d.Write(), e.Owner, e.Type, e.Kind, e.Flag); Buffer.BlockCopy(game.Record, g.BoxAt, rec, s.BoxAt, 52);
            }
            if (!done.Values.Any(x => x.Times.Length > 0)) throw new InvalidDataException("no skin found");
            for (var i = 0; i < mine.Entries.Count; i++) { var e = mine.Entries[i]; if (Bytes.Same(e.Type, Tpac.Stream) && done.TryGetValue(Bytes.ToHex(e.Owner), out var d)) mine.Entries[i] = Entry.Of(d.Stream(e.Data), e.Owner, e.Type, e.Kind, e.Flag); }
            mine.Record = rec;
        }
    }
}
