using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace NekoPing
{
    /// <summary>
    /// Frameless transparent WPF desktop pet widget rendering animated sprite-sheet or static
    /// catgirl expressions with VPet/Shimeji drag-pendulum physics, squash-and-stretch,
    /// vector particle overlay, and top-right unread circle badge (Blue normal / Purple error).
    /// Never steals keyboard focus (WS_EX_NOACTIVATE).
    /// </summary>
    public class MascotWindow : Window
    {
        private readonly AppController _controller;
        private readonly Grid _rootGrid;
        private readonly Ellipse _hitPad;
        private readonly Image _spriteImage;
        private readonly Canvas _particleCanvas;
        private readonly ParticleOverlay _particles;
        private readonly SpriteAnimator _animator;
        private readonly Border _badgeBorder;
        private readonly TextBlock _badgeText;
        private readonly ScaleTransform _flipTransform;
        private readonly ScaleTransform _spriteScale;
        private readonly ScaleTransform _squashScale;
        private readonly RotateTransform _tiltTransform;
        private readonly TranslateTransform _floatTransform;
        private readonly ScaleTransform _badgeScale;
        private readonly DropShadowEffect _auraShadow;

        private bool _isMouseDown;
        private bool _isDragging;
        public bool IsDragging { get { return _isDragging; } }
        private Point _mouseDownScreenPos;
        private double _startLeft;
        private double _startTop;

        // Drag velocity & pendulum tracking
        private Point _lastDragDipPos;
        private long _lastDragTickMs;
        private double _dragVelX;
        private double _dragVelY;

        public ParticleOverlay Particles { get { return _particles; } }
        public SpriteAnimator Animator { get { return _animator; } }

        public MascotWindow(AppController controller)
        {
            _controller = controller;

            Title = "NekoPing Mascot";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Cursor = Cursors.Hand;

            int spriteSize = ClampSize(controller.Config.MascotSize);
            Width = spriteSize + 36;
            Height = spriteSize + 36;

            _rootGrid = new Grid();
            _rootGrid.Width = Width;
            _rootGrid.Height = Height;
            _rootGrid.Background = Brushes.Transparent;
            _rootGrid.ClipToBounds = false;

            _flipTransform = new ScaleTransform(1.0, 1.0);
            _squashScale = new ScaleTransform(1.0, 1.0);
            _spriteScale = new ScaleTransform(1.0, 1.0);
            _tiltTransform = new RotateTransform(0.0);
            _floatTransform = new TranslateTransform(0, 0);

            TransformGroup spriteTransforms = new TransformGroup();
            spriteTransforms.Children.Add(_flipTransform);
            spriteTransforms.Children.Add(_squashScale);
            spriteTransforms.Children.Add(_spriteScale);
            spriteTransforms.Children.Add(_tiltTransform);
            spriteTransforms.Children.Add(_floatTransform);

            _auraShadow = new DropShadowEffect();
            _auraShadow.Color = Color.FromRgb(99, 102, 241);
            _auraShadow.BlurRadius = 16;
            _auraShadow.ShadowDepth = 2;
            _auraShadow.Opacity = 0.45;

            _spriteImage = new Image();
            _spriteImage.Width = spriteSize;
            _spriteImage.Height = spriteSize;
            _spriteImage.Stretch = Stretch.Uniform;
            _spriteImage.HorizontalAlignment = HorizontalAlignment.Center;
            _spriteImage.VerticalAlignment = VerticalAlignment.Center;
            _spriteImage.RenderTransformOrigin = new Point(0.5, 0.55);
            _spriteImage.RenderTransform = spriteTransforms;
            _spriteImage.Effect = _auraShadow;
            RenderOptions.SetBitmapScalingMode(_spriteImage, BitmapScalingMode.HighQuality);

            _animator = new SpriteAnimator(_spriteImage);

            _particleCanvas = new Canvas();
            _particleCanvas.Width = Width;
            _particleCanvas.Height = Height;
            _particleCanvas.IsHitTestVisible = false;
            _particles = new ParticleOverlay(_particleCanvas);
            _particles.Enabled = controller.Config.EnableParticles;

            // Top-right unread count badge (Blue normal / Purple error, bold White digits)
            _badgeText = new TextBlock();
            _badgeText.FontFamily = new FontFamily("Segoe UI");
            _badgeText.FontWeight = FontWeights.Bold;
            _badgeText.FontSize = 12.5;
            _badgeText.Foreground = Brushes.White;
            _badgeText.HorizontalAlignment = HorizontalAlignment.Center;
            _badgeText.VerticalAlignment = VerticalAlignment.Center;
            _badgeText.Margin = new Thickness(0, -0.5, 0, 0);

            _badgeScale = new ScaleTransform(1.0, 1.0);

            _badgeBorder = new Border();
            _badgeBorder.MinWidth = 24;
            _badgeBorder.Height = 24;
            _badgeBorder.CornerRadius = new CornerRadius(12);
            _badgeBorder.Padding = new Thickness(6, 0, 6, 0);
            _badgeBorder.BorderThickness = new Thickness(2);
            _badgeBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(245, 15, 23, 42));
            _badgeBorder.HorizontalAlignment = HorizontalAlignment.Right;
            _badgeBorder.VerticalAlignment = VerticalAlignment.Top;
            _badgeBorder.Margin = new Thickness(0, 8, 8, 0);
            _badgeBorder.Visibility = Visibility.Collapsed;
            _badgeBorder.RenderTransformOrigin = new Point(0.5, 0.5);
            _badgeBorder.RenderTransform = _badgeScale;
            _badgeBorder.Child = _badgeText;
            _badgeBorder.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(0, 0, 0),
                BlurRadius = 10,
                ShadowDepth = 2,
                Opacity = 0.5
            };

            // Invisible 1/255-alpha circular hitbox so hover & click never miss over active windows underneath
            _hitPad = new Ellipse();
            _hitPad.Width = spriteSize + 8;
            _hitPad.Height = spriteSize + 8;
            _hitPad.Fill = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            _hitPad.HorizontalAlignment = HorizontalAlignment.Center;
            _hitPad.VerticalAlignment = VerticalAlignment.Center;

            _rootGrid.Children.Add(_hitPad);
            _rootGrid.Children.Add(_spriteImage);
            _rootGrid.Children.Add(_particleCanvas);
            _rootGrid.Children.Add(_badgeBorder);
            Content = _rootGrid;

            SourceInitialized += delegate
            {
                Win32Interop.ApplyNonActivatingToolStyle(this, false);
            };

            Loaded += delegate
            {
                RestoreOrDefaultPosition();
                StartGentleFloatAnimation();
            };

            IsVisibleChanged += delegate
            {
                if (IsVisible)
                {
                    _animator.Resume();
                }
                else
                {
                    _animator.Pause();
                    _particles.Clear();
                }
            };

            MouseEnter += delegate
            {
                AnimateScale(1.06);
                if (!_isDragging)
                {
                    _controller.OnMascotMouseEnter();
                }
            };
            MouseLeave += delegate
            {
                AnimateScale(1.0);
                _controller.OnMascotMouseLeave();
            };
            MouseLeftButtonDown += OnMouseLeftDown;
            MouseMove += OnMouseMoveDrag;
            MouseLeftButtonUp += OnMouseLeftUp;
            MouseDown += OnMouseMiddleDown;
            MouseRightButtonUp += OnMouseRightUp;
        }

        private static int ClampSize(int size)
        {
            return Math.Max(88, Math.Min(240, size <= 0 ? 144 : size));
        }

        public void ApplySize(int newSpriteSize)
        {
            int s = ClampSize(newSpriteSize);
            double oldBottom = Top + Height;
            double oldRight = Left + Width;

            Width = s + 36;
            Height = s + 36;
            _rootGrid.Width = Width;
            _rootGrid.Height = Height;
            _spriteImage.Width = s;
            _spriteImage.Height = s;
            _hitPad.Width = s + 8;
            _hitPad.Height = s + 8;
            _particleCanvas.Width = Width;
            _particleCanvas.Height = Height;

            // Keep anchored near same bottom-right corner cleanly
            if (!double.IsNaN(oldRight) && !double.IsNaN(oldBottom))
            {
                Left = oldRight - Width;
                Top = oldBottom - Height;
                EnsureVisibleOnScreen();
            }
        }

        private void OnMouseMiddleDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle)
            {
                e.Handled = true;
                _controller.CycleNextExpression();
            }
        }

        public void SetSpriteOrAnimation(SpriteAnimationClip clip, BitmapSource fallbackStatic, string stateKind)
        {
            _animator.SetClipOrStatic(clip, fallbackStatic);
            UpdateAuraForState(stateKind);
        }

        public void SetSpriteImage(BitmapSource source, string stateKind)
        {
            _animator.SetClipOrStatic(null, source);
            UpdateAuraForState(stateKind);
        }

        private void UpdateAuraForState(string stateKind)
        {
            if (string.Equals(stateKind, EventKind.Error, StringComparison.OrdinalIgnoreCase))
            {
                _auraShadow.Color = Color.FromRgb(168, 85, 247);
                _auraShadow.Opacity = 0.68;
            }
            else if (string.Equals(stateKind, EventKind.Input, StringComparison.OrdinalIgnoreCase))
            {
                _auraShadow.Color = Color.FromRgb(56, 189, 248);
                _auraShadow.Opacity = 0.60;
            }
            else if (string.Equals(stateKind, EventKind.Working, StringComparison.OrdinalIgnoreCase))
            {
                _auraShadow.Color = Color.FromRgb(244, 153, 224);
                _auraShadow.Opacity = 0.58;
            }
            else if (string.Equals(stateKind, EventKind.Completed, StringComparison.OrdinalIgnoreCase))
            {
                _auraShadow.Color = Color.FromRgb(96, 165, 250);
                _auraShadow.Opacity = 0.56;
            }
            else
            {
                _auraShadow.Color = Color.FromRgb(99, 102, 241);
                _auraShadow.Opacity = 0.38;
            }
        }

        public void SetFacingFlip(bool flipHorizontal)
        {
            _flipTransform.ScaleX = flipHorizontal ? -1.0 : 1.0;
        }

        public void SetTiltAngle(double degrees)
        {
            _tiltTransform.BeginAnimation(RotateTransform.AngleProperty, null);
            _tiltTransform.Angle = Math.Max(-22.0, Math.Min(22.0, degrees));
        }

        public void ResetTiltSmoothly()
        {
            DoubleAnimation anim = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(260));
            anim.EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 4 };
            _tiltTransform.BeginAnimation(RotateTransform.AngleProperty, anim);
        }

        public void UpdateBadge(int unreadCount, bool hasError)
        {
            if (unreadCount <= 0)
            {
                _badgeBorder.Visibility = Visibility.Collapsed;
                return;
            }

            string label = unreadCount > 99 ? "99+" : unreadCount.ToString();
            _badgeText.Text = label;

            Color mainColor = TaskbarBadgeOverlay.ParseMediaColor(
                hasError ? _controller.Config.BadgeErrorColor : _controller.Config.BadgeNormalColor,
                hasError ? Color.FromRgb(147, 51, 234) : Color.FromRgb(37, 99, 235));
            Color hiColor = hasError
                ? Color.FromRgb(192, 132, 252)
                : Color.FromRgb(96, 165, 250);

            _badgeBorder.Background = new LinearGradientBrush(hiColor, mainColor, new Point(0, 0), new Point(1, 1));
            Color txtColor = TaskbarBadgeOverlay.ParseMediaColor(_controller.Config.BadgeTextColor, Colors.White);
            _badgeText.Foreground = new SolidColorBrush(txtColor);
            _badgeBorder.Visibility = Visibility.Visible;

            PlayPopAnimation();
        }

        public void PlayPopAnimation()
        {
            DoubleAnimation badgePop = new DoubleAnimation();
            badgePop.From = 0.65;
            badgePop.To = 1.0;
            badgePop.Duration = TimeSpan.FromMilliseconds(260);
            badgePop.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.65 };
            _badgeScale.BeginAnimation(ScaleTransform.ScaleXProperty, badgePop);
            _badgeScale.BeginAnimation(ScaleTransform.ScaleYProperty, badgePop);

            PlaySquashStretch(1.0);
        }

        /// <summary>
        /// Cute anime jelly squash-and-stretch impulse on clicks, pets, and state transitions.
        /// </summary>
        public void PlaySquashStretch(double intensity)
        {
            double k = Math.Max(0.4, Math.Min(1.5, intensity));
            DoubleAnimationUsingKeyFrames sx = new DoubleAnimationUsingKeyFrames();
            sx.Duration = TimeSpan.FromMilliseconds(280);
            sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.0 + 0.11 * k, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(55))));
            sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.0 - 0.06 * k, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(145))));
            sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280))));

            DoubleAnimationUsingKeyFrames sy = new DoubleAnimationUsingKeyFrames();
            sy.Duration = TimeSpan.FromMilliseconds(280);
            sy.KeyFrames.Add(new LinearDoubleKeyFrame(1.0 - 0.10 * k, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(55))));
            sy.KeyFrames.Add(new LinearDoubleKeyFrame(1.0 + 0.06 * k, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(145))));
            sy.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280))));

            _squashScale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            _squashScale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
        }

        /// <summary>
        /// Snappy micro-bounce triggered by BongoCat keyboard typing rhythm.
        /// </summary>
        public void PlayTypingBounce()
        {
            DoubleAnimationUsingKeyFrames sx = new DoubleAnimationUsingKeyFrames();
            sx.Duration = TimeSpan.FromMilliseconds(130);
            sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.055, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
            sx.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));

            DoubleAnimationUsingKeyFrames sy = new DoubleAnimationUsingKeyFrames();
            sy.Duration = TimeSpan.FromMilliseconds(130);
            sy.KeyFrames.Add(new LinearDoubleKeyFrame(0.945, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
            sy.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));

            _squashScale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            _squashScale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
        }

        public void PlayAngryShakeAnimation()
        {
            DoubleAnimationUsingKeyFrames shake = new DoubleAnimationUsingKeyFrames();
            shake.Duration = TimeSpan.FromMilliseconds(320);
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(-7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(50))));
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170))));
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230))));
            shake.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320))));
            _floatTransform.BeginAnimation(TranslateTransform.XProperty, shake);

            PlaySquashStretch(1.25);
        }

        private void StartGentleFloatAnimation()
        {
            DoubleAnimation floatAnim = new DoubleAnimation();
            floatAnim.From = -2.2;
            floatAnim.To = 2.2;
            floatAnim.Duration = TimeSpan.FromSeconds(2.6);
            floatAnim.AutoReverse = true;
            floatAnim.RepeatBehavior = RepeatBehavior.Forever;
            floatAnim.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            _floatTransform.BeginAnimation(TranslateTransform.YProperty, floatAnim);
        }

        private void AnimateScale(double target)
        {
            DoubleAnimation anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(140));
            anim.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            _spriteScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
            _spriteScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        }

        private void RestoreOrDefaultPosition()
        {
            Rect wa = SystemParameters.WorkArea;
            double left = _controller.Config.MascotLeft;
            double top = _controller.Config.MascotTop;

            if (left < 0 || top < 0 || left > wa.Right - 40 || top > wa.Bottom - 40)
            {
                left = wa.Right - Width - 18;
                top = wa.Bottom - Height - 10;
            }

            Left = Math.Max(wa.Left, Math.Min(left, wa.Right - Width));
            Top = Math.Max(wa.Top, Math.Min(top, wa.Bottom - Height));
        }

        public void EnsureVisibleOnScreen()
        {
            Rect wa = SystemParameters.WorkArea;
            if (double.IsNaN(Left) || double.IsNaN(Top) ||
                Left < wa.Left - 20 || Left > wa.Right - 40 ||
                Top < wa.Top - 20 || Top > wa.Bottom - 40)
            {
                RestoreOrDefaultPosition();
                return;
            }
            Left = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
            Top = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
        }

        private void OnMouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            _isMouseDown = true;
            _isDragging = false;
            _mouseDownScreenPos = PointToScreen(e.GetPosition(this));
            _startLeft = Left;
            _startTop = Top;
            _lastDragDipPos = new Point(Left, Top);
            _lastDragTickMs = Environment.TickCount & 0x7FFFFFFF;
            _dragVelX = 0;
            _dragVelY = 0;
            CaptureMouse();
        }

        private void OnMouseMoveDrag(object sender, MouseEventArgs e)
        {
            if (!_isMouseDown) return;

            Point currentScreen = PointToScreen(e.GetPosition(this));
            double scale = Win32Interop.GetDpiScale(this);
            if (scale <= 0) scale = 1.0;

            double dx = (currentScreen.X - _mouseDownScreenPos.X) / scale;
            double dy = (currentScreen.Y - _mouseDownScreenPos.Y) / scale;

            if (!_isDragging && (Math.Abs(dx) > 5 || Math.Abs(dy) > 5))
            {
                _isDragging = true;
                _controller.OnMascotDragStarted();
            }

            if (_isDragging)
            {
                _controller.HideHoverCardImmediately();
                Rect wa = SystemParameters.WorkArea;
                double nextLeft = Math.Max(wa.Left - 8, Math.Min(_startLeft + dx, wa.Right - Width + 8));
                double nextTop = Math.Max(wa.Top - 8, Math.Min(_startTop + dy, wa.Bottom - Height + 8));

                long nowMs = Environment.TickCount & 0x7FFFFFFF;
                double dtSec = Math.Max(0.008, (nowMs - _lastDragTickMs) / 1000.0);
                if (dtSec > 0 && dtSec < 0.25)
                {
                    double instVx = (nextLeft - _lastDragDipPos.X) / dtSec;
                    double instVy = (nextTop - _lastDragDipPos.Y) / dtSec;
                    _dragVelX = _dragVelX * 0.55 + instVx * 0.45;
                    _dragVelY = _dragVelY * 0.55 + instVy * 0.45;
                }
                _lastDragDipPos = new Point(nextLeft, nextTop);
                _lastDragTickMs = nowMs;

                Left = nextLeft;
                Top = nextTop;

                // Pendulum sway opposite to drag acceleration when physics is enabled
                if (_controller.Config.EnablePhysics)
                {
                    double targetTilt = Math.Max(-18.0, Math.Min(18.0, -_dragVelX * 0.024));
                    SetTiltAngle(_tiltTransform.Angle * 0.65 + targetTilt * 0.35);
                }

                _controller.RepositionBubbleIfVisible();
                _controller.SyncSpeechBalloonPosition();
            }
        }

        private void OnMouseLeftUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isMouseDown) return;
            _isMouseDown = false;
            ReleaseMouseCapture();

            if (_isDragging)
            {
                _isDragging = false;
                long nowMs = Environment.TickCount & 0x7FFFFFFF;
                if ((nowMs - _lastDragTickMs) > 90)
                {
                    _dragVelX = 0;
                    _dragVelY = 0;
                }
                ResetTiltSmoothly();
                _controller.OnMascotDragEnded(_dragVelX, _dragVelY);
                _controller.RepositionBubbleIfVisible();
            }
            else
            {
                _controller.OnMascotLeftClicked();
            }
        }

        public void SnapToScreenEdgesSmoothly()
        {
            Rect wa = SystemParameters.WorkArea;
            const double snapThreshold = 28;
            double targetLeft = Left;
            double targetTop = Top;

            if (Math.Abs(Left - wa.Left) < snapThreshold) targetLeft = wa.Left + 8;
            if (Math.Abs((wa.Right - Width) - Left) < snapThreshold) targetLeft = wa.Right - Width - 12;
            if (Math.Abs(Top - wa.Top) < snapThreshold) targetTop = wa.Top + 8;
            if (Math.Abs((wa.Bottom - Height) - Top) < snapThreshold) targetTop = wa.Bottom - Height - 6;

            Left = Math.Max(wa.Left + 4, Math.Min(targetLeft, wa.Right - Width - 4));
            Top = Math.Max(wa.Top + 4, Math.Min(targetTop, wa.Bottom - Height - 4));
        }

        private void OnMouseRightUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            _controller.OpenMenuNearMascot();
        }

        protected override void OnClosed(EventArgs e)
        {
            _animator.Dispose();
            _particles.Dispose();
            base.OnClosed(e);
        }
    }
}
