using System;
using System.Collections.Generic;
using EggBasket.Core;
using UnityEngine;

namespace EggBasket.Platform
{
    public enum Sfx { Catch, Miss, Spawn, Start, Done, Tap, Lane }

    /// <summary>
    /// All sounds are synthesised in code (works offline, no audio files), ported from the Web Audio engine in
    /// D:\eb\src\engine\engineHtml.ts: the comedy hen voice ("bok bok ba-GAWK!"), SFX, and the audio-guide beeps.
    /// Stereo position via AudioSource.panStereo so the sound tells the child where the egg is.
    /// </summary>
    public sealed class SynthAudio : MonoBehaviour
    {
        const int Rate = 44100;
        readonly List<AudioSource> _pool = new List<AudioSource>();
        readonly Dictionary<Sfx, AudioClip> _sfx = new Dictionary<Sfx, AudioClip>();
        readonly List<AudioClip> _henFunny = new List<AudioClip>();
        readonly List<AudioClip> _henSoft = new List<AudioClip>();
        readonly List<AudioClip> _henSong = new List<AudioClip>(); // longer song for golden eggs
        AudioSource _henSrc;
        int _lastHen = -1;
        readonly System.Random _rng = new System.Random();
        AudioClip _beepLow, _beepHigh;
        int _next;
        float _busyUntil;

        public bool Enabled = true;
        public float Volume = 0.9f;

        /// <summary>True while one of our own sounds is playing (voice commands ignore input then).</summary>
        public bool IsBusy => Time.unscaledTime < _busyUntil;

        // Audio guide state
        bool _guideOn;
        float _guidePan, _guideProgress, _guideAlign, _guideNext;

        void Awake()
        {
            for (var i = 0; i < 10; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0;
                _pool.Add(src);
            }
            foreach (Sfx s in Enum.GetValues(typeof(Sfx))) _sfx[s] = Render(s.ToString(), RenderSfx(s));
            // Pre-render a few random hen voices so playing one never allocates.
            for (var i = 0; i < 6; i++) _henFunny.Add(Render("hen-funny-" + i, RenderHen(false)));
            for (var i = 0; i < 3; i++) _henSoft.Add(Render("hen-soft-" + i, RenderHen(true)));
            for (var i = 0; i < 2; i++) _henSong.Add(Render("hen-song-" + i, RenderHen(false, true)));
            // One voice for the hens: a new lay cuts the previous cluck short instead of piling sounds up.
            _henSrc = gameObject.AddComponent<AudioSource>();
            _henSrc.playOnAwake = false;
            _henSrc.spatialBlend = 0;
            _beepLow = Render("beep-low", Tone(new Buffer(0.08f), 520, 0.07f, Wave.Sine, 0, 0.3f, 0));
            _beepHigh = Render("beep-high", Tone(new Buffer(0.08f), 880, 0.07f, Wave.Sine, 0, 0.3f, 0));
        }

        public void Play(Sfx s, float pan = 0) => PlayClip(_sfx[s], pan);

        /// <summary>The hen above the egg clucks as she lays it (low to high). Golden eggs get a longer song.</summary>
        public void PlayHen(HenVoice voice, float pan, bool bigCackle = false)
        {
            if (voice == HenVoice.Off || !Enabled) return;
            var list = voice == HenVoice.Soft ? _henSoft : bigCackle ? _henSong : _henFunny;
            // Never the same take twice in a row.
            var i = _rng.Next(list.Count);
            if (list.Count > 1 && i == _lastHen) i = (i + 1) % list.Count;
            _lastHen = i;
            var clip = list[i];
            // One voice for the hens: a new lay cuts the previous cluck short instead of piling sounds up.
            _henSrc.Stop();
            _henSrc.clip = clip;
            _henSrc.panStereo = Mathf.Clamp(pan, -1, 1);
            _henSrc.pitch = 1;
            _henSrc.volume = Volume;
            _henSrc.Play();
            _busyUntil = Mathf.Max(_busyUntil, Time.unscaledTime + clip.length + 0.15f);
        }

        public void SetGuide(bool on, float pan = 0, float progress = 0, float align = 0)
        {
            _guideOn = on;
            _guidePan = pan;
            _guideProgress = progress;
            _guideAlign = align;
        }

        void Update()
        {
            if (!_guideOn || !Enabled) return;
            if (Time.unscaledTime < _guideNext) return;
            // Faster as the basket lines up (parking-sensor style), higher as the egg falls.
            _guideNext = Time.unscaledTime + Mathf.Lerp(0.6f, 0.12f, _guideAlign);
            PlayClip(_guideProgress > 0.6f ? _beepHigh : _beepLow, _guidePan, 0.9f + _guideProgress * 0.4f, markBusy: false);
        }

