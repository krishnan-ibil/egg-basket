using EggBasket.Core;
using EggBasket.Platform;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    /// <summary>Celebration: stars (calm mode always 3), eggs caught, spoken summary. Positive-only.</summary>
    public sealed class ResultsScreen : AppScreen
    {
        readonly int _caught, _total, _stars, _points;
        string _summary;

        public ResultsScreen(int caught, int total, int stars, int points)
        {
            _caught = caught;
            _total = total;
            _stars = Mathf.Clamp(stars, 1, 3);
            _points = points;
        }

        protected override void Build()
        {
            Host.Add(new GradientView(T.SkyTop, T.SkyBottom).Fill());
            var c = Ui.Box().Grow().Column(Justify.Center, Align.Center).Pad(24, 24);
            Host.Add(c);
            var name = S.childName.Trim();
            var voiceOn = S.voiceCommands || S.control == ControlMode.Voice;
            _summary = (name.Length > 0 ? $"Well done {name}! " : "Well done! ") +
                       $"You caught {_caught} {(_caught == 1 ? "egg" : "eggs")}. You earned {_stars} {(_stars == 1 ? "star" : "stars")}!" +
                       (voiceOn ? " Say start to play again, or home to finish." : "");

            c.Add(new VectorView((p, r) =>
            {
                var size = Mathf.Min(r.height, r.width / 3.4f);
                Art.Hen(p, new Rect(r.center.x - size * 0.56f, r.y, size * 1.12f, size), T, T.Hens[0], -20);
            }).Size(260, 90));
            c.Add(Ui.Text(name.Length > 0 ? $"Well done, {name}!" : "Well done!", 32, T.OnSurface, Ui.Display));

            var stars = Ui.Box().Row(Justify.Center);
            for (var i = 0; i < _stars; i++)
            {
                var star = new VectorView((p, r) => Art.StarIcon(p, r, T.Accent, T.Ink)).Size(72, 72);
                star.style.marginLeft = star.style.marginRight = 6;
                stars.Add(star);
            }
            stars.tooltip = $"{_stars} stars";
            c.Add(stars);

            var card = Ui.Box().Bg(T.Surface).Radius(24).Ink(T.Ink, 3).Pad(32, 16).Column(Justify.Center, Align.Center);
            card.Add(Ui.Text($"{_caught} {(_caught == 1 ? "egg" : "eggs")}", 32, T.OnSurface, Ui.Display));
            if (_total > 0) card.Add(Ui.Text($"out of {_total}", 14, T.OnSurfaceVariant));
            if (S.showScoreDetails) card.Add(Ui.Text($"Score {_points:N0}", 16, T.Primary, Ui.Mono));
            c.Add(card);

            var buttons = Ui.Box().Column();
            buttons.style.width = Length.Percent(100);
            buttons.style.maxWidth = 480;
            buttons.Add(Ui.BigButton("Play again", () => App.Show(new GameScreen()), T.Primary, T.OnPrimary, T.Ink));
            buttons.Add(Ui.BigButton("Home", () => App.Show(new HomeScreen()), T.Accent, T.OnAccent, T.Ink, small: true));
            buttons.Add(Ui.BigButton("Say again", () => Say(_summary), T.Surface, T.OnSurface, T.Ink, small: true));
            buttons.Gap(12);
            c.Add(buttons);
            c.Gap(16);
            Say(_summary);
        }

        public override void OnVoice(VoiceCommand c)
        {
            if (c == VoiceCommand.Start) App.Show(new GameScreen());
            else if (c == VoiceCommand.Home) App.Show(new HomeScreen());
            else if (c == VoiceCommand.Repeat || c == VoiceCommand.Help) Say(_summary);
        }

        public override void OnKey(KeyCode key)
        {
            if (key == KeyCode.Space || key == KeyCode.Return) App.Show(new GameScreen());
            else if (key == KeyCode.Escape) App.Show(new HomeScreen());
        }
    }
}
