# Alon Rider – Part 1: Project Setup and Ocean System

Unity 6 LTS (6000.3 recommended, 6000.0 works if its Android SDK dropdown offers API 36), URP, C#.
**Status:** written and reviewed offline. It has **not been compiled or run inside Unity yet** (no Unity in my environment). The wave maths were validated numerically in Python (see §9). Expect to spend a few minutes fixing small compile or API-name issues on first import; tell me the exact Console messages and I will fix them in Part 2's turn.

---

## 1. What is in the package

```
Assets/AlonRider/
  Runtime/
    Core/      PhysicsTiming, QualityTierConfig, QualityTierManager          (AlonRider.Core)
    Ocean/
      Config/  OceanConfig, WaveSizeConfig, WaveSpawnConfig, OceanLookConfig, SkyConfig
      Math/    OceanFrame, OceanMath, OceanBatchJobs (Burst), OceanSurface   (CPU sampling)
      Sim/     WaveScheduler, WaveManager
      Render/  OceanRenderer, OceanMeshBuilder, OceanNoiseTexture, OceanShaderIds, SkyController
      Debug/   OceanDebugCompare, FreeFlyCamera, WaveGizmos, OceanFloater, OceanDebugHud
    Shaders/   AROcean.hlsl  ARCommon.hlsl  AROceanProps.hlsl  AROceanShading.hlsl
               AROcean.shader  AROceanLow.shader  ARSky.shader  OceanCompare.compute
    Rider/ Game/ UI/ Audio/   (empty assemblies, ready for later parts)
  Editor/      AlonRiderProjectSetup, AlonRiderPart1Assets, AlonRiderPart1SceneBuilder, OceanDebugCompareWindow
  Tests/EditMode/  OceanMathTests, WaveSchedulerTests
```

Assembly dependency direction: `Core ← Ocean ← Rider ← Game ← UI`, `Core ← Audio`. The Editor and Test assemblies are Editor-only.

---

## 2. Fast path (recommended)

1. Unity Hub → install **Unity 6.3 LTS** with modules *Android Build Support + OpenJDK + Android SDK & NDK Tools*. In Unity Hub / SDK Manager make sure **Android API 36 (Android 16) platform** is installed.
2. New project from the **Universal 3D** template (URP). Name it AlonRider.
3. Window → Package Manager → Unity Registry: confirm/install **Input System**, **Burst**, **Mathematics**, **Collections**, **Test Framework**, **Universal RP** (all normally already present). Do not pin versions; take the default for your Unity version. (Cinemachine, Animation Rigging, Adaptive Performance come in later parts.)
4. Copy the `Assets/AlonRider` folder from the zip into the project's `Assets`. Wait for compilation and shader import. **Any red Console error must be fixed before continuing.**
5. Menu **Alon Rider → Part 1 → Run All Steps**. It runs, in order:
   1. *Apply Project Settings*
   2. *Create URP Assets And Quality Levels*
   3. *Create Config Assets And Materials*
   4. *Build Ocean Test Scene* (saves `Assets/AlonRider/Scenes/Part1_OceanTest.unity`)
6. If Unity asks to restart (Active Input Handling was switched to the new Input System), accept, reopen the project, and run **Alon Rider → Part 1 → 4 Build Ocean Test Scene** again.
7. Open `Part1_OceanTest`, press Play. Right-mouse + WASD/QE flies the camera (Shift = fast).

---

## 3. What "Apply Project Settings" sets (and where to see it)

| Setting | Value | Where |
|---|---|---|
| Fixed Timestep | 1/90 = 0.011111 s; Maximum Allowed Timestep 0.05 | Project Settings → Time (also re-applied at runtime by `PhysicsTiming`) |
| Color Space | Linear | Player → Other Settings |
| Scripting Backend / Arch | IL2CPP, ARM64 only, IL2CPP Release, Managed stripping Medium | Player → Android → Other Settings |
| Graphics APIs | Vulkan first, OpenGLES3 fallback (auto API off) | Player → Android → Other Settings |
| Min API / Target API | 28 (Android 9) / 36 (Android 16) | Player → Android. Play requires target 36 for new apps and updates from 31 Aug 2026 |
| Build format | Android App Bundle (AAB) | Build Profiles / Build Settings |
| Orientation | Auto-rotate, landscape left+right only | Player → Resolution and Presentation |
| Optimized frame pacing | On | Player → Android |
| Render outside safe area | On (edge-to-edge is enforced from API 35; UI will handle the safe area itself) | Player → Android |
| Active Input Handling | Input System Package (New) | Player → Other Settings (restart) |

