// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Asoyon.Editor
{
    // Derives the colours of the controls from the three a creator picks.
    public static class AsoPalette
    {
        // Minimum contrast ratios: Readable for text, Visible for icons and marks.
        public const float Readable = 4.5f;
        public const float Visible = 3f;

        private const float DarkBelow = 0.18f;
        private const float MaxSaturation = 0.5f;
        private const int ToneSteps = 400;
        private const int ReachSteps = 20;

        // The presets a creator starts from. The first is the default of AsoConfig.
        public static AsoTheme Black => new AsoTheme();
        public static AsoTheme Light => Theme(0x1c1c1c, 0xededed, 0x1c1c1c);
        public static AsoTheme Pink => Theme(0xff8fc0, 0x231829, 0xf5eaf2);
        public static AsoTheme Green => Theme(0x5fd6a0, 0x171a19, 0xeef3f0);

        public static Color[] Default()
        {
            return Derive(Black);
        }

        // The palettes a viewer chooses from, in the order of AsoColours.
        public static Color[] Choices(Color[] world)
        {
            return world.Concat(Derive(Black)).Concat(Derive(Light)).ToArray();
        }

        public static Color[] Derive(AsoTheme theme)
        {
            Color accent = Solid(theme.accent), panel = Solid(theme.background), text = Solid(theme.text);
            bool dark = Luminance(panel) < DarkBelow;
            Color key = Tone(dark ? 1.24f : 1.14f, 0.7f, panel, text, panel);
            Color sel = Tone(dark ? 1.75f : 1.40f, 0.7f, panel, text, panel);
            Color[] palette = new Color[AsoUI.PAL_COUNT];
            palette[AsoUI.PAL_PANEL] = panel;
            palette[AsoUI.PAL_KEY] = key;
            palette[AsoUI.PAL_SEL] = sel;
            palette[AsoUI.PAL_TRACK] = Tone(3.05f, 0.7f, panel, text, panel);
            palette[AsoUI.PAL_OFF] = Tone(4.55f, 0.5f, panel, text, key);
            palette[AsoUI.PAL_SOFT] = Tone(4.6f, 0.6f, panel, text, sel);
            palette[AsoUI.PAL_TEXT] = text;
            palette[AsoUI.PAL_ACCENT] = accent;
            palette[AsoUI.PAL_LIT] = Reach(accent, Readable, text, panel, sel);
            palette[AsoUI.PAL_INK] = Ink(accent);
            palette[AsoUI.PAL_WARN] = Reach(Hex(dark ? 0xffc27a : 0x7d4600), Readable, text, panel, sel);
            palette[AsoUI.PAL_LIVE] = Reach(Hex(dark ? 0xff5a4d : 0xc62a1f), Visible, text, panel, sel);
            return palette;
        }

        public static float Contrast(Color a, Color b)
        {
            float x = Luminance(a), y = Luminance(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        // One message per failed contrast check; empty when all pass.
        public static string[] Problems(Color[] palette)
        {
            List<string> problems = new List<string>();
            Check(problems, palette, "Text is hard to read. Move the text colour and the background further apart.", Readable, AsoUI.PAL_TEXT, AsoUI.PAL_PANEL, AsoUI.PAL_KEY, AsoUI.PAL_SEL);
            Check(problems, palette, "Small text is hard to read. Move the text colour and the background further apart.", Readable, AsoUI.PAL_SOFT, AsoUI.PAL_PANEL, AsoUI.PAL_KEY, AsoUI.PAL_SEL);
            Check(problems, palette, "The accent is hard to see on the background. Pick a lighter or darker accent.", Visible, AsoUI.PAL_ACCENT, AsoUI.PAL_PANEL);
            Check(problems, palette, "The icon on the play button is hard to see. Pick a lighter or darker accent.", Readable, AsoUI.PAL_INK, AsoUI.PAL_ACCENT);
            Check(problems, palette, "Warnings are hard to read. Pick a lighter or darker background.", Readable, AsoUI.PAL_WARN, AsoUI.PAL_PANEL, AsoUI.PAL_KEY, AsoUI.PAL_SEL);
            Check(problems, palette, "What cannot be used is hard to read. Move the text colour and the background further apart.", Readable, AsoUI.PAL_OFF, AsoUI.PAL_PANEL, AsoUI.PAL_KEY);
            Check(problems, palette, "Text on a warning is hard to read. Pick a lighter or darker background.", Readable, AsoUI.PAL_PANEL, AsoUI.PAL_WARN);
            return problems.ToArray();
        }

        public static bool Same(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b;
        }

        private static void Check(List<string> problems, Color[] palette, string message, float limit, int front, params int[] backs)
        {
            float worst = Worst(palette[front], backs.Select(back => palette[back]));
            if (worst < limit) problems.Add(message + " Contrast " + worst.ToString("0.0", CultureInfo.InvariantCulture) + ", needed " + limit.ToString("0.0", CultureInfo.InvariantCulture) + ".");
        }

        private static float Worst(Color front, IEnumerable<Color> backs)
        {
            return backs.Min(back => Contrast(front, back));
        }

        // The hue of the panel, moved towards the text until it stands out enough on every tone behind it.
        private static Color Tone(float want, float keep, Color panel, Color text, params Color[] on)
        {
            ToHsl(panel, out float hue, out float saturation, out float lightness);
            ToHsl(text, out _, out _, out float target);
            saturation = Mathf.Min(saturation, MaxSaturation) * keep;
            for (int step = 0; step <= ToneSteps; step++)
            {
                Color tone = Solid(FromHsl(hue, saturation, Mathf.Lerp(lightness, target, step / (float)ToneSteps)));
                if (Worst(tone, on) >= want) return tone;
            }
            return text;
        }

        // The colour itself, or as little of the text colour mixed in as it needs.
        private static Color Reach(Color color, float want, Color text, params Color[] on)
        {
            for (int step = 0; step <= ReachSteps; step++)
            {
                Color mixed = Mix(color, text, step / (float)ReachSteps);
                if (Worst(mixed, on) >= want) return mixed;
            }
            return text;
        }

        private static Color Ink(Color accent)
        {
            Color ink = Mix(accent, Color.black, 0.88f);
            if (Contrast(Color.white, accent) > Contrast(ink, accent)) ink = Color.white;
            if (Contrast(ink, accent) < Readable) ink = Mix(accent, Color.black, 0.94f);
            return Contrast(ink, accent) < Readable ? Color.black : ink;
        }

        private static AsoTheme Theme(int accent, int background, int text)
        {
            return new AsoTheme { accent = Hex(accent), background = Hex(background), text = Hex(text) };
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Solid(Color.Lerp(a, b, t));
        }

        // Contrast counts for the eight bits a graphic keeps.
        private static Color Solid(Color color)
        {
            color.a = 1f;
            return (Color32)color;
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
