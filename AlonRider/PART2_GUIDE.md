# Alon Rider – Part 2: Rider Physics Controller

Port of the rider from `index.html` (the HTML prototype) into a kinematic C# controller on top of the Part 1 ocean.
Same behaviour and tuning numbers first, every number exposed in `RiderConfig`.

> **Read this first: it was not compiled or run in Unity.** The environment this was written in has no Unity or .NET.
> What *was* verified is listed under [Verification](#verification), including what that does and does not prove.
> Expect to fix a few compile errors on first import; the logic has been checked, the syntax has not.

---

## 1. Set up (3 steps)

1. Open the project (Part 1 already set up). Unity compiles `Runtime/Rider`, the new tests and the editor tools.
2. Menu **Alon Rider → Part 2 → 2 Build Rider Test Scene**. It creates `RiderConfig.asset`, opens the Part 1 scene, swaps the free-fly camera for the chase camera and adds the rider. Saved as `Scenes/Part2_RiderTest.unity`.
3. Press Play. **A / D** or **← / →** steer, **W / ↑** PUMP, **S / ↓** STALL-GRAB, **Space** TALON (jump).
   Gamepad: left stick / D-pad steer, West or RT pump, East or LT stall-grab, South jump.
   **F3** toggles the debug HUD, **F4** cycles the target frame rate (60 / 90 / 120 / 144 / uncapped) so you can check smoothness at each display rate.
   Touch: tick *Simulate Touch In Editor* on `RiderTouchInput` to use the mouse as a finger. Pads are bottom-left (◄ ►) and bottom-right (TALON / PUMP / STALL-GRAB column); dragging anywhere else steers.

### ⚠ Unity is left-handed, the prototype is not
Part 1 kept the prototype's world numbers, so in Unity the world is a **mirror image** of the three.js one (the crest is on the rider's *right* when heading +X). The simulation numbers and paths are identical; what changes is what "positive turn" looks like.
`RiderInput.turn > 0` increases yaw, which in Unity is a turn to the **right** (in the prototype it was left). The key mapping already accounts for this, so **A is left and D is right on screen**. Drag-right steers right. Roll sign for the board was derived for the same reason. If a future Part (camera, character) assumes the prototype's handedness, this is where it will bite.

---

## 2. What's in it

