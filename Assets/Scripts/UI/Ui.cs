using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace EggBasket.UI
{
    /// <summary>Small fluent helpers so screens can be built in code (no UXML to break without the editor).</summary>
    public static class Ui
    {
        static Font _display, _displayBold, _body, _bodyBold, _mono;
        public static Font Display => _display ??= Resources.Load<Font>("Fonts/Baloo2-ExtraBold");
        public static Font DisplayBold => _displayBold ??= Resources.Load<Font>("Fonts/Baloo2-Bold");
        public static Font Body => _body ??= Resources.Load<Font>("Fonts/PlusJakartaSans-Medium");
        public static Font BodyBold => _bodyBold ??= Resources.Load<Font>("Fonts/PlusJakartaSans-Bold");
        public static Font Mono => _mono ??= Resources.Load<Font>("Fonts/SpaceMono-Bold");

        /// <summary>Smallest text size (the mockup's label-sm).</summary>
        public const float MinText = 11f;

        public static T Font<T>(this T el, Font font) where T : VisualElement
        {
            if (font != null) el.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(font));
            return el;
        }

        public static Label Text(string text, float size, Color color, Font font = null, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var l = new Label(text);
            l.style.fontSize = Mathf.Max(MinText, size);
            l.style.color = color;
            l.style.unityTextAlign = align;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.Font(font ?? Body);
            return l;
        }

        public static VisualElement Box(string name = null)
        {
            var v = new VisualElement();
            if (name != null) v.name = name;
            return v;
        }

        public static T Row<T>(this T el, Justify justify = Justify.FlexStart, Align align = Align.Center) where T : VisualElement
        {
            el.style.flexDirection = FlexDirection.Row;
            el.style.justifyContent = justify;
            el.style.alignItems = align;
            return el;
        }

        public static T Column<T>(this T el, Justify justify = Justify.FlexStart, Align align = Align.Stretch) where T : VisualElement
        {
            el.style.flexDirection = FlexDirection.Column;
            el.style.justifyContent = justify;
            el.style.alignItems = align;
            return el;
        }

        public static T Grow<T>(this T el, float grow = 1) where T : VisualElement
        {
            el.style.flexGrow = grow;
            el.style.flexShrink = 1;
            return el;
        }

        public static T Pad<T>(this T el, float h, float v) where T : VisualElement
        {
            el.style.paddingLeft = el.style.paddingRight = h;
            el.style.paddingTop = el.style.paddingBottom = v;
            return el;
        }

        /// <summary>
        /// UI Toolkit has no CSS gap: space the children that are already added (call after adding them).
        /// Uses the inline flex-direction set by Row()/Column().
        /// </summary>
        public static T Gap<T>(this T el, float gap) where T : VisualElement
        {
            var horizontal = el.style.flexDirection.value == FlexDirection.Row;
            var i = 0;
            foreach (var child in el.Children())
            {
                if (horizontal) child.style.marginLeft = i == 0 ? 0 : gap;
                else child.style.marginTop = i == 0 ? 0 : gap;
                i++;
            }
            return el;
        }

        public static T Bg<T>(this T el, Color c) where T : VisualElement
        {
            el.style.backgroundColor = c;
            return el;
        }

        public static T Radius<T>(this T el, float r) where T : VisualElement
        {
            el.style.borderTopLeftRadius = el.style.borderTopRightRadius = el.style.borderBottomLeftRadius = el.style.borderBottomRightRadius = r;
            return el;
        }

        /// <summary>
        /// The mockup's 2 px ink outline. Its drop shadow is a faint 2 px offset (16 % ink), so "shadow" only
        /// makes the bottom edge 1 px heavier instead of a solid black slab.
        /// </summary>
        public static T Ink<T>(this T el, Color ink, float width = 2, bool shadow = true) where T : VisualElement
        {
            el.style.borderLeftWidth = el.style.borderRightWidth = el.style.borderTopWidth = width;
            el.style.borderBottomWidth = shadow ? width + 1 : width;
            el.style.borderLeftColor = el.style.borderRightColor = el.style.borderTopColor = ink;
            el.style.borderBottomColor = ink;
            return el;
        }

        public static T Absolute<T>(this T el, float? left = null, float? top = null, float? right = null, float? bottom = null) where T : VisualElement
        {
            el.style.position = Position.Absolute;
            if (left.HasValue) el.style.left = left.Value;
            if (top.HasValue) el.style.top = top.Value;
            if (right.HasValue) el.style.right = right.Value;
            if (bottom.HasValue) el.style.bottom = bottom.Value;
            return el;
        }

        public static T Fill<T>(this T el) where T : VisualElement
        {
            el.style.position = Position.Absolute;
            el.style.left = el.style.top = el.style.right = el.style.bottom = 0;
            return el;
        }

        public static T Size<T>(this T el, float? w, float? h) where T : VisualElement
        {
            if (w.HasValue) el.style.width = w.Value;
            if (h.HasValue) el.style.height = h.Value;
            return el;
        }

        public static T NoPick<T>(this T el) where T : VisualElement
        {
            el.pickingMode = PickingMode.Ignore;
            return el;
        }

        public static T Hidden<T>(this T el, bool hidden) where T : VisualElement
        {
            el.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;
            return el;
        }

        /// <summary>Accessible-ish tap target: a Button with no default styling, min 48×48.</summary>
        public static Button Tap(Action onClick, string accessibleName)
        {
            var b = new Button(onClick) { text = "" };
            b.name = accessibleName;
            b.tooltip = accessibleName;
            b.focusable = false;
            b.style.minWidth = 48;
            b.style.minHeight = 48;
            b.style.marginLeft = b.style.marginRight = b.style.marginTop = b.style.marginBottom = 0;
            b.style.paddingLeft = b.style.paddingRight = b.style.paddingTop = b.style.paddingBottom = 0;
            b.style.backgroundColor = Color.clear;
            b.style.borderLeftWidth = b.style.borderRightWidth = b.style.borderTopWidth = b.style.borderBottomWidth = 0;
            return b;
        }

        /// <summary>Big rounded button with label (BigButton in the RN app).</summary>
        public static Button BigButton(string label, Action onClick, Color bg, Color fg, Color ink, bool small = false)
        {
            var b = Tap(onClick, label);
            b.Bg(bg).Radius(small ? 10 : 14).Ink(ink);
            b.style.minHeight = small ? 46 : 56;
            b.style.justifyContent = Justify.Center;
            b.style.alignItems = Align.Center;
            b.Pad(16, 6);
            var l = Text(label, small ? 15 : 20, fg, small ? BodyBold : DisplayBold).NoPick();
            b.Add(l);
            return b;
        }
    }
}
