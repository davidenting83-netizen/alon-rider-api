# Alon Rider – Part 5: Wipeout, Leash Recovery, Paddle & Wave Catch

Replaces instant wipeout reset in **both Chill and Score** modes (`Score` deducts 1 life at wipeout start; `Chill` has zero penalty) with a smooth, zero-teleport 9-phase recovery cycle:
`Ride -> Wipeout -> Underwater -> Surface -> LeashPull -> Mount -> Paddle -> Catch -> PopUp -> Ride`.

> **Note:** Same as Parts 1–4, this environment has no Unity/DOTNET CLI; static C# syntax, brace/JSON balance, zero-allocation hot-path rules, localization completeness, and parameter parity checks ran cleanly, while Unity compilation and Play Mode remain to be run inside Unity Editor.

---

## 1. Setup (3 Menu Steps)

1. Run **Alon Rider → Part 5 → 1 Create Recovery Config & Underwater Profile** (`Configs/RecoveryConfig.asset` + `Art/AR_UnderwaterProfile.asset`).
2. Run **Alon Rider → Part 5 → 2 Upgrade Character Prefab With Ragdoll** (adds `ConfigurableJoint` humanoid ragdoll onto `Prefabs/AR_RiderCharacter.prefab`).
3. Run **Alon Rider → Part 5 → 3 Build Part 5 Recovery Scene** (builds `Scenes/Part5_RecoveryTest.unity`, enables URP Post Processing + `AudioLowPassFilter` on the main camera, adds global `UnderwaterVolume`, and wires `RecoveryController`, `RecoveryUnderwaterFx`, and `GameManager`).
4. Press **Play** in **Chill** or **Score** mode and wipe out intentionally (slam landing, ride into foam, or outrun/drop behind in Score).

---

## 2. Files Added & Modified

| File | Role |
|---|---|
| `Runtime/Rider/RecoveryConfig.cs` | ScriptableObject holding every Part 5 tunable with tooltips |
| `Runtime/Rider/RiderRagdoll.cs` | `ConfigurableJoint` humanoid ragdoll (`EnsureBuilt`), velocity + tumble inheritance, `OceanSurface.Physics` buoyancy/drag/splash events, smooth zero-pop `DeactivateWithBlend` |
| `Runtime/Rider/RecoveryUnderwaterFx.cs` | Smooth URP `Volume` blend (`ColorAdjustments`, `Vignette`, `ChromaticAberration`, `LensDistortion`), pooled zero-GC bubble `ParticleSystem`, `AudioLowPassFilter` + `AudioMixerSnapshot` blending, splash/gasp audio |
| `Runtime/Rider/RecoveryController.cs` | 9-phase recovery state machine (`Update -25`, `FixedUpdate`), floating board buoyancy, `"Hila!"` hand-over-hand pull, prone mount & alternating paddle, Assist Auto-paddle, duck-dive, `"Huli mo!"` wave catch, `0.48 s` `PopUp`, `<= 12 s` budget |
| `Runtime/Rider/RiderLeash.cs` (modified) | Zero-GC 14-node Verlet rope (`12..16`), `3.4 m` max length, gravity, water buoyancy & contact, `Tension01`, `SampleAlongRope` |
| `Runtime/Ocean/Sim/WaveManager.cs` (modified) | Added `EnsureIncomingRecoveryWave` respecting `minSeparationMeters` so `Paddle` catches within ~12 s |
| `Runtime/Rider/RiderController.cs` (modified) | Added `SimSuspended`, `SetExternalFocus`, and zero-teleport `HandOffFromRecovery` |
| `Runtime/Rider/RiderView.cs` (modified) | Added `SetRecoveryBoardPose` / `ClearRecoveryBoardPose` snapping board spring cleanly on `PopUp -> Ride` |
| `Runtime/Rider/RiderProceduralRig.cs` (modified) | Added dual-hand `SetExternalHandTargets`, alternating `SetPaddleMotion`, and `SetFootIkWeightOverride` |
| `Runtime/Rider/RiderAnimator.cs` (modified) | Added `MountProne`, `ExternalWipeControl`, `Leash` getter, blob-shadow tracking while detached, forwarding IK hooks |
| `Runtime/Rider/RiderTestCamera.cs` (modified) | Smooth water-level Wipeout/Leash framing and pulled-back low Paddle camera revealing incoming `-Z` wave |
| `Runtime/Game/Localization.cs` (modified) | Added Tagalog recovery strings (`Hila!`, `Sagwan!`, `Huli mo!`, `Sampa sa board...`, `Tayo!`) |
| `Runtime/Game/GameManager.cs` (modified) | Wired `RecoveryController` across Chill/Score, removed black screen fade during recovery, triggers Score Game Over after `Surface` when lives reach 0 |
| `Editor/AlonRiderPart5Tools.cs` | Menu builders for `RecoveryConfig`, `AR_UnderwaterProfile`, ragdoll prefab upgrade, and `Part5_RecoveryTest.unity` |
| `Tests/EditMode/RecoveryTests.cs` | EditMode tests for impact underwater scaling, 14-node Verlet zero-GC sampling, ragdoll joints, `<= 12 s` zero-teleport cycle, and Score Game Over after Surface |
| `.asmdef` (Rider, Editor, Tests.EditMode) | Added `"Unity.RenderPipelines.Universal.Runtime"` / `"Unity.RenderPipelines.Core.Runtime"` references |
