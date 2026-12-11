using System;
using System.Collections.Generic;
using System.Globalization;
using EggBasket.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.UI
{
    /// <summary>A VisualElement that paints itself with Painter2D every time it is marked dirty.</summary>
    public class VectorView : VisualElement
    {
        public Action<Painter2D, Rect> Draw;

        public VectorView(Action<Painter2D, Rect> draw = null)
        {
            Draw = draw;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                var r = contentRect;
                if (Draw == null || r.width < 1 || r.height < 1) return;
                Draw(ctx.painter2D, r);
            };
        }

        public void Redraw() => MarkDirtyRepaint();
    }

    /// <summary>Vertical two-colour gradient (the mockup's sky).</summary>
    public class GradientView : VisualElement
    {
        public Color Top, Bottom;

        public GradientView(Color top, Color bottom)
        {
            Top = top;
            Bottom = bottom;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += ctx =>
            {
                var r = contentRect;
                if (r.width < 1 || r.height < 1) return;
                var mesh = ctx.Allocate(4, 6);
                var z = Vertex.nearZ;
                mesh.SetAllVertices(new[]
                {
                    new Vertex { position = new Vector3(r.xMin, r.yMin, z), tint = Top },
                    new Vertex { position = new Vector3(r.xMax, r.yMin, z), tint = Top },
                    new Vertex { position = new Vector3(r.xMax, r.yMax, z), tint = Bottom },
                    new Vertex { position = new Vector3(r.xMin, r.yMax, z), tint = Bottom },
                });
                mesh.SetAllIndices(new ushort[] { 0, 1, 2, 0, 2, 3 });
            };
        }
    }

    /// <summary>
    /// Maps an SVG viewBox onto a rect and draws the small SVG subset used by the mockup:
    /// absolute M, L, H, V, C, Z path commands plus circles, ellipses and rounded rects.
    /// An optional rotation (degrees about a pivot in viewBox units) is used for wing flaps.
    /// </summary>
    public struct Svg
    {
        readonly Rect _r;
        readonly float _sx, _sy;
        float _rot;
        Vector2 _pivot;

        public Svg(Rect r, float viewW, float viewH)
        {
            _r = r;
            _sx = r.width / viewW;
            _sy = r.height / viewH;
            _rot = 0;
            _pivot = Vector2.zero;
        }

        public float Scale => Mathf.Min(_sx, _sy);

        public Svg Rotated(float degrees, float px, float py)
        {
            var s = this;
            s._rot = degrees;
            s._pivot = new Vector2(px, py);
            return s;
        }

        public Vector2 P(float x, float y)
        {
            if (_rot != 0)
            {
                var a = _rot * Mathf.Deg2Rad;
                var dx = x - _pivot.x;
                var dy = y - _pivot.y;
                x = _pivot.x + dx * Mathf.Cos(a) - dy * Mathf.Sin(a);
                y = _pivot.y + dx * Mathf.Sin(a) + dy * Mathf.Cos(a);
            }
            return new Vector2(_r.x + x * _sx, _r.y + y * _sy);
        }

        public void Path(Painter2D p, string d)
        {
            p.BeginPath();
            Trace(p, d);
        }

        public void Trace(Painter2D p, string d)
        {
            var tokens = Tokenize(d);
            var i = 0;
            var cmd = 'M';
            var cur = Vector2.zero;
            var start = Vector2.zero;
            float Next() => float.Parse(tokens[i++], CultureInfo.InvariantCulture);
            while (i < tokens.Count)
            {
                var t = tokens[i];
                if (t.Length == 1 && char.IsLetter(t[0])) { cmd = t[0]; i++; if (cmd == 'Z' || cmd == 'z') { p.ClosePath(); cur = start; } continue; }
                switch (cmd)
                {
                    case 'M':
                        cur = new Vector2(Next(), Next()); start = cur; p.MoveTo(P(cur.x, cur.y)); cmd = 'L'; break;
                    case 'L':
                        cur = new Vector2(Next(), Next()); p.LineTo(P(cur.x, cur.y)); break;
                    case 'H':
                        cur.x = Next(); p.LineTo(P(cur.x, cur.y)); break;
                    case 'V':
                        cur.y = Next(); p.LineTo(P(cur.x, cur.y)); break;
                    case 'C':
                        var c1 = new Vector2(Next(), Next());
                        var c2 = new Vector2(Next(), Next());
                        cur = new Vector2(Next(), Next());
                        p.BezierCurveTo(P(c1.x, c1.y), P(c2.x, c2.y), P(cur.x, cur.y));
                        break;
                    default:
                        i++; break; // unsupported command: skip number
                }
            }
        }

        static readonly Dictionary<string, List<string>> Cache = new Dictionary<string, List<string>>();

        static List<string> Tokenize(string d)
        {
            if (Cache.TryGetValue(d, out var list)) return list;
            list = new List<string>();
            var num = new System.Text.StringBuilder();
            void Flush() { if (num.Length > 0) { list.Add(num.ToString()); num.Clear(); } }
            foreach (var ch in d)
            {
                if (char.IsLetter(ch)) { Flush(); list.Add(ch.ToString()); }
                else if (ch == ' ' || ch == ',') Flush();
                else if (ch == '-' && num.Length > 0 && num[num.Length - 1] != 'e') { Flush(); num.Append(ch); }
                else num.Append(ch);
            }
            Flush();
            Cache[d] = list;
            return list;
        }

        public void Ellipse(Painter2D p, float cx, float cy, float rx, float ry)
        {
            const float k = 0.5522848f;
            p.BeginPath();
            p.MoveTo(P(cx + rx, cy));
            p.BezierCurveTo(P(cx + rx, cy + ry * k), P(cx + rx * k, cy + ry), P(cx, cy + ry));
            p.BezierCurveTo(P(cx - rx * k, cy + ry), P(cx - rx, cy + ry * k), P(cx - rx, cy));
            p.BezierCurveTo(P(cx - rx, cy - ry * k), P(cx - rx * k, cy - ry), P(cx, cy - ry));
            p.BezierCurveTo(P(cx + rx * k, cy - ry), P(cx + rx, cy - ry * k), P(cx + rx, cy));
            p.ClosePath();
        }

        public void Circle(Painter2D p, float cx, float cy, float r) => Ellipse(p, cx, cy, r, r);

        public void RoundRect(Painter2D p, float x, float y, float w, float h, float r)
        {
            p.BeginPath();
            p.MoveTo(P(x + r, y));
            p.LineTo(P(x + w - r, y));
            p.BezierCurveTo(P(x + w, y), P(x + w, y), P(x + w, y + r));
            p.LineTo(P(x + w, y + h - r));
            p.BezierCurveTo(P(x + w, y + h), P(x + w, y + h), P(x + w - r, y + h));
            p.LineTo(P(x + r, y + h));
            p.BezierCurveTo(P(x, y + h), P(x, y + h), P(x, y + h - r));
            p.LineTo(P(x, y + r));
            p.BezierCurveTo(P(x, y), P(x, y), P(x + r, y));
            p.ClosePath();
        }
    }

    public static class Art
    {
        static void FillStroke(Painter2D p, Color fill, Color stroke, float width)
        {
            p.fillColor = fill;
            p.Fill();
            if (width > 0)
            {
                p.strokeColor = stroke;
                p.lineWidth = width;
                p.lineJoin = LineJoin.Round;
                p.Stroke();
            }
        }

        static void StrokeOnly(Painter2D p, Color stroke, float width)
        {
            p.strokeColor = stroke;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.Stroke();
        }

        static Color Shade(Color c, float k) => Color.Lerp(c, new Color(0.42f, 0.36f, 0.34f, c.a), k);
        static Color Light(Color c, float k) => Color.Lerp(c, new Color(1f, 0.98f, 0.94f, c.a), k);
        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>
        /// Hen (viewBox 56×50), soft storybook shading: darker underside with a lighter body on top, a cream belly,
        /// filled wings, rosy cheeks, eye shine, a wattle and a soft shadow on the rafter. Wings rotate for flaps.
        /// </summary>
        public static void Hen(Painter2D p, Rect r, Theme t, Color body, float wingDeg)
        {
            var s = new Svg(r, 56, 50);
            var w = Mathf.Max(1f, (t.OutlineWidth + 0.5f) * s.Scale);
            // soft shadow where she sits
            s.Ellipse(p, 28, 47.5f, 15, 2.2f); FillStroke(p, Alpha(Color.black, 0.13f), t.Ink, 0);
            // body: shaded base + lighter body + belly
            s.Ellipse(p, 28, 31, 18, 15); FillStroke(p, Shade(body, 0.22f), t.Ink, 0);
            s.Ellipse(p, 27, 29.5f, 16.5f, 13); FillStroke(p, body, t.Ink, 0);
            s.Ellipse(p, 28, 35, 10, 8); FillStroke(p, Light(body, 0.55f), t.Ink, 0);
            s.Ellipse(p, 28, 31, 18, 15); FillStroke(p, Color.clear, t.Ink, w);
            // wings (filled, flap about their roots)
            var wing = Shade(body, 0.16f);
            s.Rotated(-wingDeg, 14f, 28f).Path(p, "M13 27C11 33 14 39 21 39C23 35 22 29 13 27Z"); FillStroke(p, wing, t.Ink, w * 0.8f);
            s.Rotated(wingDeg, 42f, 28f).Path(p, "M43 27C45 33 42 39 35 39C33 35 34 29 43 27Z"); FillStroke(p, wing, t.Ink, w * 0.8f);
            // head
            s.Circle(p, 28, 17, 10); FillStroke(p, Shade(body, 0.18f), t.Ink, 0);
            s.Circle(p, 27.3f, 16.2f, 8.8f); FillStroke(p, body, t.Ink, 0);
            s.Circle(p, 28, 17, 10); FillStroke(p, Color.clear, t.Ink, w);
            s.Path(p, "M24 7C24 4.5 26 3 28 5C30 3 32 4.5 32 7"); FillStroke(p, t.Comb, t.Ink, w * 0.8f);
            // cheeks
            s.Circle(p, 21.2f, 19.5f, 2.3f); FillStroke(p, Alpha(Theme.Hex("#FF8A80"), 0.45f), t.Ink, 0);
            s.Circle(p, 34.8f, 19.5f, 2.3f); FillStroke(p, Alpha(Theme.Hex("#FF8A80"), 0.45f), t.Ink, 0);
            // wattle + beak
            s.Path(p, "M28 21.5C26.6 23 26.8 25.6 28 26C29.2 25.6 29.4 23 28 21.5Z"); FillStroke(p, t.Comb, t.Ink, w * 0.6f);
            s.Path(p, "M25 18L28 22L31 18Z"); FillStroke(p, t.Beak, t.Ink, w * 0.8f);
            // eyes with shine
            s.Circle(p, 23.5f, 15.5f, 1.9f); FillStroke(p, t.Ink, t.Ink, 0);
            s.Circle(p, 32.5f, 15.5f, 1.9f); FillStroke(p, t.Ink, t.Ink, 0);
            s.Circle(p, 23f, 14.9f, 0.65f); FillStroke(p, Color.white, t.Ink, 0);
            s.Circle(p, 32f, 14.9f, 0.65f); FillStroke(p, Color.white, t.Ink, 0);
        }

        /// <summary>
        /// Egg (viewBox 36×44). Normal eggs are farm-white unless colour matters (colour mode), golden is
        /// yolk with a star, rotten is olive with a crack. Shape markers keep colour from being the only cue.
        /// </summary>
        public static void Egg(Painter2D p, Rect r, Theme t, EggKind kind, EggColor color, bool colourful, bool marker)
        {
            const string shape = "M18 3C10.5 3 4 16 4 27C4 35.8 10.2 41 18 41C25.8 41 32 35.8 32 27C32 16 25.5 3 18 3Z";
            var s = new Svg(r, 36, 44);
            var w = Mathf.Max(1f, (t.OutlineWidth + 0.5f) * s.Scale);
            var fill = kind == EggKind.Golden ? Theme.Golden : kind == EggKind.Rotten ? Theme.Rotten : colourful ? Theme.EggColorOf(color) : Theme.FarmEgg;
            // Soft round shading: darker shell, then two lighter, smaller copies nudged up-left (light from the top left).
            s.Path(p, shape); FillStroke(p, Shade(fill, kind == EggKind.Normal && !colourful ? 0.16f : 0.22f), t.Ink, 0);
            Inset(r, 0.93f, -0.02f, -0.02f).Path(p, shape); FillStroke(p, Shade(fill, 0.08f), t.Ink, 0);
            Inset(r, 0.82f, -0.05f, -0.05f).Path(p, shape); FillStroke(p, fill, t.Ink, 0);
            s.Path(p, shape); FillStroke(p, Color.clear, t.Ink, w);
            if (kind == EggKind.Rotten)
            {
                s.Path(p, "M13 20L18 24L14 29L20 33"); StrokeOnly(p, t.Ink, w * 0.8f);
                s.Circle(p, 24, 19, 2.2f); FillStroke(p, t.Ink, t.Ink, 0);
                s.Circle(p, 11, 31, 1.6f); FillStroke(p, Alpha(t.Ink, 0.6f), t.Ink, 0);
                return;
            }
            // highlight
            s.Path(p, "M11 18C12 13 14 9 16 8"); StrokeOnly(p, new Color(1, 1, 1, 0.85f), w * 1.2f);
            s.Circle(p, 10.5f, 22, 1.3f); FillStroke(p, new Color(1, 1, 1, 0.7f), t.Ink, 0);
            if (kind == EggKind.Golden)
            {
                Star(p, s, 18, 27, 7);
                p.fillColor = t.OnAccent;
                p.Fill();
                // shine glints
                Glint(p, s, 27, 11, 4.2f);
                Glint(p, s, 9, 33, 2.6f);
                return;
            }
            if (marker && colourful) Shape(p, s, (int)color, 18, 27, 6.5f, t.Ink);
        }

        /// <summary>The same viewBox drawn smaller (scale k) and nudged by (dx, dy) of the rect, for layered shading.</summary>
        static Svg Inset(Rect r, float k, float dx, float dy)
        {
            var w = r.width * k;
            var h = r.height * k;
            return new Svg(new Rect(r.x + (r.width - w) / 2 + r.width * dx, r.y + (r.height - h) / 2 + r.height * dy, w, h), 36, 44);
        }

        /// <summary>Four-point white twinkle.</summary>
        static void Glint(Painter2D p, Svg s, float cx, float cy, float size)
        {
            p.BeginPath();
            p.MoveTo(s.P(cx, cy - size));
            p.LineTo(s.P(cx + size * 0.25f, cy - size * 0.25f));
            p.LineTo(s.P(cx + size, cy));
            p.LineTo(s.P(cx + size * 0.25f, cy + size * 0.25f));
            p.LineTo(s.P(cx, cy + size));
            p.LineTo(s.P(cx - size * 0.25f, cy + size * 0.25f));
            p.LineTo(s.P(cx - size, cy));
            p.LineTo(s.P(cx - size * 0.25f, cy - size * 0.25f));
            p.ClosePath();
            p.fillColor = Color.white;
            p.Fill();
        }

        /// <summary>Shape marker per egg colour: 0 circle (blue), 1 star (red), 2 triangle (yellow), 3 square (green).</summary>
        public static void Shape(Painter2D p, Svg s, int kind, float cx, float cy, float size, Color c)
        {
            switch (kind)
            {
                case 0:
                    s.Circle(p, cx, cy, size * 0.75f);
                    break;
                case 1:
                    Star(p, s, cx, cy, size);
                    break;
                case 2:
                    p.BeginPath();
                    p.MoveTo(s.P(cx, cy - size));
                    p.LineTo(s.P(cx + size, cy + size * 0.8f));
                    p.LineTo(s.P(cx - size, cy + size * 0.8f));
                    p.ClosePath();
                    break;
                default:
                    var h = size * 0.7f;
                    p.BeginPath();
                    p.MoveTo(s.P(cx - h, cy - h));
                    p.LineTo(s.P(cx + h, cy - h));
                    p.LineTo(s.P(cx + h, cy + h));
                    p.LineTo(s.P(cx - h, cy + h));
                    p.ClosePath();
                    break;
            }
            p.fillColor = c;
            p.Fill();
        }

        static void Star(Painter2D p, Svg s, float cx, float cy, float r)
        {
            p.BeginPath();
            for (var i = 0; i < 10; i++)
            {
                var a = -Mathf.PI / 2 + i * Mathf.PI / 5;
                var rad = i % 2 == 0 ? r : r * 0.45f;
                var pt = s.P(cx + Mathf.Cos(a) * rad, cy + Mathf.Sin(a) * rad);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
        }

        /// <summary>
        /// Woven willow basket (viewBox 96×52): soft shadow on the grass, alternating woven rows with staggered
        /// stakes, a braided rim with a highlight.
        /// </summary>
        public static void Basket(Painter2D p, Rect r, Theme t)
        {
            var s = new Svg(r, 96, 52);
            var w = Mathf.Max(1f, (t.OutlineWidth + 0.5f) * s.Scale);
            const string body = "M10 14H86L76 46C74.8 48.5 72.2 50 69.4 50H26.6C23.8 50 21.2 48.5 20 46L10 14Z";
            s.Ellipse(p, 48, 50.5f, 36, 2); FillStroke(p, Alpha(Color.black, 0.14f), t.Ink, 0);
            s.Path(p, body); FillStroke(p, t.Wood, t.Ink, 0);
            // woven rows: alternate light/dark bands inside the tapered body
            float Left(float y) => 10 + (y - 14) * 10f / 32f;
            float Right(float y) => 86 - (y - 14) * 10f / 32f;
            var rows = new[] { 18f, 25f, 32f, 39f, 46f };
            for (var i = 0; i < rows.Length - 1; i++)
            {
                var y0 = rows[i];
                var y1 = rows[i + 1];
                p.BeginPath();
                p.MoveTo(s.P(Left(y0), y0)); p.LineTo(s.P(Right(y0), y0));
                p.LineTo(s.P(Right(y1), y1)); p.LineTo(s.P(Left(y1), y1));
                p.ClosePath();
                p.fillColor = i % 2 == 0 ? Light(t.Wood, 0.18f) : Shade(t.Wood, 0.12f);
                p.Fill();
                // staggered stakes peeking through the weave
                for (var x = 22f + (i % 2) * 6; x < 76; x += 12)
                {
                    if (x < Left(y1) + 2 || x > Right(y1) - 2) continue;
                    p.BeginPath(); p.MoveTo(s.P(x, y0 + 1.2f)); p.LineTo(s.P(x, y1 - 1.2f));
                    StrokeOnly(p, Alpha(t.WoodDark, 0.75f), w * 0.9f);
                }
            }
            s.Path(p, "M22 25H74M25 32H71M27 39H69"); StrokeOnly(p, Alpha(t.WoodDark, 0.55f), w * 0.6f);
            s.Path(p, body); FillStroke(p, Color.clear, t.Ink, w);
            // braided rim
            s.RoundRect(p, 4, 8, 88, 10, 5); FillStroke(p, t.Accent, t.Ink, 0);
            s.RoundRect(p, 6, 9, 84, 3.4f, 1.7f); FillStroke(p, Alpha(Color.white, 0.35f), t.Ink, 0);
            for (var x = 10f; x < 88; x += 7)
            {
                p.BeginPath(); p.MoveTo(s.P(x, 16.5f)); p.LineTo(s.P(x + 4, 9.5f));
                StrokeOnly(p, Alpha(Shade(t.Accent, 0.35f), 0.7f), w * 0.7f);
            }
            s.RoundRect(p, 4, 8, 88, 10, 5); FillStroke(p, Color.clear, t.Ink, w);
        }

        public static void CloudBig(Painter2D p, Rect r, Color c)
        {
            new Svg(r, 84, 36).Path(p, "M18 32H68C74.6274 32 80 26.6274 80 20C80 13.7976 75.2952 8.69524 69.2571 8.06526C66.6524 3.25714 61.5524 0 55.6667 0C47.7524 0 41.2286 5.88571 40.1714 13.5143C38.6857 12.5524 36.9143 12 35 12C29.4772 12 25 16.4772 25 22C25 22.3429 25.0171 22.6819 25.0514 23.0162C23.5143 22.3619 21.8238 22 20.0476 22C13.3939 22 8 27.3939 8 34");
            p.fillColor = c; p.Fill();
        }

        public static void CloudSmall(Painter2D p, Rect r, Color c)
        {
            new Svg(r, 68, 28).Path(p, "M12 26H56C61.5228 26 66 21.5228 66 16C66 10.6781 61.8429 6.32762 56.6095 6.01714C54.2286 2.39238 50.1238 0 45.4571 0C38.5524 0 32.8762 5.21905 32.0952 11.9238C30.8952 11.3333 29.5524 11 28.1333 11C23.1619 11 19.1333 15.0286 19.1333 20C19.1333 20.3429 19.1524 20.6819 19.1905 21.0152C17.9524 20.3695 16.5429 20 15.0476 20C10.0508 20 6 24.0508 6 29");
            p.fillColor = c; p.Fill();
        }

        public static void Heart(Painter2D p, Rect r, Color c)
        {
            var s = new Svg(r, 24, 24);
            s.Path(p, "M12 21C12 21 3 15 3 8.5C3 5.5 5.4 3 8.3 3C10 3 11.3 3.9 12 5C12.7 3.9 14 3 15.7 3C18.6 3 21 5.5 21 8.5C21 15 12 21 12 21Z");
            p.fillColor = c; p.Fill();
        }

        public static void PauseIcon(Painter2D p, Rect r, Color c)
        {
            var s = new Svg(r, 24, 24);
            s.RoundRect(p, 6, 5, 4, 14, 1); p.fillColor = c; p.Fill();
            s.RoundRect(p, 14, 5, 4, 14, 1); p.fillColor = c; p.Fill();
        }

        public static void PlayIcon(Painter2D p, Rect r, Color c)
        {
            new Svg(r, 24, 24).Path(p, "M8 5L19 12L8 19Z");
            p.fillColor = c; p.Fill();
        }

        public static void Bolt(Painter2D p, Rect r, Color c)
        {
            new Svg(r, 24, 24).Path(p, "M13 2L4 14H11L10 22L20 9H13L13 2Z");
            p.fillColor = c; p.Fill();
        }

        public static void Close(Painter2D p, Rect r, Color c)
        {
            new Svg(r, 24, 24).Path(p, "M6 6L18 18M18 6L6 18");
            StrokeOnly(p, c, Mathf.Max(2, r.width / 10));
        }

        public static void StarIcon(Painter2D p, Rect r, Color fill, Color ink)
        {
            var s = new Svg(r, 24, 24);
            Star(p, s, 12, 12.5f, 11);
            FillStroke(p, fill, ink, Mathf.Max(1.5f, r.width / 16));
        }

        public static void Feather(Painter2D p, Rect r, Color fill, Color ink)
        {
            var s = new Svg(r, 20, 40);
            s.Path(p, "M10 2C16 8 18 20 10 38C2 20 4 8 10 2Z");
            FillStroke(p, fill, ink, Mathf.Max(1, r.width / 14));
            s.Path(p, "M10 6V36"); StrokeOnly(p, ink, Mathf.Max(1, r.width / 18));
        }

        /// <summary>Dashed vertical line (lane divider).</summary>
        public static void DashedLine(Painter2D p, Vector2 from, Vector2 to, Color c, float width, float dash, float gapLen)
        {
            var len = Vector2.Distance(from, to);
            var dir = (to - from).normalized;
            p.strokeColor = c;
            p.lineWidth = width;
            p.lineCap = LineCap.Butt;
            for (float d = 0; d < len; d += dash + gapLen)
            {
                p.BeginPath();
                p.MoveTo(from + dir * d);
                p.LineTo(from + dir * Mathf.Min(len, d + dash));
                p.Stroke();
            }
        }
    }
}
