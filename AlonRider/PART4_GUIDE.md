# Alon Rider – Part 4: Realistic Character & Animation

7.5-head Humanoid surfer (`#FFC629` yellow rashguard, boardshorts, fingers, feet, detailed head/face/hair), wet-driven URP Lit shaders with fake AO and Low-tier blob shadow, 13-state Animator Controller (`AR_Rider.controller`) + 2D `StandRide` blend tree, Animation Rigging (`TwoBoneIKConstraint` feet/hands, `MultiAimConstraint` head/eyes, `MultiRotationConstraint` spine twist), damped-spring hair/shorts secondary motion, procedural thruster surfboard + ankle leash, and `RiderAnimator` replacing `RiderPlaceholder` while preserving Parts 1–3.

> **Note:** Same as Parts 1–3, this environment has no Unity/DOTNET CLI; static syntax, brace/JSON balance, zero-allocation hot-path rules, and Animator parameter parity checks ran cleanly, while Unity compilation and Play Mode remain to be run inside Unity Editor.

---

## 1. Setup (3 Menu Steps)

1. Open **Window → Package Manager** and confirm **Animation Rigging** (`com.unity.animation.rigging`) is installed (fixed tech stack package).
2. Run **Alon Rider → Part 4 → 1 Create Visual Config & Materials** (creates `RiderVisualConfig.asset`, `AR_Surfboard.asset`, URP character/surfboard/blob-shadow materials, Humanoid Muscle `.anim` clips, and `AR_Rider.controller`).
3. Run **Alon Rider → Part 4 → 2 Build Character & Surfboard Prefab** (builds `Prefabs/AR_RiderCharacter.prefab` and `Art/AR_SurferAvatar.asset`), then **Alon Rider → Part 4 → 3 Build Part 4 Character Scene** (wires `Part4_CharacterTest.unity`).
4. Press **Play** and switch camera views (**Tab** or pause menu **Sunod / Tabi / Malapit**) and stance (**Regular / Goofy**).

To swap in your own Asset Store / Blender Humanoid FBX later:
- Set FBX **Rig → Animation Type: Humanoid** (all green bone mappings, optional `LeftEye`/`RightEye`).
- Place the FBX instance under `AR_RiderCharacter/RiderBoard/Deck`, select it, and run **Alon Rider → Part 4 → 4 Bind Selected Humanoid FBX To Surf Rig**.

---

## 2. Files Added & Modified

| File | Role |
|---|---|
| `Runtime/Rider/RiderVisualConfig.cs` | ScriptableObject holding every Part 4 tunable with tooltips |
| `Runtime/Rider/SurfboardMeshBuilder.cs` | 4-submesh thruster surfboard (rocker, stringer, stepped kicktail pad, 3 fins, leash plug) + `SurfboardAnchors` |
| `Runtime/Rider/SpringBoneChain.cs` | Zero-GC damped-spring secondary motion (`LateUpdate -10`), off on `QualityTier.Low`, 2 substeps on `High` |
| `Runtime/Rider/RiderProceduralRig.cs` | Drives Animation Rigging IK/Aim/Spine constraints + knee flexion, arm spread, windmill, breathing/sway, Regular/Goofy |
| `Runtime/Rider/RiderProceduralHumanoid.cs` | Built-in 7.5-head (`1.76 m`) Humanoid character + Avatar + 3-tier `LODGroup` + `SurfRig` hierarchy |
| `Runtime/Rider/RiderLeash.cs` | Zero-GC `LineRenderer` surfboard leash (`LateUpdate -5`) clamped above water |
| `Runtime/Rider/RiderAnimator.cs` | Replaces `RiderPlaceholder` (`Update -15`), smooths Animator params, drives `_Wetness` MPB, BlobShadow, wipeout detach, and Part 5/6 hooks |
| `Runtime/Rider/RiderView.cs` (modified) | Runs in `Update(-20)` before `RiderAnimator(-15)` to eliminate 1-frame foot IK lag; supports `SetStance` without negative scaling + `SetBackflipVisualPitch` |
| `Runtime/Shaders/ARCharacterLit.shader` | Custom URP shader with `_Wetness` darkening/smoothness/Fresnel sheen, vertex/tex AO, subsurface wrap |
| `Runtime/Shaders/ARSurfboardLit.shader` | Custom URP fiberglass shader with wax mask roughness, cavity AO, `_Wetness`, clearcoat specular |
| `Runtime/Shaders/ARBlobShadow.shader` | Low-tier soft radial shadow quad |
| `Editor/AlonRiderPart4ClipBuilder.cs` | Generates Humanoid Muscle clips + 13-state `AR_Rider.controller` |
| `Editor/AlonRiderPart4Tools.cs` | Menu builders for configs, materials, prefab, scene, and custom FBX binding |
| `Tests/EditMode/RiderAnimatorTests.cs` | EditMode tests for surfboard submeshes, Humanoid Avatar, Regular/Goofy foot IK + zero GC |
| `.asmdef` (Rider, Editor, Tests.EditMode) | Added `"Unity.Animation.Rigging"` reference |
