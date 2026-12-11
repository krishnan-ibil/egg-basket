using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.UI
{
    /// <summary>
    /// Soft storybook scenery drawn in code: sun with a glow, layered hills, a little barn, a fence and grass.
    /// Painter2D has no gradient fills, so depth comes from layered translucent shapes and lighter far colours.
    /// </summary>
    public static class Scenery
    {
        static Color Mix(Color a, Color b, float k) => Color.Lerp(a, b, k);
        static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);

        static void Circle(Painter2D p, Vector2 c, float r, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.Arc(c, r, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();
        }

        /// <summary>
        /// Farm backdrop for rect <paramref name="r"/>. <paramref name="horizon"/> is where the far hills start (0..1 of
        /// the height); the grass fills the bottom. Kept low-contrast so eggs and the basket stay the clearest things.
        /// </summary>
        public static void Farm(Painter2D p, Rect r, Theme t, float horizon = 0.62f, bool sun = true)
        {
            var w = r.width;
            var h = r.height;
            float X(float k) => r.x + w * k;
            float Y(float k) => r.y + h * k;

            if (sun)
            {
                var sc = new Vector2(X(0.84f), Y(horizon - 0.32f));
                var sr = Mathf.Min(w, h) * 0.07f;
                var warm = Theme.Hex("#FFE7A8");
                for (var i = 4; i >= 1; i--) Circle(p, sc, sr * (1 + i * 0.45f), A(warm, 0.10f));
                Circle(p, sc, sr, Theme.Hex("#FFD66B"));
                Circle(p, sc + new Vector2(-sr * 0.3f, -sr * 0.3f), sr * 0.45f, A(Color.white, 0.35f));
            }

            var far = Mix(t.Meadow, t.SkyBottom, 0.62f);
            var mid = Mix(t.Meadow, t.SkyBottom, 0.35f);
            var near = t.Meadow;

            // Far hills
            p.fillColor = far;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, Y(horizon + 0.04f)));
            p.BezierCurveTo(new Vector2(X(0.18f), Y(horizon - 0.08f)), new Vector2(X(0.34f), Y(horizon - 0.06f)), new Vector2(X(0.5f), Y(horizon + 0.01f)));
            p.BezierCurveTo(new Vector2(X(0.66f), Y(horizon + 0.07f)), new Vector2(X(0.8f), Y(horizon - 0.1f)), new Vector2(r.xMax, Y(horizon - 0.02f)));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();

            // Barn on the far hill (small, so it reads as distance)
            Barn(p, new Vector2(X(0.24f), Y(horizon - 0.035f)), Mathf.Min(w, h) * 0.075f, t);

            // Middle hill
            p.fillColor = mid;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, Y(horizon + 0.14f)));
            p.BezierCurveTo(new Vector2(X(0.25f), Y(horizon + 0.04f)), new Vector2(X(0.55f), Y(horizon + 0.2f)), new Vector2(X(0.75f), Y(horizon + 0.1f)));
            p.BezierCurveTo(new Vector2(X(0.86f), Y(horizon + 0.05f)), new Vector2(X(0.94f), Y(horizon + 0.07f)), new Vector2(r.xMax, Y(horizon + 0.09f)));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();

            // Fence along the middle hill
            var fenceY = Y(horizon + 0.2f);
            var post = A(Mix(t.Wood, t.SkyBottom, 0.35f), 0.9f);
            p.strokeColor = post;
            p.lineCap = LineCap.Round;
            p.lineWidth = Mathf.Max(1.5f, w * 0.006f);
            var ph = h * 0.045f;
            for (var x = 0.03f; x < 1f; x += 0.07f)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(X(x), fenceY));
                p.LineTo(new Vector2(X(x), fenceY - ph));
                p.Stroke();
            }
            foreach (var k in new[] { 0.35f, 0.75f })
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin, fenceY - ph * k));
                p.LineTo(new Vector2(r.xMax, fenceY - ph * k));
                p.Stroke();
            }

            // Near meadow
            p.fillColor = near;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, Y(horizon + 0.26f)));
            p.BezierCurveTo(new Vector2(X(0.3f), Y(horizon + 0.21f)), new Vector2(X(0.7f), Y(horizon + 0.29f)), new Vector2(r.xMax, Y(horizon + 0.23f)));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();

            // Soft light band on the meadow and grass tufts for texture
            p.fillColor = A(Color.white, 0.08f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, Y(horizon + 0.3f)));
            p.BezierCurveTo(new Vector2(X(0.4f), Y(horizon + 0.26f)), new Vector2(X(0.6f), Y(horizon + 0.33f)), new Vector2(r.xMax, Y(horizon + 0.28f)));
            p.LineTo(new Vector2(r.xMax, Y(horizon + 0.31f)));
            p.BezierCurveTo(new Vector2(X(0.6f), Y(horizon + 0.36f)), new Vector2(X(0.4f), Y(horizon + 0.29f)), new Vector2(r.xMin, Y(horizon + 0.34f)));
            p.ClosePath();
            p.Fill();

            var blade = Mix(t.Meadow, t.MeadowDark, 0.6f);
            p.strokeColor = A(blade, 0.8f);
            p.lineWidth = Mathf.Max(1.2f, w * 0.004f);
            var rnd = new System.Random(7); // fixed seed: same tufts every frame
            for (var i = 0; i < 26; i++)
            {
                var gx = X((float)rnd.NextDouble());
                var gy = Y(horizon + 0.3f + (float)rnd.NextDouble() * (0.98f - horizon - 0.3f));
                var gh = h * (0.012f + (float)rnd.NextDouble() * 0.014f);
                for (var b = -1; b <= 1; b++)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(gx + b * gh * 0.25f, gy));
                    p.QuadraticCurveTo(new Vector2(gx + b * gh * 0.3f, gy - gh * 0.6f), new Vector2(gx + b * gh * 0.6f, gy - gh));
                    p.Stroke();
                }
            }
        }

        static void Barn(Painter2D p, Vector2 baseCenter, float size, Theme t)
        {
            var red = Mix(Theme.Hex("#B8463A"), t.SkyBottom, 0.35f);
            var roof = Mix(Theme.Hex("#6E3B2E"), t.SkyBottom, 0.35f);
            var trim = A(Color.white, 0.85f);
            var bw = size * 1.2f;
            var bh = size * 0.8f;
            var left = baseCenter.x - bw / 2;
            var top = baseCenter.y - bh;
            p.fillColor = red;
            p.BeginPath();
            p.MoveTo(new Vector2(left, baseCenter.y));
            p.LineTo(new Vector2(left, top));
            p.LineTo(new Vector2(baseCenter.x, top - size * 0.5f));
            p.LineTo(new Vector2(left + bw, top));
            p.LineTo(new Vector2(left + bw, baseCenter.y));
            p.ClosePath();
            p.Fill();
            p.strokeColor = roof;
            p.lineWidth = Mathf.Max(1.5f, size * 0.12f);
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            p.MoveTo(new Vector2(left - size * 0.08f, top + size * 0.05f));
            p.LineTo(new Vector2(baseCenter.x, top - size * 0.5f));
            p.LineTo(new Vector2(left + bw + size * 0.08f, top + size * 0.05f));
            p.Stroke();
            // Door with the white X
            var dw = bw * 0.36f;
            var dh = bh * 0.62f;
            var dl = baseCenter.x - dw / 2;
            var dt = baseCenter.y - dh;
            p.strokeColor = trim;
            p.lineWidth = Mathf.Max(1f, size * 0.06f);
            p.BeginPath();
            p.MoveTo(new Vector2(dl, dt)); p.LineTo(new Vector2(dl + dw, dt)); p.LineTo(new Vector2(dl + dw, baseCenter.y));
            p.LineTo(new Vector2(dl, baseCenter.y)); p.ClosePath();
            p.MoveTo(new Vector2(dl, dt)); p.LineTo(new Vector2(dl + dw, baseCenter.y));
            p.MoveTo(new Vector2(dl + dw, dt)); p.LineTo(new Vector2(dl, baseCenter.y));
            p.Stroke();
        }

        /// <summary>Wooden rafter the hens sit on: plank with grain, a top highlight, nails and a soft shadow below.</summary>
        public static void Beam(Painter2D p, Rect r, Theme t)
        {
            var h = r.height;
            // shadow under the plank
            p.fillColor = A(Color.black, 0.10f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMax - h * 0.15f));
            p.LineTo(new Vector2(r.xMax, r.yMax - h * 0.15f));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
            var top = r.yMin;
            var bottom = r.yMax - h * 0.25f;
            p.fillColor = t.Wood;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, top)); p.LineTo(new Vector2(r.xMax, top));
            p.LineTo(new Vector2(r.xMax, bottom)); p.LineTo(new Vector2(r.xMin, bottom));
            p.ClosePath();
            p.Fill();
            // highlight
            p.fillColor = A(Color.white, 0.18f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, top)); p.LineTo(new Vector2(r.xMax, top));
            p.LineTo(new Vector2(r.xMax, top + (bottom - top) * 0.3f)); p.LineTo(new Vector2(r.xMin, top + (bottom - top) * 0.3f));
            p.ClosePath();
            p.Fill();
            // grain
            p.strokeColor = A(t.WoodDark, 0.45f);
            p.lineWidth = 1;
            var rnd = new System.Random(3);
            for (var i = 0; i < 5; i++)
            {
                var y = top + (bottom - top) * (0.35f + (float)rnd.NextDouble() * 0.55f);
                var x0 = r.xMin + r.width * (float)rnd.NextDouble() * 0.7f;
                var len = r.width * (0.15f + (float)rnd.NextDouble() * 0.25f);
                p.BeginPath();
                p.MoveTo(new Vector2(x0, y));
                p.BezierCurveTo(new Vector2(x0 + len * 0.3f, y - 1.5f), new Vector2(x0 + len * 0.7f, y + 1.5f), new Vector2(x0 + len, y));
                p.Stroke();
            }
            // outline + nails
            p.strokeColor = t.Ink;
            p.lineWidth = 2;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, top)); p.LineTo(new Vector2(r.xMax, top));
            p.MoveTo(new Vector2(r.xMin, bottom)); p.LineTo(new Vector2(r.xMax, bottom));
            p.Stroke();
            for (var x = 0.08f; x < 1f; x += 0.28f)
            {
                var c = new Vector2(r.xMin + r.width * x, (top + bottom) / 2);
                Circle(p, c, 2.2f, A(t.WoodDark, 0.9f));
                Circle(p, c + new Vector2(-0.6f, -0.6f), 0.9f, A(Color.white, 0.5f));
            }
        }

        /// <summary>Golden trophy cup with handles, a star and a shine.</summary>
        public static void Trophy(Painter2D p, Rect r, Theme t)
        {
            var s = new Svg(r, 80, 90);
            var w = Mathf.Max(1.5f, 2.2f * s.Scale);
            var gold = Theme.Hex("#FFC233");
            var goldDark = Theme.Hex("#E39B12");
            // handles
            p.strokeColor = t.Ink; p.lineWidth = w * 3.2f; p.lineCap = LineCap.Round;
            s.Path(p, "M18 18C4 18 4 40 22 44M62 18C76 18 76 40 58 44"); p.Stroke();
            p.strokeColor = gold; p.lineWidth = w * 1.6f;
            s.Path(p, "M18 18C4 18 4 40 22 44M62 18C76 18 76 40 58 44"); p.Stroke();
            // cup (darker base, lighter inner body = soft shading)
            s.Path(p, "M16 10H64V26C64 42 54 52 40 52C26 52 16 42 16 26Z");
            p.fillColor = goldDark; p.Fill();
            s.Path(p, "M20 10H58V26C58 39 50 47 38 47C27 47 20 39 20 26Z");
            p.fillColor = gold; p.Fill();
            s.Path(p, "M16 10H64V26C64 42 54 52 40 52C26 52 16 42 16 26Z");
            p.strokeColor = t.Ink; p.lineWidth = w; p.lineJoin = LineJoin.Round; p.Stroke();
            // shine
            s.Path(p, "M25 15C24 24 26 33 31 40");
            p.strokeColor = A(Color.white, 0.75f); p.lineWidth = w * 1.4f; p.Stroke();
            // star
            p.BeginPath();
            for (var i = 0; i < 10; i++)
            {
                var a = -Mathf.PI / 2 + i * Mathf.PI / 5;
                var rad = i % 2 == 0 ? 8f : 3.6f;
                var pt = s.P(40 + Mathf.Cos(a) * rad, 27 + Mathf.Sin(a) * rad);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.fillColor = Color.white; p.Fill();
            // stem and base
            s.Path(p, "M35 52H45V64H35Z"); p.fillColor = goldDark; p.Fill(); p.strokeColor = t.Ink; p.lineWidth = w; p.Stroke();
            s.RoundRect(p, 22, 64, 36, 8, 2); p.fillColor = gold; p.Fill(); p.Stroke();
            s.RoundRect(p, 16, 72, 48, 12, 3); p.fillColor = t.Wood; p.Fill(); p.Stroke();
        }
    }

    /// <summary>
    /// One VectorView that draws many small particles (sparkles, egg splats, feathers, confetti). Cheap: a single
    /// element repainted only while something is alive. Positions are in this element's local pixels.
    /// </summary>
    public sealed class ParticleLayer : VectorView
    {
        enum Kind { Dot, Sparkle, Shell, Splat, Feather, Confetti }

        sealed class P
        {
            public Kind Kind;
            public Vector2 Pos, Vel;
            public float Age, Life, Size, Rot, Spin, Gravity, Drag;
            public Color Color;
            public Color Ink;
        }

        readonly List<P> _ps = new List<P>();
        readonly System.Random _rng = new System.Random();

        public ParticleLayer()
        {
            pickingMode = PickingMode.Ignore;
            Draw = Paint;
        }

        public bool Alive => _ps.Count > 0;
        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>Sparkle burst (catch). Golden catches pass more, bigger, gold particles.</summary>
        public void Burst(Vector2 at, Color[] colors, int count, float speed, float size)
        {
            for (var i = 0; i < count; i++)
            {
                var a = R(-Mathf.PI, 0) + R(-0.3f, 0.3f); // mostly upwards
                var v = R(0.4f, 1f) * speed;
                _ps.Add(new P
                {
                    Kind = i % 3 == 0 ? Kind.Dot : Kind.Sparkle,
                    Pos = at, Vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v,
                    Life = R(0.45f, 0.8f), Size = size * R(0.6f, 1.1f), Spin = R(-200, 200), Gravity = speed * 0.9f, Drag = 2.2f,
                    Color = colors[i % colors.Length],
                });
            }
        }

        /// <summary>Cracked egg on the grass (miss): a yolk splat that fades and two shell halves that hop away.</summary>
        public void Splat(Vector2 at, Color shell, Color yolk, Color ink, float size)
        {
            _ps.Add(new P { Kind = Kind.Splat, Pos = at, Life = 1.3f, Size = size, Color = yolk, Ink = ink });
            for (var i = -1; i <= 1; i += 2)
                _ps.Add(new P
                {
                    Kind = Kind.Shell, Pos = at + new Vector2(0, -size * 0.2f), Vel = new Vector2(i * R(40, 70), R(-160, -110)),
                    Life = 0.8f, Size = size * 0.55f, Rot = i * 20, Spin = i * R(90, 160), Gravity = 520, Drag = 0.5f, Color = shell, Ink = ink,
                });
        }

        /// <summary>A small puff of feathers (hen lays).</summary>
        public void Feathers(Vector2 at, Color fill, Color ink, float size)
        {
            for (var i = 0; i < 3; i++)
                _ps.Add(new P
                {
                    Kind = Kind.Feather, Pos = at, Vel = new Vector2(R(-55, 55), R(-50, -15)),
                    Life = R(0.8f, 1.1f), Size = size * R(0.8f, 1.1f), Rot = R(-40, 40), Spin = R(-120, 120), Gravity = 60, Drag = 1.8f,
                    Color = fill, Ink = ink,
                });
        }

        /// <summary>Confetti falling across <paramref name="area"/> (results).</summary>
        public void Confetti(Rect area, Color[] colors, int count)
        {
            for (var i = 0; i < count; i++)
                _ps.Add(new P
                {
                    Kind = Kind.Confetti, Pos = new Vector2(R(area.xMin, area.xMax), R(area.yMin - area.height * 0.4f, area.yMin)),
                    Vel = new Vector2(R(-20, 20), R(60, 140)), Life = R(2.5f, 4f), Size = R(5, 9), Rot = R(0, 360), Spin = R(-300, 300),
                    Gravity = 30, Drag = 0.3f, Color = colors[i % colors.Length],
                });
        }

        public void Step(float dt)
        {
            if (_ps.Count == 0) return;
            for (var i = _ps.Count - 1; i >= 0; i--)
            {
                var q = _ps[i];
                q.Age += dt;
                if (q.Age >= q.Life) { _ps.RemoveAt(i); continue; }
                q.Vel *= Mathf.Max(0, 1 - q.Drag * dt);
                q.Vel.y += q.Gravity * dt;
                if (q.Kind == Kind.Feather || q.Kind == Kind.Confetti) q.Vel.x += Mathf.Sin((q.Age + i) * 4f) * 30 * dt; // sway
                q.Pos += q.Vel * dt;
                q.Rot += q.Spin * dt;
            }
            Redraw();
        }

        static Color Fade(Color c, float k) => new Color(c.r, c.g, c.b, c.a * k);

        void Paint(Painter2D p, Rect r)
        {
            foreach (var q in _ps)
            {
                var k = q.Age / q.Life;
                var alpha = k < 0.7f ? 1 : 1 - (k - 0.7f) / 0.3f;
                switch (q.Kind)
                {
                    case Kind.Dot:
                        p.fillColor = Fade(q.Color, alpha);
                        p.BeginPath(); p.Arc(q.Pos, q.Size * 0.35f * (1 - k * 0.4f), Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                        break;
                    case Kind.Sparkle:
                        Sparkle(p, q.Pos, q.Size * (1 - k * 0.3f), q.Rot, Fade(q.Color, alpha));
                        break;
                    case Kind.Confetti:
                    {
                        var c = Mathf.Cos(q.Rot * Mathf.Deg2Rad);
                        var sn = Mathf.Sin(q.Rot * Mathf.Deg2Rad);
                        var hx = new Vector2(c, sn) * q.Size * 0.5f;
                        var hy = new Vector2(-sn, c) * q.Size * 0.3f * Mathf.Abs(Mathf.Sin(q.Age * 6 + q.Size));
                        p.fillColor = Fade(q.Color, alpha);
                        p.BeginPath();
                        p.MoveTo(q.Pos - hx - hy); p.LineTo(q.Pos + hx - hy); p.LineTo(q.Pos + hx + hy); p.LineTo(q.Pos - hx + hy);
                        p.ClosePath(); p.Fill();
                        break;
                    }
                    case Kind.Splat:
                    {
                        var s = q.Size * (0.8f + Mathf.Min(1, q.Age * 8) * 0.2f);
                        p.fillColor = Fade(Color.white, alpha * 0.9f);
                        Blob(p, q.Pos, s, 0.42f, 9, 11);
                        p.fillColor = Fade(q.Color, alpha);
                        Blob(p, q.Pos + new Vector2(0, -s * 0.04f), s * 0.42f, 0.28f, 7, 5);
                        p.fillColor = Fade(Color.white, alpha * 0.6f);
                        p.BeginPath(); p.Arc(q.Pos + new Vector2(-s * 0.1f, -s * 0.1f), s * 0.08f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                        break;
                    }
                    case Kind.Shell:
                        ShellPiece(p, q.Pos, q.Size, q.Rot, Fade(q.Color, alpha), Fade(q.Ink, alpha));
                        break;
                    case Kind.Feather:
                        FeatherAt(p, q.Pos, q.Size, q.Rot, Fade(q.Color, alpha), Fade(q.Ink, alpha * 0.7f));
                        break;
                }
            }
        }

        static void Sparkle(Painter2D p, Vector2 c, float s, float rotDeg, Color col)
        {
            p.fillColor = col;
            p.BeginPath();
            for (var i = 0; i < 8; i++)
            {
                var a = (rotDeg + i * 45) * Mathf.Deg2Rad;
                var rad = i % 2 == 0 ? s : s * 0.28f;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        /// <summary>Irregular flat blob (wide, low) for the splat.</summary>
        static void Blob(Painter2D p, Vector2 c, float rx, float squash, int lobes, int seed)
        {
            var rnd = new System.Random(seed);
            p.BeginPath();
            for (var i = 0; i <= lobes * 2; i++)
            {
                var a = i * Mathf.PI / lobes;
                var rad = rx * (i % 2 == 0 ? 1f : 0.78f + (float)rnd.NextDouble() * 0.15f);
                var pt = c + new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad * squash);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }

        static Vector2 Rot(Vector2 v, float deg)
        {
            var a = deg * Mathf.Deg2Rad;
            return new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));
        }

        static void ShellPiece(Painter2D p, Vector2 c, float s, float rot, Color fill, Color ink)
        {
            // Half an egg shell with a zig-zag broken edge.
            var pts = new[]
            {
                new Vector2(-0.5f, 0), new Vector2(-0.45f, 0.3f), new Vector2(-0.25f, 0.5f), new Vector2(0, 0.55f),
                new Vector2(0.25f, 0.5f), new Vector2(0.45f, 0.3f), new Vector2(0.5f, 0), new Vector2(0.3f, -0.12f),
                new Vector2(0.12f, 0.02f), new Vector2(-0.08f, -0.12f), new Vector2(-0.28f, 0.02f),
            };
            p.BeginPath();
            for (var i = 0; i < pts.Length; i++)
            {
                var pt = c + Rot(pts[i] * s, rot);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.fillColor = fill; p.Fill();
            p.strokeColor = ink; p.lineWidth = 1.5f; p.lineJoin = LineJoin.Round; p.Stroke();
        }

        static void FeatherAt(Painter2D p, Vector2 c, float s, float rot, Color fill, Color ink)
        {
            Vector2 Q(float x, float y) => c + Rot(new Vector2(x, y) * s, rot);
            p.BeginPath();
            p.MoveTo(Q(0, -0.5f));
            p.BezierCurveTo(Q(0.3f, -0.3f), Q(0.3f, 0.2f), Q(0, 0.5f));
            p.BezierCurveTo(Q(-0.3f, 0.2f), Q(-0.3f, -0.3f), Q(0, -0.5f));
            p.ClosePath();
            p.fillColor = fill; p.Fill();
            p.strokeColor = ink; p.lineWidth = 1; p.Stroke();
            p.BeginPath(); p.MoveTo(Q(0, -0.4f)); p.LineTo(Q(0, 0.55f)); p.Stroke();
        }
    }
}
