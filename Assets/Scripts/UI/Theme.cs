using EggBasket.Core;
using UnityEngine;

namespace EggBasket.UI
{
    /// <summary>
    /// Colour tokens. "Storybook" comes straight from the HUD mockup's tailwind config
    /// (D:\eb\docs\design\gameplay-hud.html); the others keep the same roles with accessible colours.
    /// </summary>
    public sealed class Theme
    {
        public Color SkyTop, SkyBottom;
        public Color Ink;                 // outlines / borders (#181C1C)
        public Color Surface, SurfaceLow; // cards
        public Color OnSurface, OnSurfaceVariant;
        public Color Primary, OnPrimary;  // teal #005C55
        public Color Accent, OnAccent;    // yolk #FEA619
        public Color Error, ErrorContainer, OnErrorContainer;
        public Color Meadow, MeadowDark, OnMeadow;
        public Color Wood, WoodDark;
        public Color LaneLine;
        public Color Cloud;
        public Color[] Hens;              // body colours of the 3 hens
        public Color Comb, Beak;
        public bool Scenery = true;       // clouds
        public bool AllowIdleMotion = true;
        public float OutlineWidth = 2f;

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static Theme For(ThemeName name)
        {
            switch (name)
            {
                case ThemeName.HighContrast: return HighContrast();
                case ThemeName.Calm: return Calm();
                case ThemeName.Dark: return Dark();
                default: return Storybook();
            }
        }

        static Theme Storybook() => new Theme
        {
            SkyTop = Hex("#D8EFFA"), SkyBottom = Hex("#F4F9FC"), Ink = Hex("#181C1C"),
            Surface = Hex("#FFFFFF"), SurfaceLow = Hex("#F1F4F3"), OnSurface = Hex("#181C1C"), OnSurfaceVariant = Hex("#3E4947"),
            Primary = Hex("#005C55"), OnPrimary = Hex("#FFFFFF"), Accent = Hex("#FEA619"), OnAccent = Hex("#684000"),
            Error = Hex("#BA1A1A"), ErrorContainer = Hex("#FFDAD6"), OnErrorContainer = Hex("#93000A"),
            Meadow = Hex("#4D8B55"), MeadowDark = Hex("#2E5E35"), OnMeadow = Hex("#FFFFFF"),
            Wood = Hex("#B87333"), WoodDark = Hex("#7C4A1D"), LaneLine = Hex("#BDC9C6"), Cloud = Hex("#FFFFFF"),
            Hens = new[] { Hex("#FFFFFF"), Hex("#FFEEDE"), Hex("#FFDBCE") }, Comb = Hex("#BA1A1A"), Beak = Hex("#FEA619"),
        };

        // Yellow on black, ≥ 7:1 everywhere; no clouds; thicker outlines; no idle motion.
        static Theme HighContrast() => new Theme
        {
            SkyTop = Hex("#000000"), SkyBottom = Hex("#000000"), Ink = Hex("#FFE600"),
            Surface = Hex("#000000"), SurfaceLow = Hex("#111111"), OnSurface = Hex("#FFE600"), OnSurfaceVariant = Hex("#FFFFFF"),
            Primary = Hex("#FFE600"), OnPrimary = Hex("#000000"), Accent = Hex("#FFFFFF"), OnAccent = Hex("#000000"),
            Error = Hex("#FF6B6B"), ErrorContainer = Hex("#000000"), OnErrorContainer = Hex("#FFE600"),
            Meadow = Hex("#000000"), MeadowDark = Hex("#000000"), OnMeadow = Hex("#FFE600"),
            Wood = Hex("#FFE600"), WoodDark = Hex("#000000"), LaneLine = Hex("#FFFFFF"), Cloud = Hex("#000000"),
            Hens = new[] { Hex("#FFFFFF"), Hex("#FFFFFF"), Hex("#FFFFFF") }, Comb = Hex("#FF4D4D"), Beak = Hex("#FFE600"),
            Scenery = false, AllowIdleMotion = false, OutlineWidth = 4f,
        };

        // Muted, soft colours for sensory-sensitive children; no idle motion.
        static Theme Calm() => new Theme
        {
            SkyTop = Hex("#E7EFEC"), SkyBottom = Hex("#F6F8F7"), Ink = Hex("#2F3A37"),
            Surface = Hex("#FFFFFF"), SurfaceLow = Hex("#EEF2F0"), OnSurface = Hex("#2F3A37"), OnSurfaceVariant = Hex("#4F5D59"),
            Primary = Hex("#3F6F68"), OnPrimary = Hex("#FFFFFF"), Accent = Hex("#E9C893"), OnAccent = Hex("#4A3A1C"),
            Error = Hex("#9C4A4A"), ErrorContainer = Hex("#F3E1E1"), OnErrorContainer = Hex("#5A2626"),
            Meadow = Hex("#9DBF9E"), MeadowDark = Hex("#5F8A63"), OnMeadow = Hex("#FFFFFF"),
            Wood = Hex("#C4A484"), WoodDark = Hex("#8A6C4E"), LaneLine = Hex("#CBD5D2"), Cloud = Hex("#FFFFFF"),
            Hens = new[] { Hex("#FFFFFF"), Hex("#F7EFE6"), Hex("#F3E6E0") }, Comb = Hex("#C86B6B"), Beak = Hex("#E9C893"),
            AllowIdleMotion = false,
        };

        static Theme Dark() => new Theme
        {
            SkyTop = Hex("#101414"), SkyBottom = Hex("#1C2020"), Ink = Hex("#E0E3E1"),
            Surface = Hex("#262B2A"), SurfaceLow = Hex("#1C2020"), OnSurface = Hex("#E0E3E1"), OnSurfaceVariant = Hex("#BDC9C6"),
            Primary = Hex("#80D5CB"), OnPrimary = Hex("#003733"), Accent = Hex("#EE9800"), OnAccent = Hex("#2A1800"),
            Error = Hex("#FFB4AB"), ErrorContainer = Hex("#93000A"), OnErrorContainer = Hex("#FFDAD6"),
            Meadow = Hex("#2E5E35"), MeadowDark = Hex("#1E3B22"), OnMeadow = Hex("#E0E3E1"),
            Wood = Hex("#9C5F2B"), WoodDark = Hex("#5A3415"), LaneLine = Hex("#3E4947"), Cloud = Hex("#3A4040"),
            Hens = new[] { Hex("#ECEFEE"), Hex("#F0E2D2"), Hex("#EBCFC4") }, Comb = Hex("#E05555"), Beak = Hex("#EE9800"),
        };

        public static Color EggColorOf(EggColor c)
        {
            switch (c)
            {
                case EggColor.Blue: return Hex("#339AF0");
                case EggColor.Red: return Hex("#F03E3E");
                case EggColor.Yellow: return Hex("#FCC419");
                default: return Hex("#40C057");
            }
        }

        public static readonly Color Golden = Hex("#FEA619");
        public static readonly Color Rotten = Hex("#657B3A");
        public static readonly Color FarmEgg = Hex("#FFFFFF");
    }
}
