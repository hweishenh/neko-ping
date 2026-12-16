using System;
using System.IO;
using System.Media;

namespace NekoPing
{
    /// <summary>
    /// Windows 11 24H2-safe sound playback using winmm / SoundPlayer.
    /// Completely independent of Windows notification settings (ToastEnabled=0)
    /// and avoids the broken WPF MediaPlayer dependency on Win11 24H2+.
    /// </summary>
    public static class SoundPlayerService
    {
        public static void PlayForEvent(string kind, NekoConfig cfg)
        {
            if (cfg == null) return;

            if (string.Equals(kind, EventKind.Error, StringComparison.OrdinalIgnoreCase))
            {
                if (!cfg.SoundOnError) return;
                PlayFirstAvailable(
                    new string[]
                    {
                        @"C:\Windows\Media\Windows Exclamation.wav",
                        @"C:\Windows\Media\Windows Notify Messaging.wav",
                        @"C:\Windows\Media\Windows Foreground.wav"
                    },
                    SystemSounds.Exclamation);
                return;
            }

            if (string.Equals(kind, EventKind.Input, StringComparison.OrdinalIgnoreCase))
            {
                if (!cfg.SoundOnInput) return;
                PlayFirstAvailable(
                    new string[]
                    {
                        @"C:\Windows\Media\Windows Notify System Generic.wav",
                        @"C:\Windows\Media\Windows Notify Calendar.wav",
                        @"C:\Windows\Media\Windows Ding.wav"
                    },
                    SystemSounds.Asterisk);
                return;
            }

            // Completed is silent by default unless user enables soundOnCompleted
            if (cfg.SoundOnCompleted)
            {
                PlayFirstAvailable(
                    new string[]
                    {
                        @"C:\Windows\Media\Windows Notify Calendar.wav",
                        @"C:\Windows\Media\chimes.wav"
                    },
                    SystemSounds.Asterisk);
            }
        }

        private static void PlayFirstAvailable(string[] wavCandidates, SystemSound fallback)
        {
            try
            {
                for (int i = 0; i < wavCandidates.Length; i++)
                {
                    string path = wavCandidates[i];
                    if (File.Exists(path))
                    {
                        using (SoundPlayer player = new SoundPlayer(path))
                        {
                            player.Play();
                            return;
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                if (fallback != null)
                {
                    fallback.Play();
                }
            }
            catch
            {
            }
        }
    }
}
