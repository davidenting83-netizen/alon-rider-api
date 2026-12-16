# Alon Rider — Part 8: VFX, Audio & Polish

Part 8 upgrades **Alon Rider** with a cohesive visual, audio, UX, and balance pass designed for 60 fps Android mobile devices (zero VFX Graph, zero runtime GC allocations).

---

## 1. Quick Setup in Unity

1. Open the project in Unity 6 LTS / 2022.3 LTS.
2. Run **Alon Rider > Part 8 > 1 Create Part 8 VFX, Audio, Mixer & Balance Assets**:
   - Creates `Configs/VfxConfig.asset` & `Configs/AudioConfig.asset`
   - Generates `Audio/AR_AudioMixer.mixer` (`Master -> Ocean, SFX, Ambience, UI, ChillMusic` + snapshots `AboveWater`, `Underwater`, `Paused`)
   - Upgrades `Art/AR_UnderwaterProfile.asset` (deep ocean color grading, subtle lens distortion, vignette, chromatic aberration)
   - Reapplies updated `OceanLookConfig.asset` water polish uniforms to `AR_Ocean.mat` and `AR_OceanLow.mat`
   - Applies `[ContextMenu("Apply Part 8 Balance Pass")]` to `WaveSize_*`, `WaveSpawnConfig`, `RiderConfig`, and `GameConfig`
3. Run **Alon Rider > Part 8 > 2 Build Part 8 Polish Scene**:
   - Opens `Part7_CameraFeelTest.unity` (building earlier scenes automatically if missing)
   - Adds & wires `RiderVfxController`, `AlonAudioManager`, and `GameAudioBridge`
   - Saves `Scenes/Part8_PolishTest.unity` and places it **first** in Build Settings
4. Open **Window > General > Test Runner > EditMode** and click **Run All** — confirm all tests (including `PolishAudioVfxTests`) are green.

---

## 2. Architecture Summary

### Pooled Particle VFX (`RiderVfxController` + `VfxConfig`)
- Pure `ParticleSystem` pooling (zero VFX Graph overhead on mobile GPUs), soft procedural spray/bubble textures (`VfxProceduralTextures`):
  1. `VFX_TailSpray` — carve tail spray & snap bursts from `RiderController.OnSpray`
  2. `VFX_RailCarveSpray` — continuous inside-rail spray scaled by lean & speed + alternating paddle hand splashes
  3. `VFX_WakeFoamTrail` — water-hugging foam wake behind the board & paddling swimmer
  4. `VFX_WaveLipMist` — breaking curl mist near the active peel line
  5. `VFX_SplashBurst` — takeoff, landing, wipeout, Diskarsya slam, and recovery splashes
  6. `VFX_TubeSpray` — barrel mist inside tube (`tubeV`)
  7. `VFX_DragHandSpray` — trailing hand rooster spray tracking `RiderProceduralRig.TrailHandWorldPos`
  8. `VFX_UnderwaterBubbles` — rising bubbles synced with `RecoveryUnderwaterFx`
- Automatically listens to `QualityTierManager.TierChanged`:
  - **Low**: 35% cap/rate scale, lip mist & drag-hand spray disabled cleanly
  - **Medium**: 70% cap/rate scale, all core emitters active
  - **High**: 100% cap/rate scale

### Water Polish (`AROcean.shader`, `AROceanShading.hlsl`, `OceanLookConfig`)
- Dual scrolling foam detail (`_FoamDetail`) breaking up tile repetition on broken whitewater
- Enhanced wave lip shading (`_LipPolish`): under-lip occlusion, crest curl rim highlight, and deeper translucent lip glow
- High-tier-only animated dual-tap seabed/face caustics (`_CausticsParams`, enabled solely when `WaterShaderLevel.Full` -> `AR_CAUSTICS` local keyword; disabled on Low/Medium)
- Soft broken-foam shoreline edge smoothing into flat water

### Audio (`AudioConfig`, `AlonAudioManager`, `GameAudioBridge`, `ProceduralAudioBank`)
- Ships out of the box with zero-GC procedural placeholders so every cue works immediately before importing external audio!
- `AudioMixer` bus structure: `Ocean`, `SFX`, `Ambience`, `UI`, `ChillMusic` under `Master`, with smooth transitions across **`AboveWater`**, **`Underwater`** (low-pass muffled immersion + ambient duck), and **`Paused`** snapshots (plus camera `AudioLowPassFilter` fallback).
- Dynamic modulation:
  - Wave roar crossfades Small vs Large wave layers by `WaveSizeClass`, wave amplitude, and distance to focus, plus deep barrel wash inside tubes.
  - Carve spray loop pitch & gain scale smoothly with board speed and rail lean (mutes in air/recovery).
  - Coastal wind bed + intermittent distant seagulls above water.
  - Optional gentle acoustic island music in **Chill** mode (toggleable anytime via **Pause > Musika**).

