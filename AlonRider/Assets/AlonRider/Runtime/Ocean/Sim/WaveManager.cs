using System;
using Unity.Mathematics;
using UnityEngine;
using URandom = Unity.Mathematics.Random;

namespace AlonRider.Ocean
{
    /// <summary>Read-only description of one active wave for gameplay / UI / gizmos.</summary>
    public struct WaveInfo
    {
        public bool valid;
        public int slot;
        public int id;
        public WaveSizeClass size;
        public float crestZ;
        public float peelX;
        public float amplitude;
        public float height;
        public float speed;
        public float peelSpeed;
        public float uShift;
        public bool tubeCapable;
        public float scoreMultiplier;
        /// <summary>focusZ - crest line Z at the focus X. About 2..3 = in the pocket. d &gt; 0: focus is on the face side. d &lt; 0: behind the crest.</summary>
        public float distanceFromCrest;
    }

    /// <summary>
    /// Owns the wave train: a pool of up to 3 waves, their sizes, spacing, peel lines, spawning/recycling and the
    /// "current wave" selector. Advances in FixedUpdate (90 Hz) and publishes three OceanFrames
    /// (Physics, Prev, Render) through <see cref="OceanSurface"/>.
    /// Runs before everything else so the rider's FixedUpdate always sees the water already stepped.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WaveManager : MonoBehaviour
    {
        private struct WaveState
        {
            public bool active;
            public int id;
            public WaveSizeClass size;
            public float z, peel, amp, age, speed, peelSpeed, uShift, height, front, back, lean, scoreMult;
            public bool tube;
        }

        private const int MaxWaves = OceanFrame.MaxWaves;

        [SerializeField, Tooltip("Global ocean constants (swells, bend, solver...).")]
        private OceanConfig ocean;

        [SerializeField, Tooltip("Spacing, set patterns, pool and selector rules.")]
        private WaveSpawnConfig spawn;

        [SerializeField, Tooltip("What the waves are arranged around: the rider (later) or the free-fly camera. Defaults to the main camera.")]
        private Transform focus;

        [SerializeField, Tooltip("Place the first waves immediately in Start.")]
        private bool prewarmOnStart = true;

        private readonly WaveState[] _w = new WaveState[MaxWaves];
        private readonly bool[] _justSpawned = new bool[MaxWaves];

        private OceanFrame _phys, _prev, _render;
        private WaveScheduler _scheduler;
        private PlannedWave _planned;
        private bool _hasPlanned;
        private URandom _rng;
        private double _time;
        private int _nextId = 1;
        private int _currentSlot = -1, _currentId = -1, _upcomingSlot = -1;
        private int _oceanRevision = -1;
        private float _fx, _fz;
        private bool _firstSpawnDone;
        private bool _initialised;

        public event Action<int> WaveSpawned;
        public event Action<int> WaveRecycled;
        /// <summary>Slot of the new current wave, or -1 when none is rideable.</summary>
        public event Action<int> CurrentWaveChanged;

        public OceanConfig Ocean { get { return ocean; } }
        public WaveSpawnConfig Spawn { get { return spawn; } }
        public OceanFrame PhysicsFrame { get { return _phys; } }
        public OceanFrame RenderFrame { get { return _render; } }
        public int CurrentSlot { get { return _currentSlot; } }
        public int UpcomingSlot { get { return _upcomingSlot; } }
        public int SlotCount { get { return MaxWaves; } }

        public Transform Focus
        {
            get { return focus; }
            set { focus = value; }
        }

        public int ActiveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxWaves; i++) if (_w[i].active) n++;
                return n;
            }
        }

        // ------------------------------------------------------------------ lifecycle
        private void Awake()
        {
            if (ocean == null || spawn == null || spawn.small == null || spawn.medium == null || spawn.large == null)
            {
                Debug.LogError("[WaveManager] Assign OceanConfig and a WaveSpawnConfig that references Small/Medium/Large size configs.", this);
                enabled = false;
                return;
            }

            _phys = new OceanFrame();
            _prev = new OceanFrame();
            _render = new OceanFrame();
            WriteStaticAll();

            uint seed = spawn.seed != 0 ? (uint)spawn.seed : (uint)(Environment.TickCount | 1);
            _scheduler = new WaveScheduler(spawn, seed);
            _rng = new URandom((seed * 2654435761u) | 1u);

            if (focus == null && Camera.main != null) focus = Camera.main.transform;

            OceanSurface.Bind(_phys, _render);
            _initialised = true;
        }

        private void Start()
        {
            if (_initialised && prewarmOnStart) ResetWaves();
        }

        private void OnDestroy()
        {
            if (_phys != null) OceanSurface.Unbind(_phys);
            if (_phys != null) _phys.Dispose();
            if (_prev != null) _prev.Dispose();
            if (_render != null) _render.Dispose();
            _phys = _prev = _render = null;
            _initialised = false;
        }

        private void FixedUpdate()
        {
            if (!_initialised) return;
            Tick(Time.fixedDeltaTime);
        }

        private void Update()
        {
            if (!_initialised) return;
            float dt = Time.fixedDeltaTime;
            float alpha = dt > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / dt) : 1f;
            OceanFrame.Lerp(_prev, _phys, alpha, _render);
        }

        /// <summary>Clears all waves and lays out a fresh train around the focus.</summary>
        [ContextMenu("Reset Waves")]
        public void ResetWaves()
        {
            if (!_initialised) return;
            for (int i = 0; i < MaxWaves; i++) { _w[i] = default; _justSpawned[i] = false; }
            _currentSlot = -1;
            _currentId = -1;
            _upcomingSlot = -1;
            _hasPlanned = false;
            _firstSpawnDone = false;
            CacheFocus();
            SpawnLoop(true);
            UpdateSelection();
            WritePhysicsFrame();
            _prev.CopyFrom(_phys);
            OceanFrame.Lerp(_prev, _phys, 1f, _render);
            for (int i = 0; i < MaxWaves; i++) _justSpawned[i] = false;
        }

        // ------------------------------------------------------------------ simulation step
        private void Tick(float dt)
        {
            if (ocean.Revision != _oceanRevision) WriteStaticAll();

            _prev.CopyFrom(_phys);
            _time += dt;
            CacheFocus();

            // 1. move waves
            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_w[i].active) continue;
                _w[i].age += dt;
                _w[i].z += _w[i].speed * dt;
            }
            EnforceSeparation();

            // 2. peel, fade, recycle
            float wobble = ocean.peelWobbleAmplitude * math.sin((float)_time * ocean.peelWobbleFrequency);
            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_w[i].active) continue;

                float d = _fz - (_w[i].z + OceanSurface.Bend(_phys, _fx + _w[i].uShift));
                if (spawn.peelFollowsFocus && d > spawn.peelReleaseDistance)
                    _w[i].peel = Mathf.MoveTowards(_w[i].peel, _fx + ocean.peelStartOffset, spawn.peelFollowMaxSpeed * dt);
                else
                    _w[i].peel += (_w[i].peelSpeed + wobble) * dt;

                float distAhead = _w[i].z - _fz;
                if (distAhead >= spawn.recycleDistance || -distAhead > spawn.spawnDistance * 1.5f)
                {
                    Deactivate(i);
                    continue;
                }
                float fadeIn = spawn.fadeInSeconds > 0f ? math.smoothstep(0f, 1f, _w[i].age / spawn.fadeInSeconds) : 1f;
                float fadeOut = 1f - math.smoothstep(spawn.recycleDistance - spawn.recycleFadeDistance, spawn.recycleDistance, distAhead);
                _w[i].amp = fadeIn * fadeOut;
            }

            // 3. spawn into free slots
            SpawnLoop(false);

            // 4. current wave (with hysteresis) + prototype peel lag rule
            UpdateSelection();

            // 5. publish
            WritePhysicsFrame();
            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_justSpawned[i]) continue;
                _prev.CopyWave(_phys, i);   // a new wave must not interpolate from an empty slot
                _justSpawned[i] = false;
            }
        }

        private void CacheFocus()
        {
            if (focus == null) return;
            Vector3 p = focus.position;
            _fx = p.x;
            _fz = p.z;
        }

        private void EnforceSeparation()
        {
            float minSep = spawn.minSeparationMeters;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < MaxWaves; i++)
                {
                    if (!_w[i].active) continue;
                    for (int j = 0; j < MaxWaves; j++)
                    {
                        if (i == j || !_w[j].active) continue;
                        if (_w[i].z < _w[j].z && _w[j].z - _w[i].z < minSep)
                            _w[i].z = _w[j].z - minSep;
                    }
                }
            }
        }

        private void Deactivate(int slot)
        {
            _w[slot].active = false;
            _w[slot].amp = 0f;
            if (WaveRecycled != null) WaveRecycled(slot);
        }

        // ------------------------------------------------------------------ spawning
        private bool TryGetRearZ(out float rearZ)
        {
            rearZ = float.MaxValue;
            bool any = false;
            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_w[i].active) continue;
                any = true;
                if (_w[i].z < rearZ) rearZ = _w[i].z;
            }
            return any;
        }

        private void SpawnLoop(bool instantFill)
        {
            for (int guard = 0; guard < MaxWaves; guard++)
            {
                int free = -1;
                for (int i = 0; i < MaxWaves; i++)
                {
                    if (!_w[i].active) { free = i; break; }
                }
                if (free < 0) return;

                if (!_hasPlanned)
                {
                    _planned = _scheduler.Next();
                    _hasPlanned = true;
                    if (!_firstSpawnDone && spawn.forceFirstWaveSize) _planned.size = spawn.firstWaveSize;
                }

                WaveSizeConfig cfg = spawn.GetSize(_planned.size);
                if (cfg == null) return;
                float speed = ocean.waveSpeed * cfg.speedScale;

                float rearZ;
                bool hasRear = TryGetRearZ(out rearZ);
                bool initial = !_firstSpawnDone;
                float z;
                if (initial)
                {
                    z = _fz - spawn.firstWaveDistance;
                }
                else if (!hasRear)
                {
                    z = _fz - spawn.spawnDistance;
                }
                else
                {
                    z = rearZ - _planned.gapSeconds * speed;
                    if (z < _fz - spawn.spawnDistance) return;   // not needed yet: it would be beyond the spawn horizon
                }

                Spawn(free, z, cfg, speed, instantFill || initial);
                _hasPlanned = false;
                _firstSpawnDone = true;
            }
        }

        private void Spawn(int slot, float z, WaveSizeConfig cfg, float speed, bool instant)
        {
            _w[slot] = new WaveState
            {
                active = true,
                id = _nextId++,
                size = _planned.size,
                z = z,
                peel = _fx + ocean.peelStartOffset,
                amp = instant ? 1f : 0f,
                age = instant ? spawn.fadeInSeconds : 0f,
                speed = speed,
                peelSpeed = cfg.peelSpeed,
                uShift = spawn.crestShiftRange > 0f ? (_rng.NextFloat() * 2f - 1f) * spawn.crestShiftRange : 0f,
                height = cfg.PickHeight(_rng.NextFloat()),
                front = cfg.frontWidth,
                back = cfg.backWidth,
                lean = cfg.lean,
                scoreMult = cfg.scoreMultiplier,
                tube = cfg.tubeCapable
            };
            _justSpawned[slot] = true;
            if (WaveSpawned != null) WaveSpawned(slot);
        }

        // ------------------------------------------------------------------ selector
        private float RelativeD(int slot)
        {
            return _fz - (_w[slot].z + OceanSurface.Bend(_phys, _fx + _w[slot].uShift));
        }

        private void UpdateSelection()
        {
            float back = spawn.rideWindowBack;
            float front = spawn.rideWindowFront;
            float hyst = spawn.selectHysteresis;
            float pocket = spawn.pocketDistance;
            float minAmp = spawn.selectMinAmplitude;

            // Is the current wave still acceptable (window widened by the hysteresis)?
            bool keepCurrent = false;
            float currentScore = float.MaxValue;
            if (_currentSlot >= 0 && _w[_currentSlot].active && _w[_currentSlot].id == _currentId)
            {
                float dc = RelativeD(_currentSlot);
                keepCurrent = dc >= -back - hyst && dc <= front + hyst;
                currentScore = math.abs(dc - pocket);
            }

            int best = -1;
            float bestScore = float.MaxValue;
            int upcoming = -1;
            float upcomingD = float.MaxValue;
            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_w[i].active || _w[i].amp < minAmp) continue;
                float d = RelativeD(i);
                if (d >= -back && d <= front)
                {
                    float score = math.abs(d - pocket);
                    if (score < bestScore) { bestScore = score; best = i; }
                }
                else if (d > front && d < upcomingD)
                {
                    upcomingD = d;
                    upcoming = i;
                }
            }
            _upcomingSlot = upcoming;

            int next;
            if (keepCurrent)
            {
                next = _currentSlot;
                if (best >= 0 && best != _currentSlot && bestScore + hyst < currentScore) next = best;
            }
            else
            {
                next = best;
            }

            int nextId = next >= 0 ? _w[next].id : -1;
            if (next != _currentSlot || nextId != _currentId)
            {
                _currentSlot = next;
                _currentId = nextId;
                if (CurrentWaveChanged != null) CurrentWaveChanged(next);
            }

            // Prototype: if (P.x - sim.peel > 42) sim.peel = P.x - 42   (applies to the wave being ridden)
            if (_currentSlot >= 0 && _fx - _w[_currentSlot].peel > ocean.peelMaxLag)
                _w[_currentSlot].peel = _fx - ocean.peelMaxLag;
        }

        // ------------------------------------------------------------------ publish
        private void WritePhysicsFrame()
        {
            _phys.SetTime((float)_time);
            for (int i = 0; i < MaxWaves; i++)
            {
                if (_w[i].active)
                    _phys.SetWave(i, _w[i].z, _w[i].peel, _w[i].amp, _w[i].uShift, _w[i].height, _w[i].front, _w[i].back, _w[i].lean);
                else
                    _phys.ClearWave(i);
            }
        }

        private void WriteStaticAll()
        {
            _phys.WriteStatic(ocean);
            _prev.WriteStatic(ocean);
            _render.WriteStatic(ocean);
            _oceanRevision = ocean.Revision;
        }

        // ------------------------------------------------------------------ queries
        public bool TryGetWave(int slot, out WaveInfo info)
        {
            info = default;
            if (!_initialised || slot < 0 || slot >= MaxWaves || !_w[slot].active) return false;
            info.valid = true;
            info.slot = slot;
            info.id = _w[slot].id;
            info.size = _w[slot].size;
            info.crestZ = _w[slot].z;
            info.peelX = _w[slot].peel;
            info.amplitude = _w[slot].amp;
            info.height = _w[slot].height;
            info.speed = _w[slot].speed;
            info.peelSpeed = _w[slot].peelSpeed;
            info.uShift = _w[slot].uShift;
            info.tubeCapable = _w[slot].tube;
            info.scoreMultiplier = _w[slot].scoreMult;
            info.distanceFromCrest = RelativeD(slot);
            return true;
        }

        public bool TryGetCurrentWave(out WaveInfo info)
        {
            return TryGetWave(_currentSlot, out info);
        }

        public bool TryGetUpcomingWave(out WaveInfo info)
        {
            return TryGetWave(_upcomingSlot, out info);
        }

        /// <summary>
        /// Part 2: puts the focus (the rider) on the face of a wave. Sets that wave's peel line to focusX - peelBehind
        /// (prototype reset(): sim.peel = P.x - 14) and returns the focus Z that is distanceFromCrest metres in front of the
        /// crest line at focusX. The caller then moves the focus transform to (focusX, focusZ).
        /// </summary>
        public bool TryPlaceFocusOnWave(int slot, float focusX, float distanceFromCrest, float peelBehind, out float focusZ)
        {
            focusZ = 0f;
            if (!_initialised || slot < 0 || slot >= MaxWaves || !_w[slot].active) return false;
            focusZ = _w[slot].z + OceanSurface.Bend(_phys, focusX + _w[slot].uShift) + distanceFromCrest;
            _w[slot].peel = focusX - peelBehind;
            _fx = focusX;
            _fz = focusZ;
            UpdateSelection();
            WritePhysicsFrame();
            _prev.CopyWave(_phys, slot);   // the peel jumped: do not interpolate it for one frame
            return true;
        }

        /// <summary>Crest line Z (parameter space) of a wave at parameter X, i.e. the line d = 0.</summary>
        public float GetCrestZ(int slot, float x)
        {
            if (!_initialised || slot < 0 || slot >= MaxWaves || !_w[slot].active) return 0f;
            return _w[slot].z + OceanSurface.Bend(_phys, x + _w[slot].uShift);
        }

        /// <summary>
        /// Part 5 helper: ensures a real wave is approaching within maxWaitDist behind the recovering surfer
        /// while obeying minSeparationMeters behind any wave ahead, so recovery catches cleanly within ~12s.
        /// Returns the slot of the incoming wave or -1.
        /// </summary>
        public int EnsureIncomingRecoveryWave(float focusX, float focusZ, float maxWaitDist, float minAmp)
        {
            if (!_initialised) return -1;

            int bestSlot = -1;
            float bestDistBehind = float.MaxValue;
            float nearestAheadZ = float.MaxValue;

            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_w[i].active) continue;
                float crest = _w[i].z + OceanSurface.Bend(_phys, focusX + _w[i].uShift);
                float distBehind = focusZ - crest; // positive = wave is behind rider approaching (+Z)
                if (distBehind >= -2f)
                {
                    if (distBehind < bestDistBehind)
                    {
                        bestDistBehind = distBehind;
                        bestSlot = i;
                    }
                }
                else
                {
                    if (_w[i].z < nearestAheadZ) nearestAheadZ = _w[i].z;
                }
            }

            float minSep = spawn != null ? spawn.minSeparationMeters : 60f;
            float maxAllowedZ = nearestAheadZ < float.MaxValue ? (nearestAheadZ - minSep) : float.MaxValue;

            if (bestSlot >= 0)
            {
                // If an approaching wave is already reasonably close (or can be smoothly nudged closer outside view/fade), ensure it's catchable
                float targetCrestZ = focusZ - maxWaitDist;
                float curCrestZ = _w[bestSlot].z + OceanSurface.Bend(_phys, focusX + _w[bestSlot].uShift);
                if (bestDistBehind > maxWaitDist && _w[bestSlot].amp < 0.75f)
                {
                    float shift = targetCrestZ - curCrestZ;
                    float candZ = Mathf.Min(_w[bestSlot].z + shift, maxAllowedZ);
                    if (candZ > _w[bestSlot].z)
                    {
                        _w[bestSlot].z = candZ;
                        _w[bestSlot].peel = focusX - 14f;
                        _w[bestSlot].amp = Mathf.Max(_w[bestSlot].amp, minAmp);
                        WritePhysicsFrame();
                        _prev.CopyWave(_phys, bestSlot);
                    }
                }
                else if (_w[bestSlot].amp < minAmp)
                {
                    _w[bestSlot].amp = minAmp;
                }
                return bestSlot;
            }

            // No wave behind rider yet: spawn next planned wave at maxWaitDist behind (clamped by minSep)
            int freeSlot = -1;
            for (int i = 0; i < MaxWaves; i++)
            {
                if (!_w[i].active) { freeSlot = i; break; }
            }
            if (freeSlot < 0) return -1;

            if (!_hasPlanned)
            {
                _planned = _scheduler.Next();
                _hasPlanned = true;
            }
            WaveSizeConfig cfg = spawn.GetSize(_planned.size);
            if (cfg == null) return -1;
            float speed = ocean.waveSpeed * cfg.speedScale;
            float spawnZ = Mathf.Min(focusZ - maxWaitDist, maxAllowedZ);
            Spawn(freeSlot, spawnZ, cfg, speed, false);
            _w[freeSlot].peel = focusX - 14f;
            _w[freeSlot].amp = Mathf.Max(_w[freeSlot].amp, minAmp);
            _hasPlanned = false;
            WritePhysicsFrame();
            _prev.CopyWave(_phys, freeSlot);
            return freeSlot;
        }
    }
}
