using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace FaceLabClone
{
    /// <summary>Small, upright copies of the photos, so that big ones show at once and phone photos are not on their side.</summary>
    internal static class Thumbs
    {
        private static readonly ConcurrentDictionary<string, string> _have = new ConcurrentDictionary<string, string>(); internal static readonly string Dir = Path.Combine(Path.GetTempPath(), "FaceLab"); internal static void Forget() { _have.Clear(); Interlocked.Increment(ref Count); } internal static int Count; internal const string Small = "small_";
        /// <summary>The picture to show for a photo, or "" while it is being made.</summary>
        internal static string Of(string f, bool small = false)
        {
            string key; try { var i = new FileInfo(f); var game = Path.GetFileName(f) == Snap.Files[0]; key = (small ? game ? "small face " : "small " : "") + f + i.Length + i.LastWriteTimeUtc.Ticks; } catch (Exception) { return ""; }
            if (_have.TryGetValue(key, out var r)) return r; if (!_have.TryAdd(key, "")) return "";
            ThreadPool.QueueUserWorkItem(_ => { string t; try { using (var h = MD5.Create()) t = Path.Combine(Dir, (small ? Small : "") + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "") + ".png"); if (!File.Exists(t)) if (small) Write(Square(Load(f, 600), 128, Path.GetFileName(f) == Snap.Files[0]), t); else Convert(f, t, 1100); } catch (Exception) { t = "?"; } _have[key] = t; Interlocked.Increment(ref Count); }); return "";
        }
        /// <summary>Reads any picture Windows can read, turns it upright and makes it at most side pixels big (0 = full size).</summary>
        internal static BitmapSource Load(string from, int side)
        {
            BitmapSource b; var turn = 0; using (var s = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var d = BitmapDecoder.Create(s, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad); var f = d.Frames[0]; b = f;
                foreach (var q in new[] { "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}" }) try { if ((f.Metadata as BitmapMetadata)?.GetQuery(q) is ushort o) { turn = o; break; } } catch (Exception) { }
            }
            var k = side == 0 ? 1.0 : Math.Min(1.0, side / (double)Math.Max(b.PixelWidth, b.PixelHeight)); var g = new TransformGroup(); if (turn == 2 || turn == 4 || turn == 5 || turn == 7) g.Children.Add(new ScaleTransform(-1, 1)); var a = turn == 3 || turn == 4 ? 180 : turn == 6 || turn == 7 ? 90 : turn == 8 || turn == 5 ? 270 : 0; if (a != 0) g.Children.Add(new RotateTransform(a)); g.Children.Add(new ScaleTransform(k, k));
            return new FormatConvertedBitmap(new TransformedBitmap(b, g), PixelFormats.Bgra32, null, 0);
        }
        /// <summary>A square of the picture for the lists: the upper part of a high one, the middle of a wide one, where the face mostly is.</summary>
        private static BitmapSource Square(BitmapSource b, int side, bool game)
        {
            int w = b.PixelWidth, h = b.PixelHeight, n = Math.Min(w, h); if (game) { var m = n * 64 / 100; b = new CroppedBitmap(b, new System.Windows.Int32Rect((w - m) / 2, n * 9 / 100, m, m)); w = h = n = m; }      // our own pictures from the game also show the shoulders: come closer
            var c = new CroppedBitmap(b, new System.Windows.Int32Rect((w - n) / 2, (h - n) / 6, n, n)); return new TransformedBitmap(c, new ScaleTransform(side / (double)n, side / (double)n));
        }
        internal static void Convert(string from, string to, int side) => Write(Load(from, side), to);
        private static void Write(BitmapSource b, string to)
        {
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); Directory.CreateDirectory(Path.GetDirectoryName(to)); using (var s = File.Create(to + ".new")) e.Save(s); if (File.Exists(to)) File.Delete(to); File.Move(to + ".new", to);
        }
    }

    /// <summary>The Windows windows for picking files and folders. They run beside the game; the answer comes back on the game's own thread through Tick.</summary>
    internal static class Pick
    {
        private class Owner : Forms.IWin32Window { public IntPtr Handle { get; set; } }
        private static volatile Action _answer; private static volatile bool _open; internal static bool Open => _open;
        internal static void Tick() { var a = _answer; if (a == null) return; _answer = null; a(); }
        private static void Run(Func<Owner, Action> show)
        {
            if (_open) return; _open = true; var h = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle; var cwd = Environment.CurrentDirectory;
            var t = new Thread(() => { try { _answer = show(new Owner { Handle = h }); } catch (Exception e) { Setup.Log("pick: " + e); } finally { Environment.CurrentDirectory = cwd; _open = false; } }) { IsBackground = true, Name = "FaceLab pick" }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        internal static void Photos(Action<string[]> then) => Run(o => { using (var d = new Forms.OpenFileDialog { Title = "Choose photos of 1 person (hold Ctrl for several)", Filter = "Pictures|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.heic;*.heif;*.tif;*.tiff;*.jfif;*.avif", Multiselect = true, RestoreDirectory = true }) { if (d.ShowDialog(o) != Forms.DialogResult.OK) return null; var f = d.FileNames; return () => then(f); } });
        internal static void Save(string name, Action<string> then) => Run(o => { using (var d = new Forms.SaveFileDialog { Title = "Where should the file go?", Filter = "FaceLab models|*.facelab", DefaultExt = "facelab", AddExtension = true, FileName = name, OverwritePrompt = true, RestoreDirectory = true }) { if (d.ShowDialog(o) != Forms.DialogResult.OK) return null; var f = d.FileName; return () => then(f); } });
        internal static void Model(Action<string> then) => Run(o => { using (var d = new Forms.OpenFileDialog { Title = "Choose a FaceLab file", Filter = "FaceLab models|*.facelab", RestoreDirectory = true }) { if (d.ShowDialog(o) != Forms.DialogResult.OK) return null; var f = d.FileName; return () => then(f); } });
        internal static void Folder(string now, Action<string> then) => Run(o => { using (var d = new Forms.FolderBrowserDialog { Description = "Folder for the downloads (about 10 GB). A folder named FaceLab is made in it.", ShowNewFolderButton = true }) { if (d.ShowDialog(o) != Forms.DialogResult.OK) return null; var f = d.SelectedPath; return () => then(f); } });

        /// <summary>Copies photos into a person's folder. Returns what could not be read.</summary>
        internal static List<string> Copy(string[] files, Face to)
        {
            Directory.CreateDirectory(to.Inputs); var bad = new List<string>();
            foreach (var f in files)
                try
                {
                    var ok = Face.Pictures.Contains(Path.GetExtension(f).ToLowerInvariant()); var n = Path.GetFileNameWithoutExtension(f); var e = ok ? Path.GetExtension(f) : ".png"; var t = Path.Combine(to.Inputs, n + e); for (var i = 2; File.Exists(t); i++) t = Path.Combine(to.Inputs, $"{n} ({i}){e}");
                    if (ok) File.Copy(f, t); else Thumbs.Convert(f, t, 0);
                }
                catch (Exception) { bad.Add(Path.GetFileName(f)); }
            return bad;
        }
    }
}
