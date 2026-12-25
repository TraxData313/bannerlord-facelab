using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View;
using Path = System.IO.Path;

namespace FaceLabClone
{
    /// <summary>The last step of a model: 2 pictures of the character the way the game shows it. They are taken with each Save of the final appearance, always from the same place and with the same size of the head, so models can be compared.</summary>
    internal static class Snap
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; private const float Half = .5f, Side = .5f /* metres of the picture */; private static double _limit; private static bool _quiet;
        internal static readonly string[] Files = { "in_game_front.png", "in_game_half.png" }; private static readonly Stopwatch _clock = new Stopwatch();
        private static object _view; private static string _folder, _temp; private static Action _then; private static int _step; private static double _at; private static Thread _work; private static readonly Int32Rect[] _crop = new Int32Rect[2];
        internal static bool Running => _then != null;

        /// <summary>Takes the pictures into the folder of the model, then calls then. The panels are gone meanwhile, about 3 seconds.</summary>
        internal static void Start(object view, string folder, Action then, bool quiet = false)
        {
            if (Running) return; if (view == null) { then(); return; }
            _quiet = quiet; _limit = quiet ? 25 : 8; /* a build may be using the graphics card */ _view = view; _folder = folder; _then = then; _step = 0; _work = null; _temp = Path.Combine(Path.GetTempPath(), "FaceLab", "shot"); _clock.Restart(); _at = .2;
            try { Directory.CreateDirectory(_temp); for (var i = 0; i < 2; i++) File.Delete(Raw(i)); foreach (var l in new[] { FaceScreen.Layer, view.GetType().GetProperty("GauntletLayer", F).GetValue(view) as GauntletLayer }) if (l != null) { l.UIContext.ContextAlpha = 0; l.InputRestrictions.ResetInputRestrictions(); } }
            catch (Exception e) { End("No picture was taken: " + e.Message); }
        }
        private static string Raw(int i) => Path.Combine(_temp, i + ".png");
        private static void Set(string f, object v) => _view.GetType().GetField(f, F).SetValue(_view, v);

        internal static void Tick()
        {
            if (!Running) return;
            try
            {
                if (FaceScreen.View != _view) { End(null); return; }
                var t = _clock.Elapsed.TotalSeconds; if (t > _limit) { End("The picture took too long and was left out."); return; }
                // every frame, so that a mouse that is still being moved changes nothing
                Set("_cameraLookMode", 1); Set("_cameraCurrentDistanceAdder", 0f); Set("_cameraCurrentElevationAdder", 0f); Set("_characterTargetRotation", _step < 2 ? 0f : Half);
                if (!(_view.GetType().GetField("_visualToShow", F).GetValue(_view) is AgentVisuals who)) { _at = t + 1; return; }
                if (t < _at) return;
                switch (_step)
                {
                    case 0: _step = 1; _at = t + 1.3; return;                                                          // the camera glides to its place
                    case 1: _crop[0] = Frame(who); Utilities.TakeScreenshotAsPng(Raw(0)); _step = 2; _at = t + .2; return;
                    case 2: _step = 3; _at = t + .8; return;                                                           // the character turns
                    case 3: _crop[1] = Frame(who); Utilities.TakeScreenshotAsPng(Raw(1)); _step = 4; _at = t + .2; return;
                    case 4: if (_work == null) { var to = _folder; _work = new Thread(() => Cut(to)) { IsBackground = true }; _work.Start(); } if (!_work.IsAlive) End(_failed); return;
                }
            }
            catch (Exception e) { End("No picture was taken: " + e.Message); }
        }
        private static void End(string problem) { var then = _then; _then = null; _view = null; if (problem != null && _quiet) Setup.Log("picture: " + problem); else if (problem != null) HomeScreen.Say = (HomeScreen.Say + " " + problem).Trim(); then?.Invoke(); }

        // the square around the head on the screen, in pixels
        internal static Vec3 Eye;      // of the last Frame: x and y of the eyes in pixels, pixels per metre there
        internal static Int32Rect Frame(AgentVisuals who, object view = null)
        {
            var cam = (Camera)(view ?? _view).GetType().GetField("_camera", F).GetValue(view ?? _view); var k = who.GetScale(); var eye = who.GetGlobalStableEyePoint(true); var up = eye + new Vec3(0, 0, .1f); var a = cam.WorldPointToViewPortPoint(ref eye); var b = cam.WorldPointToViewPortPoint(ref up);
            var w = Screen.RealScreenResolutionWidth; var h = Screen.RealScreenResolutionHeight; if (b.y > a.y) { a.y = 1 - a.y; b.y = 1 - b.y; } var m = (a.y - b.y) * h / .1f; if (!(m > 1)) throw new Exception("the head is not in view"); Eye = new Vec3(a.x * w, a.y * h, m); var s = Math.Min(Math.Min(w, h), m * Side * k); var x = a.x * w - s / 2; var y = a.y * h + m * .05f * k - s / 2;
            x = Math.Max(0, Math.Min(w - s, x)); y = Math.Max(0, Math.Min(h - s, y)); return new Int32Rect((int)x, (int)y, (int)s, (int)s);
        }

        // the game writes its screenshots a little later, so this waits for them
        private static volatile string _failed;
        private static void Cut(string to)
        {
            _failed = null;
            try
            {
                for (var i = 0; i < 2; i++)
                {
                    BitmapSource b = null; for (var n = 0; b == null; n++) try { if (new FileInfo(Raw(i)).Length > 0) b = Thumbs.Load(Raw(i), 0); else throw new IOException("empty"); } catch (Exception) { if (n > 40) throw; Thread.Sleep(100); }
                    var c = _crop[i]; if (c.X + c.Width > b.PixelWidth || c.Y + c.Height > b.PixelHeight) throw new Exception("the picture has another size than the screen");
                    var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(new CroppedBitmap(b, c))); var f = Path.Combine(to, Files[i]); using (var s = File.Create(f + ".new")) e.Save(s); if (File.Exists(f)) File.Delete(f); File.Move(f + ".new", f); File.Delete(Raw(i));
                }
            }
            catch (Exception e) { _failed = "The picture could not be saved: " + e.Message; }
        }
    }
}
