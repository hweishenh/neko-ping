using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// Click-through (WS_EX_TRANSPARENT | WS_EX_NOACTIVATE) Starlight Sakura Glass
    /// speech balloon floating cleanly above the desktop catgirl.
    /// Uses a VSync-driven (CompositionTarget.Rendering) soft-ink per-character fade reveal
    /// with pre-locked window geometry so text flows in at native monitor refresh rate with
    /// zero layout thrash, zero box wobble, and zero DropShadow re-rasterization stutter.
    /// </summary>
    public class SpeechBalloonWindow : Window
    {
        private static readonly Color InkColor = Color.FromRgb(58, 44, 92);

        private readonly AppController _controller;
        private readonly StackPanel _outerStack;
        private readonly Border _bubbleCard;
        private readonly Border _starBadgeBg;
        private readonly Path _starMainGlyph;
        private readonly Path _starMiniGlyph;
        private readonly TextBlock _textBlock;
        private readonly Grid _tailHost;
        private readonly Path _tailPath;
        private readonly TranslateTransform _slideTransform;
        private readonly ScaleTransform _popScale;
        private readonly DispatcherTimer _autoHideTimer;

        private readonly List<SolidColorBrush> _charBrushes = new List<SolidColorBrush>();
        private readonly Stopwatch _revealClock = new Stopwatch();
        private bool _isRevealing = false;
        private double _charStaggerMs = 20.0;
        private const double CharFadeMs = 115.0;

        private MascotWindow _anchorMascot;

        public SpeechBalloonWindow(AppController controller)
        {
            _controller = controller;

            Title = "NekoPing Speech Balloon";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);

            _slideTransform = new TranslateTransform(0, 8);
            _popScale = new ScaleTransform(1.0, 1.0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_popScale);
            tg.Children.Add(_slideTransform);

            _outerStack = new StackPanel
            {
                Margin = new Thickness(16, 14, 16, 12),
                RenderTransform = tg,
                RenderTransformOrigin = new Point(0.5, 1.0),
                IsHitTestVisible = false
            };

            // Outer couture border: sakura pink -> dreamy lavender -> soft periwinkle
            LinearGradientBrush borderGrad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            borderGrad.GradientStops.Add(new GradientStop(Color.FromArgb(228, 245, 168, 224), 0.0));
            borderGrad.GradientStops.Add(new GradientStop(Color.FromArgb(222, 189, 166, 252), 0.52));
            borderGrad.GradientStops.Add(new GradientStop(Color.FromArgb(225, 168, 192, 255), 1.0));

            // Luminous porcelain starlight fill with a whisper of lavender & sakura blush
            LinearGradientBrush cardFill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            cardFill.GradientStops.Add(new GradientStop(Color.FromArgb(250, 254, 252, 255), 0.0));
            cardFill.GradientStops.Add(new GradientStop(Color.FromArgb(248, 248, 244, 255), 0.55));
            cardFill.GradientStops.Add(new GradientStop(Color.FromArgb(248, 253, 243, 251), 1.0));

            _bubbleCard = new Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1.3),
                BorderBrush = borderGrad,
                Background = cardFill,
                MaxWidth = 268,
                Effect = new DropShadowEffect
                {
                    Color = Color.FromRgb(82, 58, 134),
                    BlurRadius = 24,
                    ShadowDepth = 5,
                    Direction = 270,
                    Opacity = 0.22
                }
            };

            Grid cardHost = new Grid();

            // Delicate inner bevel frame (handcrafted Japanese stationery / crystal glass feel)
            LinearGradientBrush innerBevel = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            innerBevel.GradientStops.Add(new GradientStop(Color.FromArgb(220, 255, 255, 255), 0.0));
            innerBevel.GradientStops.Add(new GradientStop(Color.FromArgb(75, 224, 198, 255), 1.0));

            Border innerFrame = new Border
            {
                CornerRadius = new CornerRadius(15.8),
                BorderThickness = new Thickness(0.85),
                BorderBrush = innerBevel,
                Margin = new Thickness(2.0),
                IsHitTestVisible = false
            };
            cardHost.Children.Add(innerFrame);

            // Soft pearlescent glass reflection along the upper rim
            Border topSheen = new Border
            {
                CornerRadius = new CornerRadius(15, 15, 10, 10),
                Height = 14,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(3, 2, 3, 0),
                IsHitTestVisible = false,
                Background = new LinearGradientBrush(
                    Color.FromArgb(190, 255, 255, 255),
                    Color.FromArgb(0, 255, 255, 255),
                    new Point(0, 0), new Point(0, 1))
            };
            cardHost.Children.Add(topSheen);

            // Whisper-quiet twin corner sparkles (top-right) echoing her starlight theme
            Canvas cornerDeco = new Canvas
            {
                Width = 18,
                Height = 14,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4.5, 7.5, 0),
                IsHitTestVisible = false
            };
            Path decoBig = new Path
            {
                Data = Geometry.Parse("M 4,0 Q 4.3,3.7 8,4 Q 4.3,4.3 4,8 Q 3.7,4.3 0,4 Q 3.7,3.7 4,0 Z"),
                Fill = new SolidColorBrush(Color.FromArgb(115, 192, 164, 250))
            };
            Canvas.SetLeft(decoBig, 9);
            Canvas.SetTop(decoBig, 1);
            cornerDeco.Children.Add(decoBig);

            Path decoSmall = new Path
            {
                Data = Geometry.Parse("M 2.4,0 Q 2.6,2.2 4.8,2.4 Q 2.6,2.6 2.4,4.8 Q 2.2,2.6 0,2.4 Q 2.2,2.2 2.4,0 Z"),
                Fill = new SolidColorBrush(Color.FromArgb(125, 244, 162, 218))
            };
            Canvas.SetLeft(decoSmall, 3);
            Canvas.SetTop(decoSmall, 7);
            cornerDeco.Children.Add(decoSmall);
            cardHost.Children.Add(cornerDeco);

            // Main content row: Sakura-Lavender Starlight Crystal Emblem + Cute Rounded Text
            Grid contentRow = new Grid
            {
                Margin = new Thickness(11, 9, 15.5, 9)
            };
            contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _starBadgeBg = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(0.9),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8.5, 0)
            };

            Canvas emblemCanvas = new Canvas { Width = 14, Height = 14 };
            _starMainGlyph = new Path
            {
                Data = Geometry.Parse("M 5.6,0 Q 6.2,5.0 11.2,5.6 Q 6.2,6.2 5.6,11.2 Q 5.0,6.2 0,5.6 Q 5.0,5.0 5.6,0 Z")
            };
            Canvas.SetLeft(_starMainGlyph, 0.8);
            Canvas.SetTop(_starMainGlyph, 1.4);
            emblemCanvas.Children.Add(_starMainGlyph);

            _starMiniGlyph = new Path
            {
                Data = Geometry.Parse("M 2.3,0 Q 2.5,2.1 4.6,2.3 Q 2.5,2.5 2.3,4.6 Q 2.1,2.5 0,2.3 Q 2.1,2.1 2.3,0 Z")
            };
            Canvas.SetLeft(_starMiniGlyph, 9.4);
            Canvas.SetTop(_starMiniGlyph, 0.6);
            emblemCanvas.Children.Add(_starMiniGlyph);

            _starBadgeBg.Child = emblemCanvas;
            Grid.SetColumn(_starBadgeBg, 0);
            contentRow.Children.Add(_starBadgeBg);

            _textBlock = new TextBlock
            {
                // Cute plump rounded typography: Arial Rounded MT for Latin/digits/~ + YouYuan (幼圆) for Chinese
                FontFamily = new FontFamily("Arial Rounded MT, YouYuan, Microsoft YaHei UI, Segoe UI"),
                FontSize = 12.8,
                FontWeight = FontWeights.SemiBold,
                LineHeight = 19.5,
                Foreground = new SolidColorBrush(InkColor),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_textBlock, 1);
            contentRow.Children.Add(_textBlock);

            cardHost.Children.Add(contentRow);
            _bubbleCard.Child = cardHost;
            _outerStack.Children.Add(_bubbleCard);

            // Soft, rounded-tip organic tail with top seam mask so it melts seamlessly out of the porcelain card
            _tailHost = new Grid
            {
                Width = 20,
                Height = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, -1.8, 0, 0),
                IsHitTestVisible = false
            };

            _tailPath = new Path
            {
                Data = Geometry.Parse("M 1,0.5 C 5.5,1.2 7.4,8.6 10.0,8.6 C 12.6,8.6 14.5,1.2 19,0.5"),
                Fill = new SolidColorBrush(Color.FromArgb(248, 250, 243, 253)),
                Stroke = new SolidColorBrush(Color.FromArgb(215, 204, 174, 248)),
                StrokeThickness = 1.25,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            _tailHost.Children.Add(_tailPath);

            // Soft 2.5px cap hiding the bubble's bottom border where the tail attaches
            Border seamCap = new Border
            {
                Width = 15.5,
                Height = 2.6,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, -0.6, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(248, 250, 244, 253))
            };
            _tailHost.Children.Add(seamCap);
            _outerStack.Children.Add(_tailHost);

            // Whisper-soft starlight breathing twinkle on the twin-star crystal emblem
            DoubleAnimation twinkle = new DoubleAnimation(0.76, 1.0, TimeSpan.FromMilliseconds(1250));
            twinkle.AutoReverse = true;
            twinkle.RepeatBehavior = RepeatBehavior.Forever;
            twinkle.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            _starMainGlyph.BeginAnimation(UIElement.OpacityProperty, twinkle);

            DoubleAnimation miniTwinkle = new DoubleAnimation(1.0, 0.45, TimeSpan.FromMilliseconds(1250));
            miniTwinkle.AutoReverse = true;
            miniTwinkle.RepeatBehavior = RepeatBehavior.Forever;
            miniTwinkle.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            _starMiniGlyph.BeginAnimation(UIElement.OpacityProperty, miniTwinkle);

            Content = _outerStack;

            SourceInitialized += delegate
            {
                Win32Interop.ApplyNonActivatingToolStyle(this, true);
            };

            Closed += delegate
            {
                StopInkReveal();
            };

            _autoHideTimer = new DispatcherTimer();
            _autoHideTimer.Tick += delegate
            {
                _autoHideTimer.Stop();
                FadeOutAndHide();
            };

            ApplyMoodAccent("chat");
        }

        public void Say(string text, MascotWindow mascot, int displayMs)
        {
            Say(text, mascot, displayMs, "chat");
        }

        public void Say(string text, MascotWindow mascot, int displayMs, string mood)
        {
            if (string.IsNullOrWhiteSpace(text) || mascot == null || !mascot.IsVisible) return;

            bool alreadyVisible = IsVisible && _outerStack.Opacity > 0.35;
            _anchorMascot = mascot;
            // Normalize fullwidth tilde U+FF5E to bouncy ASCII '~' (YouYuan renders U+FF5E as a flat top bar)
            string normalized = text.Trim().Replace('\uFF5E', '~');

            ApplyMoodAccent(mood);

            StopInkReveal();
            _autoHideTimer.Stop();

            // Build all grapheme-cluster Runs upfront at alpha=0 so final width, height, wrapping,
            // shadow blur, and screen position are computed ONCE and never jitter while revealing!
            _textBlock.Inlines.Clear();
            _charBrushes.Clear();

            TextElementEnumerator en = StringInfo.GetTextElementEnumerator(normalized);
            while (en.MoveNext())
            {
                string glyph = en.GetTextElement();
                SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(0, InkColor.R, InkColor.G, InkColor.B));
                _charBrushes.Add(brush);
                _textBlock.Inlines.Add(new Run(glyph) { Foreground = brush });
            }

            Opacity = 1.0;
            _outerStack.BeginAnimation(UIElement.OpacityProperty, null);

            if (!IsVisible)
            {
                _outerStack.Opacity = 0.0;
                Show();
                Win32Interop.ApplyNonActivatingToolStyle(this, true);
            }
            UpdateLayout();
            PositionAboveMascot(mascot);
            Win32Interop.EnsureTopmostNoActivate(this);

            // Start 60-165Hz VSync silky soft-ink reveal
            _charStaggerMs = alreadyVisible ? 14.0 : 20.0;
            StartInkReveal();

            if (alreadyVisible)
            {
                // Stay visible with zero flicker; play a snappy joyful micro-bounce instead
                _outerStack.Opacity = 1.0;

                DoubleAnimation bounceY = new DoubleAnimation(3.0, 0.0, TimeSpan.FromMilliseconds(160));
                bounceY.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };
                _slideTransform.BeginAnimation(TranslateTransform.YProperty, bounceY);

                DoubleAnimation popX = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(160));
                popX.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };
                DoubleAnimation popY = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(160));
                popY.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 };
                _popScale.BeginAnimation(ScaleTransform.ScaleXProperty, popX);
                _popScale.BeginAnimation(ScaleTransform.ScaleYProperty, popY);
            }
            else
            {
                _outerStack.Opacity = 0.0;

                DoubleAnimation fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(190));
                fadeIn.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                _outerStack.BeginAnimation(UIElement.OpacityProperty, fadeIn);

                DoubleAnimation slideUp = new DoubleAnimation(8.0, 0.0, TimeSpan.FromMilliseconds(240));
                slideUp.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.26 };
                _slideTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);

                DoubleAnimation scaleX = new DoubleAnimation(0.93, 1.0, TimeSpan.FromMilliseconds(240));
                scaleX.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.24 };
                DoubleAnimation scaleY = new DoubleAnimation(0.93, 1.0, TimeSpan.FromMilliseconds(240));
                scaleY.EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.24 };
                _popScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
                _popScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
            }

            int revealDurationMs = (int)(_charBrushes.Count * _charStaggerMs + CharFadeMs);
            int holdMs = Math.Max(2900, Math.Min(7000, displayMs + revealDurationMs));
            _autoHideTimer.Interval = TimeSpan.FromMilliseconds(holdMs);
            _autoHideTimer.Start();
        }

        private void StartInkReveal()
        {
            if (_charBrushes.Count == 0) return;
            _revealClock.Reset();
            _revealClock.Start();
            if (!_isRevealing)
            {
                _isRevealing = true;
                CompositionTarget.Rendering += OnInkRevealFrame;
            }
        }

        private void StopInkReveal()
        {
            if (_isRevealing)
            {
                _isRevealing = false;
                CompositionTarget.Rendering -= OnInkRevealFrame;
            }
            _revealClock.Stop();
        }

        private void OnInkRevealFrame(object sender, EventArgs e)
        {
            double elapsed = _revealClock.Elapsed.TotalMilliseconds;
            bool allDone = true;

            for (int i = 0; i < _charBrushes.Count; i++)
            {
                SolidColorBrush b = _charBrushes[i];
                if (b.Color.A == 255) continue;

                double startAt = i * _charStaggerMs;
                double t = (elapsed - startAt) / CharFadeMs;
                if (t <= 0.0)
                {
                    allDone = false;
                    // Subsequent characters haven't started fading in yet
                    break;
                }
                if (t >= 1.0)
                {
                    b.Color = Color.FromArgb(255, InkColor.R, InkColor.G, InkColor.B);
                }
                else
                {
                    // Cubic ease-out per-character soft ink bloom
                    double inv = 1.0 - t;
                    double eased = 1.0 - (inv * inv * inv);
                    byte a = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(eased * 255.0)));
                    b.Color = Color.FromArgb(a, InkColor.R, InkColor.G, InkColor.B);
                    allDone = false;
                }
            }

            if (allDone)
            {
                StopInkReveal();
            }
        }

        private void ApplyMoodAccent(string mood)
        {
            string m = (mood ?? "chat").Trim().ToLowerInvariant();
            if (m == "work")
            {
                _starBadgeBg.Background = new LinearGradientBrush(
                    Color.FromArgb(230, 236, 241, 255),
                    Color.FromArgb(230, 240, 233, 255),
                    new Point(0, 0), new Point(1, 1));
                _starBadgeBg.BorderBrush = new SolidColorBrush(Color.FromArgb(150, 165, 180, 252));
                LinearGradientBrush g = new LinearGradientBrush(Color.FromRgb(99, 132, 248), Color.FromRgb(167, 139, 250), new Point(0, 0), new Point(1, 1));
                _starMainGlyph.Fill = g;
                _starMiniGlyph.Fill = new SolidColorBrush(Color.FromRgb(232, 148, 224));
            }
            else if (m == "done")
            {
                _starBadgeBg.Background = new LinearGradientBrush(
                    Color.FromArgb(235, 253, 234, 247),
                    Color.FromArgb(235, 243, 232, 255),
                    new Point(0, 0), new Point(1, 1));
                _starBadgeBg.BorderBrush = new SolidColorBrush(Color.FromArgb(165, 244, 168, 224));
                LinearGradientBrush g = new LinearGradientBrush(Color.FromRgb(236, 72, 153), Color.FromRgb(168, 85, 247), new Point(0, 0), new Point(1, 1));
                _starMainGlyph.Fill = g;
                _starMiniGlyph.Fill = new SolidColorBrush(Color.FromRgb(139, 92, 246));
            }
            else if (m == "error")
            {
                _starBadgeBg.Background = new LinearGradientBrush(
                    Color.FromArgb(235, 245, 232, 255),
                    Color.FromArgb(235, 255, 232, 242),
                    new Point(0, 0), new Point(1, 1));
                _starBadgeBg.BorderBrush = new SolidColorBrush(Color.FromArgb(170, 216, 150, 252));
                LinearGradientBrush g = new LinearGradientBrush(Color.FromRgb(147, 51, 234), Color.FromRgb(244, 63, 94), new Point(0, 0), new Point(1, 1));
                _starMainGlyph.Fill = g;
                _starMiniGlyph.Fill = new SolidColorBrush(Color.FromRgb(192, 132, 252));
            }
            else if (m == "care")
            {
                _starBadgeBg.Background = new LinearGradientBrush(
                    Color.FromArgb(235, 254, 236, 247),
                    Color.FromArgb(235, 246, 235, 255),
                    new Point(0, 0), new Point(1, 1));
                _starBadgeBg.BorderBrush = new SolidColorBrush(Color.FromArgb(160, 249, 168, 212));
                LinearGradientBrush g = new LinearGradientBrush(Color.FromRgb(244, 114, 182), Color.FromRgb(192, 132, 252), new Point(0, 0), new Point(1, 1));
                _starMainGlyph.Fill = g;
                _starMiniGlyph.Fill = new SolidColorBrush(Color.FromRgb(244, 114, 182));
            }
            else
            {
                _starBadgeBg.Background = new LinearGradientBrush(
                    Color.FromArgb(235, 253, 238, 249),
                    Color.FromArgb(235, 238, 233, 255),
                    new Point(0, 0), new Point(1, 1));
                _starBadgeBg.BorderBrush = new SolidColorBrush(Color.FromArgb(165, 216, 180, 254));
                LinearGradientBrush g = new LinearGradientBrush(Color.FromRgb(236, 114, 198), Color.FromRgb(139, 118, 246), new Point(0, 0), new Point(1, 1));
                _starMainGlyph.Fill = g;
                _starMiniGlyph.Fill = new SolidColorBrush(Color.FromRgb(167, 139, 250));
            }
        }

        public void FollowMascot(MascotWindow mascot)
        {
            if (!IsVisible || mascot == null || !mascot.IsVisible) return;
            _anchorMascot = mascot;
            PositionAboveMascot(mascot);
        }

        private void PositionAboveMascot(MascotWindow mascot)
        {
            Rect wa = SystemParameters.WorkArea;
            double w = ActualWidth > 0 ? ActualWidth : 210;
            double h = ActualHeight > 0 ? ActualHeight : 58;

            double centerX = mascot.Left + mascot.Width / 2.0;
            double desiredLeft = centerX - w / 2.0;
            double clampedLeft = Math.Max(wa.Left + 6, Math.Min(desiredLeft, wa.Right - w - 6));

            double desiredTop = mascot.Top - h + 22;
            if (desiredTop < wa.Top + 4)
            {
                desiredTop = mascot.Top + 12;
                clampedLeft = (centerX > wa.Left + wa.Width / 2.0)
                    ? Math.Max(wa.Left + 6, mascot.Left - w + 16)
                    : Math.Min(wa.Right - w - 6, mascot.Left + mascot.Width - 16);
                _tailHost.Visibility = Visibility.Collapsed;
            }
            else
            {
                _tailHost.Visibility = Visibility.Visible;
                double offset = Math.Max(-w * 0.34, Math.Min(w * 0.34, centerX - (clampedLeft + w / 2.0)));
                _tailHost.Margin = new Thickness(offset * 2.0, -1.8, 0, 0);
            }

            Left = clampedLeft;
            Top = Math.Max(wa.Top + 4, Math.Min(desiredTop, wa.Bottom - h - 4));
        }

        private void FadeOutAndHide()
        {
            if (!IsVisible) return;
            StopInkReveal();
            DoubleAnimation fade = new DoubleAnimation(_outerStack.Opacity, 0.0, TimeSpan.FromMilliseconds(240));
            fade.Completed += delegate
            {
                if (_outerStack.Opacity <= 0.02)
                {
                    Hide();
                }
            };
            _outerStack.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public void HideImmediately()
        {
            StopInkReveal();
            _autoHideTimer.Stop();
            if (IsVisible) Hide();
        }
    }
}
