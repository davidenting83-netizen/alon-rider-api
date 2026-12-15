using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using AlonRider.Game;
using AlonRider.Rider;

namespace AlonRider.UI
{
    /// <summary>
    /// Builds the whole UI in code at start-up (no hand-authored scene objects) and keeps it in step with <see cref="GameManager"/>:
    /// fade overlay, touch pads, HUD, main menu, pause menu and game over screen on ONE overlay canvas.
    /// Why uGUI + TextMeshPro and not UI Toolkit: runtime UI Toolkit on phones still has no per-label SetCharArray (every text change makes a
    /// string), world-space and safe-area handling are less proven, and uGUI can be built entirely from code with no UXML/USS assets.
    /// Scale: ConstantPixelSize with scale = dpi/160 (clamped 1..4, extra 1.5x on tablets), so 1 UI unit is about 1 dp everywhere.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class GameUiRoot : MonoBehaviour
    {
        [SerializeField] private GameManager game;
        [SerializeField, Tooltip("Show the touch pads even when no touch screen is present (for testing with the mouse).")] private bool alwaysShowPads;

        private Canvas _canvas;
        private CanvasScaler _scaler;
        private RectTransform _canvasRoot;
        private RectTransform _hudSafe;
        private Image _fade;
        private float _fadeShown = -1f;
        private readonly List<RectTransform> _safeRects = new List<RectTransform>(4);

        private TouchControlsView _pads;
        private HudView _hud;
        private MainMenuView _menu;
        private PauseMenuView _pause;
        private GameOverView _over;

        private float _scale = 1f;
        private Vector2Int _screen = new Vector2Int(-1, -1);
        private Rect _safe;
        private float _dpi = -1f;
        private bool _built;
        private readonly Rect[] _blocked = new Rect[2];

        /// <summary>Screen pixels per UI unit right now.</summary>
        public float Scale { get { return _scale; } }
        public MainMenuView MainMenu { get { return _menu; } }
        public PauseMenuView PauseMenu { get { return _pause; } }
        public GameOverView GameOver { get { return _over; } }

        private void Start()
        {
            if (game == null)
            {
#if UNITY_6000_0_OR_NEWER
                game = FindFirstObjectByType<GameManager>();
#else
                game = FindObjectOfType<GameManager>();
#endif
            }
            if (game == null) { Debug.LogError("[AlonRider] GameUiRoot: no GameManager in the scene."); enabled = false; return; }
            if (TMP_Settings.instance == null)
                Debug.LogError("[AlonRider] TextMeshPro is not set up. Run Alon Rider > Part 3 > Build Game Scene, or Window > TextMeshPro > Import TMP Essential Resources.");

            EnsureEventSystem();
            Build();
            game.StateChanged += OnStateChanged;
            UpdateMetrics(true);
            Apply(game.State);
        }

        private void OnDestroy()
        {
            if (game != null) game.StateChanged -= OnStateChanged;
            if (game != null && game.Touch != null) game.Touch.SetBlockedRects(_blocked, 0);
        }

        // ------------------------------------------------------------------ build
        private static void EnsureEventSystem()
        {
#if UNITY_6000_0_OR_NEWER
            EventSystem es = FindFirstObjectByType<EventSystem>();
#else
            EventSystem es = FindObjectOfType<EventSystem>();
#endif
            if (es == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                es = go.GetComponent<EventSystem>();
            }
            // the project uses the Input System package only: the old module would throw every frame
            var old = es.GetComponent<StandaloneInputModule>();
            if (old != null) Destroy(old);
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                var module = es.gameObject.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
        }

        private void Build()
        {
            var go = new GameObject("GameUI");
            go.layer = 5;
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            _scaler = go.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.scaleFactor = 1f;
            go.AddComponent<GraphicRaycaster>();
            _canvasRoot = (RectTransform)go.transform;

            // 1. black fade (respawn / game over), behind everything
            _fade = UiFactory.NewImage("Fade", _canvasRoot, UiSprites.White, new Color(0f, 0f, 0f, 0f), false, false);
            UiFactory.Stretch(_fade.rectTransform);
            _fade.gameObject.SetActive(false);

            // 2. touch pads (positions come from RiderTouchInput, in pixels)
            if (game.Touch != null)
            {
                game.Touch.Overlay = RiderTouchInput.OverlayMode.Never;      // the old IMGUI boxes are replaced by these
                _pads = new TouchControlsView(game.Touch, _canvasRoot);
            }

            // 3. HUD inside the safe area
            _hudSafe = NewSafeLayer("HudSafe", _canvasRoot);
            _hud = new HudView(game, _hudSafe, OnPausePressed, OnCameraPressed);

            // 4. menus, each with its own dim layer
            _menu = new MainMenuView(game, _canvasRoot, OnChill, OnScore, OnResume);
            _pause = new PauseMenuView(game, _canvasRoot, OnResume, OnRestart, OnChangeMode);
            _over = new GameOverView(game, _canvasRoot, OnRestart, OnChangeMode);
            _safeRects.Add(_menu.SafeHolder);
            _safeRects.Add(_pause.SafeHolder);
            _safeRects.Add(_over.SafeHolder);
            _built = true;
        }

        private RectTransform NewSafeLayer(string name, RectTransform parent)
        {
            RectTransform rt = UiFactory.NewRect(name, parent);
            _safeRects.Add(rt);
            return rt;
        }

        // ------------------------------------------------------------------ button actions
        private void OnChill() { game.StartGame(GameMode.Chill); }
        private void OnScore() { game.StartGame(GameMode.Score); }
        private void OnResume() { game.Resume(); }
        private void OnRestart() { game.Restart(); }
        private void OnChangeMode() { game.OpenMenu(); }
        private void OnPausePressed() { game.Pause(); }
        private void OnCameraPressed() { game.CycleCamera(); }

        // ------------------------------------------------------------------ state
        private void OnStateChanged(GameState from, GameState to)
        {
            Apply(to);
        }

        private void Apply(GameState st)
        {
            bool run = st == GameState.Playing || st == GameState.Recovering || st == GameState.Paused;
            _hud.SetVisible(run);

            _menu.SetVisible(st == GameState.MainMenu);
            if (st == GameState.MainMenu) _menu.Refresh();
            _pause.SetVisible(st == GameState.Paused);
            if (st == GameState.Paused) _pause.Refresh();
            _over.SetVisible(st == GameState.GameOver);
            if (st == GameState.GameOver) _over.Refresh();
        }

        // ------------------------------------------------------------------ per frame
        private void LateUpdate()
        {
            if (!_built) return;
            UpdateMetrics(false);

            GameState st = game.State;
            bool run = st == GameState.Playing || st == GameState.Recovering || st == GameState.Paused;
            if (_pads != null)
            {
                bool padsWanted = run && (alwaysShowPads || Touchscreen.current != null);
                _pads.SetVisible(padsWanted);
                if (padsWanted) _pads.Refresh(_scale);
            }
            if (run) _hud.Refresh();
            UpdateFade();
        }

        private void UpdateFade()
        {
            float f = Mathf.Round(Mathf.Clamp01(game.FadeAlpha) * 32f) / 32f;
            if (Mathf.Approximately(f, _fadeShown)) return;
            _fadeShown = f;
            _fade.color = new Color(0f, 0f, 0f, f);
            bool on = f > 0f;
            if (_fade.gameObject.activeSelf != on) _fade.gameObject.SetActive(on);
        }

        private void UpdateMetrics(bool force)
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            Rect safe = Screen.safeArea;
            float dpi = Screen.dpi;
            if (!force && size == _screen && safe == _safe && Mathf.Approximately(dpi, _dpi)) return;
            _screen = size; _safe = safe; _dpi = dpi;

            _scale = UiLayout.CanvasScale(dpi, size.y);
            _scaler.scaleFactor = _scale;
            if (game.Touch != null) game.Touch.DpiOverride = _scale * 160f;      // the pads follow the UI scale

            var min = new Vector2(safe.xMin / size.x, safe.yMin / size.y);
            var max = new Vector2(safe.xMax / size.x, safe.yMax / size.y);
            for (int i = 0; i < _safeRects.Count; i++)
            {
                RectTransform rt = _safeRects[i];
                rt.anchorMin = min; rt.anchorMax = max;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            }

            float safeW = safe.width / _scale, safeH = safe.height / _scale;
            _hud.Layout(safeW, safeH);
            _menu.Fit(safeW, safeH);
            _pause.Fit(safeW, safeH);
            _over.Fit(safeW, safeH);

            // the pause & camera buttons must not steer or press a pad: tell the touch input where they are (pixels, origin bottom-left)
            if (game.Touch != null)
            {
                _blocked[0] = UiRectToScreenPixels(_hud.PauseRectUnits, safe);
                _blocked[1] = UiRectToScreenPixels(_hud.CameraRectUnits, safe);
                game.Touch.SetBlockedRects(_blocked, 2);
            }
        }

        private Rect UiRectToScreenPixels(Rect uiRect, Rect safe)
        {
            float x = safe.xMin + uiRect.x * _scale;
            float yTop = safe.yMax - uiRect.y * _scale;
            return new Rect(x, yTop - uiRect.height * _scale, uiRect.width * _scale, uiRect.height * _scale);
        }
    }
}
