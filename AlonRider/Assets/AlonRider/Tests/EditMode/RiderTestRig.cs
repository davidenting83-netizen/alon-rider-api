using System;
using System.Collections.Generic;
using UnityEngine;
using AlonRider.Ocean;
using AlonRider.Rider;

namespace AlonRider.Tests
{
    /// <summary>
    /// One Medium wave exactly like the HTML prototype (H 3.1, speed 6, peel speed 6.1) driven the way the prototype's step() drives it,
    /// plus the rider state, so tests can run RiderSim without any scene.
    /// </summary>
    internal sealed class RiderTestRig : IDisposable
    {
        public const float Dt = 1f / 90f;
        public const float WaveSpeed = 6f;
        public const float PeelSpeed = 6.1f;
        public const float Height = 3.1f;

        public readonly OceanConfig ocean;
        public readonly RiderConfig cfg;
        public readonly OceanFrame frame;
        private readonly WaveSizeConfig _size;
        private readonly RiderEventBuffer _buf = new RiderEventBuffer();

        public float t, waveZ, peel = -14f;
        public RiderState s;
        public RiderRules rules;
        public RiderWaveContext wave;
        /// <summary>Every event except spray, in order, with the step it happened in (Step field of the sim clock x 90).</summary>
        public readonly List<RiderEvent> log = new List<RiderEvent>();
        public readonly List<int> logStep = new List<int>();
        public int spray;
        /// <summary>Value reported as WaveInfo.tubeCapable for the wave.</summary>
        public bool tubeCapable = true;
        /// <summary>Wave size class reported to RiderSim (Small blocks backflips).</summary>
        public WaveSizeClass waveSize = WaveSizeClass.Medium;

        public RiderTestRig()
        {
            ocean = ScriptableObject.CreateInstance<OceanConfig>();
            cfg = ScriptableObject.CreateInstance<RiderConfig>();
            _size = ScriptableObject.CreateInstance<WaveSizeConfig>();
            _size.ApplyDefaults(WaveSizeClass.Medium);
            frame = new OceanFrame();
            frame.WriteStatic(ocean);
            rules = new RiderRules { play = true, chill = false, assist = false, autopilot = false, autoRespawn = true };
            s = RiderState.CreateInitial(cfg);
            Publish();
        }

        public void Publish()
        {
            frame.SetTime(t);
            frame.SetWave(0, waveZ, peel, 1f, 0f, Height, _size.frontWidth, _size.backWidth, _size.lean);
            frame.ClearWave(1);
            frame.ClearWave(2);
            wave.valid = true; wave.frame = frame; wave.crestZ = waveZ; wave.uShift = 0f; wave.peelX = peel;
            wave.speed = WaveSpeed; wave.tubeCapable = tubeCapable; wave.scoreMultiplier = 1f;
            wave.waveSize = (int)waveSize; wave.hasWaveSize = true;
        }

        /// <summary>Puts the rider on the face at distance d from the crest, heading along (u, w), with the peel line relAhead metres behind.</summary>
        public void Put(float x, float d, float u, float w, float relAhead = 14f)
        {
            s = RiderState.CreateInitial(cfg);
            s.x = x; s.u = u; s.w = w; s.yaw = Mathf.Atan2(u, w);
            peel = x - relAhead;
            Publish();
            s.z = RiderSim.CrestAt(wave, x) + d;
            s.d = d; s.carry = 1f; s.time = t;
        }

        /// <summary>One prototype step(): advance the wave, then the rider.</summary>
        public void Step(RiderInput input)
        {
            t += Dt;
            waveZ += WaveSpeed * Dt;
            peel += (PeelSpeed + 0.9f * Mathf.Sin(t * 0.23f)) * Dt;
            if (s.x - peel > 42f) peel = s.x - 42f;
            Publish();
            _buf.Clear();
            RiderSim.Step(ref s, input, wave, cfg, rules, Dt, _buf);
            int step = Mathf.RoundToInt(s.time * 90f);
            for (int i = 0; i < _buf.Count; i++)
            {
                if (_buf.Items[i].type == RiderEventType.Spray) { spray++; continue; }
                log.Add(_buf.Items[i]); logStep.Add(step);
            }
            if (s.respawned) { peel = s.x - 14f; Publish(); }
        }

        public void Step() { Step(default); }

        public bool Has(RiderEventType type) { return log.Exists(e => e.type == type); }
        public int Count(RiderEventType type) { return log.FindAll(e => e.type == type).Count; }

        public void Dispose()
        {
            frame.Dispose();
            UnityEngine.Object.DestroyImmediate(ocean);
            UnityEngine.Object.DestroyImmediate(cfg);
            UnityEngine.Object.DestroyImmediate(_size);
        }
    }
}
