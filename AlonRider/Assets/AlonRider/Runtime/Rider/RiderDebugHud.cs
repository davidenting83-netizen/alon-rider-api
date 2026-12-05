using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlonRider.Rider
{
    /// <summary>
    /// Development readout for testing the rider: state, last events, and a frame-pacing probe that shows whether the visual
    /// motion is smooth. F3 toggles, F4 cycles the target frame rate (60 / 90 / 120 / 144 / uncapped) so the interpolation
    /// can be checked at each display rate. Compiled out of release builds.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RiderDebugHud : MonoBehaviour
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [SerializeField] private RiderController rider;
        [SerializeField] private RiderView view;
        [SerializeField] private bool visible = true;

        private readonly List<string> _log = new List<string>();
        private readonly float[] _ratios = new float[120];
        private int _ratioCount, _ratioHead;
        private Vector3 _lastPos;
        private bool _hasLast;
        private float _min = 1f, _max = 1f;
        private int _fpsIndex;
        private static readonly int[] Fps = { 60, 90, 120, 144, -1 };
        private GUIStyle _style;
        private float _jitterPct;

        private void Awake()
        {
            if (rider == null) rider = RiderFind.First<RiderController>();
            if (view == null) view = RiderFind.First<RiderView>();
        }

        private void OnEnable()
        {
            if (rider == null) return;
            rider.OnTrick += OnTrick; rider.OnLand += OnLand; rider.OnWipeout += OnWipe; rider.OnTakeoff += OnTake;
            rider.OnTubeStart += OnTube; rider.OnRespawn += OnResp; rider.OnRespawnDue += OnDue;
        }

        private void OnDisable()
        {
            if (rider == null) return;
            rider.OnTrick -= OnTrick; rider.OnLand -= OnLand; rider.OnWipeout -= OnWipe; rider.OnTakeoff -= OnTake;
            rider.OnTubeStart -= OnTube; rider.OnRespawn -= OnResp; rider.OnRespawnDue -= OnDue;
        }

        private void Push(string s)
        {
            _log.Add(Time.time.ToString("0.0") + "  " + s);
            if (_log.Count > 9) _log.RemoveAt(0);
        }
        private void OnTrick(string n, int p) { Push("TRICK " + n + " +" + p); }
        private void OnLand(LandQuality q) { Push("land " + q); }
        private void OnWipe(RiderFallState r) { Push("WIPEOUT " + r); }
        private void OnTake(bool big) { Push(big ? "takeoff BIG" : "takeoff small"); }
        private void OnTube() { Push("tube!"); }
        private void OnResp() { Push("respawn"); }
        private void OnDue() { Push("respawn due"); }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f3Key.wasPressedThisFrame) visible = !visible;
                if (kb.f4Key.wasPressedThisFrame)
                {
                    _fpsIndex = (_fpsIndex + 1) % Fps.Length;
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = Fps[_fpsIndex];
                }
            }
        }

        private void LateUpdate()
        {
            // frame-pacing probe: how far did the VISUAL move this frame compared to speed * frame time?
            if (view == null || rider == null || !rider.IsReady) return;
            Vector3 p = view.VisualPosition;
            if (_hasLast && Time.deltaTime > 1e-4f && rider.TeleportCount == _lastTele)
            {
                var s = rider.State;
                Vector3 vel = new Vector3(s.u, 0f, s.w + s.carry * rider.LastWave.speed);
                float expected = vel.magnitude * Time.deltaTime;
                float moved = new Vector2(p.x - _lastPos.x, p.z - _lastPos.z).magnitude;
                if (expected > 0.02f && !s.air)
                {
                    float r = moved / expected;
                    _ratios[_ratioHead] = r; _ratioHead = (_ratioHead + 1) % _ratios.Length; _ratioCount = Mathf.Min(_ratioCount + 1, _ratios.Length);
                    _min = 9f; _max = 0f; float sum = 0f;
                    for (int i = 0; i < _ratioCount; i++) { _min = Mathf.Min(_min, _ratios[i]); _max = Mathf.Max(_max, _ratios[i]); sum += _ratios[i]; }
                    float mean = sum / _ratioCount, sq = 0f;
                    for (int i = 0; i < _ratioCount; i++) sq += (_ratios[i] - mean) * (_ratios[i] - mean);
                    _jitterPct = Mathf.Sqrt(sq / _ratioCount) * 100f;
                }
            }
            _lastPos = p; _hasLast = true; _lastTele = rider.TeleportCount;
        }
        private int _lastTele;

        private void OnGUI()
        {
            if (!visible || rider == null || !rider.IsReady) return;
            if (_style == null) { _style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 55), richText = false }; }
            var s = rider.State;
            string fps = Application.targetFrameRate <= 0 ? "uncapped" : Application.targetFrameRate.ToString();
            string t = "Rider  " + rider.Mode + "/" + rider.Style + (rider.Assist ? "  assist" : "") +
                "\nspeed " + s.Speed.ToString("0.0") + "  d " + s.d.ToString("0.0") + "  rel " + s.rel.ToString("0.0") + "  lean " + s.lean.ToString("0.00") +
                "\nstate " + s.fall + (s.air ? ("  AIR " + (s.big ? "big" : "hop") + " t" + s.airT.ToString("0.00") + " spin" + s.spin.ToString("0.0")) : "") + "  tube " + s.tubeT.ToString("0.0") +
                "\ntimeScale " + Time.timeScale.ToString("0.00") + "  display " + (1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)).ToString("0") + " fps (target " + fps + ", F4)" +
                "\nvisual speed jitter  sigma " + _jitterPct.ToString("0.0") + "%   min " + _min.ToString("0.00") + "  max " + _max.ToString("0.00") +
                "\n" + string.Join("\n", _log.ToArray());
            GUI.Label(new Rect(10, 10, Screen.width - 20, Screen.height / 2f), t, _style);
        }
#endif
    }
}
