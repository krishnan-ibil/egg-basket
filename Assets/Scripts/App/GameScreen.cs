using System;
using System.Collections.Generic;
using EggBasket.Core;
using EggBasket.Platform;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    /// <summary>
    /// The storybook gameplay HUD (D:\eb\docs\design\gameplay-hud.html): score card with streak and Best,
    /// hearts + pause, "Magnet Ready" pill, three hens on the rafter, dashed lanes, points chips under the eggs
    /// (+10 / +50 / Dodge), "Golden Catch!" toast and the woven basket. Classic mode, camera or touch control.
    /// </summary>
    public sealed class GameScreen : AppScreen
    {
        enum Phase { Ready, Playing, Paused, Done }
        enum PauseReason { None, User, HandLost }

        // ------------------------------------------------------------------ state
        GameParams _p;
        GameState _g;
        Phase _phase = Phase.Ready;
        PauseReason _pause = PauseReason.None;
        float _time;            // animation clock (runs while the screen is open)
        float _startedAt;
        float _displayX = 0.5f, _displayY = -1;
        float _overrideUntil;
        float? _dragX;
        float _handHeld = 0.5f;
        float _lastSampleTime = -1;
        OneEuro _filter;
        double _baseCutoff;
        float _handSeenSince = -1, _handLostAt = -1;
        float _reachMin = 1, _reachMax = 0;
        float _lastDarkWarning = -99;
        int? _underEgg;
        bool _magnetOn;

        // ------------------------------------------------------------------ UI
        VisualElement _arena, _eggLayer, _overlay, _sheet, _card;
        Label _scoreTitle, _scoreValue, _scoreSub, _streak, _cardTitle, _cardBody, _magnetLabel;
        Button _cardButton, _pauseBtn;
        VectorView _pauseIcon, _basket, _guided, _lanes;
        VisualElement _hearts, _magnet;
        readonly VectorView[] _heartViews = new VectorView[3];
        readonly HenActor[] _hens = new HenActor[3];
        readonly Dictionary<int, VisualElement> _eggViews = new Dictionary<int, VisualElement>();
        readonly List<Popup> _popups = new List<Popup>();
        CameraPreview _preview;
        VisualElement _henRow;
        ParticleLayer _fx;
        VectorView[] _clouds;
        float? _guidedX;

        sealed class Popup { public Label Label; public float X, Y, Age; }

        bool Motion => !S.reducedMotion;
        bool UsesHand => S.control == ControlMode.Hand || S.control == ControlMode.Fingers;
        /// <summary>"Show me the number": the number of fingers held up picks the lane.</summary>
        bool UsesFingers => S.control == ControlMode.Fingers;
        int _snapLane = -1;
        readonly LaneStabilizer _fingerLanes = new LaneStabilizer();
        float _lastFingerSample = -1;
        Label[] _laneLabels;
        int _labelLane = -1;

        // ================================================================== build
        protected override void Build()
        {
            var aspect = Mathf.Max(0.3f, (float)UnityEngine.Screen.width / Mathf.Max(1, UnityEngine.Screen.height));
            _p = GameEngine.ParamsFrom(S, aspect);
            // Counting fingers takes a moment longer than pointing, so the eggs don't get quite as fast.
            if (UsesFingers) _p.MaxRamp = Math.Min(_p.MaxRamp, GameEngine.SlowTrackerMaxRamp);
            _g = GameEngine.NewGame(_p);
            _filter = Tracking.MakeFilter(S.smoothing, S.trackPoint);
            _baseCutoff = _filter.MinCutoff;
            if (UsesHand)
            {
                App.Hand.ResetHandLock(); // follow the first hand seen this game; ignore any other hand
                App.Hand.StartCamera();
            }

            Host.Add(new GradientView(T.SkyTop, T.SkyBottom).Fill());
            if (T.Scenery)
            {
                // Farm backdrop (sun, hills, barn, fence, meadow) behind the play area; the basket rests on the meadow.
                Host.Add(new VectorView((p, r) => Scenery.Farm(p, r, T, 0.6f)).Fill());
                _clouds = new[]
                {
                    new VectorView((p, r) => Art.CloudBig(p, r, WithAlpha(T.Cloud, 0.85f))).Absolute(0, 70).Size(84, 36),
                    new VectorView((p, r) => Art.CloudSmall(p, r, WithAlpha(T.Cloud, 0.75f))).Absolute(0, 112).Size(68, 28),
                    new VectorView((p, r) => Art.CloudSmall(p, r, WithAlpha(T.Cloud, 0.6f))).Absolute(0, 150).Size(52, 22),
                };
                foreach (var c in _clouds) Host.Add(c);
            }

            var page = Ui.Box().Grow().Column();
            Host.Add(page);
            page.Add(BuildHud());
            page.Add(BuildPerch());
            page.Add(BuildArena());

            // Sparkles, splats and feathers above the play area (never catches taps).
            _fx = new ParticleLayer();
            _fx.Fill();
            Host.Add(_fx);

            BuildPauseSheet();
            UpdateHud();
            ShowCard(true);
            Say(Strings.Instructions(S.mode, S.control, S.trackPoint, S.targetColor, S.countingGoal) +
                (UsesFingers ? "" : UsesHand ? " " + (S.trackPoint == TrackPoint.Finger ? Strings.ShowFinger : Strings.ShowHand) : " Tap start when you're ready."));
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        VisualElement BuildHud()
        {
            var hud = Ui.Box("hud").Row(Justify.SpaceBetween, Align.FlexStart).Pad(16, 0);
            hud.style.paddingTop = 12;
            hud.style.paddingBottom = 8;

            // Score card (simple egg count unless grown-ups turned on score details).
            var card = Ui.Box().Bg(T.Surface).Radius(12).Ink(T.Ink).Pad(14, 8).Column();
            var top = Ui.Box().Row();
            _scoreTitle = Ui.Text("Eggs", 12, T.OnSurfaceVariant, Ui.BodyBold, TextAnchor.MiddleLeft);
            top.Add(_scoreTitle);
            _streak = Ui.Text("x1", 12, T.OnAccent, Ui.Mono);
            _streak.Bg(T.Accent).Radius(999).Ink(T.Ink, 2, false).Pad(8, 1);
            _streak.style.marginLeft = 8;
            top.Add(_streak);
            card.Add(top);
            _scoreValue = Ui.Text("0", 32, T.Primary, Ui.Display, TextAnchor.MiddleLeft);
            card.Add(_scoreValue);
            _scoreSub = Ui.Text("", 12, T.OnSurfaceVariant, Ui.Mono, TextAnchor.MiddleLeft);
            card.Add(_scoreSub);
            card.tooltip = "Eggs caught";
            hud.Add(card);

            // Small camera self-view in the empty top-centre of the HUD (camera control only).
            if (UsesHand)
            {
                _preview = new CameraPreview(App.Hand, T, 12);
                _preview.Size(72, 54);
                _preview.style.marginTop = 4;
                hud.Add(_preview);
            }

            var right = Ui.Box().Column(Justify.FlexStart, Align.FlexEnd);
            var row = Ui.Box().Row(Justify.FlexEnd);
            _hearts = Ui.Box().Row().Bg(T.Surface).Radius(999).Ink(T.Ink).Pad(8, 8);
            for (var i = 0; i < 3; i++)
            {
                var idx = i;
                _heartViews[i] = new VectorView((p, r) => Art.Heart(p, r, idx < _g.LivesLeft ? T.Error : WithAlpha(T.OnSurfaceVariant, 0.3f))).Size(20, 20);
                _hearts.Add(_heartViews[i]);
            }
            _hearts.Hidden(_p.Lives == 0);
            row.Add(_hearts);

            _pauseBtn = Ui.Tap(TogglePause, "Pause game");
            _pauseBtn.Bg(T.Surface).Radius(8).Ink(T.Ink).Column(Justify.Center, Align.Center);
            _pauseBtn.Size(44, 44);
            _pauseBtn.style.minWidth = _pauseBtn.style.minHeight = 44;
            _pauseBtn.style.marginLeft = 8;
            _pauseIcon = new VectorView((p, r) =>
            {
                if (_phase == Phase.Playing) Art.PauseIcon(p, r, T.OnSurface);
                else Art.PlayIcon(p, r, T.OnSurface);
            }).Size(20, 20);
            _pauseBtn.Add(_pauseIcon);
            row.Add(_pauseBtn);
            right.Add(row);

            _magnet = Ui.Tap(ToggleMagnet, "Magnet helper");
            _magnet.Row(Justify.Center).Bg(T.Accent).Radius(999).Ink(T.Ink).Pad(10, 6);
            _magnet.style.minHeight = 32;
            _magnet.style.marginTop = 8;
            _magnet.Add(new VectorView((p, r) => Art.Bolt(p, r, T.OnAccent)).Size(16, 16));
            _magnetLabel = Ui.Text("Magnet Ready", 12, T.OnAccent, Ui.BodyBold).NoPick();
            _magnetLabel.style.marginLeft = 4;
            _magnet.Add(_magnetLabel);
            _magnet.Hidden(!S.magnetButton);
            _magnetOn = S.assist > 0;
            _magnetLabel.text = _magnetOn ? "Magnet On" : "Magnet Ready";
            right.Add(_magnet);
            hud.Add(right);
            return hud;
        }

        VisualElement BuildPerch()
        {
            var perch = Ui.Box("perch").Column().NoPick();
            // The three hens walk along the rafter to the lane of the next egg (positions come from the engine).
            _henRow = Ui.Box().NoPick();
            _henRow.style.height = 50;
            for (var i = 0; i < 3; i++)
            {
                var hen = new HenActor(T, T.Hens[i], i);
                hen.View.Absolute(0, null).Size(56, 50);
                hen.View.style.bottom = 0;
                _henRow.Add(hen.View);
                _hens[i] = hen;
            }
            perch.Add(_henRow);
            var beam = new VectorView((p, r) => Scenery.Beam(p, r, T)).Size(null, 20);
            beam.style.marginTop = -6;
            perch.Add(beam);
            return perch;
        }

        VisualElement BuildArena()
        {
            _arena = Ui.Box("arena").Grow();
            _arena.style.overflow = Overflow.Hidden;
            _arena.style.minHeight = 240;

            _lanes = new VectorView((p, r) =>
            {
                if (!_p.Lanes) return;
                var n = _p.LaneCount;
                for (var i = 1; i < n; i++)
                {
                    var x = r.x + r.width * i / n;
                    Art.DashedLine(p, new Vector2(x, r.y), new Vector2(x, r.yMax), T.LaneLine, 2, 8, 6);
                }
            }).Fill();
            _arena.Add(_lanes);

            // Fingers control: number each lane (with the hand shape) so the child knows what to show.
            if (UsesFingers && _p.Lanes)
            {
                var n = _p.LaneCount;
                var labels = Ui.Box().Absolute(0, 4, 0).Row().NoPick();
                _laneLabels = new Label[n];
                for (var i = 0; i < n; i++)
                {
                    var col = Ui.Box().Grow().Column(Justify.FlexStart, Align.Center).NoPick();
                    col.style.width = 0;
                    var num = Ui.Text((i + 1).ToString(), 16, T.OnSurface, Ui.DisplayBold).NoPick();
                    num.Bg(T.Surface).Radius(999).Ink(T.Ink, 2, false).Pad(8, 0);
                    col.Add(num);
                    var how = Ui.Text(FingerLanes.HowTo(i + 1), 11, T.OnSurfaceVariant, Ui.Body).NoPick();
                    col.Add(how);
                    _laneLabels[i] = num;
                    labels.Add(col);
                }
                _arena.Add(labels);
            }

            _guided = new VectorView((p, r) =>
            {
                if (!_guidedX.HasValue) return;
                var x = r.x + _guidedX.Value * r.width;
                var y = RimY() - 30;
                var pulse = Motion ? 0.6f + Mathf.Sin(_time * 4) * 0.3f : 1;
                p.strokeColor = WithAlpha(T.Primary, pulse);
                p.lineWidth = 5;
                p.BeginPath();
                p.Arc(new Vector2(x, y), 32, Angle.Degrees(0), Angle.Degrees(360));
                p.Stroke();
            }).Fill();
            _arena.Add(_guided);

            // Touch: the basket follows the finger left and right (it stays on the grass).
            var zones = Ui.Box().Fill();
            zones.pickingMode = PickingMode.Position;
            zones.tooltip = "Drag to move the basket";
            void Drag(Vector2 world)
            {
                if (_arena.layout.width <= 0 || _arena.layout.height <= 0) return;
                var local = _arena.WorldToLocal(world);
                _dragX = Mathf.Clamp01(local.x / _arena.layout.width);
                _overrideUntil = Time.unscaledTime + (UsesHand ? 2.5f : 1e9f);
                if (_phase == Phase.Ready && !UsesHand) StartOrResume();
            }
            zones.RegisterCallback<PointerDownEvent>(e => Drag(e.position), TrickleDown.TrickleDown);
            zones.RegisterCallback<PointerMoveEvent>(e => { if (e.pressedButtons != 0) Drag(e.position); }, TrickleDown.TrickleDown);
            _arena.Add(zones);

            _eggLayer = Ui.Box().Fill().NoPick();
            _arena.Add(_eggLayer);

            _basket = new VectorView((p, r) => Art.Basket(p, r, T)).Absolute(0, 0);
            _arena.Add(_basket);

            _card = Ui.Box().Absolute(32, null, 32).Bg(T.Surface).Radius(16).Ink(T.Ink).Pad(20, 16).Column(Justify.Center, Align.Center);
            _card.style.top = Length.Percent(18);
            _cardTitle = Ui.Text("", 24, T.OnSurface, Ui.DisplayBold);
            _cardBody = Ui.Text("", 14, T.OnSurfaceVariant);
            _cardButton = Ui.BigButton("Start", StartOrResume, T.Primary, T.OnPrimary, T.Ink, small: true);
            _cardButton.style.marginTop = 12;
            _cardButton.style.alignSelf = Align.Stretch;
            _card.Add(_cardTitle);
            _card.Add(_cardBody);
            _card.Add(_cardButton);
            _arena.Add(_card);
            return _arena;
        }

        void BuildPauseSheet()
        {
            _overlay = Ui.Box().Fill().Bg(new Color(0, 0, 0, 0.4f)).Column(Justify.Center, Align.Center).Pad(24, 24);
            _sheet = Ui.Box().Bg(T.Surface).Radius(16).Ink(T.Ink, 2).Pad(24, 20).Column();
            _sheet.style.width = Length.Percent(100);
            _sheet.style.maxWidth = 320;
            var head = Ui.Box().Row(Justify.SpaceBetween, Align.FlexStart);
            var titles = Ui.Box().Column().Grow();
            titles.Add(Ui.Text("Paused", 24, T.OnSurface, Ui.DisplayBold, TextAnchor.MiddleLeft));
            titles.Add(Ui.Text("Take a little break.", 14, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft));
            head.Add(titles);
            var close = Ui.Tap(StartOrResume, "Close");
            close.Bg(T.SurfaceLow).Radius(8).Ink(T.Ink, 2, false).Column(Justify.Center, Align.Center);
            close.Size(36, 36);
            close.style.minWidth = close.style.minHeight = 36;
            close.Add(new VectorView((p, r) => Art.Close(p, r, T.OnSurface)).Size(18, 18));
            head.Add(close);
            _sheet.Add(head);
            var readout = Ui.Box().Bg(T.SurfaceLow).Radius(8).Ink(T.LaneLine, 2, false).Pad(12, 10);
            readout.style.marginTop = 16;
            readout.Add(Ui.Text("", 14, T.OnSurface, Ui.Mono, TextAnchor.MiddleLeft));
            readout.name = "readout";
            _sheet.Add(readout);
            var buttons = Ui.Box().Column();
            buttons.style.marginTop = 16;
            buttons.Add(Ui.BigButton("Keep playing", StartOrResume, T.Primary, T.OnPrimary, T.Ink, small: true));
            buttons.Add(Ui.BigButton("Start again", () => App.Show(new GameScreen()), T.Surface, T.OnSurface, T.Ink, small: true));
            buttons.Add(Ui.BigButton("Home", () => App.Show(new HomeScreen()), T.Surface, T.OnSurface, T.Ink, small: true));
            buttons.Gap(10);
            _sheet.Add(buttons);
            _overlay.Add(_sheet);
            _overlay.Hidden(true);
            Host.Add(_overlay);
        }

        // ================================================================== flow
        void StartOrResume()
        {
            if (_phase == Phase.Ready)
            {
                _phase = Phase.Playing;
                _startedAt = Time.unscaledTime;
                // A phone whose hand tracking is slow gets a lower top speed, so the eggs stay catchable.
                if (UsesHand) GameEngine.FitToTracker(_p, App.Hand.DetectFps);
                App.Audio.Play(Sfx.Start);
                ShowCard(false);
            }
            else if (_phase == Phase.Paused)
            {
                _phase = Phase.Playing;
                _pause = PauseReason.None;
                _overlay.Hidden(true);
                ShowCard(false);
                App.Audio.Play(Sfx.Tap);
            }
            _pauseIcon.Redraw();
        }

        void Pause(PauseReason reason)
        {
            if (_phase != Phase.Playing) return;
            _phase = Phase.Paused;
            _pause = reason;
            App.Audio.SetGuide(false);
            if (reason == PauseReason.User)
            {
                var readout = _p.Total == int.MaxValue ? $"{_g.Caught} eggs so far" : $"{_g.Caught} of {_p.Total} eggs so far";
                var hand = App.Hand;
                if (UsesHand && hand.DetectFps > 0)
                    readout += $"\ncamera {hand.DetectFps:0} fps, {hand.LatencyMs:0} ms ({hand.Engine})";
                _overlay.Q<VisualElement>("readout").Q<Label>().text = readout;
                _overlay.Hidden(false);
                Say(Strings.Resting);
            }
            else
            {
                ShowCard(true);
                Say(Strings.CantSee);
            }
            _pauseIcon.Redraw();
        }

        void TogglePause()
        {
            if (_phase == Phase.Playing) Pause(PauseReason.User);
            else StartOrResume();
        }

        void ToggleMagnet()
        {
            _magnetOn = !_magnetOn;
            _p.Assist = _magnetOn ? Math.Max(2, S.assist) : 0;
            _magnetLabel.text = _magnetOn ? "Magnet On" : "Magnet Ready";
            App.Audio.Play(Sfx.Tap);
            Say(_magnetOn ? "Magnet on. Eggs will drift to your basket." : "Magnet off.");
        }

        void ShowCard(bool show)
        {
            _card.Hidden(!show);
            if (!show) return;
            if (_phase == Phase.Paused && _pause == PauseReason.HandLost)
            {
                _cardTitle.text = "I can't see your hand";
                _cardBody.text = App.Hand.HandLocked
                    ? "Show me the same hand again. Other hands are ignored."
                    : "Come a little closer, or check the light.";
                _cardButton.Hidden(true);
            }
            else
            {
                _cardTitle.text = UsesFingers ? "Show me a number" : UsesHand ? (S.trackPoint == TrackPoint.Finger ? "Point your finger" : "Show your hand") : "Ready?";
                _cardBody.text = UsesFingers ? "1 to 4 fingers, open hand for 5, thumbs up for 6. The game starts when I can see your hand."
                    : UsesHand ? "The game starts when I can see you." : Strings.Instructions(S.mode, S.control, S.trackPoint, S.targetColor, S.countingGoal);
                _cardButton.Hidden(false);
            }
        }

        void Finish()
        {
            _phase = Phase.Done;
            App.Audio.SetGuide(false);
            App.Audio.Play(Sfx.Done);
            App.Haptic(Buzz.Success);
            var stars = GameEngine.StarsFor(_g.Caught, _p.Total, _p.Calm);
            var data = App.Data;
            data.totalStars += stars;
            if (_g.Points > S.bestScore) S.bestScore = _g.Points;
            data.sessions.Insert(0, new SessionStat
            {
                date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                caught = _g.Caught,
                missed = _g.Missed,
                eggs = _g.Spawned,
                durationSec = Time.unscaledTime - _startedAt,
                stars = stars,
                mode = S.mode,
                control = S.control,
                reachMin = _reachMax >= _reachMin ? _reachMin : -1,
                reachMax = _reachMax >= _reachMin ? _reachMax : -1,
            });
            if (data.sessions.Count > 30) data.sessions.RemoveRange(30, data.sessions.Count - 30);
            App.Save();
            App.Show(new ResultsScreen(_g.Caught, _p.Total == int.MaxValue ? 0 : _p.Total, stars, _g.Points));
        }

        public override void Exit()
        {
            App.Audio.SetGuide(false);
            App.Hand.StopCamera();
        }

        // ================================================================== input
        /// <summary>Keys/voice: move the basket to an x (0..1).</summary>
        void MoveTo(float x)
        {
            _dragX = Mathf.Clamp01(x);
            _overrideUntil = Time.unscaledTime + (UsesHand ? 2.5f : 1e9f);
            if (_phase == Phase.Ready && !UsesHand) StartOrResume();
        }

        float LaneStep => 1f / Mathf.Max(3, _p.LaneCount);

        public override void OnKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftArrow:
                case KeyCode.A:
                    MoveTo(_displayX - LaneStep); break;
                case KeyCode.RightArrow:
                case KeyCode.D:
                    MoveTo(_displayX + LaneStep); break;
                case KeyCode.Space:
                case KeyCode.Return:
                    TogglePause(); break;
                case KeyCode.Escape:
                    if (_phase == Phase.Playing) Pause(PauseReason.User); else App.Show(new HomeScreen());
                    break;
            }
        }

        public override void OnVoice(VoiceCommand c)
        {
            switch (c)
            {
                case VoiceCommand.Left: MoveTo(1f / 6f); break;
                case VoiceCommand.Middle: MoveTo(0.5f); break;
                case VoiceCommand.Right: MoveTo(5f / 6f); break;
                case VoiceCommand.Start: StartOrResume(); break;
                case VoiceCommand.Pause: Pause(PauseReason.User); break;
                case VoiceCommand.Home: App.Show(new HomeScreen()); break;
                case VoiceCommand.Help:
                    Say(Strings.Instructions(S.mode, S.control, S.trackPoint, S.targetColor, S.countingGoal)); break;
                case VoiceCommand.Repeat: App.Tts.Repeat(); break;
            }
        }

        (float w, float h) BasketSize()
        {
            var bw = Mathf.Min(_p.BasketW * _arena.layout.width, 120);
            return (bw, bw * 52f / 96f);
        }

        /// <summary>Lowest the basket rim can go (basket resting on the grass), as 0..1 of the play area.</summary>
        float LowestRim()
        {
            var ah = Mathf.Max(1, _arena.layout.height);
            var (_, bh) = BasketSize();
            return Mathf.Clamp((ah - bh - 6 + bh * 8f / 52f) / ah, 0.5f, 0.95f);
        }

        /// <summary>Basket rim height in pixels (for drawing eggs, popups and the guided ring).</summary>
        float RimY() => (_displayY < 0 ? LowestRim() : _displayY) * _arena.layout.height;

        // ================================================================== frame
        public override void Tick(float dt)
        {
            _time += dt;
            var now = Time.unscaledTime;
            _preview?.Tick();
            UpdateHandInput(now);
            UpdateBasket(dt);

            if (_phase == Phase.Playing)
            {
                foreach (var ev in GameEngine.Step(_g, _p, dt)) Handle(ev);
                if (_phase == Phase.Done) return;
                UpdateGuide();
            }

            UpdateHens(dt);
            UpdateEggs();
            UpdatePopups(dt);
            UpdateHud();
            UpdateLaneLabels();
            _guided.Redraw();
            _fx.Step(dt);
            DriftClouds();
        }

        void UpdateHandInput(float now)
        {
            if (!UsesHand) return;
            var cam = App.Hand;
            var msg = CameraText.Message(cam);
            if (msg != null && _phase == Phase.Ready) _cardBody.text = msg;
            if (cam.Status != CameraStatus.On) return;

            var s = cam.Latest;
            var visible = s.Visible && now - s.Time < 0.5f;
            if (visible)
            {
                _handLostAt = -1;
                if (_handSeenSince < 0) _handSeenSince = now;
                _reachMin = Mathf.Min(_reachMin, s.X);
                _reachMax = Mathf.Max(_reachMax, s.X);
                if (UsesFingers && s.Time != _lastFingerSample)
                {
                    _lastFingerSample = s.Time;
                    _fingerLanes.Push(FingerLanes.LaneFor(s.Fingers));
                }
                // Faster eggs: less smoothing and a smaller dead zone, so the basket is snappier when it matters.
                var ramp = _phase == Phase.Playing ? GameEngine.Ramp(_g, _p) : 1f;
                if (s.Time != _lastSampleTime)
                {
                    // Filter each camera sample once, stamped with its capture time (not the render frame).
                    _lastSampleTime = s.Time;
                    _filter.MinCutoff = _baseCutoff * ramp;
                    _filter.Filter(s.X, s.Time * 1000.0);
                }
                // Every frame: lead the finger by how old the camera picture is (capture → now, plus one frame to the
                // screen), using its measured speed. The basket sits where the finger is now and moves at 60 fps.
                var ahead = Mathf.Min(0.15f, now - s.Time + 1f / 60f);
                var px = Tracking.Predict((float)_filter.Value, (float)_filter.Velocity, ahead, 0.08f);
                var dz = (S.trackPoint == TrackPoint.Finger ? 0.008f : 0.005f) / ramp;
                _handHeld = Tracking.DeadZone(Tracking.MapToScreen(px, S.calMinX, S.calMaxX), _handHeld, dz);

                if (_phase == Phase.Ready && now - _handSeenSince > 0.9f) StartOrResume();
                else if (_phase == Phase.Paused && _pause == PauseReason.HandLost && now - _handSeenSince > 0.6f) StartOrResume();
            }
            else
            {
                _handSeenSince = -1;
                if (_handLostAt < 0) _handLostAt = now;
                if (_phase == Phase.Playing && now - _handLostAt > 1.2f && now > _overrideUntil) Pause(PauseReason.HandLost);
            }

            if (cam.Light >= 0 && cam.Light < 0.12f && now - _lastDarkWarning > 20)
            {
                _lastDarkWarning = now;
                Say(Strings.TooDark);
            }
        }

        void UpdateBasket(float dt)
        {
            var now = Time.unscaledTime;
            if (now >= _overrideUntil) _dragX = null;
            var aw = _arena.layout.width;
            var ah = _arena.layout.height;
            if (aw <= 0 || ah <= 0) return;
            // The basket only moves left and right; it rests on the grass.
            _displayY = LowestRim();

            var tx = _displayX;
            if (_dragX.HasValue) tx = _dragX.Value;
            else if (UsesHand && App.Hand.Status == CameraStatus.On)
            {
                var n = Math.Max(1, _p.LaneCount);
                if (UsesFingers)
                {
                    // Number of fingers = lane (1-based); a fist keeps the basket where it is.
                    if (_fingerLanes.Lane > 0) tx = GameEngine.LaneCenter(Math.Min(n, _fingerLanes.Lane) - 1, n);
                }
                else if (_p.Lanes)
                {
                    // Lane snapping: the finger only has to be roughly in a lane; the basket sits in its centre.
                    _snapLane = Tracking.ToLane(_handHeld, _snapLane, n);
                    tx = GameEngine.LaneCenter(_snapLane, n);
                }
                else tx = _handHeld;
            }
            var follow = 40f * (_phase == Phase.Playing ? GameEngine.Ramp(_g, _p) : 1f);
            var k = Motion ? 1 - Mathf.Exp(-dt * follow) : 1;
            _displayX = Mathf.Lerp(_displayX, tx, k);
            _g.BasketX = _displayX;
            _g.BasketY = _displayY;

            var (bw, bh) = BasketSize();
            _basket.style.width = bw;
            _basket.style.height = bh;
            _basket.style.left = _displayX * aw - bw / 2;
            _basket.style.top = _displayY * ah - bh * 8f / 52f;
        }

        void UpdateGuide()
        {
            Egg egg = null;
            foreach (var e in _g.Eggs) if (egg == null || e.Y > egg.Y) egg = e;
            if (egg != null && S.audioGuide)
            {
                var under = GameEngine.IsUnderBasket(egg, _g, _p);
                if (under && _underEgg != egg.Id) App.Haptic(Buzz.Light);
                _underEgg = under ? egg.Id : (int?)null;
            }
            if (!S.audioGuide || egg == null) { App.Audio.SetGuide(false); return; }
            var dx = Mathf.Abs(egg.X - _g.BasketX);
            var align = GameEngine.IsUnderBasket(egg, _g, _p) ? 1 : Mathf.Max(0, 1 - dx / 0.7f) * 0.95f;
            App.Audio.SetGuide(true, egg.X * 2 - 1, Mathf.Clamp01(egg.Y / Mathf.Max(0.1f, _g.BasketY)), align);
        }

        // ================================================================== events
        void Handle(GameEvent ev)
        {
            var egg = ev.Egg;
            var pan = egg != null ? egg.X * 2 - 1 : 0;
            switch (ev.Type)
            {
                case GameEventType.Spawn:
                {
                    var henIndex = Mathf.Clamp(egg.Hen >= 0 ? egg.Hen : GameEngine.NearestLane(egg.X), 0, 2);
                    LayEgg(henIndex);
                    if (Motion && T.Scenery)
                    {
                        var hb = _hens[henIndex].View.worldBound;
                        _fx.Feathers(_fx.WorldToLocal(new Vector2(hb.center.x, hb.yMax - 6)), T.Hens[henIndex], T.Ink, 13);
                    }
                    if (S.henVoice == HenVoice.Off) App.Audio.Play(Sfx.Spawn, pan);
                    else App.Audio.PlayHen(S.henVoice, pan, egg.Kind == EggKind.Golden);
                    _guidedX = null;
                    if (S.announceEggs) Say($"Egg on the {Where(egg)}!");
                    break;
                }
                case GameEventType.Target:
                    _guidedX = ev.Value;
                    Say($"Next egg: {GameEngine.SideName(ev.Value)}");
                    break;
                case GameEventType.Catch:
                {
                    App.Audio.Play(Sfx.Catch, pan);
                    App.Haptic(Buzz.Success);
                    var golden = egg.Kind == EggKind.Golden;
                    if (Motion)
                    {
                        var at = ArenaToFx(egg.X * _arena.layout.width, RimY());
                        if (golden) _fx.Burst(at, new[] { Theme.Golden, Color.white, Theme.Hex("#FFE08A") }, 18, 280, 10);
                        else _fx.Burst(at, new[] { Color.white, T.Accent, Theme.Hex("#BFE9E3") }, 10, 200, 7);
                    }
                    AddPopup(egg.X, golden ? "Golden Catch!" : S.showScoreDetails ? $"+{ev.Points}" : "+1");
                    var n = _g.Caught;
                    if (S.mode == GameMode.Counting)
                    {
                        var left = Math.Max(0, S.countingGoal - n);
                        Say(left > 0 ? $"{n}! {left} more to go!" : $"{n}! You did it!");
                    }
                    else if (S.mode == GameMode.Colour) Say($"You found a {Strings.ColorName(egg.Color)} egg!");
                    else Say(n % 5 == 0 ? $"{n} eggs! Amazing!" : Strings.Pick(Strings.Praise));
                    break;
                }
                case GameEventType.Miss:
                    SplatEgg(egg);
                    App.Audio.Play(Sfx.Miss, pan);
                    App.Haptic(Buzz.Light);
                    Say(Strings.Pick(Strings.Nearly));
                    break;
                case GameEventType.Hint:
                    Say($"The egg is waiting on the {Where(egg)}! Move your {(UsesHand && S.trackPoint == TrackPoint.Finger ? "finger" : UsesHand ? "hand" : "basket")} there.");
                    break;
                case GameEventType.LetGo:
                    Say("Good choice!");
                    break;
                case GameEventType.WrongColor:
                    Say($"That one was {Strings.ColorName(egg.Color)}. Look for {Strings.ColorName(_p.TargetColor)}!");
                    break;
                case GameEventType.Avoid:
                    if (egg.Y >= 1) SplatEgg(egg); // the spotty egg was let fall
                    Say(egg.Y < 1 ? "Let the spotty eggs fall!" : "Good thinking! You let it fall.");
                    break;
                case GameEventType.LifeLost:
                    foreach (var h in _heartViews) h.Redraw(); // quiet: no flash, no "game over"
                    break;
                case GameEventType.Done:
                    Finish();
                    break;
            }
        }

        string Where(Egg e) => GameEngine.SideName(e.X);

        /// <summary>Cracked egg on the grass where it landed.</summary>
        void SplatEgg(Egg egg)
        {
            if (!Motion) return;
            var aw = _arena.layout.width;
            var ah = _arena.layout.height;
            if (aw <= 0) return;
            var rotten = egg.Kind == EggKind.Rotten;
            var shell = rotten ? Theme.Rotten : egg.Kind == EggKind.Golden ? Theme.Golden : S.mode == GameMode.Colour ? Theme.EggColorOf(egg.Color) : Theme.FarmEgg;
            var yolk = rotten ? Theme.Hex("#9AA84A") : Theme.Hex("#FFB627");
            _fx.Splat(ArenaToFx(egg.X * aw, ah - 10), shell, yolk, T.Ink, _p.EggW * aw * 1.3f);
        }

        void LayEgg(int henIndex)
        {
            // The hen does her lay squash (and squawk); no comic speech bubble or feathers, as in the mockup.
            _hens[Mathf.Clamp(henIndex, 0, 2)].Lay(_time);
        }

        // ================================================================== hens, eggs, popups, HUD
        void UpdateHens(float dt)
        {
            var idleAllowed = Motion && T.AllowIdleMotion && S.henIdleMotion;
            var w = _henRow.layout.width;
            for (var i = 0; i < 3; i++)
            {
                var busy = false;
                foreach (var e in _g.Eggs)
                    if ((e.Hen >= 0 ? e.Hen : GameEngine.NearestLane(e.X)) == i && e.Y < 0.3f) busy = true;
                var walking = _g.WalkingHen == i && _phase == Phase.Playing;
                if (w > 0) _hens[i].View.style.left = _g.HenX[i] * w - 28;
                _hens[i].Update(_time, Motion, idleAllowed && !busy && !walking, walking);
            }
        }

        void UpdateEggs()
        {
            var aw = _arena.layout.width;
            if (aw <= 0) return;
            var colourful = S.mode == GameMode.Colour;
            var seen = new HashSet<int>();
            foreach (var egg in _g.Eggs)
            {
                seen.Add(egg.Id);
                if (!_eggViews.TryGetValue(egg.Id, out var holder))
                {
                    holder = Ui.Box().Absolute(0, 0).NoPick();
                    var e = egg;
                    var view = new VectorView((p, r) => Art.Egg(p, r, T, e.Kind, e.Color, colourful, S.shapeMarkers)).Fill();
                    holder.Add(view);
                    // Chip under the egg, as in the mockup: +10 (white), +50 (gold), Dodge (pink).
                    Label tag = null;
                    if (egg.Kind == EggKind.Rotten)
                    {
                        tag = Ui.Text("Dodge", 12, T.OnErrorContainer, Ui.Mono).NoPick();
                        tag.Bg(T.ErrorContainer);
                    }
                    else if (S.showScoreDetails && S.mode == GameMode.Classic)
                    {
                        var golden = egg.Kind == EggKind.Golden;
                        tag = Ui.Text(golden ? $"+{GameEngine.GoldenPoints}" : $"+{GameEngine.NormalPoints}", 12, golden ? T.OnAccent : T.OnSurface, Ui.Mono).NoPick();
                        tag.Bg(golden ? T.Accent : T.Surface);
                    }
                    if (tag != null)
                    {
                        tag.Radius(999).Ink(T.Ink, 2, false).Pad(8, 1);
                        // Centred under the egg: a wide absolute row with the chip in the middle.
                        var wrap = Ui.Box().NoPick().Row(Justify.Center).Absolute(-40, null, -40);
                        wrap.style.top = Length.Percent(100);
                        wrap.style.marginTop = 6;
                        wrap.Add(tag);
                        holder.Add(wrap);
                    }
                    _eggLayer.Add(holder);
                    _eggViews[egg.Id] = holder;
                }
                var w = _p.EggW * aw;
                var h = w * 44f / 36f;
                var y = egg.Y * _arena.layout.height;
                holder.style.width = w;
                holder.style.height = h;
                holder.style.left = egg.X * aw - w / 2;
                holder.style.top = y - h;
                var waiting = _p.Calm && egg.Waited > 0;
                var wobble = waiting && Motion ? Mathf.Sin(_time * 6) * 6 : 0;
                holder.style.rotate = new Rotate(Angle.Degrees(wobble));
            }
            var gone = new List<int>();
            foreach (var kv in _eggViews) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone)
            {
                _eggViews[id].RemoveFromHierarchy();
                _eggViews.Remove(id);
            }
        }

        void AddPopup(float x, string text)
        {
            var l = Ui.Text(text, 12, T.OnPrimary, Ui.BodyBold).NoPick();
            l.Bg(T.Primary).Radius(999).Ink(T.Ink, 2).Pad(10, 4);
            l.style.position = Position.Absolute;
            _arena.Add(l);
            _popups.Add(new Popup { Label = l, X = x, Y = RimY() - 70 });
        }

        void UpdatePopups(float dt)
        {
            var aw = _arena.layout.width;
            for (var i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Age += dt;
                if (p.Age > 1.4f) { p.Label.RemoveFromHierarchy(); _popups.RemoveAt(i); continue; }
                var w = p.Label.layout.width > 0 ? p.Label.layout.width : 80;
                p.Label.style.left = Mathf.Clamp(p.X * aw - w / 2, 4, Mathf.Max(4, aw - w - 4));
                p.Label.style.top = p.Y - (Motion ? p.Age * 40 : 0);
                p.Label.style.opacity = Mathf.Clamp01(1.4f - p.Age);
            }
        }

        /// <summary>Clouds drift slowly from left to right and wrap around (still when motion is reduced).</summary>
        void DriftClouds()
        {
            if (_clouds == null) return;
            var w = Host.layout.width;
            if (w <= 0) return;
            float[] speed = { 9f, 6f, 4f };
            float[] offset = { 0.1f, 0.62f, 0.35f };
            for (var i = 0; i < _clouds.Length; i++)
            {
                var span = w + 120;
                var x = Motion ? Mathf.Repeat(offset[i] * span + _time * speed[i], span) - 100 : offset[i] * w;
                _clouds[i].style.left = x;
            }
        }

        /// <summary>A point in the play area (pixels) in the effects layer's coordinates.</summary>
        Vector2 ArenaToFx(float x, float y) => _arena.ChangeCoordinatesTo(_fx, new Vector2(x, y));

        /// <summary>Fingers control: highlight the lane number the child is showing.</summary>
        void UpdateLaneLabels()
        {
            if (_laneLabels == null || _fingerLanes.Lane == _labelLane) return;
            _labelLane = _fingerLanes.Lane;
            for (var i = 0; i < _laneLabels.Length; i++)
            {
                var on = i == _labelLane - 1;
                _laneLabels[i].Bg(on ? T.Primary : T.Surface);
                _laneLabels[i].style.color = on ? T.OnPrimary : T.OnSurface;
            }
        }

        void UpdateHud()
        {
            var details = S.showScoreDetails;
            _scoreTitle.text = details ? "Score" : "Eggs";
            _streak.Hidden(!details);
            _streak.text = "x" + GameEngine.Multiplier(_g.Streak);
            _scoreValue.text = details ? _g.Points.ToString("N0") : _g.Caught.ToString();
            _scoreSub.text = details
                ? $"Best {Math.Max(S.bestScore, _g.Points):N0}"
                : S.mode == GameMode.Free ? "free play" : S.mode == GameMode.Counting ? $"of {S.countingGoal}" : $"of {_p.Total}";
        }
    }

    /// <summary>One hen on the rafter: idle hop + wing flap (decoration) and the lay burst (gameplay cue).</summary>
    public sealed class HenActor
    {
        public readonly VectorView View;
        public readonly int Index;
        float _layAt = -99;
        float _wing;
        readonly float _period, _delay;

        // Keyframes from the mockup: [t, translateY px, scaleX, scaleY, wing deg]
        static readonly float[][] Hop =
        {
            new[] { 0f, 0f, 1f, 1f, 0f }, new[] { 0.7f, 0f, 1f, 1f, 0f }, new[] { 0.76f, -10f, 0.94f, 1.08f, -28f },
            new[] { 0.83f, 3f, 1.1f, 0.88f, 4f }, new[] { 0.9f, -3f, 0.98f, 1.03f, 0f }, new[] { 1f, 0f, 1f, 1f, 0f },
        };
        static readonly float[][] LayKeys =
        {
            new[] { 0f, 0f, 1f, 1f, 0f }, new[] { 0.25f, -12f, 0.92f, 1.1f, -28f }, new[] { 0.55f, 4f, 1.12f, 0.86f, 8f },
            new[] { 0.8f, -3f, 0.98f, 1.03f, 0f }, new[] { 1f, 0f, 1f, 1f, 0f },
        };
        const float LaySec = 0.48f;

        public HenActor(Theme t, Color body, int index)
        {
            Index = index;
            _period = new[] { 2.4f, 2.1f, 2.7f }[index];
            _delay = new[] { 0f, 0.4f, 0.8f }[index];
            View = new VectorView((p, r) => Art.Hen(p, r, t, body, _wing));
            View.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            View.style.borderTopLeftRadius = View.style.borderTopRightRadius = View.style.borderBottomLeftRadius = View.style.borderBottomRightRadius = 18;
            View.tooltip = "Hen";
        }

        public void Lay(float time) => _layAt = time;

        static float[] Sample(float[][] keys, float k)
        {
            if (k <= 0 || k >= 1) return keys[0];
            var i = 0;
            while (i < keys.Length - 2 && k > keys[i + 1][0]) i++;
            var a = keys[i];
            var b = keys[i + 1];
            var u = Mathf.Clamp01((k - a[0]) / Mathf.Max(1e-4f, b[0] - a[0]));
            u = u * u * (3 - 2 * u);
            var o = new float[5];
            for (var j = 0; j < 5; j++) o[j] = Mathf.Lerp(a[j], b[j], u);
            return o;
        }

        public void Update(float time, bool motion, bool idle, bool walking = false)
        {
            float[] pose = null;
            var layAge = time - _layAt;
            if (layAge >= 0 && layAge < LaySec && motion)
            {
                pose = Sample(LayKeys, layAge / LaySec);
            }
            else if (walking && motion)
            {
                // Waddle: little steps with a side-to-side tilt while she walks to the next lane.
                var step = time * 10f;
                View.style.rotate = new Rotate(Angle.Degrees(Mathf.Sin(step) * 8f));
                View.style.translate = new Translate(0, -Mathf.Abs(Mathf.Sin(step)) * 4f);
                View.style.scale = new Scale(Vector3.one);
                var wing = Mathf.Sin(step) > 0 ? -12f : 0f;
                if (Mathf.Abs(_wing - wing) > 0.5f) { _wing = wing; View.Redraw(); }
                return;
            }
            else if (idle)
            {
                var k = Mathf.Repeat(time - _delay, _period) / _period;
                pose = Sample(Hop, k);
            }
            View.style.rotate = new Rotate(Angle.Degrees(0));

            // Reduced motion: a short static glow behind the hen instead of the bounce.
            var highlight = !motion && layAge >= 0 && layAge < 0.5f;
            View.style.backgroundColor = highlight ? new Color(1f, 0.92f, 0.45f, 0.7f) : Color.clear;

            if (pose == null)
            {
                View.style.translate = new Translate(0, 0);
                View.style.scale = new Scale(Vector3.one);
                if (_wing != 0) { _wing = 0; View.Redraw(); }
                return;
            }
            View.style.translate = new Translate(0, pose[1]);
            View.style.scale = new Scale(new Vector3(pose[2], pose[3], 1));
            if (Mathf.Abs(_wing - pose[4]) > 0.5f) { _wing = pose[4]; View.Redraw(); }
        }
    }
}
