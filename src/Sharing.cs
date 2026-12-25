using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>1 piece of work beside the game: writing or reading a shared file. The end comes back on the game's own thread through Tick.</summary>
    internal static class Work
    {
        private static volatile Action _end; private static volatile bool _running, _stop; private static volatile string _text = ""; private static volatile float _part;
        internal static bool Running => _running; internal static string Text => _text; internal static float Part => _part; internal static void Stop() { _stop = true; _text = "Stopping..."; }
        /// <summary>Says how far it is. False = the player pressed Stop.</summary>
        internal static bool Say(string text, float part) { if (!_stop) { _text = text; _part = part; } return !_stop; }
        /// <param name="work">runs beside the game and returns what to do afterwards</param>
        internal static void Start(string text, Func<Action> work, Action<string> failed)
        {
            if (_running) return; _running = true; _stop = false; _text = text; _part = 0;
            var t = new Thread(() => { Action a; try { a = work(); } catch (ShareError e) { a = () => failed(e.Message); } catch (Exception e) { Setup.Log("sharing: " + e); a = () => failed(e.Message); } _end = a; }) { IsBackground = true, Name = "FaceLab sharing" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        internal static void Tick() { var a = _end; if (a == null) return; _end = null; _running = false; a(); }
    }

    /// <summary>Models into .facelab files and back into the list of models. The file itself is in ShareFile.</summary>
    internal static class Sharing
    {
        internal static string Game = Paths.Game; private static string Temp => Path.Combine(Paths.Mine, "importing");
        internal enum Twice { Skip, Replace, Both }
        /// <summary>A model of a file, and the one that is here already and is the same person's model, or null.</summary>
        internal class Plan { public SharedModel M; public Face Here; public Twice Do; }

        // ---- out
        /// <summary>A picture of the model alone. Most pictures of the steps also show a photo, and that must not get into a file without the player knowing. "From the front" is the finished head, "From the file" what came with a shared model.</summary>
        internal static string PictureOf(Head h)
        {
            var f = Path.Combine(h.Folder, "in_game_front.png"); if (File.Exists(f)) return f;
            try { var s = Path.Combine(h.Folder, "stages.json"); return !File.Exists(s) ? null : JArray.Parse(File.ReadAllText(s)).Reverse().SelectMany(x => x["pictures"] as JArray ?? new JArray()).Where(x => ((string)x["caption"] ?? "").StartsWith("From the f", StringComparison.Ordinal)).Select(x => Path.GetFullPath(Path.Combine(h.Folder, (string)x["file"] ?? ""))).FirstOrDefault(x => Paths.Inside(x, h.Folder) && File.Exists(x)); } catch (Exception) { return null; }
        }
        private static ShareFile.Source Of(Face f, bool photos, bool steps, bool backup, bool note = true) { var h = f.Head(); return new ShareFile.Source { Note = note ? f.Note : "", Id = backup ? f.Id : "", Name = f.Name, Female = f.Female, Made = backup ? f.MadeText : "", Cover = backup && photos ? f.Cover() : "", Head = h?.Folder, Picture = h == null ? null : PictureOf(h), Photos = photos ? f.Photos() : new List<string>(), Steps = steps }; }
        internal static void Share(Face f, string file, bool photos, bool steps, bool note, string by, string version, Func<string, float, bool> say) => ShareFile.Write(file, new List<ShareFile.Source> { Of(f, photos, steps, false, note) }, false, by, version, new GamePack(Game), p => Jpeg(p, 0, 92), Preview, _ => say($"Writing {f.Name}...", .3f));
        /// <summary>All models in 1 file. Models without a head only have their photos, so they are left out when the photos are.</summary>
        internal static int BackUp(string file, bool photos, bool steps, string version, Func<string, float, bool> say) { var all = Face.All().Select(f => Of(f, photos, steps, true)).Where(x => x.Head != null || x.Photos.Count > 0).ToList(); if (all.Count == 0) throw new ShareError("There is no model yet."); ShareFile.Write(file, all, true, "", version, new GamePack(Game), null, Preview, n => say($"{n + 1} of {all.Count}: {all[n].Name}", n / (float)all.Count)); return all.Count; }
        private static byte[] Preview(string f) { try { return Jpeg(f, 640, 88); } catch (Exception) { return null; } }
        /// <summary>A new picture from the old one: upright, and without place, date and camera.</summary>
        private static byte[] Jpeg(string f, int side, int quality) { var e = new JpegBitmapEncoder { QualityLevel = quality }; e.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(Thumbs.Load(f, side), PixelFormats.Bgr24, null, 0))); var m = new MemoryStream(); e.Save(m); return m.ToArray(); }

        // ---- in
        internal static List<Plan> Look(string file, out bool backup)
        {
            var l = ShareFile.Open(file, out var b); backup = b; var all = Face.All().Select(f => new { F = f, Race = f.Head()?.Race, From = f.Head()?.Text("shared_race") ?? "" }).ToList();
            return l.Select(m => { bool Named(Face f) => f.Name.Equals(m.Name, StringComparison.OrdinalIgnoreCase); var x = all.Where(a => a.F.Female == m.Female); var t = !m.HasHead ? x.FirstOrDefault(a => Named(a.F)) : x.FirstOrDefault(a => a.Race == m.Race && Named(a.F)) ?? (b ? null : x.FirstOrDefault(a => a.Race == m.Race || a.From == m.Race)); return new Plan { M = m, Here = t?.F }; }).ToList();
        }
        /// <summary>The picture of a shared model as a file the screen can show, or null.</summary>
        internal static string PreviewFile(SharedModel m) { try { var b = ShareFile.Preview(m); if (b == null) return null; var d = Path.Combine(Path.GetTempPath(), "FaceLab"); Directory.CreateDirectory(d); var f = Path.Combine(d, "shared_" + Guid.NewGuid().ToString("N") + ".jpg"); File.WriteAllBytes(f, b); if (!Fits(f)) return null; Thumbs.Convert(f, f + ".png", 640); File.Delete(f); return f + ".png"; } catch (Exception) { return null; } }
        // a small file can hold a picture so big that opening it fills the memory
        private static bool Fits(string f) { try { using (var s = File.OpenRead(f)) { var p = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0]; return (long)p.PixelWidth * p.PixelHeight <= 150000000; } } catch (Exception) { return false; } }

        /// <summary>Adds the models. Each is built completely in a folder of its own first, so a file that breaks off leaves nothing half done. Returns the folders of the new ones.</summary>
        internal static List<string> Import(List<Plan> plans, bool backup, Func<string, float, bool> say, List<string> trouble)
        {
            var r = new List<string>(); var todo = plans.Where(p => p.Here == null || p.Do != Twice.Skip).ToList(); if (todo.Count == 0) return r; if (Paths.Free(Paths.Mine) < 50000000 + 20000000L * todo.Count + 2 * new FileInfo(todo[0].M.Path).Length) throw new ShareError("There is not enough free space on " + Path.GetPathRoot(Paths.Mine) + " for this."); var game = new GamePack(Game);
            try
            {
                Clean(); for (var i = 0; i < todo.Count; i++)
                {
                    if (!say(todo.Count == 1 ? $"Building the head of {todo[i].M.Name} from your game..." : $"{i + 1} of {todo.Count}: {todo[i].M.Name}", todo.Count == 1 ? .3f : i / (float)todo.Count)) throw new ShareError(r.Count == 0 ? "Stopped. Nothing was added." : $"Stopped. {r.Count} model{(r.Count == 1 ? " is" : "s are")} added.");
                    try { r.Add(One(todo[i], backup, game)); } catch (ShareError e) when (backup) { trouble.Add(todo[i].M.Name + ": " + e.Message); } catch (Exception e) when (backup && (e is IOException || e is UnauthorizedAccessException)) { trouble.Add(todo[i].M.Name + ": " + e.Message); }
                }
            }
            finally { try { Clean(); } catch (Exception) { } }
            return r;
        }
        private static void Clean() { if (Directory.Exists(Temp) && Paths.Inside(Temp, Paths.Mine)) Directory.Delete(Temp, true); }
        private static string One(Plan p, bool backup, GamePack game)
        {
            var m = p.M; var old = p.Here != null && p.Do == Twice.Replace ? p.Here : null; if (old != null && !m.HasHead && old.Head() != null) throw new ShareError("The one in the file has no finished head, yours has one. Yours stays.");
            var name = old?.Name ?? (backup ? SafeName(m.Name) : FreeName(m.Name, m.Female)); var race = m.Race; string same = null, taken = null;
            if (m.HasHead)
            {
                // the campaign remembers a face by this id, so it stays whenever that is possible. 2 different heads never share one
                var with = Face.All().Select(f => f.Head()).Where(h => h != null && h.Race == m.Race).ToList(); same = with.FirstOrDefault(h => Same(h, m, game))?.Folder; if (same == null && with.Any(h => old == null || h.Of.Folder != old.Folder)) race = "facelab_" + new Face { Folder = name }.Key();
                // an empty place needs no restart. The id from the file is kept beside it, so a face from before is still found
                if (old?.Head() is Head o && o.Text("shared_race") == m.Race) taken = race = o.Race; else if (!backup && old == null && same == null && (taken = Places.Take(m.Female)) != null) taken = race = "facelab_" + taken;
            }
            var t = Path.Combine(Temp, Guid.NewGuid().ToString("N")); Directory.CreateDirectory(t); try { ShareFile.Make(m, t, race, same, game); } catch (Exception) { if (taken != null) Places.GiveBack(taken.Substring(8)); throw; } if (Directory.GetFiles(t, "*", SearchOption.AllDirectories).Any(f => ShareFile.Pictures.Contains(Path.GetExtension(f).ToLowerInvariant()) && !Fits(f))) throw new ShareError("A picture in this file can't be read. It is not opened.");
            if (m.HasHead) { var v = Path.Combine(t, "versions", "version 1", "version.json"); var j = JObject.Parse(File.ReadAllText(v)); if (taken != null) j["shared_race"] = m.Race; j["print"] = m.Print; j["print_of"] = Mark(Path.Combine(Path.GetDirectoryName(v), "head.tpac")); File.WriteAllText(v, j.ToString()); }
            if (old != null) { var e = Manage.ToBin(old.Folder, Paths.Faces); if (e != null) throw new ShareError(e + " Yours stays as it is."); } var to = old?.Folder ?? Face.FreeFolder(name, m.Female); var id = old?.Id ?? (string)m.J["id"] ?? ""; if (old == null && Face.All().Any(f => f.Id == id)) id = ""; var note = (string)m.J["note"] ?? ""; if (note == "") note = old?.Note ?? ""; Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.Move(t, to); new Face { Folder = to, Female = m.Female }.Came(name, note, id);
            try { Directory.SetCreationTime(to, backup && DateTime.TryParseExact(m.Made, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d < DateTime.Now && d.Year > 2000 ? d : DateTime.Now); } catch (Exception) { } return to;
        }
        private static string FreeName(string s, bool female) { s = SafeName(s); var all = new HashSet<string>(Face.All().Where(x => x.Female == female).Select(x => x.Name), StringComparer.OrdinalIgnoreCase); var n = s; for (var i = 2; all.Contains(n); i++) n = $"{s} ({i})"; return n; }
        private static string SafeName(string s)
        {
            s = new string((s ?? "").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? ' ' : c).ToArray()).Trim(' ', '.'); if (s.Length > 34) s = s.Substring(0, 34).Trim(' ', '.'); if (s == "" || Regex.IsMatch(s, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) s = "Shared model"; return s;
        }
        private static string Mark(string f) => Hash64.Of(File.ReadAllBytes(f)).ToString("x16");
        /// <summary>Is the head in this file exactly the one that is here?</summary>
        private static bool Same(Head h, SharedModel m, GamePack game)
        {
            if (m.Print == "" || h.Of.Female != m.Female) return false; try { var f = Path.Combine(h.Folder, "head.tpac"); if ((string)h.Info["print"] == m.Print && (string)h.Info["print_of"] == Mark(f)) return true; var j = new JObject { ["race"] = h.Race }; ShareFile.Take(f, m.Female, game, j, out _, out _, out _); return (string)j["print"] == m.Print; } catch (Exception) { return false; }
        }
    }
}
