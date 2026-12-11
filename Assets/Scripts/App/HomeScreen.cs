using System;
using EggBasket.Core;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    public sealed class HomeScreen : AppScreen
    {
        readonly Button[] _controlCards = new Button[3];
        static readonly (ControlMode mode, string label, string hint)[] Controls =
        {
            (ControlMode.Hand, "Camera", "Point your finger"),
            (ControlMode.Fingers, "Fingers", "Show 1 to 6"),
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

            var kicker = Ui.Text("CATCH THE EGGS!", 12, Theme.Hex("#C85A00"), Ui.BodyBold);
            if (S.theme != ThemeName.Storybook) kicker.style.color = T.Primary;
            kicker.style.letterSpacing = 2;
            c.Add(kicker);
            c.Add(Ui.Text("Egg Basket", 40, T.OnSurface, Ui.Display));
            c.Add(new VectorView((p, r) =>
            {
                var size = Mathf.Min(r.width / 3.6f, r.height);
                Art.Hen(p, new Rect(r.center.x - size * 1.6f, r.y, size * 1.12f, size), T, T.Hens[0], 0);
                Art.Egg(p, new Rect(r.center.x - size * 0.25f, r.y + size * 0.25f, size * 0.55f, size * 0.7f), T, EggKind.Golden, EggColor.Blue, false, false);
                Art.Basket(p, new Rect(r.center.x + size * 0.45f, r.y + size * 0.3f, size * 1.25f, size * 0.68f), T);
            }).Size(260, 72));
            c.Add(Ui.Text($"Best {S.bestScore:N0}", 14, T.OnSurfaceVariant, Ui.Mono));
            c.Add(Ui.Text("How do you want to play?", 20, T.OnSurface, Ui.DisplayBold));

            var grid = Ui.Box().Row(Justify.Center);
            grid.style.maxWidth = 360;
            for (var i = 0; i < Controls.Length; i++)
            {
                var (mode, label, hint) = Controls[i];
                var card = Ui.Tap(() => PickControl(mode), label);
                card.Radius(12).Ink(T.Ink).Column(Justify.Center, Align.Center).Pad(8, 10);
                card.style.width = 104;
                card.style.height = 118;
                card.style.marginLeft = card.style.marginRight = 6;
                card.Add(ControlIcon(mode).Size(44, 38).NoPick());
                card.Add(Ui.Text(label, 16, T.OnSurface, Ui.BodyBold).NoPick());
                card.Add(Ui.Text(hint, 12, T.OnSurfaceVariant, Ui.Body).NoPick());
                _controlCards[i] = card;
                grid.Add(card);
            }
            c.Add(grid);
            RefreshControls();

            var play = Ui.BigButton("Play", Play, T.Primary, T.OnPrimary, T.Ink);
            play.style.alignSelf = Align.Stretch;
            play.style.maxWidth = 320;
            c.Add(play);

            // Camera only: re-run the reach set-up (there is no settings screen).
            if (S.control == ControlMode.Hand && S.hasCalibration)
            {
                var reach = Ui.Tap(() => App.Show(new CalibrateScreen(thenPlay: false)), "Set up camera reach");
                reach.Add(Ui.Text("Set up camera reach", 14, T.Primary, Ui.BodyBold).NoPick());
                c.Add(reach);
            }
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
                else if (mode == ControlMode.Fingers)
                {
                    // Fingers: a hand holding up three fingers
                    p.fillColor = T.Surface;
                    p.lineWidth = 2.5f;
                    void Finger(float x, float top, float w)
                    {
                        p.BeginPath();
                        p.MoveTo(new Vector2(x - w, cy + m * 0.1f));
                        p.LineTo(new Vector2(x - w, top + w));
                        p.Arc(new Vector2(x, top + w), w, Angle.Degrees(180), Angle.Degrees(360));
                        p.LineTo(new Vector2(x + w, cy + m * 0.1f));
                        p.ClosePath();
                        p.Fill(); p.Stroke();
                    }
                    var fw = m * 0.09f;
                    Finger(cx - m * 0.22f, cy - m * 0.42f, fw);
                    Finger(cx, cy - m * 0.5f, fw);
                    Finger(cx + m * 0.22f, cy - m * 0.42f, fw);
                    // palm with folded fingers
                    p.fillColor = T.Accent;
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - m * 0.36f, cy));
                    p.LineTo(new Vector2(cx + m * 0.4f, cy));
                    p.LineTo(new Vector2(cx + m * 0.34f, cy + m * 0.46f));
                    p.LineTo(new Vector2(cx - m * 0.3f, cy + m * 0.46f));
                    p.ClosePath();
                    p.Fill(); p.Stroke();
                    p.fillColor = T.Primary;
                    p.BeginPath(); p.Arc(new Vector2(cx, cy + m * 0.23f), m * 0.11f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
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
            Say(mode == ControlMode.Hand ? "Camera. Point your finger to move the basket."
                : mode == ControlMode.Fingers ? "Fingers. Show me a number! One to four fingers, an open hand for five, thumbs up for six."
                : "Touch. Tap or drag to move the basket.");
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
