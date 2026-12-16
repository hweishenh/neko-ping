using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace NekoPing
{
    public static class Win32Interop
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int SW_RESTORE = 9;
        public const int SW_SHOW = 5;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        private const int VK_LBUTTON = 0x01;
        private const int VK_RBUTTON = 0x02;
        private const int VK_MBUTTON = 0x04;

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern IntPtr GetShellWindow();

        [DllImport("user32.dll")]
        public static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        private const int QUNS_BUSY = 2;
        private const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
        private const int QUNS_PRESENTATION_MODE = 4;

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int pquns);

        public static List<string> GetTargetWindowTitles(IList<string> targetProcesses)
        {
            List<string> titles = new List<string>();
            if (targetProcesses == null || targetProcesses.Count == 0) return titles;

            HashSet<uint> targetPids = new HashSet<uint>();
            for (int i = 0; i < targetProcesses.Count; i++)
            {
                string procName = targetProcesses[i];
                if (string.IsNullOrWhiteSpace(procName)) continue;
                Process[] procs = null;
                try
                {
                    procs = Process.GetProcessesByName(procName.Trim());
                    for (int j = 0; j < procs.Length; j++)
                    {
                        targetPids.Add((uint)procs[j].Id);
                    }
                }
                catch
                {
                }
                finally
                {
                    if (procs != null)
                    {
                        for (int j = 0; j < procs.Length; j++)
                        {
                            try { procs[j].Dispose(); } catch { }
                        }
                    }
                }
            }

            if (targetPids.Count == 0) return titles;

            try
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    if (!targetPids.Contains(pid)) return true;

                    int len = GetWindowTextLength(hWnd);
                    if (len <= 0) return true;
                    StringBuilder sb = new StringBuilder(len + 1);
                    GetWindowText(hWnd, sb, sb.Capacity);
                    string raw = sb.ToString().Trim();
                    if (string.IsNullOrWhiteSpace(raw)) return true;

                    // Strip trailing " - Antigravity" / " — Antigravity" if present
                    string cleaned = raw;
                    if (cleaned.EndsWith(" - Antigravity", StringComparison.OrdinalIgnoreCase))
                    {
                        cleaned = cleaned.Substring(0, cleaned.Length - " - Antigravity".Length).Trim();
                    }
                    else if (cleaned.EndsWith(" — Antigravity", StringComparison.OrdinalIgnoreCase))
                    {
                        cleaned = cleaned.Substring(0, cleaned.Length - " — Antigravity".Length).Trim();
                    }

                    if (!string.IsNullOrWhiteSpace(cleaned) &&
                        !string.Equals(cleaned, "Antigravity", StringComparison.OrdinalIgnoreCase) &&
                        !titles.Contains(cleaned))
                    {
                        titles.Add(cleaned);
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }

            return titles;
        }

        /// <summary>
        /// Returns true if any target process currently has a visible top-level window
        /// (including windows minimized to the taskbar, excluding closed/hidden background helpers).
        /// </summary>
        public static bool IsTargetAgentWindowOpen(IList<string> targetProcesses)
        {
            if (targetProcesses == null || targetProcesses.Count == 0) return false;

            HashSet<uint> targetPids = new HashSet<uint>();
            for (int i = 0; i < targetProcesses.Count; i++)
            {
                string procName = targetProcesses[i];
                if (string.IsNullOrWhiteSpace(procName)) continue;
                Process[] procs = null;
                try
                {
                    procs = Process.GetProcessesByName(procName.Trim());
                    for (int j = 0; j < procs.Length; j++)
                    {
                        targetPids.Add((uint)procs[j].Id);
                    }
                }
                catch
                {
                }
                finally
                {
                    if (procs != null)
                    {
                        for (int j = 0; j < procs.Length; j++)
                        {
                            try { procs[j].Dispose(); } catch { }
                        }
                    }
                }
            }

            if (targetPids.Count == 0) return false;

            bool found = false;
            try
            {
                EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    uint pid;
                    GetWindowThreadProcessId(hWnd, out pid);
                    if (!targetPids.Contains(pid)) return true;

                    // Ignore tiny invisible helper windows without title or size
                    int len = GetWindowTextLength(hWnd);
                    if (len > 0)
                    {
                        found = true;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch
            {
            }
            return found;
        }

        public static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        public static void ApplyNonActivatingToolStyle(Window window, bool clickThrough)
        {
            if (window == null) return;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            if (clickThrough)
            {
                exStyle |= WS_EX_TRANSPARENT;
            }
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
        }

        public static void EnsureTopmostNoActivate(Window window)
        {
            if (window == null) return;
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }

        public static bool IsAnyMouseButtonDown()
        {
            try
            {
                return (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 ||
                       (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0 ||
                       (GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsCursorOverWindowCore(Window window, double insetFraction)
        {
            if (window == null || !window.IsVisible) return false;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return false;
                POINT pt;
                RECT rc;
                if (!GetCursorPos(out pt) || !GetWindowRect(hwnd, out rc)) return false;
                double f = Math.Max(0.0, Math.Min(0.42, insetFraction));
                int w = rc.Right - rc.Left;
                int h = rc.Bottom - rc.Top;
                int insetX = (int)Math.Round(w * f);
                int insetY = (int)Math.Round(h * f);
                return pt.X >= (rc.Left + insetX) &&
                       pt.X <= (rc.Right - insetX) &&
                       pt.Y >= (rc.Top + insetY) &&
                       pt.Y <= (rc.Bottom - insetY);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsCursorOverWindow(Window window, int inflatePx)
        {
            if (window == null || !window.IsVisible) return false;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return false;
                POINT pt;
                RECT rc;
                if (!GetCursorPos(out pt) || !GetWindowRect(hwnd, out rc)) return false;
                return pt.X >= (rc.Left - inflatePx) &&
                       pt.X <= (rc.Right + inflatePx) &&
                       pt.Y >= (rc.Top - inflatePx) &&
                       pt.Y <= (rc.Bottom + inflatePx);
            }
            catch
            {
                return false;
            }
        }

        public static double GetDpiScale(Window window)
        {
            try
            {
                if (window != null)
                {
                    PresentationSource src = PresentationSource.FromVisual(window);
                    if (src != null && src.CompositionTarget != null)
                    {
                        return src.CompositionTarget.TransformToDevice.M11;
                    }
                }
            }
            catch
            {
            }
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
            {
                return g.DpiX / 96.0;
            }
        }

        public static string GetForegroundProcessName()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return "";
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return "";
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName ?? "";
                }
            }
            catch
            {
                return "";
            }
        }

        public static bool IsTargetAgentFocused(IList<string> targetProcesses)
        {
            if (targetProcesses == null || targetProcesses.Count == 0) return false;
            string fgName = GetForegroundProcessName();
            if (string.IsNullOrEmpty(fgName)) return false;

            for (int i = 0; i < targetProcesses.Count; i++)
            {
                string t = targetProcesses[i];
                if (!string.IsNullOrWhiteSpace(t) &&
                    string.Equals(fgName, t.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool BringTargetAgentToFront(IList<string> targetProcesses)
        {
            if (targetProcesses == null || targetProcesses.Count == 0) return false;

            for (int i = 0; i < targetProcesses.Count; i++)
            {
                string procName = targetProcesses[i];
                if (string.IsNullOrWhiteSpace(procName)) continue;

                Process[] procs = null;
                try
                {
                    procs = Process.GetProcessesByName(procName.Trim());
                    for (int j = 0; j < procs.Length; j++)
                    {
                        IntPtr hwnd = procs[j].MainWindowHandle;
                        if (hwnd != IntPtr.Zero)
                        {
                            ActivateWindowReliably(hwnd);
                            return true;
                        }
                    }
                }
                catch
                {
                }
                finally
                {
                    if (procs != null)
                    {
                        for (int j = 0; j < procs.Length; j++)
                        {
                            try { procs[j].Dispose(); } catch { }
                        }
                    }
                }
            }
            return false;
        }

        private static void ActivateWindowReliably(IntPtr hwnd)
        {
            try
            {
                if (IsIconic(hwnd))
                {
                    ShowWindow(hwnd, SW_RESTORE);
                }
                else
                {
                    ShowWindow(hwnd, SW_SHOW);
                }

                IntPtr fg = GetForegroundWindow();
                uint fgPid;
                uint fgThread = GetWindowThreadProcessId(fg, out fgPid);
                uint curThread = GetCurrentThreadId();

                if (fgThread != 0 && fgThread != curThread)
                {
                    AttachThreadInput(curThread, fgThread, true);
                    BringWindowToTop(hwnd);
                    SetForegroundWindow(hwnd);
                    AttachThreadInput(curThread, fgThread, false);
                }
                else
                {
                    BringWindowToTop(hwnd);
                    SetForegroundWindow(hwnd);
                }
            }
            catch
            {
                try { SetForegroundWindow(hwnd); } catch { }
            }
        }

        public static bool IsFullscreenAppActive()
        {
            return IsFullscreenAppActive(null);
        }

        public static bool IsFullscreenAppActive(Window mascotWindow)
        {
            try
            {
                // Signal 1: Official Windows Shell fullscreen/D3D/presentation state
                int quns;
                if (SHQueryUserNotificationState(out quns) == 0)
                {
                    if (quns == QUNS_RUNNING_D3D_FULL_SCREEN || quns == QUNS_PRESENTATION_MODE)
                    {
                        return true;
                    }
                    if (quns == QUNS_BUSY)
                    {
                        // Confirm foreground isn't our own process or Explorer desktop
                        if (!IsShellOrSelfForeground())
                        {
                            return true;
                        }
                    }
                }

                // Signal 2: Borderless fullscreen games & browser/player fullscreen video
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero || fg == GetDesktopWindow() || fg == GetShellWindow())
                {
                    return false;
                }

                if (IsShellOrSelfWindow(fg))
                {
                    return false;
                }

                RECT rect;
                if (!GetWindowRect(fg, out rect)) return false;

                System.Windows.Forms.Screen fgScreen = System.Windows.Forms.Screen.FromHandle(fg);
                if (fgScreen == null) return false;

                // Must cover the entire monitor bounds (including the taskbar area), not merely maximized working area
                bool coversBounds =
                    rect.Left <= fgScreen.Bounds.Left &&
                    rect.Top <= fgScreen.Bounds.Top &&
                    rect.Right >= fgScreen.Bounds.Right &&
                    rect.Bottom >= fgScreen.Bounds.Bottom;
                if (!coversBounds) return false;

                // If mascot lives on a different monitor than a borderless fullscreen app, keep mascot visible there
                if (mascotWindow != null)
                {
                    IntPtr mascotHwnd = new WindowInteropHelper(mascotWindow).Handle;
                    if (mascotHwnd != IntPtr.Zero)
                    {
                        System.Windows.Forms.Screen mascotScreen = System.Windows.Forms.Screen.FromHandle(mascotHwnd);
                        if (mascotScreen != null &&
                            !string.Equals(mascotScreen.DeviceName, fgScreen.DeviceName, StringComparison.OrdinalIgnoreCase))
                        {
                            return false;
                        }
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsShellOrSelfForeground()
        {
            IntPtr fg = GetForegroundWindow();
            return fg == IntPtr.Zero || IsShellOrSelfWindow(fg);
        }

        private static bool IsShellOrSelfWindow(IntPtr hwnd)
        {
            try
            {
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0 || pid == (uint)Process.GetCurrentProcess().Id)
                {
                    return true;
                }

                StringBuilder cls = new StringBuilder(64);
                if (GetClassName(hwnd, cls, cls.Capacity) > 0)
                {
                    string c = cls.ToString();
                    if (string.Equals(c, "Progman", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(c, "WorkerW", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(c, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(c, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                using (Process p = Process.GetProcessById((int)pid))
                {
                    string proc = p.ProcessName ?? "";
                    if (string.Equals(proc, "explorer", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(proc, "SearchHost", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(proc, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(proc, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(proc, "LockApp", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }
    }
}
