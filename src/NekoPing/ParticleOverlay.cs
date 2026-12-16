using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// Lightweight zero-HWND WPF vector particle overlay embedded inside MascotWindow.
    /// Automatically stops its render timer when no particles are alive (0% idle CPU).
    /// </summary>
    public class ParticleOverlay : IDisposable
    {
        private class Particle
        {
            public TextBlock Element;
            public double X;
            public double Y;
            public double Vx;
            public double Vy;
            public double SwayAmp;
            public double SwayFreq;
            public double Phase;
            public double Age;
            public double Lifetime;
            public double StartScale;
            public double EndScale;
        }

        private readonly Canvas _canvas;
        private readonly DispatcherTimer _timer;
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly Random _rng = new Random();
        private bool _enabled = true;
        private const int MaxParticles = 14;

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                _enabled = value;
                if (!_enabled) Clear();
            }
        }

        public ParticleOverlay(Canvas canvas)
        {
            _canvas = canvas;
            _canvas.IsHitTestVisible = false;
            _canvas.ClipToBounds = false;

            _timer = new DispatcherTimer(DispatcherPriority.Render);
            _timer.Interval = TimeSpan.FromMilliseconds(40); // ~25fps ultra-lightweight
            _timer.Tick += OnTick;
        }

        public void Clear()
        {
            _timer.Stop();
            _particles.Clear();
            _canvas.Children.Clear();
        }

        public void EmitSleepZzz(double w, double h)
        {
            if (!_enabled) return;
            string[] glyphs = new string[] { "Z", "z", "✦" };
            string g = glyphs[_rng.Next(glyphs.Length)];
            Color col = g == "✦" ? Color.FromRgb(244, 153, 224) : Color.FromRgb(196, 181, 253);
            Spawn(g, col, w * 0.68 + Rand(-6, 6), h * 0.24, Rand(4, 10), Rand(-24, -15), 11 + _rng.Next(4), 1.9, 5.5, 2.4);
        }

        public void EmitCodeSpark(double w, double h)
        {
            if (!_enabled) return;
            string[] glyphs = new string[] { "✦", "★", "{}", "<>", "·" };
            string g = glyphs[_rng.Next(glyphs.Length)];
            Color[] cols = new Color[]
            {
                Color.FromRgb(125, 211, 252),
                Color.FromRgb(192, 132, 252),
                Color.FromRgb(244, 153, 224)
            };
            Spawn(g, cols[_rng.Next(cols.Length)], w * 0.5 + Rand(-28, 28), h * 0.48 + Rand(-10, 10),
                Rand(-10, 10), Rand(-32, -18), g.Length > 1 ? 10 : 12, 1.25, 4.0, 3.2);
        }

        public void EmitCelebration(double w, double h)
        {
            if (!_enabled) return;
            string[] glyphs = new string[] { "✦", "★", "✧", "♪" };
            Color[] cols = new Color[]
            {
                Color.FromRgb(253, 224, 71),
                Color.FromRgb(244, 153, 224),
                Color.FromRgb(96, 165, 250),
                Color.FromRgb(192, 132, 252)
            };
            for (int i = 0; i < 5; i++)
            {
                double ang = (-Math.PI * 0.85) + (i / 4.0) * (Math.PI * 0.70) + Rand(-0.15, 0.15);
                double spd = Rand(32, 54);
                Spawn(glyphs[_rng.Next(glyphs.Length)], cols[i % cols.Length],
                    w * 0.5 + Rand(-14, 14), h * 0.34,
                    Math.Cos(ang) * spd, Math.Sin(ang) * spd,
                    12 + _rng.Next(4), 1.05, 2.0, 3.0);
            }
        }

        public void EmitLoveHeart(double w, double h)
        {
            if (!_enabled) return;
            Color[] cols = new Color[]
            {
                Color.FromRgb(244, 153, 224),
                Color.FromRgb(251, 113, 133),
                Color.FromRgb(216, 180, 254)
            };
            for (int i = 0; i < 2; i++)
            {
                Spawn("♥", cols[_rng.Next(cols.Length)],
                    w * 0.5 + Rand(-18, 18), h * 0.28 + Rand(-6, 6),
                    Rand(-10, 10), Rand(-34, -22),
                    12 + _rng.Next(4), 1.15, 5.0, 3.5);
            }
        }

        public void EmitAngryMark(double w, double h)
        {
            if (!_enabled) return;
            string[] glyphs = new string[] { "💢", "!", "⚡" };
            Color[] cols = new Color[]
            {
                Color.FromRgb(192, 132, 252),
                Color.FromRgb(244, 114, 182),
                Color.FromRgb(248, 113, 113)
            };
            for (int i = 0; i < 3; i++)
            {
                Spawn(glyphs[i % glyphs.Length], cols[i % cols.Length],
                    w * 0.5 + Rand(-24, 24), h * 0.24 + Rand(-8, 8),
                    Rand(-18, 18), Rand(-30, -16),
                    13, 0.95, 2.0, 6.0);
            }
        }

        public void EmitTypingBeat(double w, double h)
        {
            if (!_enabled) return;
            string[] glyphs = new string[] { "♪", "✦", "·" };
            Color[] cols = new Color[]
            {
                Color.FromRgb(125, 211, 252),
                Color.FromRgb(244, 153, 224),
                Color.FromRgb(165, 180, 252)
            };
            Spawn(glyphs[_rng.Next(glyphs.Length)], cols[_rng.Next(cols.Length)],
                w * 0.5 + Rand(-22, 22), h * 0.52,
                Rand(-16, 16), Rand(-34, -20),
                11, 0.78, 3.0, 4.0);
        }

        public void EmitTeaSteam(double w, double h)
        {
            if (!_enabled) return;
            Spawn("~", Color.FromRgb(226, 232, 240),
                w * 0.5 + Rand(-8, 8), h * 0.50,
                Rand(-3, 3), Rand(-18, -12),
                12, 1.5, 4.5, 2.8);
        }

        private void Spawn(string glyph, Color color, double x, double y, double vx, double vy,
            double fontSize, double lifetime, double swayAmp, double swayFreq)
        {
            if (_particles.Count >= MaxParticles)
            {
                Particle oldest = _particles[0];
                _canvas.Children.Remove(oldest.Element);
                _particles.RemoveAt(0);
            }

            TextBlock tb = new TextBlock();
            tb.Text = glyph;
            tb.FontFamily = new FontFamily("Segoe UI Symbol, Segoe UI");
            tb.FontWeight = FontWeights.Bold;
            tb.FontSize = fontSize;
            tb.Foreground = new SolidColorBrush(color);
            tb.IsHitTestVisible = false;
            tb.RenderTransformOrigin = new Point(0.5, 0.5);
            tb.RenderTransform = new ScaleTransform(0.7, 0.7);

            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            _canvas.Children.Add(tb);

            Particle p = new Particle
            {
                Element = tb,
                X = x,
                Y = y,
                Vx = vx,
                Vy = vy,
                SwayAmp = swayAmp,
                SwayFreq = swayFreq,
                Phase = Rand(0, Math.PI * 2),
                Age = 0,
                Lifetime = Math.Max(0.4, lifetime),
                StartScale = 0.72,
                EndScale = 1.12
            };
            _particles.Add(p);

            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            const double dt = 0.04;
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    _canvas.Children.Remove(p.Element);
                    _particles.RemoveAt(i);
                    continue;
                }

                double t = p.Age / p.Lifetime;
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                p.Vx *= 0.96;

                double drawX = p.X + Math.Sin(p.Age * p.SwayFreq + p.Phase) * p.SwayAmp;
                Canvas.SetLeft(p.Element, drawX);
                Canvas.SetTop(p.Element, p.Y);

                // Smooth fade-in then fade-out
                double opacity = t < 0.18 ? (t / 0.18) : (1.0 - ((t - 0.18) / 0.82));
                p.Element.Opacity = Math.Max(0.0, Math.Min(0.95, opacity));

                ScaleTransform st = p.Element.RenderTransform as ScaleTransform;
                if (st != null)
                {
                    double sc = p.StartScale + (p.EndScale - p.StartScale) * t;
                    st.ScaleX = sc;
                    st.ScaleY = sc;
                }
            }

            if (_particles.Count == 0)
            {
                _timer.Stop();
            }
        }

        private double Rand(double min, double max)
        {
            return min + _rng.NextDouble() * (max - min);
        }

        public void Dispose()
        {
            Clear();
        }
    }
}
