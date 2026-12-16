using System;
using UnityEngine;
using UnityEngine.InputSystem;
using AlonRider.Audio;
using AlonRider.Core;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.Game
{
    /// <summary>
    /// The game flow: state machine (MainMenu, Playing, Paused, Recovering, GameOver), the two modes, scoring (Score mode only),
    /// save data, settings, the steady messages and the hooks into the Part 2 rider events.
    ///
    /// Order: runs after RiderController (execution order 10 against 0), so every rider event of a fixed step has been delivered
    /// when this FixedUpdate runs; that is the order the prototype's step() uses (events first, then the combo timer and the Hamon check).
    /// The UI only READS this class (properties and events) and calls its commands (StartGame, Pause, ...).
    /// Nothing here allocates per frame: texts go into <see cref="TextBuffer"/>s that the UI copies only when their version changes.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [DisallowMultipleComponent]
    public sealed class GameManager : MonoBehaviour
    {
        [Header("References (found automatically when empty)")]
        [SerializeField] private GameConfig config;
        [SerializeField] private RiderController rider;
        [SerializeField] private RiderView view;
        [SerializeField] private RiderTouchInput touch;
        [SerializeField] private RiderTestCamera cameraRig;
        [SerializeField] private RiderCameraRig cinemachineCamera;
        [SerializeField] private RiderSlowMotion slowMotion;
        [SerializeField] private WaveManager waves;
        [SerializeField] private RecoveryController recovery;
        [SerializeField] private RiderFlipAudio flipAudio;

        private readonly GameStateMachine _sm = new GameStateMachine();
        private ScoreSystem _score;
        private SaveService _save;

        private GameMode _mode = GameMode.Chill;
        private float _rideSeconds;
        private int _bestAtRunStart;
        private bool _newBest;
        private bool _suppressRespawn;
        private bool _lastLandGrab;
        private bool _wasFlipActive;
        private float _lastFlipRateMult = 1f;
        private bool _lastWipeWasDiskarsya;

        // popup (one slot, higher priority is not replaced by a lower one while it is showing)
        private float _popupTimer;
        private int _popupPriority;
        private bool _popupShown;

        // tips
        private float _tipTimer;

        // status line
        private Str _lastStatus = Str.None;
        private float _lastHintTime = -1000f;
        private readonly TextBuffer _goalScratch = new TextBuffer(96);
        private int _goalBuiltVersion = -1;
        private GameMode _goalBuiltMode = GameMode.Chill;

        private QualityChoice _appliedQuality = (QualityChoice)255;
        private bool _subscribed;

        // ------------------------------------------------------------------ what the UI reads
        public GameConfig Config { get { return config; } }
        public RiderController Rider { get { return rider; } }
        public RiderTouchInput Touch { get { return touch; } }
        public ScoreSystem Score { get { return _score; } }
        public SaveData SaveData { get { return _save.Data; } }
        public GameSettings Settings { get { return _save.Data.settings; } }
        public GameState State { get { return _sm.State; } }
        public GameMode Mode { get { return _mode; } }
        /// <summary>The mode the main menu highlights: the last one played (saved).</summary>
        public GameMode LastMode { get { return _save.Data.LastMode; } }
        /// <summary>The main menu is open on top of a paused run: it offers "Ituloy ang sakay".</summary>
        public bool RunSuspended { get { return _sm.RunSuspended; } }
        public bool IsRunning { get { return _sm.IsRunning; } }
        public float RideSeconds { get { return _rideSeconds; } }

        /// <summary>Popup text (trick names, events). Copy it into a label only when <see cref="PopupVersion"/> changes.</summary>
        public TextBuffer PopupText { get; private set; }
        public int PopupVersion { get; private set; }
        /// <summary>True while a popup should be on screen (it hides while a fall message is showing, like the prototype).</summary>
        public bool PopupVisible { get { return _popupShown; } }
        /// <summary>Remaining time of the popup, 0..1 of its length (for a fade-out).</summary>
        public float PopupLife { get { return config != null && config.popupSeconds > 0f ? Mathf.Clamp01(_popupTimer / config.popupSeconds) : 0f; } }
        public StatusTone PopupTone { get; private set; }

        /// <summary>The steady status line (fall message or guidance). Str.None = show nothing.</summary>
        public Str StatusLine { get; private set; }
        public StatusTone StatusTone { get; private set; }

        /// <summary>The first-run tip being shown (Str.None = none). Shown only while a run is going.</summary>
        public Str TipLine { get; private set; }

        /// <summary>The Hamon line (Score mode). Changes only when its text changes.</summary>
        public TextBuffer GoalText { get; private set; }
        public int GoalVersion { get; private set; }

        /// <summary>0..1 black overlay from the rider (respawn fade). 0 outside a run or during Part 5 URP underwater recovery.</summary>
        public float FadeAlpha
        {
            get
            {
                if (!_sm.IsRunning || rider == null) return 0f;
                if (recovery != null && recovery.IsRecovering) return 0f;
                return rider.ScreenFade;
            }
        }

        /// <summary>This run beat the best score that was saved when it started (valid on the game over screen).</summary>
        public bool NewBest { get { return _newBest; } }
        public int BestAtRunStart { get { return _bestAtRunStart; } }

        public event Action<GameState, GameState> StateChanged;
        /// <summary>A line was shown that should be spoken (AI-generated clips only; key is null when no clip exists yet). See Loc.VoiceKey.</summary>
        public event Action<VoiceCue> VoiceRequested;
        public event Action SettingsChanged;
        public event Action ComboBanked;
        public event Action GoalCompleted;
        public event Action<bool> GameEnded;

        // ------------------------------------------------------------------ lifecycle
        private void Awake()
        {
            if (config == null) config = GameConfig.CreateDefault();
            if (rider == null) rider = Find<RiderController>();
            if (view == null) view = Find<RiderView>();
            if (touch == null) touch = Find<RiderTouchInput>();
            if (cameraRig == null) cameraRig = Find<RiderTestCamera>();
            if (cinemachineCamera == null) cinemachineCamera = Find<RiderCameraRig>();
            if (slowMotion == null) slowMotion = Find<RiderSlowMotion>();
            if (waves == null) waves = Find<WaveManager>();
            if (recovery == null) recovery = Find<RecoveryController>();
            if (recovery != null) recovery.MarkDrivenByGameManager();
            if (flipAudio == null) flipAudio = Find<RiderFlipAudio>();
            if (flipAudio == null) flipAudio = gameObject.AddComponent<RiderFlipAudio>();

            PopupText = new TextBuffer(96);
            GoalText = new TextBuffer(96);

            _score = new ScoreSystem(config.score);
            _score.BestChanged += OnBestChanged;
            _score.Banked += OnBanked;
            _score.GoalCompleted += OnGoalCompleted;

            _save = new SaveService(new SaveStore(SaveStore.DefaultPath(Application.persistentDataPath)));
            _save.MinInterval = config.saveMinInterval;
            _save.Load();
            if (_save.LoadStatus == DecodeStatus.Corrupt) Debug.LogWarning("[AlonRider] The save file was damaged and was moved aside. Starting with defaults.");
            if (_save.LastError != null) Debug.LogWarning("[AlonRider] Save: " + _save.LastError);

            _mode = _save.Data.LastMode;
            _score.SetBest(_save.Data.bestScore);
            _sm.Changed += OnStateChanged;
        }

        private void OnEnable()
        {
            Subscribe(true);
        }

        private void OnDisable()
        {
            Subscribe(false);
            FlushSave();
        }

        private void Start()
        {
            if (rider != null) rider.AutoRespawn = false;        // this class decides what a fall means
            ApplySettings();
            EnterDemo();
            if (touch != null) touch.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_score != null)
            {
                _score.BestChanged -= OnBestChanged;
                _score.Banked -= OnBanked;
                _score.GoalCompleted -= OnGoalCompleted;
            }
            if (_sm != null) _sm.Changed -= OnStateChanged;
            Haptics.Enabled = true;
        }

        private void Subscribe(bool on)
        {
            if (on == _subscribed) return;
            _subscribed = on;
            if (rider != null)
            {
                if (on)
                {
                    rider.OnTrickDetailed += OnRiderTrick;
                    rider.OnTubeStart += OnRiderTubeStart;
                    rider.OnTubeTime += OnRiderTubeTime;
                    rider.OnLandDetailed += OnRiderLand;
                    rider.OnWipeoutDetailed += OnRiderWipeoutDetailed;
                    rider.OnRespawn += OnRiderRespawn;
                    rider.OnRespawnDue += OnRiderRespawnDue;
                    rider.OnTakeoff += OnRiderTakeoff;
                }
                else
                {
                    rider.OnTrickDetailed -= OnRiderTrick;
                    rider.OnTubeStart -= OnRiderTubeStart;
                    rider.OnTubeTime -= OnRiderTubeTime;
                    rider.OnLandDetailed -= OnRiderLand;
                    rider.OnWipeoutDetailed -= OnRiderWipeoutDetailed;
                    rider.OnRespawn -= OnRiderRespawn;
                    rider.OnRespawnDue -= OnRiderRespawnDue;
                    rider.OnTakeoff -= OnRiderTakeoff;
                }
            }
            if (recovery != null)
            {
                if (on)
                {
                    recovery.OnGameOverDue += OnRecoveryGameOverDue;
                    recovery.OnWaveCaught += OnRecoveryWaveCaught;
                    recovery.OnRecoveryComplete += OnRecoveryComplete;
                }
                else
                {
                    recovery.OnGameOverDue -= OnRecoveryGameOverDue;
                    recovery.OnWaveCaught -= OnRecoveryWaveCaught;
                    recovery.OnRecoveryComplete -= OnRecoveryComplete;
                }
            }
        }

        private static T Find<T>() where T : UnityEngine.Object
        {
#if UNITY_6000_0_OR_NEWER
            return UnityEngine.Object.FindFirstObjectByType<T>();
#else
            return UnityEngine.Object.FindObjectOfType<T>();
#endif
        }

        // ------------------------------------------------------------------ per-step and per-frame
        private void FixedUpdate()
        {
            if (_sm.State != GameState.Playing || rider == null || !rider.IsReady) return;
            RiderState s = rider.State;                       // struct copy: read once
            if (s.fall != RiderFallState.Ok)
            {
                _wasFlipActive = false;
                _lastFlipRateMult = 1f;
                return;          // prototype step(): the lines below only run while riding
            }

            if (s.flipActive && (!_wasFlipActive || s.flipRateMult > _lastFlipRateMult + 0.05f))
            {
                if (flipAudio != null) flipAudio.PlayWhoosh(s.flipRateMult);
            }
            _wasFlipActive = s.flipActive;
            _lastFlipRateMult = s.flipRateMult;

            float dt = Time.fixedDeltaTime;
            _rideSeconds += dt;
            if (_mode == GameMode.Score) _score.Tick(dt, s.air);
        }

        private void Update()
        {
            HandleBackKey();

            if (_sm.IsRunning && rider != null && rider.IsReady)
            {
                float dt = Time.unscaledDeltaTime;
                if (_sm.State == GameState.Playing || _sm.State == GameState.Recovering)
                {
                    if (_popupTimer > 0f) _popupTimer -= dt;
                    if (_sm.State == GameState.Playing && _tipTimer > 0f)
                    {
                        _tipTimer -= dt;
                        if (_tipTimer <= 0f) NextTip();
                    }
                }
                RiderState s = rider.State;
                if (_sm.State == GameState.Playing) UpdateContextualTutorials(in s);
                UpdateFlipPadAndDeniedInput(in s);
                UpdateStatus(in s);
                bool catchOrUp = recovery != null && recovery.IsRecovering && recovery.Phase >= RecoveryPhase.Catch;
                _popupShown = _popupTimer > 0f && (s.fall == RiderFallState.Ok || catchOrUp);
                RefreshGoal();
                _save.Tick(Time.unscaledTimeAsDouble, !s.air);
            }
            else
            {
                if (touch != null) touch.SetFlipPadState(false, false, false);
                StatusLine = Str.None;
                _popupShown = false;
                _save.Tick(Time.unscaledTimeAsDouble, true);
            }
        }

        private void UpdateFlipPadAndDeniedInput(in RiderState s)
        {
            bool playing = _sm.State == GameState.Playing;
            bool showFlip = playing && s.fall == RiderFallState.Ok && s.air && s.big;
            if (touch != null)
            {
                touch.SetFlipPadState(showFlip, s.flipAvail, s.flipActive);
                if (touch.ConsumeFlipTooLowTap() && showFlip)
                {
                    ShowFlipTooLowFeedback();
                    return;
                }
            }

            if (showFlip && s.flipTooLow)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.fKey.wasPressedThisFrame)
                    ShowFlipTooLowFeedback();
            }
        }

        private void ShowFlipTooLowFeedback()
        {
            TextBuffer b = BeginPopup(2, StatusTone.Bad);
            if (b != null)
            {
                b.Append(Loc.Get(Str.FlipTooLow));
                PopupVersion++;
            }
            if (flipAudio != null) flipAudio.PlayDenied();
            Haptics.Pulse(HapticKind.Tick);
        }

        private void UpdateStatus(in RiderState s)
        {
            if (_sm.State != GameState.Playing && _sm.State != GameState.Recovering)
            {
                StatusLine = Str.None;
                return;
            }

            Str line;
            StatusTone tone;
            if (_sm.State == GameState.Recovering && recovery != null && recovery.IsRecovering)
            {
                switch (recovery.Phase)
                {
                    case RecoveryPhase.LeashPull:
                        line = Str.RecoveryPullHint;
                        tone = StatusTone.Normal;
                        break;
                    case RecoveryPhase.Mount:
                        line = Str.RecoveryMountHint;
                        tone = StatusTone.Normal;
                        break;
                    case RecoveryPhase.Paddle:
                        line = Settings.assist ? Str.RecoveryAutoPaddleHint : Str.RecoveryPaddleHint;
                        tone = StatusTone.Normal;
                        break;
                    case RecoveryPhase.Catch:
                        line = Str.RecoveryCaughtWave;
                        tone = StatusTone.Good;
                        break;
                    case RecoveryPhase.PopUp:
                        line = Str.RecoveryPopUp;
                        tone = StatusTone.Good;
                        break;
                    default:
                        if (_lastWipeWasDiskarsya)
                        {
                            line = Str.FallDiskarsya;
                            tone = StatusTone.Bad;
                        }
                        else
                        {
                            StatusResult recFall = StatusResolver.Resolve(_mode, s.fall, false, false, 0f, 0f);
                            line = recFall.text;
                            tone = recFall.tone;
                        }
                        break;
                }
            }
            else
            {
                if (s.fall != RiderFallState.Ok && _lastWipeWasDiskarsya)
                {
                    line = Str.FallDiskarsya;
                    tone = StatusTone.Bad;
                }
                else
                {
                    StatusResult r = StatusResolver.Resolve(_mode, s.fall, s.air, RiderSim.CanLaunch(s, rider.Config), s.rel, s.d);
                    line = r.text;
                    tone = r.tone;

                    // prototype order: fall message > popup > airborne (empty) > guidance. The popup has its own label, so the guidance just steps aside.
                    if (s.fall == RiderFallState.Ok && _popupTimer > 0f) line = Str.None;
                }
            }

            if (line != _lastStatus)
            {
                _lastStatus = line;
                if (line != Str.None) SpeakStatus(line);
            }
            StatusLine = line;
            StatusTone = tone;
        }

        /// <summary>Fall messages are always spoken (they are sent from the wipeout itself); guidance is rate limited like the prototype's hint.</summary>
        private void SpeakStatus(Str line)
        {
            if (_sm.State != GameState.Playing) return;
            float now = Time.unscaledTime;
            if (now - _lastHintTime < config.hintCooldown) return;
            _lastHintTime = now;
            Say(line);
        }

        private void RefreshGoal()
        {
            if (_mode != GameMode.Score)
            {
                if (GoalText.Length != 0) { GoalText.Clear(); GoalVersion++; }
                return;
            }
            if (_goalBuiltVersion == _score.Version && _goalBuiltMode == _mode) return;
            _goalBuiltVersion = _score.Version;
            _goalBuiltMode = _mode;
            _goalScratch.Clear();
            GoalCounters c = _score.Counters;
            HudText.AppendGoal(_goalScratch, _score.CurrentGoal, c, _score.GoalIndex + 1, _score.Round, _score.Rules);
            if (!GoalText.ContentEquals(_goalScratch))
            {
                GoalText.Clear().Append(_goalScratch);
                GoalVersion++;
            }
        }

        private void HandleBackKey()
        {
            Keyboard kb = Keyboard.current;     // Android's Back button arrives as Escape in the Input System
            if (kb == null) return;
            if (!kb.escapeKey.wasPressedThisFrame && !kb.pKey.wasPressedThisFrame) return;
            switch (_sm.State)
            {
                case GameState.Playing:
                case GameState.Recovering: Pause(); break;
                case GameState.Paused: Resume(); break;
                case GameState.MainMenu: if (_sm.RunSuspended) Resume(); break;
                case GameState.GameOver: OpenMenu(); break;
            }
        }

        // ------------------------------------------------------------------ commands (called by the UI)
        /// <summary>Starts a fresh game from the main menu, the pause menu (Ulit) or the game over screen (Ulit).</summary>
        public bool StartGame(GameMode mode)
        {
            GameState st = _sm.State;
            if (st != GameState.MainMenu && st != GameState.Paused && st != GameState.GameOver) return false;

            _mode = mode;
            _save.Data.LastMode = mode;
            _save.MarkDirty();

            if (mode == GameMode.Score) _score.NewGame();
            _bestAtRunStart = _score.Best;
            _newBest = false;
            _rideSeconds = 0f;
            _wasFlipActive = false;
            _lastFlipRateMult = 1f;
            _lastWipeWasDiskarsya = false;
            ClearPopup();
            _lastStatus = Str.None;
            _lastHintTime = -1000f;
            _goalBuiltVersion = -1;

            if (touch != null) touch.SetFlipPadState(false, false, false);
            if (recovery != null) recovery.CancelRecoveryImmediate();

            if (rider != null)
            {
                rider.AutoRespawn = false;
                rider.Assist = Settings.assist;
                _suppressRespawn = true;
                rider.StartRun(mode == GameMode.Chill ? RiderStyle.Chill : RiderStyle.Score);
                _suppressRespawn = false;
            }

            NextTip();
            if (!_sm.TryGo(GameState.Playing)) return false;
            SetPaused(false);
            if (touch != null) touch.SetActive(true);
            FlushSave();
            return true;
        }

        public bool Restart()
        {
            return StartGame(_mode);
        }

        public void Pause()
        {
            if (!_sm.Pause()) return;
            SetPaused(true);
            if (touch != null) touch.SetActive(false);
            FlushSave();
        }

        public void Resume()
        {
            if (!_sm.Resume()) return;
            SetPaused(false);
            if (touch != null) touch.SetActive(true);
        }

        /// <summary>"Palit mode": back to the main menu. From the pause menu the run stays frozen behind it ("Ituloy ang sakay").</summary>
        public void OpenMenu()
        {
            GameState from = _sm.State;
            if (from != GameState.Paused && from != GameState.GameOver) return;
            if (!_sm.TryGo(GameState.MainMenu)) return;
            if (from == GameState.GameOver)
            {
                SetPaused(false);
                EnterDemo();
            }
            if (touch != null) touch.SetActive(false);
        }

        private void EnterDemo()
        {
            if (recovery != null) recovery.CancelRecoveryImmediate();
            if (touch != null) touch.SetFlipPadState(false, false, false);
            _wasFlipActive = false;
            _lastFlipRateMult = 1f;
            _lastWipeWasDiskarsya = false;
            if (rider == null) return;
            ClearPopup();
            _suppressRespawn = true;
            rider.Mode = RiderRunMode.Demo;       // the autopilot rides behind the menu
            _suppressRespawn = false;
        }

        private void SetPaused(bool paused)
        {
            if (slowMotion != null) slowMotion.Paused = paused;
            else Time.timeScale = paused ? 0f : 1f;
        }

        // ------------------------------------------------------------------ settings (pause menu & HUD)
        public void SetCamera(int index) { Settings.camera = index; CommitSettings(); }
        public void CycleCamera() { SetCamera((Settings.camera + 1) % GameSettings.CameraCount); }
        public void SetAssist(bool on) { Settings.assist = on; CommitSettings(); }
        public void SetSensitivity(float value) { Settings.sensitivity = value; CommitSettings(); }
        public void SetHaptics(bool on) { Settings.haptics = on; CommitSettings(); }
        public void SetQuality(QualityChoice q) { Settings.QualityChoice = q; CommitSettings(); }
        public void SetStance(Stance s) { Settings.Stance = s; CommitSettings(); }
        public void SetSound(bool on) { Settings.soundOn = on; CommitSettings(); }
        public void SetMusic(bool on) { Settings.musicOn = on; CommitSettings(); }
        public void SetReduceMotion(bool on) { Settings.reduceMotion = on; CommitSettings(); }

        private void CommitSettings()
        {
            Settings.Sanitize();
            ApplySettings();
            _save.MarkDirty();
            if (SettingsChanged != null) SettingsChanged();
        }

        private void ApplySettings()
        {
            GameSettings s = Settings;
            if (rider != null) rider.Assist = s.assist;
            if (touch != null) touch.SensitivityScale = s.sensitivity;
            Haptics.Enabled = s.haptics;
            if (cameraRig != null) cameraRig.Mode = s.camera;
            if (cinemachineCamera != null)
            {
                cinemachineCamera.Mode = s.camera;
                cinemachineCamera.ReduceMotion = s.reduceMotion;
            }
            if (slowMotion != null) slowMotion.ReduceMotion = s.reduceMotion;
            if (view != null) view.Goofy = s.Stance == Stance.Goofy;
            AudioListener.volume = s.soundOn ? 1f : 0f;

            QualityChoice q = s.QualityChoice;
            if (q != _appliedQuality && QualityTierManager.HasInstance)
            {
                _appliedQuality = q;
                QualityTier tier;
                switch (q)
                {
                    case QualityChoice.Low: tier = QualityTier.Low; break;
                    case QualityChoice.Medium: tier = QualityTier.Medium; break;
                    case QualityChoice.High: tier = QualityTier.High; break;
                    default: tier = QualityTierManager.Config != null ? QualityTierManager.Config.AutoDetect() : QualityTierManager.Current; break;
                }
                QualityTierManager.SetTier(tier, false);     // our own save file keeps the choice
            }
        }

        // ------------------------------------------------------------------ save
        public void FlushSave()
        {
            if (_save != null) _save.Flush(Time.unscaledTimeAsDouble);
        }

        private void OnApplicationPause(bool pause)
        {
            if (!pause) return;
            FlushSave();
#if !UNITY_EDITOR
            if (config != null && config.autoPauseOnFocusLoss) Pause();
#endif
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus) return;
            FlushSave();
