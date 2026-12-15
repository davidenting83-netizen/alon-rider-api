# PART 6 — Backflip ("Back Clip") and Landing Risk

## Overview
Part 6 adds full 3D **Backflip** stunts on big air with contextual input, airtime/wave-size gating, gimbal-free quaternion rotation, Assist/Strict landing tolerances, three-tier landing outcomes (**Clean**, **Sketchy**, **Diskarsya**), a radial rotation meter HUD, mild slow-motion, a non-nauseating cinematic camera angle, procedural whoosh/impact/slap audio, haptics, and `"Gumawa ng Backflip"` Hamon scoring.

---

## 1. Key Mechanics Implemented

1. **Contextual Input (`RiderTouchInput`, `RiderInputSource`, `TouchControlsView`)**
   - **Touch Pad (`FLIP`)**: Appears directly to the **left of `TALON`** whenever the rider launches Big Air.
     - **Ready (Cyan)**: Enough remaining airtime `T` and wave is Medium/Large.
     - **Active / Boosting (Gold)**: Tapping again during a flip increases `flipRateMult` up to `flipMaxSpeedBoost`.
     - **Disabled (Red — `"Mababa pa!"`)**: Shown when remaining airtime `T` is too short to complete 360° safely or on a Small wave. Tapping shows `"Mababa pa!"` + denied chirp.
   - **Swipe-Down Gesture**: Swiping down (`>= 1.15 cm`) in the air steering zone also triggers/boosts a flip (`flipSwipeEnabled`).
   - **Keyboard / Gamepad (Testing)**: `F` key or Gamepad North (`Y` / Triangle).

2. **Airtime & Wave-Size Check (`RiderSim.ComputeRemainingAirTime`)**
   - Remaining airtime `T = (vy + sqrt(vy^2 + 2 * GA * (y - landingY))) / GA` is sampled dynamically against `OceanSurface`.
   - Required time: `2 * PI / flipBaseRate + flipMinSafetyMargin`.
   - Small waves (`WaveSizeClass.Small`, when `flipBlockSmallWaves == true`) disable flips and show `"Mababa pa!"`.

3. **Quaternion Physics (`RiderSim`, `RiderView`)**
   - Rotates rider and board together around the board's local pitch axis (`-X` for nose-up/head-back backflip) composed purely with yaw spin (`Board` heading) and rail roll (`Deck` local rotation via `Quaternion.AngleAxis`) — **zero Euler/gimbal lock** when combining 360° spins with backflips.

4. **3-Tier Landing Evaluation (`RiderSim.Land`, `GameManager`, `RecoveryController`)**
   - Pitch error measured against wave `surfaceNormal` and yaw error against travel velocity:
   - **CLEAN (`< 25°` Strict / `< 35°` Assist, yaw `< 0.95 rad`)**:
     - Popup `"BACKFLIP!"` (or `"GRAB BACKFLIP!"` with Grab), **`+1500` base points** (`+400` grab bonus, `+spinPoints`) × **Combo Multiplier** × **Wave Multiplier**.
     - Forward speed boost (`+2.2 m/s`), splash burst, clean slap SFX, heavy haptic, and advances `"Gumawa ng Backflip"` Hamon.
   - **SKETCHY (`25°/35°..55°`)**:
     - Popup `"Muntik na!"`, rider survives without wiping out, loses speed (`x0.58`), enters stumble blend (`LandQuality.Sketchy`), scrape SFX, and **cuts combo chain (`x0.50`)** instead of losing it completely.
   - **DISKARSYA (`> 55°`, `< 180°` under-rotated, or bad yaw slam)**:
     - Message `"Diskarsya! Mali ang lapag"`.
     - Violent separation: stronger ragdoll impulse (`diskarsyaRagdollExtraImpulse`), board pops away (`diskarsyaBoardPopSpeed`), extra underwater hold (`diskarsyaExtraUnderwater`), full splash, crash SFX, deducts 1 life in **Score** mode, and seamlessly feeds into Part 5 recovery.

5. **Assist & Chill Mode**
   - **Assist On**: Wider clean window (`35°`) + gentle rotation slowdown in the last 25% of rotation (`flipAssistLast25Scale = 0.45`, `flipAssistUprightScale = 0.24`).
   - **Assist Off**: Strict `25°` clean tolerance and constant speed.
   - **Chill Mode**: Backflips and Diskarsya crashes both work identically for thrill without scoring or losing lives.

