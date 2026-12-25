// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Asoyon
{
    // The colours a viewer chooses for the panels, and painting with them.
    public static class AsoColours
    {
        public const int WORLD = 0;
        public const int DARK = 1;
        public const int LIGHT = 2;

        // Null for a choice that is not in palettes.
        public static Color[] Of(Color[] palettes, int choice)
        {
            int from = choice * AsoUI.PAL_COUNT;
            if (palettes == null || choice < 0 || from + AsoUI.PAL_COUNT > palettes.Length) return null;
            Color[] palette = new Color[AsoUI.PAL_COUNT];
            System.Array.Copy(palettes, from, palette, 0, palette.Length);
            return palette;
        }

        // Each graphic keeps its own transparency.
        public static void Paint(Graphic[] graphics, int[] tokens, Color[] palette)
        {
            if (graphics == null || tokens == null) return;
            for (int i = 0; i < graphics.Length; i++)
            {
                if (!Utilities.IsValid(graphics[i])) continue;
                Color colour = palette[tokens[i]];
                colour.a = graphics[i].color.a;
                graphics[i].color = colour;
            }
        }

        public static string Tag(Color colour)
        {
            int rgb = Channel(colour.r) << 16 | Channel(colour.g) << 8 | Channel(colour.b);
            return "<color=#" + AsoText.Hex8(rgb).Substring(2) + ">";
        }

        private static int Channel(float value)
        {
            return Mathf.RoundToInt(value * 255f);
        }
    }
}
