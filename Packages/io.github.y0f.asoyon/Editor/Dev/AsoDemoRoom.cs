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

        public readonly AsoDemoMesh Solid = new AsoDemoMesh { Edges = false };
        public readonly AsoDemoMesh Floor = new AsoDemoMesh();
        public readonly AsoDemoMesh Props = new AsoDemoMesh();
        // The sign at the door with the address of the source.
        public static readonly Vector3 LinkSpot = new Vector3(3.45f, 1.62f, -Z + 0.03f);
        public static readonly Vector2 Link = new Vector2(0.76f, 0.38f);
        public static readonly Vector2 Picture = new Vector2(0.66f, 0.654f);
        public static readonly Vector3 PictureSpot = new Vector3(-3.2f, 2.14f, -Z + 0.044f);
        // The foot of the projector with the model of the city.
        public static readonly Vector3 ModelSpot = new Vector3(-2.62f, 0f, -3.1f);
        public static readonly Vector3 LampSpot = new Vector3(-0.14f, 0.472f, 0.74f);

        public readonly AsoDemoMesh Tubes = new AsoDemoMesh();
        public readonly AsoDemoMesh Halos;
        public readonly AsoDemoMesh Glass = new AsoDemoMesh();

        private readonly Random random = new Random(5);

        // A sheet of the painted metal without its seams and bolts.
        private static readonly Rect Steel = AsoDemoAtlas.Inside(AsoDemoAtlas.Metal, 0.05f, 0.36f, 0.55f, 0.58f);
        private static readonly Rect Louvres = AsoDemoAtlas.Inside(AsoDemoAtlas.Metal, 0.006f, 0.006f, 0.988f, 0.299f);
        private static readonly Rect Hatch = AsoDemoAtlas.Inside(AsoDemoAtlas.Metal, 0.658f, 0.316f, 0.336f, 0.336f);
        // The levels on the sound screen without its border.
        private static readonly Rect Levels = AsoDemoAtlas.Inside(AsoDemoAtlas.Meters, 0.04f, 0.08f, 0.93f, 0.66f);

        // The way a card or a slab on each side of the room is turned.
        private static readonly Quaternion OnFront = Quaternion.identity;
        private static readonly Quaternion OnBack = Quaternion.Euler(0f, 180f, 0f);
        private static readonly Quaternion OnBar = Quaternion.Euler(0f, 90f, 0f);
        private static readonly Quaternion OnCeiling = Quaternion.Euler(-90f, 0f, 0f);
        private static readonly Quaternion OnFloor = Quaternion.Euler(90f, 0f, 0f);

        private static readonly Color32 Wall = AsoDemoMesh.Paint(0x716f92, 0.12f);
        private static readonly Color32 CoolWall = AsoDemoMesh.Paint(0x55808f, 0.14f);
        private static readonly Color32 Deep = AsoDemoMesh.Paint(0x4a4768, 0.18f);
        private static readonly Color32 Panel = AsoDemoMesh.Paint(0x666486, 0.34f);
        private static readonly Color32 Black = AsoDemoMesh.Paint(0x1c1828, 0.24f);
        private static readonly Color32 Metal = AsoDemoMesh.Paint(0x747892, 0.42f);
        private static readonly Color32 Timber = AsoDemoMesh.Paint(0x5e4350, 0.16f);
        private static readonly Color32 Velvet = AsoDemoMesh.Paint(0x3f4a86, 0.03f);
        private static readonly Color32 Rose = AsoDemoMesh.Paint(0xd8649c, 0.04f);
        private static readonly Color32 Cream = AsoDemoMesh.Paint(0xc9b9c4, 0.12f);
        private static readonly Color32 Amber = AsoDemoMesh.Paint(0xd98a4e, 0.06f);
        private static readonly Color32 Teal = AsoDemoMesh.Paint(0x3d8796, 0.22f);
        private static readonly Color32 Yellow = AsoDemoMesh.Paint(0xd8dc3a, 0.12f);
        private static readonly Color32 White = AsoDemoMesh.Paint(0xffffff, 0.04f);
        private static readonly Color32 LeafGreen = AsoDemoMesh.Paint(0xc4ffcf, 0.10f);

        // Alpha is the light they emit in the bake.
        private static readonly Color32 PinkTube = AsoDemoMesh.Paint(0xff4fa8, 1f);
        private static readonly Color32 CyanTube = AsoDemoMesh.Paint(0x7fe3f2, 0.8f);
        private static readonly Color32 WarmTube = AsoDemoMesh.Paint(0xffc48c, 1f);

        public AsoDemoRoom(AsoDemoMesh halos)
        {
            Halos = halos;
            Shell();
            Ceiling();
            CableTray();
            Traces();
            WindowWall();
            ScreenWall();
            FramedPicture();
            Sofa();
            Table();
            WindowSeat();
            BarWall();
            Bar();
            Shelves();
            Rack();
            BackWall();
            CityModel();
            Plants();
        }

        // The front has a place in the light map, the narrow edges get their light per vertex. They are dark, so that seams look like gaps.
        private void Slab(Vector3 back, Quaternion turn, Vector2 size, float deep, Color32 colour, float bevel = 0.014f, Rect? picture = null)
        {
            Solid.Card(back + turn * Vector3.back * deep, turn, size - Vector2.one * bevel * 2f, picture ?? (colour.Equals(Wall) || colour.Equals(CoolWall) ? Cut(AsoDemoAtlas.Concrete, size / 1.6f) : Cut(Steel, size)), colour);
            Props.Rim(back, turn, size, deep, bevel, AsoDemoMesh.Shade(colour, 0.5f));
        }

        // Any piece of a surface, mirrored at random, so that no two slabs look the same. The share is the size of the slab in pictures.
        private Rect Cut(Rect whole, Vector2 share)
        {
            float wide = Mathf.Min(share.x, 1f), high = Mathf.Min(share.y, 1f);
            float x = (1f - wide) * (float)random.NextDouble(), y = (1f - high) * (float)random.NextDouble();
            bool across = random.Next(2) == 0, over = random.Next(2) == 0;
            return AsoDemoAtlas.Inside(whole, across ? x + wide : x, over ? y + high : y, across ? -wide : wide, over ? -high : high);
        }

        // A steel slab with a bolt in each corner. Concrete has the holes of its ties instead.
        private void Plate(Vector3 back, Quaternion turn, Vector2 size, float deep, Color32 colour)
        {
            Slab(back, turn, size, deep, colour);
            Bolts(back + turn * Vector3.back * deep, turn, size / 2f - Vector2.one * 0.07f);
        }

        private void Bolts(Vector3 center, Quaternion turn, Vector2 reach)
        {
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int y in new[] { -1, 1 })
                {
                    Props.Place = Matrix4x4.TRS(center + turn * new Vector3(x * reach.x, y * reach.y, 0f), turn * OnCeiling, Vector3.one);
                    Props.Lathe(Vector3.zero, Metal, 6, new Vector2(0.018f, 0f), new Vector2(0.014f, 0.009f), new Vector2(0.014f, 0.009f), new Vector2(0f, 0.009f));
                }
            }
            Props.Place = Matrix4x4.identity;
        }

        // A pipe with clamps at both ends of each straight part.
        private void Conduit(float radius, Color32 colour, params Vector3[] path)
        {
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 along = (path[i + 1] - path[i]).normalized;
                Props.Tube(new[] { path[i], path[i + 1] }, radius, colour, 8);
                if ((path[i + 1] - path[i]).magnitude < 0.3f) continue;
                foreach (Vector3 clamp in new[] { path[i] + along * 0.1f, path[i + 1] - along * 0.1f }) Clamp(clamp, along, radius, radius * 1.45f, 0.014f, 8);
            }
            for (int i = 1; i < path.Length - 1; i++) Props.Ball(path[i], Vector2.one * radius * 1.25f, colour, 8, 6);
        }

        private void Clamp(Vector3 center, Vector3 along, float pipe, float radius, float half, int sides)
        {
            Props.Place = Matrix4x4.TRS(center, Quaternion.FromToRotation(Vector3.up, along), Vector3.one);
            Props.Lathe(Vector3.zero, Metal, sides, new Vector2(pipe, -half), new Vector2(radius, -half), new Vector2(radius, -half), new Vector2(radius, half), new Vector2(radius, half), new Vector2(pipe, half));
            Props.Place = Matrix4x4.identity;
        }

        // A status light. It fades in and out when it has a speed.
        private void Led(Vector3 spot, uint colour, float speed = 0f)
        {
            Halos.Halo(spot, 0.017f, AsoDemoMesh.Paint(colour, 0.9f), speed, (float)random.NextDouble());
        }

        private void Shell()
        {
            Floor.Panel(new Vector3(-X, 0f, -Z), new Vector3(-X, 0f, Z), new Vector3(X, 0f, Z), new Vector3(X, 0f, -Z), AsoDemoMesh.Paint(0x2a2740, 0.9f));
            Solid.Skin = AsoDemoAtlas.Brush;
            Solid.Box(new Vector3(X + 0.05f, Y / 2f, 0f), new Vector3(0.1f, Y, 2f * Z), Wall, "rudbf");
            Solid.Box(new Vector3(0f, Y / 2f, -Z - 0.05f), new Vector3(2f * X, Y, 0.1f), Wall, "fudlr");
            Solid.Box(new Vector3(0f, Y / 2f, Z + 0.05f), new Vector3(2f * X, Y, 0.1f), Deep, "budlr");
            // The room has to be closed, or light from outside enters the bake.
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
            float[] beams = { -2.05f, -0.7f, 0.65f, 2f };
            foreach (float z in beams)
            {
                Solid.Box(new Vector3((Left + Right) / 2f, Y - 0.07f, z), new Vector3(Right - Left, 0.14f, 0.03f), Black, "udlr");
                Solid.Box(new Vector3((Left + Right) / 2f, Y - 0.15f, z), new Vector3(Right - Left, 0.022f, 0.17f), AsoDemoMesh.Shade(Deep, 0.6f), "lr");
            }
            // Slabs between the beams. One field is a grille for the air.
            float[] rows = { Back, -2.05f, -0.7f, 0.65f, 2f, Z };
            for (int row = 0; row < rows.Length - 1; row++)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 spot = new Vector3(Left + (i + 0.5f) * (Right - Left) / 3f, Y, (rows[row] + rows[row + 1]) / 2f);
                    Vector2 size = new Vector2((Right - Left) / 3f - 0.03f, rows[row + 1] - rows[row] - 0.05f);
                    Slab(spot, OnCeiling, size, 0.03f, AsoDemoMesh.Shade(Deep, 0.8f), picture: Cut(AsoDemoAtlas.Concrete, size / 1.6f));
                    if (row != 1 || i != 2) continue;
                    foreach (float x in new[] { -0.4f, 0f, 0.4f }) Solid.Card(spot + new Vector3(x, -0.034f, 0f), OnCeiling, new Vector2(0.4f, 0.4f), AsoDemoAtlas.Grille, Metal);
                }
            }
            // The pipe of the sprinklers rests on the beams and goes up behind the outer two, clear of the light tubes.
            const float PipeX = 1.75f, PipeY = Low + 0.05f, PipeBack = -2.29f, PipeFront = 2.24f;
            Color32 red = AsoDemoMesh.Paint(0x54203a, 0.3f);
            Props.Tube(new[] { new Vector3(PipeX, PipeY, PipeBack), new Vector3(PipeX, PipeY, PipeFront) }, 0.024f, red, 10);
            foreach (float z in new[] { PipeBack, PipeFront })
            {
                Props.Tube(new[] { new Vector3(PipeX, PipeY, z), new Vector3(PipeX, Y, z) }, 0.024f, red, 10);
                Props.Ball(new Vector3(PipeX, PipeY, z), Vector2.one * 0.032f, red, 10, 6);
            }
            foreach (float z in beams) Clamp(new Vector3(PipeX, PipeY, z), Vector3.forward, 0.024f, 0.036f, 0.02f, 10);
            foreach (float z in new[] { -1.4f, 1.3f }) Props.Lathe(new Vector3(PipeX, Low - 0.035f, z), Metal, 10, new Vector2(0f, 0f), new Vector2(0.032f, 0.004f), new Vector2(0.032f, 0.008f), new Vector2(0.009f, 0.012f), new Vector2(0.012f, 0.07f));

            Tube(new Vector3(Left + 0.025f, Low + 0.05f, (Back + Front) / 2f), new Vector3(0.03f, 0.03f, Front - Back), PinkTube);
            // The tube behind the sofa is old: parts of it fail now and then.
            Tubes.Kind = new Vector4(2f, 0f, 0f, 0.91f);
            Tube(new Vector3((Left + Right) / 2f, Low + 0.05f, Back + 0.025f), new Vector3(Right - Left, 0.03f, 0.03f), PinkTube);
            Tubes.Kind = Vector4.zero;
            Tube(new Vector3(Right - 0.025f, Low + 0.05f, (Back + Front) / 2f), new Vector3(0.03f, 0.03f, Front - Back), CyanTube);

            // The air duct between the side walls of the neighbours, with an outlet over the way to the bar.
            Vector3 duct = new Vector3(3.62f, 3.2f, 0f);
            Solid.Tube(new[] { duct + Vector3.back * Z, duct + Vector3.forward * Z }, 0.17f, Metal, 14);
            for (float z = -3f; z < Z; z += 1.2f)
            {
                Props.Tube(new[] { duct + Vector3.forward * (z - 0.022f), duct + Vector3.forward * (z + 0.022f) }, 0.188f, Black, 14);
                foreach (int side in new[] { -1, 1 }) Props.Box(duct + new Vector3(side * 0.178f, 0.12f, z), new Vector3(0.01f, 0.25f, 0.03f), Metal, "u");
            }
            foreach (float z in new[] { -0.6f, 2.4f })
            {
                Props.Bevel(duct + new Vector3(-0.16f, -0.02f, z), new Vector3(0.12f, 0.2f, 0.5f), 0.012f, Black);
                Props.Card(duct + new Vector3(-0.223f, -0.02f, z), OnBar, new Vector2(0.44f, 0.15f), AsoDemoAtlas.Grille, Metal);
            }
            Solid.Card(new Vector3(3.05f, Low - 0.004f, -1.9f), OnCeiling, new Vector2(0.5f, 0.5f), AsoDemoAtlas.Fan, Metal);
            Solid.Card(new Vector3(-2.2f, Low - 0.004f, -3.15f), OnCeiling, new Vector2(0.44f, 0.44f), AsoDemoAtlas.Grille, Metal);
        }

        // Carries the cables from the rack to the loudspeaker and the screen, and to the fuse box at the door.
        private void CableTray()
        {
            const float Side = 3.99f, High = 3.27f, RackZ = -1.53f;
            foreach (int side in new[] { -1, 1 }) Props.Box(new Vector3(Side + side * 0.12f, High, 0f), new Vector3(0.012f, 0.06f, 2f * Z), Metal, "fb");
            for (int i = 0; i < 24; i++) Props.Box(new Vector3(Side, High - 0.02f, -Z + 0.15f + i * 0.3f), new Vector3(0.23f, 0.014f, 0.03f), Metal, "lr");
            for (int i = 0; i < 6; i++) foreach (int side in new[] { -1, 1 }) Props.Tube(new[] { new Vector3(Side + side * 0.12f, High, -3.1f + i * 1.24f), new Vector3(Side + side * 0.12f, 3.44f, -3.1f + i * 1.24f) }, 0.006f, Metal, 5);

            // The light under the tray washes the wall of the bar.
            Tube(new Vector3(Side - 0.1f, High - 0.045f, 0.2f), new Vector3(0.02f, 0.02f, 2f * Z - 0.8f), AsoDemoMesh.Paint(0x4fd8f0, 0.4f));

            Color32[] sleeves = { Black, Rose, Black, Teal, Black };
            Props.Skin = AsoDemoAtlas.Stripes;
            for (int i = 0; i < sleeves.Length; i++)
            {
                float x = Side - 0.08f + i * 0.04f, y = High + 0.004f, thick = i == 2 ? 0.021f : 0.016f;
                Vector3 into = new Vector3(x - 0.02f, 2.15f, RackZ + 0.06f + i * 0.035f);
                Vector3[] drop = { into, new Vector3(x - 0.02f, 2.9f, into.z), new Vector3(x - 0.01f, y - 0.1f, into.z + 0.02f), new Vector3(x, y, into.z + 0.12f) };
                bool ahead = i != 0;
                float end = ahead ? Z - 0.1f : -Z;
                if (!ahead) drop[3].z = into.z - 0.12f;
                IEnumerable<Vector3> path = drop.Concat(AsoDemoMesh.Hang(new Vector3(x, y, drop[3].z), new Vector3(x, y, end), 0.006f, 3).Skip(1));
                // Down the corner, behind the loudspeaker.
                if (ahead) path = path.Concat(new[] { new Vector3(x, y - 0.03f, Z - 0.05f), new Vector3(x, y - 0.12f, Z - 0.035f), new Vector3(x, 0.3f, Z - 0.035f) });
                Props.Tube(path.ToArray(), thick, sleeves[i], 6);
            }
            Props.Skin = AsoDemoAtlas.White;
        }

        // Conducting paint on the slabs, from the rack and from the window to the lamps. It only shows in the dark.
        private void Traces()
        {
            const float High = Y - 0.036f;
            void Trace(params Vector2[] path)
            {
                Vector3[] line = path.Select(at => new Vector3(at.x, High, at.y)).ToArray();
                Halos.PhosphorLine(line, 0.026f, 0.36f);
                foreach (Vector3 end in new[] { line.First(), line.Last() }) Halos.Phosphor(end, Vector3.right * 0.07f, Vector3.forward * 0.07f, 0.9f);
            }
            // All bends lie between two beams, where they can be seen.
            float[] ends = { 3.2f, 1.55f, 2.75f, 0.35f, 3.0f, 1.2f };
            for (int i = 0; i < ends.Length; i++)
            {
                float z = -1.85f + i * 0.13f, x = -2.15f + i * 0.13f;
                Trace(new Vector2(2.6f, z), new Vector2(x + 0.3f, z), new Vector2(x, z + 0.3f), new Vector2(x, ends[i]));
            }
            for (int i = 0; i < 4; i++)
            {
                float z = 3.1f - i * 0.15f, x = 2.3f - i * 0.15f;
                Trace(new Vector2(-0.6f + i * 0.42f, z), new Vector2(x - 0.5f, z), new Vector2(x, z - 0.5f), new Vector2(x, 0.95f - i * 0.45f));
            }
            for (int i = 0; i < 3; i++)
            {
                float z = -0.4f + i * 0.15f, x = -2.6f - i * 0.15f;
                Trace(new Vector2(-3.4f, z), new Vector2(x - 0.3f, z), new Vector2(x, z + 0.3f), new Vector2(x, 2.3f + i * 0.35f));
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
            foreach (float z in new[] { -1.12f, 1.12f }) Solid.Box(new Vector3(-X - 0.10f, (GlassLow + GlassHigh) / 2f, z), new Vector3(0.14f, GlassHigh - GlassLow, 0.07f), Black, "ud");
            foreach (float y in new[] { GlassLow + 0.03f, GlassHigh - 0.03f }) Solid.Box(new Vector3(-X - 0.10f, y, 0f), new Vector3(0.12f, 0.06f, 2f * GlassSide), Black, "lfb");
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(-X - 0.10f, (GlassLow + GlassHigh) / 2f, side * (GlassSide - 0.03f)), new Vector3(0.12f, GlassHigh - GlassLow, 0.06f), Black, "udl");
            // The box of the blind, and the convector under the glass.
            Props.Bevel(new Vector3(-X + 0.07f, 3.385f, 0f), new Vector3(0.14f, 0.11f, 2f * GlassSide + 0.2f), 0.014f, Black);
            foreach (int i in new[] { 0, 1, 2, 3, 4 }) Props.Bevel(new Vector3(-X + 0.07f, 3.385f, (i - 2) * 1.6f), new Vector3(0.155f, 0.125f, 0.05f), 0.01f, Metal);
            for (int i = 0; i < 8; i++)
            {
                Vector3 grille = new Vector3(-X + 0.16f, 0f, -1.18f + i * 0.52f);
                Props.Rim(grille, OnFloor, new Vector2(0.26f, 0.51f), 0.014f, 0.008f, Metal);
                Solid.Card(grille + Vector3.up * 0.014f, OnFloor, new Vector2(0.244f, 0.494f), AsoDemoAtlas.Grille, Metal);
            }
            foreach (int side in new[] { -1, 1 })
            {
                foreach (float y in new[] { 0.42f, 3.06f }) Props.Bevel(new Vector3(-X - 0.09f, y, side * 1.12f), new Vector3(0.165f, 0.12f, 0.09f), 0.01f, Deep);
            }
            // Dim enough to look past.
            Color32 line = AsoDemoMesh.Paint(0xd6608f, 0.25f);
            foreach (int side in new[] { -1, 1 }) Tube(new Vector3(-X + 0.026f, (GlassLow + GlassHigh) / 2f, side * (GlassSide + 0.05f)), new Vector3(0.012f, GlassHigh - GlassLow + 0.1f, 0.014f), line);
            Tube(new Vector3(-X + 0.026f, GlassHigh + 0.05f, 0f), new Vector3(0.012f, 0.014f, 2f * GlassSide + 0.1f), line);
            Glass.Panel(new Vector3(-X - 0.1f, GlassLow, -GlassSide), new Vector3(-X - 0.1f, GlassHigh, -GlassSide), new Vector3(-X - 0.1f, GlassHigh, GlassSide), new Vector3(-X - 0.1f, GlassLow, GlassSide), White);
        }

        // Decoration beside the screen has to stay behind the panels of the player.
        private void ScreenWall()
        {
            Slab(new Vector3(0f, ScreenSpot.y, Z), OnFront, new Vector2(Screen.x + 0.2f, Screen.y + 0.2f), 0.06f, Black, 0.02f);
            foreach (int side in new[] { -1, 1 })
            {
                Plate(new Vector3(side * 2.99f, 0.81f, Z), OnFront, new Vector2(1.4f, 0.72f), 0.03f, Deep);
                Slab(new Vector3(side * 2.99f, 1.98f, Z), OnFront, new Vector2(1.4f, 1.56f), 0.03f, Wall);
                Slab(new Vector3(side * 2.99f, 3.1f, Z), OnFront, new Vector2(1.4f, 0.62f), 0.03f, Deep);
                Slab(new Vector3(side * 3.95f, 1.78f, Z), OnFront, new Vector2(0.44f, 3.28f), 0.045f, Deep);
            }
            Plate(new Vector3(0f, 0.72f, Z), OnFront, new Vector2(4.5f, 0.54f), 0.03f, Deep);
            // The cables of screen and loudspeaker run in a channel over the floor.
            Props.Rim(new Vector3(0f, 0.28f, Z), OnFront, new Vector2(7.5f, 0.17f), 0.055f, 0.012f, Metal);
            for (int i = 0; i < 12; i++) Solid.Card(new Vector3(-3.4265f + i * 0.623f, 0.28f, Z - 0.054f), OnFront, new Vector2(0.623f, 0.146f), AsoDemoAtlas.Cables, White);
            foreach (float x in new[] { -2.25f, -0.75f, 0.75f, 2.25f }) Props.Rim(new Vector3(x, 0.28f, Z - 0.03f), OnFront, new Vector2(0.05f, 0.185f), 0.032f, 0.006f, Black);

            Vector3 foot = new Vector3(3.9f, 0f, 3.34f);
            Props.Bevel(foot + Vector3.up * 0.85f, new Vector3(0.3f, 1.62f, 0.32f), 0.018f, Black);
            Props.Bevel(foot + Vector3.up * 0.022f, new Vector3(0.38f, 0.044f, 0.4f), 0.01f, Metal);
            foreach ((float height, float radius) in new[] { (0.42f, 0.115f), (0.74f, 0.115f), (1.06f, 0.08f), (1.32f, 0.045f) })
            {
                Props.Ring(foot + new Vector3(0f, height, -0.162f), radius, 0.008f, height == 0.74f ? Teal : Metal, 20);
                Props.Place = Matrix4x4.TRS(foot + new Vector3(0f, height, -0.163f), OnCeiling, Vector3.one);
                Props.Lathe(Vector3.zero, Deep, 18, new Vector2(radius, 0f), new Vector2(radius * 0.42f, -0.02f), new Vector2(radius * 0.42f, -0.02f), new Vector2(radius * 0.3f, 0.004f), new Vector2(0f, 0.012f));
                Props.Place = Matrix4x4.identity;
            }
        }

        private void FramedPicture()
        {
            const float Bar = 0.035f, Deepness = 0.03f;
            float z = PictureSpot.z + 0.006f;
            Solid.Card(PictureSpot, OnBack, Picture, AsoDemoAtlas.Picture, AsoDemoMesh.Paint(0xffffff, 0.04f));
            foreach (int side in new[] { -1, 1 })
            {
                Props.Bevel(new Vector3(PictureSpot.x + side * (Picture.x + Bar) / 2f, PictureSpot.y, z), new Vector3(Bar, Picture.y + 2f * Bar, Deepness), 0.006f, Black);
                Props.Bevel(new Vector3(PictureSpot.x, PictureSpot.y + side * (Picture.y + Bar) / 2f, z), new Vector3(Picture.x, Bar, Deepness), 0.006f, Black);
            }
        }

        private void Sofa()
        {
            Color32 seat = Velvet, frame = AsoDemoMesh.Shade(Velvet, 0.72f);
            Props.Bevel(new Vector3(0f, 0.1f, -0.98f), new Vector3(3.04f, 0.05f, 0.82f), 0.01f, Black);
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
            // Mirrored, because the front of a cushion is its +z here and its picture would be reversed.
            Props.Place = Matrix4x4.TRS(spot, Quaternion.Euler(turn), new Vector3(-1f, 1f, 1f));
            Props.Soft(Vector3.zero, new Vector3(size, size, size * 0.4f), size * 0.3f, colour, true);
            Props.Place = Matrix4x4.identity;
            Props.Skin = AsoDemoAtlas.White;
        }

        private void Table()
        {
            Solid.Skin = AsoDemoAtlas.Rug;
            Vector3 a = new Vector3(-1.75f, 0.014f, -0.72f), b = new Vector3(-1.75f, 0.014f, 1.78f), c = new Vector3(1.75f, 0.014f, 1.78f), d = new Vector3(1.75f, 0.014f, -0.72f);
            Solid.Panel(a, b, c, d, AsoDemoMesh.Paint(0xb4aac4, 0.04f));
            Solid.Skin = AsoDemoAtlas.White;
            foreach ((Vector3 from, Vector3 to) in new[] { (a, b), (b, c), (c, d) }) Solid.Panel(to + Vector3.down * 0.014f, to, from, from + Vector3.down * 0.014f, Rose);

            Vector3 table = new Vector3(0f, 0f, 0.5f);
            Color32 top = AsoDemoMesh.Paint(0x211d33, 0.8f);
            Solid.Lathe(table, top, 36, new Vector2(0f, 0.355f), new Vector2(0.54f, 0.355f), new Vector2(0.54f, 0.355f), new Vector2(0.55f, 0.365f), new Vector2(0.55f, 0.38f), new Vector2(0.54f, 0.39f), new Vector2(0.54f, 0.39f), new Vector2(0f, 0.39f));
            Props.Tube(Enumerable.Range(0, 37).Select(i => table + new Vector3(0.548f * Mathf.Cos(i * Mathf.PI / 18f), 0.372f, 0.548f * Mathf.Sin(i * Mathf.PI / 18f))).ToArray(), 0.009f, Metal, 5);
            Solid.Lathe(table, Metal, 20, new Vector2(0.26f, 0.014f), new Vector2(0.25f, 0.035f), new Vector2(0.045f, 0.06f), new Vector2(0.045f, 0.355f));
            Mug(table + new Vector3(-0.24f, 0.39f, -0.12f), Rose);
            Mug(table + new Vector3(0.05f, 0.39f, -0.25f), Cream);
            // Two books.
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

        // The light switch. It glows on when switched off, so that it can be found.
        private void Lamp()
        {
            Props.Lathe(LampSpot + Vector3.down * 0.082f, Metal, 24, new Vector2(0.048f, 0f), new Vector2(0.043f, 0.02f), new Vector2(0f, 0.022f));
            Tubes.Skin = AsoDemoAtlas.Phosphor;
            Tubes.Ball(LampSpot, new Vector2(0.067f, 0.067f), WarmTube, 28, 16);
            Tubes.Skin = AsoDemoAtlas.White;
            Halos.Halo(LampSpot, 0.29f, AsoDemoMesh.Paint(0xff9a62, 0.22f));
        }

        private void WindowSeat()
        {
            Solid.Box(new Vector3(-3.8f, 0.14f, -2.42f), new Vector3(0.7f, 0.28f, 1.9f), Black, "dl");
            for (int i = 0; i < 2; i++) Slab(new Vector3(-3.45f, 0.14f, -2.89f + i * 0.94f), Quaternion.Euler(0f, -90f, 0f), new Vector2(0.9f, 0.2f), 0.014f, Metal, 0.008f, AsoDemoAtlas.Inside(AsoDemoAtlas.Mesh, 0f, 0.2f, 1f, 0.6f));
            Solid.Skin = AsoDemoAtlas.Fabric;
            foreach (int i in new[] { 0, 1 }) Solid.Soft(new Vector3(-3.8f, 0.34f, -2.89f + i * 0.94f), new Vector3(0.72f, 0.14f, 0.93f), 0.06f, AsoDemoMesh.Paint(0x533a70, 0.03f));
            Solid.Skin = AsoDemoAtlas.White;
            Cushion(new Vector3(-3.86f, 0.6f, -3.2f), new Vector3(-22f, 14f, 0f), 0.44f, AsoDemoAtlas.Quilt, White);
            Cushion(new Vector3(-3.55f, 0.57f, -3.08f), new Vector3(-28f, -10f, -14f), 0.36f, AsoDemoAtlas.Fabric, Rose);
        }

        private void BarWall()
        {
            // Two rows of concrete over the counter, and the field with the neon sign.
            for (int i = 0; i < 2; i++)
            {
                Slab(new Vector3(X, 1.82f, 0.075f + i * 1.31f), OnBar, new Vector2(1.29f, 1.58f), 0.022f, CoolWall);
                Slab(new Vector3(X, 3.02f, 0.075f + i * 1.31f), OnBar, new Vector2(1.29f, 0.78f), 0.022f, Deep);
            }
            Plate(new Vector3(X, 0.74f, 2.82f), OnBar, new Vector2(1.52f, 1.2f), 0.022f, Deep);
            Slab(new Vector3(X, 2.02f, 2.82f), OnBar, new Vector2(1.52f, 1.32f), 0.022f, CoolWall);
            Slab(new Vector3(X, 3.06f, 2.82f), OnBar, new Vector2(1.52f, 0.72f), 0.022f, Deep);

            // The riser between rack and bar feeds the counter from the tray.
            Slab(new Vector3(X, 1.77f, -0.84f), OnBar, new Vector2(0.44f, 3.26f), 0.012f, Deep);
            for (int i = 0; i < 3; i++) Conduit(0.02f, i == 1 ? Teal : Metal, new Vector3(X - 0.04f, 3.25f, -0.96f + i * 0.09f), new Vector3(X - 0.04f, 1.75f, -0.96f + i * 0.09f));
            Props.Bevel(new Vector3(X - 0.065f, 1.56f, -0.84f), new Vector3(0.13f, 0.42f, 0.34f), 0.014f, Metal);
            Props.Slab(new Vector3(X - 0.13f, 1.56f, -0.84f), OnBar, new Vector2(0.26f, 0.34f), 0.01f, Deep);
            Led(new Vector3(X - 0.145f, 1.66f, -0.78f), 0xd8e83a);
            Conduit(0.026f, Metal, new Vector3(X - 0.05f, 1.36f, -0.84f), new Vector3(X - 0.05f, 0.42f, -0.84f), new Vector3(X - 0.05f, 0.42f, -0.52f));
        }

        private void Bar()
        {
            const float From = -0.6f, To = 2.0f;
            float middle = (From + To) / 2f, wide = To - From;
            Solid.Skin = AsoDemoAtlas.Brush;
            Solid.Box(new Vector3(X - 0.27f, 0.54f, middle), new Vector3(0.54f, 0.84f, wide - 0.1f), Deep, "dr");
            Solid.Skin = AsoDemoAtlas.White;
            Solid.Box(new Vector3(X - 0.23f, 0.07f, middle), new Vector3(0.46f, 0.14f, wide - 0.2f), Black, "dr");
            for (int i = 0; i < 5; i++) Plate(new Vector3(X - 0.54f, 0.54f, From + 0.29f + i * 0.505f), OnBar, new Vector2(0.49f, 0.72f), 0.024f, Panel);
            Props.Card(new Vector3(X - 0.567f, 0.54f, From + 0.29f + 4 * 0.505f), OnBar, new Vector2(0.3f, 0.3f), AsoDemoAtlas.Grille, Metal);
            Solid.Card(new Vector3(X - 0.34f, 1.02f, middle), OnFloor, new Vector2(0.64f, wide + 0.02f), AsoDemoAtlas.White, AsoDemoMesh.Paint(0x211d33, 0.85f));
            Props.Bevel(new Vector3(X - 0.34f, 0.989f, middle), new Vector3(0.68f, 0.06f, wide + 0.06f), 0.012f, Metal);
            // A rail for the feet.
            Props.Tube(new[] { new Vector3(X - 0.66f, 0.2f, From + 0.1f), new Vector3(X - 0.66f, 0.2f, To - 0.1f) }, 0.019f, Metal, 10);
            for (int i = 0; i < 4; i++) Props.Bevel(new Vector3(X - 0.595f, 0.2f, From + 0.2f + i * 0.73f), new Vector3(0.12f, 0.03f, 0.03f), 0.005f, Metal);
            Tube(new Vector3(X - 0.60f, 0.945f, middle), new Vector3(0.02f, 0.02f, wide - 0.04f), CyanTube);
            Tube(new Vector3(X - 0.475f, 0.125f, middle), new Vector3(0.02f, 0.02f, wide - 0.24f), CyanTube);

            for (int i = 0; i < 3; i++)
            {
                Vector3 stool = new Vector3(X - 1.02f, 0f, -0.08f + i * 0.78f);
                Props.Lathe(stool, Metal, 28, new Vector2(0.2f, 0f), new Vector2(0.18f, 0.025f), new Vector2(0.026f, 0.045f), new Vector2(0.026f, 0.64f));
                Props.Skin = AsoDemoAtlas.Fabric;
                Props.Lathe(stool, i == 1 ? AsoDemoMesh.Paint(0x8e3565, 0.05f) : Deep, 32, new Vector2(0f, 0.62f), new Vector2(0.17f, 0.625f), new Vector2(0.195f, 0.655f), new Vector2(0.19f, 0.7f), new Vector2(0.15f, 0.725f), new Vector2(0f, 0.73f));
                Props.Skin = AsoDemoAtlas.White;
            }

            // The second screen, and a shelf for glasses over it.
            Slab(new Vector3(X, SecondSpot.y, SecondSpot.z), OnBar, new Vector2(Second.x + 0.12f, Second.y + 0.12f), 0.062f, Black);
            Props.Bevel(new Vector3(X - 0.13f, 2.66f, middle), new Vector3(0.26f, 0.035f, wide - 0.4f), 0.008f, Metal);
            foreach (int side in new[] { -1, 1 }) Props.Bevel(new Vector3(X - 0.12f, 2.6f, middle + side * 0.8f), new Vector3(0.2f, 0.09f, 0.03f), 0.006f, Black);
            Tube(new Vector3(X - 0.235f, 2.636f, middle), new Vector3(0.016f, 0.012f, wide - 0.5f), AsoDemoMesh.Paint(0xffb27a, 0.6f));
            uint[] glass = { 0x8e3f6c, 0x2f7686, 0x8f8aa0, 0xb8692f, 0x4a4488, 0x2f7686, 0x8e3f6c };
            for (int i = 0; i < 7; i++)
            {
                Vector3 foot = new Vector3(X - 0.13f, 2.678f, From + 0.42f + i * 0.295f);
                if (i % 3 == 2) Props.Lathe(foot, AsoDemoMesh.Paint(glass[i], 0.6f), 12, new Vector2(0.045f, 0f), new Vector2(0.05f, 0.09f), new Vector2(0.045f, 0.09f));
                else Bottle(foot, AsoDemoMesh.Paint(glass[i], 0.6f), 0.24f + 0.05f * (i % 2));
            }
            // A bowl of noodles, a cup and a small plant.
            Vector3 bowl = new Vector3(X - 0.42f, 1.02f, 0.05f);
            Props.Lathe(bowl, Rose, 18, new Vector2(0.045f, 0f), new Vector2(0.05f, 0.015f), new Vector2(0.105f, 0.075f), new Vector2(0.098f, 0.075f), new Vector2(0.09f, 0.06f));
            Props.Lathe(bowl, Amber, 18, new Vector2(0.094f, 0.062f), new Vector2(0f, 0.066f));
            foreach (float turn in new[] { 0f, 0.02f }) Props.Tube(new[] { bowl + new Vector3(-0.07f, 0.075f, -0.09f + turn), bowl + new Vector3(0.09f, 0.1f, 0.12f + turn) }, 0.004f, Timber, 4);
            Mug(new Vector3(X - 0.45f, 1.02f, 0.86f), Teal);
            Plant(new Vector3(X - 0.27f, 1.02f, 1.78f), 0.38f, 9, false, Cream);

            for (int i = 0; i < 3; i++)
            {
                Vector3 lamp = new Vector3(3.62f, 2.86f, -0.1f + i * 0.8f);
                Props.Tube(new[] { lamp, new Vector3(lamp.x, 3.05f, lamp.z) }, 0.006f, Black, 4);
                Props.Lathe(lamp, Black, 18, new Vector2(0.10f, -0.08f), new Vector2(0.10f, -0.045f), new Vector2(0.10f, -0.045f), new Vector2(0.06f, -0.02f), new Vector2(0.02f, 0f), new Vector2(0f, 0.005f));
                Tubes.Ball(lamp + Vector3.down * 0.075f, new Vector2(0.055f, 0.045f), WarmTube, 14, 8);
                Halos.Halo(lamp + Vector3.down * 0.08f, 0.3f, AsoDemoMesh.Paint(0xff9a62, 0.28f));
            }
            // The neon sign on its rails, fed from the tray. Highlights would break up into dots on parts this thin.
            Props.Edges = false;
            foreach (int side in new[] { -1, 1 }) Props.Bevel(new Vector3(X - 0.045f, 2.02f + side * 0.1f, 2.72f), new Vector3(0.04f, 0.025f, 1.12f), 0.005f, Black);
            Props.Bevel(new Vector3(X - 0.055f, 2.5f, 2.72f), new Vector3(0.07f, 0.1f, 0.2f), 0.01f, Black);
            Conduit(0.011f, Black, new Vector3(X - 0.035f, 3.24f, 2.72f), new Vector3(X - 0.035f, 1.9f, 2.72f));
            Props.Edges = true;
            Halos.Sign(new Vector3(X - 0.075f, 2.02f, 2.72f), OnBar, new Vector2(1.28f, 0.26f), AsoDemoAtlas.OpenLate, AsoDemoMesh.Paint(0xe2ec4a, 0.75f), 0.58f);
        }

        private void Bottle(Vector3 foot, Color32 colour, float tall)
        {
            Props.Lathe(foot, colour, 12, new Vector2(0.036f, 0f), new Vector2(0.038f, tall * 0.55f), new Vector2(0.012f, tall * 0.75f), new Vector2(0.012f, tall), new Vector2(0f, tall));
        }

        private void Shelves()
        {
            const float From = -3.3f, To = -2.02f, Deepness = 0.36f, High = 3.1f;
            float x = X - Deepness / 2f, middle = (From + To) / 2f, wide = To - From;
            Solid.Box(new Vector3(X - 0.01f, High / 2f, middle), new Vector3(0.02f, High, wide), Deep, "rud");
            foreach (float z in new[] { From, To }) Props.Bevel(new Vector3(x, High / 2f, z), new Vector3(Deepness, High, 0.045f), 0.008f, Metal);
            float[] boards = { 0.1f, 0.68f, 1.2f, 1.72f, 2.24f, 2.76f, 3.08f };
            foreach (float y in boards) Solid.Box(new Vector3(x, y, middle), new Vector3(Deepness - 0.02f, 0.034f, wide - 0.045f), Black, "rfb");
            foreach (int i in new[] { 2, 4 }) Tube(new Vector3(X - 0.05f, boards[i] - 0.026f, middle), new Vector3(0.016f, 0.014f, wide - 0.1f), AsoDemoMesh.Paint(0xffa45e, 0.9f));

            float front = X - 0.17f, left = From + 0.06f;
            float Top(int board) { return boards[board] + 0.017f; }
            // Drawers with tools.
            for (int i = 0; i < 2; i++)
            {
                Vector3 drawer = new Vector3(X - 0.32f, Top(0) + 0.24f, left + 0.29f + i * 0.59f);
                Props.Slab(drawer, OnBar, new Vector2(0.57f, 0.5f), 0.03f, i == 0 ? Wall : Deep, 0.01f);
                Props.Bevel(drawer + new Vector3(-0.045f, 0.14f, 0f), new Vector3(0.03f, 0.03f, 0.2f), 0.006f, Metal);
            }
            Color32[] sleeves = { Deep, Rose, Black, Teal, Velvet, Deep, Amber, Black, Teal, Cream, Deep, Velvet };
            for (int i = 0; i < sleeves.Length; i++) Props.Box(new Vector3(front, Top(1) + 0.158f, left + 0.04f + i * 0.034f), new Vector3(0.31f, 0.315f, 0.026f), sleeves[i], "dr");
            BookRow(new Vector3(front, Top(1), left + 0.86f), 0.5f, 0f);
            Props.Card(new Vector3(X - 0.1f, Top(2) + 0.2f, left + 0.24f), Quaternion.Euler(8f, 90f, 0f), new Vector2(0.29f, 0.39f), AsoDemoAtlas.Print(2), White);
            Radio(new Vector3(front, Top(2), left + 0.8f));
            BookRow(new Vector3(front, Top(3), left + 0.36f), 0.62f, 0.35f);
            Plant(new Vector3(front, Top(3), left + 0.95f), 0.36f, 9, true, Black);
            for (int i = 0; i < 3; i++) Props.Bevel(new Vector3(front, Top(4) + 0.1f, left + 0.2f + i * 0.4f), new Vector3(0.26f, 0.2f, 0.35f), 0.012f, i == 1 ? Timber : Deep);
            for (int i = 0; i < 3; i++) Props.Bevel(new Vector3(front - 0.135f, Top(4) + 0.12f, left + 0.2f + i * 0.4f), new Vector3(0.014f, 0.04f, 0.1f), 0.004f, i == 1 ? Yellow : Metal);
            Trail(new Vector3(front - 0.04f, Top(5), left + 0.85f));
            BookRow(new Vector3(front, Top(5), left + 0.3f), 0.42f, 0.55f);
        }

        private void Radio(Vector3 foot)
        {
            Props.Bevel(foot + new Vector3(0f, 0.13f, 0f), new Vector3(0.2f, 0.24f, 0.46f), 0.02f, Black);
            Vector3 face = foot + new Vector3(-0.102f, 0.13f, 0f);
            Tubes.Display(face + new Vector3(0f, 0.055f, 0.06f), OnBar, new Vector2(0.24f, 0.07f), AsoDemoAtlas.Wave, AsoDemoMesh.Paint(0xb0b0b0, 0f), 20f, 0.72f);
            Props.Card(face + new Vector3(0f, -0.05f, 0.06f), OnBar, new Vector2(0.26f, 0.1f), AsoDemoAtlas.Grille, Metal);
            Props.Place = Matrix4x4.TRS(face + new Vector3(0f, 0f, -0.15f), OnBar * OnCeiling, Vector3.one);
            Props.Lathe(Vector3.zero, Metal, 16, new Vector2(0.045f, 0f), new Vector2(0.04f, 0.022f), new Vector2(0.04f, 0.022f), new Vector2(0f, 0.024f));
            Props.Place = Matrix4x4.identity;
            Props.Tube(new[] { foot + new Vector3(0.05f, 0.24f, -0.19f), foot + new Vector3(0.05f, 0.44f, -0.05f) }, 0.003f, Metal, 4);
        }

        // The equipment that plays the films: from below the battery, the drives, two computers, the amplifier and the network.
        private void Rack()
        {
            const float Low = 0.1f, High = 2.14f, Middle = -1.53f, Wide = 0.62f, Deepness = 0.46f, Unit = 0.0445f;
            float back = X - 0.02f, face = back - Deepness;
            Vector3 center = new Vector3((back + face) / 2f, (Low + High) / 2f, Middle);
            Solid.Box(center + Vector3.right * 0.025f, new Vector3(Deepness - 0.05f, High - Low, Wide - 0.03f), Black, "d");
            // The side that is seen from the bar, with air for the amplifier and the drives.
            Vector3 cover = center + new Vector3(0.025f, 0f, Wide / 2f - 0.015f);
            Plate(cover, OnBack, new Vector2(Deepness - 0.05f, High - Low), 0.012f, Panel);
            foreach (float height in new[] { -0.55f, 0.55f }) Solid.Card(cover + new Vector3(0f, height, 0.014f), OnBack, new Vector2(0.3f, 0.3f), AsoDemoAtlas.Grille, Metal);
            Props.Bevel(cover + new Vector3(-0.15f, 0f, 0.02f), new Vector3(0.03f, 0.14f, 0.02f), 0.005f, Metal);
            foreach (int side in new[] { -1, 1 })
            {
                Props.Bevel(new Vector3(face + 0.025f, center.y, Middle + side * (Wide / 2f - 0.025f)), new Vector3(0.05f, High - Low, 0.05f), 0.008f, Metal);
                Props.Bevel(new Vector3(center.x, High + 0.012f, Middle + side * (Wide / 2f - 0.025f)), new Vector3(Deepness, 0.04f, 0.05f), 0.008f, Metal);
                foreach (float x in new[] { face + 0.05f, back - 0.05f }) Props.Lathe(new Vector3(x, 0f, Middle + side * 0.25f), Metal, 10, new Vector2(0.034f, 0f), new Vector2(0.03f, 0.02f), new Vector2(0.012f, 0.024f), new Vector2(0.012f, 0.11f));
            }
            Props.Bevel(new Vector3(face + 0.025f, High + 0.012f, Middle), new Vector3(0.05f, 0.04f, Wide - 0.1f), 0.008f, Metal);
            Props.Bevel(new Vector3(face + 0.025f, Low + 0.02f, Middle), new Vector3(0.05f, 0.05f, Wide - 0.1f), 0.008f, Metal);

            float y = Low + 0.06f;
            Vector3 Front(int units, Color32 colour, float off = 0.05f)
            {
                float tall = units * Unit;
                Vector3 spot = new Vector3(face + 0.045f, y + tall / 2f, Middle);
                Props.Slab(spot, OnBar, new Vector2(Wide - 0.11f, tall - 0.006f), off, colour, 0.005f);
                y += tall;
                return spot + Vector3.left * (off + 0.002f);
            }
            void Grips(Vector3 spot, float tall)
            {
                foreach (int side in new[] { -1, 1 }) Props.Bevel(spot + new Vector3(-0.012f, 0f, side * 0.232f), new Vector3(0.024f, tall, 0.014f), 0.004f, Metal);
            }

            Vector3 battery = Front(6, Deep);
            Grips(battery, 0.16f);
            Props.Card(battery + new Vector3(0f, 0f, 0.09f), OnBar, new Vector2(0.24f, 0.2f), AsoDemoAtlas.Grille, Metal);
            for (int i = 0; i < 4; i++) Led(battery + new Vector3(-0.004f, 0.05f - i * 0.03f, -0.14f), 0xd8e83a);
            Vector3 drives = Front(8, Black);
            for (int row = 0; row < 3; row++)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 drive = drives + new Vector3(0f, (row - 1) * 0.108f, (i - 1.5f) * 0.112f);
                    Props.Slab(drive, OnBar, new Vector2(0.106f, 0.1f), 0.012f, Wall, 0.005f);
                    Props.Bevel(drive + new Vector3(-0.018f, -0.018f, 0f), new Vector3(0.014f, 0.012f, 0.07f), 0.003f, Metal);
                    Led(drive + new Vector3(-0.016f, 0.03f, -0.036f), 0x4fe6ff, (row * 4 + i) % 5 == 2 ? 2.2f + 0.3f * i : 0f);
                }
            }
            Front(1, Deep, 0.03f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 computer = Front(4, i == 0 ? Deep : Wall);
                Grips(computer, 0.12f);
                foreach (float z in new[] { 0.12f, -0.02f }) Props.Card(computer + new Vector3(0f, 0f, z), OnBar, new Vector2(0.13f, 0.13f), AsoDemoAtlas.Fan, Metal);
                Led(computer + new Vector3(-0.004f, 0.04f, -0.15f), 0x4fe6ff);
                Led(computer + new Vector3(-0.004f, 0.01f, -0.15f), i == 0 ? 0xff4fa8u : 0x4fe6ffu, 1.7f + i);
            }
            Front(1, Black, 0.03f);
            Vector3 amplifier = Front(7, Black);
            Grips(amplifier, 0.24f);
            Tubes.Display(amplifier + new Vector3(-0.002f, 0.035f, 0f), OnBar, new Vector2(0.276f, 0.196f), Levels, AsoDemoMesh.Paint(0xc8c8c8, 0f), 0f, 0.19f);
            for (int i = 0; i < 4; i++)
            {
                Props.Place = Matrix4x4.TRS(amplifier + new Vector3(0f, -0.115f, 0.16f - i * 0.075f), OnBar * OnCeiling, Vector3.one);
                Props.Lathe(Vector3.zero, Metal, 12, new Vector2(0.02f, 0f), new Vector2(0.017f, 0.02f), new Vector2(0.017f, 0.02f), new Vector2(0f, 0.021f));
                Props.Place = Matrix4x4.identity;
            }
            Front(1, Deep, 0.03f);
            for (int panel = 0; panel < 2; panel++)
            {
                Vector3 ports = Front(2, panel == 0 ? Wall : Black);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 port = ports + new Vector3(0f, 0f, 0.21f - i * 0.038f);
                    Props.Box(port + new Vector3(-0.001f, -0.008f, 0f), new Vector3(0.006f, 0.02f, 0.026f), Black, "r");
                    if (panel == 1) Led(port + new Vector3(-0.006f, 0.018f, 0f), i % 4 == 3 ? 0xd8e83au : 0x4fe6ffu, i % 3 == 0 ? 1.5f + 0.35f * i : 0f);
                    // Short leads between the two panels.
                    if (panel == 1 && i % 2 == 0) Props.Tube(AsoDemoMesh.Hang(port + new Vector3(0f, -0.01f, 0f), port + new Vector3(0f, -0.1f, -0.038f), 0f, 4).Select((spot, k) => spot + Vector3.left * 0.05f * Mathf.Sin(k * Mathf.PI / 4f)).ToArray(), 0.004f, i % 4 == 0 ? Rose : Teal, 5);
                }
            }
            Vector3 patch = Front(7, Black, 0.035f);
            Props.Card(patch + new Vector3(-0.001f, 0f, 0.08f), OnBar, new Vector2(0.295f, 0.295f), AsoDemoAtlas.Patch, White);
            Props.Card(patch + new Vector3(-0.001f, 0f, -0.155f), OnBar, new Vector2(0.15f, 0.295f), AsoDemoAtlas.Grille, Metal);
            while (y < High - 0.07f) Front(Mathf.Min(3, Mathf.RoundToInt((High - 0.02f - y) / Unit)), Deep, 0.035f);
        }

        private void BookRow(Vector3 middle, float wide, float start)
        {
            const float High = 0.3f;
            Rect all = AsoDemoAtlas.Books;
            float portion = wide / (High * 4f);
            Rect part = new Rect(all.x + all.width * Mathf.Min(start, 1f - portion), all.y, all.width * portion, all.height);
            // Each spine is as high as in the picture, so that the light shows over the books.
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
            foreach ((float left, float right) in new[] { (-4.18f, -2.22f), (-2.2f, -0.86f), (-0.84f, 0.5f), (0.52f, 1.66f) })
            {
                float middle = (left + right) / 2f, wide = right - left;
                Slab(new Vector3(middle, 0.66f, -Z), OnBack, new Vector2(wide, 1.04f), 0.03f, Deep);
                Slab(new Vector3(middle, 2f, -Z), OnBack, new Vector2(wide, 1.6f), 0.03f, Wall);
                Slab(new Vector3(middle, 3.12f, -Z), OnBack, new Vector2(wide, 0.6f), 0.03f, Deep, picture: wide > 1.9f ? Louvres : (Rect?)null);
            }
            Slab(new Vector3(2.35f, 2.96f, -Z), OnBack, new Vector2(1.34f, 0.92f), 0.03f, Deep);
            Slab(new Vector3(3.61f, 1.77f, -Z), OnBack, new Vector2(1.14f, 3.26f), 0.02f, Wall);
            Slab(new Vector3(LinkSpot.x, 0.66f, -Z + 0.02f), OnBack, new Vector2(0.52f, 0.52f), 0.016f, Panel, picture: Hatch);

            Vector3 door = new Vector3(2.35f, 0f, -Z);
            // Two leaves that slide into the wall, in a frame of steel. It is flat on the outside, to leave the address beside it free.
            Solid.Box(door + new Vector3(0f, 1.2f, 0.02f), new Vector3(1.2f, 2.36f, 0.04f), Black, "df");
            Color32 frame = AsoDemoMesh.Shade(Metal, 0.6f);
            foreach (int side in new[] { -1, 1 })
            {
                Props.Bevel(door + new Vector3(side * 0.65f, 1.17f, 0.025f), new Vector3(0.06f, 2.34f, 0.05f), 0.01f, frame);
                Props.Bevel(door + new Vector3(side * 0.59f, 1.17f, 0.05f), new Vector3(0.06f, 2.34f, 0.1f), 0.012f, frame);
                Plate(door + new Vector3(side * 0.278f, 0.55f, 0.04f), OnBack, new Vector2(0.545f, 0.94f), 0.035f, Panel);
                Plate(door + new Vector3(side * 0.278f, 1.68f, 0.04f), OnBack, new Vector2(0.545f, 1.26f), 0.035f, Panel);
                Props.Bevel(door + new Vector3(side * 0.05f, 1.14f, 0.09f), new Vector3(0.03f, 0.42f, 0.035f), 0.006f, Metal);
                Props.Edges = false;
                for (int i = 0; i < 3; i++) Props.Bevel(door + new Vector3(side * 0.3f, 0.62f + i * 0.07f, 0.082f), new Vector3(0.34f, 0.022f, 0.018f), 0.005f, Black);
                Props.Edges = true;
            }
            Props.Bevel(door + new Vector3(0f, 2.4f, 0.06f), new Vector3(1.36f, 0.13f, 0.12f), 0.018f, frame);
            Slab(door + new Vector3(0f, 0f, 0.15f), OnFloor, new Vector2(1.2f, 0.17f), 0.01f, White, 0.008f, AsoDemoAtlas.Hazard);
            foreach (int side in new[] { -1, 1 }) Props.Bevel(door + new Vector3(side * 0.22f, 2.95f, 0.055f), new Vector3(0.03f, 0.74f, 0.05f), 0.006f, Black);
            Halos.Sign(door + new Vector3(0f, 2.96f, 0.1f), OnBack, new Vector2(0.6f, 0.75f), AsoDemoAtlas.FloorSign, AsoDemoMesh.Paint(0x4fd8f0, 0.7f), 0.83f);
            // The keypad.
            Props.Slab(new Vector3(1.57f, 1.18f, -Z + 0.03f), OnBack, new Vector2(0.11f, 0.19f), 0.03f, Black);
            for (int i = 0; i < 9; i++) Props.Box(new Vector3(1.57f + (i % 3 - 1) * 0.026f, 1.18f - (i / 3) * 0.028f, -Z + 0.062f), new Vector3(0.018f, 0.018f, 0.008f), Metal, "f");
            Led(new Vector3(1.57f, 1.235f, -Z + 0.068f), 0xd8e83a);
            Tube(door + new Vector3(0f, 2.33f, 0.11f), new Vector3(1.1f, 0.014f, 0.014f), AsoDemoMesh.Paint(0x4fd8f0, 0.5f));

            // The logo, over a low cupboard.
            Logo(new Vector3(-0.85f, 2.22f, -Z + 0.09f), 1.06f);
            Solid.Box(new Vector3(-0.85f, 0.4f, -Z + 0.23f), new Vector3(2.5f, 0.46f, 0.42f), Deep, "f");
            Props.Bevel(new Vector3(-0.85f, 0.645f, -Z + 0.25f), new Vector3(2.56f, 0.035f, 0.44f), 0.008f, Metal);
            for (int i = 0; i < 4; i++) Slab(new Vector3(-1.78f + i * 0.62f, 0.4f, -Z + 0.44f), OnBack, new Vector2(0.6f, 0.42f), 0.022f, i == 1 ? Deep : Panel, 0.01f);
            foreach (int side in new[] { -1, 1 }) Solid.Box(new Vector3(-0.85f + side * 1.1f, 0.085f, -Z + 0.23f), new Vector3(0.05f, 0.17f, 0.34f), Metal, "ud");

            // A record player, a loudspeaker and a lamp.
            Vector3 player = new Vector3(-0.35f, 0.663f, -Z + 0.25f);
            Props.Box(player + Vector3.up * 0.04f, new Vector3(0.46f, 0.08f, 0.34f), Deep, "d");
            Props.Lathe(player + new Vector3(-0.05f, 0.08f, 0f), Black, 24, new Vector2(0.145f, 0f), new Vector2(0.145f, 0.012f), new Vector2(0.145f, 0.012f), new Vector2(0.05f, 0.012f));
            Props.Lathe(player + new Vector3(-0.05f, 0.08f, 0f), Rose, 16, new Vector2(0.05f, 0.013f), new Vector2(0f, 0.013f));
            Props.Tube(new[] { player + new Vector3(0.16f, 0.11f, -0.11f), player + new Vector3(0.16f, 0.11f, 0.02f), player + new Vector3(0.07f, 0.1f, 0.09f) }, 0.007f, Metal, 5);
            Props.Box(player + new Vector3(0.62f, 0.08f, 0f), new Vector3(0.42f, 0.16f, 0.3f), Black, "d");
            Tubes.Card(player + new Vector3(0.62f, 0.085f, 0.152f), Quaternion.Euler(0f, 180f, 0f), new Vector2(0.32f, 0.09f), AsoDemoAtlas.Wave, AsoDemoMesh.Paint(0xffffff, 0f));
            Vector3 lamp = new Vector3(-1.75f, 0.663f, -Z + 0.24f);
            Props.Lathe(lamp, Cream, 24, new Vector2(0.075f, 0f), new Vector2(0.07f, 0.015f), new Vector2(0.022f, 0.035f), new Vector2(0.018f, 0.12f), new Vector2(0.026f, 0.24f));
            Tubes.Lathe(lamp + Vector3.up * 0.22f, WarmTube, 24, new Vector2(0f, 0.01f), new Vector2(0.12f, 0.011f), new Vector2(0.128f, 0.028f), new Vector2(0.125f, 0.056f), new Vector2(0.111f, 0.087f), new Vector2(0.088f, 0.112f), new Vector2(0.059f, 0.129f), new Vector2(0.029f, 0.138f), new Vector2(0f, 0.14f));
            Halos.Halo(lamp + Vector3.up * 0.28f, 0.5f, AsoDemoMesh.Paint(0xff9a62, 0.3f));
            Plant(new Vector3(-1.25f, 0.663f, -Z + 0.22f), 0.36f, 9, true, Cream);

            Solid.Box(LinkSpot + Vector3.back * 0.006f, new Vector3(Link.x + 0.03f, Link.y + 0.03f, 0.036f), Metal, "f");
            Tubes.Card(LinkSpot + Vector3.forward * 0.0135f, Quaternion.Euler(0f, 180f, 0f), Link, AsoDemoAtlas.Link, AsoDemoMesh.Paint(0xffffff, 0f));

            FuseBox(new Vector3(1.06f, 1.42f, -Z + 0.03f));
            // The cable of the logo runs to the fuse box.
            Conduit(0.012f, Black, new Vector3(-0.3f, 1.86f, -Z + 0.046f), new Vector3(-0.3f, 1.5f, -Z + 0.046f), new Vector3(0.78f, 1.5f, -Z + 0.046f));
            // The drain of the roof.
            Conduit(0.052f, Metal, new Vector3(-4.16f, 3.2f, -Z + 0.1f), new Vector3(0.62f, 3.2f, -Z + 0.1f), new Vector3(0.62f, 3.46f, -Z + 0.1f));
        }

        private void FuseBox(Vector3 back)
        {
            Props.Bevel(back + new Vector3(0f, 0f, 0.07f), new Vector3(0.6f, 1.16f, 0.14f), 0.016f, Metal);
            Vector3 door = back + new Vector3(0f, 0f, 0.14f);
            Slab(door, OnBack, new Vector2(0.55f, 1.1f), 0.014f, AsoDemoMesh.Paint(0xc8c6da, 0.24f), 0.006f, AsoDemoAtlas.Door);
            Led(door + new Vector3(0.21f, 0.06f, 0.022f), 0x4fe6ff);
            Led(door + new Vector3(0.21f, 0.03f, 0.022f), 0xff4fa8, 1.3f);
            for (int i = 0; i < 4; i++) Conduit(0.019f, i == 2 ? Teal : Metal, back + new Vector3(-0.15f + i * 0.1f, 0.57f, 0.04f), new Vector3(back.x - 0.15f + i * 0.1f, 3.45f, back.z + 0.04f));
            Conduit(0.019f, Metal, back + new Vector3(0f, -0.57f, 0.04f), new Vector3(back.x, 0.1f, back.z + 0.04f));
        }

        // A model of the district in light, over a projector in the corner by the window. The pink house is this one.
        private void CityModel()
        {
            Props.Lathe(ModelSpot, Black, 8, new Vector2(0.25f, 0f), new Vector2(0.25f, 0.05f), new Vector2(0.23f, 0.07f), new Vector2(0.23f, 0.07f), new Vector2(0.15f, 0.12f), new Vector2(0.13f, 0.66f), new Vector2(0.24f, 0.76f), new Vector2(0.24f, 0.76f), new Vector2(0.25f, 0.77f), new Vector2(0.25f, 0.82f), new Vector2(0.24f, 0.83f), new Vector2(0.24f, 0.83f), new Vector2(0.17f, 0.83f), new Vector2(0.17f, 0.83f), new Vector2(0.15f, 0.81f));
            for (int i = 0; i < 4; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 22.5f + i * 90f, 0f);
                Props.Tube(new[] { ModelSpot + turn * new Vector3(0f, 0.09f, 0.175f), ModelSpot + turn * new Vector3(0f, 0.16f, 0.155f), ModelSpot + turn * new Vector3(0f, 0.64f, 0.145f), ModelSpot + turn * new Vector3(0f, 0.75f, 0.19f) }, 0.012f, Metal, 6);
            }
            Tubes.Lathe(ModelSpot, CyanTube, 8, new Vector2(0.17f, 0.812f), new Vector2(0f, 0.818f));
            Conduit(0.014f, Black, new Vector3(ModelSpot.x, 0.05f, ModelSpot.z - 0.22f), new Vector3(ModelSpot.x, 0.05f, -Z + 0.07f));

            Vector3 floor = ModelSpot + Vector3.up * 1f;
            Quaternion aside = Quaternion.Euler(0f, 24f, 0f);
            Vector3 At(float x, float y, float z) { return floor + aside * new Vector3(x, y, z); }
            Color32 dim = AsoDemoMesh.Paint(0x2fa8d8, 0.45f), bright = AsoDemoMesh.Paint(0x5fe4ff, 0.8f), home = AsoDemoMesh.Paint(0xff4fa8, 1f);
            for (int i = 0; i <= 6; i++)
            {
                float at = -0.36f + i * 0.12f;
                Halos.Wire(At(at, 0f, -0.36f), At(at, 0f, 0.36f), 0.004f, dim);
                Halos.Wire(At(-0.36f, 0f, at), At(0.36f, 0f, at), 0.004f, dim);
            }
            float[] heights =
            {
                0.16f, 0.34f, 0.12f, 0.22f, 0.10f,
                0.42f, 0.10f, 0.58f, 0.15f, 0.27f,
                0.12f, 0.30f, 0.20f, 0.46f, 0.11f,
                0.25f, 0.13f, 0.09f, 0.33f, 0.18f,
            };
            for (int i = 0; i < heights.Length; i++)
            {
                bool here = i == 7;
                float x = -0.24f + i % 5 * 0.12f, z = -0.18f + i / 5 * 0.12f, half = 0.026f + 0.007f * (i * 7 % 3), top = heights[i] * 1.55f;
                Color32 colour = here ? home : top > 0.45f ? bright : dim;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 Roof(int number) { return At(x + (number % 4 == 0 || number % 4 == 3 ? -half : half), top, z + (number % 4 < 2 ? -half : half)); }
                    Halos.Wire(Roof(corner) + Vector3.down * top, Roof(corner), 0.005f, colour);
                    Halos.Wire(Roof(corner), Roof(corner + 1), 0.005f, colour);
                }
                if (here) Halos.Wire(At(x, top, z), At(x, top + 0.14f, z), 0.005f, home);
            }
            Halos.Sign(floor + Vector3.down * 0.01f, OnFloor * Quaternion.Euler(0f, 0f, -24f), Vector2.one * 1.02f, AsoDemoAtlas.Dial, AsoDemoMesh.Paint(0x2fa8d8, 0.4f), 0f);
            // The light that rises from the lens.
            for (int i = 0; i < 2; i++) Halos.FlatGlow(floor + Vector3.up * 0.06f, Quaternion.Euler(0f, 24f + i * 90f, 0f) * Vector3.right * 0.52f, Vector3.up * 0.6f, AsoDemoMesh.Paint(0x2f9fd8, 0.13f));
        }

        // The logo is 46 by 48 cells. One box for each row keeps the outline sharp at every distance.
        private void Logo(Vector3 center, float wide)
        {
            float cell = wide / 46f;
            int[] from = { 7, 6, 4, 4, 3, 3, 2, 2, 2, 2, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 4, 4, 6, 7 };
            int[] to = { 13, 17, 19, 22, 24, 26, 28, 30, 31, 33, 34, 36, 37, 38, 40, 41, 42, 43, 44, 45, 45, 46, 46, 46, 46, 46, 46, 45, 45, 44, 43, 42, 41, 40, 38, 37, 36, 34, 33, 31, 30, 28, 26, 24, 22, 19, 17, 13 };
            Rect all = AsoDemoAtlas.Logo;
            for (int row = 0; row < 48; row++)
            {
                // The wall is seen from the front, so the drawing begins at +x.
                float right = center.x + (23 - from[row]) * cell, left = center.x + (23 - to[row]) * cell, y = center.y + (23.5f - row) * cell;
                Rect part = new Rect(all.x + all.width * from[row] / 46f, all.y + all.height * (47 - row) / 48f, all.width * (to[row] - from[row]) / 46f, all.height / 48f);
                Vector3 middle = new Vector3((left + right) / 2f, y, center.z);
                Tubes.Card(middle + Vector3.forward * 0.02f, Quaternion.Euler(0f, 180f, 0f), new Vector2(right - left, cell), part, AsoDemoMesh.Paint(0xffffff, 0.6f));
                Tubes.Box(middle, new Vector3(right - left, cell, 0.038f), AsoDemoMesh.Paint(0xff5aa4, 0.3f), "fb");
            }
            foreach (int side in new[] { -1, 1 }) Solid.Box(center + new Vector3(side * wide * 0.22f, 0f, -0.055f), new Vector3(0.05f, 0.05f, 0.07f), Metal, "fb");
            Halos.FlatGlow(center + Vector3.back * 0.055f, Vector3.right * wide * 1.15f, Vector3.up * wide * 1.15f, AsoDemoMesh.Paint(0xff4f9e, 0.30f));
        }

        private void Plants()
        {
            Plant(new Vector3(-3.62f, 0f, 2.9f), 0.95f, 13, true, Deep);
            Plant(new Vector3(-3.72f, 0f, -1.12f), 0.92f, 13, false, Black);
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

        // Vines from the rim of a pot over the edge of its shelf.
        private void Trail(Vector3 foot)
        {
            Props.Lathe(foot, Cream, 14, new Vector2(0.05f, 0f), new Vector2(0.085f, 0.1f), new Vector2(0.07f, 0.1f), new Vector2(0f, 0.09f));
            float Any(float low, float high) { return Mathf.Lerp(low, high, (float)random.NextDouble()); }
            // Where each vine leaves the rim, in degrees, how far aside it ends and how far down.
            foreach ((float rim, float aside, float down) in new[] { (-72f, -0.21f, 0.36f), (-30f, -0.01f, 0.74f), (6f, -0.12f, 0.25f), (38f, 0.10f, 0.52f), (76f, 0.23f, 0.17f) })
            {
                Vector3 outward = Quaternion.Euler(0f, rim, 0f) * Vector3.left;
                Vector3 a = foot + outward * 0.07f + Vector3.up * 0.09f, b = foot + new Vector3(-0.2f, 0.18f, outward.z * 0.17f);
                Vector3 c = foot + new Vector3(-0.23f, -down * 0.4f, Any(0.3f, 1.5f) * aside + Any(-0.05f, 0.05f)), d = foot + new Vector3(-0.17f, -down, aside);
                Vector3 Vine(float t) { return Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t), Vector3.Lerp(Vector3.Lerp(b, c, t), Vector3.Lerp(c, d, t), t), t); }
                Props.Tube(Enumerable.Range(0, 13).Select(i => Vine(i / 12f)).ToArray(), 0.003f, AsoDemoMesh.Paint(0x4f8076), 4);
                float length = down + 0.25f;
                int side = 1;
                for (float share = 0.05f; share < 1f;)
                {
                    share = Mathf.Min(share + Mathf.Lerp(0.02f, 0.07f, share) * Any(0.6f, 1.4f) / length, 1f);
                    float size = Mathf.Lerp(0.1f, 0.055f, share) * Any(0.8f, 1.15f);
                    Props.Place = Matrix4x4.TRS(Vine(share), Quaternion.Euler(Any(95f, 150f), 270f + side * Any(5f, 80f), 0f), Vector3.one);
                    Props.Leaf(Vector3.zero, 0f, size, Any(0.2f, 0.7f), size * Any(0.55f, 0.7f), LeafGreen, true);
                    side = -side;
                }
                Props.Place = Matrix4x4.identity;
            }
        }
    }
}
