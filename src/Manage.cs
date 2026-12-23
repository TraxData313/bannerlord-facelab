using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using TaleWorlds.Core;

namespace FaceLabClone
{
    /// <summary>What the player can do with an entry of the models folder: save over a saved look, rename, delete to the Recycle Bin, see its photos. No screen code.</summary>
    public static class Manage
    {
        private const string NameFile = "name.txt";
        /// <summary>The folder that belongs to this entry alone.</summary>
        public static string Own(Model m) => m.Look == null ? m.Folder : Path.Combine(Path.GetDirectoryName(m.Folder), m.Id.Substring(m.Id.IndexOf('/') + 1));
        public static string GivenName(string folder) { try { var f = Path.Combine(folder, NameFile); var s = File.Exists(f) ? File.ReadAllText(f).Trim() : ""; return s == "" ? null : s; } catch (Exception) { return null; } }
        public static bool IsFemale(Model m) => m?.Folder != null && Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(m.Folder)))).Equals("female", StringComparison.OrdinalIgnoreCase);

        /// <summary>Null = fine, else what is wrong with this name.</summary>
        public static string NameProblem(string s) => string.IsNullOrWhiteSpace(s) ? "Please type a name." : s.Trim().Length > 40 ? "At most 40 characters." : null;
        public static void Rename(Model m, string name) { File.WriteAllText(Path.Combine(Own(m), NameFile), name.Trim()); Models.Load(); }

        /// <summary>Only a saved look can be written over. The generated face is never touched.</summary>
        public static void Overwrite(Model m, BodyProperties p)
        {
            if (m.Look == null) throw new InvalidOperationException("the generated face is never overwritten"); var f = Path.Combine(Own(m), "look.xml"); var t = f + ".new";
            new XElement("Look", new XAttribute("head", Path.GetFileName(m.Folder)), XElement.Parse(p.ToString())).Save(t); File.Replace(t, f, f + ".before"); Models.Load();
        }

        /// <summary>The saved looks that sit on this generated head and make no sense without it.</summary>
        public static List<Model> On(Model m) => m.Look != null ? new List<Model>() : Models.All.Where(x => x.Look != null && x.Head == m.Id).ToList();

        /// <summary>Moves the entry (and the looks on it) to the Recycle Bin. The photos stay. Returns null, or what went wrong.</summary>
        public static string Recycle(Model m)
        {
            var root = Path.GetFullPath(Models.Folder).TrimEnd('\\', '/') + "\\";
            foreach (var d in On(m).Concat(new[] { m }).Select(x => Path.GetFullPath(Own(x))))
            {
                if (!d.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(Path.GetDirectoryName(d)).Equals("versions", StringComparison.OrdinalIgnoreCase)) return "This is not a version folder: " + d;
                var o = new Op { func = 3, from = d + "\0\0", flags = 0x40 | 0x10 | 0x400 | 0x4 | 0x4000 };      // delete, to the bin, no windows; and rather fail than delete for good
                var r = SHFileOperation(ref o); if (r != 0 || o.aborted || Directory.Exists(d)) { Models.Load(); return "Windows could not move it to the Recycle Bin (" + r + ")."; }
            }
            Models.Load(); return null;
        }

        /// <summary>Moves 1 file or folder inside root to the Recycle Bin. Returns null, or what went wrong.</summary>
        public static string ToBin(string p, string root)
        {
            if (!Paths.Inside(p, root)) return "This is not in the folder of the faces: " + p;
            var o = new Op { func = 3, from = Path.GetFullPath(p) + "\0\0", flags = 0x40 | 0x10 | 0x400 | 0x4 | 0x4000 }; var r = SHFileOperation(ref o); return r != 0 || o.aborted || Directory.Exists(p) || File.Exists(p) ? "Windows could not move it to the Recycle Bin (" + r + ")." : null;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct Op { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; [MarshalAs(UnmanagedType.Bool)] public bool aborted; public IntPtr map; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperation(ref Op op);

        private static readonly string[] Ext = { ".png", ".jpg", ".jpeg" };
        public static List<string> Photos(Model m)
        {
            try { var d = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(m.Folder)), "inputs"); return Directory.GetFiles(d).Where(x => Ext.Contains(Path.GetExtension(x).ToLowerInvariant())).OrderBy(x => x).ToList(); } catch (Exception) { return new List<string>(); }
        }
    }
}
