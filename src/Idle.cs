using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FaceLabClone
{
    /// <summary>Is the player doing something in the game right now?</summary>
    internal static class Idle
    {
        [StructLayout(LayoutKind.Sequential)] private struct Last { public uint Size, Time; }
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref Last l);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr w, out uint process);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr w);
        private static readonly uint _me = (uint)Process.GetCurrentProcess().Id;
        /// <summary>Seconds since the last key or mouse movement. What happens in other programs doesn't count.</summary>
        internal static double Seconds { get { GetWindowThreadProcessId(GetForegroundWindow(), out var p); if (p != _me) return 1000; var l = new Last { Size = 8 }; return GetLastInputInfo(ref l) ? unchecked((uint)Environment.TickCount - l.Time) / 1000.0 : 1000; } }
        /// <summary>A minimised game draws nothing, so there is nothing to take a picture of.</summary>
        internal static bool Minimised { get { var w = Process.GetCurrentProcess().MainWindowHandle; return w != IntPtr.Zero && IsIconic(w); } }
    }
}
