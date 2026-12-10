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
        readonly Button[] _controlCards = new Button[2];
        static readonly (ControlMode mode, string label, string hint)[] Controls =
        {
            (ControlMode.Hand, "Camera", "Point your finger"),
            (ControlMode.Touch, "Touch", "Tap or drag"),
        };

        protected override void Build()
        {
            Host.Add(new GradientView(T.SkyTop, T.SkyBottom).Fill());
            var scroll = new ScrollView(ScrollViewMode.Vertical).Grow();
            scroll.contentContainer.Column(Justify.Center, Align.Center).Pad(20, 24);
            scroll.contentContainer.style.minHeight = Length.Percent(100);
            Host.Add(scroll);
            var c = scroll.contentContainer;

            var kicker = Ui.Text("CATCH THE EGGS!", 18, Theme.Hex("#C85A00"), Ui.BodyBold);
            if (S.theme != ThemeName.Storybook) kicker.style.color = T.Primary;
            kicker.style.letterSpacing = 2;
            c.Add(kicker);
            c.Add(Ui.Text("Egg Basket", 56, T.OnSurface, Ui.Display));
            c.Add(new VectorView((p, r) =>
            {
                var size = Mathf.Min(r.width / 3.6f, r.height);
                Art.Hen(p, new Rect(r.center.x - size * 1.6f, r.y, size * 1.12f, size), T, T.Hens[0], 0);
                Art.Egg(p, new Rect(r.center.x - size * 0.25f, r.y + size * 0.25f, size * 0.55f, size * 0.7f), T, EggKind.Golden, EggColor.Blue, false, false);
                Art.Basket(p, new Rect(r.center.x + size * 0.45f, r.y + size * 0.3f, size * 1.25f, size * 0.68f), T);
            }).Size(260, 72));
            c.Add(Ui.Text($"Best score {S.bestScore:N0}", 24, T.OnSurface, Ui.BodyBold));
            c.Add(Ui.Text("How do you want to play?", 26, T.OnSurface, Ui.DisplayBold));

            var grid = Ui.Box().Row(Justify.Center);
            grid.style.maxWidth = 520;
            for (var i = 0; i < Controls.Length; i++)
            {
                var (mode, label, hint) = Controls[i];
                var card = Ui.Tap(() => PickControl(mode), label);
                card.Radius(20).Ink(T.Ink).Column(Justify.Center, Align.Center).Pad(8, 10);
                card.style.width = 170;
                card.style.height = 140;
                card.style.marginLeft = card.style.marginRight = 8;
                card.Add(ControlIcon(mode).Size(56, 48).NoPick());
                card.Add(Ui.Text(label, 22, T.OnSurface, Ui.BodyBold).NoPick());
                card.Add(Ui.Text(hint, 16, T.OnSurfaceVariant, Ui.Body).NoPick());
                _controlCards[i] = card;
                grid.Add(card);
            }
            c.Add(grid);
            RefreshControls();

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

        VectorView ControlIcon(ControlMode mode)
        {
            return new VectorView((p, r) =>
            {
                var cx = r.center.x;
                var cy = r.center.y;
                var m = Mathf.Min(r.width, r.height);
                p.lineWidth = 3;
                p.strokeColor = T.Ink;
                if (mode == ControlMode.Hand)
                {
                    // Camera: body + lens
                    p.fillColor = T.Surface;
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - m * 0.55f, cy - m * 0.3f));
                    p.LineTo(new Vector2(cx + m * 0.55f, cy - m * 0.3f));
                    p.LineTo(new Vector2(cx + m * 0.55f, cy + m * 0.4f));
                    p.LineTo(new Vector2(cx - m * 0.55f, cy + m * 0.4f));
                    p.ClosePath();
                    p.Fill(); p.Stroke();
                    p.fillColor = T.Primary;
                    p.BeginPath(); p.Arc(new Vector2(cx, cy + m * 0.05f), m * 0.22f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill(); p.Stroke();
                    p.fillColor = T.Accent;
                    p.BeginPath(); p.Arc(new Vector2(cx + m * 0.38f, cy - m * 0.16f), m * 0.06f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                }
                else
                {
                    // Touch: fingertip with tap ripples
                    p.strokeColor = T.Primary;
                    p.BeginPath(); p.Arc(new Vector2(cx, cy), m * 0.42f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
                    p.BeginPath(); p.Arc(new Vector2(cx, cy), m * 0.28f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
                    p.fillColor = T.Accent;
                    p.strokeColor = T.Ink;
                    p.BeginPath(); p.Arc(new Vector2(cx, cy), m * 0.14f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill(); p.Stroke();
                }
            });
        }

        void PickControl(ControlMode mode)
        {
            S.control = mode;
            App.Save();
            App.Audio.Play(Platform.Sfx.Tap);
            RefreshControls();
            Say(mode == ControlMode.Hand ? "Camera. Point your finger to move the basket." : "Touch. Tap or drag to move the basket.");
        }

        void RefreshControls()
        {
            for (var i = 0; i < Controls.Length; i++)
            {
                var selected = Controls[i].mode == S.control;
                var card = _controlCards[i];
                card.Bg(selected ? T.Primary : T.Surface);
                foreach (var child in card.Children())
                {
                    if (child is Label l) l.style.color = selected ? T.OnPrimary : T.OnSurface;
                    if (child is VectorView v) v.Redraw();
                }
                card.tooltip = Controls[i].label + (selected ? ", selected" : "");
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
