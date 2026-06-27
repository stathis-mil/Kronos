using System;
using System.Runtime.InteropServices;

namespace Kronos.Services.Interop
{
    /// <summary>Global idle (πληκτ/πόντα Windows) — για κλειδίωμα σύνδεσης (αδράνεια).</summary>
    internal static class UserIdleTime
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LastInputInfo plii);

        [DllImport("kernel32.dll")]
        private static extern uint GetTickCount();

        public static int IdleSeconds
        {
            get
            {
                var s = new LastInputInfo { cbSize = (uint)Marshal.SizeOf<LastInputInfo>() };
                if (!GetLastInputInfo(ref s)) return 0;
                return (int)((GetTickCount() - s.dwTime) / 1000u);
            }
        }
    }
}
