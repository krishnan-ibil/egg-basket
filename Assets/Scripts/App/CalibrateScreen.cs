using System.Collections.Generic;
using EggBasket.Core;
using EggBasket.Platform;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;
using UiImage = UnityEngine.UIElements.Image;

namespace EggBasket.Main
{
    /// <summary>
    /// Live camera self-view with a ring on the tracked fingertip (so child and grown-up see what the game follows).
    /// Shared by the calibration screen and the game HUD.
    /// </summary>
    public sealed class CameraPreview : VisualElement
    {
        readonly HandTracker _hand;
        readonly UiImage _image;
        readonly VectorView _ring;
        readonly Theme _t;

        public CameraPreview(HandTracker hand, Theme t, float radius)
        {
            _hand = hand;
            _t = t;
            this.Radius(radius).Ink(Color.white, 3, false).Bg(Theme.Hex("#111111"));
            style.overflow = Overflow.Hidden;
            pickingMode = PickingMode.Ignore;
            _image = new UiImage { scaleMode = ScaleMode.ScaleAndCrop };
            _image.Fill().NoPick();
            Add(_image);
            _ring = new VectorView(DrawRing).Fill();
            Add(_ring);
        }

        void DrawRing(Painter2D p, Rect r)
        {
            var s = _hand.Latest;
            if (_hand.Status != CameraStatus.On || !s.Visible) return;
            var c = new Vector2(r.x + s.X * r.width, r.y + s.Y * r.height);
            p.strokeColor = s.UsingKnuckle ? _t.Accent : Theme.Hex("#FFDC00");
            p.lineWidth = Mathf.Max(3, r.width / 40);
            p.BeginPath();
            p.Arc(c, Mathf.Max(8, r.width / 14), Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();
        }

        public void Tick()
        {
            var cam = _hand.Camera;
            if (_image.image != cam) _image.image = cam;
            // Mirror like a mirror (the tracker mirrors the image the same way), and undo camera rotation.
            _image.style.scale = new Scale(new Vector3(-1, _hand.DisplayVerticallyMirrored ? -1 : 1, 1));
            _image.style.rotate = new Rotate(Angle.Degrees(_hand.DisplayRotation));
            _ring.Redraw();
        }
    }

    public static class CameraText
    {
        public static string Message(HandTracker h)
        {
            switch (h.Status)
            {
                case CameraStatus.Permission: return "Camera permission is needed for hand control. A grown-up can allow it in the phone's settings.";
                case CameraStatus.Starting: return "Starting the camera…";
                case CameraStatus.Loading: return "Getting hand tracking ready…";
                case CameraStatus.Error: return "The camera isn't working: " + h.Error;
                default: return null;
            }
        }
    }

    public sealed class CalibrateScreen : AppScreen
    {
        enum Step { Find, Sweep, Done }
        const float SweepSeconds = 7f;

        readonly bool _thenPlay;
        Step _step = Step.Find;
        float _visibleSince = -1, _sweepStart;
        readonly List<float> _samples = new List<float>();
        float _min = Tracking.DefaultMinX, _max = Tracking.DefaultMaxX;
        bool _spokeForCamera;
        float? _handX;

        Label _title, _body, _hint;
        VectorView _track;
        VisualElement _progress, _progressFill, _buttons;
        CameraPreview _preview;

        public CalibrateScreen(bool thenPlay) { _thenPlay = thenPlay; }

        bool Finger => S.trackPoint == TrackPoint.Finger;

        protected override void Build()
        {
            App.Hand.StartCamera();
            Host.Add(new GradientView(T.SkyTop, T.SkyBottom).Fill());
            var c = Ui.Box().Grow().Column(Justify.Center, Align.Stretch).Pad(24, 20);
            c.style.maxWidth = 720;
            c.style.alignSelf = Align.Center;
            c.style.width = Length.Percent(100);
            Host.Add(c);

            _preview = new CameraPreview(App.Hand, T, 20);
            _preview.style.height = 220;
            _preview.style.alignSelf = Align.Center;
            _preview.style.width = 294;
            c.Add(_preview);
            _title = Ui.Text("", 36, T.OnSurface, Ui.Display);
            c.Add(_title);
            _body = Ui.Text("", 22, T.OnSurfaceVariant);
            c.Add(_body);

            _track = new VectorView(DrawTrack).Size(null, 64);
            _track.Radius(32).Ink(T.Ink, 3, false);
            c.Add(_track);
            _hint = Ui.Text("", 18, T.OnSurfaceVariant);
            c.Add(_hint);

            _progress = Ui.Box().Size(null, 22).Radius(11).Ink(T.Ink, 3, false);
            _progress.style.overflow = Overflow.Hidden;
            _progressFill = Ui.Box().Bg(T.Primary);
            _progressFill.style.height = Length.Percent(100);
            _progressFill.style.width = 0;
            _progress.Add(_progressFill);
            c.Add(_progress);

            _buttons = Ui.Box().Column();
            c.Add(_buttons);
            c.Gap(16);
            SetStep(Step.Find);
        }

        string Instructions(Step s)
        {
            switch (s)
            {
                case Step.Find: return Finger ? Strings.CalibrateFind : Strings.CalibrateFindPalm;
                case Step.Sweep: return Finger ? Strings.CalibrateSweep : Strings.CalibrateSweepPalm;
                default: return Finger ? Strings.CalibrateDone : Strings.CalibrateDonePalm;
            }
        }