6. **Feedback (`HudView`, `RiderSlowMotion`, `RiderTestCamera`, `RiderFlipAudio`)**
   - **Rotation Meter (`HudView`)**: Centered radial ring showing the green clean landing zone (`±25°` / `±35°` at 12 o'clock), live progress arc, orbiting dot, and degree readout (or red `"Mababa pa!"`).
   - **Slow-Motion & Camera**: Uses `flipSlowMoScale` (`0.48`) and smoothly frames a **side-low upright cinematic angle** without rolling the horizon (non-nauseating).
   - **Audio (`RiderFlipAudio`)**: Zero-GC procedural clips generated at startup (whoosh pitch-scaled by rotation rate, clean water slap, sketchy scrape, Diskarsya impact crash, denied chirp). Optional custom `AudioClip` Inspector slots are exposed if you want studio recordings later.

---

## 2. Unity Editor Setup (2 Quick Steps)

1. Open Unity (`AlonRider` project).
2. Run **Alon Rider → Part 6 → 1 Enable Backflip Config & Goal** (sets `GameConfig.score.backflipGoal = true`).
3. Run **Alon Rider → Part 6 → 2 Build Part 6 Backflip Test Scene** to create `Assets/AlonRider/Scenes/Part6_BackflipTest.unity` (or also update `Part3_Game` / `Part5_RecoveryTest` — `GameManager` auto-adds `RiderFlipAudio` at runtime if missing!).

---

## 3. Tunables Reference

### `RiderConfig` (`[Header("Part 6: Backflip & Landing Risk")]`)
- `flipBaseRate` (`6.5` rad/s) — base pitch angular speed (~0.97 s for 360°)
- `flipMinSafetyMargin` (`0.16` s) — minimum extra airtime buffer required beyond 360°
- `flipBoostPerPress` (`0.28`), `flipMaxSpeedBoost` (`1.65`) — repeat-tap spin speedup
- `flipBlockSmallWaves` (`true`) — blocks flips on Small waves
- `flipCleanPitchStrictDeg` (`25`), `flipCleanPitchAssistDeg` (`35`), `flipSketchyPitchDeg` (`55`)
- `flipAssistLast25Scale` (`0.45`), `flipAssistUprightScale` (`0.24`)
- `flipBasePoints` (`1500`), `flipGrabBonusPoints` (`400`)
- `flipCleanSpeedBoost` (`2.2`), `flipSketchySpeedPenalty` (`0.58`), `flipSketchyChainKeep` (`0.5`)
- `flipSlowMoScale` (`0.48`)
- `flipSwipeEnabled` (`true`), `flipSwipeThresholdCm` (`1.15`)

### `RecoveryConfig` (`[Header("1B. Diskarsya Violent Crash Override (Part 6)")]`)
- `diskarsyaExtraUnderwater` (`0.65` s)
- `diskarsyaRagdollExtraImpulse` (`8.5` m/s)
- `diskarsyaBoardPopSpeed` (`4.2` m/s)
- `diskarsyaTumbleMultiplier` (`1.85`)

---

## 4. Verification Checklist

1. **EditMode Tests** (`Window → General → Test Runner → EditMode → Run All`):
   - `BackflipTests` (all 9 tests green)
   - `ScoreTests`, `RiderParityTests`, `UiLayoutTests`, `FlowTests`, `RecoveryTests`, `LocalizationTests` (all green)
2. **PlayMode Check (`Part6_BackflipTest.unity`)**:
   - **Small Wave**: Launch Big Air → `FLIP` pad is red (`"Mababa pa!"`) and meter shows blocked.
   - **Large Wave — Clean Backflip**: Launch Big Air (`TALON` / `Space`) → tap `FLIP` (or `F` / swipe down) → land upright → verify `+1500` × combo × wave points, `"BACKFLIP!"`, splash, speed boost, and Hamon progress. Add `STALL/GRAB` for `+400` grab bonus.
   - **Spin + Flip**: Hold Left/Right + `FLIP` in Big Air → board rotates cleanly without flipping upside-down or snapping on 90°/270° yaw.
   - **Sketchy Flip**: Trigger late or hold Assist Off to land ~35–50° off → `"Muntik na!"`, speed loss, stumble, combo chain halved instead of lost.
   - **Diskarsya Crash**: Trigger far too late or turn `flipBaseRate` low to land >55° → `"Diskarsya! Mali ang lapag"`, strong ragdoll + board separation, longer underwater, 1 life lost in Score; works penalty-free in Chill.
