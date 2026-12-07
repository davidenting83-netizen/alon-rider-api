using UnityEngine;
using UnityEngine.Scripting;

namespace AlonRider.Game
{
    public enum HapticKind : byte { Tick = 0, Light = 1, Medium = 2, Heavy = 3 }

    /// <summary>
    /// Short vibration pulses. Android uses VibrationEffect (API 26+) or the old vibrate(ms); iOS only has the long system buzz in
    /// plain Unity, so only Heavy buzzes there; the Editor and other platforms do nothing.
    /// NOT verified on a device in this repository (no Android build was possible while writing it): see PART3_GUIDE.md.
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
#endif

        public static void Pulse(HapticKind kind)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            AndroidPulse(kind);
#elif UNITY_IOS && !UNITY_EDITOR
            if (kind == HapticKind.Heavy) Handheld.Vibrate();
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void AndroidPulse(HapticKind kind)
        {
            try
            {
                if (!_tried)
                {
                    _tried = true;
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    {
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        _sdk = version.GetStatic<int>("SDK_INT");
                    if (_sdk >= 26) _effect = new AndroidJavaClass("android.os.VibrationEffect");
                }
                if (_vibrator == null) return;

                long ms; int amp;
                switch (kind)
                {
                    case HapticKind.Tick: ms = 8; amp = 60; break;
                    case HapticKind.Light: ms = 14; amp = 110; break;
                    case HapticKind.Medium: ms = 28; amp = 180; break;
                    default: ms = 60; amp = 255; break;
                }

                if (_sdk >= 26 && _effect != null)
                {
                    using (var fx = _effect.CallStatic<AndroidJavaObject>("createOneShot", ms, amp))
                        _vibrator.Call("vibrate", fx);
                }
                else _vibrator.Call("vibrate", ms);
            }
            catch (System.Exception)
            {
                _vibrator = null;   // no vibrator or no permission: stay silent and stop trying
            }
        }
#endif

        /// <summary>
        /// Anchor so that Unity's build step sees a Handheld.Vibrate() call and adds the VIBRATE permission to the Android manifest.
        /// Never called. If the permission is missing in your build, add &lt;uses-permission android:name="android.permission.VIBRATE"/&gt; yourself.
        /// </summary>
        [Preserve]
        private static void PermissionAnchor()
        {
            Handheld.Vibrate();
        }
    }
}
