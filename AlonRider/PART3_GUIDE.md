# Alon Rider – Part 3: Game Flow, Modes, Scoring, UI

Menu, Chill and Score modes, the prototype's scoring (combo, multiplier x8, 3 lives, Hamon goals), HUD, touch pads, pause menu,
game over, save data and a Tagalog string table, all hooked to the Part 2 rider events.

> **Read this first: none of the Unity C# was compiled or run.** This environment has no Unity or .NET (same as Parts 1 and 2).
> What *was* verified is listed under [Verification](#7-verification). The scoring rules are checked against the prototype's real code;
> the UI, GameManager, haptics, TextMeshPro calls and the Unity test files have only been read, never built.
> Expect a few compile errors on first import. Please send me the console output and I will fix them.

---

## 1. Set up (3 steps)

1. Open the project. Unity compiles `Runtime/Game`, `Runtime/UI`, the new tests and the editor tools.
2. Menu **Alon Rider → Part 3 → 1 Check TextMeshPro Essentials**. If they are missing, the TMP importer opens: click *Import TMP Essentials*, close it, then continue.
   (The UI uses TextMeshPro's default font and shaders; without them the text is blank in a build.)
3. Menu **Alon Rider → Part 3 → 2 Build Game Scene**. It creates `GameConfig.asset`, takes the Part 2 rider scene, adds a `Game` object
   (`GameManager` + `GameUiRoot`), sets the rider to *Demo* with `autoRespawn` off, saves `Scenes/Part3_Game.unity` and makes it scene 0 of the build.
   Press Play: the main menu appears over the autopilot riding the waves.

Keys in the Editor: **Esc** or **P** = pause / resume (Android Back arrives as Esc). Touch pads show only when a touch screen exists
(tick *Always Show Pads* on `GameUiRoot`, or *Simulate Touch In Editor* on `RiderTouchInput`, to test with the mouse).
Menu **Alon Rider → Part 3 → Delete Save Data / Reveal Save Folder** help when testing.

---

## 2. Flow

```
MainMenu --(pick a mode)--> Playing <--> Paused
                              |  ^        |
                      wipeout v  | respawn  +--(Palit mode)--> MainMenu (run stays frozen: "Ituloy ang sakay")
                          Recovering
                              |  (Score mode, lives = 0)
                              v
                           GameOver --(Ulit)--> Playing      --(Palit mode)--> MainMenu
```
`GameStateMachine` is pure C# and refuses every other move. `GameManager` owns it, the rider hooks, the settings and the save.

| | **Chill** | **Score** |
|---|---|---|
| Score, combo, lives, Hamon goals, game over | none | prototype rules |
| Failure messages ("naiwan", "lumayo", chase the foam...) | never shown | shown |
| Tricks | name popup only, not counted | name + points + multiplier |
| Falls | calm message, back on the wave, no life lost | wipeout: lose pending points and 1 life |
| "Lost the wave" | calm reset popup (`PopupBackOnWave`) | (not applicable) |
| HUD | ride time and pause button | Puntos, Buhay (board icons), Best, combo bar, Hamon line, status |

The menu remembers the last mode (highlighted button). The two buttons are exactly **"Chill (walang puntos)"** and **"Score (may puntos)"**, each with a one-line description.

### Score rules (ported from `index.html`)
`trick()` chain++ and multiplier = min(8, chain); points = base x multiplier; pending until banked; every trick restarts the 4 s window (`comboT`);
`bank()` after the window runs out *on the water* (the timer does not run in the air); tube time pays 230 x max(1, mult) per second and keeps the
window at least 2.5 s; a wipeout drops pending points and one life; `checkGoal()` pays **500 x (round + 1)**, counters reset, round++ after the last goal.
Best score saves when banked and when a life is lost.

**Wave size (new in Part 3).** Trick and tube points are multiplied by the Part 1 wave `scoreMultiplier` (from the event / `LastWave`). Switch off with `ScoreRules.useWaveMultiplier`.
Goal list: Air x2, Grab, Tube 2 s, 360, Combo x4, **Air on a Medium+ wave, Air on a Large wave**, (Backflip, off), then the score target 4000 x (round + 1).
Set `ScoreRules.waveSizeGoals = false` to get the prototype's exact six. Backflip is only a counter until Part 4 has the move: `ScoreSystem.LandedBackflip()` is ready, `backflipGoal` is off.

---

## 3. What's in it

| File | Role |
|---|---|
| `Runtime/Game/GameManager.cs` | State machine owner, mode start/stop, rider event hooks, popups, tips, status line, settings, save, voice cues, auto-pause. Execution order 10 (after the rider). |
| `GameStateMachine.cs`, `GameTypes.cs` | States, enums, voice cue struct. Pure. |
| `ScoreSystem.cs`, `Goals.cs`, `ScoreRules.cs` | Scoring. Pure, no engine types. Doubles for score and pending, ints for display. |
| `StatusResolver.cs` | Status line (prototype `hud()` branches), trick names and the Hamon line, allocation free. |
| `Localization.cs` | `Str` enum + `Loc` Tagalog table (prototype strings verbatim) + voice keys and priorities. |
| `SaveData.cs`, `SaveCodec.cs`, `SaveStore.cs`, `SaveService.cs` | Versioned JSON, corruption-safe load, atomic write, throttled flush. |
| `GameConfig.cs`, `Haptics.cs` | Tunables asset; vibration pulses. |
| `Runtime/Core/TextBuffer.cs` | Reusable char buffer: numbers and joined text without creating strings. |
| `Runtime/UI/*` | `GameUiRoot` (builds everything in code), `HudView`, `TouchControlsView`, `MainMenuView` / `PauseMenuView` / `GameOverView` (in `MenuViews.cs`), `UiLayout` (pure maths), `UiFactory`, `UiSprites`, `UiFont`, `UiTheme`, `CachedLabel`. |
| `Editor/AlonRiderPart3Tools.cs` | The menu items above. |
| `Tests/EditMode/` | `ScoreTests` (incl. prototype replay), `FlowTests`, `SaveTests`, `UiLayoutTests`. |
| `Tools/ParityCheck/` | `score_mirror.js`, `score_parity.js` (scoring vs the prototype), `ui_layout_check.py` + `ui_layouts.png`. |

### Edits to Part 1 / Part 2 files
- `RiderTouchInput`: `Overlay` setter, `Active` / `SetActive` (a finger that tapped a menu button is ignored until it lifts), `SensitivityScale`, `DpiOverride` (pads follow the UI scale), `LayoutVersion`, `PadRect(zone)`, `IsHeld(zone)`, `SetBlockedRects` (pause button), `TouchZone.Blocked`.
- `RiderTestCamera`: `Mode` 0 Sunod / 1 Tabi / 2 Malapit (prototype `CAMS` numbers). Switching snaps to the new view.
- `RiderView`: `Goofy` (mirrors the deck). **Cosmetic and invisible until Part 4**: the placeholder is symmetric and the physics never reads it.
- asmdefs: `Game` + `Unity.InputSystem`; `UI` + Ocean, Rider, TextMeshPro, ugui, InputSystem, Mathematics; `Editor` + Game, UI, TMP, ugui, InputSystem; `Tests.EditMode` + Game, UI.
- Nothing in the rider simulation (`RiderSim`) or the ocean changed.

---

## 4. UI: uGUI + TextMeshPro (why)

- Every label updates through `SetCharArray` from a reusable buffer, and only when its text changed (`CachedLabel`), so the HUD allocates nothing per frame. UI Toolkit's text API takes strings.
- The whole UI is built in code (`GameUiRoot`), so there are no hand-edited prefabs or scenes that can drift from the scripts.
- Safe area, touch, and the Input System UI module are well trodden on phones with uGUI.

Scale: `ConstantPixelSize`, scale = dpi/160 (1 to 4) with up to 1.5x extra on tablets, so 1 UI unit is about 1 dp. Pads use the same scale (`DpiOverride`).
Menu cards shrink (never grow) to fit the safe area. `ui_layouts.png` shows eight screen sizes; `UiLayoutTests` asserts: nothing overlaps (Score and Chill sets), everything is inside the safe area,
pads and the pause button are at least 44 units (about 7 mm), cards shrink by at most 10% (25% on a 568x320 phone).

**Pause menu**: Ituloy, Ulit, Palit mode; Camera (Sunod/Tabi/Malapit), Assist, Sensitibidad (50% to 150%), Haptics, Grapiks (Auto/Mababa/Katamtaman/Mataas), Tindig (Regular/Goofy), Tunog.
Quality uses `QualityTierManager.SetTier(tier, false)`; Auto uses `QualityTierConfig.AutoDetect()`. The choice is stored in our save file, not PlayerPrefs.
Sound = `AudioListener.volume` 0/1 (Part 4 audio should also read `Settings.soundOn`).

---

## 5. Save data

`Application.persistentDataPath/alonrider_save.json`: magic, version, saveCounter, best score, last mode, tutorial flags, settings.
- Write: `.tmp` first, then `File.Replace(tmp, main, bak)` (copy/delete/move fallback).
- Load: reads main, `.tmp`, `.bak`; ignores any that do not decode; takes the highest `saveCounter`. A damaged main is moved to `.corrupt`. Never throws.
- Out-of-range values are reset to defaults (`Sanitize`). Newer version: known fields are read. Older version: `SaveCodec.Migrate` (one step per version; add yours there).
- Flushed at: pause, wipeout, game over, app to background / focus lost, quit. Otherwise at most once per second and only while the rider is on the water.

## 6. Voice (AI-generated only)

`GameManager.VoiceRequested` fires with a `VoiceCue { key, priority, text }` for every message shown (tips, falls, popups, trick names, goal done, guidance, game over).
`key` is the prototype's clip name where one exists (`bagsak`, `bagsak-chill`, `bula-chill`, `alanganin`, `balik`, `bumalik`, `gameover`, `spin`) and `null` where no clip has been recorded yet.
**There is no text-to-speech fallback anywhere:** an audio part should play the matching AI-generated clip and stay silent when `key` is null. Priorities follow the prototype (hint 1, trick 2, fall 3, game over 4).
Guidance lines are rate limited to one per `hintCooldown` (10 s). Plain airs have no `spin` clip, so they send `key = null`.

---

## 7. Verification

| Check | Result |
|---|---|
| `node Tools/ParityCheck/score_parity.js all --golden` | **FUZZ OK, SIM OK**: random op sequences and a recorded prototype session, state compared after every op (score, pending, chain, multiplier, comboT, lives, goal, round, best, counters). Mutation runs prove the check fails when the rules drift. |
| `Golden/score/score_ops.json` | 3 recorded sets (all six goals, round 2) replayed by `ScoreTests.Replays_the_prototype_scoring_session_row_by_row` in Unity. |
| `python3 Tools/ParityCheck/ui_layout_check.py` | **LAYOUT OK** on 8 sizes (it found and I fixed one real overlap: the status line over the TALON pad on a 568x320 screen). The C# test asserts the same rules. |
| Brace/paren balance of every `.cs` file; names of every `Str` used by the UI/GameManager exist; Rider events, `RiderEvent` fields, `RiderSim.CanLaunch`, `WaveManager.TryGetWave` signatures read from the source | done |
| **Not verified** | Any Unity compile. The new EditMode tests (`ScoreTests`, `FlowTests`, `SaveTests`, `UiLayoutTests`) were not run. JsonUtility behaviour on damaged text, TextMeshPro API calls (`CreateFontAsset`, `TryAddCharacters`), `InputSystemUIInputModule.AssignDefaultActions`, the pad/UI touch hand-off, haptics on a device, the `VIBRATE` permission, and how everything looks and feels on a phone. An independent review pass over the C# was started but was cut off by a usage limit, so it did not happen. |

Your TEST list, honestly:
- *Both modes start from the menu*: built to; needs a Play run to confirm.
- *Chill never shows score or lives*: `GameManager` never calls `ScoreSystem` in Chill; `HudView` shows only the ride time; `FlowTests.Chill_never_shows_a_failure_message` covers the status texts. Needs a Play run.
- *Score matches the prototype*: verified against the prototype code (above), with the wave-size extras switchable.
- *Save/load after killing the app*: `SaveTests` cover the crash windows; a real kill on a device is still to do.
- *Small phone and tablet*: layout maths verified; on-device feel not.

## 8. Deviations and things to know

- **Fixed prototype quirk:** best score is updated whenever the score rises (including goal bonuses), so a new best is never lost on game over.
- **Chill strings keep the prototype's wording** (including "baliw / bubu / tanga" style lines). Change them in `Loc` if you want softer text, but the recorded voice clips would then not match the text and need re-recording.
- **Haptics:** Android only (`VibrationEffect`), iOS gets the long system buzz on a wipeout only. `Haptics.PermissionAnchor` exists so the build adds `VIBRATE`; if your manifest lacks it, add `<uses-permission android:name="android.permission.VIBRATE"/>`.
- **FLIP** is reserved: `Str.PadFlip` exists, and `UiLayout` keeps room to the left of TALON. No pad is drawn until Part 4.
- `TutorialFlags.PauseTip` is reserved and unused. Tips shown: controls (first start), then one for the chosen mode.
- Auto-pause on focus loss is off in the Editor (`#if !UNITY_EDITOR`).
- Demo mode (menu background) needs `RiderRunMode.Demo` from Part 2: the autopilot is the same one Part 2 uses.
- Popups, the combo "+points" and trick names are composed at event time from the table (no string is created); the compound names ("360 Grab Air") are therefore voiced by trick type, not as one clip.
