// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Asoyon.Editor
{
    // The lounge high above the city: a sofa before the screen, a bar with a second screen, a window from wall to wall.
    // Solid shapes have a place in the light map. Props are small or fine and get their light in their vertices.
    public sealed class AsoDemoRoom
    {
        // Half the width, the height and half the depth of the room.
        public const float X = 4.2f;
        public const float Y = 3.7f;
        public const float Z = 3.6f;

        // The opening of the window.
        public const float GlassLow = 0.16f;
        public const float GlassHigh = 3.32f;
        public const float GlassSide = 3.3f;

        public static readonly Vector2 Screen = new Vector2(4.2f, 2.3625f);
        public static readonly Vector3 ScreenSpot = new Vector3(0f, 2.29f, 3.5f);
        public static readonly Vector2 Second = new Vector2(1.76f, 0.99f);
        public static readonly Vector3 SecondSpot = new Vector3(X - 0.07f, 1.92f, 0.7f);

        public readonly AsoDemoMesh Solid = new AsoDemoMesh();
        public readonly AsoDemoMesh Floor = new AsoDemoMesh();
        public readonly AsoDemoMesh Props = new AsoDemoMesh();
        // The sign at the door says where the source is.
        public static readonly Vector3 LinkSpot = new Vector3(3.42f, 1.62f, -Z + 0.03f);
        public static readonly Vector2 Link = new Vector2(0.76f, 0.38f);
        public static readonly Vector3 LampSpot = new Vector3(-0.14f, 0.472f, 0.74f);

        public readonly AsoDemoMesh Tubes = new AsoDemoMesh();
        public readonly AsoDemoMesh Halos;
        public readonly AsoDemoMesh Glass = new AsoDemoMesh();

        private readonly Random random = new Random(5);

        // Few colours, each with one task.
        private static readonly Color32 Wall = AsoDemoMesh.Paint(0x6e5f94, 0.06f);
        private static readonly Color32 Deep = AsoDemoMesh.Paint(0x43335a, 0.10f);
        private static readonly Color32 Black = AsoDemoMesh.Paint(0x2a1f38, 0.22f);
        private static readonly Color32 Metal = AsoDemoMesh.Paint(0x8a7aa4, 0.35f);
        private static readonly Color32 Timber = AsoDemoMesh.Paint(0x8a5a5c, 0.12f);
        private static readonly Color32 Velvet = AsoDemoMesh.Paint(0x5f6cae, 0.02f);
        private static readonly Color32 Rose = AsoDemoMesh.Paint(0xe58ab4, 0.03f);
        private static readonly Color32 Cream = AsoDemoMesh.Paint(0xf0dcd8, 0.12f);
        private static readonly Color32 Amber = AsoDemoMesh.Paint(0xe9a266, 0.05f);
        private static readonly Color32 Teal = AsoDemoMesh.Paint(0x4f97a4, 0.20f);
        private static readonly Color32 White = AsoDemoMesh.Paint(0xffffff, 0.04f);
        private static readonly Color32 LeafGreen = AsoDemoMesh.Paint(0xc4ffcf, 0.10f);

        // Alpha is the light they give in the bake.
        private static readonly Color32 PinkTube = AsoDemoMesh.Paint(0xff7ab8, 1f);
        private static readonly Color32 VioletTube = AsoDemoMesh.Paint(0xb28bff, 0.8f);
        private static readonly Color32 CyanTube = AsoDemoMesh.Paint(0x7fe3f2, 0.8f);
        private static readonly Color32 WarmTube = AsoDemoMesh.Paint(0xffc48c, 1f);

        public AsoDemoRoom(AsoDemoMesh halos)
        {
            Halos = halos;
            Shell();
            Ceiling();
            Stars();
            WindowWall();
            ScreenWall();
            Sofa();
            Table();
            WindowSeat();
            Bar();
            Shelves();
            BackWall();
            Plants();
        }

        private void Shell()
        {
            Floor.Panel(new Vector3(-X, 0f, -Z), new Vector3(-X, 0f, Z), new Vector3(X, 0f, Z), new Vector3(X, 0f, -Z), AsoDemoMesh.Paint(0x3c2d50, 0.85f));
            Solid.Skin = AsoDemoAtlas.Brush;
            Solid.Box(new Vector3(X + 0.05f, Y / 2f, 0f), new Vector3(0.1f, Y, 2f * Z), Wall, "rudbf");
            Solid.Box(new Vector3(0f, Y / 2f, -Z - 0.05f), new Vector3(2f * X, Y, 0.1f), Wall, "fudlr");
            Solid.Box(new Vector3(0f, Y / 2f, Z + 0.05f), new Vector3(2f * X, Y, 0.1f), Deep, "budlr");
            // Nothing outside may light the room through a wall.
            Solid.Box(new Vector3(0f, Y + 0.05f, 0f), new Vector3(2f * X, 0.1f, 2f * Z), AsoDemoMesh.Shade(Deep, 0.9f), "ulrfb");
            Solid.Skin = AsoDemoAtlas.White;
            Solid.Box(new Vector3(X - 0.02f, 0.06f, 0f), new Vector3(0.04f, 0.12f, 2f * Z), Black, "drbf");
            Solid.Box(new Vector3(0f, 0.06f, -Z + 0.02f), new Vector3(2f * X, 0.12f, 0.04f), Black, "dflr");
        }

        // A lower frame around a raised middle, with the light tubes on its inner edge.
        private void Ceiling()
        {
            const float Low = 3.44f, Left = -3.55f, Right = 2.75f, Back = -2.75f, Front = 3.2f;
            float mid = (Low + Y) / 2f, tall = Y - Low;
            Solid.Skin = AsoDemoAtlas.Brush;
            Solid.Box(new Vector3((-X + Left) / 2f, mid, 0f), new Vector3(Left + X, tall, 2f * Z), Deep, "ulfb");
            Solid.Box(new Vector3((X + Right) / 2f, mid, 0f), new Vector3(X - Right, tall, 2f * Z), Deep, "urfb");
            Solid.Box(new Vector3((Left + Right) / 2f, mid, (-Z + Back) / 2f), new Vector3(Right - Left, tall, Back + Z), Deep, "uflr");
            Solid.Skin = AsoDemoAtlas.White;
            // Two beams across the raised part give the eye a measure.
            foreach (float z in new[] { -0.75f, 1.25f }) Solid.Box(new Vector3((Left + Right) / 2f, Y - 0.05f, z), new Vector3(Right - Left, 0.1f, 0.16f), Black, "ulr");

            Tube(new Vector3(Left + 0.025f, Low + 0.05f, (Back + Front) / 2f), new Vector3(0.03f, 0.03f, Front - Back), PinkTube);
            Tube(new Vector3((Left + Right) / 2f, Low + 0.05f, Back + 0.025f), new Vector3(Right - Left, 0.03f, 0.03f), PinkTube);
            Tube(new Vector3(Right - 0.025f, Low + 0.05f, (Back + Front) / 2f), new Vector3(0.03f, 0.03f, Front - Back), VioletTube);

            // The duct over the bar, with its rings and the vent.
            Vector3 duct = new Vector3(3.62f, 3.2f, 0f);
            Solid.Tube(new[] { duct + Vector3.back * Z, duct + Vector3.forward * Z }, 0.17f, Metal, 14);
            for (float z = -3f; z < Z; z += 1.2f) Solid.Tube(new[] { duct + Vector3.forward * (z - 0.03f), duct + Vector3.forward * (z + 0.03f) }, 0.19f, Black, 14);
            Props.Skin = AsoDemoAtlas.Stripes;
            foreach (float x in new[] { 3.95f, 4.02f, 4.09f }) Props.Tube(AsoDemoMesh.Hang(new Vector3(x, 3.3f, -Z), new Vector3(x, 3.3f, -0.6f), 0.05f).Concat(AsoDemoMesh.Hang(new Vector3(x, 3.3f, -0.6f), new Vector3(x, 3.3f, Z), 0.07f)).ToArray(), 0.02f, x > 4f ? Black : Rose, 5);
            Props.Skin = AsoDemoAtlas.White;
            Solid.Card(new Vector3(3.05f, Low - 0.004f, -1.9f), Quaternion.Euler(-90f, 0f, 0f), new Vector2(0.44f, 0.44f), AsoDemoAtlas.Vent, Metal);
            Solid.Card(new Vector3(-2.2f, Low - 0.004f, -3.15f), Quaternion.Euler(-90f, 0f, 0f), new Vector2(0.44f, 0.44f), AsoDemoAtlas.Vent, Metal);
        }

        // A star chart on the ceiling in paint that glows in the dark: a cat that reaches for a fish, and small stars around them.
        // One reads it from the sofa and from the door, with the screen ahead.
        private void Stars()
        {
            const float High = Y - 0.004f;
            Vector3 At(Vector2 spot) { return new Vector3(spot.x * 1.08f - 0.35f, High, 0.27f - spot.y * 1.12f); }
            void Star(Vector3 spot, float size, float strength)
            {
                Halos.Phosphor(spot, Vector3.right * size, Vector3.forward * size, 0.35f * strength);
                Halos.Phosphor(spot, Vector3.right * size * 0.9f, Vector3.forward * size * 0.13f, strength);
                Halos.Phosphor(spot, Vector3.right * size * 0.13f, Vector3.forward * size * 0.9f, strength);
            }
            Vector2[] cat =
            {
                new Vector2(-2.62f, 0.60f), new Vector2(-2.50f, 0.16f), new Vector2(-2.02f, 0.10f), new Vector2(-1.30f, -0.06f), new Vector2(-0.72f, 0.16f), new Vector2(-0.56f, 0.56f), new Vector2(-0.34f, 0.40f), new Vector2(-0.10f, 0.55f),
                new Vector2(0.02f, 0.16f), new Vector2(-0.24f, -0.04f), new Vector2(0.26f, -0.16f), new Vector2(0.66f, 0.10f),
            };
            Vector2[] legs = { new Vector2(-2.02f, 0.10f), new Vector2(-2.16f, -0.28f), new Vector2(-1.94f, -0.62f), new Vector2(-1.66f, -0.62f) };
            Vector2[] paw = { new Vector2(-0.24f, -0.04f), new Vector2(-0.56f, -0.30f), new Vector2(-0.44f, -0.64f), new Vector2(-0.20f, -0.64f) };
            Vector2[] fish = { new Vector2(1.22f, 0.24f), new Vector2(1.66f, 0.48f), new Vector2(2.10f, 0.24f), new Vector2(2.46f, 0.48f), new Vector2(2.46f, 0.00f), new Vector2(2.10f, 0.24f), new Vector2(1.66f, 0.00f), new Vector2(1.22f, 0.24f) };
            HashSet<Vector2> drawn = new HashSet<Vector2>();
            foreach (Vector2[] figure in new[] { cat, legs, paw, fish })
            {
                for (int i = 0; i < figure.Length; i++)
                {
                    // Every second star is a big one, as in the sky no two neighbours are alike.
                    if (drawn.Add(figure[i])) Star(At(figure[i]), drawn.Count % 2 == 0 ? 0.075f : 0.105f, 0.95f);
                    if (i == 0) continue;
                    Vector3 from = At(figure[i - 1]), to = At(figure[i]), along = to - from;
                    Halos.Phosphor((from + to) / 2f, along * 0.5f, Vector3.Cross(Vector3.up, along.normalized) * 0.011f, 0.42f);
                }
            }
            // The eye of the fish, and the stars between the other beams.
            Star(At(new Vector2(1.46f, 0.27f)), 0.05f, 0.9f);
            for (int i = 0; i < 46; i++)
            {
                // A row that never clumps, unlike chance.
                float x = Mathf.Repeat(i * 0.754878f, 1f), z = Mathf.Repeat(i * 0.569840f, 1f);
                Star(new Vector3(-3.3f + x * 5.8f, High, i % 2 == 0 ? 1.5f + z * 1.5f : -2.55f + z * 1.55f), 0.026f + 0.03f * Mathf.Repeat(i * 0.618f, 1f), 0.6f);
            }
        }

        private void Tube(Vector3 center, Vector3 size, Color32 colour)
        {
            Tubes.Box(center, size, colour);
        }

        private void WindowWall()
        {
            const float Deepness = 0.24f;
            float x = -X - Deepness / 2f + 0.02f;
            Solid.Skin = AsoDemoAtlas.Brush;
            Solid.Box(new Vector3(x, GlassLow / 2f, 0f), new Vector3(Deepness, GlassLow, 2f * Z), Deep, "dlfb");
            Solid.Box(new Vector3(x, (GlassHigh + Y) / 2f, 0f), new Vector3(Deepness, Y - GlassHigh, 2f * Z), Deep, "ulfb");
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(x, (GlassLow + GlassHigh) / 2f, side * (GlassSide + Z) / 2f), new Vector3(Deepness, GlassHigh - GlassLow, Z - GlassSide), Deep, side < 0 ? "udlf" : "udlb");
            Solid.Skin = AsoDemoAtlas.White;
            // The frame: dark metal, narrow, two posts.
            foreach (float z in new[] { -1.12f, 1.12f }) Solid.Box(new Vector3(-X - 0.10f, (GlassLow + GlassHigh) / 2f, z), new Vector3(0.14f, GlassHigh - GlassLow, 0.07f), Black, "ud");
            foreach (float y in new[] { GlassLow + 0.03f, GlassHigh - 0.03f }) Solid.Box(new Vector3(-X - 0.10f, y, 0f), new Vector3(0.12f, 0.06f, 2f * GlassSide), Black, "lfb");
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(-X - 0.10f, (GlassLow + GlassHigh) / 2f, side * (GlassSide - 0.03f)), new Vector3(0.12f, GlassHigh - GlassLow, 0.06f), Black, "udl");
            // A thin line of light around the opening, dim enough to look past.
            Color32 line = AsoDemoMesh.Paint(0xd6608f, 0.25f);
            foreach (int side in new[] { -1, 1 }) Tube(new Vector3(-X + 0.026f, (GlassLow + GlassHigh) / 2f, side * (GlassSide + 0.05f)), new Vector3(0.012f, GlassHigh - GlassLow + 0.1f, 0.014f), line);
            Tube(new Vector3(-X + 0.026f, GlassHigh + 0.05f, 0f), new Vector3(0.012f, 0.014f, 2f * GlassSide + 0.1f), line);
            Glass.Panel(new Vector3(-X - 0.1f, GlassLow, -GlassSide), new Vector3(-X - 0.1f, GlassHigh, -GlassSide), new Vector3(-X - 0.1f, GlassHigh, GlassSide), new Vector3(-X - 0.1f, GlassLow, GlassSide), White);
        }

        // Dark and quiet. What is on the wall beside the screen stays behind the panels of the player.
        private void ScreenWall()
        {
            Solid.Box(new Vector3(0f, ScreenSpot.y, Z - 0.03f), new Vector3(Screen.x + 0.12f, Screen.y + 0.12f, 0.06f), Black, "b");
            foreach (int side in new[] { -1, 1 })
            {
                // Slats that take the echo out of the room, wide enough not to flicker from the sofa.
                for (int i = 0; i < 6; i++) Solid.Box(new Vector3(side * (2.38f + i * 0.24f), 1.75f, Z - 0.02f), new Vector3(0.17f, 3.1f, 0.04f), Wall, "b");
                for (int i = 0; i < 3; i++) Solid.Box(new Vector3(side * 3.93f, 0.6f + i * 1.13f, Z - 0.02f), new Vector3(0.44f, 1.08f, 0.04f), Deep, "b");
                // A loudspeaker: a dark column with round cones. In the other corner stands the big plant.
                if (side < 0) continue;
                Vector3 foot = new Vector3(side * 3.9f, 0f, 3.36f);
                Solid.Box(foot + Vector3.up * 0.85f, new Vector3(0.3f, 1.62f, 0.32f), Black, "d");
                Solid.Box(foot + Vector3.up * 0.02f, new Vector3(0.38f, 0.04f, 0.4f), Metal, "d");
                foreach ((float height, float radius) in new[] { (0.42f, 0.115f), (0.74f, 0.115f), (1.06f, 0.08f), (1.32f, 0.045f) })
                {
                    Props.Ring(foot + new Vector3(0f, height, -0.162f), radius, 0.008f, height == 0.74f ? Rose : Metal, 20);
                    Props.Place = Matrix4x4.TRS(foot + new Vector3(0f, height, -0.163f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one);
                    Props.Lathe(Vector3.zero, Deep, 18, new Vector2(radius, 0f), new Vector2(radius * 0.42f, -0.02f), new Vector2(radius * 0.42f, -0.02f), new Vector2(radius * 0.3f, 0.004f), new Vector2(0f, 0.012f));
                    Props.Place = Matrix4x4.identity;
                }
            }
        }

        private void Sofa()
        {
            Color32 seat = Velvet, frame = AsoDemoMesh.Shade(Velvet, 0.72f);
            Solid.Box(new Vector3(0f, 0.1f, -0.98f), new Vector3(3.0f, 0.05f, 0.8f), Black, "d");
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Solid.Box(new Vector3(a * 1.5f, 0.05f, -0.98f + b * 0.34f), new Vector3(0.05f, 0.1f, 0.05f), Metal, "ud");
            Solid.Skin = AsoDemoAtlas.Fabric;
            Solid.Soft(new Vector3(0f, 0.23f, -0.96f), new Vector3(3.42f, 0.22f, 1.0f), 0.07f, frame);
            for (int i = -1; i <= 1; i++)
            {
                Solid.Soft(new Vector3(i * 0.97f, 0.42f, -0.86f), new Vector3(0.96f, 0.2f, 0.84f), 0.085f, seat);
                Solid.Place = Matrix4x4.TRS(new Vector3(i * 0.97f, 0.72f, -1.28f), Quaternion.Euler(-11f, 0f, 0f), Vector3.one);
                Solid.Soft(Vector3.zero, new Vector3(0.95f, 0.5f, 0.24f), 0.1f, seat);
                Solid.Place = Matrix4x4.identity;
            }
            foreach (int side in new[] { -1, 1 }) Solid.Soft(new Vector3(side * 1.62f, 0.42f, -0.96f), new Vector3(0.28f, 0.46f, 1.02f), 0.12f, seat);
            Solid.Soft(new Vector3(0f, 0.5f, -1.44f), new Vector3(3.3f, 0.52f, 0.12f), 0.055f, frame);
            // A throw over the right arm.
            Solid.Soft(new Vector3(1.62f, 0.5f, -0.86f), new Vector3(0.33f, 0.36f, 0.46f), 0.13f, AsoDemoMesh.Shade(Cream, 0.95f));
            Solid.Skin = AsoDemoAtlas.White;

            Cushion(new Vector3(-1.2f, 0.73f, -1.02f), new Vector3(-20f, 20f, 6f), 0.46f, AsoDemoAtlas.Logo, White);
            Cushion(new Vector3(-0.8f, 0.69f, -1.0f), new Vector3(-24f, -8f, -8f), 0.4f, AsoDemoAtlas.Quilt, White);
            Cushion(new Vector3(1.14f, 0.71f, -1.03f), new Vector3(-20f, -20f, 7f), 0.44f, AsoDemoAtlas.Fabric, Amber);
        }

        private void Cushion(Vector3 spot, Vector3 turn, float size, Rect picture, Color32 colour)
        {
            Props.Skin = picture;
            // The front of a cushion is its +z here, so that a picture on it is not mirrored.
            Props.Place = Matrix4x4.TRS(spot, Quaternion.Euler(turn), new Vector3(-1f, 1f, 1f));
            Props.Soft(Vector3.zero, new Vector3(size, size, size * 0.4f), size * 0.3f, colour, true);
            Props.Place = Matrix4x4.identity;
            Props.Skin = AsoDemoAtlas.White;
        }

        private void Table()
        {
            Solid.Skin = AsoDemoAtlas.Rug;
            Vector3 a = new Vector3(-1.75f, 0.014f, -0.72f), b = new Vector3(-1.75f, 0.014f, 1.78f), c = new Vector3(1.75f, 0.014f, 1.78f), d = new Vector3(1.75f, 0.014f, -0.72f);
            Solid.Panel(a, b, c, d, White);
            Solid.Skin = AsoDemoAtlas.White;
            foreach ((Vector3 from, Vector3 to) in new[] { (a, b), (b, c), (c, d) }) Solid.Panel(to + Vector3.down * 0.014f, to, from, from + Vector3.down * 0.014f, Rose);

            Vector3 table = new Vector3(0f, 0f, 0.5f);
            Color32 top = AsoDemoMesh.Paint(0x35274a, 0.75f);
            Solid.Lathe(table, top, 36, new Vector2(0f, 0.355f), new Vector2(0.54f, 0.355f), new Vector2(0.54f, 0.355f), new Vector2(0.55f, 0.365f), new Vector2(0.55f, 0.38f), new Vector2(0.54f, 0.39f), new Vector2(0.54f, 0.39f), new Vector2(0f, 0.39f));
            Solid.Lathe(table, Metal, 20, new Vector2(0.26f, 0.014f), new Vector2(0.25f, 0.035f), new Vector2(0.045f, 0.06f), new Vector2(0.045f, 0.355f));
            Mug(table + new Vector3(-0.24f, 0.39f, -0.12f), Rose);
            Mug(table + new Vector3(0.05f, 0.39f, -0.25f), Cream);
            // Two books, and a small lamp like a moon.
            Props.Place = Matrix4x4.TRS(table + new Vector3(0.26f, 0.39f, 0.1f), Quaternion.Euler(0f, 24f, 0f), Vector3.one);
            Props.Box(new Vector3(0f, 0.018f, 0f), new Vector3(0.2f, 0.036f, 0.27f), Teal, "d");
            Props.Box(new Vector3(0.01f, 0.05f, 0.01f), new Vector3(0.17f, 0.028f, 0.23f), Rose, "d");
            Props.Place = Matrix4x4.identity;
            Lamp();
        }

        private void Mug(Vector3 foot, Color32 colour)
        {
            Props.Lathe(foot, colour, 14, new Vector2(0.032f, 0f), new Vector2(0.04f, 0.012f), new Vector2(0.04f, 0.09f), new Vector2(0.034f, 0.09f), new Vector2(0.033f, 0.072f));
            Props.Lathe(foot, AsoDemoMesh.Paint(0x5a2c34, 0.5f), 14, new Vector2(0.034f, 0.074f), new Vector2(0f, 0.074f));
            Props.Tube(Enumerable.Range(0, 6).Select(i => foot + new Vector3(0.038f + 0.028f * Mathf.Sin(i * Mathf.PI / 5f), 0.047f + 0.026f * Mathf.Cos(i * Mathf.PI / 5f), 0f)).ToArray(), 0.006f, colour, 5);
        }

        // The light switch of the room: a small moon on the table. Switched off it glows on, so that one finds it.
        private void Lamp()
        {
            Props.Lathe(LampSpot + Vector3.down * 0.082f, Metal, 24, new Vector2(0.048f, 0f), new Vector2(0.043f, 0.02f), new Vector2(0f, 0.022f));
            Tubes.Skin = AsoDemoAtlas.Phosphor;
            Tubes.Ball(LampSpot, new Vector2(0.067f, 0.067f), WarmTube, 28, 16);
            Tubes.Skin = AsoDemoAtlas.White;
            Halos.Halo(LampSpot, 0.29f, AsoDemoMesh.Paint(0xff9a62, 0.22f));
        }

        // A low bench at the back end of the glass, for one who wants to look out.
        private void WindowSeat()
        {
            Solid.Box(new Vector3(-3.8f, 0.14f, -2.42f), new Vector3(0.7f, 0.28f, 1.9f), Black, "dl");
            Solid.Skin = AsoDemoAtlas.Fabric;
            foreach (int i in new[] { 0, 1 }) Solid.Soft(new Vector3(-3.8f, 0.34f, -2.89f + i * 0.94f), new Vector3(0.72f, 0.14f, 0.93f), 0.06f, AsoDemoMesh.Paint(0x6f5a9e, 0.02f));
            Solid.Skin = AsoDemoAtlas.White;
            Cushion(new Vector3(-3.86f, 0.6f, -3.2f), new Vector3(-22f, 14f, 0f), 0.44f, AsoDemoAtlas.Quilt, White);
            Cushion(new Vector3(-3.55f, 0.57f, -3.08f), new Vector3(-28f, -10f, -14f), 0.36f, AsoDemoAtlas.Fabric, Rose);
        }

        private void Bar()
        {
            const float From = -0.6f, To = 2.0f;
            float middle = (From + To) / 2f, wide = To - From;
            Solid.Skin = AsoDemoAtlas.Brush;
            Solid.Box(new Vector3(X - 0.27f, 0.54f, middle), new Vector3(0.54f, 0.84f, wide - 0.1f), Deep, "dr");
            Solid.Skin = AsoDemoAtlas.White;
            Solid.Box(new Vector3(X - 0.23f, 0.07f, middle), new Vector3(0.46f, 0.14f, wide - 0.2f), Black, "dr");
            for (int i = 0; i < 5; i++) Solid.Box(new Vector3(X - 0.545f, 0.54f, From + 0.29f + i * 0.505f), new Vector3(0.03f, 0.7f, 0.47f), Wall, "r");
            Solid.Box(new Vector3(X - 0.34f, 0.99f, middle), new Vector3(0.68f, 0.06f, wide + 0.06f), AsoDemoMesh.Paint(0x35274a, 0.8f), "r");
            Tube(new Vector3(X - 0.60f, 0.945f, middle), new Vector3(0.02f, 0.02f, wide - 0.04f), CyanTube);
            Tube(new Vector3(X - 0.475f, 0.125f, middle), new Vector3(0.02f, 0.02f, wide - 0.24f), CyanTube);

            for (int i = 0; i < 3; i++)
            {
                Vector3 stool = new Vector3(X - 1.02f, 0f, -0.08f + i * 0.78f);
                Props.Lathe(stool, Metal, 28, new Vector2(0.2f, 0f), new Vector2(0.18f, 0.025f), new Vector2(0.026f, 0.045f), new Vector2(0.026f, 0.64f));
                Props.Skin = AsoDemoAtlas.Fabric;
                Props.Lathe(stool, i == 1 ? Rose : Velvet, 32, new Vector2(0f, 0.62f), new Vector2(0.17f, 0.625f), new Vector2(0.195f, 0.655f), new Vector2(0.19f, 0.7f), new Vector2(0.15f, 0.725f), new Vector2(0f, 0.73f));
                Props.Skin = AsoDemoAtlas.White;
            }

            // The second screen in its frame, and a shelf for glasses over it.
            Solid.Box(new Vector3(X - 0.03f, SecondSpot.y, SecondSpot.z), new Vector3(0.06f, Second.y + 0.1f, Second.x + 0.1f), Black, "r");
            Solid.Box(new Vector3(X - 0.13f, 2.66f, middle), new Vector3(0.26f, 0.035f, wide - 0.4f), Timber, "r");
            Tube(new Vector3(X - 0.235f, 2.636f, middle), new Vector3(0.016f, 0.012f, wide - 0.5f), AsoDemoMesh.Paint(0xffb27a, 0.6f));
            uint[] glass = { 0xe58ab4, 0x4f97a4, 0xf0dcd8, 0xe9a266, 0x8b6bc0, 0xe58ab4, 0x4f97a4 };
            for (int i = 0; i < 7; i++)
            {
                Vector3 foot = new Vector3(X - 0.13f, 2.678f, From + 0.42f + i * 0.295f);
                if (i % 3 == 2) Props.Lathe(foot, AsoDemoMesh.Paint(glass[i], 0.6f), 12, new Vector2(0.045f, 0f), new Vector2(0.05f, 0.09f), new Vector2(0.045f, 0.09f));
                else Bottle(foot, AsoDemoMesh.Paint(glass[i], 0.6f), 0.24f + 0.05f * (i % 2));
            }
            // On the counter: a bowl of noodles, a glass, a small plant.
            Vector3 bowl = new Vector3(X - 0.42f, 1.02f, 0.05f);
            Props.Lathe(bowl, Rose, 18, new Vector2(0.045f, 0f), new Vector2(0.05f, 0.015f), new Vector2(0.105f, 0.075f), new Vector2(0.098f, 0.075f), new Vector2(0.09f, 0.06f));
            Props.Lathe(bowl, Amber, 18, new Vector2(0.094f, 0.062f), new Vector2(0f, 0.066f));
            foreach (float turn in new[] { 0f, 0.02f }) Props.Tube(new[] { bowl + new Vector3(-0.07f, 0.075f, -0.09f + turn), bowl + new Vector3(0.09f, 0.1f, 0.12f + turn) }, 0.004f, Timber, 4);
            Mug(new Vector3(X - 0.45f, 1.02f, 0.86f), Teal);
            Plant(new Vector3(X - 0.27f, 1.02f, 1.78f), 0.38f, 9, false, Cream);

            // Three small warm lamps over the counter.
            for (int i = 0; i < 3; i++)
            {
                Vector3 lamp = new Vector3(3.62f, 2.86f, -0.1f + i * 0.8f);
                Props.Tube(new[] { lamp, new Vector3(lamp.x, 3.05f, lamp.z) }, 0.006f, Black, 4);
                Props.Lathe(lamp, Black, 18, new Vector2(0.10f, -0.08f), new Vector2(0.075f, -0.02f), new Vector2(0.02f, 0f), new Vector2(0f, 0.005f));
                Tubes.Ball(lamp + Vector3.down * 0.075f, new Vector2(0.055f, 0.045f), WarmTube, 14, 8);
                Halos.Halo(lamp + Vector3.down * 0.08f, 0.3f, AsoDemoMesh.Paint(0xff9a62, 0.28f));
            }
            // The cup beside the counter says what is here.
            Halos.Sign(new Vector3(X - 0.03f, 2.02f, 2.55f), Quaternion.Euler(0f, 90f, 0f), 0.62f, AsoDemoAtlas.Sign(0), AsoDemoMesh.Paint(0xff6fae, 0.8f));
        }

        private void Bottle(Vector3 foot, Color32 colour, float tall)
        {
            Props.Lathe(foot, colour, 12, new Vector2(0.036f, 0f), new Vector2(0.038f, tall * 0.55f), new Vector2(0.012f, tall * 0.75f), new Vector2(0.012f, tall), new Vector2(0f, tall));
        }

        // The warm corner: books, plants and what one keeps, each board with its own light.
        private void Shelves()
        {
            const float From = -3.3f, To = -1.1f, Deepness = 0.36f, High = 3.1f;
            float x = X - Deepness / 2f, middle = (From + To) / 2f, wide = To - From;
            Solid.Box(new Vector3(X - 0.01f, High / 2f, middle), new Vector3(0.02f, High, wide), Timber, "rud");
            foreach (float z in new[] { From, middle + 0.2f, To }) Solid.Box(new Vector3(x, High / 2f, z), new Vector3(Deepness, High, 0.04f), Black, "dr");
            float[] boards = { 0.1f, 0.68f, 1.2f, 1.72f, 2.24f, 2.76f, 3.12f };
            foreach (float y in boards) Solid.Box(new Vector3(x, y, middle), new Vector3(Deepness, 0.036f, wide), Black, "r");
            for (int i = 1; i < boards.Length; i++) Tube(new Vector3(X - 0.05f, boards[i] - 0.028f, middle), new Vector3(0.016f, 0.014f, wide - 0.08f), AsoDemoMesh.Paint(0xffb67e, i % 2 == 0 ? 1f : 0.75f));

            float front = X - 0.17f, left = From + 0.05f, half = middle + 0.24f;
            float Top(int board) { return boards[board] + 0.018f; }
            BookRow(new Vector3(front, Top(1), left + 0.45f), 0.84f, 0f);
            BookRow(new Vector3(front, Top(3), half + 0.33f), 0.6f, 0.35f);
            BookRow(new Vector3(front, Top(4), left + 0.36f), 0.66f, 0.1f);
            BookRow(new Vector3(front, Top(5), half + 0.42f), 0.5f, 0.55f);
            // Records for the player on the cupboard, a vase, boxes, and a picture that leans on the wall.
            Color32[] sleeves = { Rose, Deep, Cream, Teal, Velvet, Rose, Amber, Deep, Teal, Cream, Rose, Velvet };
            for (int i = 0; i < sleeves.Length; i++) Props.Box(new Vector3(front, Top(1) + 0.158f, half + 0.12f + i * 0.034f), new Vector3(0.31f, 0.315f, 0.026f), sleeves[i], "dr");
            Props.Lathe(new Vector3(front, Top(2), left + 0.55f), Teal, 32, new Vector2(0.05f, 0f), new Vector2(0.08f, 0.035f), new Vector2(0.098f, 0.08f), new Vector2(0.1f, 0.12f), new Vector2(0.09f, 0.165f), new Vector2(0.066f, 0.21f), new Vector2(0.04f, 0.245f), new Vector2(0.034f, 0.265f), new Vector2(0.045f, 0.3f), new Vector2(0.035f, 0.3f));
            Props.Card(new Vector3(X - 0.1f, Top(2) + 0.2f, half + 0.3f), Quaternion.Euler(8f, 90f, 0f), new Vector2(0.29f, 0.39f), AsoDemoAtlas.Print(2), White);
            Plant(new Vector3(front, Top(2), half + 0.66f), 0.3f, 8, false, Cream);
            Plant(new Vector3(front, Top(3), left + 0.3f), 0.36f, 9, true, Rose);
            BookRow(new Vector3(front, Top(3), left + 0.78f), 0.42f, 0.7f);
            foreach ((float z, float size, Color32 colour) in new[] { (half + 0.2f, 0.24f, Amber), (half + 0.52f, 0.3f, Teal) }) Props.Box(new Vector3(front, Top(4) + size * 0.36f, z), new Vector3(0.24f, size * 0.72f, size), colour, "dr");
            Trail(new Vector3(front - 0.04f, Top(5), left + 0.4f), 0.75f);
            foreach (int i in new[] { 0, 1, 2 }) Props.Box(new Vector3(front, Top(0) + 0.2f, left + 0.27f + i * 0.7f), new Vector3(0.26f, 0.38f, 0.56f), i == 1 ? Timber : Deep, "dr");
            foreach (int i in new[] { 0, 1, 2 }) Props.Box(new Vector3(front - 0.135f, Top(0) + 0.28f, left + 0.27f + i * 0.7f), new Vector3(0.012f, 0.025f, 0.14f), Metal, "r");
        }

        private void BookRow(Vector3 middle, float wide, float start)
        {
            const float High = 0.3f;
            Rect all = AsoDemoAtlas.Books;
            float portion = wide / (High * 4f);
            Rect part = new Rect(all.x + all.width * Mathf.Min(start, 1f - portion), all.y, all.width * portion, all.height);
            // Each spine ends where it ends in the picture, so that the light shows over the books.
            float[] tops = AsoDemoAtlas.Tops(part);
            for (int from = 0, to = 1; to <= tops.Length; to++)
            {
                if (to < tops.Length && Mathf.Abs(tops[to] - tops[from]) < 0.02f) continue;
                float left = (float)from / tops.Length, share = (float)(to - from) / tops.Length, high = tops[from];
                if (high > 0.1f && to - from > 3)
                {
                    Vector3 spine = middle + new Vector3(-0.07f, High * high / 2f, (0.5f - left - share / 2f) * wide);
                    Props.Card(spine, Quaternion.Euler(0f, 90f, 0f), new Vector2(wide * share, High * high), new Rect(part.x + part.width * left, part.y, part.width * share, part.height * high), White);
                    Props.Box(spine + Vector3.right * 0.09f, new Vector3(0.178f, High * high, wide * share), Cream, "dlr");
                }
                from = to;
            }
        }

        private void BackWall()
        {
            // The door.
            Vector3 door = new Vector3(2.35f, 0f, -Z);
            Solid.Box(door + new Vector3(0f, 1.2f, 0.04f), new Vector3(1.26f, 2.4f, 0.08f), Black, "df");
            foreach (int side in new[] { -1, 1 }) Solid.Box(door + new Vector3(side * 0.265f, 1.14f, 0.075f), new Vector3(0.5f, 2.2f, 0.05f), Wall, "df");
            foreach (int side in new[] { -1, 1 }) Solid.Box(door + new Vector3(side * 0.07f, 1.1f, 0.115f), new Vector3(0.025f, 0.42f, 0.03f), Metal, "f");
            Tube(door + new Vector3(0f, 2.425f, 0.05f), new Vector3(1.26f, 0.018f, 0.018f), AsoDemoMesh.Paint(0x9f7cf0, 0.5f));

            // The logo in light, over a low cupboard: the spot for a picture of oneself.
            Logo(new Vector3(-0.85f, 2.22f, -Z + 0.09f), 1.06f);
            Solid.Box(new Vector3(-0.85f, 0.4f, -Z + 0.23f), new Vector3(2.5f, 0.46f, 0.42f), Deep, "f");
            Solid.Box(new Vector3(-0.85f, 0.645f, -Z + 0.24f), new Vector3(2.56f, 0.035f, 0.46f), Timber, "f");
            for (int i = 0; i < 4; i++) Solid.Box(new Vector3(-1.78f + i * 0.62f, 0.4f, -Z + 0.45f), new Vector3(0.59f, 0.4f, 0.02f), Wall, "f");
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(-0.85f + side * 1.1f, 0.085f, -Z + 0.23f), new Vector3(0.05f, 0.17f, 0.34f), Metal, "ud");

            // A record player, records, and a lamp.
            Vector3 player = new Vector3(-0.35f, 0.663f, -Z + 0.25f);
            Props.Box(player + Vector3.up * 0.04f, new Vector3(0.46f, 0.08f, 0.34f), Timber, "d");
            Props.Lathe(player + new Vector3(-0.05f, 0.08f, 0f), Black, 24, new Vector2(0.145f, 0f), new Vector2(0.145f, 0.012f), new Vector2(0.145f, 0.012f), new Vector2(0.05f, 0.012f));
            Props.Lathe(player + new Vector3(-0.05f, 0.08f, 0f), Rose, 16, new Vector2(0.05f, 0.013f), new Vector2(0f, 0.013f));
            Props.Tube(new[] { player + new Vector3(0.16f, 0.11f, -0.11f), player + new Vector3(0.16f, 0.11f, 0.02f), player + new Vector3(0.07f, 0.1f, 0.09f) }, 0.007f, Metal, 5);
            Props.Box(player + new Vector3(0.62f, 0.08f, 0f), new Vector3(0.42f, 0.16f, 0.3f), Black, "d");
            Tubes.Card(player + new Vector3(0.62f, 0.085f, 0.152f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.32f, 0.09f), AsoDemoAtlas.Wave, AsoDemoMesh.Paint(0xffffff, 0f));
            Vector3 lamp = new Vector3(-1.75f, 0.663f, -Z + 0.24f);
            Props.Lathe(lamp, Cream, 24, new Vector2(0.075f, 0f), new Vector2(0.07f, 0.015f), new Vector2(0.022f, 0.035f), new Vector2(0.018f, 0.12f), new Vector2(0.026f, 0.24f));
            Tubes.Lathe(lamp + Vector3.up * 0.22f, WarmTube, 28, new Vector2(0f, 0.01f), new Vector2(0.12f, 0.012f), new Vector2(0.128f, 0.03f), new Vector2(0.118f, 0.075f), new Vector2(0.085f, 0.115f), new Vector2(0.04f, 0.135f), new Vector2(0f, 0.14f));
            Halos.Halo(lamp + Vector3.up * 0.28f, 0.5f, AsoDemoMesh.Paint(0xff9a62, 0.3f));
            Plant(new Vector3(-1.25f, 0.663f, -Z + 0.22f), 0.36f, 9, true, Cream);

            Solid.Box(LinkSpot + Vector3.back * 0.006f, new Vector3(Link.x + 0.03f, Link.y + 0.03f, 0.036f), Metal, "f");
            Tubes.Card(LinkSpot + Vector3.forward * 0.0135f, Quaternion.Euler(0f, 180f, 0f), Link, AsoDemoAtlas.Link, AsoDemoMesh.Paint(0xffffff, 0f));

            // Two prints, one over the other.
            foreach (int i in new[] { 0, 1 })
            {
                Vector3 spot = new Vector3(1.18f, 2.2f - i * 0.72f, -Z + 0.02f);
                Solid.Box(spot, new Vector3(0.47f, 0.62f, 0.04f), Black, "f");
                Solid.Card(spot + Vector3.forward * 0.022f, Quaternion.Euler(0f, 180f, 0f), new Vector2(0.43f, 0.58f), AsoDemoAtlas.Print(i), White);
            }
            // The cable of the logo.
            Props.Tube(new[] { new Vector3(-0.3f, 1.85f, -Z + 0.03f), new Vector3(-0.1f, 1.7f, -Z + 0.03f), new Vector3(0.42f, 1.7f, -Z + 0.03f), new Vector3(0.5f, 1.62f, -Z + 0.03f), new Vector3(0.5f, 0.66f, -Z + 0.03f) }, 0.011f, Black, 5);
        }

        // The art of the logo is 46 by 48 cells. Each row is cut out as one box, so the outline is as sharp as the drawing at every distance.
        private void Logo(Vector3 center, float wide)
        {
            float cell = wide / 46f;
            int[] from = { 7, 6, 4, 4, 3, 3, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 4, 4, 6, 7 };
            int[] to = { 13, 17, 19, 22, 24, 26, 28, 30, 31, 33, 34, 36, 37, 38, 40, 41, 42, 43, 44, 45, 45, 46, 46, 46, 46, 46, 46, 45, 45, 44, 43, 42, 41, 40, 38, 37, 36, 34, 33, 31, 30, 28, 26, 24, 22, 19, 17, 13 };
            Rect all = AsoDemoAtlas.Logo;
            for (int row = 0; row < 48; row++)
            {
                // The room sees the wall from the front, so the drawing begins at +x.
                float right = center.x + (23 - from[row]) * cell, left = center.x + (23 - to[row]) * cell, y = center.y + (23.5f - row) * cell;
                Rect part = new Rect(all.x + all.width * from[row] / 46f, all.y + all.height * (47 - row) / 48f, all.width * (to[row] - from[row]) / 46f, all.height / 48f);
                Vector3 middle = new Vector3((left + right) / 2f, y, center.z);
                Tubes.Card(middle + Vector3.forward * 0.02f, Quaternion.Euler(0f, 180f, 0f), new Vector2(right - left, cell), part, AsoDemoMesh.Paint(0xffffff, 0.6f));
                Tubes.Box(middle, new Vector3(right - left, cell, 0.038f), AsoDemoMesh.Paint(0xff5aa4, 0.3f), "fb");
            }
            foreach (int side in new[] { -1, 1 }) Solid.Box(center + new Vector3(side * wide * 0.22f, 0f, -0.055f), new Vector3(0.05f, 0.05f, 0.07f), Metal, "fb");
            Halos.FlatGlow(center + Vector3.back * 0.075f, Vector3.right * wide * 1.15f, Vector3.up * wide * 1.15f, AsoDemoMesh.Paint(0xff4f9e, 0.30f));
        }

        private void Plants()
        {
            Plant(new Vector3(-3.5f, 0f, 2.78f), 1.75f, 13, true, Deep);
            Plant(new Vector3(-3.72f, 0f, -1.12f), 0.92f, 13, false, Rose);
            Plant(new Vector3(-2.55f, 0f, -3.22f), 1.45f, 12, true, Cream);
        }

        private void Plant(Vector3 foot, float height, int leaves, bool broad, Color32 pot)
        {
            float size = Mathf.Min(height * 0.25f, 0.34f);
            Props.Lathe(foot, pot, 18, new Vector2(size * 0.5f, 0f), new Vector2(size * 0.6f, size * 0.08f), new Vector2(size * 0.72f, size * 0.95f), new Vector2(size * 0.72f, size * 0.95f), new Vector2(size * 0.62f, size * 0.95f), new Vector2(size * 0.62f, size * 0.82f));
            Props.Lathe(foot, AsoDemoMesh.Paint(0x3a2436, 0f), 18, new Vector2(size * 0.64f, size * 0.84f), new Vector2(0f, size * 0.86f));
            for (int i = 0; i < leaves; i++)
            {
                float t = (float)i / leaves, turn = i * 137.5f + (float)random.NextDouble() * 16f;
                Vector3 root = foot + Vector3.up * size * 0.84f + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * size * 0.22f;
                Props.Leaf(root, turn, height * (0.98f - 0.42f * t), 0.18f + (broad ? 0.95f : 1.05f) * t, height * (broad ? 0.27f : 0.085f), LeafGreen, broad);
            }
        }

        // A plant that hangs down over the edge of its board.
        private void Trail(Vector3 foot, float length)
        {
            Props.Lathe(foot, Cream, 14, new Vector2(0.05f, 0f), new Vector2(0.085f, 0.1f), new Vector2(0.07f, 0.1f), new Vector2(0f, 0.09f));
            for (int i = 0; i < 6; i++)
            {
                float side = (i - 2.5f) * 0.055f, down = length * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(i * 2.1f)));
                Vector3[] path = { foot + new Vector3(-0.03f, 0.1f, side * 0.6f), foot + new Vector3(-0.13f, 0.12f, side), foot + new Vector3(-0.17f, 0.02f, side * 1.3f), foot + new Vector3(-0.17f, -down * 0.5f, side * 1.5f), foot + new Vector3(-0.16f, -down, side * 1.7f) };
                Props.Tube(path, 0.004f, AsoDemoMesh.Paint(0x4f8076), 3);
                for (int k = 0; k < 7; k++)
                {
                    Vector3 at = foot + new Vector3(-0.17f, 0.02f - down * k / 6.5f, side * (1.3f + 0.4f * k / 7f));
                    Props.Leaf(at, 270f + (k % 2 == 0 ? 55f : -55f), 0.085f, 1.9f, 0.05f, LeafGreen, false);
                }
            }
        }
    }
}
