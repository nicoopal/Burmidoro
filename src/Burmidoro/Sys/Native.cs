using System;
using System.Runtime.InteropServices;

namespace Burmidoro.Sys
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("gdi32.dll")] public static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, out uint pcFonts);

        public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;

        /// <summary>Tiempo desde la última vez que se tocó el teclado o el mouse.</summary>
        public static TimeSpan IdleTime()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            uint now = (uint)Environment.TickCount;
            return TimeSpan.FromMilliseconds(unchecked(now - info.dwTime));
        }
    }

    /// <summary>
    /// "No molestar" de Windows. No hay una API pública: se usa el estado WNF que usa el propio
    /// shell para el Asistente de concentración. Es experimental: si falla, se ofrece abrir Ajustes.
    /// </summary>
    static class WindowsDnd
    {
        [DllImport("ntdll.dll")]
        static extern int NtUpdateWnfStateData(ref ulong stateName, byte[] buffer, int length, IntPtr typeId, IntPtr explicitScope, uint matchingChangeStamp, int checkStamp);

        [DllImport("ntdll.dll")]
        static extern int NtQueryWnfStateData(ref ulong stateName, IntPtr typeId, IntPtr explicitScope, out uint changeStamp, byte[] buffer, ref int bufferSize);

        const ulong WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED = 0x0D83063EA3BF1C75;

        /// <summary>0 = apagado, 1 = solo prioridad, 2 = solo alarmas. Null si no se pudo leer.</summary>
        public static int? Read()
        {
            try
            {
                ulong name = WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED;
                var buf = new byte[4]; int size = 4;
                int st = NtQueryWnfStateData(ref name, IntPtr.Zero, IntPtr.Zero, out _, buf, ref size);
                if (st != 0) return null;
                return size >= 4 ? BitConverter.ToInt32(buf, 0) : 0;
            }
            catch { return null; }
        }

        public static bool Write(int profile)
        {
            try
            {
                ulong name = WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED;
                var buf = BitConverter.GetBytes(profile);
                return NtUpdateWnfStateData(ref name, buf, buf.Length, IntPtr.Zero, IntPtr.Zero, 0, 0) == 0;
            }
            catch { return false; }
        }

        public static void OpenSettings()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true }); } catch { }
        }
    }
}
