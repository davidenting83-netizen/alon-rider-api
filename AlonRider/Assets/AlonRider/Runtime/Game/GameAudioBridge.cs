using UnityEngine;
using AlonRider.Audio;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.Game
{
    /// <summary>
    /// Part 8 bridge in AlonRider.Game connecting gameplay, physics, waves, recovery, and UI click events
    /// to <see cref="AlonAudioManager"/> without introducing circular asmdef dependencies.
    /// Runs at execution order 15 (after GameManager 10, before AlonAudioManager 20).
    /// Zero per-frame GC allocations.
    /// </summary>
    [DefaultExecutionOrder(15)]
    [DisallowMultipleComponent]
    public sealed class GameAudioBridge : MonoBehaviour
    {
        [Header("References (auto-found if empty)")]
        [SerializeField] private AlonAudioManager audioManager;
        [SerializeField] private GameManager gameManager;
        [SerializeField] private RiderController rider;
        [SerializeField] private WaveManager waves;
        [SerializeField] private RecoveryController recovery;
        [SerializeField] private RecoveryUnderwaterFx underwaterFx;
        [SerializeField] private RiderProceduralRig proceduralRig;

        private bool _subscribed;
        private float _prevPaddlePhase;
        private bool _hasPrevPaddle;
        private float _leashPullCooldown;

        public void BindReferences(
            AlonAudioManager audioMgr,
            GameManager gm,
            RiderController riderCtrl,
            WaveManager waveMgr,
            RecoveryController recoveryCtrl,
            RecoveryUnderwaterFx uwFx,
            RiderProceduralRig rig)
        {
            audioManager = audioMgr;
            gameManager = gm;
            rider = riderCtrl;
            waves = waveMgr;
            recovery = recoveryCtrl;
            underwaterFx = uwFx;
            proceduralRig = rig;
            SyncSettings();
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void ResolveReferences()
        {
            if (audioManager == null) audioManager = Find<AlonAudioManager>();
            if (gameManager == null) gameManager = Find<GameManager>();
            if (rider == null) rider = Find<RiderController>();
            if (waves == null) waves = Find<WaveManager>();
            if (recovery == null) recovery = Find<RecoveryController>();
            if (underwaterFx == null) underwaterFx = Find<RecoveryUnderwaterFx>();
            if (proceduralRig == null) proceduralRig = Find<RiderProceduralRig>();
        }

        private void OnEnable()
        {
            ResolveReferences();
            Subscribe(true);
            SyncSettings();
        }

        private void OnDisable()
        {
            Subscribe(false);
        }

        private void Subscribe(bool on)
        {
            if (on == _subscribed) return;
            _subscribed = on;

            if (on)
            {
                UiAudioEvents.ClickRequested += HandleUiClick;
                if (gameManager != null)
                {
                    gameManager.SettingsChanged += SyncSettings;
                    gameManager.StateChanged += HandleGameStateChanged;
                    gameManager.ComboBanked += HandleComboBanked;
                    gameManager.GoalCompleted += HandleGoalCompleted;
                    gameManager.GameEnded += HandleGameEnded;
                }
                if (rider != null)
                {
                    rider.OnTakeoff += HandleTakeoff;
                    rider.OnLandDetailed += HandleLand;
                    rider.OnTrickDetailed += HandleTrick;
                    rider.OnWipeoutDetailed += HandleWipeout;
                }
                if (recovery != null)
                {
                    recovery.OnSplash += HandleRecoverySplash;
                    recovery.PhaseChanged += HandleRecoveryPhaseChanged;
                }
                if (underwaterFx != null)
                {
                    underwaterFx.OnGaspTriggered += HandleGasp;
                }
            }
            else
            {
                UiAudioEvents.ClickRequested -= HandleUiClick;
                if (gameManager != null)
                {
                    gameManager.SettingsChanged -= SyncSettings;
                    gameManager.StateChanged -= HandleGameStateChanged;
                    gameManager.ComboBanked -= HandleComboBanked;
                    gameManager.GoalCompleted -= HandleGoalCompleted;
                    gameManager.GameEnded -= HandleGameEnded;
                }
                if (rider != null)
                {
                    rider.OnTakeoff -= HandleTakeoff;
                    rider.OnLandDetailed -= HandleLand;
                    rider.OnTrickDetailed -= HandleTrick;
                    rider.OnWipeoutDetailed -= HandleWipeout;
                }
                if (recovery != null)
                {
                    recovery.OnSplash -= HandleRecoverySplash;
                    recovery.PhaseChanged -= HandleRecoveryPhaseChanged;
                }
                if (underwaterFx != null)
                {
                    underwaterFx.OnGaspTriggered -= HandleGasp;
                }
            }
        }

        private void Update()
        {
            if (audioManager == null) return;

            // Environment snapshot: Paused > Underwater > AboveWater
            bool paused = gameManager != null && (gameManager.State == GameState.Paused || gameManager.State == GameState.GameOver);
            float uwWeight = underwaterFx != null ? underwaterFx.UnderwaterWeight : (recovery != null && recovery.Phase == RecoveryPhase.Underwater ? 1f : 0f);
            audioManager.SetUnderwaterBlend(uwWeight);

            if (paused) audioManager.SetEnvironmentState(AudioEnvironmentState.Paused);
            else if (uwWeight > 0.45f || (recovery != null && recovery.Phase == RecoveryPhase.Underwater)) audioManager.SetEnvironmentState(AudioEnvironmentState.Underwater);
            else audioManager.SetEnvironmentState(AudioEnvironmentState.AboveWater);

            // Wave roar & board carve spray modulation
            int waveSizeIdx = 1;
            float waveAmp = 0.5f;
            float waveDist = 20f;
            if (waves != null && (waves.TryGetCurrentWave(out WaveInfo w) || waves.TryGetUpcomingWave(out w)))
            {
                if (w.valid)
                {
                    waveSizeIdx = (int)w.size;
                    waveAmp = w.amplitude;
                    waveDist = w.distanceFromCrest;
                }
            }

            float spd = 0f;
            float absLean = 0f;
            float tubeDepth = 0f;
            bool air = false;
            if (rider != null && rider.IsReady)
            {
                RiderState s = rider.State;
                float waveSpd = rider.LastWave.valid ? rider.LastWave.speed : 0f;
                float vz = s.w + s.carry * waveSpd;
                spd = Mathf.Sqrt(s.u * s.u + vz * vz);
                absLean = Mathf.Abs(s.lean);
                tubeDepth = s.tubeV;
                air = s.air;
            }

            bool recovering = recovery != null && recovery.IsRecovering;
            audioManager.UpdateRideMix(waveSizeIdx, waveAmp, waveDist, spd, absLean, tubeDepth, air, recovering);

            // Recovery paddle & leash pull rhythm SFX
            if (recovering && !paused)
            {
                if (recovery.Phase == RecoveryPhase.Paddle && proceduralRig != null)
                {
                    float p = proceduralRig.PaddleStrokePhase;
                    if (_hasPrevPaddle)
                    {
                        float ps = Mathf.Sin(_prevPaddlePhase);
                        float cs = Mathf.Sin(p);
                        if ((ps >= 0f && cs < 0f) || (ps <= 0f && cs > 0f))
                            audioManager.PlayPaddleStroke();
                    }
                    _prevPaddlePhase = p;
                    _hasPrevPaddle = true;
                }
                else
                {
                    _hasPrevPaddle = false;
                }

                if (recovery.Phase == RecoveryPhase.LeashPull)
                {
                    _leashPullCooldown -= Time.unscaledDeltaTime;
                    if (_leashPullCooldown <= 0f)
                    {
                        _leashPullCooldown = recovery.TapSpeedBoostActive ? 0.32f : 0.62f;
                        audioManager.PlayLeashPull();
                    }
                }
                else
                {
                    _leashPullCooldown = 0f;
                }
            }
            else
            {
                _hasPrevPaddle = false;
                _leashPullCooldown = 0f;
            }
        }

        private void SyncSettings()
        {
            if (audioManager == null || gameManager == null) return;
            GameSettings s = gameManager.Settings;
            audioManager.SetSoundEnabled(s.soundOn);
            audioManager.SetChillMusicState(gameManager.Mode == GameMode.Chill && gameManager.State != GameState.MainMenu, s.musicOn);
        }

        private void HandleGameStateChanged(GameState from, GameState to) { SyncSettings(); }
        private void HandleUiClick() { audioManager?.PlayUiClick(); }
        private void HandleComboBanked() { audioManager?.PlayComboBank(); }
        private void HandleGoalCompleted() { audioManager?.PlayGoalComplete(); }
        private void HandleGameEnded(bool newBest)
        {
            if (audioManager == null) return;
            if (newBest) audioManager.PlayNewBest();
            else audioManager.PlayGameOver();
        }

        private void HandleTakeoff(bool big) { audioManager?.PlayTakeoff(big); }
        private void HandleLand(RiderEvent e)
        {
            var q = (LandQuality)e.a;
            if (q != LandQuality.Slam) audioManager?.PlayLanding(q == LandQuality.Clean, e.b == 1);
        }
        private void HandleTrick(RiderEvent e)
        {
            if ((TrickKind)e.b != TrickKind.Backflip) audioManager?.PlayTrickChime();
        }
        private void HandleWipeout(RiderFallState fall, bool diskarsya)
        {
            if (!diskarsya) audioManager?.PlaySplash(fall == RiderFallState.Slam ? 0.95f : 0.72f);
        }
        private void HandleRecoverySplash(Vector3 pos, float strength) { audioManager?.PlaySplash(strength); }
        private void HandleRecoveryPhaseChanged(RecoveryPhase prev, RecoveryPhase cur)
        {
            if (cur == RecoveryPhase.Catch) audioManager?.PlaySplash(0.65f);
        }
        private void HandleGasp() { audioManager?.PlayGasp(); }

        private static T Find<T>() where T : Object
        {
#if UNITY_6000_0_OR_NEWER
            return FindFirstObjectByType<T>();
#else
            return FindObjectOfType<T>();
#endif
        }
    }
}
