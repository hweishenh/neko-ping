using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace NekoPing
{
    /// <summary>
    /// High-craft Obsidian / Porcelain Glass segmented control popover inspired by Raycast, Linear, and macOS.
    /// Zero-scroll 3-tab layout (Forms / Interactions / System) with all 14 live animated expressions
    /// and S/M/L/XL size presets.
    /// </summary>
    public class MenuPopupWindow : Window
    {
        private readonly AppController _controller;
        private readonly Border _panelBorder;
        private readonly Border _topHighlight;
        private readonly StackPanel _rootStack;
        private readonly ScaleTransform _scaleAnim;
        private int _activeTab = 0; // 0 = 形态, 1 = 互动, 2 = 系统

        public MenuPopupWindow(AppController controller)
        {
            _controller = controller;

            Title = "NekoPing Control Panel";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 414;
            SizeToContent = SizeToContent.Height;

            _scaleAnim = new ScaleTransform(0.96, 0.96);

            Grid outer = new Grid();
            outer.Margin = new Thickness(14);
            outer.RenderTransformOrigin = new Point(0.5, 0.92);
            outer.RenderTransform = _scaleAnim;

            _panelBorder = new Border();
            _panelBorder.CornerRadius = new CornerRadius(18);
            _panelBorder.BorderThickness = new Thickness(1.0);
            _panelBorder.ClipToBounds = true;
            _panelBorder.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(2, 4, 10),
                BlurRadius = 32,
                ShadowDepth = 10,
                Opacity = 0.68
            };

            Grid shellGrid = new Grid();

            // Subtle 1px top specular catch (macOS / Raycast glass sheen)
            _topHighlight = new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(18, 0, 18, 0),
                IsHitTestVisible = false
            };

            _rootStack = new StackPanel
            {
                Margin = new Thickness(16, 15, 16, 14)
            };

            shellGrid.Children.Add(_rootStack);
            shellGrid.Children.Add(_topHighlight);
            _panelBorder.Child = shellGrid;
            outer.Children.Add(_panelBorder);
            Content = outer;

            Deactivated += delegate { CloseSafely(); };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) CloseSafely();
            };
        }

        public void OpenNear(Point anchorDip, bool isMascotAnchor)
        {
            RebuildContent();
            Opacity = 0;
            Show();
            UpdateLayout();

            Rect wa = SystemParameters.WorkArea;
            double w = Width;
            double h = ActualHeight > 0 ? ActualHeight : 520;

            double left;
            double top;
            if (isMascotAnchor)
            {
                left = (anchorDip.X > wa.Left + wa.Width / 2.0)
                    ? anchorDip.X - w + 12
                    : anchorDip.X + 120;
                top = anchorDip.Y + 120 - h;
            }
            else
            {
                left = anchorDip.X - w + 24;
                top = anchorDip.Y - h - 8;
            }

            Left = Math.Max(wa.Left + 8, Math.Min(left, wa.Right - w - 8));
            Top = Math.Max(wa.Top + 8, Math.Min(top, wa.Bottom - h - 8));

            Activate();
            Win32Interop.EnsureTopmostNoActivate(this);

            DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150));
            fade.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, fade);

            DoubleAnimation sc = new DoubleAnimation(0.96, 1.0, TimeSpan.FromMilliseconds(175));
            sc.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            _scaleAnim.BeginAnimation(ScaleTransform.ScaleXProperty, sc);
            _scaleAnim.BeginAnimation(ScaleTransform.ScaleYProperty, sc);
        }

        private void RebuildContent()
        {
            _rootStack.Children.Clear();

            NekoConfig cfg = _controller.Config;
            bool isLight = string.Equals(cfg.Theme, "light", StringComparison.OrdinalIgnoreCase);

            // Refined Obsidian Glass (Dark) vs Porcelain Glass (Light) palette
            Brush inkPrimary = new SolidColorBrush(isLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(248, 250, 252));
            Brush inkSecondary = new SolidColorBrush(isLight ? Color.FromRgb(71, 85, 105) : Color.FromRgb(148, 163, 184));
            Brush inkMuted = new SolidColorBrush(isLight ? Color.FromRgb(148, 163, 184) : Color.FromRgb(100, 116, 139));
            Brush surfaceBg = new SolidColorBrush(isLight ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(255, 23, 27, 39));
            Brush surfaceHover = new SolidColorBrush(isLight ? Color.FromArgb(255, 241, 245, 249) : Color.FromArgb(255, 31, 36, 52));
            Brush surfaceBorder = new SolidColorBrush(isLight ? Color.FromArgb(22, 15, 23, 42) : Color.FromArgb(20, 255, 255, 255));
            Brush hairline = new SolidColorBrush(isLight ? Color.FromArgb(16, 15, 23, 42) : Color.FromArgb(16, 255, 255, 255));
            Brush trackBg = new SolidColorBrush(isLight ? Color.FromRgb(236, 240, 246) : Color.FromArgb(255, 9, 11, 17));
            Brush pillActiveBg = new SolidColorBrush(isLight ? Color.FromRgb(255, 255, 255) : Color.FromArgb(255, 31, 37, 54));

            if (isLight)
            {
                _panelBorder.Background = new LinearGradientBrush(
                    Color.FromArgb(250, 252, 253, 255),
                    Color.FromArgb(250, 244, 247, 252),
                    new Point(0, 0), new Point(0, 1));
                _panelBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(30, 15, 23, 42));
                _topHighlight.Background = new LinearGradientBrush(
                    Color.FromArgb(0, 255, 255, 255),
                    Color.FromArgb(220, 255, 255, 255),
                    new Point(0, 0), new Point(0.5, 0));
            }
            else
            {
                _panelBorder.Background = new LinearGradientBrush(
                    Color.FromArgb(248, 19, 22, 34),
                    Color.FromArgb(248, 11, 13, 21),
                    new Point(0, 0), new Point(0, 1));
                _panelBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255));
                _topHighlight.Background = new LinearGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0),
                        new GradientStop(Color.FromArgb(52, 255, 255, 255), 0.5),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
                    },
                    new Point(0, 0), new Point(1, 0));
            }

            // 1. Minimalist Obsidian Header
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid avatarHost = new Grid { Width = 40, Height = 40, Margin = new Thickness(0, 0, 10, 0) };
            Border avatarCircle = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(20),
                Background = surfaceBg,
                BorderBrush = surfaceBorder,
                BorderThickness = new Thickness(1)
            };
            Image miniAvatar = new Image
            {
                Width = 34,
                Height = 34,
                Source = _controller.GetCurrentMascotSprite(),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(miniAvatar, BitmapScalingMode.HighQuality);
            avatarCircle.Child = miniAvatar;
            avatarHost.Children.Add(avatarCircle);

            Color statusDotColor = _controller.ErrorUnread > 0
                ? Color.FromRgb(192, 132, 252)
                : (_controller.TotalUnread > 0
                    ? Color.FromRgb(96, 165, 250)
                    : (_controller.IsAiWorking
                        ? Color.FromRgb(244, 153, 224)
                        : (cfg.Paused ? Color.FromRgb(100, 116, 139) : Color.FromRgb(52, 211, 153))));

            Border statusDot = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(statusDotColor),
                BorderBrush = new SolidColorBrush(isLight ? Colors.White : Color.FromRgb(17, 20, 31)),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            avatarHost.Children.Add(statusDot);
            Grid.SetColumn(avatarHost, 0);
            header.Children.Add(avatarHost);

            StackPanel brandStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandStack.Children.Add(new TextBlock
            {
                Text = "NekoPing",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = inkPrimary
            });

            string statusLine = _controller.TotalUnread > 0
                ? (_controller.ErrorUnread > 0
                    ? string.Format("{0} 条待处理 · 含 {1} 条报错", _controller.TotalUnread, _controller.ErrorUnread)
                    : string.Format("{0} 条待处理消息", _controller.TotalUnread))
                : (_controller.IsAiWorking ? "AI 正在努力敲码中" : (cfg.Paused ? "免打扰已开启" : "星夜守护 Antigravity 中"));

            brandStack.Children.Add(new TextBlock
            {
                Text = statusLine,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11,
                Foreground = inkSecondary,
                Margin = new Thickness(0, 1, 0, 0)
            });
            Grid.SetColumn(brandStack, 1);
            header.Children.Add(brandStack);

            StackPanel ctaRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (_controller.TotalUnread > 0)
            {
                ctaRow.Children.Add(CreateActionPill("已读", surfaceBg, surfaceHover, inkPrimary, surfaceBorder, delegate
                {
                    _controller.ClearUnread();
                    RebuildContent();
                }, new Thickness(0, 0, 6, 0)));
            }
            Brush primaryBg = new SolidColorBrush(isLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(241, 245, 249));
            Brush primaryHover = new SolidColorBrush(isLight ? Color.FromRgb(30, 41, 59) : Color.FromRgb(255, 255, 255));
            Brush primaryFg = new SolidColorBrush(isLight ? Colors.White : Color.FromRgb(15, 23, 42));
            ctaRow.Children.Add(CreateActionPill("切回窗口 ↗", primaryBg, primaryHover, primaryFg, Brushes.Transparent, delegate
            {
                CloseSafely();
                _controller.FocusTargetAndClear();
            }, new Thickness(0)));
            Grid.SetColumn(ctaRow, 2);
            header.Children.Add(ctaRow);
            _rootStack.Children.Add(header);

            // 2. macOS / Raycast Segmented Pill Navigation Bar
            _rootStack.Children.Add(CreateSegmentedTabs(trackBg, pillActiveBg, surfaceBorder, inkPrimary, inkSecondary, isLight));

            // 3. Active Tab Body (zero scrollbar, crisp spacing)
            if (_activeTab == 0)
            {
                BuildFormsTab(cfg, isLight, inkPrimary, inkSecondary, inkMuted, surfaceBg, surfaceHover, surfaceBorder, trackBg, pillActiveBg);
            }
            else if (_activeTab == 1)
            {
                BuildInteractionsTab(cfg, isLight, inkPrimary, inkSecondary, inkMuted, surfaceBg, surfaceHover, surfaceBorder, hairline);
            }
            else
            {
                BuildSystemTab(cfg, isLight, inkPrimary, inkSecondary, inkMuted, surfaceBg, surfaceHover, surfaceBorder, hairline);
            }

            // 4. Whisper-Quiet 2-Button Footer Dock
            _rootStack.Children.Add(new Border { Height = 1, Background = hairline, Margin = new Thickness(0, 12, 0, 10) });
            UniformGrid footer = new UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 0) };
            footer.Children.Add(CreateFooterPill(cfg.ShowMascot ? "隐藏猫娘" : "显示猫娘", surfaceBg, surfaceHover, surfaceBorder, inkSecondary, delegate
            {
                _controller.ToggleShowMascot();
                CloseSafely();
            }));
            footer.Children.Add(CreateFooterPill("退出程序", surfaceBg, surfaceHover, surfaceBorder, new SolidColorBrush(Color.FromRgb(248, 113, 113)), delegate
            {
                CloseSafely();
                _controller.Shutdown();
            }));
            _rootStack.Children.Add(footer);
        }

        private Border CreateSegmentedTabs(Brush trackBg, Brush activeBg, Brush borderBrush, Brush inkPrimary, Brush inkSecondary, bool isLight)
        {
            Border track = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(3),
                Background = trackBg,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 12)
            };

            UniformGrid grid = new UniformGrid { Columns = 3 };
            string[] labels = new string[] { "形态与尺寸", "互动体验", "提醒与系统" };
            for (int i = 0; i < labels.Length; i++)
            {
                int tabIdx = i;
                bool active = (_activeTab == tabIdx);
                Border seg = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(0, 6, 0, 6),
                    Cursor = Cursors.Hand,
                    Background = active ? activeBg : Brushes.Transparent,
                    BorderThickness = new Thickness(active ? 1 : 0),
                    BorderBrush = active
                        ? new SolidColorBrush(isLight ? Color.FromArgb(20, 15, 23, 42) : Color.FromArgb(28, 255, 255, 255))
                        : Brushes.Transparent
                };
                seg.Child = new TextBlock
                {
                    Text = labels[i],
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 11.5,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = active ? inkPrimary : inkSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                seg.MouseLeftButtonUp += delegate
                {
                    if (_activeTab != tabIdx)
                    {
                        _activeTab = tabIdx;
                        RebuildContent();
                    }
                };
                grid.Children.Add(seg);
            }

            track.Child = grid;
            return track;
        }

        private void BuildFormsTab(NekoConfig cfg, bool isLight, Brush inkPrimary, Brush inkSecondary, Brush inkMuted,
            Brush surfaceBg, Brush surfaceHover, Brush surfaceBorder, Brush trackBg, Brush pillActiveBg)
        {
            // Sub-toolbar: Scene mode toggle (left) + 4-tier S/M/L/XL size switcher (right)
            Grid bar = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border modeChip = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(9, 4, 9, 4),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = cfg.AutoSceneMode
                    ? new SolidColorBrush(Color.FromArgb(isLight ? (byte)26 : (byte)36, 244, 153, 224))
                    : surfaceBg,
                BorderThickness = new Thickness(1),
                BorderBrush = cfg.AutoSceneMode
                    ? new SolidColorBrush(Color.FromArgb(145, 244, 153, 224))
                    : surfaceBorder
            };
            modeChip.Child = new TextBlock
            {
                Text = cfg.AutoSceneMode ? "✦ 智能场景匹配" : "🔒 已锁定单形态",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = cfg.AutoSceneMode
                    ? new SolidColorBrush(isLight ? Color.FromRgb(190, 24, 93) : Color.FromRgb(249, 180, 232))
                    : inkSecondary
            };
            modeChip.MouseLeftButtonUp += delegate
            {
                _controller.ToggleAutoSceneMode();
                RebuildContent();
            };
            Grid.SetColumn(modeChip, 0);
            bar.Children.Add(modeChip);

            // Compact 4-tier S/M/L/XL segmented size selector
            Border sizeTrack = new Border
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(2),
                Background = trackBg,
                BorderBrush = surfaceBorder,
                BorderThickness = new Thickness(1)
            };
            StackPanel sizePills = new StackPanel { Orientation = Orientation.Horizontal };
            int[] sizes = new int[] { 112, 144, 176, 210 };
            string[] sizeLabels = new string[] { "S", "M", "L", "XL" };
            for (int i = 0; i < sizes.Length; i++)
            {
                int preset = sizes[i];
                bool active = Math.Abs(cfg.MascotSize - preset) <= 15;
                Border sb = new Border
                {
                    CornerRadius = new CornerRadius(6.5),
                    Padding = new Thickness(7.5, 2.5, 7.5, 2.5),
                    Cursor = Cursors.Hand,
                    Background = active ? pillActiveBg : Brushes.Transparent,
                    ToolTip = string.Format("桌宠尺寸：{0}px", preset)
                };
                sb.Child = new TextBlock
                {
                    Text = sizeLabels[i],
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 10.5,
                    FontWeight = active ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = active
                        ? new SolidColorBrush(isLight ? Color.FromRgb(15, 23, 42) : Color.FromRgb(244, 153, 224))
                        : inkMuted
                };
                sb.MouseLeftButtonUp += delegate
                {
                    _controller.SetMascotSizePreset(preset);
                    RebuildContent();
                };
                sizePills.Children.Add(sb);
            }
            sizeTrack.Child = sizePills;
            Grid.SetColumn(sizeTrack, 1);
            bar.Children.Add(sizeTrack);
            _rootStack.Children.Add(bar);

            List<ExpressionItem> exprs = _controller.GetExpressions();
            int cols = exprs.Count > 16 ? 5 : 4;
            UniformGrid gallery = new UniformGrid
            {
                Columns = cols,
                Margin = new Thickness(-3.0, 0, -3.0, 0)
            };

            for (int i = 0; i < exprs.Count; i++)
            {
                gallery.Children.Add(CreateExpressionTile(exprs[i], cols >= 5, isLight, surfaceBg, surfaceHover, surfaceBorder, inkPrimary, inkSecondary));
            }
            _rootStack.Children.Add(gallery);
        }

        private Border CreateExpressionTile(ExpressionItem item, bool compact, bool isLight, Brush surfaceBg, Brush surfaceHover,
            Brush surfaceBorder, Brush inkPrimary, Brush inkSecondary)
        {
            string exprId = item.Id;
            string role = (item.Role ?? "idle").ToLowerInvariant();
            bool isSelected = _controller.IsExpressionSelectedForRole(exprId, role);

            Color accent = role == "error"
                ? Color.FromRgb(192, 132, 252)
                : (role == "input"
                    ? Color.FromRgb(96, 165, 250)
                    : (role == "working"
                        ? Color.FromRgb(244, 153, 224)
                        : (role == "done" ? Color.FromRgb(52, 211, 153) : Color.FromRgb(165, 180, 252))));

            Border tile = new Border
            {
                Margin = new Thickness(compact ? 2.5 : 3.5),
                Padding = new Thickness(compact ? 3 : 4, compact ? 5 : 6, compact ? 3 : 4, compact ? 4.5 : 5),
                CornerRadius = new CornerRadius(compact ? 11 : 12),
                Cursor = Cursors.Hand,
                Background = isSelected
                    ? new SolidColorBrush(Color.FromArgb(isLight ? (byte)26 : (byte)34, accent.R, accent.G, accent.B))
                    : surfaceBg,
                BorderThickness = new Thickness(isSelected ? 1.3 : 1.0),
                BorderBrush = isSelected
                    ? new SolidColorBrush(Color.FromArgb(205, accent.R, accent.G, accent.B))
                    : surfaceBorder
            };

            StackPanel sp = new StackPanel();
            int thumbSz = compact ? 42 : 48;
            Image thumb = new Image
            {
                Width = thumbSz,
                Height = thumbSz,
                Source = _controller.GetExpressionSprite(exprId),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.HighQuality);
            sp.Children.Add(thumb);

            sp.Children.Add(new TextBlock
            {
                Text = item.Label ?? exprId,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = compact ? 9.5 : 10,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isSelected ? inkPrimary : inkSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 3, 0, 0)
            });

            tile.Child = sp;

            tile.MouseEnter += delegate
            {
                if (!isSelected)
                {
                    tile.Background = surfaceHover;
                    tile.BorderBrush = new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B));
                }
            };
            tile.MouseLeave += delegate
            {
                if (!isSelected)
                {
                    tile.Background = surfaceBg;
                    tile.BorderBrush = surfaceBorder;
                }
            };
            tile.MouseLeftButtonUp += delegate
            {
                _controller.SelectExpressionFromMenu(exprId, role);
                RebuildContent();
            };

            return tile;
        }

        private void BuildInteractionsTab(NekoConfig cfg, bool isLight, Brush inkPrimary, Brush inkSecondary, Brush inkMuted,
            Brush surfaceBg, Brush surfaceHover, Brush surfaceBorder, Brush hairline)
        {
            List<UIElement> rows = new List<UIElement>
            {
                CreateSettingRow("氛围粒子特效", "打盹 Zzz、AI 代码星屑、摸头爱心与怒气符号", cfg.EnableParticles, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleParticles();
                    RebuildContent();
                }),
                CreateSettingRow("自主漫步与气泡说话", "空闲沿边缘巡逻、喝茶彩蛋与拟人气泡台词，自动避让鼠标", cfg.EnableAutoRoam, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleAutoRoam();
                    RebuildContent();
                }),
                CreateSettingRow("敲键盘节拍联动", "打字时跟着节奏弹跳敲码 · 仅读节拍不记录按键", cfg.EnableKeyboardRhythm, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleKeyboardRhythm();
                    RebuildContent();
                }),
                CreateSettingRow("拖拽物理与回弹", "拎起钟摆微晃、松手惯性滑行与柔和贴边", cfg.EnablePhysics, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.TogglePhysics();
                    RebuildContent();
                })
            };

            _rootStack.Children.Add(CreateGroupedCard(rows, surfaceBg, surfaceBorder, hairline));
        }

        private void BuildSystemTab(NekoConfig cfg, bool isLight, Brush inkPrimary, Brush inkSecondary, Brush inkMuted,
            Brush surfaceBg, Brush surfaceHover, Brush surfaceBorder, Brush hairline)
        {
            List<UIElement> rows = new List<UIElement>
            {
                CreateSettingRow("底部任务栏图标角标", "在 Antigravity 图标右上角显示蓝/紫未读数字", cfg.ShowTaskbarBadge, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleShowTaskbarBadge();
                    RebuildContent();
                }),
                CreateSettingRow("输入 / 报错系统提示音", "关掉 Windows 全局通知也稳收原生提示音", cfg.SoundOnInput || cfg.SoundOnError, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleAlertSounds();
                    RebuildContent();
                }),
                CreateTypingSoundRow(cfg, inkPrimary, inkMuted, surfaceHover, isLight),
                CreateSettingRow("浅色云瓷主题", "关闭时使用黑曜石暗黑玻璃质感", isLight, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleTheme();
                    RebuildContent();
                }),
                CreateSettingRow("免打扰模式", "暂时静默所有弹窗与提示音", cfg.Paused, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.TogglePaused();
                    RebuildContent();
                }),
                CreateSettingRow("跟随反重力自动启停", "关闭反重力自动静默休眠，打开时自动唤醒", cfg.FollowTargetApp, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleFollowTargetApp();
                    RebuildContent();
                }),
                CreateSettingRow("全屏游戏 / 看片自动隐身", "独占全屏或隐藏任务栏时自动避让", cfg.AutoHideInFullscreen, inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleAutoHideInFullscreen();
                    RebuildContent();
                }),
                CreateSettingRow("开机自动启动", "登录 Windows 后自动后台待命", ConfigManager.IsAutostartEnabled(), inkPrimary, inkMuted, surfaceHover, isLight, delegate
                {
                    _controller.ToggleAutostart();
                    RebuildContent();
                })
            };

            _rootStack.Children.Add(CreateGroupedCard(rows, surfaceBg, surfaceBorder, hairline));
        }

        private Border CreateGroupedCard(List<UIElement> rows, Brush surfaceBg, Brush surfaceBorder, Brush hairline)
        {
            Border card = new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = surfaceBg,
                BorderBrush = surfaceBorder,
                BorderThickness = new Thickness(1),
                ClipToBounds = true
            };

            StackPanel sp = new StackPanel();
            for (int i = 0; i < rows.Count; i++)
            {
                sp.Children.Add(rows[i]);
                if (i < rows.Count - 1)
                {
                    sp.Children.Add(new Border
                    {
                        Height = 1,
                        Background = hairline,
                        Margin = new Thickness(12, 0, 12, 0)
                    });
                }
            }
            card.Child = sp;
            return card;
        }

        private Border CreateSettingRow(string title, string subtitle, bool isOn, Brush inkPrimary, Brush inkMuted,
            Brush hoverBg, bool isLight, Action onToggle)
        {
            Border row = new Border
            {
                Padding = new Thickness(12, 9, 12, 9),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            textCol.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.8,
                FontWeight = FontWeights.Medium,
                Foreground = inkPrimary
            });
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                textCol.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                    FontSize = 10,
                    Foreground = inkMuted,
                    Margin = new Thickness(0, 1.5, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            Grid.SetColumn(textCol, 0);
            g.Children.Add(textCol);

            Border track = new Border
            {
                Width = 36,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(2.5),
                VerticalAlignment = VerticalAlignment.Center,
                Background = isOn
                    ? (Brush)new LinearGradientBrush(Color.FromRgb(129, 140, 248), Color.FromRgb(244, 153, 224), new Point(0, 0), new Point(1, 0))
                    : new SolidColorBrush(isLight ? Color.FromRgb(203, 213, 225) : Color.FromArgb(255, 45, 52, 72))
            };
            Border knob = new Border
            {
                Width = 15,
                Height = 15,
                CornerRadius = new CornerRadius(7.5),
                Background = Brushes.White,
                HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            track.Child = knob;
            Grid.SetColumn(track, 1);
            g.Children.Add(track);

            row.Child = g;
            row.MouseEnter += delegate { row.Background = hoverBg; };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate { onToggle(); };
            return row;
        }

        private Border CreateTypingSoundRow(NekoConfig cfg, Brush inkPrimary, Brush inkMuted, Brush hoverBg, bool isLight)
        {
            bool isOn = cfg.EnableTypingSound;
            int vol = Math.Max(0, Math.Min(100, cfg.TypingSoundVolume));

            Border row = new Border
            {
                Padding = new Thickness(12, 9, 12, 9),
                Background = Brushes.Transparent
            };

            StackPanel container = new StackPanel();

            // Header row (clickable to toggle on/off)
            Grid header = new Grid { Cursor = Cursors.Hand, Background = Brushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            textCol.Children.Add(new TextBlock
            {
                Text = "打字伴奏音效",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.8,
                FontWeight = FontWeights.Medium,
                Foreground = inkPrimary
            });
            textCol.Children.Add(new TextBlock
            {
                Text = "敲键盘时播放柔和哒哒伴奏 · 默认低音量可随时关闭",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10,
                Foreground = inkMuted,
                Margin = new Thickness(0, 1.5, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(textCol, 0);
            header.Children.Add(textCol);

            Border toggleTrack = new Border
            {
                Width = 36,
                Height = 20,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(2.5),
                VerticalAlignment = VerticalAlignment.Center,
                Background = isOn
                    ? (Brush)new LinearGradientBrush(Color.FromRgb(129, 140, 248), Color.FromRgb(244, 153, 224), new Point(0, 0), new Point(1, 0))
                    : new SolidColorBrush(isLight ? Color.FromRgb(203, 213, 225) : Color.FromArgb(255, 45, 52, 72))
            };
            toggleTrack.Child = new Border
            {
                Width = 15,
                Height = 15,
                CornerRadius = new CornerRadius(7.5),
                Background = Brushes.White,
                HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            Grid.SetColumn(toggleTrack, 1);
            header.Children.Add(toggleTrack);

            header.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _controller.ToggleTypingSound();
                RebuildContent();
            };
            container.Children.Add(header);

            // Custom sleek volume slider row
            Grid volRow = new Grid
            {
                Margin = new Thickness(0, 8, 0, 1),
                Opacity = isOn ? 1.0 : 0.45
            };
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            volRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });

            TextBlock volLabel = new TextBlock
            {
                Text = "音量",
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 10,
                Foreground = inkMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(volLabel, 0);
            volRow.Children.Add(volLabel);

            Grid sliderHost = new Grid
            {
                Height = 16,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };

            Border railBg = new Border
            {
                Height = 4.5,
                CornerRadius = new CornerRadius(2.25),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(isLight ? Color.FromArgb(32, 15, 23, 42) : Color.FromArgb(36, 255, 255, 255))
            };
            sliderHost.Children.Add(railBg);

            Border railFill = new Border
            {
                Height = 4.5,
                CornerRadius = new CornerRadius(2.25),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = new LinearGradientBrush(Color.FromRgb(129, 140, 248), Color.FromRgb(244, 153, 224), new Point(0, 0), new Point(1, 0))
            };
            sliderHost.Children.Add(railFill);

            Border thumb = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromArgb(165, 167, 139, 250)),
                BorderThickness = new Thickness(1.2)
            };
            sliderHost.Children.Add(thumb);

            TextBlock pctLabel = new TextBlock
            {
                Text = string.Format("{0}%", vol),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = isOn ? inkPrimary : inkMuted,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pctLabel, 2);
            volRow.Children.Add(pctLabel);

            int currentVol = vol;
            bool draggingSlider = false;

            Action<int> updateSliderVisuals = delegate(int v)
            {
                double w = sliderHost.ActualWidth;
                if (w <= 12) w = 230;
                double ratio = Math.Max(0.0, Math.Min(1.0, v / 100.0));
                railFill.Width = Math.Max(4.5, ratio * w);
                double thumbLeft = ratio * Math.Max(0.0, w - 12.0);
                thumb.Margin = new Thickness(thumbLeft, 0, 0, 0);
                pctLabel.Text = string.Format("{0}%", v);
            };

            sliderHost.SizeChanged += delegate { updateSliderVisuals(currentVol); };
            sliderHost.Loaded += delegate { updateSliderVisuals(currentVol); };

            Func<MouseEventArgs, int> computeVolFromMouse = delegate(MouseEventArgs e)
            {
                double w = sliderHost.ActualWidth;
                if (w <= 1) return currentVol;
                double x = e.GetPosition(sliderHost).X;
                double ratio = Math.Max(0.0, Math.Min(1.0, x / w));
                return (int)Math.Round(ratio * 100.0);
            };

            sliderHost.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                draggingSlider = true;
                sliderHost.CaptureMouse();
                currentVol = computeVolFromMouse(e);
                updateSliderVisuals(currentVol);
                _controller.SetTypingSoundVolume(currentVol, false);
            };

            sliderHost.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!draggingSlider) return;
                e.Handled = true;
                int nv = computeVolFromMouse(e);
                if (nv != currentVol)
                {
                    currentVol = nv;
                    updateSliderVisuals(currentVol);
                    _controller.SetTypingSoundVolume(currentVol, false);
                }
            };

            sliderHost.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!draggingSlider) return;
                e.Handled = true;
                draggingSlider = false;
                try { sliderHost.ReleaseMouseCapture(); } catch { }
                currentVol = computeVolFromMouse(e);
                bool wasOff = !isOn;
                updateSliderVisuals(currentVol);
                _controller.SetTypingSoundVolume(currentVol, true);
                if (wasOff && currentVol > 0)
                {
                    RebuildContent();
                }
            };

            Grid.SetColumn(sliderHost, 1);
            volRow.Children.Add(sliderHost);
            container.Children.Add(volRow);

            row.Child = container;
            row.MouseEnter += delegate { row.Background = hoverBg; };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            return row;
        }

        private Border CreateActionPill(string text, Brush bg, Brush hoverBg, Brush fg, Brush border, Action onClick, Thickness margin)
        {
            Border b = new Border
            {
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = margin,
                Cursor = Cursors.Hand
            };
            b.Child = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg
            };
            b.MouseEnter += delegate { b.Background = hoverBg; };
            b.MouseLeave += delegate { b.Background = bg; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private Border CreateFooterPill(string label, Brush bg, Brush hoverBg, Brush border, Brush fg, Action onClick)
        {
            Border b = new Border
            {
                Margin = new Thickness(3, 0, 3, 0),
                Padding = new Thickness(6, 6, 6, 6),
                CornerRadius = new CornerRadius(9),
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            b.Child = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontSize = 11,
                Foreground = fg,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            b.MouseEnter += delegate { b.Background = hoverBg; };
            b.MouseLeave += delegate { b.Background = bg; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        public void CloseSafely()
        {
            try
            {
                if (IsVisible) Hide();
            }
            catch { }
        }
    }
}
