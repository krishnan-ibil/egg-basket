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
        int _lane = 1;
        float _displayX = 0.5f, _snapFrom = 0.5f, _snapTo = 0.5f, _snapT = 1;
        int? _overrideLane;
        float _overrideUntil;
        float? _dragX;
        float _handHeld = 0.5f;
        float _lastSampleTime = -1;
        OneEuro _filter;
        float _handSeenSince = -1, _handLostAt = -1;
        float _reachMin = 1, _reachMax = 0;
        float _lastDarkWarning = -99;
        int? _underEgg;
        bool _magnetOn;

        // ------------------------------------------------------------------ UI
        VisualElement _arena, _eggLayer, _overlay, _sheet, _card, _fx;
        Label _scoreTitle, _scoreValue, _scoreSub, _streak, _cardTitle, _cardBody, _magnetLabel;
        Button _cardButton, _pauseBtn;
        VectorView _pauseIcon, _basket, _guided, _lanes;
        VisualElement _hearts, _magnet;
        readonly VectorView[] _heartViews = new VectorView[3];
        readonly HenActor[] _hens = new HenActor[3];
        readonly Button[] _pills = new Button[3];
        readonly Dictionary<int, VisualElement> _eggViews = new Dictionary<int, VisualElement>();
        readonly List<Popup> _popups = new List<Popup>();
        CameraPreview _preview;
        Label _bubble;
        readonly List<Feather> _feathers = new List<Feather>();
        float _bubbleUntil;
        int _bubbleHen = -1;
        float? _guidedX;

        sealed class Popup { public Label Label; public float X, Y, Age; }
        sealed class Feather { public VectorView View; public Vector2 Origin; public float Dir, Up, Spin, Age; }

        bool Motion => !S.reducedMotion;
        bool UsesHand => S.control == ControlMode.Hand;

        // ================================================================== build
        protected override void Build()
        {
            var aspect = Mathf.Max(0.3f, (float)UnityEngine.Screen.width / Mathf.Max(1, UnityEngine.Screen.height));
            _p = GameEngine.ParamsFrom(S, aspect);
            _g = GameEngine.NewGame(_p);
            _filter = Tracking.MakeFilter(S.smoothing, S.trackPoint);
            if (UsesHand) App.Hand.StartCamera();

            Host.Add(new GradientView(T.SkyTop, T.SkyBottom).Fill());
            if (T.Scenery)
            {
                var clouds = Ui.Box().Absolute(16, 64, 16).Row(Justify.SpaceBetween, Align.FlexStart).NoPick();
                clouds.Add(new VectorView((p, r) => Art.CloudBig(p, r, WithAlpha(T.Cloud, 0.8f))).Size(84, 36));
                var small = new VectorView((p, r) => Art.CloudSmall(p, r, WithAlpha(T.Cloud, 0.8f))).Size(68, 28);
                small.style.marginTop = 24;
                clouds.Add(small);
                Host.Add(clouds);
            }

            var page = Ui.Box().Grow().Column();
            Host.Add(page);
            page.Add(BuildHud());
            page.Add(BuildPerch());
            page.Add(BuildArena());

            // Overlay for the hen's speech bubble + feathers (drawn above everything, never catches taps).
            _fx = Ui.Box().Fill().NoPick();
            Host.Add(_fx);
            _bubble = Ui.Text("", 22, T.OnSurface, Ui.Display).NoPick();
            _bubble.Bg(T.Surface).Radius(18).Ink(T.Ink, 3, false).Pad(12, 6);
            _bubble.style.position = Position.Absolute;
            _bubble.Hidden(true);
            _fx.Add(_bubble);

            BuildPauseSheet();
            UpdateHud();
            ShowCard(true);
            Say(Strings.Instructions(S.mode, S.control, S.trackPoint, S.targetColor, S.countingGoal) +
                (UsesHand ? " " + (S.trackPoint == TrackPoint.Finger ? Strings.ShowFinger : Strings.ShowHand) : " Tap start when you're ready."));
        }

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        VisualElement BuildHud()
        {
            var hud = Ui.Box("hud").Row(Justify.SpaceBetween, Align.FlexStart).Pad(16, 0);
            hud.style.paddingTop = 12;
            hud.style.paddingBottom = 8;

            // Score card (simple egg count unless grown-ups turned on score details).
            var card = Ui.Box().Bg(T.Surface).Radius(16).Ink(T.Ink).Pad(16, 8).Column();
            var top = Ui.Box().Row();
            _scoreTitle = Ui.Text("Eggs", 16, T.OnSurfaceVariant, Ui.BodyBold, TextAnchor.MiddleLeft);
            top.Add(_scoreTitle);
            _streak = Ui.Text("x1", 16, T.OnAccent, Ui.Mono);
            _streak.Bg(T.Accent).Radius(999).Ink(T.Ink, 2, false).Pad(8, 0);
            _streak.style.marginLeft = 8;
            top.Add(_streak);
            card.Add(top);
            _scoreValue = Ui.Text("0", 36, T.Primary, Ui.Display, TextAnchor.MiddleLeft);
            card.Add(_scoreValue);
            _scoreSub = Ui.Text("", 16, T.OnSurfaceVariant, Ui.Mono, TextAnchor.MiddleLeft);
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
            _hearts = Ui.Box().Row().Bg(T.Surface).Radius(999).Ink(T.Ink).Pad(8, 6);
            for (var i = 0; i < 3; i++)
            {
                var idx = i;
                _heartViews[i] = new VectorView((p, r) => Art.Heart(p, r, idx < _g.LivesLeft ? T.Error : WithAlpha(T.OnSurfaceVariant, 0.3f))).Size(24, 24);
                _hearts.Add(_heartViews[i]);
            }
            _hearts.Hidden(_p.Lives == 0);
            row.Add(_hearts);

            _pauseBtn = Ui.Tap(TogglePause, "Pause game");
            _pauseBtn.Bg(T.Surface).Radius(12).Ink(T.Ink).Column(Justify.Center, Align.Center);
            _pauseBtn.Size(52, 52);
            _pauseBtn.style.marginLeft = 8;
            _pauseIcon = new VectorView((p, r) =>
            {
                if (_phase == Phase.Playing) Art.PauseIcon(p, r, T.OnSurface);
                else Art.PlayIcon(p, r, T.OnSurface);
            }).Size(28, 28);
            _pauseBtn.Add(_pauseIcon);
            row.Add(_pauseBtn);
            right.Add(row);

            _magnet = Ui.Tap(ToggleMagnet, "Magnet helper");
            _magnet.Row(Justify.Center).Bg(T.Accent).Radius(999).Ink(T.Ink).Pad(10, 4);
            _magnet.style.marginTop = 8;
            _magnet.Add(new VectorView((p, r) => Art.Bolt(p, r, T.OnAccent)).Size(20, 20));
            _magnetLabel = Ui.Text("Magnet Ready", 16, T.OnAccent, Ui.BodyBold).NoPick();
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
            var row = Ui.Box().Row(Justify.SpaceAround, Align.FlexEnd).Pad(16, 0).NoPick();
            for (var i = 0; i < 3; i++)
            {
                var hen = new HenActor(T, T.Hens[i], i);
                hen.View.Size(70, 62);
                var col = Ui.Box().Grow().Row(Justify.Center, Align.FlexEnd).NoPick();
                col.Add(hen.View);
                row.Add(col);
                _hens[i] = hen;
            }
            perch.Add(row);
            var beam = Ui.Box().Size(null, 14).Bg(T.Wood).NoPick();
            beam.style.borderTopWidth = beam.style.borderBottomWidth = 2;
            beam.style.borderTopColor = beam.style.borderBottomColor = T.Ink;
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
                if (!_p.Lanes && S.lanes == LaneMode.Free) return;
                for (var i = 1; i < 3; i++)
                {
                    var x = r.x + r.width * i / 3f;
                    Art.DashedLine(p, new Vector2(x, r.y), new Vector2(x, r.yMax), T.LaneLine, 2, 8, 6);
                }
            }).Fill();
            _arena.Add(_lanes);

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

            // Lane tap zones: tapping a lane snaps the basket there. Dragging (free mode) moves it directly.
            var zones = Ui.Box().Fill().Row();
            for (var i = 0; i < 3; i++)
            {
                var lane = i;
                var z = Ui.Tap(() => { if (_p.Lanes) SetLane(lane, true); }, "Move basket " + GameEngine.LaneName(lane)).Grow();
                z.style.height = Length.Percent(100);
                zones.Add(z);
            }
            void Drag(Vector2 world)
            {
                if (_arena.layout.width <= 0) return;
                var x = Mathf.Clamp01(_arena.WorldToLocal(world).x / _arena.layout.width);
                if (_p.Lanes)
                {
                    // Lanes: move the moment the finger touches (a button click only fires on release).
                    SetLane(x < 1f / 3f ? 0 : x > 2f / 3f ? 2 : 1, true);
                    return;
                }
                _dragX = x;
                _overrideLane = null;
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

            _card = Ui.Box().Absolute(24, null, 24).Bg(T.Surface).Radius(24).Ink(T.Ink, 3).Pad(20, 16).Column(Justify.Center, Align.Center);
            _card.style.top = Length.Percent(18);
            _cardTitle = Ui.Text("", 30, T.OnSurface, Ui.Display);
            _cardBody = Ui.Text("", 20, T.OnSurfaceVariant);
            _cardButton = Ui.BigButton("Start", StartOrResume, T.Primary, T.OnPrimary, T.Ink, small: true);
            _cardButton.style.marginTop = 12;
            _cardButton.style.alignSelf = Align.Stretch;
            _card.Add(_cardTitle);
            _card.Add(_cardBody);
            _card.Add(_cardButton);
            _arena.Add(_card);
            return _arena;
        }

        VisualElement BuildDock()
        {
            var dock = Ui.Box("dock").Bg(T.MeadowDark).Column().Pad(16, 0);
            dock.style.paddingTop = 8;
            dock.style.paddingBottom = 14;
            dock.style.borderTopWidth = 2;
            dock.style.borderTopColor = T.Ink;
            var row = Ui.Box().Row();
            string[] names = { "Left", "Center", "Right" };
            for (var i = 0; i < 3; i++)
            {
                var lane = i;
                var pill = Ui.Tap(() => SetLane(lane, true), names[i] + " lane");
                pill.Grow().Radius(12).Ink(T.Ink).Column(Justify.Center, Align.Center);
                pill.style.height = 56;
                pill.style.marginLeft = pill.style.marginRight = 4;
                pill.Add(Ui.Text(names[i], 20, T.OnSurface, Ui.BodyBold).NoPick());
                _pills[i] = pill;
                row.Add(pill);
            }
            dock.Add(row);
            var hint = Ui.Text(Strings.TapLane, 16, T.OnMeadow, Ui.BodyBold);
            hint.style.marginTop = 8;
            dock.Add(hint);
            RefreshPills();
            return dock;
        }

        void BuildPauseSheet()
        {
            _overlay = Ui.Box().Fill().Bg(new Color(0, 0, 0, 0.4f)).Column(Justify.Center, Align.Center).Pad(24, 24);
            _sheet = Ui.Box().Bg(T.Surface).Radius(24).Ink(T.Ink, 2).Pad(24, 20).Column();
            _sheet.style.width = Length.Percent(100);
            _sheet.style.maxWidth = 420;
            var head = Ui.Box().Row(Justify.SpaceBetween, Align.FlexStart);
            var titles = Ui.Box().Column().Grow();
            titles.Add(Ui.Text("Resting", 30, T.OnSurface, Ui.Display, TextAnchor.MiddleLeft));
            titles.Add(Ui.Text("Take a little break. Say start, or tap keep playing.", 18, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft));
            head.Add(titles);
            var close = Ui.Tap(StartOrResume, "Close");
            close.Bg(T.SurfaceLow).Radius(12).Ink(T.Ink, 2, false).Column(Justify.Center, Align.Center);
            close.Add(new VectorView((p, r) => Art.Close(p, r, T.OnSurface)).Size(22, 22));
            head.Add(close);
            _sheet.Add(head);
            var readout = Ui.Box().Bg(T.SurfaceLow).Radius(12).Ink(T.LaneLine, 2, false).Pad(12, 10);
            readout.style.marginTop = 16;
            readout.Add(Ui.Text("", 18, T.OnSurface, Ui.Mono, TextAnchor.MiddleLeft));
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
                _overlay.Q<VisualElement>("readout").Q<Label>().text = _p.Total == int.MaxValue ? $"{_g.Caught} eggs so far" : $"{_g.Caught} of {_p.Total} eggs so far";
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
                _cardBody.text = "Come a little closer, or check the light.";
                _cardButton.Hidden(true);
            }
            else
            {
                _cardTitle.text = UsesHand ? (S.trackPoint == TrackPoint.Finger ? "Point your finger" : "Show your hand") : "Ready?";
                _cardBody.text = UsesHand ? "The game starts when I can see you." : Strings.Instructions(S.mode, S.control, S.trackPoint, S.targetColor, S.countingGoal);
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
        void SetLane(int lane, bool fromChild)
        {
            lane = Mathf.Clamp(lane, 0, 2);
            _overrideLane = lane;
            _dragX = null;
            _overrideUntil = Time.unscaledTime + (UsesHand ? 2.5f : 1e9f);
            if (lane != _lane) App.Audio.Play(Sfx.Lane, Tracking.Lanes[lane] * 2 - 1);
            SnapTo(lane);
            if (fromChild && _phase == Phase.Ready && !UsesHand) StartOrResume();
        }

        void SnapTo(int lane)
        {
            if (lane == _lane && _snapT >= 1 && Mathf.Abs(_displayX - Tracking.Lanes[lane]) < 0.001f) return;
            _lane = lane;
            _snapFrom = _displayX;
            _snapTo = Tracking.Lanes[lane];
            _snapT = Motion ? 0 : 1;
            RefreshPills();
        }

        void RefreshPills()
        {
            for (var i = 0; i < 3; i++)
            {
                if (_pills[i] == null) continue;
                var on = i == _lane;
                _pills[i].Bg(on ? T.Primary : T.Surface);
                var l = _pills[i].Q<Label>();
                if (l != null) l.style.color = on ? T.OnPrimary : T.OnSurface;
                _pills[i].tooltip = $"{GameEngine.LaneName(i)} lane{(on ? ", basket here" : "")}";
            }
        }

        public override void OnKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftArrow:
                case KeyCode.A:
                    SetLane(_lane - 1, true); break;
                case KeyCode.RightArrow:
                case KeyCode.D:
                    SetLane(_lane + 1, true); break;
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
                case VoiceCommand.Left: SetLane(0, true); break;
                case VoiceCommand.Middle: SetLane(1, true); break;
                case VoiceCommand.Right: SetLane(2, true); break;
                case VoiceCommand.Start: StartOrResume(); break;
                case VoiceCommand.Pause: Pause(PauseReason.User); break;
                case VoiceCommand.Home: App.Show(new HomeScreen()); break;
                case VoiceCommand.Help:
                    Say(Strings.Instructions(S.mode, S.control, S.trackPoint, S.targetColor, S.countingGoal)); break;
                case VoiceCommand.Repeat: App.Tts.Repeat(); break;
            }
        }

        float RimY()
        {
            var aw = _arena.layout.width;
            var ah = _arena.layout.height;
            var bw = Mathf.Min(_p.BasketW * aw, 220);
            var bh = bw * 52f / 96f;
            return ah - bh - 6 + bh * 8f / 52f;
        }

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
            UpdateBubble(dt);
            UpdateHud();
            _guided.Redraw();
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
                if (s.Time != _lastSampleTime)
                {
                    // Filter each camera sample once, stamped with its capture time (not the render frame).
                    _lastSampleTime = s.Time;
                    var filtered = (float)_filter.Filter(s.X, s.Time * 1000.0);
                    var mapped = Tracking.MapToScreen(filtered, S.calMinX, S.calMaxX);
                    _handHeld = Tracking.DeadZone(mapped, _handHeld, S.trackPoint == TrackPoint.Finger ? 0.008f : 0.005f);
                }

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
            var overriding = now < _overrideUntil;
            if (!overriding) { _overrideLane = null; _dragX = null; }

            if (_p.Lanes)
            {
                int lane;
                if (_overrideLane.HasValue) lane = _overrideLane.Value;
                else if (UsesHand && App.Hand.Status == CameraStatus.On) lane = Tracking.ToLane(_handHeld, _lane);
                else lane = _lane;
                SnapTo(lane);
                if (_snapT < 1)
                {
                    _snapT = Mathf.Min(1, _snapT + dt / 0.08f);
                    var e = 1 - Mathf.Pow(1 - _snapT, 3); // ≈ cubic-bezier(0.2, 0.8, 0.2, 1)
                    _displayX = Mathf.Lerp(_snapFrom, _snapTo, e);
                }
                else _displayX = _snapTo;
            }
            else
            {
                float target;
                if (_dragX.HasValue) target = _dragX.Value;
                else if (_overrideLane.HasValue) target = Tracking.Lanes[_overrideLane.Value];
                else if (UsesHand && App.Hand.Status == CameraStatus.On) target = _handHeld;
                else target = _displayX;
                _displayX = Motion ? Mathf.Lerp(_displayX, target, 1 - Mathf.Exp(-dt * 40)) : target;
                var nearest = Tracking.ToLane(_displayX, _lane);
                if (nearest != _lane) { _lane = nearest; RefreshPills(); }
            }
            _g.BasketX = _displayX;

            var aw = _arena.layout.width;
            var ah = _arena.layout.height;
            if (aw <= 0) return;
            var bw = Mathf.Min(_p.BasketW * aw, 220);
            var bh = bw * 52f / 96f;
            _basket.style.width = bw;
            _basket.style.height = bh;
            _basket.style.left = _displayX * aw - bw / 2;
            _basket.style.top = ah - bh - 6;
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
            App.Audio.SetGuide(true, egg.X * 2 - 1, Mathf.Clamp01(egg.Y / _p.CatchY), align);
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
                    var hen = egg.Lane >= 0 ? egg.Lane : GameEngine.NearestLane(egg.X);
                    LayEgg(hen);
                    if (S.henVoice == HenVoice.Off) App.Audio.Play(Sfx.Spawn, pan);
                    else App.Audio.PlayHen(S.henVoice, pan);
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

        string Where(Egg e) => e.Lane >= 0 ? GameEngine.LaneName(e.Lane) : GameEngine.SideName(e.X);

        void LayEgg(int henIndex)
        {
            var hen = _hens[Mathf.Clamp(henIndex, 0, 2)];
            hen.Lay(_time);
            if (S.henVoice == HenVoice.Off) return;
            _bubble.text = S.henVoice == HenVoice.Funny ? Strings.Pick(Strings.HenQuips) : "bok bok";
            _bubble.style.fontSize = S.henVoice == HenVoice.Funny ? 22 : 18;
            _bubble.Hidden(false);
            _bubbleUntil = _time + 1.1f;
            _bubbleHen = henIndex;
            if (Motion && S.henVoice == HenVoice.Funny) SpawnFeathers(hen);
        }

        void SpawnFeathers(HenActor hen)
        {
            var c = _fx.WorldToLocal(hen.View.worldBound.center);
            float[][] specs = { new[] { -1f, 1.1f, -260f }, new[] { 0.25f, 1.4f, 200f }, new[] { 1f, 0.9f, 320f } };
            foreach (var sp in specs)
            {
                var v = new VectorView((p, r) => Art.Feather(p, r, T.Hens[hen.Index], T.Ink)).Absolute(0, 0).Size(14, 28);
                _fx.Add(v);
                _feathers.Add(new Feather { View = v, Origin = c, Dir = sp[0], Up = sp[1], Spin = sp[2] });
            }
        }

        void UpdateBubble(float dt)
        {
            for (var i = _feathers.Count - 1; i >= 0; i--)
            {
                var f = _feathers[i];
                f.Age += dt;
                if (f.Age > 0.9f) { f.View.RemoveFromHierarchy(); _feathers.RemoveAt(i); continue; }
                var a = f.Age;
                f.View.style.left = f.Origin.x + f.Dir * a * 80 - 7;
                f.View.style.top = f.Origin.y - f.Up * a * 70 + a * a * 90 - 14;
                f.View.style.opacity = 1 - a / 0.9f;
                f.View.style.rotate = new Rotate(Angle.Degrees(f.Spin * a));
            }

            if (_bubbleHen < 0) return;
            if (_time > _bubbleUntil || _phase == Phase.Paused) { _bubble.Hidden(true); _bubbleHen = -1; return; }
            var hen = _hens[_bubbleHen].View;
            var hb = hen.worldBound;
            var fx = _fx.worldBound;
            var bw = _bubble.layout.width > 0 ? _bubble.layout.width : 120;
            var onLeft = _bubbleHen == 2 || (_bubbleHen == 1 && hb.center.x > fx.center.x);
            var left = onLeft ? hb.xMin - fx.xMin - bw - 4 : hb.xMax - fx.xMin + 4;
            left = Mathf.Clamp(left, 8, Mathf.Max(8, fx.width - bw - 8));
            _bubble.style.left = left;
            _bubble.style.top = hb.yMin - fx.yMin + 4;
            var age = _time - (_bubbleUntil - 1.1f);
            var pop = Motion ? (age < 0.15f ? 0.4f + age / 0.15f * 0.75f : 1.15f - Mathf.Min(0.15f, (age - 0.15f) * 1.5f)) : 1;
            _bubble.style.scale = new Scale(new Vector3(pop, pop, 1));
            _bubble.style.opacity = Mathf.Clamp01((_bubbleUntil - _time) / 0.25f);
        }

        // ================================================================== hens, eggs, popups, HUD
        void UpdateHens(float dt)
        {
            var idleAllowed = Motion && T.AllowIdleMotion && S.henIdleMotion;
            for (var i = 0; i < 3; i++)
            {
                var busyLane = false;
                foreach (var e in _g.Eggs)
                    if ((e.Lane >= 0 ? e.Lane : GameEngine.NearestLane(e.X)) == i && e.Y < _p.CatchY) busyLane = true;
                _hens[i].Update(_time, Motion, idleAllowed && !busyLane);
            }
        }

        void UpdateEggs()
        {
            var aw = _arena.layout.width;
            if (aw <= 0) return;
            var rimY = RimY();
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
                        tag = Ui.Text("Dodge", 16, T.OnErrorContainer, Ui.BodyBold).NoPick();
                        tag.Bg(T.ErrorContainer);
                    }
                    else if (S.showScoreDetails && S.mode == GameMode.Classic)
                    {
                        var golden = egg.Kind == EggKind.Golden;
                        tag = Ui.Text(golden ? $"+{GameEngine.GoldenPoints}" : $"+{GameEngine.NormalPoints}", 16, golden ? T.OnAccent : T.OnSurface, Ui.Mono).NoPick();
                        tag.Bg(golden ? T.Accent : T.Surface);
                    }
                    if (tag != null)
                    {
                        tag.Radius(999).Ink(T.Ink, 2, false).Pad(8, 0);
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
                var y = egg.Y / _p.CatchY * rimY;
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
            var l = Ui.Text(text, 26, T.OnPrimary, Ui.BodyBold).NoPick();
            l.Bg(T.Primary).Radius(999).Ink(T.Ink, 2).Pad(12, 4);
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

        public void Update(float time, bool motion, bool idle)
        {
            float[] pose = null;
            var layAge = time - _layAt;
            if (layAge >= 0 && layAge < LaySec && motion)
            {
                pose = Sample(LayKeys, layAge / LaySec);
            }
            else if (idle)
            {
                var k = Mathf.Repeat(time - _delay, _period) / _period;
                pose = Sample(Hop, k);
            }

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