| File (`Runtime/Rider`) | Role |
|---|---|
| `RiderConfig.cs` | ScriptableObject, ~180 fields, **defaults = prototype values**, tooltips name the prototype constant. *Reset To Prototype Values* in the context menu. |
| `RiderTypes.cs` | `RiderInput`, `RiderState` (mirrors the prototype's `P`), `RiderWaveContext`, `RiderEvent`, enums. |
| `RiderSim.cs` | **Pure deterministic core**: `Step`, ground step, takeoff, air step, land, tube, falls, assist, autopilot. No engine objects, no randomness, no allocation. |
| `RiderController.cs` | FixedUpdate driver (1/90 s), tracks the current wave, keeps previous + current state, raises C# events, respawn. |
| `RiderView.cs` | LateUpdate: interpolation, board orientation spring, roll, placeholder pose. |
| `RiderInterpolation.cs` | Alpha helper and `AngularSpring` (damped slerp with overshoot). |
| `RiderPlaceholder.cs` | Capsule + board from primitives; crouches; detaches and tumbles on a fall. |
| `RiderInputSource.cs` | Input System actions (built in code), attack/release filter, jump latch. `RiderInputMath` = pure helpers. |
| `RiderTouchInput.cs` | Touch pads, drag-to-steer (deadzone, sensitivity), layout maths, placeholder IMGUI drawing. |
| `RiderSlowMotion.cs` | Big-air slow motion on `Time.timeScale`, eased in and out, owns pause. |
| `RiderTestCamera.cs`, `RiderDebugHud.cs` | Placeholder chase camera and dev HUD (HUD is compiled out of release builds). |

One edit to Part 1: `WaveManager.TryPlaceFocusOnWave(...)` (one method). The wave manager owns the peel line, so a respawn needs it to set `peel = x - 14` and re-seat the rider's Z on the face (prototype `reset()`).

### Frame flow
```
FixedUpdate (1/90 s, execution order)
  WaveManager (-100)  advances waves + peel, publishes the Physics water frame
  RiderController (0) input = provider.SampleFixed(dt)        <- the single RiderInput
                      RiderSim.Step(state, input, wave, cfg)   <- deterministic
                      anchor.position = state (WaveManager's focus)
                      events -> C# events
Update   WaveManager lerps the Render water frame
LateUpdate
  RiderView (-20)     alpha = (timeAsDouble - fixedTimeAsDouble) / fixedDt
                      pose = lerp(prev, cur, alpha), board sampled on the RENDER water
  RiderTestCamera(100) follows the interpolated pose
```
The wave manager's focus is a hidden **anchor transform that holds the physics position**, not the interpolated visual, so the water never depends on frame timing.

---

## 3. Port notes

The order of operations is the prototype's, on purpose. Things that look odd but are intentional:
* `d`, `carry`, `broken` are computed **once at the start of a step**; the ground step uses those (stale by one move) values, as in the prototype. `canLaunch` also sees them.
* A TALON press is applied at the start of the next step (the prototype handled it between steps), so it sees the end-of-previous-step state.
* In demo mode the autopilot reads the stale `d` and the *new* peel, as the prototype does.
* Landing prediction samples the water at `crest + waveSpeed·T + 2.5` on the **current** water, i.e. about `d = 2.5 + 6T`, not `d = 2.5`. That looks like a prototype quirk; it is kept for parity. `landPredictAddsWaveTravel = false` samples at `d = 2.5` instead.
* Spray: events only (`SprayKind.Tail / Takeoff / Land`, with expected particle count as a float). No `Math.random` in the sim; VFX will do their own randomness.

### Deliberate differences from the prototype
| Change | Why | Back to prototype |
|---|---|---|
| **Coyote time 0.10 s** (a press up to 0.10 s *after* the launch zone lapsed still launches big) | You asked for it | `coyoteTime = 0` |
| Tube can require a tube-capable wave | Part 1 marks only Large waves as `tubeCapable` | `tubeNeedsCapableWave = false` (default, prototype behaviour: any wave) |
| Initial `d` is 4.2 instead of the prototype's 0 | Better default; only affects step 1 | The parity test sets 3 to match the prototype |
| Respawn is a flag + event; `AutoRespawn` can be turned off | The game layer owns lives and game over (`OnRespawnDue`) | `AutoRespawn = true` (default) |
| Slow motion eases with a critically damped transition | You asked for ease in **and** out; the prototype only eased out | `slowMoSmoothTime` small |
| Board follows the water with a second-order spring | You asked for lag + overshoot | `boardSpringDamping = 1` |

---

## 4. Events (scoring hooks)

All raised on `RiderController` right after the fixed step that produced them. Tricks are reported **only in Player mode while not fallen** (as the prototype's `trick()`), so the demo autopilot is silent.

| Event | Signature | Notes |
|---|---|---|
| `OnTrick` | `(string name, int points)` | Bottom turn 100, Top turn 150, Snap! 250, Cutback 300, Mini Grab 80, `[n·360 ][Grab ]Air` 300 + 250/s + 500/spin + 180/s grab, `Tube x.xs` 160/s. Base points; the wave's `scoreMultiplier` is in `OnTrickDetailed`. |
| `OnTubeTime` | `(float dt, float totalSeconds)` | every step once the tube is credited (> 0.5 s). `OnTubeStart` once. |
| `OnLand` | `(LandQuality)` Clean / Sketchy / Slam | details (air time, yaw error, spins, grab) in `OnLandDetailed` |
| `OnWipeout` | `(RiderFallState)` Slam / Foam / Back / Front | |
| `OnTakeoff(bool big)`, `OnRespawn`, `OnRespawnDue`, `OnSpray(in RiderEvent)` | | |

Tricks fire from: bottom turn (nose up the face, `d>3.4`, lean>0.5, 0.25 s), top turn / snap (nose down, `d<2.2`, 0.16 s; stall held = Snap), cutback (head back toward the foam, return), mini grab (hop + stall > 0.35 s), air / spin / grab (big air), tube (pocket, speed > 6.5, > 1.2 s).

---

## 5. Input

* Everything goes through one `RiderInput { turn, pump, stallGrab, jumpPressed }` per fixed step.
* Raw device state is read whenever; the **attack/release filter and the jump latch advance only inside `SampleFixed`**, so results do not depend on the display frame rate and a recorded sequence of `RiderInput` replays exactly.
* Analog (stick, drag): deadzone → rescale → `analogCurve` → critically damped attack/release (`analogAttack` 0.05 s, `analogRelease` 0.08 s), snapping to exactly 0 (the sim treats `turn == 0` specially: rail-centering rate, assist).
* Keys / pad buttons are instant, like the prototype (`smoothDigitalSteer` to change). Both ◄ and ► held = 0, as in the prototype.
* Drag-to-steer: full lock after `dragRangeCm` (2.1 cm ≈ the prototype's 80 CSS px) of finger travel, `dragDeadzone`, `dragSensitivity`. Touch layout in dp (`padWidthDp` …), anchored to `Screen.safeArea`.
* Pad drawing is a placeholder IMGUI overlay until the UI part; hit-testing and logic are final.

## 6. Slow motion and interpolation

* `RiderSlowMotion` sets `Time.timeScale` (target 0.55 while a big air is above 0.22 s and not falling fast), transition on **unscaled** time. Pause through `RiderSlowMotion.Paused`, not by writing `timeScale`, or the two will fight.
* `Time.fixedDeltaTime` is left at 1/90: the sim still advances 1/90 s of *simulated* time per step; at 0.55 the steps simply arrive less often in real time and the interpolation fills the gaps.
* Alpha uses `Time.timeAsDouble − Time.fixedTimeAsDouble` (float `Time.time` loses resolution after hours). Cosmetic springs use scaled `deltaTime`, so the board slows with the world.

---

## 7. Verification

### Method
* The prototype's **actual sim code** is sliced out of `index.html` and run headless in Node (`Tools/ParityCheck/proto_harness.js`); nothing is re-typed. 13 scenarios (autopilot, carves, bottom/top/snap, cutback, clean air, 360 grab, slam, sketchy, mini grab, tube, foam, chill, early-press buffering) are driven by feedback controllers, and the **recorded per-step inputs** are saved as golden files (`Tests/EditMode/Golden`, 324 KB) and replayed open-loop.
* No C# compiler was available, so `csharp_mirror.js` is a line-by-line JS transcription of `RiderSim.cs` (config defaults are parsed out of `RiderConfig.cs`). It uses the prototype's `displace` plus Part 1's exact solver (8 relaxation + 3 Newton).

### Results
**1. Port logic vs prototype, same water solver (prototype's 10-iteration relaxation): bit-exact.**
All 13 scenarios: 0.000 m position error, 0.000 yaw error, identical event sequences at identical steps, identical state flags.

**2. Port vs prototype with Part 1's water solver (what Unity will run):**

| scenario | max path error | events | scenario | max path error | events |
|---|---|---|---|---|---|
| s_turns | 0.014 m | same (5) | air_slam | 0.12 m | same (5), ≤1 step |
| bottom_top_snap | 0.007 m | same (7) | air_sketchy | 0.06 m | same (5), ≤1 step |
| cutback | 0.006 m | same (3) | small_hop_grab | 0.001 m | same (3) |
| air_clean | 0.006 m | same (3) | foam_wipeout | 0.002 m | same (4) |
| air_spin_grab | 0.053 m | same (3) | chill_pump | 0.009 m | same (10) |
| air_early_press | 0.29 m | same (3), ≤1 step | demo_autopilot | 0.08 m | none (silent) |
| tube_run | **1.6 m over 18 s** | same (2), exit 10 steps (0.11 s) apart | | | |

The differences are the water solver, not the logic (see 1): Part 1's Newton polish converges where the prototype's relaxation does not (folded water in the tube pocket), so a landing can move by one step and an open-loop ride in the steep pocket drifts. `parity_paths.png` overlays the traces. The C# test uses the criteria calibrated on these runs (events identical in order, ≤3 steps apart (25 for tube), position ≤0.5 m away from event transients (2.5 m for tube_run)).

**3. Hand-written scenarios** (`RiderSimTests`: launch truth table, jump buffer, small hop timing, coyote, landing thresholds, tube gating, foam hold time, respawn rules, determinism): all pass on the mirror.

**4. No jitter at 60 / 90 / 120 / 144 Hz.** Model of Unity's fixed-step loop with ±15 % frame-time noise and a 1 → 0.55 → 1 slow-motion ramp, measuring visual speed per frame ÷ true speed (1.000 = perfectly smooth):

| display | interpolated: min–max, σ | no interpolation: σ |
|---|---|---|
| 60 Hz | 0.998–1.003, 0.15 % | 32 % |
| 90 Hz | 0.998–1.002, 0.10 % | 27 % |
| 120 Hz | 0.999–1.001, 0.07 % | 59 % |
| 144 Hz | 0.999–1.001, 0.06 % | 79 % |

Same numbers with slow motion running; path error against the ideal curve 0.045 mm. The visual lags by exactly one fixed step (11 ms), identically to the water.

### Not verified (needs you in Unity)
* **Compilation** of every C# file, and the EditMode tests running green. The tests encode the criteria above; if `ReplayMatchesPrototype` fails for one scenario, `csharp_mirror.js` tells you whether the C# or the criteria is off (`node parity.js check`).
* Everything touching the engine: Input System actions and touch, `WaveManager.TryPlaceFocusOnWave` with the real wave train (peel, current-wave selection after a respawn), the `RiderView` pose and spring feel, the placeholder meshes, `Time.timeScale` behaviour, real frame pacing (use F3/F4: the HUD shows σ of visual speed live).
* Float32 versus the JS doubles. Branch points near a threshold can flip; the scenarios avoid them, the tolerances leave room.

### Regenerating / re-checking
```
cd AlonRider/Tools/ParityCheck
node parity.js golden           # re-record golden files from index.html
node parity.js check            # mirror vs golden, with the C# test's criteria
PROTO_WATER=1 node parity.js compare   # exactness check with the prototype's own solver
node unit_checks.js             # hand-written scenarios
node interp_model.js            # frame-pacing model
```
If you change `RiderSim.cs`, change `csharp_mirror.js` the same way and re-run these.

---

## 8. Known limitations / next
* **Floating origin** (Part 1 note: planned for the rider part) is **not** done; it was not in the Part 2 list and touches the ocean frames. Positions are `float`; at 20 km (~1 h of riding) resolution is ~2 mm, far below a step's ~9 cm, so it is fine for normal sessions. `WaveManager` still uses float `Time.time` for its own alpha.
* Demo mode has no jumps (the prototype's autopilot has none either).
* Tail-spray events fire every step (≈90/s) with a fractional count; the VFX part should pool.
* `RiderTouchInput` IMGUI drawing allocates a little; replace with real UI.
* Only one rider is supported per `WaveManager` (it has one focus).
