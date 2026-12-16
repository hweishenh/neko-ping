using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// Sleek frosted glassmorphic notification bubble that glides beside the catgirl mascot
    /// (or bottom-right work area if mascot is hidden). Never steals focus (WS_EX_NOACTIVATE),
    /// auto-dismisses after configured duration, and pauses countdown while hovered.
    /// </summary>
    public class BubbleWindow : Window
    {
        private readonly AppController _controller;
        private readonly Border _cardBorder;
        private readonly Border _accentBar;
        private readonly Image _avatarImg;
        private readonly Border _agentPill;
        private readonly TextBlock _agentPillText;
        private readonly TextBlock _projectText;
        private readonly TextBlock _titleText;
        private readonly TextBlock _bodyText;
        private readonly Border _progressFill;
        private readonly TranslateTransform _slideTransform;
        private readonly DispatcherTimer _dismissTimer;

        private bool _isHovered;
        private int _remainingMs;
        private int _totalDurationMs;

        public BubbleWindow(AppController controller)
        {
            _controller = controller;

            Title = "NekoPing Bubble";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 356;
            SizeToContent = SizeToContent.Height;
            Cursor = Cursors.Hand;

            _slideTransform = new TranslateTransform(0, 14);

            Grid outer = new Grid();
            outer.Margin = new Thickness(12);
            outer.RenderTransform = _slideTransform;

            _cardBorder = new Border();
            _cardBorder.CornerRadius = new CornerRadius(16);
            _cardBorder.BorderThickness = new Thickness(1.2);
            _cardBorder.ClipToBounds = true;
            _cardBorder.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(4, 7, 18),
                BlurRadius = 22,
                ShadowDepth = 6,
                Opacity = 0.55
            };

            Grid cardLayout = new Grid();
            cardLayout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            cardLayout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });

            Grid contentRow = new Grid();
            contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left status accent stripe
            _accentBar = new Border();
            _accentBar.CornerRadius = new CornerRadius(2);
            _accentBar.Margin = new Thickness(0, 10, 0, 10);
            Grid.SetColumn(_accentBar, 0);
            contentRow.Children.Add(_accentBar);

            // Catgirl avatar thumbnail
            _avatarImg = new Image();
            _avatarImg.Width = 48;
            _avatarImg.Height = 48;
            _avatarImg.Margin = new Thickness(10, 10, 4, 10);
            _avatarImg.VerticalAlignment = VerticalAlignment.Center;
            RenderOptions.SetBitmapScalingMode(_avatarImg, BitmapScalingMode.HighQuality);
            Grid.SetColumn(_avatarImg, 1);
            contentRow.Children.Add(_avatarImg);

            // Text stack
            StackPanel textStack = new StackPanel();
            textStack.Margin = new Thickness(6, 11, 6, 11);
            textStack.VerticalAlignment = VerticalAlignment.Center;

            StackPanel metaRow = new StackPanel();
            metaRow.Orientation = Orientation.Horizontal;
            metaRow.Margin = new Thickness(0, 0, 0, 4);

            _agentPillText = new TextBlock();
            _agentPillText.FontFamily = new FontFamily("Segoe UI");
            _agentPillText.FontSize = 10.5;
            _agentPillText.FontWeight = FontWeights.SemiBold;
            _agentPillText.Foreground = Brushes.White;

            _agentPill = new Border();
            _agentPill.CornerRadius = new CornerRadius(7);
            _agentPill.Padding = new Thickness(6, 1.5, 6, 1.5);
            _agentPill.Child = _agentPillText;
            metaRow.Children.Add(_agentPill);

            _projectText = new TextBlock();
            _projectText.FontFamily = new FontFamily("Segoe UI");
            _projectText.FontSize = 11;
            _projectText.Margin = new Thickness(7, 1, 0, 0);
            _projectText.TextTrimming = TextTrimming.CharacterEllipsis;
            _projectText.MaxWidth = 140;
            metaRow.Children.Add(_projectText);

            _titleText = new TextBlock();
            _titleText.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            _titleText.FontSize = 13.5;
            _titleText.FontWeight = FontWeights.Bold;
            _titleText.TextTrimming = TextTrimming.CharacterEllipsis;

            _bodyText = new TextBlock();
            _bodyText.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            _bodyText.FontSize = 12;
            _bodyText.Margin = new Thickness(0, 3, 0, 0);
            _bodyText.TextWrapping = TextWrapping.Wrap;
            _bodyText.MaxHeight = 36;
            _bodyText.TextTrimming = TextTrimming.CharacterEllipsis;

            textStack.Children.Add(metaRow);
            textStack.Children.Add(_titleText);
            textStack.Children.Add(_bodyText);
            Grid.SetColumn(textStack, 2);
            contentRow.Children.Add(textStack);

            // Subtle close button (dismisses bubble only, keeps unread badge)
            Button closeBtn = new Button();
            closeBtn.Content = "×";
            closeBtn.Width = 24;
            closeBtn.Height = 24;
            closeBtn.Margin = new Thickness(0, 6, 8, 0);
            closeBtn.VerticalAlignment = VerticalAlignment.Top;
            closeBtn.FontSize = 15;
            closeBtn.FontWeight = FontWeights.Normal;
            closeBtn.Background = Brushes.Transparent;
            closeBtn.BorderThickness = new Thickness(0);
            closeBtn.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            closeBtn.Cursor = Cursors.Hand;
            closeBtn.Click += delegate(object s, RoutedEventArgs args)
            {
                args.Handled = true;
                HideSmoothly();
            };
            Grid.SetColumn(closeBtn, 3);
            contentRow.Children.Add(closeBtn);

            Grid.SetRow(contentRow, 0);
            cardLayout.Children.Add(contentRow);

            // Slim inset bottom auto-dismiss progress bar (stays cleanly inside 16px rounded card corners)
            Grid progressHost = new Grid();
            progressHost.Height = 3;
            progressHost.Margin = new Thickness(14, 0, 14, 5);
            Border track = new Border();
            track.CornerRadius = new CornerRadius(1.5);
            track.Background = new SolidColorBrush(Color.FromArgb(32, 148, 163, 184));
            progressHost.Children.Add(track);
            _progressFill = new Border();
            _progressFill.CornerRadius = new CornerRadius(1.5);
            _progressFill.HorizontalAlignment = HorizontalAlignment.Left;
            _progressFill.Width = 304;
            progressHost.Children.Add(_progressFill);
            Grid.SetRow(progressHost, 1);
            cardLayout.Children.Add(progressHost);

            _cardBorder.Child = cardLayout;
            outer.Children.Add(_cardBorder);
            Content = outer;

            SourceInitialized += delegate
            {
                Win32Interop.ApplyNonActivatingToolStyle(this, false);
            };

            MouseEnter += delegate { _isHovered = true; };
            MouseLeave += delegate { _isHovered = false; };
            MouseLeftButtonUp += delegate
            {
                HideSmoothly();
                _controller.FocusTargetAndClear();
            };

            _dismissTimer = new DispatcherTimer();
            _dismissTimer.Interval = TimeSpan.FromMilliseconds(50);
            _dismissTimer.Tick += OnDismissTick;
        }

        public void ShowEvent(NekoEvent evt, BitmapSource avatar, MascotWindow mascot)
        {
            if (evt == null) return;

            ApplyThemeAndAccent(evt.Kind);
            _avatarImg.Source = avatar;
            _agentPillText.Text = string.IsNullOrWhiteSpace(evt.Agent) ? "Antigravity" : evt.Agent;
            _projectText.Text = string.IsNullOrWhiteSpace(evt.Project) ? "" : ("· " + evt.Project);
            _titleText.Text = string.IsNullOrWhiteSpace(evt.Title) ? "新状态提醒" : evt.Title;
            _bodyText.Text = string.IsNullOrWhiteSpace(evt.Body) ? "点击切回窗口查看" : evt.Body;

            _totalDurationMs = Math.Max(2000, _controller.Config.BubbleDurationMs);
            _remainingMs = _totalDurationMs;
            _progressFill.Width = 304;

            Opacity = 0;
            Show();
            Win32Interop.ApplyNonActivatingToolStyle(this, false);
            UpdateLayout();
            PositionNearMascot(mascot);
            Win32Interop.EnsureTopmostNoActivate(this);

            DoubleAnimation fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220));
            fadeIn.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, fadeIn);

            DoubleAnimation slideIn = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(240));
            slideIn.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            _slideTransform.BeginAnimation(TranslateTransform.YProperty, slideIn);

            _dismissTimer.Start();
        }

        public void PositionNearMascot(MascotWindow mascot)
        {
            Rect wa = SystemParameters.WorkArea;
            double h = ActualHeight > 0 ? ActualHeight : 112;
            double w = Width;

            if (mascot != null && mascot.IsVisible)
            {
                // Prefer placing to the left of mascot if on right half, or right of mascot if on left half
                double mascotCenterX = mascot.Left + mascot.Width / 2.0;
                double left;
                if (mascotCenterX > wa.Left + wa.Width / 2.0)
                {
                    left = mascot.Left - w + 4;
                }
                else
                {
                    left = mascot.Left + mascot.Width - 4;
                }

                double top = mascot.Top + (mascot.Height - h) / 2.0;

                // If horizontal doesn't fit cleanly, place above mascot
                if (left < wa.Left || left + w > wa.Right)
                {
                    left = Math.Max(wa.Left + 8, Math.Min(mascot.Left + mascot.Width - w, wa.Right - w - 8));
                    top = mascot.Top - h + 4;
                }

                Left = Math.Max(wa.Left + 6, Math.Min(left, wa.Right - w - 6));
                Top = Math.Max(wa.Top + 6, Math.Min(top, wa.Bottom - h - 6));
            }
            else
            {
                Left = wa.Right - w - 12;
                Top = wa.Bottom - h - 12;
            }
        }

        private void ApplyThemeAndAccent(string kind)
        {
            bool isLight = string.Equals(_controller.Config.Theme, "light", StringComparison.OrdinalIgnoreCase);
            bool isError = string.Equals(kind, EventKind.Error, StringComparison.OrdinalIgnoreCase);

            if (isLight)
            {
                _cardBorder.Background = new SolidColorBrush(Color.FromArgb(245, 248, 250, 252));
                _cardBorder.BorderBrush = new SolidColorBrush(
                    isError ? Color.FromArgb(140, 147, 51, 234) : Color.FromArgb(130, 59, 130, 246));
                _titleText.Foreground = new SolidColorBrush(Color.FromRgb(15, 23, 42));
                _bodyText.Foreground = new SolidColorBrush(Color.FromRgb(71, 85, 105));
                _projectText.Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139));
            }
            else
            {
                // Deep midnight-starry indigo matching Antigravity dark theme
                LinearGradientBrush darkBg = new LinearGradientBrush(
                    Color.FromArgb(242, 17, 22, 43),
                    Color.FromArgb(242, 24, 27, 56),
                    new Point(0, 0),
                    new Point(1, 1));
                _cardBorder.Background = darkBg;
                _cardBorder.BorderBrush = new SolidColorBrush(
                    isError ? Color.FromArgb(165, 168, 85, 247) : Color.FromArgb(140, 99, 102, 241));
                _titleText.Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249));
                _bodyText.Foreground = new SolidColorBrush(Color.FromRgb(199, 210, 254));
                _projectText.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
            }

            Color c1 = isError ? Color.FromRgb(192, 132, 252) : Color.FromRgb(96, 165, 250);
            Color c2 = isError ? Color.FromRgb(147, 51, 234) : Color.FromRgb(37, 99, 235);
            LinearGradientBrush accentBrush = new LinearGradientBrush(c1, c2, new Point(0, 0), new Point(0, 1));
            _accentBar.Background = accentBrush;
            _agentPill.Background = new LinearGradientBrush(c1, c2, new Point(0, 0), new Point(1, 0));
            _progressFill.Background = new LinearGradientBrush(c1, c2, new Point(0, 0), new Point(1, 0));
        }

        private void OnDismissTick(object sender, EventArgs e)
        {
            if (_isHovered) return;

            _remainingMs -= 50;
            double ratio = Math.Max(0, (double)_remainingMs / Math.Max(1, _totalDurationMs));
            _progressFill.Width = 304.0 * ratio;

            if (_remainingMs <= 0)
            {
                _dismissTimer.Stop();
                HideSmoothly();
            }
        }

        public void HideSmoothly()
        {
            _dismissTimer.Stop();
            if (!IsVisible) return;

            DoubleAnimation fadeOut = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(180));
            fadeOut.Completed += delegate
            {
                if (Opacity <= 0.05)
                {
                    Hide();
                }
            };
            BeginAnimation(OpacityProperty, fadeOut);
        }
    }
}
