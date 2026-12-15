using UnityEngine;
using UnityEngine.Scripting;

namespace AlonRider.Game
{
    public enum HapticKind : byte { Tick = 0, Light = 1, Medium = 2, Heavy = 3 }

    public enum HapticPattern : byte
    {
        LandingSmall = 0,
        LandingBig = 1,
        LandingSketchy = 2,
        TrickClean = 3,
        BackflipClean = 4,
        Wipeout = 5,
        Diskarsya = 6
    }

    /// <summary>
    /// Short vibration pulses and waveforms. Android uses VibrationEffect (API 26+) createOneShot / createWaveform
    /// with zero per-call allocations, or legacy vibrate(ms) on older devices.
    /// </summary>
    public static class Haptics
    {
        /// <summary>Set from the pause menu setting.</summary>
        public static bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject _vibrator;
        private static AndroidJavaClass _effect;
        private static int _sdk;
        private static bool _tried;

        // Cached waveform buffers (zero GC allocation at runtime)
        private static readonly long[] WaveBackflipT = { 0, 18, 40, 28 };
        private static readonly int[] WaveBackflipA = { 0, 175, 0, 245 };
        private static readonly long[] WaveSketchyT = { 0, 24, 34, 16 };
        private static readonly int[] WaveSketchyA = { 0, 210, 0, 130 };
        private static readonly long[] WaveDiskarsyaT = { 0, 42, 32, 72 };
        private static readonly int[] WaveDiskarsyaA = { 0, 255, 0, 255 };
#endif

        public static void Pulse(HapticKind kind)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            long ms; int amp;
            switch (kind)
            {
                case HapticKind.Tick: ms = 8; amp = 60; break;
                case HapticKind.Light: ms = 14; amp = 110; break;
                case HapticKind.Medium: ms = 28; amp = 180; break;
                default: ms = 58; amp = 250; break;
            }
            AndroidOneShot(ms, amp);
#elif UNITY_IOS && !UNITY_EDITOR
            if (kind == HapticKind.Heavy) Handheld.Vibrate();
#endif
        }

        public static void Play(HapticPattern pattern)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            switch (pattern)
            {
                case HapticPattern.LandingSmall: AndroidOneShot(12, 95); break;
                case HapticPattern.LandingBig: AndroidOneShot(26, 185); break;
                case HapticPattern.TrickClean: AndroidOneShot(15, 120); break;
                case HapticPattern.Wipeout: AndroidOneShot(55, 245); break;
                case HapticPattern.LandingSketchy: AndroidWaveform(WaveSketchyT, WaveSketchyA, 26); break;
                case HapticPattern.BackflipClean: AndroidWaveform(WaveBackflipT, WaveBackflipA, 32); break;
                case HapticPattern.Diskarsya: AndroidWaveform(WaveDiskarsyaT, WaveDiskarsyaA, 85); break;
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (pattern == HapticPattern.Wipeout || pattern == HapticPattern.Diskarsya || pattern == HapticPattern.BackflipClean)
                Handheld.Vibrate();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool EnsureVibrator()
        {
            if (!_tried)
            {
                _tried = true;
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    {
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        _sdk = version.GetStatic<int>("SDK_INT");
                    if (_sdk >= 26) _effect = new AndroidJavaClass("android.os.VibrationEffect");
                }
                catch (System.Exception)
                {
                    _vibrator = null;
                }
            }
            return _vibrator != null;
        }

        private static void AndroidOneShot(long ms, int amp)
        {
            try
            {
                if (!EnsureVibrator()) return;
                if (_sdk >= 26 && _effect != null)
                {
                    using (var fx = _effect.CallStatic<AndroidJavaObject>("createOneShot", ms, Mathf.Clamp(amp, 1, 255)))
                        _vibrator.Call("vibrate", fx);
                }
                else
                {
                    _vibrator.Call("vibrate", ms);
                }
            }
            catch (System.Exception)
            {
                _vibrator = null;
            }
        }

        private static void AndroidWaveform(long[] timings, int[] amps, long fallbackMs)
        {
            try
            {
                if (!EnsureVibrator()) return;
                if (_sdk >= 26 && _effect != null)
                {
                    using (var fx = _effect.CallStatic<AndroidJavaObject>("createWaveform", timings, amps, -1))
                        _vibrator.Call("vibrate", fx);
                }
                else
                {
                    _vibrator.Call("vibrate", fallbackMs);
                }
            }
            catch (System.Exception)
            {
                _vibrator = null;
            }
        }
#endif

        /// <summary>
        /// Anchor so that Unity's build step sees a Handheld.Vibrate() call and adds the VIBRATE permission to the Android manifest.
        /// Never called.
        /// </summary>
        [Preserve]
        private static void PermissionAnchor()
        {
            Handheld.Vibrate();
        }
    }
}
