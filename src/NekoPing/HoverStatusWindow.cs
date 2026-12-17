using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace NekoPing
{
    /// <summary>
    /// High-craft Obsidian / Porcelain Glass Bento hover dashboard inspired by Linear, Raycast, and Apple widgets.
    /// Shows side-by-side dual-group Antigravity quota cards + active sessions with pastel-pink (#F499E0) / white context rings.
    /// </summary>
    public class HoverStatusWindow : Window
    {
        private readonly AppController _controller;
        private readonly Border _cardBorder;
        private readonly Border _topHighlight;
        private readonly StackPanel _rootStack;
        private readonly TranslateTransform _slideTransform;

        public bool IsPointerInside { get; private set; }

        public HoverStatusWindow(AppController controller)
        {
            _controller = controller;

            Title = "NekoPing Hover Status";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 398;
            SizeToContent = SizeToContent.Height;

            _slideTransform = new TranslateTransform(0, 7);

            Grid outer = new Grid();
            outer.Margin = new Thickness(12);
            outer.RenderTransform = _slideTransform;

            _cardBorder = new Border();
            _cardBorder.CornerRadius = new CornerRadius(17);
            _cardBorder.BorderThickness = new Thickness(1.0);
            _cardBorder.ClipToBounds = true;
            _cardBorder.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(2, 4, 10),
                BlurRadius = 28,
                ShadowDepth = 8,
                Opacity = 0.64
            };

            Grid shell = new Grid();
            _topHighlight = new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(18, 0, 18, 0),
                IsHitTestVisible = false
            };

            _rootStack = new StackPanel
            {
                Margin = new Thickness(15, 13, 15, 13)
            };

            shell.Children.Add(_rootStack);
            shell.Children.Add(_topHighlight);
            _cardBorder.Child = shell;
            outer.Children.Add(_cardBorder);
            Content = outer;

            SourceInitialized += delegate
            {
                Win32Interop.ApplyNonActivatingToolStyle(this, false);
            };

            MouseEnter += delegate
            {
                IsPointerInside = true;
                _controller.CancelHoverHideTimer();
            };

            MouseLeave += delegate
            {
                IsPointerInside = false;
                _controller.ScheduleHoverHide();
            };
        }

        public void ShowNearMascot(MascotWindow mascot, QuotaSnapshot quota, List<ConversationEntry> conversations)
        {
            RebuildContent(quota, conversations);

            Opacity = 1.0;
            _cardBorder.BeginAnimation(UIElement.OpacityProperty, null);
            _cardBorder.Opacity = 0.0;

            Show();
            Win32Interop.ApplyNonActivatingToolStyle(this, false);
            UpdateLayout();
            PositionNearMascot(mascot);
            Win32Interop.EnsureTopmostNoActivate(this);

            DoubleAnimation fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(145));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            _cardBorder.BeginAnimation(UIElement.OpacityProperty, fade);

            DoubleAnimation slide = new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(165));
            slide.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            _slideTransform.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        public void UpdateContentInPlace(MascotWindow mascot, QuotaSnapshot quota, List<ConversationEntry> conversations)
        {
            if (!IsVisible) return;
            RebuildContent(quota, conversations);
            UpdateLayout();
            PositionNearMascot(mascot);
            Win32Interop.EnsureTopmostNoActivate(this);
        }

        private void PositionNearMascot(MascotWindow mascot)
        {
            Rect wa = SystemParameters.WorkArea;
            double w = Width;
            double h = ActualHeight > 0 ? ActualHeight : 300;

            if (mascot != null && mascot.IsVisible)
            {
                double mascotCenterX = mascot.Left + mascot.Width / 2.0;
                double left = (mascotCenterX > wa.Left + wa.Width / 2.0)
                    ? mascot.Left - w + 10
                    : mascot.Left + mascot.Width - 10;
                double top = mascot.Top + mascot.Height - h + 6;

                if (left < wa.Left || left + w > wa.Right)
                {
                    left = Math.Max(wa.Left + 8, Math.Min(mascot.Left + mascot.Width - w, wa.Right - w - 8));
                    top = mascot.Top - h + 6;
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

        private void RebuildContent(QuotaSnapshot quota, List<ConversationEntry> conversations)
        {
            _rootStack.Children.Clear();

            bool isLight = string.Equals(_controller.Config.Theme, "light", StringComparison.OrdinalIgnoreCase);

            Brush inkPrimary = new SolidColorBrush(isLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(248, 250, 252));
            Brush inkSecondary = new SolidColorBrush(isLight ? Color.FromRgb(71, 85, 105) : Color.FromRgb(148, 163, 184));
            Brush inkMuted = new SolidColorBrush(isLight ? Color.FromRgb(148, 163, 184) : Color.FromRgb(100, 116, 139));
            Brush surfaceBg = new SolidColorBrush(isLight ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(255, 23, 27, 39));
            Brush surfaceHover = new SolidColorBrush(isLight ? Color.FromArgb(255, 241, 245, 249) : Color.FromArgb(255, 31, 36, 52));
            Brush surfaceBorder = new SolidColorBrush(isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(20, 255, 255, 255));
            Brush hairline = new SolidColorBrush(isLight ? Color.FromArgb(16, 15, 23, 42) : Color.FromArgb(16, 255, 255, 255));

            if (isLight)
            {
                _cardBorder.Background = new LinearGradientBrush(
                    Color.FromArgb(250, 252, 253, 255),
                    Color.FromArgb(250, 244, 247, 252),
                    new Point(0, 0), new Point(0, 1));
                _cardBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(30, 15, 23, 42));
                _topHighlight.Background = new LinearGradientBrush(
                    Color.FromArgb(0, 255, 255, 255),
                    Color.FromArgb(220, 255, 255, 255),
                    new Point(0, 0), new Point(0.5, 0));
            }
            else
            {
                _cardBorder.Background = new LinearGradientBrush(
                    Color.FromArgb(248, 19, 22, 34),
                    Color.FromArgb(248, 11, 13, 21),
                    new Point(0, 0), new Point(0, 1));
                _cardBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
                _topHighlight.Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0),
                        new GradientStop(Color.FromArgb(52, 255, 255, 255), 0.5),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
                    },
                    new Point(0, 0), new Point(1, 0));
            }

            // 1. Quota Bento Header
            bool hasLiveQuota = (quota != null && quota.HasExternalQuota && quota.Groups != null && quota.Groups.Count > 0);
            bool agyFound = (quota != null && quota.AgyCliFound);

            Grid qHeader = new Grid { Margin = new Thickness(2, 0, 2, 8) };
            qHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            qHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock qTitle = new TextBlock
            {
                Text = "模型配额",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = inkPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(qTitle, 0);
            qHeader.Children.Add(qTitle);

            bool isRefreshing = (quota != null && quota.IsRefreshing);
            bool isCachedStale = (quota != null && quota.IsCachedStale);
            bool needsLogin = (quota != null && quota.NeedsLogin);

            if (hasLiveQuota)
            {
                Color dotCol = isRefreshing
                    ? Color.FromRgb(167, 139, 250)
                    : (isCachedStale ? Color.FromRgb(251, 191, 36) : Color.FromRgb(52, 211, 153));
                Color fgCol = isRefreshing
                    ? (isLight ? Color.FromRgb(109, 40, 217) : Color.FromRgb(196, 181, 253))
                    : (isCachedStale
                        ? (isLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(253, 224, 71))
                        : (isLight ? Color.FromRgb(5, 150, 105) : Color.FromRgb(110, 231, 183)));
                string badgeText = isRefreshing
                    ? (isCachedStale ? "缓存 · 同步中" : "刷新中…")
                    : (isCachedStale
                        ? "上次同步 ↻"
                        : (string.IsNullOrWhiteSpace(quota.SourceLabel) ? "实时同步" : quota.SourceLabel));

                Border liveBadge = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(7, 2, 7, 2),
                    Background = new SolidColorBrush(Color.FromArgb(isLight ? (byte)22 : (byte)28, dotCol.R, dotCol.G, dotCol.B)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Cursor = isRefreshing ? Cursors.Arrow : Cursors.Hand,
                    ToolTip = isRefreshing ? "正在从 agy CLI 同步最新配额…" : "点击立即刷新配额"
                };
                StackPanel lp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                lp.Children.Add(new Border
                {
                    Width = 5.5,
                    Height = 5.5,
                    CornerRadius = new CornerRadius(3),
                    Background = new SolidColorBrush(dotCol),
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                lp.Children.Add(new TextBlock
                {
                    Text = badgeText,
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.8,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(fgCol)
                });
                liveBadge.Child = lp;
                if (!isRefreshing)
                {
                    liveBadge.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs args)
                    {
                        args.Handled = true;
                        _controller.ForceRefreshQuotaFromHover();
                    };
                }
                Grid.SetColumn(liveBadge, 1);
                qHeader.Children.Add(liveBadge);
            }
            else if (!agyFound)
            {
                Border copyPill = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 2.5, 8, 2.5),
                    Background = surfaceBg,
                    BorderThickness = new Thickness(1),
                    BorderBrush = surfaceBorder,
                    Cursor = Cursors.Hand,
                    ToolTip = "点击复制官方 agy CLI 安装命令（安装后自动同步真实额度）"
                };
                TextBlock copyLbl = new TextBlock
                {
                    Text = "复制 agy 安装命令",
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.8,
                    Foreground = inkSecondary
                };
                copyPill.Child = copyLbl;
                copyPill.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs args)
                {
                    args.Handled = true;
                    try
                    {
                        Clipboard.SetText("curl.exe -fsSL https://antigravity.google/cli/install.ps1 -o \"$env:TEMP\\install-agy.ps1\"; powershell -ExecutionPolicy Bypass -File \"$env:TEMP\\install-agy.ps1\"");
                        copyLbl.Text = "已复制 ✓";
                    }
                    catch { }
                };
                Grid.SetColumn(copyPill, 1);
                qHeader.Children.Add(copyPill);
            }
            else if (isRefreshing)
            {
                Border syncPill = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 2, 8, 2),
                    Background = new SolidColorBrush(Color.FromArgb(isLight ? (byte)22 : (byte)30, 167, 139, 250)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                syncPill.Child = new TextBlock
                {
                    Text = "正在同步配额…",
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.8,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(isLight ? Color.FromRgb(109, 40, 217) : Color.FromRgb(196, 181, 253))
                };
                Grid.SetColumn(syncPill, 1);
                qHeader.Children.Add(syncPill);
            }
            else if (needsLogin)
            {
                TextBlock loginHint = new TextBlock
                {
                    Text = "终端运行 agy 登录",
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(loginHint, 1);
                qHeader.Children.Add(loginHint);
            }
            else
            {
                Border retryPill = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 2.5, 8, 2.5),
                    Background = surfaceBg,
                    BorderThickness = new Thickness(1),
                    BorderBrush = surfaceBorder,
                    Cursor = Cursors.Hand,
                    ToolTip = "网络或代理刚启动，点击立即重试同步配额"
                };
                retryPill.Child = new TextBlock
                {
                    Text = "等待网络 · 点此重试 ↻",
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.8,
                    Foreground = new SolidColorBrush(isLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(253, 224, 71))
                };
                retryPill.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs args)
                {
                    args.Handled = true;
                    _controller.ForceRefreshQuotaFromHover();
                };
                Grid.SetColumn(retryPill, 1);
                qHeader.Children.Add(retryPill);
            }
            _rootStack.Children.Add(qHeader);

            // 2. Side-by-Side 2-Column Bento Quota Cards (Apple / Linear widget look)
            if (hasLiveQuota)
            {
                if (quota.Groups.Count >= 2)
                {
                    UniformGrid bento = new UniformGrid { Columns = 2, Margin = new Thickness(-3.5, 0, -3.5, 0) };
                    for (int g = 0; g < Math.Min(2, quota.Groups.Count); g++)
                    {
                        bento.Children.Add(CreateBentoQuotaCard(quota.Groups[g], isLight, surfaceBg, surfaceBorder, inkPrimary, inkSecondary, inkMuted, true));
                    }
                    _rootStack.Children.Add(bento);
                    for (int g = 2; g < quota.Groups.Count; g++)
                    {
                        _rootStack.Children.Add(CreateBentoQuotaCard(quota.Groups[g], isLight, surfaceBg, surfaceBorder, inkPrimary, inkSecondary, inkMuted, false));
                    }
                }
                else
                {
                    _rootStack.Children.Add(CreateBentoQuotaCard(quota.Groups[0], isLight, surfaceBg, surfaceBorder, inkPrimary, inkSecondary, inkMuted, false));
                }
            }
            else
            {
                int fhTurns = quota != null ? quota.LocalFiveHourTurns : 0;
                int wkTurns = quota != null ? quota.LocalWeeklyTurns : 0;
                Border fallbackCard = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(11, 9, 11, 6),
                    Background = surfaceBg,
                    BorderBrush = surfaceBorder,
                    BorderThickness = new Thickness(1)
                };
                StackPanel fs = new StackPanel();
                fs.Children.Add(CreateSlimMeter("5 小时窗口", string.Format("{0} 轮", fhTurns), "", Math.Min(1.0, fhTurns / 30.0),
                    Color.FromRgb(96, 165, 250), Color.FromRgb(129, 140, 248), inkSecondary, inkPrimary, inkMuted, isLight));
                fs.Children.Add(CreateSlimMeter("本周窗口", string.Format("{0} 轮", wkTurns), "", Math.Min(1.0, wkTurns / 150.0),
                    Color.FromRgb(167, 139, 250), Color.FromRgb(244, 153, 224), inkSecondary, inkPrimary, inkMuted, isLight));
                fallbackCard.Child = fs;
                _rootStack.Children.Add(fallbackCard);
            }

            // 3. Active Conversations Section
            int runningCount = 0;
            if (conversations != null)
            {
                for (int i = 0; i < conversations.Count; i++)
                {
                    if (conversations[i].NeedsAttention ||
                        string.Equals(conversations[i].RunState, "RUN_STATE_RUNNING", StringComparison.OrdinalIgnoreCase))
                    {
                        runningCount++;
                    }
                }
            }

            Grid cHeader = new Grid { Margin = new Thickness(2, 12, 2, 7) };
            cHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock cTitle = new TextBlock
            {
                Text = "活跃对话",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = inkPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(cTitle, 0);
            cHeader.Children.Add(cTitle);

            TextBlock cSub = new TextBlock
            {
                Text = runningCount > 0 ? string.Format("{0} 个活跃 · 单击直达", runningCount) : "单击进入窗口",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10,
                Foreground = runningCount > 0
                    ? new SolidColorBrush(Color.FromRgb(244, 153, 224))
                    : inkMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(cSub, 1);
            cHeader.Children.Add(cSub);
            _rootStack.Children.Add(cHeader);

            if (conversations == null || conversations.Count == 0)
            {
                Border emptyBox = new Border
                {
                    CornerRadius = new CornerRadius(12),
                    Padding = new Thickness(12, 10, 12, 10),
                    Background = surfaceBg,
                    BorderBrush = surfaceBorder,
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand
                };
                emptyBox.Child = new TextBlock
                {
                    Text = "暂无同步到的活跃对话 · 点击切回 Antigravity",
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 11,
                    Foreground = inkMuted
                };
                emptyBox.MouseEnter += delegate { emptyBox.Background = surfaceHover; };
                emptyBox.MouseLeave += delegate { emptyBox.Background = surfaceBg; };
                emptyBox.MouseLeftButtonUp += delegate
                {
                    HideSmoothly();
                    _controller.FocusTargetAndClear();
                };
                _rootStack.Children.Add(emptyBox);
            }
            else
            {
                // Grouped inset list container with crisp 1px hairlines
                Border listCard = new Border
                {
                    CornerRadius = new CornerRadius(13),
                    Background = surfaceBg,
                    BorderBrush = surfaceBorder,
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true
                };
                StackPanel listStack = new StackPanel();
                for (int i = 0; i < conversations.Count; i++)
                {
                    listStack.Children.Add(CreateConversationRow(conversations[i], isLight, surfaceHover, inkPrimary, inkSecondary, inkMuted));
                    if (i < conversations.Count - 1)
                    {
                        listStack.Children.Add(new Border
                        {
                            Height = 1,
                            Background = hairline,
                            Margin = new Thickness(12, 0, 12, 0)
                        });
                    }
                }
                listCard.Child = listStack;
                _rootStack.Children.Add(listCard);
            }
        }

        private Border CreateBentoQuotaCard(QuotaBucket bucket, bool isLight, Brush surfaceBg, Brush surfaceBorder,
            Brush inkPrimary, Brush inkSecondary, Brush inkMuted, bool compact)
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(11, 9, 11, 5),
                Margin = compact ? new Thickness(3.5, 0, 3.5, 0) : new Thickness(0, 6, 0, 0),
                Background = surfaceBg,
                BorderBrush = surfaceBorder,
                BorderThickness = new Thickness(1)
            };

            StackPanel sp = new StackPanel();
            string gName = string.IsNullOrWhiteSpace(bucket.GroupName) ? "模型额度" : bucket.GroupName;
            if (compact)
            {
                gName = gName.Replace("模型", "").Replace("与", "·").Trim();
            }

            sp.Children.Add(new TextBlock
            {
                Text = gName,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = inkPrimary,
                Margin = new Thickness(0, 0, 0, 7),
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            if (bucket.HasWeekly)
            {
                Color c1; Color c2; Brush pctBrush;
                GetPaletteForRemaining(bucket.WeeklyRemainingPercent, isLight, out c1, out c2, out pctBrush);
                sp.Children.Add(CreateSlimMeter(
                    "每周",
                    string.Format("{0:0}%", bucket.WeeklyRemainingPercent),
                    bucket.WeeklyResetText,
                    bucket.WeeklyRemainingPercent / 100.0,
                    c1, c2, inkSecondary, pctBrush, inkMuted, isLight));
            }

            if (bucket.HasFiveHour)
            {
                Color c1; Color c2; Brush pctBrush;
                GetPaletteForRemaining(bucket.FiveHourRemainingPercent, isLight, out c1, out c2, out pctBrush);
                sp.Children.Add(CreateSlimMeter(
                    "5 小时",
                    string.Format("{0:0}%", bucket.FiveHourRemainingPercent),
                    bucket.FiveHourResetText,
                    bucket.FiveHourRemainingPercent / 100.0,
                    c1, c2, inkSecondary, pctBrush, inkMuted, isLight));
            }

            card.Child = sp;
            return card;
        }

        private static void GetPaletteForRemaining(double remPct, bool isLight, out Color c1, out Color c2, out Brush textBrush)
        {
            if (remPct <= 15.0)
            {
                c1 = Color.FromRgb(244, 114, 182);
                c2 = Color.FromRgb(168, 85, 247);
                textBrush = new SolidColorBrush(isLight ? Color.FromRgb(147, 51, 234) : Color.FromRgb(244, 153, 224));
            }
            else if (remPct <= 35.0)
            {
                c1 = Color.FromRgb(251, 191, 36);
                c2 = Color.FromRgb(245, 158, 11);
                textBrush = new SolidColorBrush(isLight ? Color.FromRgb(180, 83, 9) : Color.FromRgb(253, 224, 71));
            }
            else
            {
                c1 = Color.FromRgb(96, 165, 250);
                c2 = Color.FromRgb(52, 211, 153);
                textBrush = new SolidColorBrush(isLight ? Color.FromRgb(5, 150, 105) : Color.FromRgb(110, 231, 183));
            }
        }

        private StackPanel CreateSlimMeter(string label, string pctText, string resetText, double ratio,
            Color c1, Color c2, Brush labelFg, Brush pctFg, Brush mutedFg, bool isLight)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };

            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock l = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10.5,
                Foreground = labelFg,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            Grid.SetColumn(l, 0);
            top.Children.Add(l);

            TextBlock r = new TextBlock
            {
                Text = pctText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = pctFg,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            Grid.SetColumn(r, 1);
            top.Children.Add(r);
            sp.Children.Add(top);

            // Sleek 4px rounded progress track
            Grid barHost = new Grid { Height = 4 };
            barHost.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(isLight ? Color.FromRgb(226, 232, 240) : Color.FromArgb(42, 255, 255, 255))
            });

            double clamped = Math.Max(0.03, Math.Min(1.0, ratio));
            Grid fillGrid = new Grid();
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(clamped, GridUnitType.Star) });
            fillGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.0001, 1.0 - clamped), GridUnitType.Star) });

            Border fill = new Border
            {
                CornerRadius = new CornerRadius(2),
                Background = new LinearGradientBrush(c1, c2, new Point(0, 0), new Point(1, 0))
            };
            Grid.SetColumn(fill, 0);
            fillGrid.Children.Add(fill);
            barHost.Children.Add(fillGrid);
            sp.Children.Add(barHost);

            if (!string.IsNullOrWhiteSpace(resetText))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = resetText,
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.2,
                    Foreground = mutedFg,
                    Margin = new Thickness(0, 3, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }

            return sp;
        }

        private Border CreateConversationRow(ConversationEntry entry, bool isLight, Brush hoverBg,
            Brush inkPrimary, Brush inkSecondary, Brush inkMuted)
        {
            bool isRunning = string.Equals(entry.RunState, "RUN_STATE_RUNNING", StringComparison.OrdinalIgnoreCase);
            bool needsAttention = entry.NeedsAttention;
            bool isError = entry.IsError;

            Color dotColor = isError
                ? Color.FromRgb(192, 132, 252)
                : (needsAttention
                    ? Color.FromRgb(96, 165, 250)
                    : (isRunning ? Color.FromRgb(244, 153, 224) : Color.FromRgb(100, 116, 139)));

            Border row = new Border
            {
                Padding = new Thickness(11, 8.5, 11, 8.5),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            StackPanel stack = new StackPanel();
            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Glowing halo status dot
            Grid dotHost = new Grid { Width = 14, Height = 14, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            if (isRunning || needsAttention)
            {
                dotHost.Children.Add(new Ellipse
                {
                    Width = 14,
                    Height = 14,
                    Fill = new SolidColorBrush(Color.FromArgb(46, dotColor.R, dotColor.G, dotColor.B))
                });
            }
            dotHost.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = new SolidColorBrush(dotColor)
            });
            Grid.SetColumn(dotHost, 0);
            topRow.Children.Add(dotHost);

            TextBlock nameTxt = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(entry.Title) ? "未命名对话" : entry.Title,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.8,
                FontWeight = (isRunning || needsAttention) ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = inkPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameTxt, 1);
            topRow.Children.Add(nameTxt);

            string convId = entry.Id;
            StackPanel rightSlot = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (needsAttention)
            {
                Border actionBtn = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(8, 2.5, 8, 2.5),
                    Margin = new Thickness(8, 0, 0, 0),
                    Background = new LinearGradientBrush(
                        isError ? Color.FromRgb(192, 132, 252) : Color.FromRgb(96, 165, 250),
                        isError ? Color.FromRgb(147, 51, 234) : Color.FromRgb(59, 130, 246),
                        new Point(0, 0), new Point(1, 0)),
                    Cursor = Cursors.Hand
                };
                actionBtn.Child = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(entry.AttentionLabel) ? "去审批 ↗" : entry.AttentionLabel,
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.8,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White
                };
                actionBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs args)
                {
                    args.Handled = true;
                    HideSmoothly();
                    _controller.OpenConversationAndClear(convId);
                };
                rightSlot.Children.Add(actionBtn);
            }
            else if (isRunning)
            {
                Border runTag = new Border
                {
                    CornerRadius = new CornerRadius(6.5),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Margin = new Thickness(6, 0, 0, 0),
                    Background = new SolidColorBrush(Color.FromArgb(30, 244, 153, 224))
                };
                runTag.Child = new TextBlock
                {
                    Text = "工作中",
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 9.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(244, 153, 224))
                };
                rightSlot.Children.Add(runTag);
            }

            if (entry.HasContextUsage)
            {
                rightSlot.Children.Add(CreateContextRingWithLabel(
                    entry.ContextUsedPercent,
                    entry.ContextUsedTokens,
                    entry.ContextLimitTokens,
                    inkMuted,
                    isLight));
            }

            if (rightSlot.Children.Count > 0)
            {
                Grid.SetColumn(rightSlot, 2);
                topRow.Children.Add(rightSlot);
            }

            stack.Children.Add(topRow);

            if (needsAttention && !string.IsNullOrWhiteSpace(entry.AttentionDetail))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = entry.AttentionDetail,
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 10.2,
                    Foreground = inkSecondary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(22, 3, 0, 0)
                });
            }

            row.Child = stack;
            row.MouseEnter += delegate { row.Background = hoverBg; };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate
            {
                HideSmoothly();
                _controller.OpenConversationAndClear(convId);
            };
            return row;
        }

        private UIElement CreateContextRingWithLabel(double usedPercent, long usedTokens, long limitTokens, Brush mutedFg, bool isLight)
        {
            double pct = Math.Max(0.0, Math.Min(100.0, usedPercent));
            const double size = 18.0;
            const double stroke = 2.4;
            double radius = (size - stroke) / 2.0;
            double cx = size / 2.0;
            double cy = size / 2.0;

            StackPanel wrap = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                Background = Brushes.Transparent
            };

            string usedK = (usedTokens / 1000.0).ToString("0.0") + "K";
            string limitK = (limitTokens / 1000.0).ToString("0") + "K";
            wrap.ToolTip = string.Format("上下文用量：{0:0}%（{1} / {2} Token）", pct, usedK, limitK);

            wrap.Children.Add(new TextBlock
            {
                Text = string.Format("{0:0}%", pct),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10,
                Foreground = mutedFg,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            });

            Grid host = new Grid
            {
                Width = size,
                Height = size,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Frosted translucent glass track (subtle obsidian-silver in dark, soft mist in light)
            Brush unusedBrush = new SolidColorBrush(isLight
                ? Color.FromArgb(26, 15, 23, 42)
                : Color.FromArgb(34, 255, 255, 255));
            host.Children.Add(new Ellipse
            {
                Width = size,
                Height = size,
                Stroke = unusedBrush,
                StrokeThickness = stroke
            });

            // Frosted starlight sakura-to-lavender gradient arc (#F4B8E4 -> #A78BFA),
            // shifting gracefully to warm coral (#FB7185 -> #F43F5E) when usage > 80%
            Brush usedBrush = pct >= 80.0
                ? (Brush)new LinearGradientBrush(Color.FromRgb(251, 113, 133), Color.FromRgb(244, 63, 94), new Point(0, 0), new Point(1, 1))
                : (Brush)new LinearGradientBrush(Color.FromRgb(244, 184, 228), Color.FromRgb(167, 139, 250), new Point(0, 0), new Point(1, 1));
            if (pct >= 99.5)
            {
                host.Children.Add(new Ellipse
                {
                    Width = size,
                    Height = size,
                    Stroke = usedBrush,
                    StrokeThickness = stroke
                });
            }
            else if (pct > 0.5)
            {
                double angleDeg = pct / 100.0 * 360.0;
                double rad = (angleDeg - 90.0) * Math.PI / 180.0;
                Point start = new Point(cx, cy - radius);
                Point end = new Point(cx + radius * Math.Cos(rad), cy + radius * Math.Sin(rad));
                bool isLargeArc = angleDeg > 180.0;

                PathFigure fig = new PathFigure();
                fig.StartPoint = start;
                fig.IsClosed = false;
                fig.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0.0, isLargeArc, SweepDirection.Clockwise, true));

                PathGeometry geom = new PathGeometry();
                geom.Figures.Add(fig);

                host.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = geom,
                    Stroke = usedBrush,
                    StrokeThickness = stroke,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }

            wrap.Children.Add(host);
            return wrap;
        }

        public void HideSmoothly()
        {
            if (!IsVisible) return;
            IsPointerInside = false;
            Hide();
        }
    }
}
