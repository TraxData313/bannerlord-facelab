using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Newtonsoft.Json.Linq;

namespace FaceLabClone
{
    /// <summary>
    /// Which graphics card builds the faces, and so which PyTorch is installed. An NVIDIA card always comes first and gets what it always got. Without one, an AMD card from generator/amd.json gets AMD's PyTorch, and an Intel Arc card gets Intel's, from generator/intel.json.
    /// The recipe for AMD cards is from kaidome (github.com/mrcngg). For tests: FACELAB_CARD = nvidia, none, arc or a chip like gfx1201.
    /// </summary>
    internal static class Card
    {
        /// <summary>A kind of AMD or Intel chip, with everything it needs to be installed. Deepest: how long the path of the downloads folder may be, because Windows takes 259 letters with the name of the longest file.</summary>
        internal class Chip { public string Maker, Name, Cards; public int Deepest; public bool Official; internal bool Intel => Maker == "Intel"; public List<JObject> Files; internal long Size; internal long Download => Files.Sum(x => (long)x["size"]); }
        private static readonly Lazy<Chip> _chip = new Lazy<Chip>(Look);
        /// <summary>The AMD or Intel chip that builds, or null: then there is an NVIDIA card, or none that can.</summary>
        internal static Chip Other => _chip.Value;
        internal static bool Nvidia => _nvidia.Value;
        private static readonly Lazy<bool> _nvidia = new Lazy<bool>(() => Forced != "" ? Forced == "nvidia" : File.Exists(Path.Combine(Environment.SystemDirectory, "nvcuda.dll")) && (Has("10DE") || !Has("1002") && !Arcs.Any() || Counted()));
        /// <summary>The driver file stays behind when somebody changes to another card. So when Windows only names an AMD or Intel Arc card, the driver itself is asked.</summary>
        private static bool Counted() { try { return cuInit(0) == 0 && cuDeviceGetCount(out var n) == 0 && n > 0; } catch (Exception) { return false; } }
        [DllImport("nvcuda.dll")] private static extern int cuInit(uint flags);
        [DllImport("nvcuda.dll")] private static extern int cuDeviceGetCount(out int n);
        private static string Forced => (Environment.GetEnvironmentVariable("FACELAB_CARD") ?? "").Trim().ToLowerInvariant();

