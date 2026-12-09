using System;
using UnityEngine;

namespace EggBasket.Platform
{
    public enum Buzz { Light, Success }

    /// <summary>Vibration on catch / when the basket lines up. Android Vibrator with amplitude when available.</summary>
    public sealed class Haptics
    {
        public bool Enabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _vibrator;
        int _sdk;

        public Haptics()
        {
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                _sdk = version.GetStatic<int>("SDK_INT");
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Vibrator unavailable: " + e.Message);
            }
        }
#endif

        public void Play(Buzz kind)
        {
            if (!Enabled) return;
            var ms = kind == Buzz.Success ? 60 : 25;
            var amplitude = kind == Buzz.Success ? 200 : 90;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (_vibrator != null && _sdk >= 26)
                {
                    using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", (long)ms, amplitude);
                    _vibrator.Call("vibrate", effect);
                    return;
                }
                _vibrator?.Call("vibrate", (long)ms);
                return;
            }
            catch (Exception) { }
#endif
#if UNITY_ANDROID || UNITY_IOS
            // Fallback (also makes Unity add the VIBRATE permission to the manifest).
            if (kind == Buzz.Success) Handheld.Vibrate();
#endif
            _ = amplitude;
            _ = ms;
        }
    }
}
