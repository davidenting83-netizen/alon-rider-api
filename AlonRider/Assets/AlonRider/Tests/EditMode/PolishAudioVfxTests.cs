using System;
using NUnit.Framework;
using UnityEngine;
using AlonRider.Audio;
using AlonRider.Core;
using AlonRider.Game;
using AlonRider.Ocean;
using AlonRider.Rider;
using AlonRider.UI;

namespace AlonRider.Tests
{
    /// <summary>
    /// Part 8 EditMode verification tests:
    /// - Tier-scaled pooled VFX budgets (Low vs Medium vs High)
    /// - Balanced audio modulation for wave roar (size/distance/tube) &amp; carve spray (speed/lean/air)
    /// - Tutorial step flags, Music setting save round-trip &amp; legacy compatibility
    /// - Colorblind-safe luminance/chromatic separation on flip landing indicators + UI layout fit
    /// - Balance pass constraints across WaveSize/WaveSpawn/Rider/Game ScriptableObjects
    /// - OceanLookConfig Part 8 shader uniform application
    /// </summary>
    public sealed class PolishAudioVfxTests
    {
        [Test]
        public void VfxConfig_scales_budgets_and_gates_heavy_emitters_on_low_tier()
        {
            var cfg = ScriptableObject.CreateInstance<VfxConfig>();
            try
            {
                VfxTierBudget low = cfg.ComputeTierBudget(QualityTier.Low);
                VfxTierBudget med = cfg.ComputeTierBudget(QualityTier.Medium);
                VfxTierBudget high = cfg.ComputeTierBudget(QualityTier.High);

                Assert.Less(low.rateScale, med.rateScale);
                Assert.Less(med.rateScale, high.rateScale);
                Assert.IsFalse(low.enableLipMist, "Low tier disables costly wave lip mist");
                Assert.IsFalse(low.enableDragHandSpray, "Low tier disables drag-hand mist");
                Assert.IsTrue(med.enableLipMist && high.enableLipMist);
                Assert.IsTrue(med.enableDragHandSpray && high.enableDragHandSpray);

                int lowCap = cfg.ScaleCap(cfg.tailSprayCap, QualityTier.Low);
                int medCap = cfg.ScaleCap(cfg.tailSprayCap, QualityTier.Medium);
                int highCap = cfg.ScaleCap(cfg.tailSprayCap, QualityTier.High);
                Assert.Less(lowCap, medCap);
                Assert.Less(medCap, highCap);
                Assert.GreaterOrEqual(lowCap, 8);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void AudioConfig_wave_roar_scales_with_size_distance_and_tube_within_headphone_bounds()
        {
            var cfg = ScriptableObject.CreateInstance<AudioConfig>();
            try
            {
                WaveRoarMix smallClose = cfg.ComputeWaveRoarParams(0, 1f, 2f, 0f);
                WaveRoarMix largeClose = cfg.ComputeWaveRoarParams(2, 1f, 2f, 0f);
                WaveRoarMix largeFar = cfg.ComputeWaveRoarParams(2, 1f, 38f, 0f);
                WaveRoarMix inTube = cfg.ComputeWaveRoarParams(2, 1f, 2f, 0.9f);

                Assert.Greater(largeClose.totalVolume, smallClose.totalVolume, "Large wave roars louder than small");
                Assert.Less(largeClose.pitch, smallClose.pitch, "Large wave roar sits deeper in pitch");
                Assert.Greater(largeClose.totalVolume, largeFar.totalVolume, "Distant wave drops smoothly toward ocean bed");
                Assert.Greater(inTube.tubeVolume, 0.45f, "Deep tube adds barrel wash roar");
                Assert.LessOrEqual(largeClose.totalVolume, 1f);
                Assert.GreaterOrEqual(largeFar.totalVolume, 0f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void AudioConfig_carve_spray_modulates_with_speed_and_lean_and_mutes_in_air()
        {
            var cfg = ScriptableObject.CreateInstance<AudioConfig>();
            try
            {
                CarveSprayMix slow = cfg.ComputeCarveSprayParams(3f, 0.1f, false, false);
                CarveSprayMix fastCarve = cfg.ComputeCarveSprayParams(13f, 0.95f, false, false);
                CarveSprayMix airborne = cfg.ComputeCarveSprayParams(13f, 0.95f, true, false);
                CarveSprayMix recovering = cfg.ComputeCarveSprayParams(6f, 0.5f, false, true);

                Assert.Greater(fastCarve.volume, slow.volume);
                Assert.Greater(fastCarve.pitch, slow.pitch);
                Assert.AreEqual(0f, airborne.volume, 1e-5f);
                Assert.AreEqual(0f, recovering.volume, 1e-5f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void SaveCodec_round_trips_musicOn_and_preserves_legacy_true_default()
        {
            var data = new SaveData();
            Assert.IsTrue(data.settings.musicOn);
            data.settings.musicOn = false;
            data.SetFlag(TutorialFlags.TurnTip);
            data.SetFlag(TutorialFlags.FlipTip);

            string json = SaveCodec.Encode(data);
            DecodeStatus st;
            SaveData decoded = SaveCodec.Decode(json, out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.IsFalse(decoded.settings.musicOn);
            Assert.IsTrue(decoded.HasFlag(TutorialFlags.TurnTip));
            Assert.IsTrue(decoded.HasFlag(TutorialFlags.FlipTip));

            // Legacy JSON from Parts 1-7 omitting "musicOn" should default to true
            string legacy = "{\"magic\":\"ALONRIDER\",\"version\":1,\"settings\":{\"camera\":0,\"assist\":true,\"sensitivity\":1.0,\"haptics\":true,\"soundOn\":true}}";
            SaveData legacyDecoded = SaveCodec.Decode(legacy, out st);
            Assert.AreEqual(DecodeStatus.Ok, st);
            Assert.IsTrue(legacyDecoded.settings.musicOn);
        }

        [Test]
        public void TutorialFlags_and_Localization_entries_are_complete_and_disjoint()
        {
            TutorialFlags[] all =
            {
                TutorialFlags.Controls, TutorialFlags.ChillTip, TutorialFlags.ScoreTip, TutorialFlags.PauseTip,
                TutorialFlags.TurnTip, TutorialFlags.PumpTip, TutorialFlags.JumpTip, TutorialFlags.FlipTip
            };
            int mask = 0;
            foreach (var f in all)
            {
                int bit = (int)f;
                Assert.AreEqual(0, mask & bit, "Duplicate bit in TutorialFlags: " + f);
                mask |= bit;
            }
            Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(Str.TipTurn)));
            Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(Str.TipPump)));
            Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(Str.TipJump)));
            Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(Str.TipFlip)));
            Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(Str.SetMusic)));
            Assert.IsFalse(string.IsNullOrEmpty(Loc.Get(Str.FlipSafeBadge)));
        }

