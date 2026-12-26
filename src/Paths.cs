using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>Every folder FaceLab uses. FACELAB_HOME puts both big folders somewhere else, for tests.</summary>
    public static class Paths
    {
        private static readonly string Home = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FACELAB_HOME")) ? null : Path.GetFullPath(Environment.GetEnvironmentVariable("FACELAB_HOME"));
        public static readonly string Module = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(Paths).Assembly.Location), "..", ".."));
        public static readonly string Game = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", ".."));
        /// <summary>What belongs to the player: photos, faces, own methods, settings.</summary>
        public static readonly string Mine = string.IsNullOrEmpty(Home) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "FaceLab") : Path.Combine(Home, "documents");
        public static string Faces => Path.Combine(Mine, "faces");
        public static string MyMethods => Path.Combine(Mine, "methods");
        private static string SettingsFile => Path.Combine(Mine, "settings.json");
        /// <summary>What can be downloaded again at any time. Not in Documents, which may be synchronised to a cloud.</summary>
        public static string Downloads { get; private set; } = ReadDownloads();
        public static string Networks => Path.Combine(Downloads, "networks");
        public static string FromGame => Path.Combine(Downloads, "from_your_game");
        public static string Shapes => Path.Combine(Downloads, "face_shapes");
        public static string PythonDir => Path.Combine(Downloads, "python");
        public static string Python => Path.Combine(PythonDir, "env", "Scripts", "python.exe");
        public static string Work => Path.Combine(Downloads, "work");
        /// <summary>The NVIDIA driver keeps here what it has translated for this card. Its shared folder is often full, and then every build waits 13 seconds longer.</summary>
        public static string CardCache => Path.Combine(Downloads, "gpu_cache");
        public static string Logs => Path.Combine(Downloads, "logs");
        public static string Generator => Path.Combine(Module, "generator");

        /// <summary>Where the downloads go when the player chooses nothing.</summary>
        internal static string Standard => string.IsNullOrEmpty(Home) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Mount and Blade II Bannerlord", "FaceLab") : Path.Combine(Home, "downloads");
        private static string ReadDownloads()
        {
            try { var s = File.Exists(SettingsFile) ? (string)JObject.Parse(File.ReadAllText(SettingsFile))["downloads"] : null; if (!string.IsNullOrWhiteSpace(s) && Path.IsPathRooted(s)) return s; } catch (Exception) { }
            return Standard;
        }
        public static void SetDownloads(string d) { Directory.CreateDirectory(d); Set("downloads", d); Downloads = d; }
        private static JObject Settings() { try { return File.Exists(SettingsFile) ? JObject.Parse(File.ReadAllText(SettingsFile)) : new JObject(); } catch (Exception) { return new JObject(); } }
        private static void Set(string k, JToken v) { var s = Settings(); s[k] = v; Directory.CreateDirectory(Mine); File.WriteAllText(SettingsFile, s.ToString()); }
        /// <summary>The photo guide opens by itself with the first new model, until the player has closed it once.</summary>
        public static bool GuideSeen { get { try { return (bool?)Settings()["guide_seen"] == true; } catch (Exception) { return false; } } set { try { Set("guide_seen", value); } catch (Exception) { } } }

        /// <summary>The example models that were added once already, also those the player has deleted since.</summary>
        public static List<string> Examples { get { try { return (Settings()["examples"] as JArray)?.Select(x => (string)x).ToList() ?? new List<string>(); } catch (Exception) { return new List<string>(); } } set { try { Set("examples", new JArray(value)); } catch (Exception) { } } }

        /// <summary>The name the player gave for the models they share, or "".</summary>
        public static string Author { get { try { return (string)Settings()["author"] ?? ""; } catch (Exception) { return ""; } } set { try { Set("author", value); } catch (Exception) { } } }

        /// <summary>True when p is really inside root, not root itself. Checked before anything is deleted.</summary>
        public static bool Inside(string p, string root) => Path.GetFullPath(p).TrimEnd('\\').StartsWith(Path.GetFullPath(root).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        public static long Size(string p)
        {
            try { if (File.Exists(p)) return new FileInfo(p).Length; if (!Directory.Exists(p)) return 0; } catch (Exception) { return 0; }
            long n = 0; var todo = new Stack<string>(); todo.Push(p);
            while (todo.Count > 0) { var d = todo.Pop(); try { foreach (var f in new DirectoryInfo(d).EnumerateFileSystemInfos()) if (f is FileInfo i) n += i.Length; else if ((f.Attributes & FileAttributes.ReparsePoint) == 0) todo.Push(f.FullName); } catch (Exception) { } }
            return n;
        }
        public static string Mb(long b) => b >= 1000000000 ? (b / 1e9).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB" : b >= 1000000 ? (b / 1e6).ToString("0") + " MB" : b > 0 ? Math.Max(1, b / 1000) + " KB" : "0 MB";
        public static long Free(string p) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(p))).AvailableFreeSpace; } catch (Exception) { return long.MaxValue; } }
        public static void Show(string p) { if (Testing) { Setup.Log("folder " + p); return; } try { while (!Directory.Exists(p) && !File.Exists(p)) p = Path.GetDirectoryName(p); Process.Start("explorer.exe", File.Exists(p) ? "/select,\"" + p + "\"" : "\"" + p + "\""); } catch (Exception) { } }
        private static bool Testing => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("FACELAB_TEST"));
        /// <summary>Opens a page in the player's browser. In tests nothing opens, it is only written down.</summary>
        public static void Web(string url) { Setup.Log("page " + url); if (Testing) return; try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) { Setup.Log(e.Message); } }
        public static string GameVersion()
        {
            try { return System.Xml.Linq.XElement.Load(Path.Combine(Game, "bin", "Win64_Shipping_Client", "Version.xml")).Element("Singleplayer").Attribute("Value").Value + " " + new FileInfo(Path.Combine(Game, "Modules", "Native", "AssetPackages", "core_game.tpac")).Length; } catch (Exception) { return "unknown"; }
        }
    }
}
