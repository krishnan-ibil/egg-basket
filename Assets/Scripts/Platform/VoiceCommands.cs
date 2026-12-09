using System;
using System.Collections.Concurrent;
using EggBasket.Core;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace EggBasket.Platform
{
    /// <summary>
    /// Continuous voice commands (start / pause / help / repeat / left / middle / right / home) using Android's
    /// SpeechRecognizer through JNI. Recognition restarts after every result or error. Our own speech and
    /// hen sounds are ignored (the caller passes an "are we making noise" check).
    /// </summary>
    public sealed class VoiceCommands : MonoBehaviour
    {
        public event Action<VoiceCommand> Command;
        /// <summary>Latest words heard (for the grown-ups' test panel).</summary>
        public string Heard { get; private set; } = "";
        public bool Listening { get; private set; }
        public Func<bool> IsOurOwnSound = () => false;

        readonly CommandParser _parser = new CommandParser();
        readonly ConcurrentQueue<(string text, bool final, int error)> _events = new ConcurrentQueue<(string, bool, int)>();
        bool _wanted;
        bool _permissionPending;
        /// <summary>Set by the app while another permission prompt (camera) is on screen; Android shows one at a time.</summary>
        public Func<bool> OtherPromptOpen = () => false;
        float _restartAt = -1;

#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject _activity, _recognizer, _intent;

        sealed class Listener : AndroidJavaProxy
        {
            readonly VoiceCommands _owner;
            public Listener(VoiceCommands owner) : base("android.speech.RecognitionListener") { _owner = owner; }

            void onReadyForSpeech(AndroidJavaObject bundle) { }
            void onBeginningOfSpeech() { }
            void onRmsChanged(float rmsdB) { }
            void onBufferReceived(byte[] buffer) { }
            void onEndOfSpeech() { }
            void onEvent(int eventType, AndroidJavaObject bundle) { }
            void onError(int error) => _owner._events.Enqueue((null, true, error));
            void onResults(AndroidJavaObject bundle) => _owner._events.Enqueue((First(bundle), true, 0));
            void onPartialResults(AndroidJavaObject bundle) => _owner._events.Enqueue((First(bundle), false, 0));

            static string First(AndroidJavaObject bundle)
            {
                try
                {
                    using var list = bundle?.Call<AndroidJavaObject>("getStringArrayList", "results_recognition");
                    if (list == null || list.Call<int>("size") == 0) return "";
                    return list.Call<string>("get", 0);
                }
                catch (Exception) { return ""; }
            }
        }
#endif

        public static bool HasMicPermission
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
                // Touching Microphone makes Unity add RECORD_AUDIO to the Android manifest.
                return Microphone.devices != null;
#endif
            }
        }

        public void RequestPermission(Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (HasMicPermission) { done(true); return; }
            var cb = new PermissionCallbacks();
            cb.PermissionGranted += _ => done(true);
            cb.PermissionDenied += _ => done(false);
            Permission.RequestUserPermission(Permission.Microphone, cb);
#else
            done(true);
#endif
        }

        public void StartListening()
        {
            if (_wanted) return;
            _wanted = true;
            _parser.Reset();
#if UNITY_ANDROID && !UNITY_EDITOR
            _permissionPending = true;
#else
            Debug.Log("[Voice] Voice commands run on Android only. In the Editor, use the keyboard (←/→, Space).");
#endif
        }

        public void StopListening()
        {
            _wanted = false;
            _permissionPending = false;
            Listening = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            RunOnUi(() =>
            {
                try { _recognizer?.Call("cancel"); _recognizer?.Call("destroy"); } catch (Exception) { }
                _recognizer = null;
            });
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void RunOnUi(Action a)
        {
            try
            {
                if (_activity == null)
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    _activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                }
                _activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try { a(); } catch (Exception e) { Debug.LogWarning("[Voice] " + e.Message); }
                }));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Voice] " + e.Message);
            }
        }

        // Runs on the Android UI thread.
        void CreateAndListen()
        {
            using var sr = new AndroidJavaClass("android.speech.SpeechRecognizer");
            if (!sr.CallStatic<bool>("isRecognitionAvailable", _activity))
            {
                Debug.LogWarning("[Voice] No speech recognition service on this device.");
                return;
            }
            if (_recognizer == null)
            {
                _recognizer = sr.CallStatic<AndroidJavaObject>("createSpeechRecognizer", _activity);
                _recognizer.Call("setRecognitionListener", new Listener(this));
                _intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
                _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form");
                _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE", "en-US");
                _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PARTIAL_RESULTS", true);
                _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PREFER_OFFLINE", true);
                _intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 1);
            }
            _recognizer.Call("startListening", _intent);
            Listening = true;
        }
#endif

        void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_permissionPending && _wanted && !OtherPromptOpen())
            {
                _permissionPending = false;
                RequestPermission(ok =>
                {
                    if (!ok) { _wanted = false; return; } // allow a later StartListening() to ask again
                    if (_wanted) RunOnUi(CreateAndListen);
                });
            }
#endif
            while (_events.TryDequeue(out var e))
            {
                if (e.text != null)
                {
                    Heard = e.text;
                    foreach (var c in _parser.Process(e.text, e.final, IsOurOwnSound()))
                        Command?.Invoke(c);
                }
                if (e.final)
                {
                    _parser.Reset();
                    // Restart soon; back off a little after errors (e.g. no match / busy).
                    _restartAt = Time.unscaledTime + (e.error == 0 ? 0.1f : e.error == 8 ? 0.8f : 0.4f);
                }
            }
            if (_wanted && _restartAt > 0 && Time.unscaledTime >= _restartAt)
            {
                _restartAt = -1;
#if UNITY_ANDROID && !UNITY_EDITOR
                RunOnUi(CreateAndListen);
#endif
            }
        }

        void OnDestroy() => StopListening();
    }
}