        void SetStep(Step s)
        {
            _step = s;
            _title.text = s == Step.Find ? (Finger ? "Point your finger" : "Show me your hand") : s == Step.Sweep ? "Move left and right" : "All done!";
            _progress.Hidden(s != Step.Sweep);
            _buttons.Clear();
            if (s == Step.Done)
                _buttons.Add(Ui.BigButton(_thenPlay ? "Let's play!" : "Done", Next, T.Primary, T.OnPrimary, T.Ink));
            if (s != Step.Find)
                _buttons.Add(Ui.BigButton("Try again", () => { _visibleSince = -1; SetStep(Step.Find); }, T.Accent, T.OnAccent, T.Ink, small: true));
            if (App.Hand.Status == CameraStatus.Error || App.Hand.Status == CameraStatus.Permission)
                _buttons.Add(Ui.BigButton("Use touch instead", UseTouch, T.Accent, T.OnAccent, T.Ink, small: true));
            _buttons.Add(Ui.BigButton("Skip", Skip, T.Surface, T.OnSurface, T.Ink, small: true));
            _buttons.Gap(12);
            if (App.Hand.Status == CameraStatus.On) Say(Instructions(s));
        }

        void DrawTrack(Painter2D p, Rect r)
        {
            var reachL = r.x + _min * r.width;
            var reachW = (_max - _min) * r.width;
            p.fillColor = new Color(T.Primary.r, T.Primary.g, T.Primary.b, 0.35f);
            p.BeginPath();
            p.MoveTo(new Vector2(reachL, r.y)); p.LineTo(new Vector2(reachL + reachW, r.y));
            p.LineTo(new Vector2(reachL + reachW, r.yMax)); p.LineTo(new Vector2(reachL, r.yMax)); p.ClosePath();
            p.Fill();
            if (_handX.HasValue)
            {
                p.fillColor = T.Accent;
                p.strokeColor = T.Ink;
                p.lineWidth = 3;
                p.BeginPath();
                p.Arc(new Vector2(r.x + _handX.Value * r.width, r.center.y), 22, Angle.Degrees(0), Angle.Degrees(360));
                p.Fill();
                p.Stroke();
            }
        }

        public override void Tick(float dt)
        {
            _preview.Tick();
            var camMsg = CameraText.Message(App.Hand);
            _body.text = camMsg ?? Instructions(_step);
            if (App.Hand.Status == CameraStatus.On && !_spokeForCamera)
            {
                _spokeForCamera = true;
                Say(Instructions(_step));
            }

            var h = App.Hand.Latest;
            var now = Time.unscaledTime;
            var visible = h.Visible && now - h.Time < 0.5f;
            _handX = visible ? h.X : (float?)null;
            _track.Redraw();

            if (_step == Step.Find)
            {
                if (visible)
                {
                    if (_visibleSince < 0) _visibleSince = now;
                    if (now - _visibleSince > 0.9f)
                    {
                        _samples.Clear();
                        _sweepStart = now;
                        App.Audio.Play(Sfx.Tap);
                        SetStep(Step.Sweep);
                    }
                }
                else _visibleSince = -1;
            }
            else if (_step == Step.Sweep)
            {
                if (visible) _samples.Add(h.X);
                var k = Mathf.Clamp01((now - _sweepStart) / SweepSeconds);
                _progressFill.style.width = Length.Percent(k * 100);
                if (k >= 1) Finish();
            }
            else
            {
                _hint.text = _handX.HasValue ? $"Basket position: {Mathf.RoundToInt(Tracking.MapToScreen(_handX.Value, _min, _max) * 100)}% — move to try it." : "";
            }
        }

        void Finish()
        {
            (_min, _max) = Tracking.CalibrationFromSamples(_samples);
            S.calMinX = _min;
            S.calMaxX = _max;
            S.hasCalibration = true;
            App.Save();
            App.Audio.Play(Sfx.Done);
            App.Haptic(Buzz.Success);
            SetStep(Step.Done);
        }

        void Next()
        {
            if (_thenPlay) App.Show(new GameScreen());
            else App.Show(new HomeScreen());
        }

        void Skip()
        {
            S.calMinX = Tracking.DefaultMinX;
            S.calMaxX = Tracking.DefaultMaxX;
            S.hasCalibration = true;
            App.Save();
            Next();
        }

        void UseTouch()
        {
            S.control = ControlMode.Touch;
            App.Save();
            App.Show(new HomeScreen());
        }

        public override void Exit()
        {
            if (!_thenPlay) App.Hand.StopCamera();
        }

        public override void OnVoice(VoiceCommand c)
        {
            if (c == VoiceCommand.Start && _step == Step.Done) Next();
            else if (c == VoiceCommand.Help || c == VoiceCommand.Repeat) Say(Instructions(_step));
            else if (c == VoiceCommand.Home) App.Show(new HomeScreen());
        }

        public override void OnKey(KeyCode key)
        {
            if (key == KeyCode.Escape) App.Show(new HomeScreen());
            else if ((key == KeyCode.Space || key == KeyCode.Return) && _step == Step.Done) Next();
        }
    }
}
