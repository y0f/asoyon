// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UnityEngine;

namespace Asoyon.Editor
{
    // Tools/demo/paint_atlas.py has the same table, in pixels of a 2048 atlas from the upper left.
    public static class AsoDemoAtlas
    {
        private const float Size = 2048f;

        public static readonly Rect Picture = At(0, 1024, 512, 512);
        public static readonly Rect Steel = At(512, 1024, 512, 512);
        public static readonly Rect Concrete = At(1024, 1024, 512, 512);
        public static readonly Rect Leaf = At(1536, 1024, 128, 512);
        public static readonly Rect Fabric = At(1792, 1024, 256, 256);
        public static readonly Rect White = At(2000, 1296, 32, 32);
        // White that glows in the dark.
        public static readonly Rect Phosphor = At(2000, 1392, 32, 32);
        public static readonly Rect Link = At(2, 1538, 876, 252);
        public static readonly Rect Code = At(880, 1536, 256, 256);
        public static readonly Rect Wool = At(1136, 1536, 256, 256);
        public static readonly Rect Wood = At(1392, 1536, 256, 512);
        // How much wood that picture shows, in metres across and along the grain.
        public const float WoodWide = 0.7f, WoodLong = 1.4f;
        // The end of a board, half a metre wide and an eighth high.
        public static readonly Rect EndGrain = At(1648, 1536, 256, 64);

        // Signs: white tubes with a halo in the alpha. The border keeps out the pictures beside them.
        public static readonly Rect Ramen = At(376, 1800, 496, 176);
        public static readonly Rect Bowl = At(888, 1800, 240, 240);
        public static readonly Rect Hotel = At(1912, 1576, 112, 432);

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
    }
}
