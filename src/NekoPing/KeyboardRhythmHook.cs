using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NekoPing
{
    /// <summary>
    /// Privacy-first BongoCat-style keyboard rhythm listener.
    /// Strictly inspects ONLY key-down event arrival timestamps to drive mascot typing bounce —
    /// NEVER reads, stores, or transmits virtual key codes, scan codes, or typed characters.
    /// </summary>
    public class KeyboardRhythmHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private readonly LowLevelKeyboardProc _proc;
        private readonly Action _onBeat;
        private IntPtr _hookId = IntPtr.Zero;
        private long _lastBeatTickMs = 0;
        private bool _enabled = false;
        private const long MinBeatIntervalMs = 115;

        public KeyboardRhythmHook(Action onBeat)
        {
            _onBeat = onBeat;
            _proc = HookCallback;
        }

        public void SetEnabled(bool enabled)
        {
            if (_enabled == enabled) return;
            _enabled = enabled;
            if (_enabled)
            {
                Install();
            }
            else
            {
                Uninstall();
            }
        }

        private void Install()
        {
            if (_hookId != IntPtr.Zero) return;
            try
            {
                using (Process curProcess = Process.GetCurrentProcess())
                using (ProcessModule curModule = curProcess.MainModule)
                {
                    IntPtr hMod = curModule != null ? GetModuleHandle(curModule.ModuleName) : IntPtr.Zero;
                    _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, hMod, 0);
                }
            }
            catch
            {
                _hookId = IntPtr.Zero;
            }
        }

        private void Uninstall()
        {
            if (_hookId == IntPtr.Zero) return;
            try
            {
                UnhookWindowsHookEx(_hookId);
            }
            catch
            {
            }
            _hookId = IntPtr.Zero;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _enabled)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    long now = Environment.TickCount & 0x7FFFFFFF;
                    long diff = Math.Abs(now - _lastBeatTickMs);
                    if (diff >= MinBeatIntervalMs)
                    {
                        _lastBeatTickMs = now;
                        if (_onBeat != null)
                        {
                            try { _onBeat(); } catch { }
                        }
                    }
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            _enabled = false;
            Uninstall();
        }
    }
}
