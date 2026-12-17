using System;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;

namespace NekoPing
{
    /// <summary>
    /// Windows 11 24H2-safe sound playback using winmm / SoundPlayer & polyphonic waveOut.
    /// Completely independent of Windows notification settings (ToastEnabled=0)
    /// and includes a zero-asset, ultra-low-latency soft key-tap synth with smooth volume control.
    /// </summary>
    public static class SoundPlayerService
    {
        private const int SampleRate = 22050;
        private const int TapSamples = 840; // ~38ms cozy tactile thock
        private const int TapBytes = TapSamples * 2;
        private const int VoiceCount = 6;
        private const uint WHDR_DONE = 0x00000001;
        private const uint WHDR_PREPARED = 0x00000002;
        private const int WAVE_MAPPER = -1;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")]
        private static extern uint waveOutOpen(out IntPtr phwo, int uDeviceID, ref WAVEFORMATEX pwfx, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

        [DllImport("winmm.dll")]
        private static extern uint waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern uint waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern uint waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DllImport("winmm.dll")]
        private static extern uint waveOutReset(IntPtr hwo);

        [DllImport("winmm.dll")]
        private static extern uint waveOutClose(IntPtr hwo);

        private sealed class VoiceSlot
        {
            public byte[] Buffer;
            public GCHandle BufferPin;
            public IntPtr HeaderPtr;
            public bool Prepared;
        }

        private static readonly object _audioLock = new object();
        private static readonly float[][] _tapVariants = BuildCozyTapVariants();
        private static IntPtr _hWaveOut = IntPtr.Zero;
        private static VoiceSlot[] _voices;
        private static int _variantCursor = 0;
        private static int _voiceCursor = 0;
        private static long _lastTapTicks = 0;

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

        /// <summary>
        /// Plays a gentle, creamy mechanical/paw-tap sound asynchronously with smooth volume scaling (0..100).
        /// </summary>
        public static void PlayTypingTap(int volumePercent)
        {
            PlayTypingTap(volumePercent, false);
        }

        public static void PlayTypingTap(int volumePercent, bool bypassThrottle)
        {
            int vol = Math.Max(0, Math.Min(100, volumePercent));
            if (vol <= 0) return;

            long nowTicks = DateTime.UtcNow.Ticks;
            if (!bypassThrottle)
            {
                long prev = System.Threading.Interlocked.Read(ref _lastTapTicks);
                if ((nowTicks - prev) < (32L * TimeSpan.TicksPerMillisecond))
                {
                    return;
                }
            }
            System.Threading.Interlocked.Exchange(ref _lastTapTicks, nowTicks);

            lock (_audioLock)
            {
                try
                {
                    if (!EnsureWaveOutReady()) return;

                    VoiceSlot slot = AcquireFreeVoice();
                    if (slot == null) return;

                    // Perceptual volume curve so 20~35% sounds whisper-cozy and 100% stays comfortable
                    double normalizedVol = vol / 100.0;
                    double gain = Math.Pow(normalizedVol, 1.45) * 0.44 * 32767.0;

                    float[] wave = _tapVariants[_variantCursor % _tapVariants.Length];
                    _variantCursor = (_variantCursor + 1) % _tapVariants.Length;

                    byte[] buf = slot.Buffer;
                    for (int i = 0; i < TapSamples; i++)
                    {
                        int s = (int)(wave[i] * gain);
                        if (s > 32767) s = 32767;
                        else if (s < -32768) s = -32768;
                        int idx = i * 2;
                        buf[idx] = (byte)(s & 0xFF);
                        buf[idx + 1] = (byte)((s >> 8) & 0xFF);
                    }

                    uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
                    if (slot.Prepared)
                    {
                        waveOutUnprepareHeader(_hWaveOut, slot.HeaderPtr, hdrSize);
                        slot.Prepared = false;
                    }

                    WAVEHDR hdr = new WAVEHDR();
                    hdr.lpData = slot.BufferPin.AddrOfPinnedObject();
                    hdr.dwBufferLength = (uint)TapBytes;
                    hdr.dwFlags = 0;
                    hdr.dwLoops = 0;
                    Marshal.StructureToPtr(hdr, slot.HeaderPtr, false);

                    if (waveOutPrepareHeader(_hWaveOut, slot.HeaderPtr, hdrSize) != 0)
                    {
                        ResetWaveOutLocked();
                        return;
                    }
                    slot.Prepared = true;

                    if (waveOutWrite(_hWaveOut, slot.HeaderPtr, hdrSize) != 0)
                    {
                        // Audio endpoint may have changed (e.g. headphones plugged/unplugged); reopen once cleanly
                        ResetWaveOutLocked();
                    }
                }
                catch
                {
                }
            }
        }

        public static void Dispose()
        {
            lock (_audioLock)
            {
                ResetWaveOutLocked();
            }
        }

