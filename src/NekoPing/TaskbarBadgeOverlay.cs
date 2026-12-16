using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// Zero-injection Windows 11/10 taskbar badge overlay.
    /// Locates the target Agent button (e.g. Antigravity) on Shell_TrayWnd via UI Automation
    /// and positions a crisp, click-through blue/purple white-digit circle badge at its top-right corner.
    /// </summary>
    public class TaskbarBadgeOverlay
    {
        private readonly AppController _controller;
        private readonly Window _window;
        private readonly Border _pill;
        private readonly TextBlock _countText;
        private readonly DispatcherTimer _syncTimer;

        private int _unreadCount;
        private bool _hasError;
        private bool _enabled;

        public TaskbarBadgeOverlay(AppController controller)
        {
            _controller = controller;
            _enabled = controller.Config.ShowTaskbarBadge;

            _window = new Window();
            _window.Title = "NekoPing Taskbar Badge";
            _window.WindowStyle = WindowStyle.None;
            _window.AllowsTransparency = true;
            _window.Background = Brushes.Transparent;
            _window.Topmost = true;
            _window.ShowInTaskbar = false;
            _window.ShowActivated = false;
            _window.ResizeMode = ResizeMode.NoResize;
            _window.SizeToContent = SizeToContent.WidthAndHeight;
            _window.IsHitTestVisible = false;

            _countText = new TextBlock();
            _countText.FontFamily = new FontFamily("Segoe UI");
            _countText.FontWeight = FontWeights.Bold;
            _countText.FontSize = 10.5;
            _countText.Foreground = Brushes.White;
            _countText.HorizontalAlignment = HorizontalAlignment.Center;
            _countText.VerticalAlignment = VerticalAlignment.Center;
            _countText.Margin = new Thickness(0, -0.5, 0, 0);

            _pill = new Border();
            _pill.MinWidth = 18;
            _pill.Height = 18;
            _pill.CornerRadius = new CornerRadius(9);
            _pill.Padding = new Thickness(4.5, 0, 4.5, 0);
            _pill.BorderThickness = new Thickness(1.3);
            _pill.BorderBrush = new SolidColorBrush(Color.FromArgb(245, 15, 23, 42));
            _pill.Child = _countText;
            _pill.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(0, 0, 0),
                BlurRadius = 6,
                ShadowDepth = 1,
                Opacity = 0.55
            };

            Grid host = new Grid();
            host.Margin = new Thickness(4);
            host.Children.Add(_pill);
            _window.Content = host;

            _window.SourceInitialized += delegate
            {
                Win32Interop.ApplyNonActivatingToolStyle(_window, true);
            };

            _syncTimer = new DispatcherTimer();
            _syncTimer.Interval = TimeSpan.FromMilliseconds(900);
            _syncTimer.Tick += delegate { RefreshPositionAndVisibility(); };
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            RefreshPositionAndVisibility();
        }

        public void UpdateBadge(int unreadCount, bool hasError)
        {
            _unreadCount = unreadCount;
            _hasError = hasError;

            if (_unreadCount <= 0 || !_enabled)
            {
                _syncTimer.Stop();
                if (_window.IsVisible) _window.Hide();
                return;
            }

            ApplyVisualStyle();
            RefreshPositionAndVisibility();
            if (!_syncTimer.IsEnabled) _syncTimer.Start();
        }

        private void ApplyVisualStyle()
        {
            string label = _unreadCount > 99 ? "99+" : _unreadCount.ToString();
            _countText.Text = label;

            Color mainColor = ParseMediaColor(
                _hasError ? _controller.Config.BadgeErrorColor : _controller.Config.BadgeNormalColor,
                _hasError ? Color.FromRgb(147, 51, 234) : Color.FromRgb(37, 99, 235));
            Color hiColor = _hasError
                ? Color.FromRgb(192, 132, 252)
                : Color.FromRgb(96, 165, 250);

            LinearGradientBrush bg = new LinearGradientBrush(hiColor, mainColor, new Point(0, 0), new Point(1, 1));
            _pill.Background = bg;

            Color txtColor = ParseMediaColor(_controller.Config.BadgeTextColor, Colors.White);
            _countText.Foreground = new SolidColorBrush(txtColor);
        }

        private void RefreshPositionAndVisibility()
        {
            if (!_enabled || _unreadCount <= 0)
            {
                if (_window.IsVisible) _window.Hide();
                return;
            }

            if (Win32Interop.IsFullscreenAppActive())
            {
                if (_window.IsVisible) _window.Hide();
                return;
            }

            Rect buttonRect = FindTargetTaskbarButtonRect(_controller.Config.TaskbarButtonNames);
            if (buttonRect.IsEmpty || buttonRect.Width <= 0 || buttonRect.Height <= 0)
            {
                if (_window.IsVisible) _window.Hide();
                return;
            }

            double scale = Win32Interop.GetDpiScale(_window);
            if (scale <= 0) scale = 1.0;

            double dipRight = buttonRect.Right / scale;
            double dipTop = buttonRect.Top / scale;

            // Measure window size once
            if (!_window.IsVisible)
            {
                _window.Left = -10000;
                _window.Top = -10000;
                _window.Show();
                Win32Interop.ApplyNonActivatingToolStyle(_window, true);
            }

            double w = _window.ActualWidth > 0 ? _window.ActualWidth : 26;
            double left = dipRight - w + 4;
            double top = dipTop - 1;

            _window.Left = left;
            _window.Top = top;
            Win32Interop.EnsureTopmostNoActivate(_window);
        }

        private static Rect FindTargetTaskbarButtonRect(IList<string> buttonNames)
        {
            if (buttonNames == null || buttonNames.Count == 0) return Rect.Empty;

            try
            {
                AutomationElement root = AutomationElement.RootElement;
                if (root == null) return Rect.Empty;

                AutomationElement tray = root.FindFirst(
                    TreeScope.Children,
                    new PropertyCondition(AutomationElement.ClassNameProperty, "Shell_TrayWnd"));
                if (tray == null) return Rect.Empty;

                AutomationElementCollection buttons = tray.FindAll(
                    TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
                if (buttons == null || buttons.Count == 0) return Rect.Empty;

                Rect fallbackRect = Rect.Empty;

                for (int i = 0; i < buttons.Count; i++)
                {
                    AutomationElement el = buttons[i];
                    string name = "";
                    string aid = "";
                    try
                    {
                        name = el.Current.Name ?? "";
                        aid = el.Current.AutomationId ?? "";
                    }
                    catch
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(name)) continue;

                    bool matched = false;
                    for (int k = 0; k < buttonNames.Count; k++)
                    {
                        string target = buttonNames[k];
                        if (!string.IsNullOrWhiteSpace(target) &&
                            name.StartsWith(target.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            matched = true;
                            break;
                        }
                    }
                    if (!matched) continue;

                    Rect r = el.Current.BoundingRectangle;
                    if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) continue;

                    // Prefer an actively running window button (e.g. "Antigravity - 1 个运行窗口" / "running window" / .exe AppId)
                    bool isRunningButton =
                        name.IndexOf("运行窗口", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("running window", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        aid.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

                    if (isRunningButton)
                    {
                        return r;
                    }

                    if (fallbackRect.IsEmpty)
                    {
                        fallbackRect = r;
                    }
                }

                return fallbackRect;
            }
            catch
            {
                return Rect.Empty;
            }
        }

        public static Color ParseMediaColor(string hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                {
                    object c = ColorConverter.ConvertFromString(hex.Trim());
                    if (c is Color) return (Color)c;
                }
            }
            catch
            {
            }
            return fallback;
        }

        public void Close()
        {
            _syncTimer.Stop();
            try { _window.Close(); } catch { }
        }
    }
}
