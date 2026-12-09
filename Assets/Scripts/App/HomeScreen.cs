using System;
using EggBasket.Core;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    /// <summary>Press-and-hold button so a child can't open the grown-ups' settings by accident.</summary>
    public sealed class HoldButton : VisualElement
    {
        readonly float _holdSec;
        readonly Action _done;
        readonly VisualElement _fill;
        float _heldSince = -1;

        public HoldButton(string title, string hint, float holdSec, Action done, Theme t)
        {
            _holdSec = holdSec;
            _done = done;
            this.Bg(t.Surface).Radius(24).Ink(t.Ink).Pad(16, 10).Column(Justify.Center, Align.Center);
            style.minHeight = 72;
            Add(Ui.Text(title, 22, t.OnSurface, Ui.Display).NoPick());
            Add(Ui.Text(hint, 16, t.OnSurfaceVariant).NoPick());
            var track = Ui.Box().Size(null, 8).Radius(4).Ink(t.Ink, 1, false).NoPick();
            track.style.alignSelf = Align.Stretch;
            track.style.marginTop = 6;
            _fill = Ui.Box().Size(0, null).Bg(t.Primary).NoPick();
            _fill.style.height = Length.Percent(100);
            track.Add(_fill);
            Add(track);
            RegisterCallback<PointerDownEvent>(_ => _heldSince = Time.unscaledTime);
            RegisterCallback<PointerUpEvent>(_ => Cancel());
            RegisterCallback<PointerLeaveEvent>(_ => Cancel());
            focusable = true;
            tooltip = title + ". " + hint;
        }

        void Cancel()
        {
            _heldSince = -1;
            _fill.style.width = Length.Percent(0);
        }

        public void Tick()
        {
            if (_heldSince < 0) return;
            var k = Mathf.Clamp01((Time.unscaledTime - _heldSince) / _holdSec);
            _fill.style.width = Length.Percent(k * 100);
            if (k >= 1)
            {
                Cancel();
                _done();
            }
        }
    }

    public sealed class HomeScreen : AppScreen
    {
        HoldButton _grownUps;
        readonly Button[] _modeCards = new Button[6];
        static readonly GameMode[] Modes = { GameMode.Classic, GameMode.Calm, GameMode.Guided, GameMode.Colour, GameMode.Counting, GameMode.Free };

        protected override void Build()
        {
            Host.Add(new GradientView(T.SkyTop, T.SkyBottom).Fill());
            var scroll = new ScrollView(ScrollViewMode.Vertical).Grow();
            scroll.contentContainer.Column(Justify.Center, Align.Center).Pad(20, 24);
            scroll.contentContainer.style.minHeight = Length.Percent(100);
            Host.Add(scroll);
            var c = scroll.contentContainer;

            var kicker = Ui.Text("A GENTLE CATCHING GAME", 18, T.Accent == Color.white ? T.Primary : Theme.Hex("#C85A00"), Ui.BodyBold);
            if (S.theme != ThemeName.Storybook) kicker.style.color = T.Primary;
            kicker.style.letterSpacing = 2;
            c.Add(kicker);
            var title = Ui.Text("Egg Basket", 56, T.OnSurface, Ui.Display);
            c.Add(title);
            c.Add(new VectorView((p, r) =>
            {
                var size = Mathf.Min(r.width / 3.6f, r.height);
                Art.Hen(p, new Rect(r.center.x - size * 1.6f, r.y, size * 1.12f, size), T, T.Hens[0], 0);
                Art.Egg(p, new Rect(r.center.x - size * 0.25f, r.y + size * 0.25f, size * 0.55f, size * 0.7f), T, EggKind.Golden, EggColor.Blue, false, false);
                Art.Basket(p, new Rect(r.center.x + size * 0.45f, r.y + size * 0.3f, size * 1.25f, size * 0.68f), T);
            }).Size(260, 72));
            c.Add(Ui.Text($"{App.Data.totalStars} stars collected", 24, T.OnSurface, Ui.BodyBold));
            c.Add(Ui.Text("Choose a game", 26, T.OnSurface, Ui.DisplayBold));

            var grid = Ui.Box().Row(Justify.Center).NoPick();
            grid.pickingMode = PickingMode.Position;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.maxWidth = 520;
            for (var i = 0; i < Modes.Length; i++)
            {
                var mode = Modes[i];
                var card = Ui.Tap(() => PickMode(mode), Strings.ModeLabel(mode));
                card.Radius(20).Ink(T.Ink).Column(Justify.Center, Align.Center).Pad(8, 8);
                card.style.width = 150;
                card.style.height = 116;
                card.style.marginLeft = card.style.marginRight = 6;
                card.style.marginTop = card.style.marginBottom = 6;
                card.Add(ModeIcon(mode).Size(48, 44));
                card.Add(Ui.Text(Strings.ModeLabel(mode), 20, T.OnSurface, Ui.BodyBold).NoPick());
                _modeCards[i] = card;
                grid.Add(card);
            }
            c.Add(grid);
            RefreshModes();

            var play = Ui.BigButton("Play", Play, T.Primary, T.OnPrimary, T.Ink);
            play.style.alignSelf = Align.Stretch;
            play.style.maxWidth = 520;
            c.Add(play);

            _grownUps = new HoldButton(Strings.GrownUps, Strings.HoldToOpen, 1.2f, () => App.Show(new SettingsScreen()), T);
            _grownUps.style.alignSelf = Align.Stretch;
            _grownUps.style.maxWidth = 520;
            c.Add(_grownUps);
            c.Gap(14);

            var name = S.childName.Trim();
            Say(name.Length > 0 ? $"Hello {name}! Welcome to Egg Basket. Press play to start." : Strings.Welcome);
        }

        VectorView ModeIcon(GameMode mode)
        {
            return new VectorView((p, r) =>
            {
                var cx = r.center.x;
                var cy = r.center.y;
                var m = Mathf.Min(r.width, r.height);
                switch (mode)
                {
                    case GameMode.Classic:
                        Art.Egg(p, new Rect(cx - m * 0.33f, r.y, m * 0.66f, m * 0.8f), T, EggKind.Normal, EggColor.Blue, false, false);
                        break;
                    case GameMode.Calm:
                        p.fillColor = T.Accent;
                        p.BeginPath(); p.Arc(new Vector2(cx, cy), m * 0.38f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                        p.fillColor = S.mode == GameMode.Calm ? T.Primary : T.Surface;
                        p.BeginPath(); p.Arc(new Vector2(cx + m * 0.17f, cy - m * 0.12f), m * 0.32f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                        break;
                    case GameMode.Guided:
                        p.lineWidth = m * 0.08f;
                        foreach (var (rad, col) in new[] { (0.42f, T.Error), (0.27f, T.Surface), (0.12f, T.Error) })
                        {
                            p.fillColor = col;
                            p.BeginPath(); p.Arc(new Vector2(cx, cy), m * rad, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                        }
                        break;
                    case GameMode.Colour:
                        var cols = new[] { EggColor.Blue, EggColor.Red, EggColor.Yellow, EggColor.Green };
                        for (var i = 0; i < 4; i++)
                        {
                            p.fillColor = Theme.EggColorOf(cols[i]);
                            var dx = (i % 2 == 0 ? -1 : 1) * m * 0.2f;
                            var dy = (i < 2 ? -1 : 1) * m * 0.2f;
                            p.BeginPath(); p.Arc(new Vector2(cx + dx, cy + dy), m * 0.17f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                        }
                        break;
                    case GameMode.Counting:
                        for (var i = 0; i < 3; i++)
                            Art.Egg(p, new Rect(cx - m * 0.55f + i * m * 0.37f, cy - m * 0.25f, m * 0.34f, m * 0.42f), T, EggKind.Normal, EggColor.Blue, false, false);
                        break;
                    default:
                        Art.StarIcon(p, new Rect(cx - m * 0.4f, cy - m * 0.4f, m * 0.8f, m * 0.8f), T.Accent, T.Ink);
                        break;
                }
            });
        }

        void PickMode(GameMode mode)
        {
            S.mode = mode;
            App.Save();
            App.Audio.Play(Platform.Sfx.Tap);
            RefreshModes();
            Say(Strings.ModeLabel(mode));
        }

        void RefreshModes()
        {
            for (var i = 0; i < Modes.Length; i++)
            {
                var selected = Modes[i] == S.mode;
                var card = _modeCards[i];
                card.Bg(selected ? T.Primary : T.Surface);
                foreach (var child in card.Children())
                {
                    if (child is Label l) l.style.color = selected ? T.OnPrimary : T.OnSurface;
                    if (child is VectorView v) v.Redraw();
                }
                card.tooltip = Strings.ModeLabel(Modes[i]) + (selected ? ", selected" : "");
            }
        }

        void Play()
        {
            App.Audio.Play(Platform.Sfx.Tap);
            if (S.control == ControlMode.Hand && !S.hasCalibration) App.Show(new CalibrateScreen(thenPlay: true));
            else App.Show(new GameScreen());
        }

        public override void Tick(float dt) => _grownUps?.Tick();

        public override void OnVoice(VoiceCommand c)
        {
            if (c == VoiceCommand.Start) Play();
            else if (c == VoiceCommand.Help || c == VoiceCommand.Repeat) Say(Strings.Welcome);
        }

        public override void OnKey(KeyCode key)
        {
            if (key == KeyCode.Space || key == KeyCode.Return) Play();
        }
    }
}