        private static bool EnsureWaveOutReady()
        {
            if (_hWaveOut != IntPtr.Zero && _voices != null) return true;

            WAVEFORMATEX fmt = new WAVEFORMATEX();
            fmt.wFormatTag = 1; // PCM
            fmt.nChannels = 1;
            fmt.nSamplesPerSec = (uint)SampleRate;
            fmt.wBitsPerSample = 16;
            fmt.nBlockAlign = 2;
            fmt.nAvgBytesPerSec = (uint)(SampleRate * 2);
            fmt.cbSize = 0;

            IntPtr handle;
            if (waveOutOpen(out handle, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            {
                return false;
            }

            int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
            VoiceSlot[] slots = new VoiceSlot[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                byte[] buf = new byte[TapBytes];
                VoiceSlot s = new VoiceSlot();
                s.Buffer = buf;
                s.BufferPin = GCHandle.Alloc(buf, GCHandleType.Pinned);
                s.HeaderPtr = Marshal.AllocHGlobal(hdrSize);
                s.Prepared = false;
                slots[i] = s;
            }

            _hWaveOut = handle;
            _voices = slots;
            return true;
        }

        private static VoiceSlot AcquireFreeVoice()
        {
            if (_voices == null) return null;
            for (int i = 0; i < _voices.Length; i++)
            {
                int idx = (_voiceCursor + i) % _voices.Length;
                VoiceSlot s = _voices[idx];
                if (!s.Prepared)
                {
                    _voiceCursor = (idx + 1) % _voices.Length;
                    return s;
                }
                WAVEHDR hdr = (WAVEHDR)Marshal.PtrToStructure(s.HeaderPtr, typeof(WAVEHDR));
                if ((hdr.dwFlags & WHDR_DONE) != 0)
                {
                    _voiceCursor = (idx + 1) % _voices.Length;
                    return s;
                }
            }
            return null;
        }

        private static void ResetWaveOutLocked()
        {
            try
            {
                if (_hWaveOut != IntPtr.Zero)
                {
                    try { waveOutReset(_hWaveOut); } catch { }
                    if (_voices != null)
                    {
                        uint hdrSize = (uint)Marshal.SizeOf(typeof(WAVEHDR));
                        for (int i = 0; i < _voices.Length; i++)
                        {
                            VoiceSlot s = _voices[i];
                            if (s == null) continue;
                            if (s.Prepared && s.HeaderPtr != IntPtr.Zero)
                            {
                                try { waveOutUnprepareHeader(_hWaveOut, s.HeaderPtr, hdrSize); } catch { }
                            }
                            if (s.HeaderPtr != IntPtr.Zero)
                            {
                                Marshal.FreeHGlobal(s.HeaderPtr);
                                s.HeaderPtr = IntPtr.Zero;
                            }
                            if (s.BufferPin.IsAllocated)
                            {
                                s.BufferPin.Free();
                            }
                        }
                    }
                    try { waveOutClose(_hWaveOut); } catch { }
                }
            }
            catch
            {
            }
            finally
            {
                _hWaveOut = IntPtr.Zero;
                _voices = null;
            }
        }

        /// <summary>
        /// Synthesizes 4 subtly pitch-varied cozy creamy/wooden mechanical keycap taps.
        /// </summary>
        private static float[][] BuildCozyTapVariants()
        {
            double[] pitchScales = new double[] { 0.93, 1.00, 1.06, 1.13 };
            float[][] variants = new float[pitchScales.Length][];

            for (int v = 0; v < pitchScales.Length; v++)
            {
                double p = pitchScales[v];
                float[] samples = new float[TapSamples];
                Random rng = new Random(4129 + v * 97);
                double phaseBody = 0.0;
                double phaseWood = 0.0;
                double lpNoise = 0.0;
                double maxAbs = 0.0001;

                for (int i = 0; i < TapSamples; i++)
                {
                    double t = i / (double)SampleRate;
                    // Smooth 0.5ms attack to eliminate click/DC pop
                    double attack = 1.0 - Math.Exp(-t / 0.00045);

                    // Warm low-mid PBT keycap thock sweeping downward
                    double bodyFreq = (250.0 * p) * Math.Exp(-t / 0.0085) + (112.0 * p);
                    phaseBody += 2.0 * Math.PI * bodyFreq / SampleRate;
                    double body = Math.Sin(phaseBody) * Math.Exp(-t / 0.0072) * 0.72;

                    // Soft mahogany/creamy tactile overtone
                    double woodFreq = (590.0 * p) * Math.Exp(-t / 0.0055) + (340.0 * p);
                    phaseWood += 2.0 * Math.PI * woodFreq / SampleRate;
                    double wood = Math.Sin(phaseWood) * Math.Exp(-t / 0.0034) * 0.30;

                    // Tiny crisp key-stem contact transient (filtered soft noise)
                    double white = (rng.NextDouble() * 2.0) - 1.0;
                    lpNoise = lpNoise * 0.62 + white * 0.38;
                    double click = lpNoise * Math.Exp(-t / 0.0014) * 0.28;

                    // Gentle tail fade-out at end of buffer
                    double tailFade = i > (TapSamples - 64) ? ((TapSamples - i) / 64.0) : 1.0;
                    double val = (body + wood + click) * attack * tailFade;
                    samples[i] = (float)val;
                    double abs = Math.Abs(val);
                    if (abs > maxAbs) maxAbs = abs;
                }

                // Normalize each variant cleanly to [-1, 1]
                for (int i = 0; i < TapSamples; i++)
                {
                    samples[i] = (float)(samples[i] / maxAbs);
                }
                variants[v] = samples;
            }
            return variants;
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
