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
        // Real hen recordings (public domain, Assets/Resources/Audio/Hen): short "buk-buk"s and the egg-song cackle.
        readonly List<AudioClip> _henBuks = new List<AudioClip>();
        AudioClip _henCackle;
        AudioSource _henSrc;
        int _lastBuk = -1;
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
            foreach (var clip in Resources.LoadAll<AudioClip>("Audio/Hen"))
            {
                if (clip.name == "cackle") _henCackle = clip;
                else _henBuks.Add(clip);
            }
            // One voice for the hens: a new lay cuts the previous cluck short instead of piling sounds up.
            _henSrc = gameObject.AddComponent<AudioSource>();
            _henSrc.playOnAwake = false;
            _henSrc.spatialBlend = 0;
            _beepLow = Render("beep-low", Tone(new Buffer(0.08f), 520, 0.07f, Wave.Sine, 0, 0.3f, 0));
            _beepHigh = Render("beep-high", Tone(new Buffer(0.08f), 880, 0.07f, Wave.Sine, 0, 0.3f, 0));
        }

        public void Play(Sfx s, float pan = 0) => PlayClip(_sfx[s], pan);

        /// <summary>The hen above the egg clucks as she lays it. Golden eggs get the full "buk-buk-ba-GAWK" egg song.</summary>
        public void PlayHen(HenVoice voice, float pan, bool bigCackle = false)
        {
            if (voice == HenVoice.Off || !Enabled) return;
            if (_henBuks.Count > 0)
            {
                AudioClip clip;
                if (bigCackle && _henCackle != null) clip = _henCackle;
                else
                {
                    // Never the same clip twice in a row, so it sounds like a real hen and not a loop.
                    var i = _rng.Next(_henBuks.Count);
                    if (i == _lastBuk && _henBuks.Count > 1) i = (i + 1) % _henBuks.Count;
                    _lastBuk = i;
                    clip = _henBuks[i];
                }
                // Slight random pitch so repeats sound natural; softer if the "soft" hen voice is chosen.
                _henSrc.Stop();
                _henSrc.clip = clip;
                _henSrc.panStereo = Mathf.Clamp(pan, -1, 1);
                _henSrc.pitch = 0.94f + (float)_rng.NextDouble() * 0.12f;
                _henSrc.volume = Volume * (voice == HenVoice.Soft ? 0.55f : 1f);
                _henSrc.Play();
                _busyUntil = Mathf.Max(_busyUntil, Time.unscaledTime + clip.length / _henSrc.pitch + 0.15f);
                return;
            }
            var list = voice == HenVoice.Funny ? _henFunny : _henSoft;
            PlayClip(list[_rng.Next(list.Count)], pan, 0.9f + (float)_rng.NextDouble() * 0.25f);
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

        Buffer RenderHen(bool soft)
        {
            float R(float v) => v * (0.92f + (float)_rng.NextDouble() * 0.16f);
            var pitch = 0.9f + (float)_rng.NextDouble() * 0.25f; // every hen sounds a bit different
            if (soft)
            {
                // Calm: two quiet, low "bok"s, no squawk.
                var sb = new Buffer(0.4f);
                foreach (var w in new[] { 0f, 0.2f })
                    HenSyllable(sb, w, new Syllable { Dur = 0.09f, F0 = R(420) * pitch, EndMul = 0.7f, Gain = 0.16f, Formant = 1000 });
                return sb;
            }
            var style = _rng.Next(3);
            var boks = style == 0 ? new[] { 0f, 0.14f, 0.28f } : style == 1 ? new[] { 0f, 0.12f, 0.24f, 0.36f, 0.48f } : new[] { 0f, 0.16f };
            var sq = boks[boks.Length - 1] + 0.17f;
            var gawk = style == 1 ? 0.42f : 0.34f;
            var b = new Buffer(sq + 0.1f + gawk + 0.25f);
            for (var i = 0; i < boks.Length; i++)
                HenSyllable(b, boks[i], new Syllable { Dur = 0.085f, F0 = R(560 + i * 25) * pitch, Gain = 0.4f, Formant = 1400 });
            // "ba-" ...
            HenSyllable(b, sq, new Syllable { Dur = 0.08f, F0 = 480 * pitch, EndMul = 0.8f, Gain = 0.4f, Formant = 1200 });
            // ... "-GAWK!" rises then falls, with a silly wobble.
            HenSyllable(b, sq + 0.1f, new Syllable { Dur = gawk, F0 = 520 * pitch, StartMul = 0.9f, PeakMul = 2.1f, EndMul = 0.8f, Wobble = 0.06f, Gain = 0.55f, Formant = 1700 });
            // Egg "plop" as it pops out.
            Tone(b, 260, 0.12f, Wave.Sine, 120, 0.25f, sq + 0.1f + gawk);
            return b;
        }
    }
}
