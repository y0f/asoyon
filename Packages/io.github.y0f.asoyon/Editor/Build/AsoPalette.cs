// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Asoyon.Editor
{
    // The sixteen colours of the controls, derived from the three a creator picks.
    public static class AsoPalette
    {
        // Of the contrast table: letters need the first, icons and marks the second.
        public const float Readable = 4.5f;
        public const float Visible = 3f;

        private const float NowTextTarget = 4.6f;
        private const float DarkBelow = 0.18f;
        private const float MaxSaturation = 0.5f;

        // Rounded by hand in the design, so the default theme uses them as they are and not as the rules give them.
        private static readonly Color32[] Defaults =
        {
            Hex(0x231829), Hex(0x291d30), Hex(0x3d2c47), Hex(0x50395d), Hex(0x442a40), Hex(0x160f19), Hex(0x7a5e89), Hex(0xf5eaf2),
            Hex(0xcabad2), Hex(0x957fa2), Hex(0xff8fc0), Hex(0xff8fc0), Hex(0xffb9d9), Hex(0x271722), Hex(0xffc27a), Hex(0xffcee5),
        };

        private static readonly Color Milk = Hex(0xfff4fb);

        public static Color[] Default()
        {
            Color[] palette = new Color[AsoUI.PAL_COUNT];
            for (int i = 0; i < palette.Length; i++) palette[i] = Defaults[i];
            return palette;
        }

        public static bool IsDark(Color background)
        {
            return Luminance(background) < DarkBelow;
        }

        public static Color[] Derive(Color accent, Color background, Color text)
        {
            accent.a = background.a = text.a = 1f;
            if (Same(accent, Defaults[AsoUI.PAL_ACCENT]) && Same(background, Defaults[AsoUI.PAL_PANEL]) && Same(text, Defaults[AsoUI.PAL_TEXT])) return Default();
            return Rules(accent, background, text);
        }

        public static Color[] Rules(Color accent, Color background, Color text)
        {
            bool dark = IsDark(background);
            Color[] palette = new Color[AsoUI.PAL_COUNT];
            palette[AsoUI.PAL_PANEL] = background;
            palette[AsoUI.PAL_TEXT] = text;
            palette[AsoUI.PAL_ACCENT] = accent;
            palette[AsoUI.PAL_PANE] = Toward(background, text, 0.03f, 0.92f);
            palette[AsoUI.PAL_KEY] = Toward(background, text, 0.12f, 0.92f);
            palette[AsoUI.PAL_SEL] = Toward(background, text, 0.205f, 0.92f);
            palette[AsoUI.PAL_TRACK] = Toward(background, text, 0.40f, 0.72f);
            palette[AsoUI.PAL_OFF] = Toward(background, text, 0.54f, 0.6f);
            palette[AsoUI.PAL_SOFT] = Toward(background, text, 0.80f, 0.8f);
            palette[AsoUI.PAL_NOW] = Mix(background, accent, 0.15f);
            palette[AsoUI.PAL_WELL] = dark ? Mix(background, Color.black, 0.38f) : Mix(background, Color.white, 0.55f);
            palette[AsoUI.PAL_NOWTEXT] = NowText(accent, text, palette[AsoUI.PAL_NOW]);
            palette[AsoUI.PAL_PALE] = dark ? Mix(accent, Milk, 0.42f) : Mix(accent, background, 0.72f);
            palette[AsoUI.PAL_INK] = Ink(accent, background);
            palette[AsoUI.PAL_WARN] = dark ? Hex(0xffc27a) : Hex(0x7d4600);
            palette[AsoUI.PAL_TRAIL] = Mix(accent, Milk, 0.62f);
            for (int i = 0; i < palette.Length; i++) palette[i] = (Color32)palette[i];
            return palette;
        }

        public static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        // One sentence for each kind of text or icon that fails a row of the contrast table; empty for a sound theme.
        public static string[] Problems(Color[] palette)
        {
            // Text on the add button is ink in a dark theme and the text colour in a light one.
            int onPale = IsDark(palette[AsoUI.PAL_PANEL]) ? AsoUI.PAL_INK : AsoUI.PAL_TEXT;
            List<string> problems = new List<string>();
            Check(problems, palette, "Text is hard to read. Move the text colour and the background further apart.", Readable, AsoUI.PAL_TEXT, AsoUI.PAL_PANEL, AsoUI.PAL_KEY, AsoUI.PAL_SEL);
            Check(problems, palette, "Small text is hard to read. Move the text colour and the background further apart.", Readable, AsoUI.PAL_SOFT, AsoUI.PAL_PANEL, AsoUI.PAL_PANE, AsoUI.PAL_WELL, AsoUI.PAL_KEY, AsoUI.PAL_NOW, AsoUI.PAL_SEL);
            Check(problems, palette, "The row that is playing is hard to read. Pick another accent.", Readable, AsoUI.PAL_NOWTEXT, AsoUI.PAL_NOW);
            Check(problems, palette, "The accent is hard to see on the background. Pick a lighter or darker accent.", Visible, AsoUI.PAL_ACCENT, AsoUI.PAL_PANEL, AsoUI.PAL_NOW, AsoUI.PAL_SEL);
            Check(problems, palette, "The icon on the play button is hard to see. Pick a lighter or darker accent.", Readable, AsoUI.PAL_INK, AsoUI.PAL_ACCENT);
            Check(problems, palette, "The add button is hard to read. Pick another accent.", Readable, onPale, AsoUI.PAL_PALE);
            Check(problems, palette, "Warnings are hard to read. Pick a lighter or darker background.", Readable, AsoUI.PAL_WARN, AsoUI.PAL_PANEL);
            Check(problems, palette, "Text on a warning is hard to read. Pick another accent.", Readable, AsoUI.PAL_INK, AsoUI.PAL_WARN);
            return problems.ToArray();
        }

        public static bool Same(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b;
        }

        private static void Check(List<string> problems, Color[] palette, string message, float limit, int front, params int[] backs)
        {
            float worst = float.MaxValue;
            foreach (int back in backs) worst = Mathf.Min(worst, Contrast(palette[front], palette[back]));
            if (worst < limit) problems.Add(message + " Contrast " + worst.ToString("0.0", CultureInfo.InvariantCulture) + ", needed " + limit.ToString("0.0", CultureInfo.InvariantCulture) + ".");
        }

        private static Color Toward(Color background, Color text, float amount, float keep)
        {
            ToHsl(background, out float hue, out float saturation, out float lightness);
            ToHsl(text, out _, out _, out float target);
            return FromHsl(hue, Mathf.Min(saturation, MaxSaturation) * keep, Mathf.Lerp(lightness, target, amount));
        }

        private static Color NowText(Color accent, Color text, Color now)
        {
            for (int step = 0; step < 20; step++)
            {
                Color candidate = Mix(accent, text, step * 0.05f);
                if (Contrast(candidate, now) >= NowTextTarget) return candidate;
            }
            return text;
        }

        private static Color Ink(Color accent, Color background)
        {
            Color ink = Mix(Mix(accent, Color.black, 0.84f), background, 0.30f);
            return Contrast(ink, accent) >= Contrast(Color.white, accent) ? ink : Color.white;
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.LerpUnclamped(a, b, t);
        }

        private static float Luminance(Color color)
        {
            return 0.2126f * Linear(color.r) + 0.7152f * Linear(color.g) + 0.0722f * Linear(color.b);
        }

        private static float Linear(float channel)
        {
            return channel <= 0.04045f ? channel / 12.92f : Mathf.Pow((channel + 0.055f) / 1.055f, 2.4f);
        }

        private static void ToHsl(Color color, out float hue, out float saturation, out float lightness)
        {
            float max = Mathf.Max(color.r, color.g, color.b), min = Mathf.Min(color.r, color.g, color.b), span = max - min;
            lightness = (max + min) / 2f;
            hue = 0f;
            saturation = span <= 0f ? 0f : span / (1f - Mathf.Abs(2f * lightness - 1f));
            if (span <= 0f) return;
            if (max == color.r) hue = Mathf.Repeat((color.g - color.b) / span, 6f);
            else if (max == color.g) hue = (color.b - color.r) / span + 2f;
            else hue = (color.r - color.g) / span + 4f;
        }

        private static Color FromHsl(float hue, float saturation, float lightness)
        {
            float chroma = (1f - Mathf.Abs(2f * lightness - 1f)) * saturation;
            float second = chroma * (1f - Mathf.Abs(Mathf.Repeat(hue, 2f) - 1f));
            float low = lightness - chroma / 2f;
            Color color = hue < 1f ? new Color(chroma, second, 0f)
                : hue < 2f ? new Color(second, chroma, 0f)
                : hue < 3f ? new Color(0f, chroma, second)
                : hue < 4f ? new Color(0f, second, chroma)
                : hue < 5f ? new Color(second, 0f, chroma)
                : new Color(chroma, 0f, second);
            return new Color(color.r + low, color.g + low, color.b + low, 1f);
        }

        private static Color32 Hex(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xff), (byte)(rgb & 0xff), 0xff);
        }
    }
}