#if !UNITY_EDITOR
            if (config != null && config.autoPauseOnFocusLoss) Pause();
#endif
        }

        private void OnApplicationQuit()
        {
            FlushSave();
        }

        // ------------------------------------------------------------------ state machine
        private void OnStateChanged(GameState from, GameState to)
        {
            if (StateChanged != null) StateChanged(from, to);
        }

        private void OnBestChanged(int best)
        {
            if (best > _save.Data.bestScore)
            {
                _save.Data.bestScore = Mathf.Min(best, SaveData.MaxBest);
                _save.MarkDirty();
            }
            if (best > _bestAtRunStart && _mode == GameMode.Score) _newBest = true;
        }

        // ------------------------------------------------------------------ score events
        private void OnBanked(int points)
        {
            TextBuffer b = BeginPopup(1, StatusTone.Good);
            if (b != null) { b.Append(Loc.Get(Str.PopupCombo)).Append(" +").AppendGrouped(points); PopupVersion++; }
            Haptics.Pulse(HapticKind.Light);
            ComboBanked?.Invoke();
        }

        private void OnGoalCompleted(int bonus)
        {
            TextBuffer b = BeginPopup(2, StatusTone.Good);
            if (b != null) { b.Append(Loc.Get(Str.PopupGoalDone)).Append(" +").AppendGrouped(bonus); PopupVersion++; }
            Say(Str.PopupGoalDone);
            Haptics.Pulse(HapticKind.Medium);
            GoalCompleted?.Invoke();
        }

        // ------------------------------------------------------------------ rider events
        private bool Playing { get { return _sm.State == GameState.Playing; } }

        private void OnRiderTrick(RiderEvent e)
        {
            if (!Playing) return;
            var kind = (TrickKind)e.b;
            bool isBackflip = kind == TrickKind.Backflip;
            int spins = isBackflip ? Mathf.Max(0, Mathf.RoundToInt(e.f1)) : (kind == TrickKind.Air ? Mathf.Max(0, (int)(e.f0 + 0.5f)) : 0);
            bool grab = isBackflip ? ((e.c & 1) != 0 || _lastLandGrab) : (kind == TrickKind.Air && _lastLandGrab);

            int points = 0, mult = 1;
            if (_mode == GameMode.Score)
            {
                points = _score.Trick(e.a, e.scoreMultiplier);
                mult = _score.Multiplier;
                if (isBackflip) _score.LandedBackflip();
            }

            // Chill: the name still pops up, nothing is counted
            TextBuffer b = BeginPopup(isBackflip ? 2 : 1, isBackflip ? StatusTone.Good : StatusTone.Normal);
            if (b != null)
            {
                HudText.AppendTrickName(b, kind, spins, grab, e.f0);
                if (_mode == GameMode.Score)
                {
                    b.Append(" +").AppendGrouped(points);
                    if (mult > 1) b.Append(" x").Append(mult);
                }
                PopupVersion++;
            }

            if (isBackflip && flipAudio != null) flipAudio.PlayCleanSlap();

            Str id = TrickStr(kind);
            // the prototype's "spin" clip belongs to a spinning air only; a plain air has no clip yet
            VoiceCue cue = MakeCue(id);
            if ((kind == TrickKind.Air && spins == 0) || isBackflip) cue.key = null;
            RaiseVoice(cue);
            Haptics.Play(isBackflip ? HapticPattern.BackflipClean : (kind == TrickKind.Air ? HapticPattern.LandingBig : HapticPattern.TrickClean));
        }

        private static Str TrickStr(TrickKind kind)
        {
            switch (kind)
            {
                case TrickKind.BottomTurn: return Str.TrickBottomTurn;
                case TrickKind.TopTurn: return Str.TrickTopTurn;
                case TrickKind.Snap: return Str.TrickSnap;
                case TrickKind.Cutback: return Str.TrickCutback;
                case TrickKind.MiniGrab: return Str.TrickMiniGrab;
                case TrickKind.Air: return Str.TrickAir;
                case TrickKind.Backflip: return Str.TrickBackflip;
                default: return Str.TrickTube;
            }
        }

        private void OnRiderTubeStart()
        {
            if (!Playing) return;
            TextBuffer b = BeginPopup(1, StatusTone.Good);
            if (b != null) { b.Append(Loc.Get(Str.PopupTube)); PopupVersion++; }
            Say(Str.PopupTube);
            Haptics.Pulse(HapticKind.Light);
        }

        private void OnRiderTubeTime(float dt, float total)
        {
            if (!Playing || _mode != GameMode.Score) return;
            _score.TubeTime(dt, total, rider.LastWave.scoreMultiplier);
        }

        private void OnRiderTakeoff(bool big)
        {
            if (Playing && big) Haptics.Pulse(HapticKind.Tick);
        }

        private void OnRiderLand(RiderEvent e)
        {
            if (!Playing) return;
            var quality = (LandQuality)e.a;
            bool isFlipLand = e.c > 0;
            bool grab = (e.c == 2) || (rider.Config != null && e.f3 > rider.Config.grabTrickMin);
            _lastLandGrab = grab;     // the Air / Backflip trick event of this same step follows and needs it for its name

            if (cinemachineCamera != null)
                cinemachineCamera.TriggerLandingShake(quality, e.b == 1, isFlipLand);

            if (quality == LandQuality.Clean)
            {
                if (e.b == 1 && _mode == GameMode.Score)
                    _score.LandedBigAir(Mathf.Max(0, (int)(e.f2 + 0.5f)), grab, WaveSizeOf(rider.LastWave.waveId));
                Haptics.Play(e.b == 1 ? HapticPattern.LandingBig : HapticPattern.LandingSmall);
            }
            else if (quality == LandQuality.Sketchy)
            {
                if (isFlipLand)
                {
                    if (_mode == GameMode.Score)
                    {
                        float keep = rider.Config != null ? rider.Config.flipSketchyChainKeep : 0.5f;
                        _score.ReduceChain(keep);
                    }
                    if (flipAudio != null) flipAudio.PlaySketchyScrape();
                    TextBuffer b = BeginPopup(3, StatusTone.Bad);
                    if (b != null) { b.Append(Loc.Get(Str.PopupSketchyFlip)); PopupVersion++; }
                }
                else
                {
                    TextBuffer b = BeginPopup(3, StatusTone.Bad);
                    if (b != null) { b.Append(Loc.Get(Str.PopupSketchy)); PopupVersion++; }
                    Say(Str.PopupSketchy);
                }
                Haptics.Play(HapticPattern.LandingSketchy);
            }
        }

        private int WaveSizeOf(int waveId)
        {
            if (waves == null) return 0;
            for (int slot = 0; slot < OceanFrame.MaxWaves; slot++)
            {
                WaveInfo info;
                if (waves.TryGetWave(slot, out info) && info.id == waveId) return (int)info.size;
            }
            return 0;
        }

        private void OnRiderWipeoutDetailed(RiderFallState fall, bool isDiskarsya)
        {
            if (!Playing) return;
            _lastWipeWasDiskarsya = isDiskarsya;
            _wasFlipActive = false;
            _lastFlipRateMult = 1f;
            if (touch != null) touch.SetFlipPadState(false, false, false);

            if (_mode == GameMode.Score) _score.Wipeout();
            _sm.TryGo(GameState.Recovering);
            ClearPopup();

            if (isDiskarsya)
            {
                if (flipAudio != null) flipAudio.PlayDiskarsyaCrash();
                Say(Str.FallDiskarsya);
            }
            else
            {
                StatusResult r = StatusResolver.Resolve(_mode, fall, false, false, 0f, 0f);
                if (r.text != Str.None) Say(r.text);
            }

            if (cinemachineCamera != null)
                cinemachineCamera.TriggerWipeoutShake(isDiskarsya);

            Haptics.Play(isDiskarsya ? HapticPattern.Diskarsya : HapticPattern.Wipeout);
            FlushSave();

            if (recovery != null && recovery.enabled)
                recovery.BeginRecovery(fall, _mode == GameMode.Score && _score.IsOutOfLives, isDiskarsya);
        }

        private void OnRiderRespawnDue()
        {
            if (_sm.State == GameState.Recovering)
            {
                if (recovery != null && recovery.IsRecovering) return; // RecoveryController drives recovery cycle + Game Over after Surface
                if (_mode == GameMode.Score && _score.IsOutOfLives) { EndGame(); return; }
                rider.Respawn();                // raises OnRespawn, which moves Recovering to Playing
                return;
            }
            if (_sm.State == GameState.MainMenu) rider.Respawn();     // the demo rider keeps going behind the menu
        }

        private void OnRecoveryGameOverDue()
        {
            if (_sm.State == GameState.Recovering)
                EndGame();
        }

        private void OnRecoveryWaveCaught()
        {
            if (_sm.State != GameState.Recovering) return;
            TextBuffer b = BeginPopup(2, StatusTone.Good);
            if (b != null) { b.Append(Loc.Get(Str.RecoveryCaughtWave)); PopupVersion++; }
            Haptics.Pulse(HapticKind.Light);
        }

        private void OnRecoveryComplete()
        {
            _lastWipeWasDiskarsya = false;
            if (_sm.State == GameState.Recovering)
                _sm.TryGo(GameState.Playing);
        }

        private void OnRiderRespawn()
        {
            _lastWipeWasDiskarsya = false;
            if (_suppressRespawn) return;
            if (_sm.State == GameState.Recovering)
            {
                _sm.TryGo(GameState.Playing);
                return;
            }
            if (_sm.State == GameState.Playing && _mode == GameMode.Chill)
            {
                // Chill "lost the wave": a calm reset, not a failure
                TextBuffer b = BeginPopup(3, StatusTone.Normal);
                if (b != null) { b.Append(Loc.Get(Str.PopupBackOnWave)); PopupVersion++; }
                Say(Str.PopupBackOnWave);
            }
        }

        private void EndGame()
        {
            _score.UpdateBest();
            if (_score.Best > _bestAtRunStart) _newBest = true;
            if (!_sm.TryGo(GameState.GameOver)) return;
            SetPaused(true);
            if (touch != null) touch.SetActive(false);
            ClearPopup();
            Say(Str.GameOverMessage);
            GameEnded?.Invoke(_newBest);
            FlushSave();
        }

        // ------------------------------------------------------------------ popups, tips, voice
        private TextBuffer BeginPopup(int priority, StatusTone tone)
        {
            if (_popupTimer > 0f && priority < _popupPriority) return null;
            _popupPriority = priority;
            _popupTimer = config.popupSeconds;
            PopupTone = tone;
            PopupText.Clear();
            return PopupText;
        }

        private void ClearPopup()
        {
            _popupTimer = 0f;
            _popupPriority = 0;
            _popupShown = false;
        }

        /// <summary>Contextual triggers for step-by-step first-run tutorials (Turn -> Pump -> Jump -> Flip -> Mode).</summary>
        private void UpdateContextualTutorials(in RiderState s)
        {
            if (s.fall != RiderFallState.Ok || _save == null || rider == null) return;
            SaveData d = _save.Data;

            if (!d.HasFlag(TutorialFlags.PumpTip) && d.HasFlag(TutorialFlags.TurnTip) &&
                (Mathf.Abs(s.lean) > 0.25f || _rideSeconds >= 3.5f) && _tipTimer <= config.tipSeconds - 2.2f)
            {
                ShowOneTimeTip(TutorialFlags.PumpTip, Str.TipPump);
                return;
            }
            if (!d.HasFlag(TutorialFlags.JumpTip) && RiderSim.CanLaunch(s, rider.Config))
            {
                ShowOneTimeTip(TutorialFlags.JumpTip, Str.TipJump);
                return;
            }
            if (!d.HasFlag(TutorialFlags.FlipTip) && s.air && s.big && s.flipAvail)
            {
                ShowOneTimeTip(TutorialFlags.FlipTip, Str.TipFlip);
            }
        }

        private void ShowOneTimeTip(TutorialFlags flag, Str tip)
        {
            SaveData d = _save.Data;
            d.SetFlag(flag);
            if (flag == TutorialFlags.TurnTip || flag == TutorialFlags.JumpTip)
                d.SetFlag(TutorialFlags.Controls);
            _save.MarkDirty();
            TipLine = tip;
            _tipTimer = config.tipSeconds;
            Say(tip);
        }

        /// <summary>Shows the next tip that was never shown (Turn -> Pump -> Jump -> Mode) and remembers it in the save.</summary>
        private void NextTip()
        {
            TipLine = Str.None;
            _tipTimer = 0f;
            SaveData d = _save.Data;
            Str tip = Str.None;
            TutorialFlags flag = TutorialFlags.None;
            if (!d.HasFlag(TutorialFlags.TurnTip) && !d.HasFlag(TutorialFlags.Controls)) { tip = Str.TipTurn; flag = TutorialFlags.TurnTip; }
            else if (!d.HasFlag(TutorialFlags.PumpTip) && _rideSeconds >= 2.5f) { tip = Str.TipPump; flag = TutorialFlags.PumpTip; }
            else if (_mode == GameMode.Chill && !d.HasFlag(TutorialFlags.ChillTip)) { tip = Str.TipChill; flag = TutorialFlags.ChillTip; }
            else if (_mode == GameMode.Score && !d.HasFlag(TutorialFlags.ScoreTip)) { tip = Str.TipScore; flag = TutorialFlags.ScoreTip; }
            if (tip == Str.None) return;
            ShowOneTimeTip(flag, tip);
        }

        private static VoiceCue MakeCue(Str id)
        {
            VoiceCue c;
            c.key = Loc.VoiceKey(id);
            c.priority = Mathf.Max(1, Loc.VoicePriority(id));
            c.text = id;
            return c;
        }

        private void Say(Str id)
        {
            RaiseVoice(MakeCue(id));
        }

        private void RaiseVoice(VoiceCue cue)
        {
            if (VoiceRequested != null) VoiceRequested(cue);
        }
    }
}
