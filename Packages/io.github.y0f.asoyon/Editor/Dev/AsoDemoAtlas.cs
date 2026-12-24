// asoyon by y0f (jonathan)
using System.IO;
using System.Linq;
using UnityEngine;

namespace Asoyon.Editor
{
    // Where the pictures are in Atlas.png. Tools/demo/paint_atlas.py has the same table, in pixels of an atlas of 2048 from the upper left.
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
        public static readonly Rect Vent = At(1152, 1408, 128, 128);
        // White that glows in the dark.
        public static readonly Rect Phosphor = At(1296, 1424, 32, 32);
        public static readonly Rect Wave = At(512, 1408, 384, 128);
        public static readonly Rect Stripes = At(1600, 1408, 64, 128);

        public static readonly Rect Link = At(2, 1794, 508, 252);
        public static readonly Rect Code = At(1280, 1792, 256, 256);

        public static Rect Print(int number)
        {
            return number == 0 ? At(1664, 1024, 192, 256) : number == 1 ? At(1856, 1024, 192, 256) : At(1664, 1280, 192, 256);
        }

        // 0 cup, 1 fish, 2 moon, 3 bowl, 4 note, 6 flower, 10 glass, 11 waves, 12 rings.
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

        private static Rect At(float x, float y, float width, float height)
        {
            // Half a pixel inside, so that nothing of the neighbour shows.
            return new Rect((x + 0.5f) / Size, 1f - (y + height - 0.5f) / Size, (width - 1f) / Size, (height - 1f) / Size);
        }
    }
}