        private static Chip Look()
        {
            try
            {
                if (Nvidia || Forced == "none") return null; var all = All("AMD", "amd.json").Concat(All("Intel", "intel.json")).ToList(); if (Forced != "") return all.FirstOrDefault(x => x.Name == Forced);
                var arc = Arcs.Any() ? all.First(x => x.Intel) : null; if (arc != null) Setup.Log("Intel card: " + string.Join(", ", Screens.Select(x => x.Key))); if (!Has("1002")) return arc;
                var names = ClInfo(); if (names.Count == 0) names = Screens.Where(x => x.Value.Contains("VEN_1002")).Select(x => ByName(x.Key)).ToList();
                var c = all.FirstOrDefault(x => !x.Intel && names.Contains(x.Name)); Setup.Log($"AMD card: {string.Join(", ", Screens.Select(x => x.Key))} | {string.Join(", ", names)} | {(c == null ? "none that can build" : "can use " + c.Name)}"); return arc != null && (c == null || InProcessor.Contains(c.Name) && Arcs.Any(ArcCard)) ? arc : c;
            }
            catch (Exception e) { Setup.Log("card: " + e.Message); return null; }
        }
        /// <summary>AMD graphics that are a part of the processor. A real Arc card goes before them, and every other AMD card before Intel.</summary>
        private static readonly string[] InProcessor = { "gfx1151", "gfx1150", "gfx1152", "gfx1153", "gfx1103" };
        /// <summary>Intel's PyTorch works with everything Intel calls Arc: the cards, and the graphics in some Core Ultra processors. Older ones are "UHD", "Iris" or only "Graphics".</summary>
        private static IEnumerable<string> Arcs => Screens.Where(x => x.Value.Contains("VEN_8086") && Regex.IsMatch(x.Key, @"\bArc\b", RegexOptions.IgnoreCase)).Select(x => x.Key);
        /// <summary>A card of its own, like "Intel(R) Arc(TM) B580 Graphics", "A770M" or "Pro B50". Not the processors: "Arc(TM) Graphics", "140V", "140T", "B390".</summary>
        internal static bool ArcCard(string s) => Regex.IsMatch(s, @"\bArc\b.*\b(Pro\s+[AB]\d+|A\d{3}|B[5-9]\d{2})M?\b", RegexOptions.IgnoreCase);
        /// <summary>The best one first, as in the file.</summary>
        private static List<Chip> All(string maker, string file)
        {
            var j = JObject.Parse(File.ReadAllText(Path.Combine(Paths.Generator, file))); var shared = j["shared"].Cast<JObject>().ToList();
            return j["chips"].Select(x => new Chip { Maker = maker, Deepest = (int?)j["deepest"] ?? Longest, Name = (string)x["chip"], Cards = (string)x["cards"], Official = (bool)x["official"], Size = (long)x["disk"], Files = shared.Concat(x["files"].Cast<JObject>()).ToList() }).ToList();
        }
        /// <summary>Asks clinfo, which comes with AMD's driver, for the names of the chips.</summary>
        private static List<string> ClInfo()
        {
            var f = Path.Combine(Environment.SystemDirectory, "clinfo.exe"); if (!File.Exists(f)) return new List<string>();
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(f) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    var t = p.StandardOutput.ReadToEndAsync(); if (!t.Wait(10000)) { try { p.Kill(); } catch (Exception) { } return new List<string>(); }
                    return Regex.Matches(t.Result, @"^\s*(?:Device )?Name:?\s+(gfx[0-9a-f]+)", RegexOptions.Multiline).Cast<Match>().Select(x => x.Groups[1].Value).Distinct().ToList();
                }
            }
            catch (Exception e) { Setup.Log("clinfo: " + e.Message); return new List<string>(); }
        }
        /// <summary>Only when clinfo is missing, and only names that can mean 1 chip: the ones of laptops often mean another.</summary>
        internal static string ByName(string s)
        {
            foreach (var (n, chip) in new[] { ("9070( XT| GRE)?", "gfx1201"), ("90[56]0( XT)?", "gfx1200"), ("7900 (XTX|XT|GRE)", "gfx1100"), ("7[78]00 XT", "gfx1101"), ("7600( XT)?", "gfx1102"), ("(6800|6[89]00 XT|6950 XT)", "gfx1030"), ("67[05]0 XT", "gfx1031"), ("66[05]0( XT)?", "gfx1032") })
                if (Regex.IsMatch(s, @"\bRX " + n + @"\s*(\d+ ?GB)?$", RegexOptions.IgnoreCase)) return chip;
            return "";
        }

        /// <summary>How long the path of the downloads folder may be with an AMD card: Windows takes 259 letters, the longest file of AMD has 164, and "\\python\\env\\Lib\\site-packages\\" is between them.</summary>
        internal const int Longest = 64;
        /// <summary>What is wrong with a folder for the downloads, or "". The files for NVIDIA cards have shorter names.</summary>
        internal static string TooDeep(string downloads) { var n = Path.GetFullPath(downloads).TrimEnd('\\').Length; return Other == null || n <= Other.Deepest ? "" : $"{Other.Maker}'s files have very long names, so the path of the downloads folder can have {Other.Deepest} letters at most. This one has {n}:\n{downloads}"; }

        // ---- what is installed: card.txt beside Python says "amd <chip> <number of the card>" or "intel arc 0". Without it, it is the one for NVIDIA cards
        private static string Note => Path.Combine(Paths.PythonDir, "card.txt");
        private static string[] Noted { get { try { return File.Exists(Note) ? File.ReadAllText(Note).Trim().Split(' ') : null; } catch (Exception) { return null; } } }
        /// <summary>False when the installed PyTorch is for another card than the one that is here now.</summary>
        internal static bool Fits { get { var n = Noted; return Other == null ? n == null || !Nvidia : n != null && n.Length == 3 && n[1] == Other.Name; } }
        internal static void Keep(string number) => File.WriteAllText(Note, $"{Other.Maker.ToLowerInvariant()} {Other.Name} {number}");
        internal static void Forget() { if (File.Exists(Note)) File.Delete(Note); }
        /// <summary>The number of the AMD card for PyTorch, or null. Intel's PyTorch needs none: it leaves the graphics of the processor out by itself when there is a card.</summary>
        internal static string Number { get { var n = Noted; return n != null && n.Length == 3 && n[0] == "amd" ? n[2] : null; } }

        /// <summary>What a player with this card should know, or "".</summary>
        internal static string Text(long memory)
        {
            if (!Nvidia && Other == null) return "No graphics card that can build was found. Building needs an NVIDIA card, an AMD card from the RX 6000 series on, or an Intel Arc card. Finished models work on every card.";
            var s = memory > 0 && memory < 7500 ? $"Your graphics card has {memory / 1024.0:0} GB of memory. Building was tested with 16 GB and needs about 6 GB free, so it may run out of memory." : ""; if (Nvidia) return s;
            if (Other.Intel) return (s + (Forced != "" || Arcs.Any(ArcCard) ? " Building with Intel Arc cards is new. It needs Windows 11 and Intel's newest driver." + (Arcs.Any(x => Regex.IsMatch(x, @"\bA\d{2,3}M?\b")) ? " Nobody has tried it with an Arc A card yet." : "") : " Building with the Arc graphics of a processor was never tested. It will be slow, or may not work.")).Trim();
            return (s + (Other.Official ? " Building with AMD cards is new. It needs Windows 11 and AMD's newest driver." : $" AMD doesn't officially support building with cards like yours ({Other.Cards}), so it may not work.")).Trim();
        }
        /// <summary>The last answer of Help, so the screen knows this error from others.</summary>
        internal static string Said { get; private set; }
        /// <summary>Why the PyTorch of AMD or Intel may not run although it is there.</summary>
        internal static string Help()
        {
            var sac = false; try { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\CI\Policy")) sac = (k?.GetValue("VerifiedAndReputablePolicyState") as int? ?? 0) == 1; } catch (Exception) { }
            var m = Other.Maker; return Said = $"{m}'s PyTorch is installed, but it can't use your card. " + (sac ? $"Smart App Control of Windows is on, and it can block parts of {m}'s PyTorch." : $"Install {m}'s newest driver{(Other.Intel ? "" : " (Adrenalin)")}, restart the computer and press the button again.") + $" FaceLab needs Windows 11 for {m} cards. More in {Path.Combine(Paths.Logs, "setup.log")}";
        }

        // ---- the graphics cards Windows knows: name and device id
        private static List<KeyValuePair<string, string>> _screens;
        private static List<KeyValuePair<string, string>> Screens
        {
            get
            {
                if (_screens != null) return _screens; var r = new List<KeyValuePair<string, string>>(); var d = new Display { Size = Marshal.SizeOf(typeof(Display)) };
                for (uint i = 0; EnumDisplayDevices(null, i, ref d, 0); i++) { if (!r.Any(x => x.Value == d.Id)) r.Add(new KeyValuePair<string, string>((d.Text ?? "").Trim(), (d.Id ?? "").ToUpperInvariant())); d.Size = Marshal.SizeOf(typeof(Display)); }
                return _screens = r;
            }
        }
        private static bool Has(string maker) => Screens.Any(x => x.Value.Contains("VEN_" + maker));
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct Display { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public uint State; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device, uint i, ref Display d, uint flags);
    }
}
