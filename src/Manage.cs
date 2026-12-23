using System;
using System.IO;
using System.Runtime.InteropServices;

namespace FaceLabClone
{
    /// <summary>Deleting. Everything goes to the Recycle Bin, never away for good.</summary>
    public static class Manage
    {
        /// <summary>Moves 1 file or folder inside root to the Recycle Bin. Returns null, or what went wrong.</summary>
        public static string ToBin(string p, string root)
        {
            if (!Paths.Inside(p, root)) return "This is not in the folder of the models: " + p;
            var o = new Op { func = 3, from = Path.GetFullPath(p) + "\0\0", flags = 0x40 | 0x10 | 0x400 | 0x4 | 0x4000 };      // delete, to the bin, no windows; and rather fail than delete for good
            var r = SHFileOperation(ref o); return r != 0 || o.aborted || Directory.Exists(p) || File.Exists(p) ? "Windows could not move it to the Recycle Bin (" + r + ")." : null;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct Op { public IntPtr hwnd; public uint func; public string from, to; public ushort flags; [MarshalAs(UnmanagedType.Bool)] public bool aborted; public IntPtr map; public string title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHFileOperation(ref Op op);
    }
}
