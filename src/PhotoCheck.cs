using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>Looks at the photos before a build, for about 10 seconds, on the processor alone. It only warns: the player decides, and when the look itself fails the build simply starts.</summary>
    internal static class PhotoCheck
    {
        private static Proc _p; private static string _file, _mark; private static DateTime _start; private static Action<List<string>> _then; private static readonly HashSet<string> _accepted = new HashSet<string>();
        internal static bool Running => _p != null; internal static Face For { get; private set; }
        /// <summary>The same photos are asked about only once.</summary>
        private static string MarkOf(Face f) => f.Folder + "|" + string.Join("|", f.Photos().Select(x => { var i = new FileInfo(x); return i.Name + i.Length + i.LastWriteTimeUtc.Ticks; }));
        internal static bool Accepted(Face f) => _accepted.Contains(MarkOf(f)); internal static void Accept(Face f) => _accepted.Add(MarkOf(f));

        internal static void Start(Face f, Action<List<string>> then)
        {
            if (Running) return; var d = Path.Combine(Paths.Work, "photo_check"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); _file = Path.Combine(d, "check.json"); var e = Builder.Env(); e["FACELAB_WORK"] = d; e["FACELAB_PREP"] = Paths.FromGame;
            For = f; _mark = MarkOf(f); _then = then; _start = DateTime.UtcNow; _p = new Proc(Paths.Python, new[] { "-B", Path.Combine(Paths.Generator, "check_photos.py"), f.Folder, _file }, Path.Combine(Paths.Logs, "photo_check.log"), e, Paths.Generator);
        }
        /// <summary>Called every frame. Tells what may go wrong, or an empty list.</summary>
        internal static void Tick()
        {
            if (_p == null) return; var late = (DateTime.UtcNow - _start).TotalSeconds > 90; if (!_p.Exited && !late) return; if (late) _p.Stop(); else _p.Wait(); _p.Dispose(); _p = null; var r = new List<string>();
            try { if (File.Exists(_file)) r = ((JArray)JObject.Parse(File.ReadAllText(_file))["warnings"]).Select(x => (string)x["text"]).ToList(); } catch (Exception) { r.Clear(); }
            var t = _then; _then = null; var same = false; try { same = Directory.Exists(For.Folder) && MarkOf(For) == _mark; } catch (Exception) { } if (same) t?.Invoke(r);      // photos that changed meanwhile: the player presses the button again
        }
        internal static void Stop() { if (_p == null) return; _p.Stop(); _p.Dispose(); _p = null; _then = null; }
    }
}
