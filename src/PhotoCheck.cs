using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>Looks at the photos of the model on the screen, for about 10 seconds, on the processor alone. What it finds is written at the photo itself. It never asks and never stops anything, and when the look itself fails there is simply no warning.</summary>
    internal static class PhotoCheck
    {
        /// <summary>By: the file name of a photo and what may go wrong with it. All: what is missing in the photos together.</summary>
        internal class Result { internal readonly Dictionary<string, string> By = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); internal string All = ""; }
        private static Proc _p; private static string _file, _mark; private static DateTime _start; private static readonly Dictionary<string, Result> _done = new Dictionary<string, Result>();
        internal static bool Running => _p != null; internal static Face For { get; private set; }
        /// <summary>The same photos are looked at only once.</summary>
        private static string MarkOf(Face f) => f.Folder + "|" + string.Join("|", f.Photos().Select(x => { var i = new FileInfo(x); return i.Name + i.Length + i.LastWriteTimeUtc.Ticks; }));
        /// <summary>What is known about the photos as they are now, or null.</summary>
        internal static Result Of(Face f) { try { return f != null && _done.TryGetValue(MarkOf(f), out var r) ? r : null; } catch (Exception) { return null; } }

        internal static void Start(Face f)
        {
            if (Running) return; var d = Path.Combine(Paths.Work, "photo_check"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); _file = Path.Combine(d, "check.json"); var e = Builder.Env(); e["FACELAB_WORK"] = d; e["FACELAB_PREP"] = Paths.FromGame;
            For = f; _mark = MarkOf(f); _start = DateTime.UtcNow; _p = new Proc(Paths.Python, new[] { "-B", Path.Combine(Paths.Generator, "check_photos.py"), f.Folder, _file }, Path.Combine(Paths.Logs, "photo_check.log"), e, Paths.Generator);
        }
        /// <summary>Called every frame. True when a look has just ended.</summary>
        internal static bool Tick()
        {
            if (_p == null) return false; var late = (DateTime.UtcNow - _start).TotalSeconds > 90; if (!_p.Exited && !late) return false; if (late) _p.Stop(); else _p.Wait(); _p.Dispose(); _p = null; var r = new Result();
            try
            {
                if (File.Exists(_file)) { var j = JObject.Parse(File.ReadAllText(_file)); foreach (var x in j["photos"]) if ((string)x["say"] is string s && s != "") r.By[(string)x["file"]] = s; r.All = string.Join(" ", j["warnings"].Where(x => !x["files"].Any()).Select(x => (string)x["text"])); }
            }
            catch (Exception e) { r = new Result(); Setup.Log("photo check: " + e.Message); }
            _done[_mark] = r; return true;
        }
        internal static void Stop() { if (_p == null) return; _p.Stop(); _p.Dispose(); _p = null; }
    }
}
