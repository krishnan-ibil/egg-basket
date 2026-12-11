using EggBasket.Core;
using EggBasket.Platform;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    /// <summary>A full-screen page. Screens are built in code on the App's UI Toolkit root.</summary>
    public abstract class AppScreen
    {
        protected App App;
        protected Settings S => App.Data.settings;
        protected Theme T => App.Theme;
        protected VisualElement Host;

        public void Enter(App app, VisualElement host)
        {
            App = app;
            Host = host;
            Build();
        }

        protected abstract void Build();
        public virtual void Exit() { }
        public virtual void Tick(float dt) { }
        public virtual void OnVoice(VoiceCommand c) { }
        public virtual void OnKey(KeyCode key) { }
        /// <summary>Whether voice commands should be listening on this screen.</summary>
        public virtual bool WantsVoice => true;

        protected void Say(string text) => App.Tts.Say(text);
    }

    /// <summary>
    /// Entry point (on the scene's UIDocument). Owns services (audio, speech, haptics, camera, voice), the save data,
    /// the caption banner, and swaps screens.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class App : MonoBehaviour
    {
        public SaveData Data { get; private set; }
        public Theme Theme { get; private set; }
        public SynthAudio Audio { get; private set; }
        public Tts Tts { get; private set; }
        public Haptics Haptics { get; private set; }
        public HandTracker Hand { get; private set; }
        public VoiceCommands Voice { get; private set; }

        VisualElement _root, _safe, _host, _caption;
        Label _captionText;
        float _captionUntil;
        AppScreen _current;
        Rect _lastSafeArea;

        // Startup problems are shown on screen (small red box) so a screenshot explains a blank app.
        readonly System.Collections.Generic.List<string> _errors = new System.Collections.Generic.List<string>();
        Label _errorText;

        void OnLogMessage(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            var first = stack?.Split('\n');
            var line = message + (first != null && first.Length > 0 && first[0].Length > 0 ? "\n  at " + first[0] : "");
            if (_errors.Count < 6) _errors.Add(line);
            if (_errorText != null)
            {
                _errorText.text = string.Join("\n", _errors);
                _errorText.parent.Hidden(false);
            }
        }

        static T Safe<T>(string what, System.Func<T> make) where T : class
        {
            try { return make(); }
            catch (System.Exception e) { Debug.LogError("[EggBasket] " + what + " failed: " + e); return null; }
        }

        void Awake()
        {
            Application.logMessageReceived += OnLogMessage;
            Boot.Step("App.Awake");
            Application.targetFrameRate = 60;
            UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Data = Safe("Load save", SaveStore.Load) ?? new SaveData();
            Audio = Safe("Audio", () => gameObject.AddComponent<SynthAudio>());
            Hand = Safe("Camera", () => gameObject.AddComponent<HandTracker>());
            Voice = Safe("Voice", () => gameObject.AddComponent<VoiceCommands>());
            Tts = Safe("Speech", () => new Tts());
            Haptics = Safe("Vibration", () => new Haptics());
            if (Tts == null || Haptics == null || Audio == null || Hand == null || Voice == null)
            {
                Debug.LogError("[EggBasket] A service failed to start; see the message above.");
                return;
            }
            Tts.Spoken += ShowCaption;
            Voice.IsOurOwnSound = () => Tts.IsSpeaking || Audio.IsBusy;
            Voice.OtherPromptOpen = () => Hand.Status == CameraStatus.Starting;
            Voice.Command += c => _current?.OnVoice(c);
            Boot.Step("services ok");
        }

        void Start()
        {
            Boot.Step("App.Start");
            _root = GetComponent<UIDocument>().rootVisualElement;
            Boot.Step(_root == null ? "root NULL" : "root ok");
            _root.Clear();
            _root.style.flexGrow = 1;
            _root.focusable = true;
            _root.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.None) _current?.OnKey(e.keyCode);
            }, TrickleDown.TrickleDown);

            _safe = Ui.Box("safe-area").Grow();
            _root.Add(_safe);
            _host = Ui.Box("screen").Grow();
            _safe.Add(_host);

            _caption = Ui.Box("caption").Absolute(12, 8, 12).NoPick().Radius(18).Pad(14, 10).Row();
            _captionText = Ui.Text("", 18, Color.black, Ui.BodyBold, TextAnchor.MiddleLeft).Grow();
            _caption.Add(_captionText);
            _safe.Add(_caption);
            _caption.Hidden(true);

            var errorBox = Ui.Box("errors").Absolute(8, null, 8, 8).NoPick().Radius(8).Pad(10, 8).Bg(new Color(0.75f, 0.1f, 0.1f, 0.92f));
            _errorText = Ui.Text("", 12, Color.white, Ui.Body, TextAnchor.UpperLeft);
            _errorText.style.fontSize = 12; // diagnostics only, below the kid-safe minimum on purpose
            errorBox.Add(_errorText);
            _root.Add(errorBox);
            errorBox.Hidden(_errors.Count == 0);
            if (_errors.Count > 0) _errorText.text = string.Join("\n", _errors);

            try
            {
                Show(new HomeScreen());
                Boot.Step("home built (" + _host.childCount + " items)");
                Boot.HomeShown = true;
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
            _root.Focus();
        }

        public Settings S => Data.settings;

        /// <summary>Push settings into the services (call after any settings change).</summary>
        public void ApplySettings()
        {
            Theme = Theme.For(S.theme);
            Audio.Enabled = S.sound;
            Tts.Enabled = S.voice;
            Tts.Rate = S.voiceRate;
            Haptics.Enabled = S.vibration;
            // Finger counting needs the hand to stay "visible" with any finger curled, so it tracks the palm.
            Hand.Point = S.control == ControlMode.Fingers ? TrackPoint.Palm : S.trackPoint;
            Hand.Side = S.hand;
            _root.style.backgroundColor = Theme.SkyBottom;
            _caption.Bg(Theme.Surface).Ink(Theme.Primary, 2, false);
            _captionText.style.color = Theme.OnSurface;
            UpdateVoice();
        }

        public void Show(AppScreen next)
        {
            _current?.Exit();
            Audio.SetGuide(false);
            _host.Clear();
            ApplySettings();
            _current = next;
            next.Enter(this, _host);
            UpdateVoice();
            _root.Focus();
        }

        void UpdateVoice()
        {
            var want = (S.voiceCommands || S.control == ControlMode.Voice) && (_current?.WantsVoice ?? false);
            if (want) Voice.StartListening();
            else Voice.StopListening();
        }

        public void Save() => SaveStore.Save(Data);

        void ShowCaption(string text)
        {
            if (!S.captions || _caption == null) return;
            _captionText.text = text;
            _caption.Hidden(false);
            _captionUntil = Time.unscaledTime + Mathf.Clamp(text.Length * 0.07f, 2.5f, 6f);
        }

        void Update()
        {
            ApplySafeArea();
            _current?.Tick(Mathf.Min(0.1f, Time.unscaledDeltaTime));
            if (_caption != null && _captionUntil > 0 && Time.unscaledTime > _captionUntil)
            {
                _captionUntil = 0;
                _caption.Hidden(true);
            }
        }

        /// <summary>Keep content out of notches / system bars.</summary>
        void ApplySafeArea()
        {
            var sa = UnityEngine.Screen.safeArea;
            if (sa == _lastSafeArea || _root == null || _root.layout.height <= 0) return;
            _lastSafeArea = sa;
            var sw = (float)UnityEngine.Screen.width;
            var sh = (float)UnityEngine.Screen.height;
            var w = _root.layout.width;
            var h = _root.layout.height;
            _safe.style.paddingLeft = sa.xMin / sw * w;
            _safe.style.paddingRight = (sw - sa.xMax) / sw * w;
            _safe.style.paddingTop = (sh - sa.yMax) / sh * h;
            _safe.style.paddingBottom = sa.yMin / sh * h;
        }

        public void Haptic(Buzz b) => Haptics.Play(b);

        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        void OnDestroy()
        {
            Save();
            Tts?.Dispose();
        }
    }
}
