using System;
using System.Collections.Generic;
using System.Text;

namespace EggBasket.Core
{
    public enum VoiceCommand { Start, Pause, Help, Repeat, Left, Middle, Right, Home }

    /// <summary>
    /// Turns a (growing) speech transcript into commands, tolerant of mis-hearing.
    /// Ported from D:\eb\src\voice\commandParser.ts (English word list).
    /// </summary>
    public sealed class CommandParser
    {
        static readonly Dictionary<string, VoiceCommand> Words = new Dictionary<string, VoiceCommand>
        {
            { "start", VoiceCommand.Start }, { "go", VoiceCommand.Start }, { "play", VoiceCommand.Start },
            { "begin", VoiceCommand.Start }, { "ready", VoiceCommand.Start }, { "resume", VoiceCommand.Start },
            { "starts", VoiceCommand.Start },
            { "stop", VoiceCommand.Pause }, { "pause", VoiceCommand.Pause }, { "wait", VoiceCommand.Pause },
            { "paws", VoiceCommand.Pause }, { "pose", VoiceCommand.Pause }, { "rest", VoiceCommand.Pause },
            { "help", VoiceCommand.Help }, { "helps", VoiceCommand.Help },
            { "repeat", VoiceCommand.Repeat }, { "again", VoiceCommand.Repeat },
            { "left", VoiceCommand.Left }, { "lift", VoiceCommand.Left }, { "lef", VoiceCommand.Left },
            { "laughed", VoiceCommand.Left },
            { "middle", VoiceCommand.Middle }, { "center", VoiceCommand.Middle }, { "centre", VoiceCommand.Middle },
            { "mid", VoiceCommand.Middle }, { "medal", VoiceCommand.Middle }, { "metal", VoiceCommand.Middle },
            { "meddle", VoiceCommand.Middle },
            { "right", VoiceCommand.Right }, { "write", VoiceCommand.Right }, { "rite", VoiceCommand.Right },
            { "ride", VoiceCommand.Right }, { "bright", VoiceCommand.Right }, { "alright", VoiceCommand.Right },
            { "home", VoiceCommand.Home }, { "menu", VoiceCommand.Home }, { "exit", VoiceCommand.Home },
        };

        int _consumed;

        public void Reset() => _consumed = 0;

        public static List<string> Normalize(string text)
        {
            var sb = new StringBuilder();
            foreach (var ch in (text ?? "").ToLowerInvariant())
                sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            var parts = sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return new List<string>(parts);
        }

        public static int Levenshtein(string a, string b)
        {
            var dp = new int[a.Length + 1];
            for (var i = 0; i <= a.Length; i++) dp[i] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var prev = dp[0];
                dp[0] = j;
                for (var i = 1; i <= a.Length; i++)
                {
                    var saved = dp[i];
                    dp[i] = Math.Min(Math.Min(dp[i] + 1, dp[i - 1] + 1), prev + (a[i - 1] == b[j - 1] ? 0 : 1));
                    prev = saved;
                }
            }
            return dp[a.Length];
        }

        /// <summary>Match one word: exact alias first, then one-letter typos for words of 4+ letters.</summary>
        public static VoiceCommand? Match(string word)
        {
            if (Words.TryGetValue(word, out var exact)) return exact;
            if (word.Length < 4) return null;
            foreach (var kv in Words)
                if (kv.Key.Length >= 4 && Levenshtein(word, kv.Key) <= 1) return kv.Value;
            return null;
        }

        /// <summary>
        /// Feed the recognizer's current transcript. Returns commands for words not seen before.
        /// While our own speech is playing (<paramref name="speaking"/>) words are consumed but ignored.
        /// </summary>
        public List<VoiceCommand> Process(string transcript, bool isFinal, bool speaking)
        {
            var words = Normalize(transcript);
            var commands = new List<VoiceCommand>();
            if (_consumed > words.Count) _consumed = 0; // recognizer restarted its hypothesis
            for (var i = _consumed; i < words.Count; i++)
            {
                if (speaking) continue;
                var c = Match(words[i]);
                if (c.HasValue) commands.Add(c.Value);
            }
            _consumed = words.Count;
            if (isFinal) _consumed = 0;
            return commands;
        }
    }
}
