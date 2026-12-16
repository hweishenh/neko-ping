using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// Pre-sliced sprite sheet animation clip ready for zero-allocation WPF playback.
    /// </summary>
    public class SpriteAnimationClip
    {
        public string ExpressionId { get; set; }
        public List<BitmapSource> Frames { get; private set; }
        public int Fps { get; set; }
        public string LoopMode { get; set; }

        public SpriteAnimationClip(string exprId, List<BitmapSource> frames, int fps, string loopMode)
        {
            ExpressionId = exprId ?? "";
            Frames = frames ?? new List<BitmapSource>();
            Fps = Math.Max(1, Math.Min(30, fps));
            LoopMode = string.IsNullOrWhiteSpace(loopMode) ? "loop" : loopMode.Trim().ToLowerInvariant();
        }

        public bool IsValid
        {
            get { return Frames != null && Frames.Count > 1; }
        }

        /// <summary>
        /// Loads a horizontal/grid PNG sprite sheet from disk and pre-slices all frames into frozen CroppedBitmaps.
        /// </summary>
        public static SpriteAnimationClip LoadFromSheet(string exprId, string sheetPath, int frameCount, int columns, int fps, string loopMode)
        {
            if (string.IsNullOrWhiteSpace(sheetPath) || !File.Exists(sheetPath))
            {
                return null;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(sheetPath);
                BitmapImage sheetImg = new BitmapImage();
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    sheetImg.BeginInit();
                    sheetImg.CacheOption = BitmapCacheOption.OnLoad;
                    sheetImg.StreamSource = ms;
                    sheetImg.EndInit();
                    sheetImg.Freeze();
                }

                int totalW = sheetImg.PixelWidth;
                int totalH = sheetImg.PixelHeight;
                if (totalW <= 0 || totalH <= 0) return null;

                int cols = Math.Max(1, columns);
                int count = Math.Max(1, frameCount);
                int rows = Math.Max(1, (int)Math.Ceiling(count / (double)cols));

                int fw = totalW / cols;
                int fh = totalH / rows;
                if (fw <= 0 || fh <= 0) return null;

                List<BitmapSource> frames = new List<BitmapSource>(count);
                for (int i = 0; i < count; i++)
                {
                    int c = i % cols;
                    int r = i / cols;
                    int x = c * fw;
                    int y = r * fh;
                    if (x + fw > totalW || y + fh > totalH) break;

                    CroppedBitmap crop = new CroppedBitmap(sheetImg, new Int32Rect(x, y, fw, fh));
                    crop.Freeze();
                    frames.Add(crop);
                }

                if (frames.Count == 0) return null;
                return new SpriteAnimationClip(exprId, frames, fps > 0 ? fps : 10, loopMode);
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Low-CPU WPF frame-by-frame sprite sheet player with loop/pingpong/once modes
    /// and automatic timer suspension when hidden or displaying static sprites.
    /// </summary>
    public class SpriteAnimator : IDisposable
    {
        private readonly Image _targetImage;
        private readonly DispatcherTimer _timer;
        private SpriteAnimationClip _clip;
        private int _frameIndex;
        private int _direction = 1;
        private bool _paused;
        private double _speedMultiplier = 1.0;

        public bool IsPlayingClip
        {
            get { return _clip != null && _clip.IsValid; }
        }

        public SpriteAnimator(Image targetImage)
        {
            _targetImage = targetImage;
            _timer = new DispatcherTimer(DispatcherPriority.Render);
            _timer.Interval = TimeSpan.FromMilliseconds(100);
            _timer.Tick += OnTick;
        }

        public void SetClipOrStatic(SpriteAnimationClip clip, BitmapSource staticFallback)
        {
            if (clip != null && clip.IsValid)
            {
                bool sameClip = ReferenceEquals(_clip, clip);
                _clip = clip;
                if (!sameClip)
                {
                    _frameIndex = 0;
                    _direction = 1;
                    _targetImage.Source = _clip.Frames[0];
                }
                UpdateInterval();
                if (!_paused && !_timer.IsEnabled)
                {
                    _timer.Start();
                }
            }
            else
            {
                _clip = null;
                _timer.Stop();
                if (staticFallback != null)
                {
                    _targetImage.Source = staticFallback;
                }
            }
        }

        public void SetSpeedMultiplier(double multiplier)
        {
            double clamped = Math.Max(0.4, Math.Min(2.5, multiplier));
            if (Math.Abs(clamped - _speedMultiplier) > 0.05)
            {
                _speedMultiplier = clamped;
                UpdateInterval();
            }
        }

        public void Pause()
        {
            _paused = true;
            _timer.Stop();
        }

        public void Resume()
        {
            _paused = false;
            if (_clip != null && _clip.IsValid && !_timer.IsEnabled)
            {
                UpdateInterval();
                _timer.Start();
            }
        }

        private void UpdateInterval()
        {
            if (_clip == null) return;
            double effectiveFps = Math.Max(2.0, Math.Min(30.0, _clip.Fps * _speedMultiplier));
            _timer.Interval = TimeSpan.FromMilliseconds(1000.0 / effectiveFps);
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_paused || _clip == null || !_clip.IsValid)
            {
                _timer.Stop();
                return;
            }

            int count = _clip.Frames.Count;
            if (_clip.LoopMode == "pingpong")
            {
                _frameIndex += _direction;
                if (_frameIndex >= count - 1)
                {
                    _frameIndex = count - 1;
                    _direction = -1;
                }
                else if (_frameIndex <= 0)
                {
                    _frameIndex = 0;
                    _direction = 1;
                }
            }
            else if (_clip.LoopMode == "once")
            {
                if (_frameIndex < count - 1)
                {
                    _frameIndex++;
                }
                else
                {
                    _timer.Stop();
                }
            }
            else
            {
                _frameIndex = (_frameIndex + 1) % count;
            }

            _targetImage.Source = _clip.Frames[_frameIndex];
        }

        public void Dispose()
        {
            _timer.Stop();
            _clip = null;
        }
    }
}