To change min SDK: edit `MinSdk` at the top of `AlonRiderProjectSetup.cs` and run step 1 again.

### URP assets / quality levels (step 2)

| | Low | Medium | High |
|---|---|---|---|
| Quality level index | 0 | 1 (default on Android) | 2 |
| MSAA | off | 2x | 4x |
| HDR | off | off | **on** |
| Render scale | 0.70 | 0.85 | 1.00 |
| Main light shadows | off | 1024, 20 m, 1 cascade, hard | 2048, 30 m, 2 cascades, soft |
| SRP Batcher | on | on | on |
| Depth / Opaque texture | off | off | off |
| Additional lights | off | off | off |

All three share one Forward renderer with Native Render Pass on and Depth Priming off. Water mesh / shader level per tier lives in `QualityTierConfig` (§7).

> The URP and quality fields are written by property name through `SerializedObject`. If your URP version renamed one, the Console shows `Property 'm_xxx' not found ... set it by hand`; the table above tells you the intended value.

---

## 4. Manual setup (what the scene builder does, in case you want to build it yourself)

Create configs via **Assets → Create → Alon Rider → …**: `Ocean/Ocean Config`, three `Ocean/Wave Size Config` (set *Size Class* and click the component's ⋮ → **Reset** to load that class's defaults), `Ocean/Wave Spawn Config` (drag the three size configs into Small/Medium/Large), `Ocean/Ocean Look Config`, `Ocean/Sky Config`, `Core/Quality Tier Config`. Create materials using shaders `AlonRider/Ocean`, `AlonRider/Ocean Low`, `AlonRider/Sky`.

Scene objects:

| GameObject | Components → fields |
|---|---|
| **Main Camera** (tag MainCamera) | Camera: Clear Flags *Skybox*, near 0.1, far **1500**, FOV 62. `FreeFlyCamera`. URP Additional Camera Data: Post Processing off |
| **Systems** | `QualityTierManager`: Config = QualityTierConfig; for Editor testing tick *Force Tier* and pick High |
| **Sun** (Directional Light) | `SkyController`: Config = SkyConfig, Sun Light = this light, Sky Material = AR_Sky |
| **Ocean** | `WaveManager`: Ocean = OceanConfig, Spawn = WaveSpawnConfig, Focus = Main Camera. `OceanRenderer`: Look = OceanLookConfig, Tier Config = QualityTierConfig, Full Material = AR_Ocean, Low Material = AR_OceanLow, Follow = Main Camera. `WaveGizmos`: Waves = Ocean |
| **DebugTools** | `OceanDebugCompare`: Compute = OceanCompare.compute, Waves = Ocean. `OceanDebugHud`: Waves, Ocean Renderer, Compare |
| **Probes** (15 spheres, scale 1.2, colliders removed) | `OceanFloater` on each, Height Offset 0; X in {-28…28}, Z in {0, 18, 36} |

The ocean mesh is created by `OceanRenderer` at runtime (child "OceanSurface"); it is not in the scene.

**Important script order:** `WaveManager` has `DefaultExecutionOrder(-100)` so the water is stepped before any other FixedUpdate; `OceanRenderer` is +100 so it uploads after everything has moved. Later parts must not change these.

---

## 5. How the CPU and GPU stay identical

- One data block: `OceanFrame` = 31 `float4` (layout documented at the top of `AROcean.hlsl`). `WaveManager` fills it from `OceanConfig` + live wave state. The **same floats** are read by `OceanMath` (CPU) and uploaded with `Shader.SetGlobalVectorArray` (GPU).
- `OceanMath.Displace` and `AR_Displace` in `AROcean.hlsl` are line-by-line the prototype's `displace()`; `OceanMath.Solve` is the prototype's `surface()` iteration (see §9 for the one improvement). Normals use the prototype's finite difference (`cross(b,a)`, eps 0.12) on both sides.
- Time: both sides use the frame's float time. Frames: **FixedUpdate → Physics frame**, **everything else → Render frame** (interpolated, exactly what the GPU draws this frame). `OceanSurface.GetHeight/GetSurface` pick automatically via `Time.inFixedTimeStep`.
- Diagnostic: **Alon Rider → Debug → CPU vs GPU Compare** (Play mode) runs the real HLSL on a compute shader against the C# and prints the maximum difference. Pass limits: Displace < 2 mm, height < 3 mm.

