using System;
using System.Windows;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// VPet / Shimeji-inspired desktop physics and gentle autonomous taskbar roaming controller.
    /// Handles release inertia + soft screen-edge bounce/snap, drag-dangle pendulum smoothing,
    /// and non-intrusive idle roaming that actively avoids the user's cursor.
    /// </summary>
    public class PhysicsController : IDisposable
    {
        private readonly AppController _controller;
        private readonly MascotWindow _mascot;
        private readonly DispatcherTimer _physicsTimer;
        private readonly DispatcherTimer _behaviorTimer;
        private readonly Random _rng = new Random();

        // Release inertia state (DIP/sec)
        private bool _isCoasting = false;
        private bool _wasFastThrow = false;
        private double _velX = 0;
        private double _velY = 0;

        // Autonomous roaming state
        private bool _isRoaming = false;
        private double _roamTargetX = 0;
        private double _roamTargetY = 0;
        private double _roamSpeedDipPerSec = 52.0;
        private DateTime _lastUserInteractionUtc = DateTime.UtcNow;
        private DateTime _roamCooldownUntilUtc = DateTime.UtcNow.AddSeconds(20);
        private DateTime _idleEggUntilUtc = DateTime.MinValue;
        private string _activeIdleEggExpr = "";

        public bool IsRoaming { get { return _isRoaming; } }
        public bool IsIdleEggActive { get { return !string.IsNullOrEmpty(_activeIdleEggExpr) && DateTime.UtcNow < _idleEggUntilUtc; } }
        public string ActiveIdleEggExpr { get { return _activeIdleEggExpr; } }

        public PhysicsController(AppController controller, MascotWindow mascot)
        {
            _controller = controller;
            _mascot = mascot;

            _physicsTimer = new DispatcherTimer(DispatcherPriority.Render);
            _physicsTimer.Interval = TimeSpan.FromMilliseconds(22); // ~45Hz silky motion, ONLY runs while moving!
            _physicsTimer.Tick += OnPhysicsTick;

            _behaviorTimer = new DispatcherTimer();
            _behaviorTimer.Interval = TimeSpan.FromSeconds(2);
            _behaviorTimer.Tick += OnBehaviorTick;
            _behaviorTimer.Start();
        }

        public void NotifyUserInteraction()
        {
            _lastUserInteractionUtc = DateTime.UtcNow;
            StopRoaming(true);
            ClearIdleEgg();
        }

        public void StartReleaseCoast(double velX, double velY)
        {
            StopRoaming(false);
            ClearIdleEgg();

            double speed = Math.Sqrt(velX * velX + velY * velY);
            if (speed < 55.0)
            {
                _mascot.SnapToScreenEdgesSmoothly();
                _controller.PersistMascotPosition();
                return;
            }

            // Clamp maximum throw velocity so she glides gracefully instead of teleporting
            double maxSpeed = 880.0;
            if (speed > maxSpeed)
            {
                double k = maxSpeed / speed;
                velX *= k;
                velY *= k;
            }

            _velX = velX;
            _velY = velY;
            _wasFastThrow = (speed >= 260.0);
            _isCoasting = true;
            if (!_physicsTimer.IsEnabled)
            {
                _physicsTimer.Start();
            }
        }

        public void StopAllMotion()
        {
            _isCoasting = false;
            _velX = 0;
            _velY = 0;
            StopRoaming(false);
            ClearIdleEgg();
            _physicsTimer.Stop();
            _mascot.SetFacingFlip(false);
            _mascot.ResetTiltSmoothly();
        }

        public void StopRoaming(bool restoreVisual)
        {
            if (!_isRoaming) return;
            _isRoaming = false;
            _mascot.SetFacingFlip(false);
            if (!_isCoasting)
            {
                _physicsTimer.Stop();
            }
            if (restoreVisual)
            {
                _controller.OnRoamEnded();
            }
        }

        private void ClearIdleEgg()
        {
            _activeIdleEggExpr = "";
            _idleEggUntilUtc = DateTime.MinValue;
        }

        private void OnPhysicsTick(object sender, EventArgs e)
        {
            const double dt = 0.022;

            if (_mascot.IsDragging || !_mascot.IsVisible)
            {
                _isCoasting = false;
                if (_isRoaming) StopRoaming(false);
                _physicsTimer.Stop();
                return;
            }

            Rect wa = SystemParameters.WorkArea;
            double minL = wa.Left + 6;
            double maxL = Math.Max(minL, wa.Right - _mascot.Width - 6);
            double minT = wa.Top + 6;
            double maxT = Math.Max(minT, wa.Bottom - _mascot.Height - 4);

            if (_isCoasting)
            {
                double nextL = _mascot.Left + _velX * dt;
                double nextT = _mascot.Top + _velY * dt;

                // Soft elastic bounce on work-area boundaries
                if (nextL < minL)
                {
                    nextL = minL;
                    _velX = -_velX * 0.42;
                }
                else if (nextL > maxL)
                {
                    nextL = maxL;
                    _velX = -_velX * 0.42;
                }

                if (nextT < minT)
                {
                    nextT = minT;
                    _velY = -_velY * 0.42;
                }
                else if (nextT > maxT)
                {
                    nextT = maxT;
                    _velY = -_velY * 0.42;
                }

                _mascot.Left = nextL;
                _mascot.Top = nextT;
                _controller.RepositionBubbleIfVisible();
                _controller.SyncSpeechBalloonPosition();

                // Apply gentle friction decay
                _velX *= 0.87;
                _velY *= 0.87;

                // Tilt softly in velocity direction while gliding
                double tilt = Math.Max(-10.0, Math.Min(10.0, _velX * 0.015));
                _mascot.SetTiltAngle(tilt);

                if (Math.Sqrt(_velX * _velX + _velY * _velY) < 22.0)
                {
                    bool landedFast = _wasFastThrow;
                    _wasFastThrow = false;
                    _isCoasting = false;
                    _velX = 0;
                    _velY = 0;
                    _physicsTimer.Stop();
                    _mascot.ResetTiltSmoothly();
                    _mascot.SnapToScreenEdgesSmoothly();
                    _controller.SyncSpeechBalloonPosition();
                    _controller.PersistMascotPosition();
                    if (landedFast)
                    {
                        _controller.OnThrowLanded();
                    }
                }
                return;
            }

            if (_isRoaming)
            {
                // Pause roaming immediately if the cursor approaches the mascot
                if (Win32Interop.IsCursorOverWindow(_mascot, 22) || !_controller.CanAutonomouslyRoam())
                {
                    StopRoaming(true);
                    _roamCooldownUntilUtc = DateTime.UtcNow.AddSeconds(16);
                    return;
                }

                double dx = _roamTargetX - _mascot.Left;
                double dy = _roamTargetY - _mascot.Top;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                // Smooth gentle deceleration on the final 40px so stopping feels organic like VPet/Shimeji
                double easeFactor = dist < 42.0 ? Math.Max(0.32, dist / 42.0) : 1.0;
                double step = _roamSpeedDipPerSec * easeFactor * dt;

                if (dist <= step + 1.8)
                {
                    _mascot.Left = Math.Max(minL, Math.Min(maxL, _roamTargetX));
                    _mascot.Top = Math.Max(minT, Math.Min(maxT, _roamTargetY));
                    _isRoaming = false;
                    _mascot.SetFacingFlip(false);
                    _physicsTimer.Stop();
                    _controller.SyncSpeechBalloonPosition();
                    _controller.PersistMascotPosition();

                    // After arriving, occasionally enjoy a cozy idle easter egg (tea / hat / brush / sleep)
                    _roamCooldownUntilUtc = DateTime.UtcNow.AddSeconds(26 + _rng.Next(26));
                    TriggerRandomIdleEgg();
                }
                else
                {
                    double nx = dx / dist;
                    double ny = dy / dist;
                    _mascot.Left = Math.Max(minL, Math.Min(maxL, _mascot.Left + nx * step));
                    _mascot.Top = Math.Max(minT, Math.Min(maxT, _mascot.Top + ny * step));
                    // Walk sprite faces RIGHT natively; flip horizontally when walking LEFT
                    _mascot.SetFacingFlip(nx < -0.15);
                    _controller.SyncSpeechBalloonPosition();
                }
                return;
            }

            _physicsTimer.Stop();
        }

        private void OnBehaviorTick(object sender, EventArgs e)
        {
            if (!_controller.CanAutonomouslyRoam())
            {
                if (_isRoaming) StopRoaming(true);
                return;
            }

            DateTime now = DateTime.UtcNow;

            // Expire idle easter egg gracefully into a fresh idle routine instead of snapping back to static sleep
            if (!string.IsNullOrEmpty(_activeIdleEggExpr) && now >= _idleEggUntilUtc)
            {
                ClearIdleEgg();
                _roamCooldownUntilUtc = now.AddSeconds(12 + _rng.Next(12));
                _controller.OnIdleRoutineExpired();
                return;
            }

            if (_isRoaming || _isCoasting) return;
            if (now < _roamCooldownUntilUtc) return;

            bool isLateNight = (DateTime.Now.Hour >= 23 || DateTime.Now.Hour < 5);
            double minIdleSec = isLateNight ? 18.0 : 14.0;
            if ((now - _lastUserInteractionUtc).TotalSeconds < minIdleSec) return;

            // Daytime: 48% stroll + 52% cozy idle pose shift; Late night: 26% quiet stroll + 74% varied cozy poses
            double strollChance = isLateNight ? 0.26 : 0.48;
            if (_rng.NextDouble() < strollChance)
            {
                StartTaskbarStroll();
            }
            else
            {
                _roamCooldownUntilUtc = now.AddSeconds((isLateNight ? 20 : 15) + _rng.Next(14));
                TriggerRandomIdleEgg();
            }
        }

        private void StartTaskbarStroll()
        {
            Rect wa = SystemParameters.WorkArea;
            double minL = wa.Left + 24;
            double maxL = Math.Max(minL + 40, wa.Right - _mascot.Width - 24);
            double bottomY = wa.Bottom - _mascot.Height - 6;

            // Keep roam range near the bottom strip (above taskbar), avoiding cursor X
            System.Drawing.Point curPx = System.Windows.Forms.Cursor.Position;
            double dpi = Win32Interop.GetDpiScale(_mascot);
            if (dpi <= 0) dpi = 1.0;
            double curX = curPx.X / dpi;

            double bestTarget = _mascot.Left;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                double offset = (_rng.NextDouble() * 380.0 - 190.0);
                if (Math.Abs(offset) < 90.0) offset = offset >= 0 ? 120.0 : -120.0;
                double candidate = Math.Max(minL, Math.Min(maxL, _mascot.Left + offset));
                if (Math.Abs(candidate - _mascot.Left) >= 75.0 && Math.Abs(candidate + _mascot.Width * 0.5 - curX) >= 130.0)
                {
                    bestTarget = candidate;
                    break;
                }
            }

            if (Math.Abs(bestTarget - _mascot.Left) < 60.0)
            {
                _roamCooldownUntilUtc = DateTime.UtcNow.AddSeconds(18);
                return;
            }

            ClearIdleEgg();
            _roamTargetX = bestTarget;
            // Gently walk along her current vertical band if already near bottom, else settle toward taskbar
            _roamTargetY = Math.Abs(_mascot.Top - bottomY) < 90.0 ? bottomY : _mascot.Top;
            _roamSpeedDipPerSec = 46.0 + _rng.Next(14);
            _isRoaming = true;

            _controller.OnRoamStarted();
            if (!_physicsTimer.IsEnabled)
            {
                _physicsTimer.Start();
            }
        }

        private void TriggerRandomIdleEgg()
        {
            // All 5 cozy idle postures remain available day & night (with shuffle-bag anti-repeat in AppController)
            bool isLateNight = (DateTime.Now.Hour >= 23 || DateTime.Now.Hour < 5);
            string[] candidates = isLateNight
                ? new string[] { "yawn", "sleep", "tea", "brush", "hat" }
                : new string[] { "tea", "hat", "brush", "yawn", "sleep" };
            string pick = _controller.PickFreshExpressionFrom(candidates);
            if (string.IsNullOrWhiteSpace(pick)) return;

            _activeIdleEggExpr = pick;
            _idleEggUntilUtc = DateTime.UtcNow.AddSeconds(15 + _rng.Next(13));
            _controller.OnIdleEggTriggered(pick);
        }

        public void Dispose()
        {
            _physicsTimer.Stop();
            _behaviorTimer.Stop();
        }
    }
}
