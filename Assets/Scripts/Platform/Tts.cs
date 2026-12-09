using System;
using UnityEngine;

namespace EggBasket.Platform
{
    /// <summary>
    /// Talking guide. Android: the device TextToSpeech engine through JNI (no plugin). Editor/other platforms:
    /// no audio, but every line still goes to captions and the speaking time is estimated.
    /// </summary>
    public sealed class Tts : IDisposable
    {
        public event Action<string> Spoken;

        public bool Enabled = true;
        public float Rate = 0.9f;
        public string LastText { get; private set; } = "";

        float _estimatedEnd;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _tts;
        AndroidJavaObject _params; // empty Bundle (passing null through JNI method lookup is unreliable)
        bool _ready;
        int _utterance;

        sealed class InitListener : AndroidJavaProxy
        {
            readonly Tts _owner;
            public InitListener(Tts owner) : base("android.speech.tts.TextToSpeech$OnInitListener") { _owner = owner; }
            // Called on a Java thread; only flips a flag.
            void onInit(int status) { _owner._ready = status == 0; }
        }

        public Tts()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                _tts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, new InitListener(this));
                _params = new AndroidJavaObject("android.os.Bundle");
            }
            catch (Exception e)
            {
                Debug.LogWarning("TTS unavailable: " + e.Message);
            }
        }
#else
        public Tts() { }
#endif

        /// <summary>Speak (replacing anything being said) and show as a caption.</summary>
        public void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            LastText = text;
            Spoken?.Invoke(text);
            if (!Enabled) return;
            // ~14 characters per second at rate 1, plus a short tail.
            _estimatedEnd = Time.unscaledTime + text.Length / (14f * Mathf.Max(0.5f, Rate)) + 0.5f;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_tts == null || !_ready) return;
            try
            {
                _tts.Call<int>("setSpeechRate", Rate);
                _tts.Call<int>("speak", text, 0 /* QUEUE_FLUSH */, _params, "eb" + (++_utterance));
            }
            catch (Exception e)
            {
                Debug.LogWarning("TTS speak failed: " + e.Message);
            }
#endif
        }

        public void Repeat() => Say(LastText);

        public void Stop()
        {
            _estimatedEnd = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try { _tts?.Call<int>("stop"); } catch (Exception) { }
#endif
        }

        /// <summary>True while talking (plus a short tail), so voice commands ignore our own speech.</summary>
        public bool IsSpeaking
        {
            get
            {
                if (!Enabled) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    if (_tts != null && _ready && _tts.Call<bool>("isSpeaking"))
                    {
                        _estimatedEnd = Mathf.Max(_estimatedEnd, Time.unscaledTime + 0.5f);
                        return true;
                    }
                }
                catch (Exception) { }
#endif
                return Time.unscaledTime < _estimatedEnd;
            }
        }

        public void Dispose()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { _tts?.Call("shutdown"); } catch (Exception) { }
            _tts?.Dispose();
            _tts = null;
#endif
        }
    }
}