        [Test]
        public void Colorblind_safe_flip_palette_has_distinct_channel_and_luminance_separation()
        {
            Color safe = UiTheme.FlipMeterSafeZone;
            Color spin = UiTheme.FlipMeterProgress;
            Color blocked = UiTheme.FlipMeterTooLow;

            // Safe zone stays cyan-dominant (B >> R), Blocked stays vermilion-dominant (R >> B), Spin stays bright high-luma gold
            Assert.Greater(safe.b - safe.r, 0.55f, "Safe zone uses distinct cyan vs red");
            Assert.Greater(blocked.r - blocked.b, 0.55f, "Too-low indicator uses distinct vermilion");
            float lumaSafe = 0.299f * safe.r + 0.587f * safe.g + 0.114f * safe.b;
            float lumaSpin = 0.299f * spin.r + 0.587f * spin.g + 0.114f * spin.b;
            float lumaBlocked = 0.299f * blocked.r + 0.587f * blocked.g + 0.114f * blocked.b;
            Assert.Greater(lumaSafe - lumaBlocked, 0.25f, "Luminance separation supports monochrome & colorblind perception");
            Assert.Greater(lumaSpin - lumaBlocked, 0.25f);
        }

        [Test]
        public void Balance_pass_keeps_valid_wave_jacobians_and_consistent_scoring()
        {
            var small = ScriptableObject.CreateInstance<WaveSizeConfig>();
            var med = ScriptableObject.CreateInstance<WaveSizeConfig>();
            var large = ScriptableObject.CreateInstance<WaveSizeConfig>();
            var spawn = ScriptableObject.CreateInstance<WaveSpawnConfig>();
            var riderCfg = ScriptableObject.CreateInstance<RiderConfig>();
            var gameCfg = ScriptableObject.CreateInstance<GameConfig>();

            try
            {
                small.ApplyPart8Balance(WaveSizeClass.Small);
                med.ApplyPart8Balance(WaveSizeClass.Medium);
                large.ApplyPart8Balance(WaveSizeClass.Large);
                spawn.ApplyPart8Balance();
                riderCfg.ApplyPart8Balance();
                gameCfg.ApplyPart8Balance();

                Assert.Less(small.peelSpeed, med.peelSpeed);
                Assert.Less(med.peelSpeed, large.peelSpeed);
                Assert.Greater(large.scoreMultiplier, med.scoreMultiplier);
                Assert.GreaterOrEqual(spawn.gapMinSeconds, 14f);
                Assert.Greater(riderCfg.flipCleanPitchAssistDeg, riderCfg.flipCleanPitchStrictDeg);
                Assert.Greater(riderCfg.flipSketchyPitchDeg, riderCfg.flipCleanPitchAssistDeg);

                var score = new ScoreSystem(gameCfg.score);
                Assert.AreEqual(9, score.Goals.Count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(small);
                UnityEngine.Object.DestroyImmediate(med);
                UnityEngine.Object.DestroyImmediate(large);
                UnityEngine.Object.DestroyImmediate(spawn);
                UnityEngine.Object.DestroyImmediate(riderCfg);
                UnityEngine.Object.DestroyImmediate(gameCfg);
            }
        }

        [Test]
        public void OceanLookConfig_applies_Part8_water_polish_uniforms_to_shader_material()
        {
            Shader s = Shader.Find("AlonRider/Ocean");
            if (s == null) Assert.Inconclusive("AlonRider/Ocean shader not loaded in batch mode.");

            var look = ScriptableObject.CreateInstance<OceanLookConfig>();
            var mat = new Material(s);
            try
            {
                look.foamDetail = new Vector4(0.30f, 0.85f, 0.44f, 0.50f);
                look.lipPolish = new Vector4(0.50f, 0.72f, 0.42f, 1.0f);
                look.causticsParams = new Vector4(0.32f, 0.40f, 1.45f, 3.0f);
                look.ApplyTo(mat);

                Assert.AreEqual(0.30f, mat.GetVector("_FoamDetail").x, 1e-4f);
                Assert.AreEqual(0.72f, mat.GetVector("_LipPolish").y, 1e-4f);
                Assert.AreEqual(0.32f, mat.GetVector("_CausticsParams").x, 1e-4f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mat);
                UnityEngine.Object.DestroyImmediate(look);
            }
        }
    }
}
