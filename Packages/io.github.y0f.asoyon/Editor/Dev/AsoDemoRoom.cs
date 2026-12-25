// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Asoyon.Editor
{
    // Solid shapes have a place in the light map. Props are small or fine and get their light per vertex.
    // Whatever a hand can reach is modelled down to about a centimetre; only finer detail is painted.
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

        // The height of the counter and the middle of its length.
        public const float Counter = 1.02f;
        public const float CounterSpot = 0.7f;

        // The middle of the cupboard at the back wall, with the picture above it.
        public const float Cupboard = -1.25f;

        public static readonly Vector2 Screen = new Vector2(4.2f, 2.3625f);
        public static readonly Vector3 ScreenSpot = new Vector3(0f, 2.29f, 3.5f);
        // The sign at the door with the address of the source.
        public static readonly Vector3 LinkSpot = new Vector3(3.61f, 1.62f, -Z + 0.05f);
        public static readonly Vector2 Link = new Vector2(1f, 0.29f);
        // The light switch, beside the door.
        public static readonly Vector3 SwitchSpot = new Vector3(1.53f, 1.31f, -Z + 0.03f);
        public static readonly Vector2 SwitchPlate = new Vector2(0.088f, 0.128f);
        // The middle of the neon sign over the counter, and of the lamp with the moving wax on the cupboard.
        public static readonly Vector3 NeonSpot = new Vector3(X - 0.085f, 1.84f, CounterSpot);
        public static readonly Vector3 LavaSpot = new Vector3(Cupboard + 0.86f, 0.66f, -Z + 0.25f);
        public static readonly Vector3[] Pendants = { new Vector3(3.66f, 2.5f, -0.1f), new Vector3(3.66f, 2.5f, CounterSpot), new Vector3(3.66f, 2.5f, 1.5f) };

        public readonly AsoDemoMesh Solid = new AsoDemoMesh();
        public readonly AsoDemoMesh Floor = new AsoDemoMesh();
        public readonly AsoDemoMesh Props = new AsoDemoMesh();
        // Props that throw no shadow in the bake: from the wide light of the window theirs would be stains on whatever stands behind them.
        public readonly AsoDemoMesh Loose = new AsoDemoMesh();
        public readonly AsoDemoMesh Tubes = new AsoDemoMesh();
        public readonly AsoDemoMesh Halos;
        public readonly AsoDemoMesh Glass = new AsoDemoMesh();
        // Where things stand on a surface.
        public readonly List<AsoDemoShadow> Shadows = new List<AsoDemoShadow>();

        private static readonly Vector2 Picture = new Vector2(0.66f, 0.654f);
        private static readonly Vector3 PictureSpot = new Vector3(Cupboard, 1.86f, -Z + 0.044f);

        private readonly Random random = new Random(5);

        // The way a card or a slab on each side of the room is turned.
        private static readonly Quaternion OnFront = Quaternion.identity;
        private static readonly Quaternion OnBack = Quaternion.Euler(0f, 180f, 0f);
        // Along the back wall, but on its side.
        private static readonly Quaternion Upright = Quaternion.Euler(0f, 180f, 90f);
        private static readonly Quaternion OnBar = Quaternion.Euler(0f, 90f, 0f);
        private static readonly Quaternion OnWindow = Quaternion.Euler(0f, -90f, 0f);
        private static readonly Quaternion OnCeiling = Quaternion.Euler(-90f, 0f, 0f);
        private static readonly Quaternion OnFloor = Quaternion.Euler(90f, 0f, 0f);

        private static readonly Color32 Wall = AsoDemoMesh.Paint(0x7a798f, 0.12f);
        private static readonly Color32 CoolWall = AsoDemoMesh.Paint(0x55808f, 0.14f);
        private static readonly Color32 Deep = AsoDemoMesh.Paint(0x4c4c62, 0.18f);
        private static readonly Color32 Panel = AsoDemoMesh.Paint(0x666486, 0.3f);
        private static readonly Color32 Black = AsoDemoMesh.Paint(0x1c1828, 0.24f);
        private static readonly Color32 Metal = AsoDemoMesh.Paint(0x4f5368, 0.42f);
        private static readonly Color32 Timber = AsoDemoMesh.Paint(0x908478, 0.3f);
        private static readonly Color32 Velvet = AsoDemoMesh.Paint(0x4a5282, 0.03f);
        private static readonly Color32 Plum = AsoDemoMesh.Paint(0x74406e, 0.03f);
        private static readonly Color32 Lacquer = AsoDemoMesh.Paint(0x2a2030, 0.4f);
        private static readonly Color32 Rose = AsoDemoMesh.Paint(0xa0667f, 0.2f);
        private static readonly Color32 Cream = AsoDemoMesh.Paint(0xc9b9c4, 0.2f);
        private static readonly Color32 Soil = AsoDemoMesh.Paint(0x1f1a20, 0f);
        private static readonly Color32 White = AsoDemoMesh.Paint(0xffffff, 0.04f);
        private static readonly Color32 LeafGreen = AsoDemoMesh.Paint(0xc4ffcf, 0.10f);

        // Alpha is the light it emits in the bake.
        private static readonly Color32 WarmTube = AsoDemoMesh.Paint(0xffc48c, 1f);

        // What a surface does under black light: its own paint glows, it is a line of colour, the pattern of the rug,
        // the liquid light on the ceiling, or a glaze that changes colour with the angle.
        private const float Bright = 1f, Line = 2f, Mandala = 3f, Liquid = 4f, Glaze = 5f;

        private static Vector4 Under(float kind, float strength)
        {
            return new Vector4(kind, strength, 0f, 0f);
        }

        public AsoDemoRoom(AsoDemoMesh halos)
        {
            Halos = halos;
            Shell();
            Ceiling();
            WindowWall();
            Ledge();
            ScreenWall();
            Sofa();
            Rug();
            Table();
            WindowSeat();
            Bar();
            BackWall();
            FramedPicture();
            Sideboard();
            Plant(new Vector3(-3.72f, 0f, -1.08f), 0.92f, 13, Black);
        }

        // The front has a place in the light map, the narrow edges get their light per vertex. They are dark, so that seams look like gaps.
        private void Slab(Vector3 back, Quaternion turn, Vector2 size, float deep, Color32 colour, float bevel = 0.014f, bool plain = false)
        {
            Vector3 front = back + turn * Vector3.back * deep;
            Vector2 sheet = size - Vector2.one * bevel * 2f;
            if (colour.Equals(Wall) || colour.Equals(CoolWall)) Cast(front, turn, sheet, colour, plain);
            else Solid.Card(front, turn, sheet, Cut(AsoDemoAtlas.Steel, sheet / 1.6f), colour);
            Props.Rim(back, turn, size, deep, bevel, AsoDemoMesh.Paint(0x1a1826, 0f));
        }

        // A concrete slab. Unless it is plain, its upper half keeps two holes that the formwork left.
        private void Cast(Vector3 front, Quaternion turn, Vector2 size, Color32 colour, bool plain)
        {
            const float Radius = 0.022f;
            Rect whole = Cut(AsoDemoAtlas.Concrete, size / 1.6f);
            if (plain)
            {
                Solid.Card(front, turn, size, whole, colour);
                return;
            }
            Solid.Card(front + turn * Vector3.down * size.y / 4f, turn, new Vector2(size.x, size.y / 2f), AsoDemoAtlas.Inside(whole, 0f, 0f, 1f, 0.5f), colour);
            foreach (int x in new[] { 0, 1 })
            {
                Vector3 middle = front + turn * new Vector3((x - 0.5f) * size.x / 2f, size.y / 4f, 0f);
                Solid.Skin = AsoDemoAtlas.Inside(whole, x * 0.5f, 0.5f, 0.5f, 0.5f);
                Solid.Hole(middle, turn, size / 2f, Radius, colour, 16);
                Turned(middle, turn, AsoDemoMesh.Shade(colour, 0.5f), 16, new Vector2(Radius * 1.03f, 0f), new Vector2(Radius * 0.8f, -0.007f), new Vector2(Radius * 0.72f, -0.018f));
                Turned(middle, turn, AsoDemoMesh.Shade(colour, 0.25f), 16, new Vector2(Radius * 0.72f, -0.018f), new Vector2(0f, -0.018f));
            }
            Solid.Skin = AsoDemoAtlas.White;
        }

        // Any piece of a surface, mirrored at random, so that no two slabs look the same. The share is the size of the slab in pictures.
        private Rect Cut(Rect whole, Vector2 share)
        {
            float wide = Mathf.Min(share.x, 1f), high = Mathf.Min(share.y, 1f);
            float x = (1f - wide) * (float)random.NextDouble(), y = (1f - high) * (float)random.NextDouble();
            bool across = random.Next(2) == 0, over = random.Next(2) == 0;
            return AsoDemoAtlas.Inside(whole, across ? x + wide : x, over ? y + high : y, across ? -wide : wide, over ? -high : high);
        }

        // A board with its grain along the axis with that number. Only its top has a place in the light map:
        // the edges are narrower than a pixel there, and would take the light of whatever lies beside them.
        private void Board(Vector3 center, Vector3 size, float bevel, int grain)
        {
            AsoDemoMesh board = new AsoDemoMesh { Skin = AsoDemoAtlas.Wood };
            board.Bevel(center, size, bevel, Timber, grain);
            board.Split(Solid, Props);
        }

        // A shape that is turned around the axis pointing at the viewer.
        private void Turned(Vector3 center, Quaternion turn, Color32 colour, int sides, params Vector2[] outline)
        {
            Props.Place = Matrix4x4.TRS(center, turn * OnCeiling, Vector3.one);
            Props.Lathe(Vector3.zero, colour, sides, outline);
            Props.Place = Matrix4x4.identity;
        }

        private void Shell()
        {
            Floor.Panel(new Vector3(-X, 0f, -Z), new Vector3(-X, 0f, Z), new Vector3(X, 0f, Z), new Vector3(X, 0f, -Z), AsoDemoMesh.Paint(0x2a2740, 0.75f));
            Color32 behind = AsoDemoMesh.Paint(0x232034, 0.02f);
            Solid.Box(new Vector3(X + 0.05f, Y / 2f, 0f), new Vector3(0.1f, Y, 2f * Z), behind, "rudbf");
            Solid.Box(new Vector3(0f, Y / 2f, -Z - 0.05f), new Vector3(2f * X, Y, 0.1f), behind, "fudlr");
            Solid.Box(new Vector3(0f, Y / 2f, Z + 0.05f), new Vector3(2f * X, Y, 0.1f), behind, "budlr");
            // The room has to be closed, or light from outside enters the bake.
            Solid.Box(new Vector3(0f, Y + 0.05f, 0f), new Vector3(2f * X, 0.1f, 2f * Z), AsoDemoMesh.Shade(Deep, 0.9f), "ulrfb");
            Solid.Box(new Vector3(X - 0.02f, 0.06f, 0f), new Vector3(0.04f, 0.12f, 2f * Z), Black, "drbf");
            Solid.Box(new Vector3(0f, 0.06f, -Z + 0.02f), new Vector3(2f * X, 0.12f, 0.04f), Black, "dflr");
            Solid.Box(new Vector3(0f, 0.06f, Z - 0.02f), new Vector3(2f * X, 0.12f, 0.04f), Black, "dblr");
        }

        // A tray in a lowered frame. Light lies behind its lip: only the wash on the pale side and the ceiling is seen.
        // The tray ends at a beam, so that the part before the screen stays dark.
        private void Ceiling()
        {
            const float Low = 3.44f, Left = -3.55f, Right = 2.75f, Back = -2.75f, Front = 2f, Beam = 0.26f, Lip = 0.12f, Wide = Right - Left, Long = Front - Back;
            float mid = (Low + Y) / 2f, tall = Y - Low, middle = (Left + Right) / 2f;
            Solid.Box(new Vector3((-X + Left) / 2f, mid, 0f), new Vector3(Left + X, tall, 2f * Z), Deep, "ulfb");
            Solid.Box(new Vector3((X + Right) / 2f, mid, 0f), new Vector3(X - Right, tall, 2f * Z), Deep, "urfb");
            Solid.Box(new Vector3(middle, mid, (-Z + Back) / 2f), new Vector3(Wide, tall, Back + Z), Deep, "uflr");
            Solid.Box(new Vector3(middle, mid, Front + Beam / 2f), new Vector3(Wide, tall, Beam), Deep, "uflr");
            const int Bays = 4;
            for (int bay = 0; bay <= Bays; bay++)
            {
                float from = bay < Bays ? Back + bay * Long / Bays : Front + Beam, to = bay < Bays ? from + Long / Bays : Z;
                if (bay < Bays) Solid.Kind = Under(Liquid, 0.45f);
                for (int i = 0; i < 3; i++) Slab(new Vector3(Left + (i + 0.5f) * Wide / 3f, Y, (from + to) / 2f), OnCeiling, new Vector2(Wide / 3f - 0.03f, to - from - 0.05f), 0.03f, AsoDemoMesh.Shade(Deep, 0.8f));
                Solid.Kind = Vector4.zero;
                if (bay == 0 || bay == Bays) continue;
                Solid.Box(new Vector3(middle, Y - 0.07f, from), new Vector3(Wide, 0.14f, 0.03f), Black, "udlr");
                Solid.Box(new Vector3(middle, Y - 0.15f, from), new Vector3(Wide, 0.022f, 0.17f), AsoDemoMesh.Shade(Deep, 0.6f), "lr");
            }
            Color32 pale = AsoDemoMesh.Paint(0xa6a0b8, 0.04f);
            Solid.Card(new Vector3(Left + 0.002f, mid, (Back + Front) / 2f), OnWindow, new Vector2(Long, tall), AsoDemoAtlas.White, pale);
            Solid.Card(new Vector3(Right - 0.002f, mid, (Back + Front) / 2f), OnBar, new Vector2(Long, tall), AsoDemoAtlas.White, pale);
            Solid.Card(new Vector3(middle, mid, Back + 0.002f), OnBack, new Vector2(Wide, tall), AsoDemoAtlas.White, pale);
            Solid.Card(new Vector3(middle, mid, Front - 0.002f), OnFront, new Vector2(Wide, tall), AsoDemoAtlas.White, pale);
            void Ledge(Vector3 from, Vector3 to, Vector3 inward)
            {
                Vector3 along = to - from, size = new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z)), across = new Vector3(Mathf.Abs(inward.x), 0f, Mathf.Abs(inward.z)), centre = (from + to) / 2f;
                Solid.Box(centre + inward * Lip / 2f + Vector3.up * 0.01f, size + across * Lip + Vector3.up * 0.02f, Deep);
                Solid.Box(centre + inward * (Lip - 0.008f) + Vector3.up * 0.041f, size + across * 0.016f + Vector3.up * 0.046f, Deep, "d");
            }
            Ledge(new Vector3(Left, Low, Back), new Vector3(Left, Low, Front), Vector3.right);
            Ledge(new Vector3(Right, Low, Back), new Vector3(Right, Low, Front), Vector3.left);
            Ledge(new Vector3(Left + Lip, Low, Back), new Vector3(Right - Lip, Low, Back), Vector3.forward);
            Ledge(new Vector3(Left + Lip, Low, Front), new Vector3(Right - Lip, Low, Front), Vector3.back);
        }

        private void WindowWall()
        {
            const float Deepness = 0.24f, Pane = X + 0.1f;
            float x = -X - Deepness / 2f + 0.02f, tall = GlassHigh - GlassLow, middle = (GlassLow + GlassHigh) / 2f;
            Solid.Box(new Vector3(x, GlassLow / 2f, 0f), new Vector3(Deepness, GlassLow, 2f * Z), Deep, "dlfb");
            Solid.Box(new Vector3(x, (GlassHigh + Y) / 2f, 0f), new Vector3(Deepness, Y - GlassHigh, 2f * Z), Deep, "ulfb");
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(x, middle, side * (GlassSide + Z) / 2f), new Vector3(Deepness, tall, Z - GlassSide), Deep, side < 0 ? "udlf" : "udlb");

            // The frame, the sill on it and a bead that holds each pane.
            foreach (float z in new[] { -1.12f, 1.12f }) Solid.Bevel(new Vector3(-Pane, middle, z), new Vector3(0.15f, tall, 0.07f), 0.008f, Black);
            foreach (int side in new[] { -1, 1 }) Solid.Bevel(new Vector3(-Pane, middle, side * (GlassSide - 0.03f)), new Vector3(0.13f, tall, 0.06f), 0.008f, Black);
            foreach (float y in new[] { GlassLow + 0.03f, GlassHigh - 0.03f }) Solid.Bevel(new Vector3(-Pane, y, 0f), new Vector3(0.13f, 0.06f, 2f * GlassSide), 0.008f, Black);
            Solid.Bevel(new Vector3(-X + 0.02f, GlassLow + 0.012f, 0f), new Vector3(0.14f, 0.036f, 2f * GlassSide + 0.16f), 0.01f, Deep);
            float[] posts = { -GlassSide + 0.06f, -1.155f, -1.085f, 1.085f, 1.155f, GlassSide - 0.06f };
            for (int i = 0; i < posts.Length; i += 2)
            {
                const float Bead = 0.018f, Reach = 0.026f;
                float from = posts[i], to = posts[i + 1], low = GlassLow + 0.06f, high = GlassHigh - 0.06f;
                foreach (float z in new[] { from + Bead / 2f, to - Bead / 2f }) Props.Box(new Vector3(-Pane + Reach / 2f, middle, z), new Vector3(Reach, high - low, Bead), Metal, "lud");
                foreach (float y in new[] { low + Bead / 2f, high - Bead / 2f }) Props.Box(new Vector3(-Pane + Reach / 2f, y, (from + to) / 2f), new Vector3(Reach, Bead, to - from), Metal, "lfb");
            }
            // The box of the blind.
            Solid.Bevel(new Vector3(-X + 0.07f, 3.385f, 0f), new Vector3(0.14f, 0.11f, 2f * GlassSide + 0.2f), 0.014f, Black);
            Glass.Panel(new Vector3(-Pane, GlassLow, -GlassSide), new Vector3(-Pane, GlassHigh, -GlassSide), new Vector3(-Pane, GlassHigh, GlassSide), new Vector3(-Pane, GlassLow, GlassSide), White);
        }

        // Outside, an arm's length from the glass. The rail stays under the line of sight to the city from the sofa.
        private void Ledge()
        {
            const float In = -X - 0.22f, Out = -5.22f, Top = 0.08f, Rail = -5.08f;
            Color32 wet = AsoDemoMesh.Paint(0x4c4c62, 0.45f), steel = AsoDemoMesh.Paint(0x565a78, 0.55f);
            Solid.Skin = AsoDemoAtlas.Concrete;
            for (int i = 0; i < 4; i++) Solid.Bevel(new Vector3((In + Out) / 2f, Top - 0.09f, -3f + i * 2f), new Vector3(In - Out, 0.18f, 1.985f), 0.012f, wet);
            Solid.Skin = AsoDemoAtlas.White;
            foreach (float z in new[] { -3.2f, -1.6f, 0f, 1.6f, 3.2f })
            {
                Props.Lathe(new Vector3(Rail, Top, z), steel, 14, new Vector2(0.055f, 0f), new Vector2(0.055f, 0.008f), new Vector2(0.05f, 0.012f), new Vector2(0.024f, 0.014f), new Vector2(0.018f, 0.03f), new Vector2(0.018f, 0.5f));
                Props.Lathe(new Vector3(Rail, Top + 0.235f, z), steel, 12, new Vector2(0.018f, -0.022f), new Vector2(0.026f, -0.018f), new Vector2(0.026f, 0.018f), new Vector2(0.018f, 0.022f));
            }
            // In parts, so that each has the light of its place. Both ends turn back to the house.
            Vector3[] way = Enumerable.Range(0, 16).Select(i => new Vector3(Rail, Top + 0.51f, -3.75f + i * 0.5f)).ToArray();
            way = new[] { new Vector3(In, way[0].y, -3.87f), new Vector3(Rail + 0.12f, way[0].y, -3.87f), new Vector3(Rail + 0.035f, way[0].y, -3.835f) }.Concat(way).Concat(new[] { new Vector3(Rail + 0.035f, way[0].y, 3.835f), new Vector3(Rail + 0.12f, way[0].y, 3.87f), new Vector3(In, way[0].y, 3.87f) }).ToArray();
            Props.Tube(way, 0.025f, steel, 12);
            Props.Tube(way.Select(at => at + Vector3.down * 0.275f).ToArray(), 0.008f, steel, 6);
        }

        private float Some(float from, float to)
        {
            return Mathf.Lerp(from, to, (float)random.NextDouble());
        }

        // Three rows of slabs run around the room at the same heights.
        private void Slabs(Vector3 foot, Quaternion turn, float wide, Color32 middle, bool plain = false)
        {
            Slab(foot + Vector3.up * 0.66f, turn, new Vector2(wide, 1.04f), 0.03f, Deep);
            Slab(foot + Vector3.up * 2f, turn, new Vector2(wide, 1.6f), 0.03f, middle, plain: plain);
            Slab(foot + Vector3.up * 3.12f, turn, new Vector2(wide, 0.6f), 0.03f, Deep);
        }

        private void ScreenWall()
        {
            Slab(new Vector3(0f, ScreenSpot.y, Z), OnFront, new Vector2(Screen.x + 0.2f, Screen.y + 0.2f), 0.06f, Black, 0.02f);
            Slab(new Vector3(0f, 0.565f, Z), OnFront, new Vector2(4.5f, 0.85f), 0.03f, Deep);
            foreach (int side in new[] { -1, 1 })
            {
                Slabs(new Vector3(side * 3.225f, 0f, Z), OnFront, 1.9f, Wall);
                Speaker(new Vector3(side * 3.86f, 0f, 3.3f));
            }
        }

        // A loudspeaker that stands on the floor: two woofers and a tweeter, each set into the front behind a ring.
        private void Speaker(Vector3 foot)
        {
            const float Wide = 0.27f, Deepness = 0.3f, Low = 0.05f, High = 1.17f, Wall = 0.018f, Across = Wide - 2f * Wall;
            Color32 cabinet = AsoDemoMesh.Paint(0x17151f, 0.5f), front = AsoDemoMesh.Paint(0x100f16, 0.12f), rubber = AsoDemoMesh.Paint(0x0c0b10, 0.04f), cone = AsoDemoMesh.Paint(0x3b3946, 0.2f), ring = AsoDemoMesh.Paint(0x9497b0, 0.6f);
            Props.Bevel(foot + Vector3.up * 0.018f, new Vector3(0.33f, 0.036f, 0.36f), 0.008f, Metal);
            Solid.Box(foot + new Vector3(0f, (Low + High) / 2f - 0.01f, 0.03f), new Vector3(Wide - 0.03f, High - Low, Deepness - 0.07f), Black, "db");
            foreach (int side in new[] { -1, 1 })
            {
                Props.Bevel(foot + new Vector3(side * (Wide - Wall) / 2f, (Low + High) / 2f, 0f), new Vector3(Wall, High - Low, Deepness), 0.005f, cabinet, worn: 1.8f);
                Props.Bevel(foot + new Vector3(0f, side < 0 ? Low + Wall / 2f : High - Wall / 2f, 0f), new Vector3(Across, Wall, Deepness), 0.005f, cabinet, worn: 1.8f);
            }
            // The front lies a little behind the edges of the case. Each sheet of it has the hole of one driver.
            float z = -Deepness / 2f + 0.006f, low = Low + Wall;
            void Sheet(float from, float to, float hole)
            {
                Vector3 middle = foot + new Vector3(0f, (from + to) / 2f, z);
                if (hole > 0f) Props.Hole(middle, OnFront, new Vector2(Across, to - from), hole, front, 24);
                else Props.Card(middle, OnFront, new Vector2(Across, to - from), AsoDemoAtlas.White, front);
            }
            Sheet(low, 0.21f, 0f);
            Sheet(0.21f, 0.51f, 0.1f);
            Sheet(0.51f, 0.81f, 0.1f);
            Sheet(0.81f, 1.05f, 0.04f);
            Sheet(1.05f, High - Wall, 0f);
            foreach (float y in new[] { 0.36f, 0.66f })
            {
                Vector3 middle = foot + new Vector3(0f, y, z);
                Props.Kind = Under(Line, 0.22f);
                Turned(middle, OnFront, ring, 28, new Vector2(0.113f, 0f), new Vector2(0.113f, 0.004f), new Vector2(0.106f, 0.0065f), new Vector2(0.098f, 0.002f));
                Props.Kind = Vector4.zero;
                Turned(middle, OnFront, rubber, 28, new Vector2(0.098f, 0.002f), new Vector2(0.093f, 0.008f), new Vector2(0.085f, 0.0095f), new Vector2(0.078f, 0.004f), new Vector2(0.075f, -0.002f));
                Turned(middle, OnFront, cone, 28, new Vector2(0.075f, -0.002f), new Vector2(0.052f, -0.02f), new Vector2(0.03f, -0.034f));
                Turned(middle, OnFront, cabinet, 28, new Vector2(0.03f, -0.034f), new Vector2(0.024f, -0.025f), new Vector2(0.013f, -0.02f), new Vector2(0f, -0.018f));
            }
            Vector3 high = foot + new Vector3(0f, 0.93f, z);
            Props.Kind = Under(Line, 0.22f);
            Turned(high, OnFront, ring, 24, new Vector2(0.052f, 0f), new Vector2(0.052f, 0.003f), new Vector2(0.047f, 0.005f), new Vector2(0.034f, -0.004f), new Vector2(0.017f, -0.012f));
            Props.Kind = Vector4.zero;
            Turned(high, OnFront, cone, 24, new Vector2(0.017f, -0.012f), new Vector2(0.014f, -0.006f), new Vector2(0.008f, -0.002f), new Vector2(0f, -0.001f));
            Shadows.Add(new AsoDemoShadow { Spot = foot, Turn = 0f, Half = new Vector2(0.163f, 0.178f), Corner = 0.01f, Reach = 0.05f, Dark = 0.4f });
        }

        // Low enough to look over it at the screen from the spawn point.
        private void Sofa()
        {
            Color32 frame = AsoDemoMesh.Shade(Velvet, 0.72f), piping = AsoDemoMesh.Paint(0x4a5282, 0f);
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Props.Lathe(new Vector3(a * 1.52f, 0f, -0.96f + b * 0.38f), Metal, 14, new Vector2(0.014f, 0f), new Vector2(0.018f, 0.004f), new Vector2(0.026f, 0.13f));
            Solid.Skin = AsoDemoAtlas.Fabric;
            Solid.Soft(new Vector3(0f, 0.205f, -0.95f), new Vector3(3.2f, 0.17f, 0.96f), 0.03f, frame, without: "u");
            Solid.Soft(new Vector3(0f, 0.42f, -1.43f), new Vector3(3.2f, 0.56f, 0.13f), 0.045f, frame, without: "d");
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 arm = new Vector3(side * 1.6f, 0.36f, -0.95f), size = new Vector3(0.22f, 0.46f, 1.06f);
                Solid.Soft(arm, size, 0.055f, Velvet, 0, 0.008f, "d");
                Props.Kind = Under(Line, 0.8f);
                Props.Piping(arm, size, 0.055f, 0, side, piping);
                Props.Kind = Vector4.zero;
            }
            for (int i = -1; i <= 1; i++)
            {
                Vector3 seat = new Vector3(i * 0.985f, 0.385f, -0.83f), size = new Vector3(0.968f, 0.18f, 0.86f);
                Solid.Soft(seat, size, 0.05f, Velvet, 1, 0.03f, "d");
                Vector3 back = new Vector3(0.955f, 0.38f, 0.2f);
                Solid.Place = Props.Place = Matrix4x4.TRS(new Vector3(i * 0.985f, 0.63f, -1.235f), Quaternion.Euler(-13f, 0f, 0f), Vector3.one);
                Solid.Soft(Vector3.zero, back, 0.065f, Velvet, 2, 0.035f, "d");
                Props.Kind = Under(Line, 0.8f);
                Props.Piping(Vector3.zero, back, 0.065f, 2, 1f, piping);
                Solid.Place = Props.Place = Matrix4x4.identity;
                Props.Piping(seat, size, 0.05f, 1, 1f, piping);
                Props.Kind = Vector4.zero;
            }
            Solid.Skin = AsoDemoAtlas.White;
            Cushion();
        }

        // It lies back against the sofa, and its weight presses it into the seat.
        private void Cushion()
        {
            const float Size = 0.46f, Thick = 0.21f;
            Props.Skin = AsoDemoAtlas.Fabric;
            Props.Place = Matrix4x4.TRS(new Vector3(-1.12f, 0.655f, -1.0f), Quaternion.Euler(-31f, 9f, 0f) * Quaternion.Euler(0f, 0f, 3f), Vector3.one);
            Vector3[] seam = Props.Pillow(Size, Thick, Plum);
            Props.Kind = Under(Line, 1f);
            Props.Tube(seam, 0.0045f, AsoDemoMesh.Paint(0x8a4f84, 0f), 5);
            Props.Kind = Vector4.zero;
            Props.Place = Matrix4x4.identity;
            Props.Skin = AsoDemoAtlas.White;
            Shadows.Add(new AsoDemoShadow { Spot = new Vector3(-1.12f, 0.5f, -0.9f), Turn = 9f, Half = new Vector2(0.18f, 0.03f), Corner = 0.03f, Reach = 0.1f, Dark = 0.35f, Slack = 0.05f });
        }

        // A plain rug with a woven border, a little lighter than the field. Its pattern shows under black light only.
        private void Rug()
        {
            const float Left = -1.75f, Back = -0.75f, Wide = 3.5f, Deepness = 2.5f, High = 0.018f, Border = 0.09f, Inset = 0.07f;
            Color32 field = AsoDemoMesh.Paint(0x5e586e, 0.02f), border = AsoDemoMesh.Paint(0x7c7688, 0.02f);
            float[] Marks(float from, float size)
            {
                float inner = size - 2f * (Border + Inset);
                int cells = Mathf.RoundToInt(inner / 0.45f);
                return new[] { 0f, Inset }.Concat(Enumerable.Range(0, cells + 1).Select(i => Border + Inset + i * inner / cells)).Concat(new[] { size - Inset, size }).Select(at => from + at).ToArray();
            }
            float[] x = Marks(Left, Wide), z = Marks(Back, Deepness);
            for (int i = 0; i < x.Length - 1; i++)
            {
                for (int j = 0; j < z.Length - 1; j++)
                {
                    int ring = Mathf.Min(Mathf.Min(i, x.Length - 2 - i), Mathf.Min(j, z.Length - 2 - j));
                    Vector2 size = new Vector2(x[i + 1] - x[i], z[j + 1] - z[j]);
                    Solid.Kind = ring == 0 ? Vector4.zero : ring == 1 ? Under(Line, 0.5f) : Under(Mandala, 1f);
                    Solid.Card(new Vector3(x[i] + size.x / 2f, High, z[j] + size.y / 2f), OnFloor, size, AsoDemoAtlas.Inside(AsoDemoAtlas.Wool, 0.03f, 0.03f, size.x / 0.5f, size.y / 0.5f), ring == 1 ? border : field);
                }
            }
            Solid.Kind = Vector4.zero;
            Props.Rim(new Vector3(Left + Wide / 2f, 0f, Back + Deepness / 2f), OnFloor, new Vector2(Wide + 0.012f, Deepness + 0.012f), High, 0.006f, AsoDemoMesh.Shade(field, 0.8f));
        }

        private void Table()
        {
            const float Top = 0.4f, Radius = 0.55f;
            Vector3 table = new Vector3(0f, 0f, 0.5f), top = table + Vector3.up * Top;
            Solid.Skin = AsoDemoAtlas.Wood;
            Solid.Disc(top, Radius - 0.008f, Timber, 56, true);
            Solid.Skin = AsoDemoAtlas.White;
            Props.Lathe(table, AsoDemoMesh.Paint(0x4e3a34, 0.3f), 56, new Vector2(Radius - 0.05f, Top - 0.034f), new Vector2(Radius - 0.012f, Top - 0.026f), new Vector2(Radius, Top - 0.014f), new Vector2(Radius - 0.002f, Top - 0.005f), new Vector2(Radius - 0.008f, Top));
            Solid.Lathe(table, Black, 40, new Vector2(0f, Top - 0.034f), new Vector2(Radius - 0.05f, Top - 0.034f));
            Solid.Lathe(table, AsoDemoMesh.Shade(Metal, 0.7f), 32, new Vector2(0.27f, 0.018f), new Vector2(0.268f, 0.028f), new Vector2(0.25f, 0.036f), new Vector2(0.09f, 0.052f), new Vector2(0.05f, 0.08f), new Vector2(0.042f, 0.16f), new Vector2(0.05f, 0.3f), new Vector2(0.11f, Top - 0.034f));

            // Dark at the foot, and the shade of the top reaches a little past its edge.
            AsoDemoShadow shade = AsoDemoShadow.Round(table + Vector3.up * 0.018f, 0.27f, 0.52f, 0.3f);
            shade.Rings = new[] { (-0.004f, 0.3f), (0.03f, 0.5f), (0.25f, 0.6f), (0.36f, 0.8f), (0.54f, 1f) };
            Shadows.Add(shade);

            // One group beside the middle, so that nothing stands before the controls.
            Mug(top + new Vector3(0.13f, 0f, -0.14f), 28f, Cream);
            Remote(top + new Vector3(0.28f, 0f, -0.17f), -24f);
        }

        private void Mug(Vector3 foot, float turn, Color32 colour)
        {
            Props.Place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            Props.Kind = Under(Glaze, 1f);
            Props.Lathe(Vector3.zero, colour, 28, new Vector2(0.0385f, 0f), new Vector2(0.0395f, 0.001f), new Vector2(0.041f, 0.005f), new Vector2(0.0423f, 0.018f), new Vector2(0.0425f, 0.045f), new Vector2(0.042f, 0.09f), new Vector2(0.0405f, 0.0925f), new Vector2(0.0385f, 0.09f), new Vector2(0.038f, 0.074f));
            Props.Kind = Vector4.zero;
            Props.Lathe(Vector3.up * 0.076f, AsoDemoMesh.Paint(0x4a2630, 0.7f), 28, new Vector2(0.0385f, 0f), new Vector2(0f, 0f));
            Props.Kind = Under(Glaze, 1f);
            Props.Tube(Enumerable.Range(0, 11).Select(i => i * Mathf.PI / 10f).Select(t => new Vector3(0.0395f + 0.031f * Mathf.Sin(t), 0.049f + 0.026f * Mathf.Cos(t), 0f)).ToArray(), 0.0058f, colour, 8);
            Props.Place = Matrix4x4.identity;
            Props.Kind = Vector4.zero;
            Shadows.Add(AsoDemoShadow.Round(foot, 0.039f, 0.035f, 0.22f));
        }

        private void Remote(Vector3 foot, float turn)
        {
            Props.Place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            Props.Bevel(Vector3.up * 0.009f, new Vector3(0.044f, 0.018f, 0.165f), 0.005f, Black);
            Props.Lathe(new Vector3(0f, 0.018f, 0.03f), Metal, 20, new Vector2(0.0155f, 0f), new Vector2(0.0145f, 0.0022f), new Vector2(0.0095f, 0.0014f), new Vector2(0f, 0.0008f));
            Props.Lathe(new Vector3(0f, 0.018f, 0.066f), Rose, 12, new Vector2(0.005f, 0f), new Vector2(0.0042f, 0.0018f), new Vector2(0f, 0.002f));
            for (int i = 0; i < 6; i++) Props.Lathe(new Vector3((i % 2 - 0.5f) * 0.018f, 0.018f, -0.004f - i / 2 * 0.017f), Metal, 10, new Vector2(0.005f, 0f), new Vector2(0.0042f, 0.0016f), new Vector2(0f, 0.0018f));
            Props.Place = Matrix4x4.identity;
            Shadows.Add(new AsoDemoShadow { Spot = foot, Turn = turn, Half = new Vector2(0.021f, 0.0815f), Corner = 0.006f, Reach = 0.016f, Dark = 0.25f });
        }

        // A plate with a rocker. The gap around the rocker glows in the dark, so that it can be found.
        private void Switch()
        {
            Props.Pad(SwitchSpot, OnBack, SwitchPlate, 0.013f, 0.008f, 0.002f, Metal);
            Tubes.Skin = AsoDemoAtlas.Phosphor;
            Tubes.Pad(SwitchSpot + Vector3.forward * 0.008f, OnBack, new Vector2(0.059f, 0.095f), 0.0125f, 0.0005f, 0.0002f, AsoDemoMesh.Paint(0x3a3048, 0f));
            Tubes.Skin = AsoDemoAtlas.White;
            Props.Pad(SwitchSpot + Vector3.forward * 0.0086f, OnBack, new Vector2(0.049f, 0.085f), 0.0075f, 0.006f, 0.002f, Cream);
        }

        private void WindowSeat()
        {
            Solid.Box(new Vector3(-3.83f, 0.05f, -2.42f), new Vector3(0.64f, 0.1f, 1.86f), Black, "dl");
            Board(new Vector3(-3.82f, 0.19f, -2.42f), new Vector3(0.72f, 0.18f, 1.94f), 0.01f, 2);
            Color32 cloth = AsoDemoMesh.Paint(0x484a72, 0.03f);
            foreach (int i in new[] { 0, 1 })
            {
                Vector3 spot = new Vector3(-3.83f, 0.345f, -2.9f + i * 0.96f), size = new Vector3(0.68f, 0.13f, 0.95f);
                Solid.Skin = AsoDemoAtlas.Fabric;
                Solid.Soft(spot, size, 0.045f, cloth, 1, 0.022f, "d");
                Solid.Skin = AsoDemoAtlas.White;
                Props.Skin = AsoDemoAtlas.Fabric;
                Props.Kind = Under(Line, 0.6f);
                Props.Piping(spot, size, 0.045f, 1, 1f, AsoDemoMesh.Paint(0x484a72, 0f));
                Props.Kind = Vector4.zero;
                Props.Skin = AsoDemoAtlas.White;
            }
        }

        private void Bar()
        {
            const float Long = 2.6f;
            // The slabs behind the sign are plain.
            for (int i = 0; i < 5; i++) Slabs(new Vector3(X, 0f, (i - 2) * 1.43f), OnBar, 1.41f, CoolWall, i == 2 || i == 3);
            Solid.Box(new Vector3(X - 0.25f, 0.54f, CounterSpot), new Vector3(0.5f, 0.88f, Long - 0.1f), Deep, "dr");
            Solid.Box(new Vector3(X - 0.21f, 0.06f, CounterSpot), new Vector3(0.42f, 0.12f, Long - 0.2f), Black, "dr");
            for (int i = 0; i < 4; i++) Slab(new Vector3(X - 0.5f, 0.53f, CounterSpot + (i - 1.5f) * 0.625f), OnBar, new Vector2(0.612f, 0.8f), 0.022f, Panel, 0.008f);
            // An end board from the floor to the top closes each end, and carries the top where it reaches past the case.
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(X - 0.261f, 0.486f, CounterSpot + side * (Long / 2f - 0.035f)), new Vector3(0.522f, 0.972f, 0.03f), Panel, "dru");
            // It ends before the slabs of the wall, so that the gaps between them do not cut into its back edge.
            Board(new Vector3(X - 0.3575f, Counter - 0.024f, CounterSpot), new Vector3(0.645f, 0.048f, Long + 0.06f), 0.009f, 2);
            for (int i = 0; i < 3; i++) Stool(new Vector3(X - 1.02f, 0f, -0.08f + i * 0.78f));

            TeaTray(new Vector3(X - 0.36f, Counter, 0.95f));
            foreach (Vector3 lamp in Pendants)
            {
                Props.Tube(new[] { lamp + Vector3.up * 0.02f, new Vector3(lamp.x, 3.44f, lamp.z) }, 0.004f, Black, 6);
                Props.Lathe(new Vector3(lamp.x, 3.42f, lamp.z), Black, 18, new Vector2(0.004f, -0.004f), new Vector2(0.045f, 0f), new Vector2(0.05f, 0.006f), new Vector2(0.05f, 0.02f));
                // The shade is open below, with a rolled rim. Its inner side shows the light of the bulb and goes out with it.
                Props.Lathe(lamp, AsoDemoMesh.Paint(0x2b2740, 0.35f), 48, new Vector2(0.117f, -0.097f), new Vector2(0.1185f, -0.1015f), new Vector2(0.122f, -0.1035f), new Vector2(0.1255f, -0.1015f), new Vector2(0.127f, -0.097f), new Vector2(0.1245f, -0.0935f), new Vector2(0.113f, -0.055f), new Vector2(0.075f, -0.012f), new Vector2(0.026f, 0.006f), new Vector2(0.02f, 0.012f), new Vector2(0.018f, 0.04f), new Vector2(0.01f, 0.045f), new Vector2(0f, 0.045f));
                Tubes.Lathe(lamp, AsoDemoMesh.Paint(0xf2b98a, 0f), 48,
                    new[] { new Vector2(0f, -0.008f), new Vector2(0.04f, -0.011f), new Vector2(0.072f, -0.018f), new Vector2(0.094f, -0.036f), new Vector2(0.108f, -0.058f), new Vector2(0.117f, -0.097f) },
                    new[] { 1f, 0.96f, 0.82f, 0.64f, 0.48f, 0.34f });
                Tubes.Ball(lamp + Vector3.down * 0.062f, new Vector2(0.036f, 0.036f), WarmTube, 18, 10);
            }
            Neon();
        }

        // The mascot as a neon sign: one bent tube for the outline and one for each eye, held off the wall on standoffs.
        // The drawing is 46 by 48 cells and is seen from the room, so its x runs along -z.
        private void Neon()
        {
            const float Wide = 0.9f, Off = 0.055f, Thick = 0.012f, Cell = Wide / 46f;
            const int Steps = 144;
            int[] from = { 7, 6, 4, 4, 3, 3, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 4, 4, 6, 7 };
            int[] to = { 13, 17, 19, 22, 24, 26, 28, 30, 31, 33, 34, 36, 37, 38, 40, 41, 42, 43, 44, 45, 45, 46, 46, 46, 46, 46, 46, 45, 45, 44, 43, 42, 41, 40, 38, 37, 36, 34, 33, 31, 30, 28, 26, 24, 22, 19, 17, 13 };
            Color32 glass = AsoDemoMesh.Paint(0xff6cb2, 0f), steel = AsoDemoMesh.Shade(Metal, 0.7f);
            Vector3 At(float x, float y, float off = 0f) { return NeonSpot + new Vector3(off, (24f - y) * Cell, (23f - x) * Cell); }
            bool Inside(float x, float y)
            {
                int row = Mathf.FloorToInt(y);
                return row >= 0 && row < 48 && x >= from[row] && x <= to[row];
            }
            // How far the drawing reaches from its middle in each direction. Glass bends in curves, so the steps of the drawing are smoothed away.
            float[] reach = new float[Steps];
            Vector2 Way(int i) { return new Vector2(Mathf.Cos(i * Mathf.PI * 2f / Steps), Mathf.Sin(i * Mathf.PI * 2f / Steps)); }
            for (int i = 0; i < Steps; i++) while (Inside(20f + Way(i).x * (reach[i] + 0.1f), 24f + Way(i).y * (reach[i] + 0.1f))) reach[i] += 0.1f;
            for (int pass = 0; pass < 18; pass++) reach = Enumerable.Range(0, Steps).Select(i => (reach[(i + Steps - 1) % Steps] + 2f * reach[i] + reach[(i + 1) % Steps]) / 4f).ToArray();
            Vector3 Outline(int i)
            {
                Vector2 at = new Vector2(20f, 24f) + Way(i % Steps) * (reach[i % Steps] - 0.6f);
                return At(at.x, at.y);
            }
            Tubes.Kind = new Vector4(1f, 1f, 0f, 0f);
            Tubes.Tube(Enumerable.Range(0, Steps + 1).Select(Outline).ToArray(), Thick, glass, 8);
            Vector2[] eyes = { new Vector2(13.5f, 22f), new Vector2(28.5f, 22f) };
            foreach (Vector2 eye in eyes)
            {
                Tubes.Tube(Enumerable.Range(0, 21).Select(i => i * Mathf.PI / 10f).Select(t => At(eye.x + 2.5f * Mathf.Sin(t), eye.y + 4.5f * Mathf.Cos(t))).ToArray(), Thick * 0.9f, glass, 8);
            }
            Tubes.Kind = Vector4.zero;
            void Standoff(Vector3 tube)
            {
                Vector3 wall = tube + Vector3.right * Off;
                Turned(wall, OnBar, steel, 8, new Vector2(0.011f, 0f), new Vector2(0.011f, 0.003f), new Vector2(0.004f, 0.004f), new Vector2(0.004f, Off - Thick - 0.002f), new Vector2(0.007f, Off - Thick - 0.002f), new Vector2(0.007f, Off - Thick * 0.2f));
            }
            foreach (int i in new[] { 0, 20, 38, 56, 72, 90, 108, 126 }) Standoff(Outline(i));
            foreach (Vector2 eye in eyes) Standoff(At(eye.x, eye.y + 4.5f));
            Halos.Halo(NeonSpot + Vector3.left * 0.05f, 0.8f, AsoDemoMesh.Paint(0xff5aa8, 0.05f), sign: true);
        }

        private void Stool(Vector3 foot)
        {
            Color32 steel = AsoDemoMesh.Shade(Metal, 0.62f);
            Loose.Lathe(foot, steel, 32, new Vector2(0.185f, 0f), new Vector2(0.185f, 0.006f), new Vector2(0.182f, 0.009f), new Vector2(0.06f, 0.026f), new Vector2(0.03f, 0.042f), new Vector2(0.024f, 0.07f), new Vector2(0.024f, 0.6f), new Vector2(0.06f, 0.63f), new Vector2(0.15f, 0.636f));
            // The ring for the feet on its three arms.
            Loose.Place = Matrix4x4.TRS(foot + Vector3.up * 0.26f, OnCeiling, Vector3.one);
            Loose.Ring(Vector3.zero, 0.135f, 0.012f, steel, 32);
            Loose.Place = Matrix4x4.identity;
            for (int i = 0; i < 3; i++) Loose.Tube(new[] { foot + Vector3.up * 0.26f, foot + Vector3.up * 0.26f + Quaternion.Euler(0f, i * 120f + 30f, 0f) * Vector3.forward * 0.135f }, 0.009f, steel, 8);
            Color32 cloth = AsoDemoMesh.Paint(0x4a4c74, 0.04f);
            Loose.Skin = AsoDemoAtlas.Fabric;
            Loose.Lathe(foot, cloth, 48, new Vector2(0.15f, 0.636f), new Vector2(0.178f, 0.64f), new Vector2(0.19f, 0.655f), new Vector2(0.19f, 0.685f), new Vector2(0.18f, 0.702f));
            Loose.Disc(foot + Vector3.up * 0.71f, 0.1f, cloth, 48);
            Loose.Lathe(foot, cloth, 48, new Vector2(0.18f, 0.702f), new Vector2(0.15f, 0.708f), new Vector2(0.1f, 0.71f));
            Loose.Kind = Under(Line, 0.8f);
            Loose.Tube(Enumerable.Range(0, 49).Select(i => i * Mathf.PI / 24f).Select(t => foot + new Vector3(0.183f * Mathf.Cos(t), 0.7f, 0.183f * Mathf.Sin(t))).ToArray(), 0.005f, AsoDemoMesh.Paint(0x4a4c74, 0f), 5);
            Loose.Kind = Vector4.zero;
            Loose.Skin = AsoDemoAtlas.White;
            Shadows.Add(AsoDemoShadow.Round(foot, 0.183f, 0.17f, 0.34f));
        }

        // A teapot and two cups on a tray.
        private void TeaTray(Vector3 foot)
        {
            const float Wide = 0.27f, Long = 0.42f, Lip = 0.012f;
            Color32 glaze = AsoDemoMesh.Paint(0x4d7486, 0.5f), clay = AsoDemoMesh.Paint(0x2b2740, 0.35f);
            Quaternion turn = Quaternion.Euler(0f, 14f, 0f);
            Matrix4x4 tray = Matrix4x4.TRS(foot, turn, Vector3.one);
            Shadows.Add(new AsoDemoShadow { Spot = foot, Turn = 14f, Half = new Vector2(Wide, Long) / 2f, Corner = 0.004f, Reach = 0.035f, Dark = 0.25f });
            Props.Place = tray;
            Props.Bevel(new Vector3(0f, 0.007f, 0f), new Vector3(Wide, 0.01f, Long), 0.002f, Lacquer);
            Color32 worn = AsoDemoMesh.Shade(Lacquer, 1.8f);
            Props.Frame(new Vector2(Wide, Long), Lacquer, new Vector2(0f, 0.002f), new Vector2(0f, 0.025f));
            Props.Frame(new Vector2(Wide, Long), worn, new Vector2(0f, 0.025f), new Vector2(0.003f, 0.028f), new Vector2(Lip - 0.003f, 0.028f), new Vector2(Lip, 0.025f));
            Props.Frame(new Vector2(Wide, Long), Lacquer, new Vector2(Lip, 0.025f), new Vector2(Lip, 0.012f));
            Props.Place = tray * Matrix4x4.TRS(new Vector3(0.01f, 0.012f, 0.075f), Quaternion.Euler(0f, 205f, 0f), Vector3.one);
            Props.Pool(Vector3.up * 0.0006f, 0.04f, 0.095f, Lacquer);
            Props.Kind = Under(Glaze, 1f);
            Props.Lathe(Vector3.zero, glaze, 32, new Vector2(0.036f, 0f), new Vector2(0.038f, 0.004f), new Vector2(0.05f, 0.0085f), new Vector2(0.0605f, 0.016f), new Vector2(0.0695f, 0.027f), new Vector2(0.075f, 0.04f), new Vector2(0.0755f, 0.053f), new Vector2(0.0715f, 0.067f), new Vector2(0.062f, 0.08f), new Vector2(0.044f, 0.0915f), new Vector2(0.04f, 0.0925f));
            Props.Kind = Vector4.zero;
            Props.Lathe(Vector3.up * 0.0925f, clay, 28, new Vector2(0.041f, 0f), new Vector2(0.041f, 0.003f), new Vector2(0.036f, 0.007f), new Vector2(0.012f, 0.012f), new Vector2(0.006f, 0.016f), new Vector2(0.0105f, 0.024f), new Vector2(0.008f, 0.03f), new Vector2(0f, 0.032f));
            // The spout grows out of the body and bends twice.
            Props.Kind = Under(Glaze, 1f);
            Props.Tube(Enumerable.Range(0, 11).Select(i => i / 10f).Select(t => new Vector3(0.05f + 0.074f * t, 0.036f + 0.062f * Mathf.SmoothStep(0f, 1f, t * 0.55f + 0.45f * t * t), 0f)).ToArray(), 0.021f, glaze, 12, 0.0058f);
            Props.Kind = Vector4.zero;
            Props.Tube(Enumerable.Range(0, 15).Select(i => i * Mathf.PI / 14f).Select(t => new Vector3(0.056f * Mathf.Cos(t), 0.08f + 0.085f * Mathf.Sin(t), 0f)).ToArray(), 0.0048f, clay, 8);
            foreach (Vector3 spot in new[] { new Vector3(-0.062f, 0.012f, -0.075f), new Vector3(0.05f, 0.012f, -0.125f) })
            {
                Props.Place = tray * Matrix4x4.Translate(spot);
                Props.Pool(Vector3.up * 0.0006f, 0.02f, 0.042f, Lacquer);
                Props.Kind = Under(Glaze, 1f);
                Props.Lathe(Vector3.zero, glaze, 24, new Vector2(0.019f, 0f), new Vector2(0.02f, 0.005f), new Vector2(0.029f, 0.014f), new Vector2(0.034f, 0.034f), new Vector2(0.0345f, 0.054f), new Vector2(0.033f, 0.0555f), new Vector2(0.0315f, 0.054f), new Vector2(0.03f, 0.042f));
                Props.Kind = Vector4.zero;
                Props.Lathe(Vector3.up * 0.043f, AsoDemoMesh.Paint(0x6e5a34, 0.7f), 24, new Vector2(0.031f, 0f), new Vector2(0f, 0f));
            }
            Props.Place = Matrix4x4.identity;
        }

        // A round bar on two feet.
        private void Handle(Vector3 center, Quaternion turn, float wide, Color32 metal, float thick = 0.0055f, float reach = 0.028f)
        {
            Vector3 along = turn * Vector3.right * wide / 2f, off = turn * Vector3.back * reach;
            Props.Tube(new[] { center - along + off, center + off, center + along + off }, thick, metal, 12);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 foot = center + along * side * 0.82f;
                Props.Ball(center + along * side + off, Vector2.one * thick, metal, 12, 6);
                Props.Tube(new[] { foot, foot + off }, thick * 0.7f, metal, 10);
                Turned(foot, turn, metal, 14, new Vector2(thick * 1.6f, 0f), new Vector2(thick * 1.5f, thick * 0.4f), new Vector2(thick * 0.7f, thick * 0.6f));
            }
        }

        private void BackWall()
        {
            // The slabs behind the picture and the sign are plain.
            for (int i = 0; i < 3; i++) Slabs(new Vector3(-3.2f + i * 1.95f, 0f, -Z), OnBack, 1.93f, Wall, i == 1);
            Slab(new Vector3(2.35f, 2.96f, -Z), OnBack, new Vector2(1.34f, 0.92f), 0.03f, Deep);
            Slab(new Vector3(3.61f, 1.78f, -Z), OnBack, new Vector2(1.14f, 3.28f), 0.03f, Wall, plain: true);

            Vector3 door = new Vector3(2.35f, 0f, -Z);
            Solid.Box(door + new Vector3(0f, 1.2f, 0.02f), new Vector3(1.2f, 2.36f, 0.04f), Black, "df");
            Color32 frame = AsoDemoMesh.Shade(Metal, 0.6f), leaves = AsoDemoMesh.Shade(Panel, 0.75f);
            foreach (int side in new[] { -1, 1 })
            {
                Solid.Bevel(door + new Vector3(side * 0.625f, 1.2f, 0.06f), new Vector3(0.07f, 2.4f, 0.12f), 0.01f, frame);
                // Each leaf is a frame with two sheets set into it.
                Vector3 leaf = door + new Vector3(side * 0.2945f, 0f, 0f);
                foreach (int edge in new[] { -1, 1 }) Solid.Bevel(leaf + new Vector3(edge * 0.247f, 1.18f, 0.06f), new Vector3(0.085f, 2.32f, 0.045f), 0.006f, leaves);
                foreach ((float y, float tall) in new[] { (0.09f, 0.14f), (1.08f, 0.12f), (2.28f, 0.12f) }) Solid.Bevel(leaf + new Vector3(0f, y, 0.059f), new Vector3(0.42f, tall, 0.043f), 0.006f, leaves);
                foreach ((float y, float tall) in new[] { (0.59f, 0.9f), (1.68f, 1.12f) })
                {
                    Solid.Card(leaf + new Vector3(0f, y, 0.055f), OnBack, new Vector2(0.42f, tall), Cut(AsoDemoAtlas.Steel, new Vector2(0.42f, tall) / 1.6f), AsoDemoMesh.Shade(leaves, 0.85f));
                }
                Handle(door + new Vector3(side * 0.048f, 1.08f, 0.0825f), Upright, 0.5f, AsoDemoMesh.Paint(0xc3c6dc, 0.7f), 0.012f, 0.05f);
            }
            Solid.Bevel(door + new Vector3(0f, 2.44f, 0.065f), new Vector3(1.34f, 0.11f, 0.13f), 0.01f, frame);
            Props.Slab(door + new Vector3(0f, 0f, 0.1f), OnFloor, new Vector2(1.18f, 0.12f), 0.008f, Metal);
            Props.Bevel(LinkSpot + Vector3.back * 0.011f, new Vector3(Link.x + 0.024f, Link.y + 0.024f, 0.022f), 0.004f, AsoDemoMesh.Paint(0x1c1828, 0.08f), worn: 1f);
            Tubes.Card(LinkSpot + Vector3.forward * 0.001f, OnBack, Link, AsoDemoAtlas.Link, AsoDemoMesh.Paint(0xffffff, 0f));
            Switch();
        }

        private void FramedPicture()
        {
            const float Bar = 0.035f, Deepness = 0.03f;
            float z = PictureSpot.z + 0.006f;
            Solid.Card(PictureSpot, OnBack, Picture, AsoDemoAtlas.Picture, White);
            foreach (int side in new[] { -1, 1 })
            {
                Props.Bevel(new Vector3(PictureSpot.x + side * (Picture.x + Bar) / 2f, PictureSpot.y, z), new Vector3(Bar, Picture.y + 2f * Bar, Deepness), 0.006f, Black);
                Props.Bevel(new Vector3(PictureSpot.x, PictureSpot.y + side * (Picture.y + Bar) / 2f, z), new Vector3(Picture.x, Bar, Deepness), 0.006f, Black);
            }
        }

        // A low cupboard with two lamps, one on each side of the picture.
        private void Sideboard()
        {
            const float Top = 0.66f, Middle = Cupboard;
            Solid.Box(new Vector3(Middle, 0.4f, -Z + 0.225f), new Vector3(2.44f, 0.46f, 0.41f), Black, "f");
            Props.Kind = Under(Line, 0.35f);
            Board(new Vector3(Middle, Top - 0.016f, -Z + 0.245f), new Vector3(2.5f, 0.032f, 0.45f), 0.006f, 0);
            Props.Kind = Vector4.zero;
            Board(new Vector3(Middle, 0.156f, -Z + 0.245f), new Vector3(2.5f, 0.032f, 0.45f), 0.006f, 0);
            for (int i = 0; i < 4; i++)
            {
                Vector3 front = new Vector3(Middle + (i - 1.5f) * 0.61f, 0.4f, -Z + 0.43f);
                Slab(front, OnBack, new Vector2(0.602f, 0.446f), 0.022f, Panel, 0.006f);
                Handle(front + new Vector3(i % 2 == 0 ? 0.24f : -0.24f, 0.12f, 0.022f), Upright, 0.12f, Metal);
            }
            foreach (int x in new[] { -1, 1 }) foreach (float z in new[] { 0.09f, 0.4f }) Props.Lathe(new Vector3(Middle + x * 1.1f, 0f, -Z + z), Metal, 12, new Vector2(0.012f, 0f), new Vector2(0.015f, 0.003f), new Vector2(0.021f, 0.142f));
            LavaLamp(LavaSpot);

            // The shade is a cone of cloth, open above and below: brightest at the height of the bulb, and brighter inside.
            Vector3 lamp = new Vector3(Middle - 0.9f, Top, -Z + 0.24f);
            Props.Lathe(lamp, Cream, 32, new Vector2(0.074f, 0f), new Vector2(0.075f, 0.004f), new Vector2(0.071f, 0.012f), new Vector2(0.03f, 0.024f), new Vector2(0.02f, 0.05f), new Vector2(0.014f, 0.12f), new Vector2(0.012f, 0.25f), new Vector2(0.018f, 0.255f), new Vector2(0.018f, 0.275f));
            Tubes.Lathe(lamp + Vector3.up * 0.205f, AsoDemoMesh.Paint(0xeab084, 1f), 40,
                new[] { new Vector2(0.128f, 0f), new Vector2(0.126f, 0.012f), new Vector2(0.118f, 0.075f), new Vector2(0.107f, 0.15f), new Vector2(0.1045f, 0.153f), new Vector2(0.102f, 0.15f), new Vector2(0.113f, 0.075f), new Vector2(0.121f, 0.012f), new Vector2(0.1225f, 0.002f), new Vector2(0.128f, 0f) },
                new[] { 0.5f, 0.74f, 1f, 0.72f, 0.55f, 0.86f, 1.08f, 0.9f, 0.6f, 0.5f });
            Tubes.Ball(lamp + Vector3.up * 0.3f, new Vector2(0.027f, 0.034f), AsoDemoMesh.Paint(0xffe9cf, 1f), 16, 8);
            Halos.Halo(lamp + Vector3.up * 0.28f, 0.4f, AsoDemoMesh.Paint(0xff9a62, 0.14f));
            Shadows.Add(AsoDemoShadow.Round(lamp, 0.074f, 0.03f, 0.35f));
        }

        // A glass bottle of slow wax on a spun base. The shader moves the wax inside the glass; it stays on as a night light.
        private void LavaLamp(Vector3 foot)
        {
            const float Glass = 0.15f;
            Color32 metal = AsoDemoMesh.Paint(0x6c6e88, 0.75f);
            Props.Lathe(foot, metal, 32, new Vector2(0.082f, 0f), new Vector2(0.084f, 0.005f), new Vector2(0.08f, 0.012f), new Vector2(0.046f, 0.085f), new Vector2(0.044f, 0.097f), new Vector2(0.065f, 0.158f), new Vector2(0.0675f, 0.166f), new Vector2(0.064f, 0.168f), new Vector2(0.0605f, 0.164f), new Vector2(0.059f, 0.152f));
            Props.Lathe(foot, metal, 32, new Vector2(0.0425f, 0.44f), new Vector2(0.0445f, 0.446f), new Vector2(0.044f, 0.452f), new Vector2(0.0405f, 0.48f), new Vector2(0.036f, 0.5f), new Vector2(0.031f, 0.512f), new Vector2(0.024f, 0.519f), new Vector2(0.013f, 0.5225f), new Vector2(0f, 0.5235f));
            // The shader gets the height of the bottom of the glass and the place of its axis.
            Tubes.Kind = new Vector4(2f, foot.y + Glass, foot.x, foot.z);
            Tubes.Lathe(foot, AsoDemoMesh.Paint(0xff5a8c, 0f), 32, new Vector2(0.059f, Glass), new Vector2(0.066f, 0.175f), new Vector2(0.0715f, 0.205f), new Vector2(0.074f, 0.24f), new Vector2(0.0725f, 0.28f), new Vector2(0.067f, 0.33f), new Vector2(0.058f, 0.38f), new Vector2(0.048f, 0.425f), new Vector2(0.0425f, 0.45f));
            Tubes.Kind = Vector4.zero;
            Halos.Halo(foot + Vector3.up * 0.24f, 0.36f, AsoDemoMesh.Paint(0xff4f96, 0.035f), night: true);
            Shadows.Add(AsoDemoShadow.Round(foot, 0.082f, 0.03f, 0.35f));
        }

        private void Plant(Vector3 foot, float height, int leaves, Color32 pot)
        {
            float size = Mathf.Min(height * 0.25f, 0.34f);
            Props.Lathe(foot, pot, 28, new Vector2(size * 0.48f, 0f), new Vector2(size * 0.52f, size * 0.03f), new Vector2(size * 0.71f, size * 0.9f), new Vector2(size * 0.73f, size * 0.94f), new Vector2(size * 0.71f, size * 0.97f), new Vector2(size * 0.66f, size * 0.95f), new Vector2(size * 0.63f, size * 0.82f));
            Props.Lathe(foot, Soil, 20, new Vector2(size * 0.65f, size * 0.84f), new Vector2(0f, size * 0.86f));
            for (int i = 0; i < leaves; i++)
            {
                float t = (float)i / leaves, turn = i * 137.5f + Some(0f, 16f);
                Vector3 root = foot + Vector3.up * size * 0.84f + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * size * 0.22f;
                Props.Kind = Under(Glaze, 0.25f);
                Props.Leaf(root, turn, height * (0.98f - 0.42f * t), 0.18f + 0.95f * t, height * 0.27f, LeafGreen);
                Props.Kind = Vector4.zero;
            }
        }
    }
}
