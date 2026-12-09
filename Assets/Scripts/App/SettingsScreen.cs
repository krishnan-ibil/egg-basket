using System;
using System.Collections.Generic;
using EggBasket.Core;
using EggBasket.Platform;
using EggBasket.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.Main
{
    /// <summary>Grown-ups' settings (opened by press-and-hold on Home). Every change saves immediately.</summary>
    public sealed class SettingsScreen : AppScreen
    {
        VisualElement _content;
        ScrollView _scroll;
        Label _voiceHeard;

        public override bool WantsVoice => true;

        protected override void Build() => Rebuild();

        void Rebuild()
        {
            var offset = _scroll?.scrollOffset ?? Vector2.zero;
            Host.Clear();
            App.ApplySettings();
            Host.Bg(T.SkyBottom);
            _scroll = new ScrollView(ScrollViewMode.Vertical).Grow();
            Host.Add(_scroll);
            // Keep the grown-up's place in the list after each change rebuilds the page.
            var scroll = _scroll;
            EventCallback<GeometryChangedEvent> restore = null;
            restore = _ =>
            {
                scroll.scrollOffset = offset;
                scroll.UnregisterCallback(restore);
            };
            scroll.RegisterCallback(restore);
            _content = _scroll.contentContainer;
            _content.Column().Pad(16, 16);
            _content.style.maxWidth = 760;
            _content.style.alignSelf = Align.Center;
            _content.style.width = Length.Percent(100);

            var top = Ui.Box().Row(Justify.SpaceBetween);
            top.Add(Ui.Text("Grown-ups", 34, T.OnSurface, Ui.Display, TextAnchor.MiddleLeft));
            var done = Ui.BigButton("Done", () => App.Show(new HomeScreen()), T.Primary, T.OnPrimary, T.Ink, small: true);
            done.style.minWidth = 120;
            top.Add(done);
            _content.Add(top);

            Section("Quick setups");
            var presets = Ui.Box().Row();
            presets.style.flexWrap = Wrap.Wrap;
            foreach (var preset in Presets.All)
            {
                var pr = preset;
                var b = Ui.Tap(() => { pr.Apply(S); Changed($"{pr.Label} setup on."); }, pr.Label);
                b.Bg(T.Surface).Radius(16).Ink(T.Ink).Pad(12, 8).Column(Justify.Center, Align.FlexStart);
                b.style.width = 220;
                b.style.marginRight = 8;
                b.style.marginBottom = 8;
                b.Add(Ui.Text(pr.Label, 20, T.OnSurface, Ui.BodyBold, TextAnchor.MiddleLeft).NoPick());
                b.Add(Ui.Text(pr.Description, 16, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft).NoPick());
                presets.Add(b);
            }
            _content.Add(presets);

            Section("Child");
            var nameField = new TextField("Child's name (used in praise)") { value = S.childName, maxLength = 30 };
            nameField.Font(Ui.Body);
            nameField.style.fontSize = 18;
            nameField.labelElement.style.color = T.OnSurface;
            nameField.RegisterValueChangedCallback(e => { S.childName = e.newValue; App.Save(); });
            _content.Add(nameField);

            Section("Control");
            Choice("How the basket moves", S.control, new[] { (ControlMode.Hand, "Hand / finger"), (ControlMode.Touch, "Touch"), (ControlMode.Voice, "Voice") },
                v => S.control = v, "Touch always works as a backup.");
            Choice("Follow", S.trackPoint, new[] { (TrackPoint.Finger, "Index fingertip"), (TrackPoint.Palm, "Whole hand (palm)") },
                v => S.trackPoint = v, "Palm is easier for children who can't point a finger.");
            Choice("Which hand", S.hand, new[] { (HandSide.Either, "Either"), (HandSide.Left, "Left"), (HandSide.Right, "Right") }, v => S.hand = v);
            Choice("Tremor smoothing", S.smoothing, new[] { (0, "Off"), (1, "Light"), (2, "Medium"), (3, "Strong") }, v => S.smoothing = v);
            var recal = Ui.BigButton("Set up my reach again", () => App.Show(new CalibrateScreen(thenPlay: false)), T.Accent, T.OnAccent, T.Ink, small: true);
            _content.Add(recal);
            Toggle("Voice commands", S.voiceCommands, v => S.voiceCommands = v, "Say start, pause, help, repeat, left, middle, right, home.");
            _voiceHeard = Ui.Text("", 16, T.OnSurfaceVariant, Ui.Mono, TextAnchor.MiddleLeft);
            _content.Add(_voiceHeard);

            Section("Game");
            Choice("Default game", S.mode, new[] { (GameMode.Calm, "Calm"), (GameMode.Classic, "Classic"), (GameMode.Guided, "Guided"), (GameMode.Colour, "Colour"), (GameMode.Counting, "Counting"), (GameMode.Free, "Free play") },
                v => S.mode = v, "Calm: eggs wait for the basket. Classic: eggs keep falling.");
            if (S.mode == GameMode.Colour)
                Choice("Colour to catch", S.targetColor, new[] { (EggColor.Blue, "Blue (circle)"), (EggColor.Red, "Red (star)"), (EggColor.Yellow, "Yellow (triangle)"), (EggColor.Green, "Green (square)") }, v => S.targetColor = v);
            if (S.mode == GameMode.Counting)
                Choice("Eggs to count", S.countingGoal, new[] { (3, "3"), (5, "5"), (10, "10") }, v => S.countingGoal = v);
            Choice("Speed", S.speed, new[] { (Speed.Slow, "Slow"), (Speed.Medium, "Medium"), (Speed.Fast, "Fast") }, v => S.speed = v);
            Choice("Egg size", S.eggSize, new[] { (EggSize.Normal, "Normal"), (EggSize.Big, "Big"), (EggSize.Giant, "Giant") }, v => S.eggSize = v);
            Choice("Basket size", S.basketSize, new[] { (BasketSize.Normal, "Normal"), (BasketSize.Wide, "Wide"), (BasketSize.ExtraWide, "Extra wide") }, v => S.basketSize = v);
            Choice("Lanes", S.lanes, new[] { (LaneMode.Three, "3 lanes"), (LaneMode.Free, "Anywhere") }, v => S.lanes = v);
            Choice("Eggs at once", S.eggsAtOnce, new[] { (1, "1"), (2, "2"), (3, "3") }, v => S.eggsAtOnce = v, "Only used with 'Anywhere'.");
            Choice("Eggs per game", S.sessionLength, new[] { (10, "10"), (15, "15"), (20, "20") }, v => S.sessionLength = v);
            Choice("Magnet helper", S.assist, new[] { (0, "Off"), (1, "Light"), (2, "Medium"), (3, "Strong") }, v => S.assist = v, "Eggs drift towards the basket when it's close.");
            Toggle("Show magnet button", S.magnetButton, v => S.magnetButton = v, "Lets the child switch the magnet on and off in the game.");
            Toggle("Adaptive difficulty", S.adaptiveDifficulty, v => S.adaptiveDifficulty = v, "Speeds up after catches, slows down after misses (not in calm).");
            Toggle("Golden and spotty eggs", S.bonusEggs, v => S.bonusEggs = v, "Classic only. Spotty eggs say \"Let it fall\".");
            Toggle("Score details (score, streak, best)", S.showScoreDetails, v => S.showScoreDetails = v, "Off: the child just sees how many eggs they caught.");
            Toggle("Hearts (3 lives)", S.lives, v => S.lives = v, "Classic only. The round ends quietly with praise when hearts run out.");

            Section("Seeing");
            Choice("Theme", S.theme, new[] { (ThemeName.Storybook, "Storybook"), (ThemeName.HighContrast, "High contrast"), (ThemeName.Calm, "Soft"), (ThemeName.Dark, "Dark") }, v => S.theme = v);
            Toggle("Shapes on eggs", S.shapeMarkers, v => S.shapeMarkers = v, "So colour is never the only clue.");
            Toggle("Reduced motion", S.reducedMotion, v => S.reducedMotion = v, "No bouncing, wobbling or flying feathers.");
            Toggle("Hens hop when idle", S.henIdleMotion, v => S.henIdleMotion = v, "Storybook theme only.");
            Toggle("Captions", S.captions, v => S.captions = v, "Shows every spoken sentence as text.");

            Section("Hearing and touch");
            Toggle("Sound effects", S.sound, v => S.sound = v);
            Choice("Hen voice", S.henVoice, new[] { (HenVoice.Funny, "Funny"), (HenVoice.Soft, "Soft clucks"), (HenVoice.Off, "Off") },
                v => { S.henVoice = v; App.Audio.Enabled = S.sound; App.Audio.PlayHen(v, 0); },
                "The hen squawks from her side of the screen, so it also tells the child where the egg is.");
            Toggle("Talking guide", S.voice, v => S.voice = v, "Spoken instructions, praise and hints.");
            Choice("Talking speed", S.voiceRate, new[] { (0.7f, "Slow"), (0.9f, "Normal"), (1.1f, "Quick") }, v => S.voiceRate = v);
            Toggle("Sound guide beeps", S.audioGuide, v => S.audioGuide = v, "Beeps from the egg's side, faster as the basket lines up.");
            Toggle("Say where each egg is", S.announceEggs, v => S.announceEggs = v);
            Toggle("Vibration", S.vibration, v => S.vibration = v);

            Section("Recent games");
            if (App.Data.sessions.Count == 0) _content.Add(Ui.Text("No games yet.", 18, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft));
            for (var i = 0; i < Math.Min(10, App.Data.sessions.Count); i++)
            {
                var g = App.Data.sessions[i];
                var reach = g.reachMin >= 0 ? $" · reach {Mathf.RoundToInt((g.reachMax - g.reachMin) * 100)}%" : "";
                _content.Add(Ui.Text($"{g.date} · {Strings.ModeLabel(g.mode)} · {g.caught}/{g.eggs} eggs · {g.stars} stars{reach}", 16, T.OnSurface, Ui.Body, TextAnchor.MiddleLeft));
            }

            Section("Privacy");
            _content.Add(Ui.Text("The camera and microphone are only used on this device. Nothing is recorded or uploaded.", 16, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft));
            _content.Gap(10);
        }

        void Section(string title)
        {
            var l = Ui.Text(title, 24, T.Primary, Ui.Display, TextAnchor.MiddleLeft);
            l.style.marginTop = 18;
            _content.Add(l);
        }

        void Changed(string say = null)
        {
            S.Normalize();
            App.Save();
            if (say != null) Say(say);
            Rebuild();
        }

        void Toggle(string title, bool value, Action<bool> set, string help = null)
        {
            var row = Ui.Tap(() => { set(!value); Changed(); }, title);
            row.Row(Justify.SpaceBetween).Bg(T.Surface).Radius(16).Ink(T.Ink, 2, false).Pad(14, 10);
            var texts = Ui.Box().Column().Grow().NoPick();
            texts.Add(Ui.Text(title, 18, T.OnSurface, Ui.BodyBold, TextAnchor.MiddleLeft).NoPick());
            if (help != null) texts.Add(Ui.Text(help, 16, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft).NoPick());
            row.Add(texts);
            var pill = Ui.Text(value ? "On" : "Off", 18, value ? T.OnPrimary : T.OnSurface, Ui.BodyBold).NoPick();
            pill.Bg(value ? T.Primary : T.SurfaceLow).Radius(999).Ink(T.Ink, 2, false).Pad(16, 4);
            pill.style.marginLeft = 12;
            row.Add(pill);
            row.tooltip = $"{title}: {(value ? "on" : "off")}";
            _content.Add(row);
        }

        void Choice<TV>(string title, TV current, (TV value, string label)[] options, Action<TV> set, string help = null)
        {
            var box = Ui.Box().Bg(T.Surface).Radius(16).Ink(T.Ink, 2, false).Pad(14, 10).Column();
            box.Add(Ui.Text(title, 18, T.OnSurface, Ui.BodyBold, TextAnchor.MiddleLeft));
            if (help != null) box.Add(Ui.Text(help, 16, T.OnSurfaceVariant, Ui.Body, TextAnchor.MiddleLeft));
            var row = Ui.Box().Row();
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginTop = 6;
            foreach (var (value, label) in options)
            {
                var selected = EqualityComparer<TV>.Default.Equals(value, current);
                var v = value;
                var b = Ui.Tap(() => { set(v); Changed(); }, $"{title}: {label}");
                b.Bg(selected ? T.Primary : T.SurfaceLow).Radius(12).Ink(T.Ink, 2, false).Pad(14, 6).Column(Justify.Center, Align.Center);
                b.style.marginRight = 8;
                b.style.marginBottom = 6;
                b.Add(Ui.Text(label, 18, selected ? T.OnPrimary : T.OnSurface, Ui.BodyBold).NoPick());
                b.tooltip = $"{title}: {label}{(selected ? ", selected" : "")}";
                row.Add(b);
            }
            box.Add(row);
            _content.Add(box);
        }

        public override void Tick(float dt)
        {
            if (_voiceHeard != null)
                _voiceHeard.text = S.voiceCommands ? (App.Voice.Listening ? $"Listening… heard: {App.Voice.Heard}" : "Voice commands work on Android phones.") : "";
        }

        public override void OnVoice(VoiceCommand c)
        {
            if (c == VoiceCommand.Home) App.Show(new HomeScreen());
        }

        public override void OnKey(KeyCode key)
        {
            if (key == KeyCode.Escape) App.Show(new HomeScreen());
        }
    }
}
