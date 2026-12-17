using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace NekoPing
{
    /// <summary>
    /// Central NekoPing v2 controller managing animated sprite sheets, VPet/Shimeji physics,
    /// autonomous taskbar roaming, BongoCat privacy-first keyboard rhythm, particle effects,
    /// unread/error counters, multi-window live quota hover card, and all UI surfaces.
    /// </summary>
    public class AppController : IDisposable
    {
        private readonly Application _app;
        private readonly IpcBridge _ipc;
        private readonly TrayIconManager _tray;
        private readonly MascotWindow _mascot;
        private readonly BubbleWindow _bubble;
        private readonly MenuPopupWindow _menuPopup;
        private readonly HoverStatusWindow _hoverCard;
        private readonly SpeechBalloonWindow _speechBalloon;
        private readonly DialogueBrain _dialogue;
        private readonly AntigravityClient _agClient;
        private readonly TaskbarBadgeOverlay _taskbarOverlay;
        private readonly PhysicsController _physics;
        private readonly KeyboardRhythmHook _keyHook;
        private readonly DispatcherTimer _focusWatchTimer;
        private readonly DispatcherTimer _lifecycleWatchTimer;
        private readonly DispatcherTimer _fullscreenWatchTimer;
        private readonly DispatcherTimer _hoverPollTimer;
        private readonly DispatcherTimer _hoverShowTimer;
        private readonly DispatcherTimer _hoverHideTimer;
        private readonly DispatcherTimer _ambientParticleTimer;
        private readonly DispatcherTimer _circadianTimer;
        private readonly DispatcherTimer _typingReleaseTimer;
        private readonly DispatcherTimer _aiWorkingTimeoutTimer;
        private readonly DispatcherTimer _saluteIntroTimer;
        private readonly DispatcherTimer _quotaSyncTimer;
        private readonly DispatcherTimer _networkRetryTimer;
        private int _bootQuotaRetryStep = 0;
        private List<ConversationEntry> _lastHoverConversations = new List<ConversationEntry>();
        private readonly Dictionary<string, BitmapSource> _sprites;
        private readonly Dictionary<string, ExpressionItem> _exprMap;
        private readonly Dictionary<string, SpriteAnimationClip> _clips;
        private readonly LinkedList<string> _clipLru;
        private readonly List<ExpressionItem> _expressions;
        private readonly Queue<string> _recentExpressions = new Queue<string>();
        private readonly Random _rng = new Random();
        private string _activeSkinDir = "";
        private const int MaxCachedClips = 4;

        private string _activeStateKind = "idle";
        private string _currentMascotExprId = "sleep";
        private bool _isStandbySleeping = false;
        private bool _hiddenForFullscreen = false;
        private bool _isAiWorking = false;
        private bool _isSaluteIntro = false;
        private bool _isUserTypingBoost = false;
        private bool _isDragOverride = false;
        private int _targetAbsentTicks = 0;
        private int _hoverRequestSeq = 0;
        private int _cursorOnMascotTicks = 0;
        private bool _hoverRequestedThisVisit = false;
        private Win32Interop.POINT _lastHoverCursorPt;
        private bool _hasLastHoverCursorPt = false;
        private DateTime _hoverSuppressUntilUtc = DateTime.MinValue;
        private bool _protectSpeechFromHover = false;
        private string _activeComedyExprOverride = "";
        private string _activeIdleVarietyExpr = "";
        private int _typingBeatCounter = 0;

        // Desktop-pet interactive click state machine (Levels 0..4)
        // L0: sleep / tea / walk / hat / brush / yawn (idle)
        // L1: ok (证件照)
        // L2: tongue / kawaii (random)
        // L3: question / panic (random)
        // L4: angry (炸毛 -> next left-click immediately calms back to L0)
        private int _petLevel = 0;
        private int _comboClickCount = 0;
        private DateTime _lastPokeUtc = DateTime.MinValue;
        private const int ComboWindowMs = 550;

        public NekoConfig Config { get; private set; }
        public int TotalUnread { get; private set; }
        public int ErrorUnread { get; private set; }
        public bool IsAiWorking { get { return _isAiWorking; } }

        public AppController(Application app)
        {
            _app = app;
            Config = ConfigManager.Load();
            _sprites = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
            _exprMap = new Dictionary<string, ExpressionItem>(StringComparer.OrdinalIgnoreCase);
            _clips = new Dictionary<string, SpriteAnimationClip>(StringComparer.OrdinalIgnoreCase);
            _clipLru = new LinkedList<string>();
            _expressions = new List<ExpressionItem>();

            _tray = new TrayIconManager(this);
            _mascot = new MascotWindow(this);
            _bubble = new BubbleWindow(this);
            _menuPopup = new MenuPopupWindow(this);
            _hoverCard = new HoverStatusWindow(this);
            _speechBalloon = new SpeechBalloonWindow(this);
            _dialogue = new DialogueBrain();
            _agClient = new AntigravityClient();
            _taskbarOverlay = new TaskbarBadgeOverlay(this);
            _physics = new PhysicsController(this, _mascot);
            _keyHook = new KeyboardRhythmHook(OnGlobalKeystrokeBeat);

            LoadSkin(Config.Skin);

            _focusWatchTimer = new DispatcherTimer();
            _focusWatchTimer.Interval = TimeSpan.FromMilliseconds(350);
            _focusWatchTimer.Tick += OnFocusWatchTick;

            _lifecycleWatchTimer = new DispatcherTimer();
            _lifecycleWatchTimer.Interval = TimeSpan.FromMilliseconds(1500);
            _lifecycleWatchTimer.Tick += OnLifecycleWatchTick;

            _fullscreenWatchTimer = new DispatcherTimer();
            _fullscreenWatchTimer.Interval = TimeSpan.FromMilliseconds(750);
            _fullscreenWatchTimer.Tick += OnFullscreenWatchTick;
            if (Config.AutoHideInFullscreen)
            {
                _fullscreenWatchTimer.Start();
            }

            // Ambient mood particles (sleep Zzz, working code sparks, tea steam)
            _ambientParticleTimer = new DispatcherTimer();
            _ambientParticleTimer.Interval = TimeSpan.FromMilliseconds(1350);
            _ambientParticleTimer.Tick += OnAmbientParticleTick;
            _ambientParticleTimer.Start();

            // Circadian life-clock watcher (meals, afternoon tea, bedtime, late-night care, hydration)
            _circadianTimer = new DispatcherTimer();
            _circadianTimer.Interval = TimeSpan.FromSeconds(45);
            _circadianTimer.Tick += OnCircadianClockTick;
            _circadianTimer.Start();

            // Releases temporary BongoCat typing-pose boost shortly after user stops typing
            _typingReleaseTimer = new DispatcherTimer();
            _typingReleaseTimer.Interval = TimeSpan.FromMilliseconds(1400);
            _typingReleaseTimer.Tick += delegate
            {
                _typingReleaseTimer.Stop();
                if (_isUserTypingBoost)
                {
                    _isUserTypingBoost = false;
                    _mascot.Animator.SetSpeedMultiplier(1.0);
                    RefreshMascotSpriteForCurrentState();
                }
            };

            // Safety auto-expire for AI working state in case a hook Stop event is missed
            _aiWorkingTimeoutTimer = new DispatcherTimer();
            _aiWorkingTimeoutTimer.Interval = TimeSpan.FromMinutes(4);
            _aiWorkingTimeoutTimer.Tick += delegate
            {
                _aiWorkingTimeoutTimer.Stop();
                if (_isAiWorking)
                {
                    _isAiWorking = false;
                    if (TotalUnread == 0) _activeStateKind = "idle";
                    RefreshMascotSpriteForCurrentState();
                }
            };

            // Brief celebratory salute intro before settling into the AI working loop
            _saluteIntroTimer = new DispatcherTimer();
            _saluteIntroTimer.Interval = TimeSpan.FromMilliseconds(2300);
            _saluteIntroTimer.Tick += delegate
            {
                _saluteIntroTimer.Stop();
                if (_isSaluteIntro)
                {
                    _isSaluteIntro = false;
                    if (_isAiWorking && TotalUnread == 0)
                    {
                        RefreshMascotSpriteForCurrentState();
                    }
                }
            };

            _hoverShowTimer = new DispatcherTimer();
            _hoverShowTimer.Interval = TimeSpan.FromMilliseconds(420);
            _hoverShowTimer.Tick += delegate
            {
                _hoverShowTimer.Stop();
            };

            _hoverHideTimer = new DispatcherTimer();
            _hoverHideTimer.Interval = TimeSpan.FromMilliseconds(280);
            _hoverHideTimer.Tick += delegate
            {
                _hoverHideTimer.Stop();
                if (!Win32Interop.IsCursorOverWindow(_mascot, 10) && !Win32Interop.IsCursorOverWindow(_hoverCard, 12))
                {
                    _hoverRequestSeq++;
                    _hoverRequestedThisVisit = false;
                    _hoverCard.HideSmoothly();
                }
            };

            // Velocity-aware stationary dwell hover watcher (prevents accidental drive-by triggers)
            _hoverPollTimer = new DispatcherTimer();
            _hoverPollTimer.Interval = TimeSpan.FromMilliseconds(60);
            _hoverPollTimer.Tick += OnHoverPollTick;
            _hoverPollTimer.Start();

            if (Config.FollowTargetApp)
            {
                _lifecycleWatchTimer.Start();
                if (Win32Interop.IsTargetAgentWindowOpen(Config.TargetProcesses))
                {
                    if (Config.ShowMascot) _mascot.Show();
                    SyncKeyboardHookState();
                }
                else
                {
                    EnterStandbySleep();
                }
            }
            else
            {
                if (Config.ShowMascot) _mascot.Show();
                SyncKeyboardHookState();
            }

            _ipc = new IpcBridge();
            _ipc.StartServer(OnIpcEventReceived);

            // Live quota sync callback + boot/network auto-recovery scheduler
            _agClient.QuotaRefreshed += OnBackgroundQuotaRefreshed;

            _quotaSyncTimer = new DispatcherTimer();
            _quotaSyncTimer.Interval = TimeSpan.FromSeconds(15);
            _quotaSyncTimer.Tick += OnQuotaSyncTimerTick;
            _quotaSyncTimer.Start();

            _networkRetryTimer = new DispatcherTimer();
            _networkRetryTimer.Interval = TimeSpan.FromSeconds(4);
            _networkRetryTimer.Tick += delegate
            {
                _networkRetryTimer.Stop();
                if (!_agClient.HasLiveSyncThisSession || _agClient.IsQuotaCacheStale())
                {
                    QueueBackgroundQuotaRefresh(true);
                }
            };
            try
            {
                NetworkChange.NetworkAddressChanged += OnNetworkChanged;
                NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;
            }
            catch { }

            // Pre-warm official agy CLI quota cache in the background so the very first hover is instant
            QueueBackgroundQuotaRefresh(false);

            // Warm circadian greeting shortly after launch (non-intrusive, respects DND/fullscreen)
            DispatcherTimer greetTimer = new DispatcherTimer();
            greetTimer.Interval = TimeSpan.FromSeconds(2.8);
            greetTimer.Tick += delegate
            {
                greetTimer.Stop();
                if (Config.EnableAutoRoam && !Config.Paused && !_isStandbySleeping && !_hiddenForFullscreen && _mascot.IsVisible)
                {
                    string hi = _dialogue.TryGetSessionGreeting();
                    if (!string.IsNullOrWhiteSpace(hi))
                    {
                        SayMascotLine(hi, 3600);
                    }
                }
            };
            greetTimer.Start();
        }

        private void LoadSkin(string skinId)
        {
            _sprites.Clear();
            _exprMap.Clear();
            _clips.Clear();
            _clipLru.Clear();
            _expressions.Clear();

            string skinDir = ConfigManager.ResolveSkinDirectory(skinId);
            _activeSkinDir = skinDir ?? "";
            if (string.IsNullOrEmpty(skinDir)) return;

            SkinManifest manifest = null;
            string manifestPath = Path.Combine(skinDir, "skin.json");
            if (File.Exists(manifestPath))
            {
                try
                {
                    manifest = JsonUtil.Deserialize<SkinManifest>(File.ReadAllText(manifestPath, System.Text.Encoding.UTF8));
                }
                catch { }
            }

            string[] canonical = new string[] { "idle", "working", "done", "input", "error" };
            for (int i = 0; i < canonical.Length; i++)
            {
                string st = canonical[i];
                string file = Path.Combine(skinDir, st + ".png");
                if (File.Exists(file))
                {
                    BitmapSource bmp = LoadBitmapNoLock(file);
                    if (bmp != null) _sprites[st] = bmp;
                }
            }

            if (manifest != null && manifest.Expressions != null && manifest.Expressions.Count > 0)
            {
                for (int i = 0; i < manifest.Expressions.Count; i++)
                {
                    ExpressionItem item = manifest.Expressions[i];
                    if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
                    string rel = !string.IsNullOrWhiteSpace(item.File) ? item.File : ("expressions\\" + item.Id + ".png");
                    string full = Path.Combine(skinDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    BitmapSource bmp = File.Exists(full) ? LoadBitmapNoLock(full) : null;

                    if (bmp != null)
                    {
                        _sprites[item.Id] = bmp;
                        _exprMap[item.Id] = item;
                        _expressions.Add(item);
                    }
                }
            }

            if (_expressions.Count == 0)
            {
                AddFallbackExpr("idle", "待机", "idle");
                AddFallbackExpr("working", "AI打工", "working");
                AddFallbackExpr("done", "已完成", "done");
                AddFallbackExpr("input", "待输入", "input");
                AddFallbackExpr("error", "报错", "error");
            }

            string trayIconPath = Path.Combine(skinDir, "expressions", "kawaii.png");
            if (!File.Exists(trayIconPath)) trayIconPath = Path.Combine(skinDir, "expressions", "ok.png");
            if (!File.Exists(trayIconPath)) trayIconPath = Path.Combine(skinDir, "done.png");
            if (!File.Exists(trayIconPath)) trayIconPath = Path.Combine(skinDir, "idle.png");
            _tray.SetBaseAvatar(trayIconPath);

            RefreshMascotSpriteForCurrentState();
        }

        private void AddFallbackExpr(string id, string label, string role)
        {
            if (_sprites.ContainsKey(id))
            {
                ExpressionItem e = new ExpressionItem { Id = id, Label = label, Role = role };
                _expressions.Add(e);
            }
        }

        public List<ExpressionItem> GetExpressions() { return _expressions; }

        public bool HasAnimationClip(string exprId)
        {
            if (string.IsNullOrWhiteSpace(exprId)) return false;
            ExpressionItem item;
            return _exprMap.TryGetValue(exprId, out item) && item != null && !string.IsNullOrWhiteSpace(item.Sheet);
        }

        public SpriteAnimationClip GetAnimationClip(string exprId)
        {
            if (string.IsNullOrWhiteSpace(exprId)) return null;

            SpriteAnimationClip cached;
            if (_clips.TryGetValue(exprId, out cached))
            {
                TouchClipLru(exprId);
                return cached;
            }

            ExpressionItem item;
            if (!_exprMap.TryGetValue(exprId, out item) || item == null || string.IsNullOrWhiteSpace(item.Sheet) || string.IsNullOrEmpty(_activeSkinDir))
            {
                return null;
            }

            string sheetFull = Path.Combine(_activeSkinDir, item.Sheet.Replace('/', Path.DirectorySeparatorChar));
            int count = item.FrameCount > 0 ? item.FrameCount : 16;
            int cols = item.Columns > 0 ? item.Columns : 4;
            int fps = item.Fps > 0 ? item.Fps : 10;
            SpriteAnimationClip loaded = SpriteAnimationClip.LoadFromSheet(item.Id, sheetFull, count, cols, fps, item.LoopMode);
            if (loaded != null && loaded.IsValid)
            {
                _clips[exprId] = loaded;
                TouchClipLru(exprId);
                TrimClipCacheIfNeeded(exprId);
                return loaded;
            }
            return null;
        }

        private void TouchClipLru(string key)
        {
            LinkedListNode<string> node = _clipLru.First;
            while (node != null)
            {
                if (string.Equals(node.Value, key, StringComparison.OrdinalIgnoreCase))
                {
                    _clipLru.Remove(node);
                    break;
                }
                node = node.Next;
            }
            _clipLru.AddLast(key);
        }

        private void TrimClipCacheIfNeeded(string keepKey)
        {
            while (_clips.Count > MaxCachedClips && _clipLru.First != null)
            {
                string oldest = _clipLru.First.Value;
                _clipLru.RemoveFirst();
                if (!string.Equals(oldest, keepKey, StringComparison.OrdinalIgnoreCase))
                {
                    _clips.Remove(oldest);
                }
            }
        }

        public BitmapSource GetExpressionSprite(string exprId)
        {
            BitmapSource bmp;
            if (!string.IsNullOrWhiteSpace(exprId) && _sprites.TryGetValue(exprId, out bmp)) return bmp;
            if (_sprites.TryGetValue("idle", out bmp)) return bmp;
            foreach (BitmapSource any in _sprites.Values) return any;
            return null;
        }

        public BitmapSource GetCurrentMascotSprite()
        {
            return GetExpressionSprite(_currentMascotExprId);
        }

        public string PickAvailableExpressionFrom(string[] candidates)
        {
            if (candidates == null || candidates.Length == 0) return "";
            List<string> avail = new List<string>();
            for (int i = 0; i < candidates.Length; i++)
            {
                if (_sprites.ContainsKey(candidates[i]))
                {
                    avail.Add(candidates[i]);
                }
            }
            if (avail.Count == 0) return "";
            return avail[_rng.Next(avail.Count)];
        }

        /// <summary>
        /// Shuffle-bag anti-repeat picker: strongly avoids the current expression and the last
        /// 3 shown expressions so every form (brush, hat, yawn, tea, salute, goodnews, allfine...)
        /// gets fresh, balanced screen time instead of looping the same 2 poses.
        /// </summary>
        public string PickFreshExpressionFrom(string[] candidates)
        {
            if (candidates == null || candidates.Length == 0) return "";
            List<string> avail = new List<string>();
            for (int i = 0; i < candidates.Length; i++)
            {
                string c = candidates[i];
                if (_sprites.ContainsKey(c) && !avail.Contains(c))
                {
                    avail.Add(c);
                }
            }
            if (avail.Count == 0) return "";

            List<string> fresh = new List<string>();
            for (int i = 0; i < avail.Count; i++)
            {
                string id = avail[i];
                if (!string.Equals(id, _currentMascotExprId, StringComparison.OrdinalIgnoreCase) &&
                    !_recentExpressions.Contains(id))
                {
                    fresh.Add(id);
                }
            }
            if (fresh.Count == 0)
            {
                for (int i = 0; i < avail.Count; i++)
                {
                    if (!string.Equals(avail[i], _currentMascotExprId, StringComparison.OrdinalIgnoreCase))
                    {
                        fresh.Add(avail[i]);
                    }
                }
            }

            string picked = fresh.Count > 0 ? fresh[_rng.Next(fresh.Count)] : avail[_rng.Next(avail.Count)];
            RecordShownExpression(picked);
            return picked;
        }

        private void RecordShownExpression(string exprId)
        {
            if (string.IsNullOrWhiteSpace(exprId)) return;
            _recentExpressions.Enqueue(exprId);
            while (_recentExpressions.Count > 4)
            {
                _recentExpressions.Dequeue();
            }
        }

        private string ResolveExpressionIdForState(string stateKind)
        {
            if (_isDragOverride && _sprites.ContainsKey("drag"))
            {
                return "drag";
            }

            if (!Config.AutoSceneMode && !string.IsNullOrWhiteSpace(Config.LockedExpression) &&
                _sprites.ContainsKey(Config.LockedExpression))
            {
                return Config.LockedExpression;
            }

            if (string.Equals(stateKind, EventKind.Error, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(_activeComedyExprOverride) && _sprites.ContainsKey(_activeComedyExprOverride))
                {
                    return _activeComedyExprOverride;
                }
                if (_sprites.ContainsKey(Config.ErrorExpression)) return Config.ErrorExpression;
                return _sprites.ContainsKey("angry") ? "angry" : "error";
            }
            if (string.Equals(stateKind, EventKind.Input, StringComparison.OrdinalIgnoreCase))
            {
                if (_sprites.ContainsKey(Config.InputExpression)) return Config.InputExpression;
                return _sprites.ContainsKey("question") ? "question" : "input";
            }
            if (string.Equals(stateKind, EventKind.Completed, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(_activeComedyExprOverride) && _sprites.ContainsKey(_activeComedyExprOverride))
                {
                    return _activeComedyExprOverride;
                }
                if (_sprites.ContainsKey(Config.DoneExpression)) return Config.DoneExpression;
                return _sprites.ContainsKey("kawaii") ? "kawaii" : (_sprites.ContainsKey("ok") ? "ok" : "done");
            }
            if (string.Equals(stateKind, EventKind.Working, StringComparison.OrdinalIgnoreCase) || _isAiWorking || _isUserTypingBoost)
            {
                if (_isSaluteIntro && _sprites.ContainsKey("salute"))
                {
                    return "salute";
                }
                if (!string.IsNullOrWhiteSpace(Config.WorkingExpression) && _sprites.ContainsKey(Config.WorkingExpression))
                {
                    return Config.WorkingExpression;
                }
                if (_sprites.ContainsKey("working")) return "working";
            }

            if (_physics != null && _physics.IsRoaming && _sprites.ContainsKey("walk"))
            {
                return "walk";
            }
            if (_physics != null && _physics.IsIdleEggActive && _sprites.ContainsKey(_physics.ActiveIdleEggExpr))
            {
                return _physics.ActiveIdleEggExpr;
            }
            if (!string.IsNullOrWhiteSpace(_activeIdleVarietyExpr) && _sprites.ContainsKey(_activeIdleVarietyExpr))
            {
                return _activeIdleVarietyExpr;
            }

            if (_sprites.ContainsKey(Config.IdleExpression)) return Config.IdleExpression;
            return _sprites.ContainsKey("sleep") ? "sleep" : "idle";
        }

        private void ApplyMascotVisual(string exprId, string auraKind)
        {
            _currentMascotExprId = exprId;
            SpriteAnimationClip clip = GetAnimationClip(exprId);
            BitmapSource fallback = GetExpressionSprite(exprId);
            _mascot.SetSpriteOrAnimation(clip, fallback, auraKind);
        }

        private void RefreshMascotSpriteForCurrentState()
        {
            string effectiveState = _activeStateKind;
            if (TotalUnread == 0 && (_isAiWorking || _isUserTypingBoost))
            {
                effectiveState = EventKind.Working;
            }

            string exprId = ResolveExpressionIdForState(effectiveState);
            SyncPetLevelFromExpression(exprId);
            ApplyMascotVisual(exprId, effectiveState);
        }

        private void SyncPetLevelFromExpression(string exprId)
        {
            string id = (exprId ?? "").Trim().ToLowerInvariant();
            if (id == "angry")
            {
                _petLevel = 4;
            }
            else if (id == "question" || id == "panic")
            {
                _petLevel = 3;
            }
            else if (id == "tongue" || id == "kawaii")
            {
                _petLevel = 2;
            }
            else if (id == "ok")
            {
                _petLevel = 1;
            }
            else
            {
                _petLevel = 0;
            }
        }

        // --- Physics, Roaming, Drag & BongoCat Rhythm Callbacks ---

        public bool CanAutonomouslyRoam()
        {
            return Config.EnableAutoRoam &&
                   Config.AutoSceneMode &&
                   Config.ShowMascot &&
                   !_isStandbySleeping &&
                   !_hiddenForFullscreen &&
                   !_mascot.IsDragging &&
                   !_menuPopup.IsVisible &&
                   !_hoverCard.IsVisible &&
                   !_bubble.IsVisible &&
                   TotalUnread == 0 &&
                   !_isAiWorking &&
                   !_isUserTypingBoost &&
                   _petLevel == 0;
        }

        public void SyncSpeechBalloonPosition()
        {
            if (_speechBalloon != null && _speechBalloon.IsVisible)
            {
                _speechBalloon.FollowMascot(_mascot);
            }
        }

        public void SayMascotLine(string text, int baseDisplayMs)
        {
            SayMascotLine(text, baseDisplayMs, "chat", false);
        }

        public void SayMascotLine(string text, int baseDisplayMs, string mood)
        {
            SayMascotLine(text, baseDisplayMs, mood, false);
        }

        public void SayMascotLine(string text, int baseDisplayMs, string mood, bool userInitiated)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (!Config.ShowMascot || _isStandbySleeping || _hiddenForFullscreen || !_mascot.IsVisible) return;
            if (!userInitiated && Config.Paused) return;
            if (_menuPopup.IsVisible || _bubble.IsVisible) return;
            if (_hoverCard.IsVisible)
            {
                if (!userInitiated) return;
                HideHoverCardImmediately();
            }
            if (userInitiated)
            {
                _protectSpeechFromHover = true;
                _cursorOnMascotTicks = 0;
            }
            _speechBalloon.Say(text, _mascot, baseDisplayMs, mood);
        }

        private void OnCircadianClockTick(object sender, EventArgs e)
        {
            if (!Config.EnableAutoRoam || Config.Paused || _isStandbySleeping || _hiddenForFullscreen || !_mascot.IsVisible || _mascot.IsDragging)
            {
                return;
            }
            if (_menuPopup.IsVisible || _hoverCard.IsVisible || _bubble.IsVisible || TotalUnread > 0)
            {
                return;
            }

            string milestoneLine;
            string suggestedExpr;
            if (_dialogue.TryGetCircadianMilestone(out milestoneLine, out suggestedExpr))
            {
                if (Config.AutoSceneMode && !_isAiWorking && !string.IsNullOrWhiteSpace(suggestedExpr) && _sprites.ContainsKey(suggestedExpr))
                {
                    ApplyMascotVisual(suggestedExpr, "idle");
                    _mascot.PlaySquashStretch(0.75);
                }
                SayMascotLine(milestoneLine, 4600, "care");
                return;
            }

            if (!_isAiWorking && _dialogue.CanSpeakSpontaneously(120.0))
            {
                string nudge = _dialogue.TryGetHydrationOrLateNightNudge();
                if (!string.IsNullOrWhiteSpace(nudge))
                {
                    if (Config.AutoSceneMode && _sprites.ContainsKey("tea"))
                    {
                        ApplyMascotVisual("tea", "idle");
                    }
                    SayMascotLine(nudge, 4400, "care");
                }
            }
        }

        public void OnMascotDragStarted()
        {
            _physics.NotifyUserInteraction();
            _hoverSuppressUntilUtc = DateTime.UtcNow.AddMilliseconds(600);
            _cursorOnMascotTicks = 0;
            if (Config.EnablePhysics && _sprites.ContainsKey("drag"))
            {
                _isDragOverride = true;
                ApplyMascotVisual("drag", "idle");
                SayMascotLine(_dialogue.GetDragStartLine(), 2600, "chat", true);
            }
        }

        public void OnThrowLanded()
        {
            SayMascotLine(_dialogue.GetThrowLandLine(), 2800, "chat", true);
        }

        public void OnMascotDragEnded(double velX, double velY)
        {
            _hoverSuppressUntilUtc = DateTime.UtcNow.AddMilliseconds(550);
            _cursorOnMascotTicks = 0;
            bool wasDragOverride = _isDragOverride;
            _isDragOverride = false;
            if (wasDragOverride)
            {
                RefreshMascotSpriteForCurrentState();
            }

            if (Config.EnablePhysics)
            {
                _physics.StartReleaseCoast(velX, velY);
            }
            else
            {
                _mascot.SnapToScreenEdgesSmoothly();
                PersistMascotPosition();
            }
            _mascot.PlaySquashStretch(0.8);
        }

        public void PersistMascotPosition()
        {
            Config.MascotLeft = Math.Round(_mascot.Left);
            Config.MascotTop = Math.Round(_mascot.Top);
            ConfigManager.Save(Config);
        }

        public void OnRoamStarted()
        {
            if (_sprites.ContainsKey("walk"))
            {
                ApplyMascotVisual("walk", "idle");
            }
            if (Config.EnableAutoRoam && _dialogue.CanSpeakSpontaneously(55.0) && _rng.NextDouble() < 0.65)
            {
                SayMascotLine(_dialogue.GetWalkChatter(), 3400);
            }
        }

        public void OnIdleEggTriggered(string exprId)
        {
            if (!_sprites.ContainsKey(exprId)) return;
            ApplyMascotVisual(exprId, "idle");
            _mascot.PlaySquashStretch(0.65);
            if (Config.EnableAutoRoam && _dialogue.CanSpeakSpontaneously(65.0) && _rng.NextDouble() < 0.60)
            {
                SayMascotLine(_dialogue.GetIdleEggLine(exprId), 3600);
            }
        }

        public void OnIdleRoutineExpired()
        {
            // Gracefully rotate to another cozy idle form instead of snapping back to the same static sleep every time
            if (Config.AutoSceneMode && TotalUnread == 0 && !_isAiWorking && _petLevel == 0)
            {
                string nextIdle = PickFreshExpressionFrom(new string[] { "sleep", "tea", "brush", "hat", "yawn" });
                if (!string.IsNullOrWhiteSpace(nextIdle))
                {
                    _activeIdleVarietyExpr = nextIdle;
                    ApplyMascotVisual(nextIdle, "idle");
                    return;
                }
            }
            RefreshMascotSpriteForCurrentState();
        }

        public void OnRoamEnded()
        {
            RefreshMascotSpriteForCurrentState();
        }

        private void OnGlobalKeystrokeBeat()
        {
            if ((!Config.EnableKeyboardRhythm && !Config.EnableTypingSound) ||
                _isStandbySleeping || _hiddenForFullscreen || !_mascot.IsVisible)
            {
                return;
            }

            // Ultra-low-latency cozy key-tap sound directly off the beat callback (skips Dispatcher lag)
            if (Config.EnableTypingSound && !Config.Paused && Config.TypingSoundVolume > 0)
            {
                SoundPlayerService.PlayTypingTap(Config.TypingSoundVolume);
            }

            if (!Config.EnableKeyboardRhythm)
            {
                return;
            }

            _app.Dispatcher.BeginInvoke(new Action(delegate
            {
                try
                {
                    if (!Config.EnableKeyboardRhythm || _isStandbySleeping || _hiddenForFullscreen || !_mascot.IsVisible || _mascot.IsDragging)
                    {
                        return;
                    }

                    // Don't reset autonomous idle-routine timer on normal keyboard typing — only bounce!
                    _mascot.PlayTypingBounce();
                    _typingBeatCounter++;

                    if (Config.EnableParticles && (_typingBeatCounter % 3 == 0))
                    {
                        _mascot.Particles.EmitTypingBeat(_mascot.Width, _mascot.Height);
                    }

                    // While user is actively typing and no unread alert is pending, join in with typing animation!
                    if (Config.AutoSceneMode && TotalUnread == 0 && _petLevel == 0 && _sprites.ContainsKey("working"))
                    {
                        if (!_isUserTypingBoost)
                        {
                            _isUserTypingBoost = true;
                            ApplyMascotVisual("working", EventKind.Working);
                            if (Config.EnableAutoRoam && _typingBeatCounter > 12)
                            {
                                string cheer = _dialogue.TryGetTypingCheerLine();
                                if (!string.IsNullOrWhiteSpace(cheer))
                                {
                                    SayMascotLine(cheer, 2800);
                                }
                            }
                        }
                        _mascot.Animator.SetSpeedMultiplier(1.35);
                        _typingReleaseTimer.Stop();
                        _typingReleaseTimer.Start();
                    }
                }
                catch { }
            }));
        }

        private void OnAmbientParticleTick(object sender, EventArgs e)
        {
            if (!Config.EnableParticles || _isStandbySleeping || _hiddenForFullscreen || !_mascot.IsVisible || _mascot.IsDragging)
            {
                return;
            }

            string id = (_currentMascotExprId ?? "").ToLowerInvariant();
            if (id == "sleep" || id == "yawn")
            {
                if (_rng.NextDouble() < 0.72)
                {
                    _mascot.Particles.EmitSleepZzz(_mascot.Width, _mascot.Height);
                }
            }
            else if (id == "working")
            {
                if (_rng.NextDouble() < 0.78)
                {
                    _mascot.Particles.EmitCodeSpark(_mascot.Width, _mascot.Height);
                }
            }
            else if (id == "tea")
            {
                if (_rng.NextDouble() < 0.70)
                {
                    _mascot.Particles.EmitTeaSteam(_mascot.Width, _mascot.Height);
                }
            }
            else if (id == "angry" && TotalUnread > 0)
            {
                if (_rng.NextDouble() < 0.45)
                {
                    _mascot.Particles.EmitAngryMark(_mascot.Width, _mascot.Height);
                }
            }
        }

        private void SyncKeyboardHookState()
        {
            bool shouldListen = (Config.EnableKeyboardRhythm || Config.EnableTypingSound) &&
                                !_isStandbySleeping && !_hiddenForFullscreen && Config.ShowMascot;
            _keyHook.SetEnabled(shouldListen);
        }

        /// <summary>
        /// Interactive desktop-pet poking state machine on mascot left-click.
        /// </summary>
        public void OnMascotLeftClicked()
        {
            _physics.NotifyUserInteraction();
            _hoverSuppressUntilUtc = DateTime.UtcNow.AddMilliseconds(700);
            _cursorOnMascotTicks = 0;
            if (_hoverCard.IsVisible)
            {
                HideHoverCardImmediately();
            }

            DateTime now = DateTime.UtcNow;
            string prevExpr = _currentMascotExprId;

            // Level 4 (炸毛): left-click immediately calms her back to Level 0 with a story-fitting posture!
            if (_petLevel == 4)
            {
                _petLevel = 0;
                _comboClickCount = 0;
                _lastPokeUtc = DateTime.MinValue;
                // Right after getting ruffled, naturally brush hair / sip tea / relax with hat / yawn / sleep
                string idleExpr = PickFreshExpressionFrom(new string[] { "brush", "tea", "hat", "yawn", "sleep" });
                if (string.IsNullOrWhiteSpace(idleExpr)) idleExpr = ResolveCalmIdleExpression();
                _activeIdleVarietyExpr = idleExpr;
                ApplyPetExpression(idleExpr, "idle", false);
                _mascot.Particles.EmitLoveHeart(_mascot.Width, _mascot.Height);
                SayMascotLine(_dialogue.GetRichPokeLine(0, true, 1, prevExpr, idleExpr, _isAiWorking), 3000, "care", true);
                return;
            }

            if ((now - _lastPokeUtc).TotalMilliseconds <= ComboWindowMs)
            {
                _comboClickCount++;
            }
            else
            {
                _comboClickCount = 1;
            }
            _lastPokeUtc = now;

            // 3+ rapid clicks from any level -> instant Level 4 (炸毛)
            if (_comboClickCount >= 3)
            {
                EnterAngryState(now, _comboClickCount, prevExpr);
                return;
            }

            int nextLevel;
            if (_comboClickCount == 2)
            {
                // Double-tap jump: from L1 (started at L0) -> L3; from L2/L3 -> L4 (炸毛)
                nextLevel = (_petLevel <= 1) ? 3 : 4;
            }
            else
            {
                nextLevel = Math.Min(4, _petLevel + 1);
            }

            if (nextLevel >= 4)
            {
                EnterAngryState(now, _comboClickCount, prevExpr);
                return;
            }

            _petLevel = nextLevel;
            if (_petLevel == 1)
            {
                string pick = PickFreshExpressionFrom(new string[] { "ok", "salute", "ok" });
                if (string.IsNullOrWhiteSpace(pick)) pick = "ok";
                ApplyPetExpression(pick, EventKind.Completed, false);
                _mascot.Particles.EmitLoveHeart(_mascot.Width, _mascot.Height);
                SayMascotLine(_dialogue.GetRichPokeLine(1, false, _comboClickCount, prevExpr, pick, _isAiWorking), 2900, "chat", true);
            }
            else if (_petLevel == 2)
            {
                string pick = PickFreshExpressionFrom(new string[] { "tongue", "kawaii", "goodnews" });
                if (string.IsNullOrWhiteSpace(pick)) pick = PickRandomAvailable("tongue", "kawaii");
                ApplyPetExpression(pick, EventKind.Completed, false);
                _mascot.Particles.EmitCelebration(_mascot.Width, _mascot.Height);
                SayMascotLine(_dialogue.GetRichPokeLine(2, false, _comboClickCount, prevExpr, pick, _isAiWorking), 2900, "done", true);
            }
            else if (_petLevel == 3)
            {
                string pick = PickFreshExpressionFrom(new string[] { "question", "panic", "allfine" });
                if (string.IsNullOrWhiteSpace(pick)) pick = PickRandomAvailable("question", "panic");
                ApplyPetExpression(pick, EventKind.Input, false);
                SayMascotLine(_dialogue.GetRichPokeLine(3, false, _comboClickCount, prevExpr, pick, _isAiWorking), 2900, "work", true);
            }
        }

        private void EnterAngryState(DateTime now, int comboCount, string prevExpr)
        {
            _petLevel = 4;
            _comboClickCount = 0;
            ApplyPetExpression("angry", EventKind.Error, true);
            _mascot.Particles.EmitAngryMark(_mascot.Width, _mascot.Height);
            SayMascotLine(_dialogue.GetRichPokeLine(4, false, comboCount, prevExpr, "angry", _isAiWorking), 3200, "error", true);
        }

        private string ResolveCalmIdleExpression()
        {
            string pref = (Config.IdleExpression ?? "sleep").Trim().ToLowerInvariant();
            if ((pref == "sleep" || pref == "tea" || pref == "hat" || pref == "brush" || pref == "yawn") && _sprites.ContainsKey(pref))
            {
                return pref;
            }
            if (_sprites.ContainsKey("sleep")) return "sleep";
            return "idle";
        }

        private string PickRandomAvailable(string a, string b)
        {
            bool hasA = _sprites.ContainsKey(a);
            bool hasB = _sprites.ContainsKey(b);
            if (hasA && hasB) return _rng.Next(2) == 0 ? a : b;
            if (hasA) return a;
            if (hasB) return b;
            return _currentMascotExprId;
        }

        private void ApplyPetExpression(string exprId, string auraKind, bool isAngryShake)
        {
            if (string.IsNullOrWhiteSpace(exprId) || !_sprites.ContainsKey(exprId)) return;
            ApplyMascotVisual(exprId, auraKind);
            if (isAngryShake)
            {
                _mascot.PlayAngryShakeAnimation();
            }
            else
            {
                _mascot.PlayPopAnimation();
            }
        }

        public bool IsExpressionSelectedForRole(string exprId, string role)
        {
            if (string.IsNullOrWhiteSpace(exprId)) return false;
            if (!Config.AutoSceneMode)
            {
                return string.Equals(Config.LockedExpression, exprId, StringComparison.OrdinalIgnoreCase);
            }

            string r = (role ?? "idle").ToLowerInvariant();
            if (r == "error") return string.Equals(Config.ErrorExpression, exprId, StringComparison.OrdinalIgnoreCase);
            if (r == "input") return string.Equals(Config.InputExpression, exprId, StringComparison.OrdinalIgnoreCase);
            if (r == "done") return string.Equals(Config.DoneExpression, exprId, StringComparison.OrdinalIgnoreCase);
            if (r == "working") return string.Equals(Config.WorkingExpression, exprId, StringComparison.OrdinalIgnoreCase);
            return string.Equals(Config.IdleExpression, exprId, StringComparison.OrdinalIgnoreCase);
        }

        public void SelectExpressionFromMenu(string exprId, string role)
        {
            if (string.IsNullOrWhiteSpace(exprId) || !_sprites.ContainsKey(exprId)) return;
            _physics.NotifyUserInteraction();

            if (!Config.AutoSceneMode)
            {
                Config.LockedExpression = exprId;
                ConfigManager.Save(Config);
                SyncPetLevelFromExpression(exprId);
                ApplyMascotVisual(exprId, _activeStateKind);
                _mascot.PlayPopAnimation();
                return;
            }

            string r = (role ?? "idle").ToLowerInvariant();
            if (r == "error") Config.ErrorExpression = exprId;
            else if (r == "input") Config.InputExpression = exprId;
            else if (r == "done") Config.DoneExpression = exprId;
            else if (r == "working") Config.WorkingExpression = exprId;
            else Config.IdleExpression = exprId;

            ConfigManager.Save(Config);

            SyncPetLevelFromExpression(exprId);
            string previewKind = r == "error"
                ? EventKind.Error
                : (r == "input" ? EventKind.Input : (r == "done" ? EventKind.Completed : (r == "working" ? EventKind.Working : "idle")));
            ApplyMascotVisual(exprId, previewKind);
            _mascot.PlayPopAnimation();
        }

        public void ToggleAutoSceneMode()
        {
            Config.AutoSceneMode = !Config.AutoSceneMode;
            if (!Config.AutoSceneMode && string.IsNullOrWhiteSpace(Config.LockedExpression))
            {
                Config.LockedExpression = _currentMascotExprId;
            }
            ConfigManager.Save(Config);
            RefreshMascotSpriteForCurrentState();
            _mascot.PlayPopAnimation();
        }

        public void CycleNextExpression()
        {
            if (_expressions.Count <= 1) return;
            _physics.NotifyUserInteraction();
            int idx = 0;
            for (int i = 0; i < _expressions.Count; i++)
            {
                if (string.Equals(_expressions[i].Id, _currentMascotExprId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            ExpressionItem next = _expressions[(idx + 1) % _expressions.Count];
            Config.AutoSceneMode = false;
            Config.LockedExpression = next.Id;
            ConfigManager.Save(Config);
            ApplyMascotVisual(next.Id, next.Role ?? "idle");
            _mascot.PlayPopAnimation();
        }

        public void SetMascotSizePreset(int sizePx)
        {
            Config.MascotSize = Math.Max(88, Math.Min(240, sizePx));
            ConfigManager.Save(Config);
            _mascot.ApplySize(Config.MascotSize);
            PersistMascotPosition();
            _mascot.PlayPopAnimation();
        }

        public void SwitchSkin(string skinId)
        {
            if (string.IsNullOrWhiteSpace(skinId)) return;
            Config.Skin = skinId;
            ConfigManager.Save(Config);
            LoadSkin(skinId);
            _mascot.PlayPopAnimation();
        }

        public void ToggleParticles()
        {
            Config.EnableParticles = !Config.EnableParticles;
            _mascot.Particles.Enabled = Config.EnableParticles;
            ConfigManager.Save(Config);
            if (Config.EnableParticles)
            {
                _mascot.Particles.EmitCelebration(_mascot.Width, _mascot.Height);
            }
        }

        public void ToggleAutoRoam()
        {
            Config.EnableAutoRoam = !Config.EnableAutoRoam;
            ConfigManager.Save(Config);
            if (!Config.EnableAutoRoam)
            {
                _physics.StopRoaming(true);
                _speechBalloon.HideImmediately();
            }
        }

        public void ToggleKeyboardRhythm()
        {
            Config.EnableKeyboardRhythm = !Config.EnableKeyboardRhythm;
            ConfigManager.Save(Config);
            SyncKeyboardHookState();
            if (!Config.EnableKeyboardRhythm && _isUserTypingBoost)
            {
                _isUserTypingBoost = false;
                _mascot.Animator.SetSpeedMultiplier(1.0);
                RefreshMascotSpriteForCurrentState();
            }
        }

        public void TogglePhysics()
        {
            Config.EnablePhysics = !Config.EnablePhysics;
            ConfigManager.Save(Config);
            if (!Config.EnablePhysics)
            {
                _physics.StopAllMotion();
            }
        }

        // --- Hover & Menu ---

        public void OnMascotMouseEnter()
        {
            if (_hoverCard.IsVisible)
            {
                _hoverHideTimer.Stop();
            }
            if (_physics.IsRoaming && Win32Interop.IsCursorOverWindowCore(_mascot, 0.20))
            {
                _physics.StopRoaming(true);
            }
        }

        public void OnMascotMouseLeave()
        {
            _hoverShowTimer.Stop();
            _cursorOnMascotTicks = 0;
            _hasLastHoverCursorPt = false;
            if (!_hoverCard.IsVisible)
            {
                _hoverRequestSeq++;
                _hoverRequestedThisVisit = false;
            }
            ScheduleHoverHide();
        }

        private void OnHoverPollTick(object sender, EventArgs e)
        {
            if (_isStandbySleeping || _hiddenForFullscreen || !_mascot.IsVisible || _menuPopup.IsVisible || _bubble.IsVisible || _mascot.IsDragging)
            {
                _cursorOnMascotTicks = 0;
                _hasLastHoverCursorPt = false;
                return;
            }

            if (_hoverCard.IsVisible)
            {
                bool onMascotGenerous = Win32Interop.IsCursorOverWindow(_mascot, 10);
                bool onCard = Win32Interop.IsCursorOverWindow(_hoverCard, 12);
                if (onMascotGenerous || onCard)
                {
                    _hoverHideTimer.Stop();
                }
                else if (!_hoverHideTimer.IsEnabled)
                {
                    _hoverHideTimer.Start();
                }
                return;
            }

            // Suppress accidental hover popups while clicking, dragging, or right after an interaction
            if (Win32Interop.IsAnyMouseButtonDown() || DateTime.UtcNow < _hoverSuppressUntilUtc)
            {
                _cursorOnMascotTicks = 0;
                _hasLastHoverCursorPt = false;
                return;
            }

            // Require cursor inside the character's core body (excludes outer 22% particle/transparent margin)
            bool onMascotCore = Win32Interop.IsCursorOverWindowCore(_mascot, 0.22);
            if (!onMascotCore)
            {
                _cursorOnMascotTicks = 0;
                _hasLastHoverCursorPt = false;
                // Moving cursor away clears click-speech hover protection so returning intentionally opens hover immediately
                _protectSpeechFromHover = false;
                if (_hoverRequestedThisVisit)
                {
                    _hoverRequestSeq++;
                    _hoverRequestedThisVisit = false;
                }
                return;
            }

            // Never interrupt a user-triggered speech bubble (click/drag reply) while user is reading it!
            if (_protectSpeechFromHover)
            {
                if (_speechBalloon.IsVisible)
                {
                    _cursorOnMascotTicks = 0;
                    _hasLastHoverCursorPt = false;
                    return;
                }
                // Speech finished naturally; give a gentle breather before hover can resume
                _protectSpeechFromHover = false;
                _hoverSuppressUntilUtc = DateTime.UtcNow.AddMilliseconds(450);
                _cursorOnMascotTicks = 0;
                _hasLastHoverCursorPt = false;
                return;
            }

            Win32Interop.POINT pt;
            if (!Win32Interop.GetCursorPos(out pt)) return;

            if (_hasLastHoverCursorPt)
            {
                int dx = pt.X - _lastHoverCursorPt.X;
                int dy = pt.Y - _lastHoverCursorPt.Y;
                // Only accumulate dwell when the cursor has slowed/paused (<= 5px per 60ms tick)
                if ((dx * dx + dy * dy) <= 25)
                {
                    _cursorOnMascotTicks++;
                }
                else
                {
                    // Sweeping past to click something else -> reset dwell so it never accidentally pops!
                    _cursorOnMascotTicks = 1;
                }
            }
            else
            {
                _cursorOnMascotTicks = 1;
            }

            _lastHoverCursorPt = pt;
            _hasLastHoverCursorPt = true;

            // 7 stationary ticks * 60ms ≈ 420ms deliberate hover
            if (_cursorOnMascotTicks >= 7 && !_hoverRequestedThisVisit)
            {
                _hoverRequestedThisVisit = true;
                ShowHoverCardAsync(false);
            }
        }

        public void CancelHoverHideTimer() { _hoverHideTimer.Stop(); }

        public void ScheduleHoverHide()
        {
            _hoverHideTimer.Stop();
            _hoverHideTimer.Start();
        }

        public void HideHoverCardImmediately()
        {
            _hoverShowTimer.Stop();
            _hoverHideTimer.Stop();
            _hoverRequestSeq++;
            _cursorOnMascotTicks = 0;
            _hoverRequestedThisVisit = false;
            _hoverCard.HideSmoothly();
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            ScheduleNetworkQuotaRecovery();
        }

        private void OnNetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e)
        {
            if (e != null && e.IsAvailable)
            {
                ScheduleNetworkQuotaRecovery();
            }
        }

        private void ScheduleNetworkQuotaRecovery()
        {
            try
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        _networkRetryTimer.Stop();
                        _networkRetryTimer.Start();
                    }
                    catch { }
                }));
            }
            catch { }
        }

        private void OnQuotaSyncTimerTick(object sender, EventArgs e)
        {
            if (_agClient.HasLiveSyncThisSession)
            {
                _quotaSyncTimer.Interval = TimeSpan.FromMinutes(4);
                if (!_isStandbySleeping && _agClient.IsQuotaCacheStale())
                {
                    QueueBackgroundQuotaRefresh(false);
                }
                return;
            }

            // Boot / VPN-warmup retry ladder: 15s -> 30s -> 60s -> 180s
            _bootQuotaRetryStep++;
            if (_bootQuotaRetryStep == 1) _quotaSyncTimer.Interval = TimeSpan.FromSeconds(30);
            else if (_bootQuotaRetryStep == 2) _quotaSyncTimer.Interval = TimeSpan.FromSeconds(60);
            else _quotaSyncTimer.Interval = TimeSpan.FromMinutes(3);

            QueueBackgroundQuotaRefresh(false);
        }

        private void QueueBackgroundQuotaRefresh(bool force)
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try { _agClient.RefreshQuotaNow(force); } catch { }
            });
        }

        private void OnBackgroundQuotaRefreshed(QuotaSnapshot freshQuota)
        {
            if (freshQuota == null) return;
            try
            {
                _app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (_agClient.HasLiveSyncThisSession)
                        {
                            _quotaSyncTimer.Interval = TimeSpan.FromMinutes(4);
                        }
                        if (_hoverCard.IsVisible && !_menuPopup.IsVisible)
                        {
                            _hoverCard.UpdateContentInPlace(_mascot, freshQuota, _lastHoverConversations);
                        }
                    }
                    catch { }
                }));
            }
            catch { }
        }

        public void ForceRefreshQuotaFromHover()
        {
            QuotaSnapshot pending = _agClient.ReadQuotaSnapshotCachedOnly();
            pending.IsRefreshing = true;
            if (_hoverCard.IsVisible && !_menuPopup.IsVisible)
            {
                _hoverCard.UpdateContentInPlace(_mascot, pending, _lastHoverConversations);
            }
            QueueBackgroundQuotaRefresh(true);
        }

        public void ShowHoverCardAsync(bool forceShow)
        {
            int reqId = ++_hoverRequestSeq;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    QuotaSnapshot fastQuota = _agClient.ReadQuotaSnapshotCachedOnly();
                    List<ConversationEntry> convs = _agClient.FetchConversations(5, Config.TargetProcesses);
                    bool needRefresh = _agClient.IsQuotaCacheStale();
                    if (needRefresh)
                    {
                        fastQuota.IsRefreshing = true;
                    }

                    _app.Dispatcher.BeginInvoke(new Action(delegate
                    {
                        try
                        {
                            _lastHoverConversations = convs ?? new List<ConversationEntry>();
                            if (!forceShow &&
                                (_hoverRequestSeq != reqId || !Win32Interop.IsCursorOverWindowCore(_mascot, 0.20)))
                            {
                                return;
                            }
                            if (!_menuPopup.IsVisible && !_isStandbySleeping && !_hiddenForFullscreen)
                            {
                                _speechBalloon.HideImmediately();
                                _hoverCard.ShowNearMascot(_mascot, fastQuota, _lastHoverConversations);
                            }
                        }
                        catch { }
                    }));

                    if (needRefresh && !_agClient.IsRefreshingQuota)
                    {
                        // RefreshQuotaNow fires OnBackgroundQuotaRefreshed which updates _hoverCard in-place
                        _agClient.RefreshQuotaNow(false);
                    }
                }
                catch { }
            });
        }

        public void OpenConversationAndClear(string conversationId)
        {
            _agClient.MarkConversationHandled(conversationId);
            AntigravityClient.OpenConversationInAntigravity(conversationId, Config.TargetProcesses);
            ClearUnread();
        }

        public void OpenMenuNearMascot()
        {
            _physics.NotifyUserInteraction();
            _hoverSuppressUntilUtc = DateTime.UtcNow.AddMilliseconds(600);
            _speechBalloon.HideImmediately();
            HideHoverCardImmediately();
            if (_menuPopup.IsVisible)
            {
                _menuPopup.CloseSafely();
                return;
            }
            Point anchor = new Point(_mascot.Left, _mascot.Top);
            _menuPopup.OpenNear(anchor, true);
        }

        public void OpenMenuNearTray()
        {
            if (_menuPopup.IsVisible)
            {
                _menuPopup.CloseSafely();
                return;
            }
            System.Drawing.Point px = System.Windows.Forms.Cursor.Position;
            double scale = Win32Interop.GetDpiScale(_mascot);
            if (scale <= 0) scale = 1.0;
            _menuPopup.OpenNear(new Point(px.X / scale, px.Y / scale), false);
        }

        private static BitmapSource LoadBitmapNoLock(string path)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    BitmapImage img = new BitmapImage();
                    img.BeginInit();
                    img.CacheOption = BitmapCacheOption.OnLoad;
                    img.StreamSource = ms;
                    img.EndInit();
                    img.Freeze();
                    return img;
                }
            }
            catch
            {
                return null;
            }
        }

        private void OnIpcEventReceived(NekoEvent evt)
        {
            if (evt == null) return;
            _app.Dispatcher.BeginInvoke(new Action(delegate { HandleEvent(evt); }));
        }

        public void HandleEvent(NekoEvent evt)
        {
            if (evt == null) return;
            string cmd = (evt.Command ?? "notify").Trim().ToLowerInvariant();

            if (cmd == "clear") { ClearUnread(); return; }
            if (cmd == "quit" || cmd == "exit") { Shutdown(); return; }
            if (cmd == "reload")
            {
                Config = ConfigManager.Load();
                _mascot.ApplySize(Config.MascotSize);
                _mascot.Particles.Enabled = Config.EnableParticles;
                LoadSkin(Config.Skin);
                SyncKeyboardHookState();
                SyncAllVisuals();
                return;
            }
            if (cmd == "menu")
            {
                if (_isStandbySleeping) WakeFromStandby();
                OpenMenuNearMascot();
                return;
            }
            if (cmd == "hover")
            {
                if (_isStandbySleeping) WakeFromStandby();
                _menuPopup.CloseSafely();
                _agClient.UpdateSessionCredentials(evt.LsAddress, evt.LsCsrfToken);
                ShowHoverCardAsync(true);
                return;
            }
            if (cmd == "sync")
            {
                _agClient.UpdateSessionCredentials(evt.LsAddress, evt.LsCsrfToken);
                return;
            }
            if (cmd == "session_start" || cmd == "turn_start")
            {
                if (_isStandbySleeping) WakeFromStandby();
                _agClient.RecordHookActivity(evt, Config.TargetProcesses);
                if (cmd == "turn_start")
                {
                    EnterAiWorkingState();
                }
                return;
            }
            if (cmd == "skin")
            {
                if (_isStandbySleeping) WakeFromStandby();
                if (!string.IsNullOrWhiteSpace(evt.Body) && _sprites.ContainsKey(evt.Body))
                {
                    SelectExpressionFromMenu(evt.Body, "idle");
                }
                else
                {
                    CycleNextExpression();
                }
                return;
            }

            if (_isStandbySleeping) WakeFromStandby();
            _agClient.RecordHookActivity(evt, Config.TargetProcesses);

            // Agent finished or needs attention -> exit AI working typing loop
            _isAiWorking = false;
            _isSaluteIntro = false;
            _saluteIntroTimer.Stop();
            _aiWorkingTimeoutTimer.Stop();

            if (Config.Paused && !evt.Force)
            {
                RefreshMascotSpriteForCurrentState();
                return;
            }

            if (Config.IgnoreWhenFocused && !evt.Force && Win32Interop.IsTargetAgentFocused(Config.TargetProcesses))
            {
                RefreshMascotSpriteForCurrentState();
                return;
            }

            string kind = HookParser.NormalizeKind(evt.Kind);
            TotalUnread++;
            if (kind == EventKind.Error) ErrorUnread++;

            _activeStateKind = ErrorUnread > 0 ? EventKind.Error : kind;
            _activeComedyExprOverride = "";
            if (Config.AutoSceneMode)
            {
                if (_activeStateKind == EventKind.Error)
                {
                    _activeComedyExprOverride = PickFreshExpressionFrom(new string[] { "allfine", "angry", "panic" });
                }
                else if (_activeStateKind == EventKind.Completed)
                {
                    _activeComedyExprOverride = PickFreshExpressionFrom(new string[] { "goodnews", "kawaii", "tongue" });
                }
            }
            _physics.NotifyUserInteraction();

            RefreshMascotSpriteForCurrentState();
            bool suppressForFullscreen = Config.AutoHideInFullscreen && (_hiddenForFullscreen || Win32Interop.IsFullscreenAppActive(_mascot));
            if (suppressForFullscreen)
            {
                if (!_hiddenForFullscreen) EnterFullscreenHide();
                SyncAllVisuals();
                if (Config.AutoClearOnFocus && !_focusWatchTimer.IsEnabled) _focusWatchTimer.Start();
                return;
            }

            if (Config.ShowMascot && !_mascot.IsVisible)
            {
                _mascot.Show();
            }

            SyncAllVisuals();

            // Event-specific celebration / anger particles
            if (kind == EventKind.Error)
            {
                _mascot.PlayAngryShakeAnimation();
                _mascot.Particles.EmitAngryMark(_mascot.Width, _mascot.Height);
            }
            else if (kind == EventKind.Completed)
            {
                _mascot.Particles.EmitCelebration(_mascot.Width, _mascot.Height);
            }

            if (Config.ShowBubble)
            {
                _speechBalloon.HideImmediately();
                string bubbleExprId = !string.IsNullOrWhiteSpace(_activeComedyExprOverride)
                    ? _activeComedyExprOverride
                    : (kind == EventKind.Error
                        ? Config.ErrorExpression
                        : (kind == EventKind.Input ? Config.InputExpression : Config.DoneExpression));
                _bubble.ShowEvent(evt, GetExpressionSprite(bubbleExprId), Config.ShowMascot ? _mascot : null);
            }
            else
            {
                string speechMood = kind == EventKind.Error ? "error" : (kind == EventKind.Completed ? "done" : "chat");
                SayMascotLine(_dialogue.GetAiEventLine(kind, _currentMascotExprId), 4000, speechMood);
            }

            SoundPlayerService.PlayForEvent(kind, Config);

            if (Config.AutoClearOnFocus && !_focusWatchTimer.IsEnabled)
            {
                _focusWatchTimer.Start();
            }
        }

        private void EnterAiWorkingState()
        {
            bool wasWorking = _isAiWorking;
            _isAiWorking = true;
            _aiWorkingTimeoutTimer.Stop();
            _aiWorkingTimeoutTimer.Start();
            if (TotalUnread == 0 && Config.AutoSceneMode)
            {
                _physics.NotifyUserInteraction();
                _activeStateKind = EventKind.Working;
                if (!wasWorking && _sprites.ContainsKey("salute") && _rng.NextDouble() < 0.48)
                {
                    _isSaluteIntro = true;
                    _saluteIntroTimer.Stop();
                    _saluteIntroTimer.Start();
                }
                RefreshMascotSpriteForCurrentState();
                _mascot.Particles.EmitCodeSpark(_mascot.Width, _mascot.Height);
                if (!wasWorking && Config.EnableAutoRoam)
                {
                    SayMascotLine(_dialogue.GetAiEventLine(EventKind.Working, _currentMascotExprId), 3200, "work");
                }
            }
        }

        private void OnFocusWatchTick(object sender, EventArgs e)
        {
            if (TotalUnread <= 0)
            {
                _focusWatchTimer.Stop();
                return;
            }

            if (Config.AutoClearOnFocus && Win32Interop.IsTargetAgentFocused(Config.TargetProcesses))
            {
                ClearUnread();
            }
        }

        public void ClearUnread()
        {
            TotalUnread = 0;
            ErrorUnread = 0;
            _activeComedyExprOverride = "";
            if (Config.AutoSceneMode && !_isAiWorking)
            {
                string freshIdle = PickFreshExpressionFrom(new string[] { "tea", "brush", "hat", "yawn", "sleep" });
                if (!string.IsNullOrWhiteSpace(freshIdle))
                {
                    _activeIdleVarietyExpr = freshIdle;
                }
            }
            _activeStateKind = _isAiWorking ? EventKind.Working : "idle";
            _focusWatchTimer.Stop();
            RefreshMascotSpriteForCurrentState();
            _bubble.HideSmoothly();
            SyncAllVisuals();
        }

        public void FocusTargetAndClear()
        {
            Win32Interop.BringTargetAgentToFront(Config.TargetProcesses);
            ClearUnread();
        }

        public void SummonMascotFromTray()
        {
            if (_isStandbySleeping) WakeFromStandby();
            if (_hiddenForFullscreen) ExitFullscreenHide();

            if (!Config.ShowMascot)
            {
                Config.ShowMascot = true;
                ConfigManager.Save(Config);
            }

            if (!_mascot.IsVisible)
            {
                _mascot.Show();
            }
            _mascot.EnsureVisibleOnScreen();
            Win32Interop.EnsureTopmostNoActivate(_mascot);
            _mascot.PlayPopAnimation();
            _mascot.Particles.EmitLoveHeart(_mascot.Width, _mascot.Height);
            SayMascotLine("我来啦！找我有事吗～ ✨", 2800);
            SyncKeyboardHookState();
        }

        private void SyncAllVisuals()
        {
            bool hasError = ErrorUnread > 0;
            _mascot.UpdateBadge(TotalUnread, hasError);
            _tray.UpdateBadge(TotalUnread, hasError);
            _taskbarOverlay.UpdateBadge(TotalUnread, hasError);
        }

        public void RepositionBubbleIfVisible()
        {
            if (_bubble.IsVisible) _bubble.PositionNearMascot(_mascot);
        }

        public void ToggleShowMascot()
        {
            Config.ShowMascot = !Config.ShowMascot;
            ConfigManager.Save(Config);
            if (Config.ShowMascot)
            {
                _mascot.Show();
                Win32Interop.EnsureTopmostNoActivate(_mascot);
            }
            else
            {
                _physics.StopAllMotion();
                _mascot.Hide();
            }
            SyncKeyboardHookState();
        }

        public void ToggleShowTaskbarBadge()
        {
            Config.ShowTaskbarBadge = !Config.ShowTaskbarBadge;
            ConfigManager.Save(Config);
            _taskbarOverlay.SetEnabled(Config.ShowTaskbarBadge);
        }

        public void ToggleAlertSounds()
        {
            bool next = !(Config.SoundOnInput || Config.SoundOnError);
            Config.SoundOnInput = next;
            Config.SoundOnError = next;
            ConfigManager.Save(Config);
        }

        public void ToggleTypingSound()
        {
            Config.EnableTypingSound = !Config.EnableTypingSound;
            ConfigManager.Save(Config);
            SyncKeyboardHookState();
            if (Config.EnableTypingSound && !Config.Paused && Config.TypingSoundVolume > 0)
            {
                SoundPlayerService.PlayTypingTap(Config.TypingSoundVolume, true);
            }
        }

        public void SetTypingSoundVolume(int volumePercent, bool playPreview)
        {
            int clamped = Math.Max(0, Math.Min(100, volumePercent));
            Config.TypingSoundVolume = clamped;
            if (clamped > 0 && !Config.EnableTypingSound)
            {
                Config.EnableTypingSound = true;
                SyncKeyboardHookState();
            }
            ConfigManager.Save(Config);
            if (playPreview && Config.EnableTypingSound && !Config.Paused && clamped > 0)
            {
                SoundPlayerService.PlayTypingTap(clamped, true);
            }
        }

        public void ToggleTheme()
        {
            Config.Theme = string.Equals(Config.Theme, "light", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
            ConfigManager.Save(Config);
        }

        public void TogglePaused()
        {
            Config.Paused = !Config.Paused;
            ConfigManager.Save(Config);
            _tray.UpdateBadge(TotalUnread, ErrorUnread > 0);
        }

        private void OnLifecycleWatchTick(object sender, EventArgs e)
        {
            if (!Config.FollowTargetApp)
            {
                _lifecycleWatchTimer.Stop();
                if (_isStandbySleeping) WakeFromStandby();
                return;
            }

            bool isOpen = Win32Interop.IsTargetAgentWindowOpen(Config.TargetProcesses);
            if (isOpen)
            {
                _targetAbsentTicks = 0;
                if (_isStandbySleeping) WakeFromStandby();
            }
            else
            {
                _targetAbsentTicks++;
                if (!_isStandbySleeping && _targetAbsentTicks >= 2)
                {
                    EnterStandbySleep();
                }
            }
        }

        private void EnterStandbySleep()
        {
            _isStandbySleeping = true;
            _hiddenForFullscreen = false;
            _isAiWorking = false;
            _isUserTypingBoost = false;
            _focusWatchTimer.Stop();
            _hoverShowTimer.Stop();
            _hoverHideTimer.Stop();
            _typingReleaseTimer.Stop();
            _aiWorkingTimeoutTimer.Stop();
            _physics.StopAllMotion();
            _keyHook.SetEnabled(false);

            TotalUnread = 0;
            ErrorUnread = 0;
            _activeStateKind = "idle";

            _menuPopup.CloseSafely();
            _speechBalloon.HideImmediately();
            _hoverCard.HideSmoothly();
            _bubble.HideSmoothly();
            _taskbarOverlay.SetEnabled(false);
            _tray.SetVisible(false);
            try { if (_mascot.IsVisible) _mascot.Hide(); } catch { }
        }

        private void WakeFromStandby()
        {
            _isStandbySleeping = false;
            _targetAbsentTicks = 0;

            _tray.SetVisible(true);
            _taskbarOverlay.SetEnabled(Config.ShowTaskbarBadge);
            RefreshMascotSpriteForCurrentState();
            if (Config.ShowMascot)
            {
                if (!_mascot.IsVisible) _mascot.Show();
                Win32Interop.EnsureTopmostNoActivate(_mascot);
                _mascot.PlayPopAnimation();
            }
            SyncKeyboardHookState();
            SyncAllVisuals();
            if (!_agClient.HasLiveSyncThisSession || _agClient.IsQuotaCacheStale())
            {
                QueueBackgroundQuotaRefresh(false);
            }
        }

        public void ToggleFollowTargetApp()
        {
            Config.FollowTargetApp = !Config.FollowTargetApp;
            ConfigManager.Save(Config);

            if (Config.FollowTargetApp)
            {
                if (!ConfigManager.IsAutostartEnabled()) ConfigManager.SetAutostart(true);
                _targetAbsentTicks = 0;
                if (!_lifecycleWatchTimer.IsEnabled) _lifecycleWatchTimer.Start();
            }
            else
            {
                _lifecycleWatchTimer.Stop();
                if (_isStandbySleeping) WakeFromStandby();
            }
        }

        private void OnFullscreenWatchTick(object sender, EventArgs e)
        {
            if (!Config.AutoHideInFullscreen)
            {
                _fullscreenWatchTimer.Stop();
                if (_hiddenForFullscreen) ExitFullscreenHide();
                return;
            }

            if (_isStandbySleeping) return;

            bool isFs = Win32Interop.IsFullscreenAppActive(_mascot);
            if (isFs)
            {
                if (!_hiddenForFullscreen) EnterFullscreenHide();
            }
            else
            {
                if (_hiddenForFullscreen) ExitFullscreenHide();
            }
        }

        private void EnterFullscreenHide()
        {
            _hiddenForFullscreen = true;
            _hoverShowTimer.Stop();
            _hoverHideTimer.Stop();
            _physics.StopAllMotion();
            _keyHook.SetEnabled(false);
            _menuPopup.CloseSafely();
            _speechBalloon.HideImmediately();
            _hoverCard.HideSmoothly();
            _bubble.HideSmoothly();
            _taskbarOverlay.SetEnabled(false);
            try { if (_mascot.IsVisible) _mascot.Hide(); } catch { }
        }

        private void ExitFullscreenHide()
        {
            _hiddenForFullscreen = false;
            if (_isStandbySleeping) return;

            _taskbarOverlay.SetEnabled(Config.ShowTaskbarBadge);
            if (Config.ShowMascot)
            {
                if (!_mascot.IsVisible) _mascot.Show();
                Win32Interop.EnsureTopmostNoActivate(_mascot);
            }
            SyncKeyboardHookState();
            SyncAllVisuals();
            if (!_agClient.HasLiveSyncThisSession || _agClient.IsQuotaCacheStale())
            {
                QueueBackgroundQuotaRefresh(false);
            }
        }

        public void ToggleAutoHideInFullscreen()
        {
            Config.AutoHideInFullscreen = !Config.AutoHideInFullscreen;
            ConfigManager.Save(Config);
            if (Config.AutoHideInFullscreen)
            {
                if (!_fullscreenWatchTimer.IsEnabled) _fullscreenWatchTimer.Start();
            }
            else
            {
                _fullscreenWatchTimer.Stop();
                if (_hiddenForFullscreen) ExitFullscreenHide();
            }
        }

        public void ToggleAutostart()
        {
            ConfigManager.SetAutostart(!ConfigManager.IsAutostartEnabled());
        }

        public void OpenConfigFolder()
        {
            try
            {
                if (!Directory.Exists(ConfigManager.UserDataDir)) Directory.CreateDirectory(ConfigManager.UserDataDir);
                Process.Start("explorer.exe", ConfigManager.UserDataDir);
            }
            catch { }
        }

        public void Shutdown()
        {
            Dispose();
            _app.Shutdown();
        }

        public void Dispose()
        {
            _focusWatchTimer.Stop();
            _lifecycleWatchTimer.Stop();
            _fullscreenWatchTimer.Stop();
            _hoverPollTimer.Stop();
            _hoverShowTimer.Stop();
            _hoverHideTimer.Stop();
            _ambientParticleTimer.Stop();
            _circadianTimer.Stop();
            _typingReleaseTimer.Stop();
            _aiWorkingTimeoutTimer.Stop();
            _saluteIntroTimer.Stop();
            _quotaSyncTimer.Stop();
            _networkRetryTimer.Stop();
            try
            {
                NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
                NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
            }
            catch { }
            _physics.Dispose();
            _keyHook.Dispose();
            SoundPlayerService.Dispose();
            _ipc.Dispose();
            _tray.Dispose();
            _taskbarOverlay.Close();
            try { _speechBalloon.Close(); } catch { }
            try { _hoverCard.Close(); } catch { }
            try { _menuPopup.Close(); } catch { }
            try { _bubble.Close(); } catch { }
            try { _mascot.Close(); } catch { }
        }
    }
}