Public API for later parts:

```csharp
float h  = OceanSurface.GetHeight(x, z);
float h2 = OceanSurface.GetSurface(x, z, out float3 n);          // height + unit normal
OceanSurface.SampleSurfaceBatch(xzArray, resultsArray);           // Burst, (nx,ny,nz,h) per point
OceanSurface.SampleHeightBatch(xzArray, heightsArray);            // Burst
waveManager.TryGetCurrentWave(out WaveInfo w);                    // size, crestZ, peelX, distanceFromCrest, scoreMultiplier, tubeCapable
waveManager.TryGetUpcomingWave(out WaveInfo next);
waveManager.CurrentWaveChanged += slot => { };
```

---

## 6. Wave system behaviour (WaveManager)

- **Pool**: 3 slots. Wave z moves +Z at `OceanConfig.waveSpeed × size.speedScale` (6 m/s).
- **Sizes** (defaults; all editable in the three `WaveSize_*` assets):

| | Small | Medium | Large |
|---|---|---|---|
| Height range (m) | 1.4–2.0 | 2.4–3.2 (prototype 3.1) | 3.8–5.0 |
| Front / back width (m) | 3.0 / 7.0 | 3.8 / 8.5 | 4.6 / 10.5 |
| Lean (m) | 0.6 | 1.5 | 1.9 |
| Peel speed (m/s) | 4.5 | 6.1 | 7.4 |
| Tube capable | no | no | **yes** |
| Score multiplier | ×1.0 | ×1.25 | ×1.6 |

