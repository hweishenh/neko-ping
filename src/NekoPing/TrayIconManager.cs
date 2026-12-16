using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace NekoPing
{
    public class TrayIconManager : IDisposable
    {
        private readonly NotifyIcon _notifyIcon;
        private readonly AppController _controller;
        private Bitmap _baseAvatar;
        private Icon _currentIcon;

        public TrayIconManager(AppController controller)
        {
            _controller = controller;
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Visible = true;
            _notifyIcon.Text = "NekoPing · Antigravity";
            _notifyIcon.MouseClick += OnTrayMouseClick;
        }

        public void SetVisible(bool visible)
        {
            try
            {
                _notifyIcon.Visible = visible;
            }
            catch
            {
            }
        }

        public void SetBaseAvatar(string imagePath)
        {
            if (_baseAvatar != null)
            {
                _baseAvatar.Dispose();
                _baseAvatar = null;
            }

            if (!string.IsNullOrEmpty(imagePath) && File.Exists(imagePath))
            {
                try
                {
                    using (Image src = Image.FromFile(imagePath))
                    {
                        _baseAvatar = new Bitmap(src);
                    }
                }
                catch
                {
                    _baseAvatar = null;
                }
            }
            UpdateBadge(0, false);
        }

        public void UpdateBadge(int unreadCount, bool hasError)
        {
            try
            {
                Icon nextIcon = RenderTrayIcon(unreadCount, hasError);
                Icon prevIcon = _currentIcon;
                _currentIcon = nextIcon;
                _notifyIcon.Icon = _currentIcon;

                if (unreadCount > 0)
                {
                    string stateLabel = hasError ? "有报错待处理" : "待处理消息";
                    _notifyIcon.Text = string.Format("NekoPing · {0} ({1})", stateLabel, unreadCount);
                }
                else
                {
                    _notifyIcon.Text = _controller.Config.Paused
                        ? "NekoPing · 已暂停提醒（单击唤醒猫娘）"
                        : "NekoPing · 单击唤醒猫娘 / 右键设置";
                }

                if (prevIcon != null)
                {
                    IntPtr h = prevIcon.Handle;
                    prevIcon.Dispose();
                    Win32Interop.DestroyIcon(h);
                }
            }
            catch
            {
            }
        }

        private Icon RenderTrayIcon(int unreadCount, bool hasError)
        {
            const int size = 32;
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                if (_baseAvatar != null)
                {
                    g.DrawImage(_baseAvatar, new Rectangle(0, 1, size - 2, size - 2));
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(Color.FromArgb(99, 102, 241)))
                    {
                        g.FillEllipse(br, 2, 2, size - 4, size - 4);
                    }
                }

                if (unreadCount > 0)
                {
                    string label = unreadCount > 99 ? "99" : unreadCount.ToString();
                    Color badgeColor = ParseColor(
                        hasError ? _controller.Config.BadgeErrorColor : _controller.Config.BadgeNormalColor,
                        hasError ? Color.FromArgb(147, 51, 234) : Color.FromArgb(37, 99, 235));
                    Color textColor = ParseColor(_controller.Config.BadgeTextColor, Color.White);

                    int badgeW = label.Length >= 2 ? 20 : 17;
                    int badgeH = 17;
                    int bx = size - badgeW;
                    int by = 0;

                    using (GraphicsPath pill = CreateRoundedRect(new Rectangle(bx, by, badgeW, badgeH), badgeH / 2))
                    using (SolidBrush fill = new SolidBrush(badgeColor))
                    using (Pen ring = new Pen(Color.FromArgb(235, 15, 23, 42), 1.4f))
                    {
                        g.FillPath(fill, pill);
                        g.DrawPath(ring, pill);
                    }

                    float fontSize = label.Length >= 2 ? 8.2f : 9.4f;
                    using (Font font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush txtBrush = new SolidBrush(textColor))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(label, font, txtBrush, new RectangleF(bx, by + 0.4f, badgeW, badgeH), sf);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                return Icon.FromHandle(hIcon);
            }
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _controller.SummonMascotFromTray();
            }
            else if (e.Button == MouseButtons.Right)
            {
                _controller.OpenMenuNearTray();
            }
        }

        private static Color ParseColor(string hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                {
                    return ColorTranslator.FromHtml(hex.Trim());
                }
            }
            catch
            {
            }
            return fallback;
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Dispose()
        {
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
            }
            catch
            {
            }

            if (_currentIcon != null)
            {
                try
                {
                    IntPtr h = _currentIcon.Handle;
                    _currentIcon.Dispose();
                    Win32Interop.DestroyIcon(h);
                }
                catch
                {
                }
                _currentIcon = null;
            }

            if (_baseAvatar != null)
            {
                _baseAvatar.Dispose();
                _baseAvatar = null;
            }
        }
    }
}
