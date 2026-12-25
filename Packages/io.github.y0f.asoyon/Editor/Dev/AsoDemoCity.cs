// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Asoyon.Editor
{
    // The city outside the window is real geometry for stereo and parallax. Only the far shore is painted (Night.shader).
    // Ahead is the distance from the room along -x, aside is z. The moon stands 14 degrees aside.
    public sealed class AsoDemoCity
    {
        public readonly AsoDemoMesh Solid = new AsoDemoMesh();
        public readonly AsoDemoMesh Light = new AsoDemoMesh();
        public readonly AsoDemoMesh Water = new AsoDemoMesh();

        private const float Street = -75f;
        private const float Quay = 214f;

        // The seed is chosen by eye: after a change, check the view from the sofa, the bar and the glass.
        private readonly Random random = new Random(11);

        private static readonly uint[] Walls = { 0x5a5688, 0x464a7e, 0x6a527e, 0x3c4474, 0x5c4a74, 0x4a5e8c };
        private static readonly uint[] Neons = { 0xb8487e, 0x3f98ac };

        private static readonly Vector3[] Expressway = Curve(new[]
        {
            At(18f, 92f, -13f), At(48f, 66f, -13.5f), At(92f, 24f, -15f), At(134f, -16f, -21f), At(172f, -38f, -33f), At(212f, -36f, -44f), At(262f, -12f, -47f),
        }, 10);

        private static readonly Vector3 BridgeFrom = At(262f, -12f, -47f), BridgeTo = At(965f, 335f, -52f);

        public AsoDemoCity()
        {
            Ground();
            Blocks();
            Frames();
            Near();
            Roads();
            Bridge();
            Rain();
        }

        private static Vector3 At(float ahead, float aside, float height)
        {
            return new Vector3(-ahead, height, aside);
        }

        private float Some(float from, float to)
        {
            return from + (to - from) * (float)random.NextDouble();
        }

        private bool Chance(float share)
        {
            return random.NextDouble() < share;
        }

        private T Any<T>(IList<T> list)
        {
            return list[random.Next(list.Count)];
        }

        private static Vector3[] Curve(Vector3[] points, int steps)
        {
            List<Vector3> path = new List<Vector3>();
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 a = points[Mathf.Max(i - 1, 0)], b = points[i], c = points[i + 1], d = points[Mathf.Min(i + 2, points.Length - 1)];
                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps;
                    path.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            }
            path.Add(points[points.Length - 1]);
            return path.ToArray();
        }

        private void Ground()
        {
            Solid.Kind = new Vector4(-1f, 0f, 0f, 0f);
            Solid.Panel(At(0f, -420f, Street), At(Quay, -420f, Street), At(Quay, 420f, Street), At(0f, 420f, Street), AsoDemoMesh.Paint(0x1f1c3a, 0f));
            Solid.Panel(At(Quay, -420f, Street - 6f), At(Quay, -420f, Street), At(Quay, 420f, Street), At(Quay, 420f, Street - 6f), AsoDemoMesh.Paint(0x4a4264, 0f));
            // A coarse grid would bend straight lines on the water.
            for (int row = 0; row < 6; row++)
            {
                for (int i = -9; i < 9; i++)
                {
                    float near = Quay + 760f * Mathf.Pow(row / 6f, 1.6f), far = Quay + 760f * Mathf.Pow((row + 1) / 6f, 1.6f);
                    Water.Panel(At(near, i * 260f, Street - 2f), At(far, i * 260f, Street - 2f), At(far, (i + 1) * 260f, Street - 2f), At(near, (i + 1) * 260f, Street - 2f), AsoDemoMesh.Paint(0xffffff));
                }
            }
        }

        private void Blocks()
        {
            const float Pitch = 27f;
            Quaternion turn = Quaternion.Euler(0f, 11f, 0f);
            for (int row = 0; row < 9; row++)
            {
                for (int column = -16; column <= 16; column++)
                {
                    Vector3 middle = turn * At(26f + row * Pitch, column * Pitch + (row % 2) * 6f, 0f);
                    float ahead = -middle.x, aside = middle.z;
                    float way = Mathf.Atan2(aside, ahead) * Mathf.Rad2Deg;
                    if (ahead < 17f || ahead > Quay - 14f || Mathf.Abs(way) > 84f) continue;
                    // Frames places the houses left and right of the view.
                    if (ahead < 74f && (way < -24f && way > -52f || way > 35f && way < 60f)) continue;
                    if (Neighbours.Any(spot => new Vector2(spot.x + ahead, spot.z - aside).magnitude < 17f)) continue;
                    if (Expressway.Any(point => new Vector2(point.x + ahead, point.z - aside).magnitude < 15f)) continue;
                    float distance = new Vector2(ahead, aside).magnitude;
                    // Houses stay under the line of sight to the bay between -13 and 26 degrees, and rise into the sky beside it.
                    float open = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 46f, way)) + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-13f, -30f, way));
                    float low = -9f - 0.205f * distance - Some(0f, 14f);
                    float high = -8f + distance * Some(-0.12f, 0.24f);
                    float top = Mathf.Max(Mathf.Lerp(low, high, open), Street + 9f);
                    float wide = Some(14f, 20f), deep = Some(14f, 20f);
                    House(new Vector3(middle.x, 0f, middle.z), 11f + (Chance(0.2f) ? 20f : 0f), wide, deep, top, distance);
                }
            }
        }

        private void House(Vector3 foot, float turn, float wide, float deep, float top, float distance)
        {
            uint wall = Any(Walls);
            int front = random.Next(6);
            float seed = random.Next(200), lit = Some(0.16f, 0.38f) * (distance < 95f ? 0.5f : 1f);
            Vector2 window = front == 2 ? new Vector2(4f, 3.4f) : new Vector2(3.2f, 3.2f);
            Solid.Place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            Color32 colour = AsoDemoMesh.Paint(wall, 0f);
            float height = top - Street;
            int steps = height > 45f && Chance(0.6f) ? random.Next(2, 4) : 1;
            float from = Street, w = wide, d = deep;
            for (int i = 0; i < steps; i++)
            {
                float to = i == steps - 1 ? top : Mathf.Lerp(Street, top, 0.55f + 0.3f * i / (steps - 1f));
                Block(0f, 0f, from, to, w, d, colour, front, seed, lit, window);
                if (i < steps - 1) Rim(0f, 0f, to, w, d, 0.5f, colour);
                from = to;
                if (i < steps - 1)
                {
                    w *= Some(0.66f, 0.84f);
                    d *= Some(0.66f, 0.84f);
                }
            }
            if (distance < 95f) Roof(top, w, d, colour, Rooftop.Cooling, Chance(0.5f), Chance(0.5f));
            else if (Chance(0.15f)) Mast(Some(-w, w) * 0.25f, Some(-d, d) * 0.25f, top, Some(4f, 11f));
            if (distance > 95f && Chance(0.25f)) Top(top, w, d, colour);
            Solid.Place = Matrix4x4.identity;
        }

        private void Block(float x, float z, float from, float to, float wide, float deep, Color32 colour, int front, float seed, float lit, Vector2 window, float strength = 1f)
        {
            // A blank band closes the wall above the last windows.
            float last = to - from > 20f ? to - 1.8f : to;
            Solid.Kind = new Vector4(front, seed, lit, strength);
            Solid.Box(new Vector3(x, (from + last) / 2f, z), new Vector3(wide, last - from, deep), colour, "ud", window);
            if (last < to)
            {
                Solid.Kind = new Vector4(6f, 0f, -1f, 0f);
                Solid.Box(new Vector3(x, (last + to) / 2f, z), new Vector3(wide, to - last, deep), colour, "ud", new Vector2(3f, 3f));
            }
            Solid.Kind = new Vector4(7f, 0f, -1f, 0f);
            Vector3 a = new Vector3(x - wide / 2f, to, z - deep / 2f), r = Vector3.right * wide, u = Vector3.forward * deep;
            Solid.Panel(a, a + u, a + u + r, a + r, AsoDemoMesh.Shade(colour, 0.8f), new Vector2(Mathf.Round(wide / 3f), Mathf.Round(deep / 3f)));
        }

        private void Plain(Vector3 center, Vector3 size, Color32 colour, string without = "d", float glow = 0f)
        {
            Solid.Kind = new Vector4(-1f, 0f, 0f, glow);
            Solid.Box(center, size, colour, without);
        }

        private void Rim(float x, float z, float top, float wide, float deep, float tall, Color32 colour)
        {
            Color32 bright = AsoDemoMesh.Shade(colour, 1.2f);
            foreach (int side in new[] { -1, 1 })
            {
                Plain(new Vector3(x + side * (wide / 2f - 0.05f), top + tall / 2f, z), new Vector3(0.5f, tall, deep + 0.4f), bright, "");
                Plain(new Vector3(x, top + tall / 2f, z + side * (deep / 2f - 0.05f)), new Vector3(wide + 0.4f, tall, 0.5f), bright, "");
            }
        }

        private enum Rooftop { Cooling, Tank, Garden }

        // The stairwell stands on the side of +x and +z that is chosen, the rest on the other.
        private void Roof(float top, float wide, float deep, Color32 colour, Rooftop kind, bool right, bool far)
        {
            Rim(0f, 0f, top, wide, deep, 1f, colour);
            Color32 metal = AsoDemoMesh.Paint(0x8a86a4, 0f), dark = AsoDemoMesh.Paint(0x524c6c, 0f);
            float x = wide * 0.24f * (right ? 1f : -1f), z = deep * 0.22f * (far ? 1f : -1f);
            // The stairwell.
            Plain(new Vector3(x, top + 1.5f, z), new Vector3(4.4f, 3f, 3.6f), colour);
            Plain(new Vector3(x, top + 3.1f, z), new Vector3(4.8f, 0.25f, 4f), metal);
            Plain(new Vector3(x + (x > 0f ? -2.22f : 2.22f), top + 1.1f, z), new Vector3(0.08f, 2.1f, 1f), dark);

            switch (kind)
            {
                case Rooftop.Cooling:
                    // Two cooling units with fans.
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 unit = new Vector3(-x + (i - 1) * 2.9f, top, -z);
                        Plain(unit + Vector3.up * 0.95f, new Vector3(2.3f, 1.7f, 2.3f), metal);
                        Solid.Lathe(unit + Vector3.up * 1.8f, dark, 10, new Vector2(0.95f, 0f), new Vector2(0.95f, 0.25f), new Vector2(0.95f, 0.25f), new Vector2(0f, 0.1f));
                    }
                    break;
                case Rooftop.Tank:
                    Vector3 tank = new Vector3(-x, top, -z);
                    foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Plain(tank + new Vector3(a * 1.1f, 1.1f, b * 1.1f), new Vector3(0.2f, 2.2f, 0.2f), dark);
                    Solid.Lathe(tank + Vector3.up * 2.2f, metal, 14, new Vector2(0f, 0f), new Vector2(1.8f, 0f), new Vector2(1.8f, 0f), new Vector2(1.8f, 2.6f), new Vector2(1.95f, 2.6f), new Vector2(0f, 3.7f));
                    break;
                default:
                    // A garden with lamps on a string, inside the parapet.
                    float size = Mathf.Min(1f, (wide / 2f - 0.7f) / 3.6f, (deep / 2f - 0.7f) / 2.75f), half = 3.6f * size, aside = 2.2f * size;
                    Vector3 garden = new Vector3(Mathf.Clamp(-x, half + 0.7f - wide / 2f, wide / 2f - half - 0.7f), top, Mathf.Clamp(-z, 2.75f * size + 0.7f - deep / 2f, deep / 2f - 2.75f * size - 0.7f));
                    foreach (int side in new[] { -1, 1 })
                    {
                        Plain(garden + new Vector3(0f, 0.3f, side * aside), new Vector3(6.5f * size, 0.6f, 1.1f * size), dark);
                        for (int i = 0; i < 4; i++) Bush(garden + new Vector3((i - 1.5f) * 1.6f * size, 0.55f, side * aside), Some(0.6f, 0.95f) * size, Some(0.5f, 0.85f));
                    }
                    foreach (int side in new[] { -1, 1 }) Plain(garden + new Vector3(side * half, 1.6f, 0f), new Vector3(0.12f, 3.2f, 0.12f), metal);
                    foreach (Vector3 bulb in AsoDemoMesh.Hang(garden + new Vector3(-half, 3.1f, 0f), garden + new Vector3(half, 3.1f, 0f), 0.6f))
                    {
                        Plain(bulb, Vector3.one * 0.16f, AsoDemoMesh.Paint(0xffe0c0, 0f), "", 1f);
                        Shine(bulb, 0.6f, 0xffa878, 0.35f);
                    }
                    break;
            }
        }

        private void Bush(Vector3 foot, float reach, float high)
        {
            // Small leaves have few triangles, so they are made small and enlarged.
            const float Larger = 10f;
            Matrix4x4 house = Solid.Place;
            Solid.Place = house * Matrix4x4.TRS(foot, Quaternion.identity, Vector3.one * Larger);
            for (int i = 0; i < 9; i++) Solid.Leaf(Vector3.zero, i * 137.5f + reach * 900f, (1.1f - 0.05f * i) * high * 2.3f / Larger, 0.15f + 0.13f * i, 0.46f / Larger, AsoDemoMesh.Paint(0xd8ffe4, 0f));
            Solid.Place = house;
        }

        // Only the tallest towers carry a warning light.
        private void Mast(float x, float z, float top, float tall, bool warning = false)
        {
            Plain(new Vector3(x, top + tall / 2f, z), new Vector3(0.35f, tall, 0.35f), AsoDemoMesh.Paint(0x5c5678, 0f));
            if (!warning) return;
            Vector3 tip = new Vector3(x, top + tall + 0.2f, z);
            Plain(tip, Vector3.one * 0.5f, AsoDemoMesh.Paint(0xff5a7c, 0f), "", 1f);
            Light.Halo(Solid.Place.MultiplyPoint3x4(tip), 1.2f, AsoDemoMesh.Paint(0xff3a68, 0.8f), Some(1.1f, 1.7f), Some(0f, 1f));
        }

        private void Shine(Vector3 place, float radius, uint colour, float strength)
        {
            Light.Halo(Solid.Place.MultiplyPoint3x4(place), radius, AsoDemoMesh.Paint(colour, strength));
        }

        // What a house carries over its roof, to give the skyline different outlines.
        private void Top(float top, float wide, float deep, Color32 colour)
        {
            switch (random.Next(4))
            {
                case 0:
                case 1:
                    Crown(top, wide, deep);
                    break;
                case 2:
                    // A stepped spire.
                    for (int i = 0; i < 3; i++) Plain(new Vector3(0f, top + 1.5f + i * 3f, 0f), new Vector3(wide * (0.5f - i * 0.15f), 3f, deep * (0.5f - i * 0.15f)), colour);
                    Mast(0f, 0f, top + 9f, 7f);
                    break;
                default:
                    // Masts of a radio station with their crossbars.
                    foreach (float side in new[] { -0.3f, 0.05f, 0.34f }) Plain(new Vector3(side * wide, top + 5f + side * 6f, side * deep), new Vector3(0.4f, 10f + side * 12f, 0.4f), colour);
                    foreach (float height in new[] { 3f, 5.4f }) Plain(new Vector3(0f, top + height, 0f), new Vector3(wide * 0.6f, 0.3f, 0.3f), colour);
                    break;
            }
        }

        private void Crown(float top, float wide, float deep)
        {
            Plain(new Vector3(0f, top - 1.2f, 0f), new Vector3(wide + 0.25f, 0.45f, deep + 0.25f), AsoDemoMesh.Paint(Any(Neons), 0f), "", 1f);
        }

        // Wide and tall pictures cover the same area as a square one.
        private static Vector2 Extent(Rect picture, float size)
        {
            float shape = Mathf.Sqrt(picture.width / picture.height);
            return new Vector2(size * shape, size / shape);
        }

        private static Vector2 Board(Rect[] pictures, float size)
        {
            return new Vector2(pictures.Max(picture => Extent(picture, size).x), pictures.Sum(picture => Extent(picture, size).y));
        }

        private void SignBoard(Vector3 place, float size, uint neon, params Rect[] pictures)
        {
            Vector2 board = Board(pictures, size);
            float foot = -board.y / 2f;
            Plain(place - Vector3.right * 0.2f, new Vector3(0.6f, board.y + 0.5f, board.x + 0.5f), AsoDemoMesh.Paint(0x3a2450, 0.2f), "");
            Color32 colour = AsoDemoMesh.Paint(neon, 0f);
            foreach (Rect picture in pictures)
            {
                Vector2 extent = Extent(picture, size);
                Solid.Kind = new Vector4(-3f, 0f, 0f, 0.8f);
                Solid.Card(place + new Vector3(0.12f, foot + extent.y / 2f, 0f), Quaternion.Euler(0f, -90f, 0f), extent, picture, colour);
                foot += extent.y;
            }
            foreach (int side in new[] { -1, 1 }) Plain(place + new Vector3(0.12f, 0f, side * (board.x / 2f + 0.12f)), new Vector3(0.12f, board.y + 0.4f, 0.14f), colour, "", 1f);
            Shine(place + Vector3.right * 1.2f, Mathf.Max(board.x, board.y) * 0.8f, neon, 0.14f);
        }

        // Tall houses on both sides of the view, near enough to look into.
        private void Frames()
        {
            Tall(At(58f, -41f, 0f), 17f, 19f, 34f, 0x44466c, 0, 0.27f, 0x3fb0c6, AsoDemoAtlas.Bowl, AsoDemoAtlas.Ramen);
            Tall(At(41f, -34f, 0f), 14f, 13f, -5f, 0x574a66, 5, 0.24f, 0);
            Tall(At(54f, 53f, 0f), 18f, 18f, 27f, 0x33355f, 3, 0.2f, 0xa82c6a, AsoDemoAtlas.Hotel);
            Tall(At(35f, 38f, 0f), 13f, 13f, -8f, 0x4a4775, 0, 0.27f, 0);
            Skyway(At(58f, -41f, -15f), At(41f, -34f, -15f));
            Skyway(At(54f, 53f, -17f), At(35f, 38f, -17f));
        }

        private void Tall(Vector3 foot, float wide, float deep, float top, uint wall, int front, float lit, uint neon, params Rect[] sign)
        {
            float turn = foot.z > 0f ? 24f : -14f;
            Solid.Place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            Color32 colour = AsoDemoMesh.Paint(wall, 0f);
            Vector2 window = new Vector2(3.1f, 3.1f);
            Block(0f, 0f, Street, neon == 0 ? top : top - 9f, wide, deep, colour, front, foot.z > 0f ? 10 : 3, lit, window);
            if (neon == 0)
            {
                Roof(top, wide, deep, colour, Rooftop.Cooling, foot.z > 0f, foot.z < 0f);
            }
            else
            {
                Rim(0f, 0f, top - 9f, wide, deep, 1f, colour);
                Block(0f, 0f, top - 9f, top, wide * 0.72f, deep * 0.72f, colour, 2, 5f, 0.35f, window);
                Rim(0f, 0f, top, wide * 0.72f, deep * 0.72f, 1f, colour);
                Mast(2f, 1f, top, 9f, true);
                for (float y = -40f; y < top - 12f; y += 15.5f) Plain(new Vector3(0f, y, 0f), new Vector3(wide + 0.8f, 0.45f, deep + 0.8f), colour, "");
                float inner = foot.z > 0f ? -1f : 1f;
                SignBoard(new Vector3(wide / 2f + 0.7f, 4.5f, inner * (deep / 2f - 2.9f)), 6f, neon, sign);
            }
            Solid.Place = Matrix4x4.identity;
        }

        // A covered bridge between two houses.
        private void Skyway(Vector3 from, Vector3 to)
        {
            Vector3 along = to - from;
            Solid.Place = Matrix4x4.TRS((from + to) / 2f, Quaternion.LookRotation(along), Vector3.one);
            Color32 colour = AsoDemoMesh.Paint(0x454664, 0f);
            Block(0f, 0f, -1.7f, 1.7f, 3.4f, along.magnitude, colour, 1, 9f, 0.7f, new Vector2(3.2f, 3.4f));
            foreach (float y in new[] { -1.9f, 1.9f }) Plain(new Vector3(0f, y, 0f), new Vector3(3.9f, 0.4f, along.magnitude), colour, "");
            Solid.Place = Matrix4x4.identity;
        }

        // The roofs just below the window. Only they are near enough to show the light on their edges.
        private static readonly Vector3[] Neighbours = { At(19f, 18f, -4.2f), At(23f, -19f, -5.4f) };

        private void Near()
        {
            for (int i = 0; i < Neighbours.Length; i++)
            {
                Vector3 foot = Neighbours[i];
                float top = foot.y;
                Solid.Place = Matrix4x4.TRS(new Vector3(foot.x, 0f, foot.z), Quaternion.Euler(0f, foot.z > 0f ? 24f : -14f, 0f), Vector3.one);
                Color32 colour = AsoDemoMesh.Paint(i == 0 ? 0x47465fu : 0x4e465fu, 0.45f);
                Block(0f, 0f, Street, top, 11f, 11f, colour, 4, 31f + i, 0.27f, new Vector2(3.1f, 3.1f));
                Roof(top, 11f, 11f, colour, i == 0 ? Rooftop.Garden : Rooftop.Tank, i != 0, i == 0);
                Solid.Place = Matrix4x4.identity;
            }
        }

        private void Roads()
        {
            Color32 none = AsoDemoMesh.Paint(0xffffff, 0f);
            Deck(Expressway, 11f);
            for (int i = 6; i < Expressway.Length; i += 6) Plain(new Vector3(Expressway[i].x, (Street + Expressway[i].y) / 2f - 1f, Expressway[i].z), new Vector3(2.4f, Expressway[i].y - Street - 1.5f, 2.4f), AsoDemoMesh.Paint(0x585474, 0f));
            // Streets between the houses.
            Quaternion turn = Quaternion.Euler(0f, 11f, 0f);
            Solid.Kind = new Vector4(-2f, 0f, 0f, 0f);
            for (int i = -5; i <= 5; i++) Solid.Road(new[] { turn * At(2f, (i + 0.5f) * 27f, Street + 0.4f), turn * At(Quay, (i + 0.5f) * 27f, Street + 0.4f) }, 9f, none);
            for (int i = 0; i < 6; i++) Solid.Road(new[] { turn * At(12.5f + i * 27f, -190f, Street + 0.7f), turn * At(12.5f + i * 27f, 190f, Street + 0.7f) }, 8f, none);
            Solid.Road(new[] { At(Quay - 6f, -400f, Street + 1f), At(Quay - 6f, 400f, Street + 1f) }, 11f, none);
        }

        private void Deck(IList<Vector3> path, float wide)
        {
            Solid.Kind = new Vector4(-2f, 0f, 0f, 0f);
            Solid.Road(path, wide, AsoDemoMesh.Paint(0xffffff, 0f));
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], b = path[i + 1];
                Vector3 across = Vector3.Cross(Vector3.up, (b - a).normalized).normalized * wide / 2f;
                Solid.Kind = new Vector4(-1f, 0f, 0f, 0f);
                Color32 wall = AsoDemoMesh.Paint(0x6c6688, 0f);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 p = a + across * side, q = b + across * side, up = Vector3.up * 1f, down = Vector3.down * 1.9f;
                    Solid.Panel(p + down, p + up, q + up, q + down, wall);
                    Solid.Panel(q + down, q + up, p + up, p + down, wall);
                }
                if (i % 3 != 0) continue;
                Vector3 lamp = a + across * (i % 2 == 0 ? 1f : -1f);
                Plain(lamp + Vector3.up * 3.2f, new Vector3(0.22f, 6.4f, 0.22f), wall);
                Plain(lamp + Vector3.up * 6.5f - across.normalized * (i % 2 == 0 ? 1f : -1f), new Vector3(1.6f, 0.25f, 1.6f), AsoDemoMesh.Paint(0xffd9c4, 0f), "", 1f);
                Shine(lamp + Vector3.up * 6.2f, 3.2f, 0xffa288, 0.28f);
            }
        }

        private void Bridge()
        {
            Vector3 along = (BridgeTo - BridgeFrom).normalized, across = Vector3.Cross(Vector3.up, along).normalized * 8f;
            Vector3[] path = Enumerable.Range(0, 25).Select(i => Vector3.Lerp(BridgeFrom, BridgeTo, i / 24f)).ToArray();
            Solid.Kind = new Vector4(-2f, 0f, 0f, 0f);
            Solid.Road(path, 15f, AsoDemoMesh.Paint(0xffffff, 0f));
            Color32 steel = AsoDemoMesh.Paint(0x6c6488, 0f);
            Solid.Kind = new Vector4(-1f, 0f, 0f, 0.05f);
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 a = BridgeFrom + across * side, b = BridgeTo + across * side, up = Vector3.up * 1.2f, down = Vector3.down * 3f;
                Solid.Panel(a + down, a + up, b + up, b + down, steel);
                Solid.Panel(b + down, b + up, a + up, a + down, steel);
            }

            Vector3 one = Vector3.Lerp(BridgeFrom, BridgeTo, 0.2f), two = Vector3.Lerp(BridgeFrom, BridgeTo, 0.62f);
            const float Tower = 74f;
            Quaternion turn = Quaternion.LookRotation(along);
            foreach (Vector3 foot in new[] { one, two })
            {
                Solid.Place = Matrix4x4.TRS(new Vector3(foot.x, 0f, foot.z), turn, Vector3.one);
                foreach (int side in new[] { -1, 1 })
                {
                    Plain(new Vector3(side * 8.6f, (Street + foot.y + Tower) / 2f, 0f), new Vector3(3.2f, foot.y + Tower - Street, 4f), steel, "d", 0.05f);
                    Mast(side * 8.6f, 0f, foot.y + Tower, 3f, side > 0 && foot == one);
                }
                foreach (float height in new[] { -3f, 30f, 52f, 70f }) Plain(new Vector3(0f, foot.y + height, 0f), new Vector3(15f, 3f, 2.8f), steel, "", 0.05f);
                Solid.Place = Matrix4x4.identity;
            }
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 off = across * side * 1.07f, up = Vector3.up * Tower;
                Cable(BridgeFrom + off + Vector3.up * 2f, one + off + up, 9f, 8, steel);
                Cable(one + off + up, two + off + up, 68f, 22, steel);
                Cable(two + off + up, BridgeTo + off + Vector3.up * 2f, 9f, 10, steel);
            }
        }

        private void Cable(Vector3 from, Vector3 to, float slack, int steps, Color32 steel)
        {
            Vector3[] path = AsoDemoMesh.Hang(from, to, slack, steps);
            Solid.Kind = new Vector4(-1f, 0f, 0f, 0.15f);
            Solid.Tube(path, 0.55f, steel, 4);
            for (int i = 1; i < path.Length - 1; i++)
            {
                float road = Mathf.Lerp(BridgeFrom.y, BridgeTo.y, Mathf.InverseLerp(BridgeFrom.x, BridgeTo.x, path[i].x));
                if (path[i].y - road > 2f) Plain(new Vector3(path[i].x, (path[i].y + road) / 2f, path[i].z), new Vector3(0.3f, path[i].y - road, 0.3f), steel, "ud", 0.1f);
                Light.Halo(path[i], 1.8f, AsoDemoMesh.Paint(0xf0c8c8, 0.55f));
            }
        }

        private void Rain()
        {
            for (int i = 0; i < 130; i++) Light.Rain(At(Some(4.9f, 15f), Some(-13f, 13f), Some(0f, 3f)), Some(0.16f, 0.34f), AsoDemoMesh.Paint(0xd8c0dc, 0.24f), Some(0.55f, 0.8f), Some(0f, 1f));
        }
    }
}
