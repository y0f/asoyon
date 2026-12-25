// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.IO;
using System.Linq;
using UnityEngine;

namespace Asoyon.Editor
{
    // Tools/demo/paint_atlas.py has the same table, in pixels of a 2048 atlas from the upper left.
    public static class AsoDemoAtlas
    {
        private const float Size = 2048f;

        public static readonly Rect White = At(1552, 1424, 32, 32);
        public static readonly Rect Rug = At(0, 1024, 512, 512);
        public static readonly Rect Logo = At(512, 1024, 368, 384);
        public static readonly Rect Leaf = At(896, 1024, 128, 512);
        public static readonly Rect Blade = At(1024, 1024, 128, 512);
        public static readonly Rect Fabric = At(1152, 1024, 256, 256);
        public static readonly Rect Quilt = At(1408, 1024, 256, 256);
        public static readonly Rect Books = At(1152, 1280, 512, 128);
        public static readonly Rect Brush = At(1856, 1280, 192, 256);
        // White that glows in the dark.
        public static readonly Rect Phosphor = At(1296, 1424, 32, 32);
        public static readonly Rect Wave = At(512, 1408, 384, 128);
        public static readonly Rect Stripes = At(1600, 1408, 64, 128);

        public static readonly Rect Link = At(2, 1794, 508, 252);
        public static readonly Rect Code = At(1280, 1792, 256, 256);

        // Parts.png, painted by Tools/demo/paint_parts.py, in pixels of 4096. Surfaces and equipment: 1 - alpha is how much a pixel shines by itself.
        public static readonly Rect Picture = Part(0, 0, 1024, 1024);
        public static readonly Rect Metal = Part(1536, 0, 1024, 1024);
        public static readonly Rect Concrete = Part(2560, 0, 1024, 1024);
        public static readonly Rect Door = Part(3584, 0, 512, 1024);
        public static readonly Rect Grille = Part(2048, 1024, 512, 512);
        public static readonly Rect Fan = Part(2048, 1536, 512, 512);
        public static readonly Rect Patch = Part(3584, 1024, 512, 512);
        public static readonly Rect Meters = Part(3584, 1536, 512, 512);
        // These repeat from left to right.
        public static readonly Rect Cables = Part(2560, 1024, 1024, 256);
        public static readonly Rect Hazard = Part(2560, 1536, 1024, 128);
        public static readonly Rect Mesh = Part(2560, 1664, 1024, 384);
        // Signs and holograms: white tubes with a halo in the alpha.
        // The first row starts 24 pixels lower than it is painted, because the pictures above it are opaque and would shine in the smaller mip levels.
        public static readonly Rect Ramen = Part(0, 2072, 1024, 360);
        public static readonly Rect Noodles = Part(1024, 2072, 1024, 208);
        public static readonly Rect OpenLate = Part(2048, 2072, 1024, 208);
        public static readonly Rect Cinema = Part(3072, 2072, 1024, 208);
        public static readonly Rect Hotel = Part(0, 2432, 256, 896);
        public static readonly Rect Bar = Part(256, 2432, 256, 896);
        public static readonly Rect FloorSign = Part(512, 2688, 512, 640);
        public static readonly Rect Wordmark = Part(1024, 2304, 1024, 512);
        public static readonly Rect Globe = Part(2048, 2304, 1024, 1024);
        public static readonly Rect Koi = Part(3072, 2304, 1024, 1024);
        public static readonly Rect Dial = Part(1024, 3328, 768, 768);
        public static readonly Rect PressPlay = Part(3584, 3328, 512, 512);

        public static Rect Print(int number)
        {
            return number == 0 ? At(1664, 1024, 192, 256) : number == 1 ? At(1856, 1024, 192, 256) : At(1664, 1280, 192, 256);
        }

        // Pictures: 0 cup, 1 fish, 2 moon, 3 bowl, 4 note, 6 flower, 10 glass, 11 waves, 12 rings.
        public static Rect Sign(int number)
        {
            return At(number % 8 * 256 + 8, 1544 + number / 8 * 256, 240, 240);
        }

        // How high the books reach in each column of the picture, from 0 to 1.
        public static float[] Tops(Rect part)
        {
            Texture2D atlas = new Texture2D(2, 2);
            atlas.LoadImage(File.ReadAllBytes(AsoDemoBuilder.AtlasPath));
            float size = atlas.width;
            int left = Mathf.RoundToInt(part.x * size), wide = Mathf.RoundToInt(part.width * size), foot = Mathf.RoundToInt(part.y * size), high = Mathf.RoundToInt(part.height * size);
            Color[] pixels = atlas.GetPixels(left, foot, wide, high);
            Object.DestroyImmediate(atlas);
            return Enumerable.Range(0, wide).Select(x => (float)Enumerable.Range(0, high).LastOrDefault(y => pixels[y * wide + x].maxColorComponent > 0.22f) / high).ToArray();
        }

        // A part of a picture, in shares of its size from the lower left.
        public static Rect Inside(Rect picture, float x, float y, float width, float height)
        {
            return new Rect(picture.x + picture.width * x, picture.y + picture.height * y, picture.width * width, picture.height * height);
        }

        private static Rect At(float x, float y, float width, float height)
        {
            // Half a pixel inside, so that nothing of the neighbour shows.
            return new Rect((x + 0.5f) / Size, 1f - (y + height - 0.5f) / Size, (width - 1f) / Size, (height - 1f) / Size);
        }

        // The table of Parts.png counts in pixels of 4096. Two units to the right is the mark by which the shaders know it.
        private static Rect Part(float x, float y, float width, float height)
        {
            Rect part = At(x / 2f, y / 2f, width / 2f, height / 2f);
            part.x += 2f;
            return part;
        }
    }
}