- **Spacing**: gap between crests is 14–24 s of travel (84–144 m of calm water at 6 m/s). Inside a set the gap is drawn from the shorter 60 % of the range, between sets from the longer 40 %, so waves bunch into sets with a lull after each. Hard minimum separation 60 m.
- **Sets**: weighted patterns (Small-Small-Large, Small-Medium-Large, Medium-Medium-Large, Small-Small-Medium, Medium-Small-Medium, Small-Medium-Medium-Large). A Large is never placed right after a Large (downgraded to Medium, also across set borders). First wave of a session is forced Medium, 70 m away (≈12 s).
- **Spawn / recycle (no popping)**: new waves are placed up to 300 m behind the focus, in the haze, and grow from flat over 6 s (amplitude fade applied identically on CPU and GPU, so the physics never sees a wave the eye cannot). Waves that have passed more than 200 m ahead sink back into the swell over their last 40 m and are recycled.
- **Peel**: until a wave arrives (crest within 5 m of the focus), its peel line slides to stay 14 m left of the focus so a rideable shoulder is always waiting; then it runs at the size's peel speed with the prototype's wobble. The prototype's "peel may not lag more than 42 m" rule applies to the current wave.
- **Current-wave selector**: a wave is rideable while `-10 ≤ d ≤ 17` (`d` = focusZ − crest line at the focus X; these are the prototype's "naiwan" / "lumayo" limits). Best = closest to d = 2.5. A different wave only wins when better by 4 m, and the current one is kept up to 4 m outside the window → no flicker. `UpcomingSlot` = nearest wave still approaching.

---

## 7. Tunables you can adjust (all are Inspector fields with tooltips)

| Asset | What |
|---|---|
| **OceanConfig** | gravity 9.81, wave speed 6.0; the 5 swells (direction, length, height, steepness, phase; up to 8); bend (1.3, 0.035, 0.6, 0.011, 1.3); broken range −7…2, height loss 0.42; pocket 2/7/0.45; lean reduction 0.8; height variation 0.92/0.08/0.07; broken-surface ripple (0.34, 0.28, 2.1, 7.0, 1.7, 5.0, 2.6); peel wobble 0.9/0.23, start offset −14, max lag 42; solver (iterations, relaxation 0.85/0.8, tolerance, Newton steps), normal epsilon 0.12 |
| **WaveSize_Small/Medium/Large** | height range, front/back width, lean, speed scale, peel speed, tube capable, score multiplier. Shows an estimated "min Jacobian": keep above 0.15 or the surface folds and the solver degrades |
| **WaveSpawnConfig** | gap min/max seconds (14/24), in-set span, between-set start, minimum separation, set patterns and weights, seed (0 = random), first-wave size/distance, spawn distance 300, fade-in 6 s, recycle distance 200/fade 40, crest shift range, peel follow/release/speed, ride window −10/17, pocket 2.5, hysteresis 4 |
| **OceanLookConfig** | every colour and foam constant from the prototype fragment shader (display-space values, see §8) |
| **SkyConfig** | sun direction (0.72, 0.30, −0.50), light colour/intensity (1.15), gradient colours, clouds, ambient (0.85), fog distance 260 |
| **QualityTierConfig** | per tier: ocean grid resolution (120/170/240), mesh inner/outer extent (18+222 / 24+316 / 26+374 m), water shader level, noise size, target FPS (30/60/60), auto-detect RAM/core thresholds |
| **URP assets** `AR_URP_*` | MSAA, HDR, render scale, shadows (§3) |

Live editing: changes made in Play mode to OceanConfig / Look / Sky are picked up the same frame.

---

## 8. Deviations from the prototype and design decisions (please read)

1. **Inverse solver**: the prototype's relaxation (×0.85 / ×0.8) is kept, but 10 plain iterations leave up to **8 cm** horizontal error on a 5 m wave (→ a floater visibly off the surface). I measured this numerically. The CPU now does 8 relaxation iterations followed by up to 3 guarded Newton steps (skipped where the surface is folded): worst error **< 0.3 mm** on all size classes. Set `Newton Steps = 0`, `Relax Iterations = 10` for pure prototype behaviour.
2. **Large wave retuned**: the prototype's lean/width ratio at H 5 m folds the surface and makes any inverse unreliable, so Large uses front width 4.6 and lean 1.9 (the validator warns when you break this).
3. **Colour**: the prototype's colours are display-space (its shader wrote straight to the canvas). The shaders do all maths in that space and convert once at the end (`AR_ToWorking`), so the look is identical in Linear and Gamma. The project is **Linear** (better for the realistic character and PBR later). Colours are `Vector4` fields on purpose (a `Color` field would be gamma-converted).
4. **Noise**: the prototype's per-pixel hash noise (~12 noise evaluations) is replaced by one 256² tileable texture generated at startup by a Burst job (no art asset): R/A = fbm, G/B = ripple gradient. It repeats every 32 noise cells (≈ 19 m for the main lace layer); if you see repetition on large foam fields, raise `foamE.z/w` slightly or tell me and I will add a second scale.
5. **Normals** are computed in the vertex shader (3 displacement evaluations per vertex) and interpolated; fine detail comes from the ripple texture. The prototype did 3 evaluations *per pixel*, which is too heavy for the target phones.
6. **"Depth-based" colour**: the prototype has no seabed, so there is no scene depth. Body colour is blended by wave height/orientation and the thin-crest transmission term, which gives the same teal-to-dark look without a depth texture (saves a full-screen pass). Shore/shallow water would need a depth or distance field later.
7. **Water is opaque and has no shadow/depth pass.** Keep *Depth Texture* off (it is). If a later part needs the camera depth texture, add a DepthOnly pass first.
8. **Single-sample CPU calls** (`GetHeight`, `GetSurface`) are plain C# compiled by IL2CPP, not Burst: no allocation, up to ~20 displacement evaluations each (typically far fewer thanks to the early exit). The **batch** methods use Burst jobs. (Calling Burst function pointers per single sample costs more than it saves.)
9. **Medium tier** uses `AlonRider/Ocean` with the `AR_LITE_DETAIL` keyword (one ripple layer, no swell foam/streak); **Low** uses `AlonRider/Ocean Low` (no ripples, no cloud noise in reflection/haze, one foam layer, 120×120 mesh).
10. **MSAA**: Low is off (render scale 0.70 instead), Medium 2x, High 4x. Say so if you want 2x on Low.
11. **Per-wave crest shift** (default 300 m) shifts each wave's bend pattern so the three crests are not copies. Set `Crest Shift Range = 0` for exact prototype crest shape.
12. **Known limitation – long sessions**: wave z grows 6 m/s and the rider travels with it (21 km per hour). Float precision degrades around 100 km (~4.5 hours of continuous riding). A floating origin is planned for the Rider part, not Part 1.
13. The prototype's second fill light is replaced by the trilight ambient (one directional light only, cheaper on mobile).
14. No player-facing text exists in Part 1 (the debug HUD is developer-only and stripped from release builds); the localization table arrives with the first UI part.

---

## 9. Numerical validation I ran (Python port of the prototype formulas)

Horizontal error of the inverse solve over 200k–300k random points per profile (worst case):

| Profile | Prototype 10 iter | 24 iter | **Shipped: 8 + 3 Newton** |
|---|---|---|---|
| Small H 1.7 | 2.4 mm | 0.0 | 0.0 |
| Medium H 3.1 | 40.7 mm | 2.1 mm | **0.01 mm** |
| Large H 4.4, lean 2.0 | 78.9 mm | 8.5 mm | – |
| Large H 5.0, front 4.6, lean 1.9 (shipped) | – | 3.7 mm | **0.01 mm** |
| Lean 2.4 / front 4.0 (folds) | 251 mm | 69 mm | rejected profile |

The unit-test thresholds (1.5 mm) were re-checked against the same port.

---

## 10. Required assets and licences

**You must provide: nothing.** Part 1 needs no models, textures or audio (noise texture and sky are generated in code).

| Item | Licence note |
|---|---|
| All code and shaders in this package | Written for your project; no third-party code |
| Unity packages (URP, Input System, Burst, Mathematics, Collections, Test Framework) | Unity Companion / Unity package licence, free to ship inside a Unity game |
| Prototype maths | Yours (your HTML reference) |
| Google Play | Developer account (one-time fee); target API 36 |

---

## 11. Test checklist

Automated (Window → General → Test Runner → EditMode → Run All; 13 tests):
- [ ] Inverse solver residual < 1.5 mm for Small, Medium ×2, Large
- [ ] Normals unit length, facing up on the Medium wave
- [ ] Single swell matches the prototype formula; Medium crest peak is 3.1 m
- [ ] Frame interpolation endpoints exact
- [ ] Scheduler: never two Large in a row (20 000 draws); gaps within 14–24 s; lulls longer than in-set gaps; same seed = same order

In the test scene (Play):
- [ ] **Fixed timestep**: Project Settings → Time shows 0.01111; `Time.fixedDeltaTime` prints 0.011111
- [ ] **Three sizes with gaps**: watch the HUD 3 minutes (set `WaveSpawnConfig.seed` to 1 for repeatability). Sizes Small/Medium/Large all appear; a stopwatch between crests passing the camera line is 14–24 s; flat calm water between waves; never L then L
- [ ] **Sphere test**: all 15 red spheres sit half-sunk on the water at all times, including while a wave face / lip / foam passes over them. Turn on Scene-view Gizmos to see crest (yellow = current) and peel (red) lines
- [ ] **CPU vs GPU**: Alon Rider → Debug → CPU vs GPU Compare → *Run comparison* three times at different moments (wave on screen): PASS, Displace < 2 mm, height < 3 mm, unconverged count ≈ 0
- [ ] **No popping**: fly 200 m toward the horizon: new waves appear as low swell in the haze and grow over ~6 s; fly forward past passed waves: they sink away, never vanish abruptly. Reset with the WaveManager context menu *Reset Waves*
- [ ] **Selector**: fly through a wave face; the HUD `*` marker moves to that wave once, stays while you hover inside the face, and never flickers
- [ ] **Quality tiers**: on `OceanRenderer` tick *Override Tier* and cycle Low/Medium/High; mesh density and foam detail change, no errors
- [ ] **Device**: Build Profiles → Android, tick *Development Build*, build AAB/APK. On a Snapdragon 6-class phone read the HUD: target ≥ 58 fps on Medium (60 target), ≥ 28 on Low. If Medium misses, switch the tier to Low and report the HUD numbers to me
- [ ] No GC allocations in steady state: Profiler → CPU → GC Alloc column stays 0 B for `WaveManager`, `OceanRenderer` (the HUD allocates; turn it off when profiling)

---

## 12. If something goes wrong

| Symptom | Likely cause / fix |
|---|---|
| Pink water | Shader compile error: open `AROcean.shader` in the Project, read the Inspector's error list; send it to me |
| `Shader 'AlonRider/Ocean' not found` in step 3 | Same as above (shader failed to compile) |
| Water flat / no waves | `WaveManager` not enabled (missing config → Console error), or `OceanRenderer` Follow empty |
| Spheres float above/below the water | `OceanFloater` runs in LateUpdate; do not move the sphere in FixedUpdate. Compare tool should be run first |
| Sky black in Scene view | Material AR_Sky not assigned on `SkyController` |
| `m_xxx not found` warnings in step 2 | URP field renamed in your version, set per §3 table by hand |
| Compare tool: "no compute shader support" | Editor running with an API without compute (e.g. OpenGL core on old Mac); use DX11/Vulkan/Metal |
