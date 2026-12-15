# PART 7: CAMERA AND GAME FEEL — UNITY 6 SETUP & VERIFICATION GUIDE

Part 7 upgrades the prototype camera (`RiderTestCamera`) to a 6-camera **Cinemachine 3.x** rig (`RiderCameraRig` + `RiderCameraPostStage`) paired with frame-rate independent springs, ocean-surface anti-clip safety, dynamic FOV, trauma shake, Android `VibrationEffect` haptics, tuned input response curves, a HUD camera selector button, an in-game Sensitivity drag slider, a **Reduce Motion** accessibility toggle, and stutter-free slow-motion transitions.

---

## 1. Prerequisites in Unity Editor
1. Open **Window → Package Manager**, select **Unity Registry**, and confirm **`Cinemachine` (`com.unity.cinemachine` 3.x)** is installed (required by `AlonRider.Rider.asmdef`, `AlonRider.Editor.asmdef`, and `AlonRider.Tests.EditMode.asmdef`).
2. Wait for Unity to compile cleanly (`AlonRider.Rider`, `AlonRider.Game`, `AlonRider.UI`, `AlonRider.Editor`, `AlonRider.Tests.EditMode`).

---

## 2. Build & Open the Part 7 Scene
1. In the Unity menu bar, run:
   **Alon Rider → Part 7 → 2 Build Part 7 Camera & Feel Scene**
   *(Step 1 creates `Assets/AlonRider/Configs/CameraConfig.asset`, `AR_CameraBlends.asset`, and applies Part 7 progressive drag/analog curves to `RiderConfig.asset`; Step 2 builds `Assets/AlonRider/Scenes/Part7_CameraFeelTest.unity` and places it first in Build Settings).*
2. Verify in the Hierarchy of `Part7_CameraFeelTest.unity`:
   - `Main Camera` has `CinemachineBrain` (`Ignore TimeScale = true`, `Update Method = LateUpdate`, `Custom Blends = AR_CameraBlends`) + `RiderCameraPostStage` (`DefaultExecutionOrder(90)` running right before `OceanRenderer` at `+100`).
   - `CameraRig` (`RiderCameraRig` at `DefaultExecutionOrder(-5)`) contains **6 Cinemachine virtual cameras**:
     - `Vcam_Follow` (**Sunod**, default)
     - `Vcam_Side` (**Tabi**)
     - `Vcam_Close` (**Malapit**)
     - `Vcam_Paddle` (Mount / Paddle / Catch / Pop-up looking back at incoming `-Z` wave wall)
     - `Vcam_AirFlip` (Backflip / big-air cinematic side-low upright angle; zero horizon roll)
     - `Vcam_Wipeout` (Wipeout / Underwater / Surface / LeashPull recovery framing)

---

## 3. Architecture & Key Tunables (`CameraConfig.asset`)
- **Critically damped 2-axis follow (`CameraFeelMath`)**: Separate horizontal (`posSmoothTimeH = 0.24 s`) and looser vertical (`posSmoothTimeV = 0.34 s`) springs on position & look target keep the horizon calm over water chop while staying locked horizontally at 60 / 90 / 120 Hz.
- **Velocity look-ahead & wave-carry compensation**: Feeds forward horizontal velocity (`velocityLookAheadGain`) and wave carry velocity (`waveCarryCompensation = 0.16 s`) so catching fast Large waves never pulls ahead of the camera spring.
- **Bottom-turn dip**: Lowers camera height smoothly up to `bottomTurnDipMax = 0.58 m` during fast grounded bottom turns to emphasize wave wall scale.
- **Portrait aspect adaptation**: When screen aspect drops below `portraitAspectThreshold = 1.05`, smoothly pulls camera distance back (`portraitDistanceMultiplier = 1.28`) and widens FOV (`portraitFovBoost = 10°`).
- **Ocean surface anti-clip safety**: Both `RiderCameraRig` (per-vcam) and `RiderCameraPostStage` (post-blend at `+90`) sample `OceanSurface.Render` under the camera and midpoint sightline (`waterSafetyMargin = 0.52 m`) with gradual downward release (`safetyReleaseSpeed = 8.5 m/s`) so wave crests never clip the lens or flicker—while allowing intentional submergence exclusively during `RecoveryPhase.Underwater`.
- **Speed FOV & Trauma Shake**: Speed maps into dynamic FOV (`baseFovFollow = 58°` up to `+11°` + `+3.5°` big air). Foam rumble and landing/wipeout trauma decay frame-rate independently via `Time.unscaledDeltaTime`.
- **Reduce Motion (`Bawasan galaw`)**: Pause menu toggle (slot 7) persists in `GameSettings.reduceMotion`; zeros camera shake, freezes dynamic speed/air FOV kick, keeps horizon level during big air/backflips, and softens slow-motion tempo shifts.
- **Haptics (`Haptics.Play`)**: Cached zero-GC Android `VibrationEffect.createOneShot` & `createWaveform` patterns for small/big/sketchy landings, tricks, double-tap clean backflip, wipeout, and heavy Diskarsya crash, gated by `Settings.haptics`.
- **UI & Input Feel**:
  - Top-right HUD **Camera** button (`Sunod` / `Tabi` / `Malapit`) sits beside Pause and is registered in touch blocked rects so tapping it never steers.
  - Pause menu **Sensitibidad** row uses an interactive horizontal `UiSlider` (`0.5`–`1.5`) synced live to `RiderTouchInput.SensitivityScale` + progressive `RiderConfig.dragCurve`.
  - `RiderSlowMotion` & `CinemachineBrain.IgnoreTimeScale = true` keep slow-motion transitions (`1.0 <-> 0.48`) free of frame stutter.

---

## 4. Verification Checklist
1. Open **Window → General → Test Runner → EditMode** and click **Run All**. Confirm all tests pass, including:
   - `CameraAndFeelTests` (60/90/120Hz convergence, wave carry, bottom-turn dip, portrait adaptation, surface safety clamp, speed FOV, shake + Reduce Motion, slow-motion ease-in/out, drag curve, save round-trip)
   - `UiLayoutTests` (HUD Camera + Pause buttons & pads non-overlap across all 8 resolutions)
   - `RiderParityTests`, `RiderInputTests`, `BackflipTests`, `RecoveryTests`, `FlowTests`, `SaveTests`, `ScoreTests`.
2. In Play Mode (`Part7_CameraFeelTest.unity`):
   - Cycle **Sunod / Tabi / Malapit** from the HUD button and Pause menu; confirm smooth Cinemachine blends and instant pause preview.
   - Drag the **Sensitibidad** slider in Pause and toggle **Bawasan galaw** (Reduce Motion) ON/OFF; verify shake & FOV kick turn off completely when enabled.
   - Test across frame-rate caps (`F4` in debug or `Application.targetFrameRate = 60 / 90 / 120`) during big air backflips, wipeouts, and recovery paddling; verify zero camera jitter, zero slow-motion stutter, and zero wave clipping.