### UX, Accessibility & Colorblind Safety
- Contextual one-time tutorials (`TurnTip` -> `PumpTip` -> `JumpTip` -> `FlipTip` -> `ChillTip` / `ScoreTip`) persisted in `SaveData`.
- Accessible minimum `AutoSize` limits (`>= 10.5–12 pt`) and darker readable `TipChip`/`Chip` backdrops over sunlit ocean foam.
- **Okabe-Ito colorblind-safe** backflip landing indicators (`UiTheme`):
  - Ready / Safe Zone = bright cyan + physical radial bracket ticks (`FlipTickL` / `FlipTickR`) + `"OK!"` text redundancy
  - Spinning = high-luminance amber-gold
  - Blocked (`Mababa pa!`) = high-contrast vermilion + clear label

---

## 3. External Audio Assets & Licensing Guide

Whenever you replace the procedural placeholders in `Configs/AudioConfig.asset`, **verify the exact license of every track before publishing to Google Play** (do not assume any "free" sound on a site is royalty-free or non-attribution!).

| Slot in `AudioConfig` | Needed Sound | Recommended Format & Notes | License Verification Checklist |
|---|---|---|---|
| `oceanRoarSmallLoop` | Crisp rolling small-surf whitewater loop (4–8 s, seamless) | Vorbis 60%, `Streaming` or `Compressed In Memory` | Verify **CC0** (Public Domain) or commercial Royalty-Free (no NC/SA share-alike restrictions) |
| `oceanRoarLargeLoop` | Deep booming big-wave surf & lip rumble loop (5–10 s, seamless) | Vorbis 60%, Stereo or Mono | Verify commercial use + no attribution required (or add credits screen) |
| `carveSprayLoop` | Continuous board rail slicing / water hiss (2–4 s, seamless) | Vorbis 65%, Mono | Avoid clips sampled from copyrighted broadcasts |
| `tubeBarrelLoop` | Hollow echoing barrel / cavern surf roar (3–6 s, seamless) | Vorbis 60%, Mono | Verify CC0 / paid store EULA |
| `windAmbienceLoop` | Light warm tropical coastal breeze (6–10 s, loopable, low rumble cut < 80 Hz) | Vorbis 55%, Stereo | High-pass below 80 Hz so phone speakers don't distort |
| `chillMusicLoop` | Mellow warm acoustic guitar / ukulele / island marimba loop (~80–90 BPM) | Vorbis 70%, `Streaming` (Save RAM) | **CRITICAL**: Never use "Creative Commons NonCommercial (CC-BY-NC)" or YouTube/TikTok "free beats" — obtain explicit commercial sync license (CC0, Unity Asset Store Standard EULA, or commissioned) |
| `seagullClip` | 1–2 distant coastal gull calls (dry, minimal wind noise) | ADPCM / Vorbis 70%, Mono (`Force To Mono`) | Prefer CC0 (e.g., Freesound CC0 filter strictly checked) |
| `splashClip`, `landingCleanClip`, `landingSketchyClip` | Punchy board slap on water, heavy wipeout splash, sketchy chop | ADPCM (lowest CPU overhead for frequent one-shots), `Decompress On Load`, Mono | Trim silence from start (< 5 ms latency) |
| `takeoffClip`, `paddleStrokeClip`, `leashPullClip`, `gaspClip` | Quick air lip release, hand dip in water, wet cord taut pull, quick breath gasp | ADPCM / Vorbis 70%, `Force To Mono` | Keep peak at `-3 dBFS` so phone speakers never clip |
| `uiClickClip`, `trickChimeClip`, `goalCompleteClip`, `newBestClip`, `gameOverClip`, `comboBankClip` | Subtle water-drop/wood click & warm marimba stingers | ADPCM, Mono | Verify single-game / multi-title commercial terms |

### Recommended Android Audio Import Settings
- **Frequent short SFX (`<= 1.5 s`)**: `Force To Mono = ON`, `Load Type = Decompress On Load`, `Compression Format = ADPCM`.
- **Loops (`2–10 s`)**: `Load Type = Compressed In Memory`, `Compression Format = Vorbis`, `Quality = 60%`.
- **Music loop (`> 10 s`)**: `Load Type = Streaming`, `Compression Format = Vorbis`, `Quality = 70%`.
- Avoid `AudioClip` peaks above `-1.5 dBFS` to prevent hardware limiter pumping on budget Android phone speakers.
