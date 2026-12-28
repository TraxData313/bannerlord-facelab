using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>A program in the background without a window. It and everything it starts end with Stop(), and with the game.</summary>
    internal class Proc : IDisposable
    {
        private Process _p; private IntPtr _job; private StreamWriter _log; private readonly object _lock = new object(); private readonly Action<string> _line;
        internal string Last { get; private set; } = "";
        internal Proc(string exe, IEnumerable<string> args, string log, IDictionary<string, string> env, string dir, Action<string> line = null)
        {
            _line = line; Directory.CreateDirectory(Path.GetDirectoryName(log)); _log = new StreamWriter(log, true) { AutoFlush = true }; var i = new ProcessStartInfo(exe, string.Join(" ", args.Select(Quote))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = dir, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8 };
            foreach (var k in i.EnvironmentVariables.Keys.Cast<string>().Where(x => x.StartsWith("PYTHON", StringComparison.OrdinalIgnoreCase) || x.StartsWith("UV_", StringComparison.OrdinalIgnoreCase) || x.StartsWith("PIP_", StringComparison.OrdinalIgnoreCase) || x.Equals("VIRTUAL_ENV", StringComparison.OrdinalIgnoreCase)).ToList()) i.EnvironmentVariables.Remove(k);
            foreach (var k in env) i.EnvironmentVariables[k.Key] = k.Value;
            _job = CreateJobObject(IntPtr.Zero, null); var l = new Ext { Flags = 0x2000 }; SetInformationJobObject(_job, 9, ref l, (uint)Marshal.SizeOf(typeof(Ext)));      // 0x2000: everything in it ends when the game does
            _p = new Process { StartInfo = i }; _p.OutputDataReceived += (s, e) => Line(e.Data); _p.ErrorDataReceived += (s, e) => Line(e.Data); _p.Start(); AssignProcessToJobObject(_job, _p.Handle); try { var q = new Throttle { Version = 1, Control = 1 }; SetProcessInformation(_p.Handle, 4, ref q, 12); } catch (Exception) { }      // no "efficiency mode": Windows would put a hidden program on the slow cores
            _p.BeginOutputReadLine(); _p.BeginErrorReadLine();
        }
        private void Line(string s) { if (s == null) return; lock (_lock) { if (_log == null) return; _log.WriteLine(s); if (s.Trim() != "") Last = s.Trim(); } try { _line?.Invoke(s); } catch (Exception) { } }
        internal bool Exited => _p.HasExited;
        internal int Wait() { _p.WaitForExit(); return _p.ExitCode; }
        internal int Code => _p.HasExited ? _p.ExitCode : -1;
        internal void Stop() { try { TerminateJobObject(_job, 9); } catch (Exception) { } }
        public void Dispose() { lock (_lock) { _log?.Dispose(); _log = null; } if (_job != IntPtr.Zero) { CloseHandle(_job); _job = IntPtr.Zero; } _p?.Dispose(); }
        internal static string Quote(string s) => s != "" && s.IndexOfAny(new[] { ' ', '\t', '"' }) < 0 ? s : "\"" + System.Text.RegularExpressions.Regex.Replace(System.Text.RegularExpressions.Regex.Replace(s, @"(\\*)""", "$1$1\\\""), @"(\\+)$", "$1$1") + "\"";

        [StructLayout(LayoutKind.Sequential)] private struct Ext { public long a, b; public uint Flags; public UIntPtr c, d; public uint e; public UIntPtr f; public uint g, h; public ulong i, j, k, l, m, n; public UIntPtr o, p, q, r; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(IntPtr j, int c, ref Ext i, uint l);
        [StructLayout(LayoutKind.Sequential)] private struct Throttle { public uint Version, Control, State; }
        [DllImport("kernel32.dll")] private static extern bool SetProcessInformation(IntPtr h, int k, ref Throttle s, uint n);
        [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        [DllImport("kernel32.dll")] private static extern bool TerminateJobObject(IntPtr j, uint c);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    }

    /// <summary>One thing the methods need on disk.</summary>
    public class Component
    {
        public string Id, Kind, Title, What, Licence, Rel, Url, Sha; public long Bytes, Download;
        public string FullPath => Path.Combine(Paths.Downloads, Rel.Replace('/', '\\'));
        internal string Done => Kind == "python" ? Path.Combine(Paths.PythonDir, "ready.txt") : Kind == "shapes" ? Path.Combine(FullPath, "ict.npz") : Kind == "prepared" ? Path.Combine(FullPath, "ready.txt") : FullPath;
        public bool Ready { get { try { return File.Exists(Done) && (Kind != "python" || Card.Fits) && (Kind != "prepared" || File.ReadAllText(Done) == Paths.GameVersion()) && (Kind != "file" || Bytes == 0 || new FileInfo(FullPath).Length == Bytes); } catch (Exception) { return false; } } }
        internal static Component From(JObject j) => new Component { Id = (string)j["id"], Kind = (string)j["kind"] ?? "file", Title = (string)j["title"], What = (string)j["what"] ?? "", Licence = (string)j["licence"] ?? "", Rel = (string)j["path"], Url = (string)j["url"], Sha = ((string)j["sha256"] ?? "").ToLowerInvariant(), Bytes = (long?)j["size"] ?? 0, Download = (long?)j["download"] ?? (((string)j["kind"] ?? "file") == "file" ? (long?)j["size"] ?? 0 : 0) };
    }

    /// <summary>One way to make a head from photos: a folder with method.json and build.py. See METHODS.md.</summary>
    public class Method
    {
        public string Id, Folder; public JObject Info; public bool Mine; public string Text(string k) => (string)Info[k] ?? ""; public string Name => Text("name") == "" ? Id : Text("name");
        /// <summary>The name inside a sentence: "v5" reads as "method v5", every other name stays.</summary>
        public static string Say(string name) => System.Text.RegularExpressions.Regex.IsMatch(name, @"^v\d") ? "method " + name : name;
        public List<string> Needs => (Info["needs"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>();
        /// <summary>"trial": true in method.json: can be picked, but isn't preselected.</summary>
        public bool Trial => (bool?)Info["trial"] ?? false;
        /// <summary>"hidden": true: not offered for new models. Finished ones keep the name of the method in their version.json, so nothing changes for them.</summary>
        private bool Hidden => (bool?)Info["hidden"] ?? false;
        /// <summary>The place in the list of the one that is picked for the player: the first with "preselect": true, else the first that isn't a trial.</summary>
        public static int Preselected(List<Method> all) { var i = all.FindIndex(x => (bool?)x.Info["preselect"] ?? false); return Math.Max(0, i >= 0 ? i : all.FindIndex(x => !x.Trial)); }
        /// <summary>"only_with": a file in the downloads folder that FaceLab can't download (yet). Without it the method isn't listed.</summary>
        private bool There => Text("only_with") == "" || File.Exists(Path.Combine(Paths.Downloads, Text("only_with").Replace('/', '\\')));
        /// <summary>"must_have": a file in the downloads folder the method can't do without. It stays listed, and MissingFile holds the full path when the file isn't there, "" otherwise.</summary>
        public string MissingFile { get { var f = Text("must_have"); if (f == "") return ""; var p = Path.Combine(Paths.Downloads, f.Replace('/', '\\')); return File.Exists(p) ? "" : p; } }
        private static int Number(string folder) => int.TryParse(System.Text.RegularExpressions.Regex.Match(Path.GetFileName(folder), @"\d+").Value, out var n) ? n : 0;
        /// <summary>The app's own methods, the newest first, then the player's.</summary>
        public static List<Method> All()
        {
            var r = new List<Method>();
            foreach (var (d, mine) in new[] { (Path.Combine(Paths.Module, "methods"), false), (Paths.MyMethods, true) })
                if (Directory.Exists(d)) foreach (var m in Directory.GetDirectories(d).OrderBy(x => mine ? 0 : -Number(x)).ThenBy(x => x, StringComparer.OrdinalIgnoreCase)) try { if (!File.Exists(Path.Combine(m, "build.py"))) continue; var x = new Method { Id = Path.GetFileName(m), Folder = m, Mine = mine, Info = JObject.Parse(File.ReadAllText(Path.Combine(m, "method.json"))) }; if (x.There && !x.Hidden) r.Add(x); } catch (Exception) { }
            return r;
        }
    }

    /// <summary>Downloads and prepares what the methods need. Runs in the background; the screen reads the fields.</summary>
    public static class Setup
    {
        public static bool Running { get; private set; } public static string Text { get; private set; } = ""; public static string Error { get; private set; } = ""; public static long Got { get; private set; } public static long Of { get; private set; } public static string Now { get; private set; } public static int Count { get; private set; }
        private static volatile bool _stop; private static Proc _proc;
        private class Stopped : Exception { }

        public static List<Component> All()
        {
            var r = new List<Component>(); try { r = JArray.Parse(File.ReadAllText(Path.Combine(Paths.Generator, "components.json"))).Select(x => Component.From((JObject)x)).ToList(); if (Card.Other is Card.Chip a) foreach (var c in r.Where(x => x.Kind == "python")) { c.Download = Cached ? 0 : a.Download + 170000000; c.Bytes = a.Size; } } catch (Exception e) { Error = e.Message; }
            foreach (var m in Method.All()) foreach (var j in (m.Info["downloads"] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                { var c = Component.From(j); if (c.Id == null || r.Any(x => x.Id == c.Id) || c.Rel == null || c.Url == null || !c.Url.StartsWith("https://") || c.Sha.Length != 64 || !Paths.Inside(c.FullPath, Paths.Networks)) continue; c.Kind = "file"; c.What += " For " + m.Name + "."; r.Insert(r.Count(x => x.Kind != "prepared"), c); }
            return r;
        }
        /// <summary>What is missing for a method (or for all, with null), in the order it has to be made.</summary>
        public static List<Component> Missing(Method m) { var n = m?.Needs; return All().Where(x => (n == null || x.Kind == "python" || x.Kind == "prepared" || x.Id == "face_shapes" || x.Id == "face_landmarker" || n.Contains(x.Id)) && !x.Ready).ToList(); }

        public static void Start(List<Component> what)
        {
            Builder.StopHelper();      // it keeps the files open
            if (Running || what.Count == 0) return; Running = true; _stop = false; Error = ""; Count++;
            new Thread(() =>
            {
                try
                {
                    long need = what.Sum(x => x.Bytes) + what.Sum(x => x.Kind == "file" ? 0 : x.Download); if (Paths.Free(Paths.Downloads) < need + 500000000) throw new IOException($"Not enough space on {Path.GetPathRoot(Paths.Downloads)} It needs about {Paths.Mb(need)}, and {Paths.Mb(Paths.Free(Paths.Downloads))} is free. You can choose another folder.");
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; Directory.CreateDirectory(Paths.Downloads); var i = 0;
                    foreach (var c in what)
                    {
                        Now = c.Id; Got = 0; Of = 0; Text = $"{++i} of {what.Count}: {c.Title}"; if (c.Ready) continue; Check();
                        switch (c.Kind) { case "python": Python(c); break; case "shapes": Shapes(c); break; case "prepared": Prepare("-"); break; default: Get(c.Url, c.FullPath, c.Bytes, c.Sha, Path.GetFileName(c.Rel)); break; }
                        if (!c.Ready) throw new IOException(c.Title + " is still not complete.");
                    }
                    Describe(); Text = "Everything is here.";
                }
                catch (Stopped) { Text = "Stopped. Finished parts are kept, so you can go on later."; }
                catch (WebException e) { Text = ""; Error = "The download stopped: " + e.Message + " Check the internet connection and press the button again, it goes on where it was."; }
                catch (Exception e) { Text = ""; Error = _stop ? "" : e.Message; Log(e.ToString()); }
                finally { Now = null; Running = false; Count++; }
            }) { IsBackground = true, Name = "FaceLab downloads" }.Start();
        }
        private static readonly Queue<KeyValuePair<DateTime, long>> _seen = new Queue<KeyValuePair<DateTime, long>>(); private static long _last, _whole;
        /// <summary>Speed over the last 15 seconds and the time left for this part, for example "38 MB per second, about 2 min left". Empty while it can't be told. The screen asks a few times a second.</summary>
        public static string Speed()
        {
            long got = Got, of = Of; var now = DateTime.UtcNow; if (!Running || of <= 0 || got >= of || got < _last || of != _whole) _seen.Clear(); _last = got; _whole = of; if (!Running || of <= 0 || got >= of) return "";
            _seen.Enqueue(new KeyValuePair<DateTime, long>(now, got)); while ((now - _seen.Peek().Key).TotalSeconds > 15) _seen.Dequeue();
            var s = (now - _seen.Peek().Key).TotalSeconds; var v = s < 4 ? 0 : (got - _seen.Peek().Value) / s; if (v < 1000) return "";
            var left = (of - got) / v; return (v < 1e6 ? $"{v / 1e3:0} KB" : v < 1e7 ? $"{v / 1e6:0.0} MB" : $"{v / 1e6:0} MB") + " per second, " + (left < 60 ? "less than 1 min left" : left < 5400 ? $"about {left / 60:0} min left" : $"about {left / 3600:0.0} hours left");
        }
        /// <summary>A text file beside the downloads that says what is what, and what can be deleted.</summary>
        public static void Describe()
        {
            try
            {
                Directory.CreateDirectory(Paths.Downloads); var all = All(); string line(string n, string what) => n.PadRight(20) + what + "\r\n";
                File.WriteAllText(Path.Combine(Paths.Downloads, "What is in here.txt"), "What FaceLab has downloaded or made to build new models.\r\n\r\nYou can delete everything in here to free the space, while the game is closed.\r\nYour characters are not in here, and finished ones keep working.\r\nTo build new ones, FaceLab shows its download button again.\r\n\r\n"
                    + string.Join("", all.Where(x => !x.Rel.StartsWith("networks/")).Select(x => line(x.Rel, x.What + (x.Licence == "" ? "" : " Licence: " + x.Licence + ".")))) + line("networks", "The neural networks:") + string.Join("", all.Where(x => x.Rel.StartsWith("networks/")).Select(x => $"    {Path.GetFileName(x.Rel)}, {Paths.Mb(x.Bytes)}\r\n        {x.Title}. {x.What} Licence: {x.Licence}.\r\n"))
                    + line("gpu_cache", "What the driver translated for your graphics card. Makes building faster, comes back by itself.") + line("logs", "What the last builds and downloads said. Useful when you report a problem.") + line("work", "Only used while something is built."));
            }
            catch (Exception e) { Log("describe: " + e.Message); }
        }
        /// <summary>The parts of the downloads folder that FaceLab makes. The player may have chosen a folder with other things in it, so nothing else in there is ever deleted.</summary>
        private static readonly string[] Parts = { "python", "networks", "face_shapes", "from_your_game", "gpu_cache", "logs", "work", "What is in here.txt" };
        internal static List<string> Made() => Parts.Select(x => Path.Combine(Paths.Downloads, x)).Where(x => Directory.Exists(x) || File.Exists(x)).ToList();
        public static bool Wiping { get; private set; }
        /// <summary>Deletes the downloads and the preview pictures for good, in the background. then runs there too, with "" or what went wrong.</summary>
        internal static bool Wipe(Action<string> then)
        {
            if (Running || Builder.Running || PhotoCheck.Running) return false; Builder.StopHelper(); Running = Wiping = true; _stop = false; Error = ""; Got = Of = 0; Text = "Removing the downloads"; Count++; var left = new List<string>();
            new Thread(() =>
            {
                try
                {
                    foreach (var c in All()) try { if (Paths.Inside(c.Done, Paths.Downloads)) File.Delete(c.Done); } catch (Exception) { }      // first, so that a half deleted part never counts as complete
                    foreach (var p in Made().Concat(new[] { Thumbs.Dir })) for (var i = 0; ; i++) try { if (Directory.Exists(p)) Directory.Delete(p, true); else if (File.Exists(p)) File.Delete(p); break; } catch (Exception) { if (i < 4) { Thread.Sleep(500); continue; } left.Add(p); break; }      // a program that has just ended can hold a file for a moment
                    try { if (Directory.Exists(Paths.Downloads) && !Directory.EnumerateFileSystemEntries(Paths.Downloads).Any()) Directory.Delete(Paths.Downloads); } catch (Exception) { }
                }
                finally { Thumbs.Forget(); Text = ""; Wiping = Running = false; Count++; then(left.Count == 0 ? "" : "Windows still uses a part of " + string.Join(" and ", left) + ". Delete it by hand when the game is closed."); }
            }) { IsBackground = true, Name = "FaceLab removal" }.Start(); return true;
        }
        public static void Stop() { _stop = true; _proc?.Stop(); }
        private static void Check() { if (_stop) throw new Stopped(); }
        internal static void Log(string s) { try { Directory.CreateDirectory(Paths.Logs); File.AppendAllText(Path.Combine(Paths.Logs, "setup.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n"); } catch (Exception) { } }

        /// <summary>A file from the folder "by hand", else from its maker, else from our copy.</summary>
        private static void Get(string url, string to, long size, string sha, string name)
        {
            var i = Spare.Of(name); var what = Text;
            if (i != null && Spare.Put(i) != null) { Copy(i, to); return; }
            try { if (Spare.Test != "") throw new IOException("a test without the makers"); Fetch(url, to, size, sha); }
            catch (Exception e) when (!(e is Stopped) && i != null) { Log(name + " from its maker failed: " + e.Message); Text = what; try { Copy(i, to); } catch (Exception f) when (!(f is Stopped)) { Log(name + " from our copy failed: " + f.Message); throw new IOException(Lost(e.Message, name)); } }
            finally { Text = what; }
        }
        private static string Lost(string why, string name) => $"The download stopped at {name}: {why.TrimEnd('.')}. Check the internet connection and press Download again, it goes on where it was. If it keeps failing, you can put the files in by hand: see docs/DOWNLOADS.md on our GitHub page.";
        /// <summary>Our copy of a file: from the folder "by hand", or from our release page, where the big ones lie in parts.</summary>
        private static void Copy(Spare.Item i, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)); var parts = Spare.Put(i); var temp = new List<string>(); Text += parts != null ? ", from the folder \"by hand\"" : ", from our copy"; Exception last = null;
            if (parts == null) foreach (var home in Spare.Homes) { try { parts = new List<string>(); temp.Clear(); foreach (var p in i.Parts) { var t = to + "." + (parts.Count + 1) + ".piece"; if (!File.Exists(t)) Fetch(home.TrimEnd('/') + "/" + Uri.EscapeDataString(p), t, i.Parts.Count == 1 ? i.Size : 0, null); parts.Add(t); temp.Add(t); } last = null; break; } catch (Exception e) when (!(e is Stopped)) { last = e; parts = null; } }
            if (parts == null) throw last ?? new IOException("there is no copy");
            var whole = to + ".whole"; Got = 0; Of = i.Size; string got;
            using (var h = SHA256.Create()) { using (var o = new FileStream(whole, FileMode.Create, FileAccess.Write)) { var b = new byte[1 << 20]; foreach (var p in parts) using (var f = File.OpenRead(p)) { int n; while ((n = f.Read(b, 0, b.Length)) > 0) { Check(); o.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); Got += n; } } } h.TransformFinalBlock(new byte[0], 0, 0); got = BitConverter.ToString(h.Hash).Replace("-", "").ToLowerInvariant(); }
            foreach (var t in temp) File.Delete(t); if (got != i.Sha) { File.Delete(whole); throw new IOException("The copy of " + i.Name + " is not the expected file."); }
            if (File.Exists(to)) File.Delete(to); File.Move(whole, to); Log(i.Name + " is our copy");
        }

        private static void Fetch(string url, string to, long size, string sha)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)); var part = to + ".part"; var what = Text; Log("get " + url);
            for (var again = 0; ; again++)
                try
                {
                    long have = File.Exists(part) ? new FileInfo(part).Length : 0; if (size > 0 && have > size) { File.Delete(part); have = 0; }
                    if (size == 0 || have < size)
                    {
                        var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "FaceLab"; q.Timeout = 30000; q.ReadWriteTimeout = 60000; q.AllowAutoRedirect = true; if (size == 0) have = 0; if (have > 0) q.AddRange(have);
                        using (var r = (HttpWebResponse)q.GetResponse()) using (var s = r.GetResponseStream())
                        {
                            if (r.ResponseUri.Scheme != "https" && !(Spare.Test != "" && url.StartsWith(Spare.Test))) throw new IOException("The address is not secure."); if (have > 0 && r.StatusCode != HttpStatusCode.PartialContent) have = 0; Of = size > 0 ? size : Math.Max(0, r.ContentLength);
                            using (var f = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write)) { var b = new byte[1 << 18]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { Check(); f.Write(b, 0, n); have += n; Got = have; } }
                            if (Of > 0 && have < Of) throw new WebException("the connection broke off");
                        }
                    }
                    break;
                }
                catch (Exception e) when (!(e is Stopped) && again < 5 && !((e as WebException)?.Response is HttpWebResponse h && (int)h.StatusCode >= 400 && (int)h.StatusCode < 500)) { Log("again after " + e.Message); for (var i = 0; i < 20 * (again + 1); i++) { Check(); Thread.Sleep(100); } }
            if (!string.IsNullOrEmpty(sha))
            {
                Text = what + ", checking"; string got; using (var h = SHA256.Create()) using (var f = File.OpenRead(part)) got = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant(); Text = what;
                if (got != sha) { File.Delete(part); Log("sha256 is " + got + " instead of " + sha); throw new IOException("The downloaded file is not the expected one, so it was thrown away: " + Path.GetFileName(to)); }
            }
            if (File.Exists(to)) File.Delete(to); File.Move(part, to);
        }
        private static void Run(string exe, string dir, IDictionary<string, string> env, Action<string> line, params string[] a)
        {
            Check(); Log(exe + " " + string.Join(" ", a)); using (var p = _proc = new Proc(exe, a, Path.Combine(Paths.Logs, "setup.log"), env, dir, line)) { var c = p.Wait(); _proc = null; Check(); if (c != 0) throw new IOException($"{Path.GetFileName(exe)} failed: {p.Last}. More in {Path.Combine(Paths.Logs, "setup.log")}"); }
        }
        private static void Python(Component c)
        {
            var deep = Card.TooDeep(Paths.Downloads); if (deep != "") throw new IOException(deep + "\nPlease choose another folder.");      // the screen asks before, this is only to be safe
            var d = Paths.PythonDir; var tmp = Path.Combine(Paths.Downloads, "tmp"); var zip = Path.Combine(tmp, "uv.zip"); var uv = Path.Combine(d, "uv.exe"); Directory.CreateDirectory(d); var what = Text;
            if (!File.Exists(uv)) { Get(c.Url, zip, 0, c.Sha, "uv-x86_64-pc-windows-msvc.zip"); using (var z = ZipFile.OpenRead(zip)) z.Entries.First(x => x.Name == "uv.exe").ExtractToFile(uv, true); File.Delete(zip); }
            var env = new Dictionary<string, string> { ["UV_PYTHON_INSTALL_DIR"] = Path.Combine(d, "base"), ["UV_CACHE_DIR"] = Path.Combine(d, "cache"), ["UV_NO_CONFIG"] = "1", ["UV_PYTHON_PREFERENCE"] = "only-managed", ["UV_NO_PROGRESS"] = "1", ["UV_HTTP_TIMEOUT"] = "120", ["UV_PYTHON_INSTALL_REGISTRY"] = "0", ["UV_PYTHON_INSTALL_BIN"] = "0" };
            if (!Card.Fits || File.Exists(Here) && !Cached) { File.Delete(c.Done); Card.Forget(); if (Directory.Exists(Path.Combine(d, "env"))) Directory.Delete(Path.Combine(d, "env"), true); }      // the graphics card was changed: the other PyTorch goes first
            // uv does not report its progress in a way we can read. Looking into its folder is no way either: an open folder can't be renamed, and uv renames a lot. So the free space of the disk is the progress.
            // uv can't go on with a half downloaded library, it starts that one again: what a stopped try left behind only takes space
            var cache = Path.Combine(d, "cache"); if (File.Exists(Here) && !Cached && Directory.Exists(cache)) try { Directory.Delete(cache, true); } catch (Exception) { }      // the files of another card, about 5 GB, that never came into use
            if (Directory.Exists(cache)) foreach (var x in Directory.GetDirectories(cache, ".tmp*")) try { Directory.Delete(x, true); } catch (Exception) { }
            var free = Paths.Free(d); var had = Paths.Size(d); Got = Math.Min(c.Bytes, had);
            using (var t = new Timer(_ => Got = Math.Max(Got, Math.Min(Of, had + Math.Max(0, free - Paths.Free(d)))), null, 1000, 2000))
            {
                Of = c.Bytes; var byHand = Card.Other == null && Spare.All.Where(x => x.Group == "python").All(x => Spare.Put(x) != null);
                for (var n = byHand || Spare.Test != "" ? 5 : 1; ; n++)      // a virus scanner can hold a new file for a moment. What is downloaded stays, so trying again is quick
                    try
                    {
                        if (byHand || Spare.Test != "") throw new IOException(byHand ? "they were put in by hand" : "a test without the makers");
                        Run(uv, d, env, null, "venv", "--python", "3.12", "--allow-existing", Path.Combine(d, "env"));
                        if (Card.Other != null) { ForOther(uv, d, env); break; }
                        Run(uv, d, env, null, "pip", "install", "--python", Paths.Python, "--require-hashes", "--torch-backend", "cu128", "-r", Path.Combine(Paths.Generator, "requirements.txt")); break;
                    }
                    catch (IOException e) when (n < 5) { Log("try " + n + " failed: " + e.Message); Text = what + ", trying again"; for (var i = 0; i < 15 * n; i++) { Check(); Thread.Sleep(200); } }
                    catch (IOException e) when (Card.Other != null) { throw new IOException($"The download stopped at PyTorch for {Card.Other.Maker} cards: {e.Message.TrimEnd('.')}. Check the internet connection and press Download again, it goes on where it was."); }      // there are no copies of these, and the ones for NVIDIA cards are no help
                    catch (IOException e) { Log("the libraries from their makers failed: " + e.Message); Text = what; try { Offline(uv, d, env, what); break; } catch (Exception f) when (!(f is Stopped)) { Log("our copies of the libraries failed: " + f.Message); throw new IOException(Lost(e.Message, "the Python libraries")); } }
            }
            Text = what + ", checking"; if (Card.Other != null) CheckOther(d); else Run(Paths.Python, d, Builder.Env(), null, "-c", "import torch,mediapipe,cv2,scipy,PIL; print('torch',torch.__version__,'graphics card',torch.cuda.is_available())"); Text = what;
            try { Directory.Delete(Path.Combine(d, "cache"), true); } catch (Exception) { }
            File.WriteAllText(c.Done, DateTime.Now.ToString("yyyy-MM-dd"));
        }
        /// <summary>The same libraries as for everybody, and PyTorch for AMD or Intel in place of the one for NVIDIA cards. Every file has a fixed address and checksum (generator/amd.json, intel.json).</summary>
        private static void ForOther(string uv, string d, Dictionary<string, string> env)
        {
            string common = Path.Combine(d, "common.txt"), own = Path.Combine(d, "own.txt"); File.WriteAllText(common, WithoutTorch(File.ReadAllText(Path.Combine(Paths.Generator, "requirements.txt"))));
            File.WriteAllText(own, OtherList);
            Run(uv, d, env, null, "pip", "install", "--python", Paths.Python, "--require-hashes", "-r", common);
            Run(uv, d, env, null, "pip", "install", "--python", Paths.Python, "--require-hashes", "--no-deps", "--no-build-isolation", "-r", own);      // 1 small file of AMD is built here, with the setuptools from the first list
            File.WriteAllText(Here, OtherList);
        }
        private static string OtherList => string.Join("\n", Card.Other.Files.Select(x => $"{(string)x["name"]} @ {(string)x["url"]} --hash=sha256:{(string)x["sha256"]}")) + "\n";
        private static string Here => Path.Combine(Paths.PythonDir, "cache", "card_is_here.txt");
        /// <summary>Everything for this card was downloaded, but the card couldn't be used yet. uv then takes it all from its cache, which goes away after the first success.</summary>
        internal static bool Cached { get { try { return Card.Other != null && File.Exists(Here) && File.ReadAllText(Here) == OtherList; } catch (Exception) { return false; } } }
        /// <summary>The list of the libraries without the lines of torch.</summary>
        internal static string WithoutTorch(string s)
        {
            var r = new List<string>(); var skip = false; foreach (var l in s.Replace("\r", "").Split('\n')) { if (l != "" && !char.IsWhiteSpace(l[0]) && l[0] != '#') skip = l.StartsWith("torch=="); if (!skip) r.Add(l); }
            return string.Join("\n", r);
        }
        private static void CheckOther(string d)
        {
            Card.Forget(); string n = null; var e = Builder.Env(); try { Run(Paths.Python, d, e, s => { if (s.StartsWith("CARD ")) n = s.Substring(5).Trim(); }, "-B", Path.Combine(Paths.Generator, Card.Other.Intel ? "intel_check.py" : "amd_check.py"), Card.Other.Name); } catch (IOException x) { Log(Card.Other.Maker + " check: " + x.Message); }
            if (n == null) throw new IOException(Card.Help()); Card.Keep(n);
        }
        /// <summary>Python and its libraries file by file, so only what is gone at its maker comes from our copies. uv then installs from the folder and asks nobody.</summary>
        private static void Offline(string uv, string d, Dictionary<string, string> env, string what)
        {
            var w = Path.Combine(d, "wheels"); Directory.CreateDirectory(w); var all = Spare.All.Where(x => x.Group == "python").ToList(); var n = 0;
            foreach (var i in all) { Check(); Text = $"{what}, file {++n} of {all.Count}"; var to = i.Name.EndsWith(".whl") ? Path.Combine(w, i.Name) : Path.Combine(w, "python", i.Name.Split('+')[1].Split('-')[0], i.Name); if (!File.Exists(to) || new FileInfo(to).Length != i.Size) Get(i.Url, to, i.Size, i.Sha, i.Name); }
            Text = what + ", unpacking"; var e = new Dictionary<string, string>(env) { ["UV_PYTHON_INSTALL_MIRROR"] = new Uri(Path.Combine(w, "python")).AbsoluteUri };      // not UV_OFFLINE: with it uv also refuses Python from this folder
            Run(uv, d, e, null, "venv", "--python", "3.12", "--allow-existing", Path.Combine(d, "env"));
            Run(uv, d, e, null, "pip", "install", "--python", Paths.Python, "--require-hashes", "--offline", "--no-index", "--find-links", w, "-r", Path.Combine(Paths.Generator, "requirements.txt")); Directory.Delete(w, true); Text = what;
        }
        private static void Shapes(Component c)
        {
            var tmp = Path.Combine(Paths.Downloads, "tmp"); var zip = Path.Combine(tmp, "ict.zip"); var raw = Path.Combine(tmp, "ict"); if (!File.Exists(zip)) Get(c.Url, zip, 0, null, "ICT-FaceKit-FaceXModel.zip"); Directory.CreateDirectory(raw);
            using (var z = ZipFile.OpenRead(zip)) foreach (var e in z.Entries.Where(x => x.Name != "" && x.FullName.Replace('\\', '/').Contains("/FaceXModel/"))) { Check(); e.ExtractToFile(Path.Combine(raw, Path.GetFileName(e.Name)), true); }
            Prepare(raw); Directory.Delete(tmp, true);
        }
        private static void Prepare(string raw)
        {
            var what = Text; Directory.CreateDirectory(Paths.FromGame); var f = Path.Combine(Paths.FromGame, "ready.txt"); if (File.Exists(f)) File.Delete(f);
            Run(Paths.Python, Paths.Generator, Builder.Env(), s => { if (s.StartsWith("SAY ")) Text = what + ". " + s.Substring(4); }, "-B", Path.Combine(Paths.Generator, "prepare.py"), raw); File.WriteAllText(f, Paths.GameVersion()); Text = what;
        }

        /// <summary>Deletes 1 component for good (it can be downloaded again).</summary>
        public static string Remove(Component c)
        {
            if (Running || Builder.Running) return "Not while something is running."; Builder.StopHelper(); var p = c.FullPath; if (!Paths.Inside(p, Paths.Downloads)) return "This is not in the downloads folder.";
            try { if (File.Exists(c.Done)) File.Delete(c.Done); if (Directory.Exists(p)) Directory.Delete(p, true); foreach (var f in new[] { p, p + ".part" }) if (File.Exists(f)) File.Delete(f); return null; } catch (Exception e) { return e.Message; } finally { Count++; }
        }
    }

    /// <summary>Runs 1 method for 1 person. The method writes what it is doing into a status file, which Status holds.</summary>
    public static class Builder
    {
        public static JObject Status { get; private set; } public static Face For { get; internal set; } public static string Version { get; private set; } public static bool Running => _p != null; public static string Log { get; private set; } public static int Count { get; private set; }
        private static Proc _p; private static string _work, _file; private static DateTime _read; private static bool _stop; private static string _key;
        internal static Dictionary<string, string> Env() { var e = Always(); if (Card.Number is string n) e["HIP_VISIBLE_DEVICES"] = n; return e; }      // of 2 AMD chips only the one that builds
        private static Dictionary<string, string> Always() => new Dictionary<string, string> { ["FACELAB_GAME"] = Paths.Game, ["FACELAB_DOWNLOADS"] = Paths.Downloads, ["CUDA_CACHE_PATH"] = Paths.CardCache, ["CUDA_CACHE_MAXSIZE"] = "4294967296", ["PYTORCH_ENABLE_XPU_FALLBACK"] = "1", ["PYTHONNOUSERSITE"] = "1", ["PYTHONDONTWRITEBYTECODE"] = "1", ["PYTHONUTF8"] = "1" };

        /// <summary>What waits to be built, the next one first. It is gone when the game closes; the photos stay, of course.</summary>
        internal class Waiting { public Face Face; public Method Method; }
        internal static readonly List<Waiting> Queue = new List<Waiting>(); private static int _ended;
        /// <summary>What went wrong since the game started, by folder of the model.</summary>
        internal static readonly Dictionary<string, string> Failed = new Dictionary<string, string>();
        /// <summary>How many there are in this round, and which of them is being built.</summary>
        internal static int Total => _ended + (Running ? 1 : 0) + Queue.Count; internal static int Number => _ended + 1;
        internal static int PlaceOf(Face f) { var i = Queue.FindIndex(x => x.Face.Folder == f.Folder); return i < 0 ? 0 : _ended + (Running ? 1 : 0) + i + 1; }
        internal static void Add(Face f, Method m) { if (PlaceOf(f) > 0 || Running && For.Folder == f.Folder) return; if (!Running && Queue.Count == 0) _ended = 0; Failed.Remove(f.Folder); Queue.Add(new Waiting { Face = f, Method = m }); Count++; }
        internal static void Remove(Face f) { if (Queue.RemoveAll(x => x.Face.Folder == f.Folder) > 0) Count++; }
        private static void Next()
        {
            if (Queue.Count == 0 || Setup.Running) return; var q = Queue[0]; Queue.RemoveAt(0); if (!Directory.Exists(q.Face.Folder) || q.Face.Head() != null) { Count++; return; }
            try { Start(q.Face, q.Method); } catch (Exception e) { _p = null; _ended++; Failed[q.Face.Folder] = "The build could not start: " + e.Message; Setup.Log("build: " + e); Count++; }
        }

        private static void Start(Face f, Method m)
        {
            if (Running || Setup.Running) return; var key = f.Key(); _key = key; Tidy(); For = f; Version = f.NextVersion(); _stop = false; _work = Path.Combine(Paths.Work, key); Directory.CreateDirectory(_work); _file = Path.Combine(_work, "status.json"); Status = null; Log = Path.Combine(Paths.Logs, $"{DateTime.Now:yyyy-MM-dd_HHmmss}_{key}.log");
            _asked = null; if (HelperFor(m)) try { Ask(m, key); Count++; return; } catch (Exception x) { Setup.Log("helper: " + x.Message); } StopHelper(); Run(m, key); Count++;
        }
        private static void Run(Method m, string key)
        {
            _work = Path.Combine(Paths.Work, key); Directory.CreateDirectory(_work); _file = Path.Combine(_work, "status.json"); _p = new Proc(Paths.Python, new[] { "-B", Path.Combine(Paths.Generator, "run_method.py"), m.Folder, For.Folder, Version, key }, Log, WorkEnv(_work), m.Folder);
        }
        private static Dictionary<string, string> WorkEnv(string work) { Directory.CreateDirectory(Paths.CardCache); var e = Env(); e["FACELAB_WORK"] = work; e["FACELAB_STATUS"] = Path.Combine(work, "status.json"); e["FACELAB_PREP"] = Paths.FromGame; return e; }

        // ---- the helper: while FaceLab is open, a process has the networks loaded already and waits for 1 build. It ends with that build, so nothing of one person reaches the next. Without it a build just starts slower
        private static Proc _helper; private static string _helperWork, _helperOf, _helperLog; private static Method _asked;
        private static bool HelperFor(Method m) => _helper != null && !_helper.Exited && _helperOf == m.Folder;
        /// <summary>Called every now and then while the page with the models is open. m: the method that is chosen.</summary>
        internal static void Prepare(Method m)
        {
            if (Running || Queue.Count > 0) return; if (Setup.Running || m == null || !File.Exists(Path.Combine(m.Folder, "warm.py"))) { StopHelper(); return; } if (HelperFor(m)) return; if (_helper != null && _helperOf == m.Folder && _helper.Exited && _tired == m.Folder) return; StopHelper(); if (Setup.Missing(m).Count > 0) return;
            try
            {
                _helperWork = Path.Combine(Paths.Work, "next_" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(_helperWork); _helperLog = Path.Combine(Paths.Logs, $"{DateTime.Now:yyyy-MM-dd_HHmmss}_next.log"); var e = WorkEnv(_helperWork); e["FACELAB_PARENT"] = System.Diagnostics.Process.GetCurrentProcess().Id.ToString();
                _helperOf = _tired = m.Folder; _helper = new Proc(Paths.Python, new[] { "-B", Path.Combine(Paths.Generator, "run_method.py"), "--wait", m.Folder }, _helperLog, e, m.Folder);
            }
            catch (Exception x) { Setup.Log("helper: " + x.Message); StopHelper(); }
        }
        internal static string HelperState => (_helper == null ? "none" : _helper.Exited ? "ended" : "waiting, " + _helper.Last) + (Running ? _asked != null ? " | build with the helper" : " | build without" : "");
        private static string _tired;      // a helper that ended by itself is not started again and again
        internal static void StopHelper() { if (_helper != null) { _helper.Stop(); _helper.Wait(); _helper.Dispose(); _helper = null; } _helperOf = null; if (_helperWork != null && _helperWork != _work) try { if (Directory.Exists(_helperWork)) Directory.Delete(_helperWork, true); } catch (Exception) { } _helperWork = null; }
        private static void Ask(Method m, string key)
        {
            var r = Path.Combine(_helperWork, "request.json"); File.WriteAllText(r + ".tmp", new JObject { ["person"] = For.Folder, ["version"] = Version, ["key"] = key }.ToString()); File.Move(r + ".tmp", r);
            _p = _helper; _work = _helperWork; _file = Path.Combine(_work, "status.json"); Log = _helperLog; _asked = m; _helper = null; _helperOf = _helperWork = _tired = null;
        }
        public static void Stop() { _stop = true; _p?.Stop(); }
        // pictures of the last build are shown from its work folder until the next one starts
        private static void Tidy() { try { if (Directory.Exists(Paths.Work)) foreach (var d in Directory.GetDirectories(Paths.Work)) if (d != _helperWork && !(PhotoCheck.Running && Path.GetFileName(d) == "photo_check")) Directory.Delete(d, true); } catch (Exception) { } }

        /// <summary>Called every frame. True when something new can be shown.</summary>
        public static bool Tick()
        {
            if (_p == null) { Next(); return false; } var done = _p.Exited; var news = done; try { var t = File.GetLastWriteTimeUtc(_file); if (File.Exists(_file) && (done || t != _read)) { string s; using (var f = new FileStream(_file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f)) s = r.ReadToEnd(); Status = JObject.Parse(s); _read = t; news = true; } } catch (Exception) { }
            if (!done) return news;
            _p.Wait(); var last = _p.Last; _p.Dispose(); _p = null; if (_asked != null && !_stop && !File.Exists(_file)) { Setup.Log("the helper ended before the build: " + last); var m = _asked; _asked = null; Run(m, _key); return true; } if (Status == null) Status = new JObject(); if (_stop) { Status["state"] = "stopped"; Status["error"] = "Stopped."; } else if ((string)Status["state"] == "working" || Status["state"] == null) { Status["state"] = "error"; Status["error"] = "The method ended unexpectedly: " + last; }
            var part = Path.Combine(For.Versions, Version + ".part"); try { if (Directory.Exists(part)) Directory.Delete(part, true); } catch (Exception) { }
            if ((string)Status["state"] == "done") { Installer.Sync(); Models.Load(); Tidy(); } else { if (!_stop) { Failed[For.Folder] = (string)Status["error"]; Setup.Log(For.Name + ": " + Failed[For.Folder]); } } _ended++; Count++; return true;
        }
    }
}
