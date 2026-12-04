using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace BoWeather
{
    /// <summary>
    /// Finds which monitors are covered by a fullscreen window (a game, or a video in fullscreen).
    /// Every visible top-level window is checked, not only the active one, so clicking another
    /// monitor does not bring the weather back over a film that is still playing fullscreen.
    /// </summary>
    public static class FullscreenDetector
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetClassName(IntPtr hWnd, StringBuilder cls, int max);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out RECT value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const int DWMWA_CLOAKED = 14;
        private const int Tolerance = 5;

        private static readonly uint OwnPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;

        /// <summary>True if the window rectangle covers the whole monitor (taskbar included).</summary>
        public static bool CoversMonitor(Rectangle window, Rectangle monitor)
        {
            return window.Left <= monitor.Left + Tolerance &&
                   window.Top <= monitor.Top + Tolerance &&
                   window.Right >= monitor.Right - Tolerance &&
                   window.Bottom >= monitor.Bottom - Tolerance;
        }

        /// <summary>For each monitor, whether some fullscreen window covers it.</summary>
        public static bool[] Scan(Rectangle[] monitors)
        {
            bool[] result = new bool[monitors.Length];
            List<Rectangle> fullscreenRects = new List<Rectangle>();
            StringBuilder cls = new StringBuilder(128);

            EnumWindows(delegate(IntPtr h, IntPtr lp)
            {
                try
                {
                    if (!IsWindowVisible(h) || IsIconic(h)) return true;

                    uint pid;
                    GetWindowThreadProcessId(h, out pid);
                    if (pid == OwnPid) return true;   // our own overlays and panels

                    // Click-through overlays, tool and no-activate windows are not something you watch
                    int ex = GetWindowLong(h, GWL_EXSTYLE);
                    if ((ex & (WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) != 0) return true;

                    int cloaked;
                    if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0) return true;

                    cls.Length = 0;
                    GetClassName(h, cls, cls.Capacity);
                    string c = cls.ToString();
                    if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd" ||
                        c.Contains("ControlCenter") || c.Contains("Flyout") || c.Contains("Island") ||
                        c == "Windows.UI.Core.CoreWindow")
                    {
                        return true;
                    }

                    RECT r;
                    if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) != 0)
                    {
                        if (!GetWindowRect(h, out r)) return true;
                    }
                    Rectangle wr = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                    if (wr.Width > 200 && wr.Height > 200) fullscreenRects.Add(wr);
                }
                catch { }
                return true;
            }, IntPtr.Zero);

            for (int m = 0; m < monitors.Length; m++)
            {
                for (int i = 0; i < fullscreenRects.Count && !result[m]; i++)
                {
                    if (CoversMonitor(fullscreenRects[i], monitors[m])) result[m] = true;
                }
            }
            return result;
        }
    }
}