        void PlayClip(AudioClip clip, float pan, float pitch = 1, bool markBusy = true)
        {
            if (!Enabled || clip == null) return;
            var src = _pool[_next];
            _next = (_next + 1) % _pool.Count;
            src.Stop();
            src.clip = clip;
            src.panStereo = Mathf.Clamp(pan, -1, 1);
            src.pitch = pitch;
            src.volume = Volume;
            src.Play();
            if (markBusy) _busyUntil = Mathf.Max(_busyUntil, Time.unscaledTime + clip.length / pitch + 0.15f);
        }

        static AudioClip Render(string name, Buffer b)
        {
            b.SoftClip();
            var clip = AudioClip.Create(name, b.Data.Length, 1, Rate, false);
            clip.SetData(b.Data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ synthesis

        enum Wave { Sine, Triangle, Square, Saw }

        sealed class Buffer
        {
            public readonly float[] Data;
            public Buffer(float seconds) { Data = new float[Mathf.CeilToInt(seconds * Rate) + 1]; }

            public void SoftClip()
            {
                for (var i = 0; i < Data.Length; i++) Data[i] = (float)Math.Tanh(Data[i] * 1.1);
            }
        }

        static float Osc(Wave w, double phase)
        {
            var ph = phase - Math.Floor(phase);
            switch (w)
            {
                case Wave.Triangle: return (float)(ph < 0.5 ? 4 * ph - 1 : 3 - 4 * ph);
                case Wave.Square: return ph < 0.5 ? 1 : -1;
                case Wave.Saw: return (float)(2 * ph - 1);
                default: return (float)Math.Sin(2 * Math.PI * ph);
            }
        }

        static float ExpRamp(float a, float b, float k) => a * Mathf.Pow(b / a, Mathf.Clamp01(k));

        /// <summary>Web Audio style tone: 15 ms exponential attack, exponential decay to silence at dur.</summary>
        static Buffer Tone(Buffer b, float freq, float dur, Wave wave, float slideTo, float gain, float when)
        {
            var start = (int)(when * Rate);
            var n = (int)(dur * Rate);
            double phase = 0;
            for (var i = 0; i < n && start + i < b.Data.Length; i++)
            {
                var t = (float)i / Rate;
                var f = slideTo > 0 ? ExpRamp(freq, slideTo, t / dur) : freq;
                phase += f / Rate;
                var env = t < 0.015f ? ExpRamp(0.0001f, gain, t / 0.015f) : ExpRamp(gain, 0.0001f, (t - 0.015f) / Mathf.Max(0.001f, dur - 0.015f));
                b.Data[start + i] += Osc(wave, phase) * env;
            }
            return b;
        }

        static Buffer RenderSfx(Sfx s)
        {
            switch (s)
            {
                case Sfx.Catch:
                {
                    var b = new Buffer(0.5f);
                    var notes = new[] { 523f, 659f, 784f, 1047f };
                    for (var i = 0; i < notes.Length; i++) Tone(b, notes[i], 0.18f, Wave.Triangle, 0, 0.25f, i * 0.07f);
                    return b;
                }
                case Sfx.Miss: return Tone(new Buffer(0.4f), 330, 0.35f, Wave.Sine, 220, 0.18f, 0);
                case Sfx.Spawn:
                {
                    var b = new Buffer(0.2f);
                    Tone(b, 720, 0.07f, Wave.Square, 0, 0.06f, 0);
                    return Tone(b, 940, 0.07f, Wave.Square, 0, 0.06f, 0.1f);
                }
                case Sfx.Start:
                {
                    var b = new Buffer(0.7f);
                    var notes = new[] { 392f, 523f, 659f, 784f };
                    for (var i = 0; i < notes.Length; i++) Tone(b, notes[i], 0.2f, Wave.Triangle, 0, 0.22f, i * 0.12f);
                    return b;
                }
                case Sfx.Done:
                {
                    var b = new Buffer(1.0f);
                    var notes = new[] { 523f, 659f, 784f, 1047f, 784f, 1047f };
                    for (var i = 0; i < notes.Length; i++) Tone(b, notes[i], 0.22f, Wave.Triangle, 0, 0.22f, i * 0.13f);
                    return b;
                }
                case Sfx.Tap: return Tone(new Buffer(0.08f), 620, 0.06f, Wave.Sine, 0, 0.12f, 0);
                default: return Tone(new Buffer(0.1f), 500, 0.08f, Wave.Triangle, 0, 0.15f, 0);
            }
        }

        struct Syllable
        {
            public float Dur, F0, StartMul, PeakMul, EndMul, Wobble, Gain, Formant;
        }

        /// <summary>
        /// One hen syllable: buzzy sawtooth with a fast pitch drop (optionally rising first and wobbling)
        /// through a moving band-pass "vocal" filter, with a quick attack and a held then decaying envelope.
        /// </summary>
        static void HenSyllable(Buffer b, float when, Syllable o)
        {
            var start = (int)(when * Rate);
            var n = (int)(o.Dur * Rate);
            double phase = 0;
            // RBJ band-pass biquad, coefficients refreshed every 32 samples as the formant moves.
            double b0 = 0, b2 = 0, a1 = 0, a2 = 0, x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            const double q = 3.5;
            var startMul = o.StartMul <= 0 ? 1 : o.StartMul;
            var endMul = o.EndMul <= 0 ? 0.55f : o.EndMul;
            for (var i = 0; i < n && start + i < b.Data.Length; i++)
            {
                var t = (float)i / Rate;
                var k = t / o.Dur;
                float f;
                if (o.PeakMul > 0 && k < 0.35f) f = Mathf.Lerp(o.F0 * startMul, o.F0 * o.PeakMul, k / 0.35f);
                else
                {
                    var from = o.PeakMul > 0 ? o.F0 * o.PeakMul : o.F0 * startMul;
                    var k2 = o.PeakMul > 0 ? (k - 0.35f) / 0.65f : k;
                    f = ExpRamp(from, Mathf.Max(80, o.F0 * endMul), k2);
                }
                if (o.Wobble > 0) f += Mathf.Sin(2 * Mathf.PI * 28 * t) * o.F0 * o.Wobble;
                phase += f / Rate;
                var x = Osc(Wave.Saw, phase);

                if (i % 32 == 0)
                {
                    var fc = Mathf.Lerp(o.Formant, o.Formant * 0.7f, k);
                    var w0 = 2 * Math.PI * fc / Rate;
                    var alpha = Math.Sin(w0) / (2 * q);
                    var a0 = 1 + alpha;
                    b0 = alpha / a0;
                    b2 = -alpha / a0;
                    a1 = -2 * Math.Cos(w0) / a0;
                    a2 = (1 - alpha) / a0;
                }
                var y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;

                float env;
                if (t < 0.008f) env = ExpRamp(0.0001f, o.Gain, t / 0.008f);
                else if (k < 0.55f) env = o.Gain;
                else env = ExpRamp(o.Gain, 0.0001f, (k - 0.55f) / 0.45f);
                b.Data[start + i] += (float)y * env * 2.2f; // band-pass loses level; make up gain
            }
        }

        /// <summary>
        /// Cartoon hen: "bok bok bok ba-GAWK!" that climbs from low to high. Every "bok" slides up and starts higher
        /// than the one before, and the final "GAWK" keeps rising to the top with a silly wobble.
        /// </summary>
        Buffer RenderHen(bool soft, bool longSong = false)
        {
            float R(float v) => v * (0.95f + (float)_rng.NextDouble() * 0.1f);
            var pitch = 0.92f + (float)_rng.NextDouble() * 0.16f; // every hen sounds a bit different
            if (soft)
            {
                // Calm: two quiet "bok"s, the second a little higher, no squawk.
                var sb = new Buffer(0.4f);
                HenSyllable(sb, 0f, new Syllable { Dur = 0.09f, F0 = R(330) * pitch, StartMul = 0.85f, EndMul = 1.15f, Gain = 0.16f, Formant = 1000 });
                HenSyllable(sb, 0.2f, new Syllable { Dur = 0.09f, F0 = R(430) * pitch, StartMul = 0.85f, EndMul = 1.2f, Gain = 0.16f, Formant = 1100 });
                return sb;
            }
            var count = longSong ? 5 : 2 + _rng.Next(3); // 2-4 boks, 5 for the golden egg
            var gap = count >= 5 ? 0.12f : 0.14f;
            var gawk = longSong ? 0.45f : 0.36f;
            var sq = (count - 1) * gap + 0.17f;
            var b = new Buffer(sq + 0.1f + gawk + 0.25f);
            for (var i = 0; i < count; i++)
            {
                // Low to high: 280 Hz up to about 600 Hz across the boks, each one sliding upwards.
                var k = count > 1 ? (float)i / (count - 1) : 1;
                HenSyllable(b, i * gap, new Syllable { Dur = 0.085f, F0 = R(Mathf.Lerp(280, 600, k)) * pitch, StartMul = 0.8f, EndMul = 1.25f, Gain = 0.4f, Formant = 1100 + k * 500 });
            }
            // "ba-" ...
            HenSyllable(b, sq, new Syllable { Dur = 0.08f, F0 = 620 * pitch, StartMul = 0.9f, EndMul = 1.15f, Gain = 0.4f, Formant = 1600 });
            // ... "-GAWK!" climbs to the top (no drop at the end), with a wobble.
            HenSyllable(b, sq + 0.1f, new Syllable { Dur = gawk, F0 = 660 * pitch, StartMul = 1f, PeakMul = 1.5f, EndMul = 1.9f, Wobble = 0.05f, Gain = 0.55f, Formant = 1900 });
            // Egg "plop" as it pops out.
            Tone(b, 260, 0.12f, Wave.Sine, 120, 0.25f, sq + 0.1f + gawk);
            return b;
        }
    }
}
