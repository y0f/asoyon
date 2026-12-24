// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace Asoyon.Editor
{
    // What one sees through the window, down to the bay: real shapes, so that both eyes and every step get their own view. The far shore is painted (Night.shader).
    // Out is the distance from the room along -x, aside is z. The moon stands 14 degrees aside.
    public sealed class AsoDemoCity
    {
        public readonly AsoDemoMesh Solid = new AsoDemoMesh();
        public readonly AsoDemoMesh Light = new AsoDemoMesh();
        public readonly AsoDemoMesh Water = new AsoDemoMesh();

        private const float Street = -75f;
        private const float Quay = 214f;

        // The seed is chosen for the view, not for luck: change it and look again from the sofa, the bar and the glass.
        private readonly Random random = new Random(11);

        private static readonly uint[] Walls = { 0x8a78b4, 0x6f649e, 0xa27cae, 0x5f5a94, 0x94709c, 0x7a86b8 };
        private static readonly uint[] Neons = { 0xff4fa6, 0xff86c0, 0x5fd8f0, 0xb07cff, 0xff6f8f };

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
            Solid.Panel(At(0f, -420f, Street), At(Quay, -420f, Street), At(Quay, 420f, Street), At(0f, 420f, Street), AsoDemoMesh.Paint(0x3a2452, 0f));
            Solid.Panel(At(Quay, -420f, Street - 6f), At(Quay, -420f, Street), At(Quay, 420f, Street), At(Quay, 420f, Street - 6f), AsoDemoMesh.Paint(0x5a4278, 0.4f));
            // Straight lines on the water would bend if its corners were far apart.
            for (int row = 0; row < 6; row++)
            {
                for (int i = -9; i < 9; i++)
                {
                    float near = Quay + 760f * Mathf.Pow(row / 6f, 1.6f), far = Quay + 760f * Mathf.Pow((row + 1) / 6f, 1.6f);
                    Water.Panel(At(near, i * 260f, Street - 2f), At(far, i * 260f, Street - 2f), At(far, (i + 1) * 260f, Street - 2f), At(near, (i + 1) * 260f, Street - 2f), AsoDemoMesh.Paint(0xffffff));
                }
            }
        }

        // A city plan of blocks and streets, turned a little away from the room.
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
                    // The houses left and right of the view have their own place.
                    if (ahead < 74f && (way < -24f && way > -52f || way > 35f && way < 60f)) continue;
                    if (Expressway.Any(point => new Vector2(point.x + ahead, point.z - aside).magnitude < 15f)) continue;
                    float distance = new Vector2(ahead, aside).magnitude;
                    // Under the line of sight to the bay between -14 and 30 degrees, and up into the sky beside it.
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
            float seed = random.Next(200), lit = Some(0.22f, 0.5f);
            Vector2 window = front == 2 ? new Vector2(4f, 3.4f) : new Vector2(3.2f, 3.2f);
            Solid.Place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            Color32 colour = AsoDemoMesh.Paint(wall, 0.65f);
            float height = top - Street;
            int steps = height > 45f && Chance(0.6f) ? random.Next(2, 4) : 1;
            float from = Street, w = wide, d = deep;
            for (int i = 0; i < steps; i++)
            {
                float to = i == steps - 1 ? top : Mathf.Lerp(Street, top, 0.55f + 0.3f * i / (steps - 1f));
                Block(0f, 0f, from, to, w, d, colour, front, seed, lit, window);
                if (i < steps - 1 || distance > 95f) Rim(0f, 0f, to, w, d, 0.5f, colour);
                from = to;
                if (i < steps - 1)
                {
                    w *= Some(0.66f, 0.84f);
                    d *= Some(0.66f, 0.84f);
                }
            }
            if (distance < 95f) Roof(top, w, d, colour, distance);
            else if (Chance(0.45f)) Mast(Some(-w, w) * 0.25f, Some(-d, d) * 0.25f, top, Some(4f, 11f));
            if (distance > 40f && Chance(0.24f)) Crown(top, w, d);
            if (distance > 34f && distance < 190f && height > 26f && Chance(0.34f)) SignOn(foot, turn, top, w, d);
            Solid.Place = Matrix4x4.identity;
        }

        private void Block(float x, float z, float from, float to, float wide, float deep, Color32 colour, int front, float seed, float lit, Vector2 window, float strength = 1f)
        {
            Solid.Kind = new Vector4(front, seed, lit, strength);
            Solid.Box(new Vector3(x, (from + to) / 2f, z), new Vector3(wide, to - from, deep), colour, "ud", window);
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

        // What stands on a roof. Everything has a use: cooling, water, stairs, a garden with lamps.
        private void Roof(float top, float wide, float deep, Color32 colour, float distance)
        {
            Rim(0f, 0f, top, wide, deep, 1f, colour);
            Color32 metal = AsoDemoMesh.Paint(0xa79cc4, 0.7f), dark = AsoDemoMesh.Paint(0x5d4f80, 0.6f);
            float x = wide * 0.24f * (Chance(0.5f) ? 1f : -1f), z = deep * 0.22f * (Chance(0.5f) ? 1f : -1f);
            // The house of the stairs, with a lamp over its door.
            Plain(new Vector3(x, top + 1.5f, z), new Vector3(4.4f, 3f, 3.6f), colour);
            Plain(new Vector3(x, top + 3.1f, z), new Vector3(4.8f, 0.25f, 4f), metal);
            float door = x > 0f ? -1f : 1f;
            Plain(new Vector3(x + door * 2.22f, top + 1.1f, z), new Vector3(0.08f, 2.1f, 1f), AsoDemoMesh.Paint(0xffc79a, 0f), "d", 1f);
            Shine(new Vector3(x + door * 2.6f, top + 2f, z), 3.2f, 0xff9a70, 0.5f);

            switch (random.Next(3))
            {
                case 0:
                    // Cooling: boxes in a row with a round fan on each, and the duct between them.
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 unit = new Vector3(-x + (i - 1) * 2.9f, top, -z);
                        Plain(unit + Vector3.up * 0.95f, new Vector3(2.3f, 1.7f, 2.3f), metal);
                        Solid.Lathe(unit + Vector3.up * 1.8f, dark, 10, new Vector2(0.95f, 0f), new Vector2(0.95f, 0.25f), new Vector2(0.95f, 0.25f), new Vector2(0f, 0.1f));
                    }
                    Plain(new Vector3(-x, top + 0.45f, -z - 1.6f), new Vector3(9f, 0.7f, 0.7f), dark);
                    break;
                case 1:
                    // A water tank on legs.
                    Vector3 tank = new Vector3(-x, top, -z);
                    foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 }) Plain(tank + new Vector3(a * 1.1f, 1.1f, b * 1.1f), new Vector3(0.2f, 2.2f, 0.2f), dark);
                    Solid.Lathe(tank + Vector3.up * 2.2f, metal, 14, new Vector2(0f, 0f), new Vector2(1.8f, 0f), new Vector2(1.8f, 0f), new Vector2(1.8f, 2.6f), new Vector2(1.95f, 2.6f), new Vector2(0f, 3.7f));
                    Plain(tank + new Vector3(3.4f, 0.7f, 0f), new Vector3(1.6f, 1.3f, 2.6f), metal);
                    break;
                default:
                    // A garden: beds, and lamps on a string.
                    foreach (int side in new[] { -1, 1 })
                    {
                        Plain(new Vector3(-x, top + 0.3f, -z + side * 2.2f), new Vector3(6.5f, 0.6f, 1.1f), dark);
                        for (int i = 0; i < 4; i++) Solid.Ball(new Vector3(-x - 2.6f + i * 1.75f, top + 0.95f, -z + side * 2.2f), new Vector2(Some(0.6f, 0.95f), Some(0.5f, 0.85f)), AsoDemoMesh.Paint(0x4f8088), 7, 4);
                    }
                    foreach (int side in new[] { -1, 1 }) Plain(new Vector3(-x + side * 3.6f, top + 1.6f, -z), new Vector3(0.12f, 3.2f, 0.12f), metal);
                    foreach (Vector3 bulb in AsoDemoMesh.Hang(new Vector3(-x - 3.6f, top + 3.1f, -z), new Vector3(-x + 3.6f, top + 3.1f, -z), 0.6f))
                    {
                        Plain(bulb, Vector3.one * 0.16f, AsoDemoMesh.Paint(0xffe0c0, 0f), "", 1f);
                        Shine(bulb, 0.75f, 0xffa878, 0.5f);
                    }
                    break;
            }
            if (Chance(0.5f)) Mast(wide * 0.36f, -deep * 0.36f, top, Some(4f, 8f));
        }

        private void Mast(float x, float z, float top, float tall)
        {
            Plain(new Vector3(x, top + tall / 2f, z), new Vector3(0.35f, tall, 0.35f), AsoDemoMesh.Paint(0x6a5a90, 0.3f));
            Vector3 tip = new Vector3(x, top + tall + 0.2f, z);
            Plain(tip, Vector3.one * 0.5f, AsoDemoMesh.Paint(0xff5a7c, 0f), "", 1f);
            Light.Halo(Solid.Place.MultiplyPoint3x4(tip), 3.4f, AsoDemoMesh.Paint(0xff3a68, 0.8f), Some(1.1f, 1.7f), Some(0f, 1f));
        }

        private void Shine(Vector3 place, float radius, uint colour, float strength)
        {
            Light.Halo(Solid.Place.MultiplyPoint3x4(place), radius, AsoDemoMesh.Paint(colour, strength));
        }

        // A line of light around the top.
        private void Crown(float top, float wide, float deep)
        {
            Plain(new Vector3(0f, top - 1.2f, 0f), new Vector3(wide + 0.25f, 0.45f, deep + 0.25f), AsoDemoMesh.Paint(Any(Neons), 0f), "", 1f);
        }

        // What the signs sell, from the lowest picture up: noodles, records and drinks, a bath, flowers and tea.
        private static readonly int[][] Shops = { new[] { 0, 3, 1 }, new[] { 10, 4, 2 }, new[] { 11, 12 }, new[] { 0, 6 } };
        private int shop = 2;

        // An upright sign of pictures on the side that looks to the room.
        private void SignOn(Vector3 foot, float turn, float top, float wide, float deep)
        {
            float size = Some(3.2f, 4.4f);
            Vector3 place = new Vector3(wide / 2f + 0.5f, top - 3f - size * 1.5f, (Chance(0.5f) ? 1f : -1f) * (deep / 2f - size * 0.62f));
            SignBoard(place, size, Any(Neons), shop++ % Shops.Length);
        }

        private void SignBoard(Vector3 place, float size, uint neon, int trade)
        {
            int pictures = Shops[trade].Length;
            float tall = size * pictures;
            Plain(place - Vector3.right * 0.2f, new Vector3(0.6f, tall + 0.5f, size + 0.5f), AsoDemoMesh.Paint(0x3a2450, 0.2f), "");
            Color32 colour = AsoDemoMesh.Paint(neon, 0f);
            for (int i = 0; i < pictures; i++)
            {
                Solid.Kind = new Vector4(-3f, 0f, 0f, 1.1f);
                Solid.Card(place + new Vector3(0.12f, (i - (pictures - 1) / 2f) * size, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(size, size), AsoDemoAtlas.Sign(Shops[trade][i]), colour);
            }
            foreach (int side in new[] { -1, 1 }) Plain(place + new Vector3(0.12f, 0f, side * (size / 2f + 0.12f)), new Vector3(0.12f, tall + 0.4f, 0.14f), colour, "", 1f);
            Shine(place + Vector3.right * 1.2f, tall * 0.85f, neon, 0.20f);
        }

        // Two tall houses that hold the view between them, near enough to look into.
        private void Frames()
        {
            Tall(At(58f, -41f, 0f), 17f, 19f, 34f, 0x7a6cae, 0, 0.52f, 0x5fd8f0, 0);
            Tall(At(41f, -34f, 0f), 14f, 13f, -5f, 0x9a74aa, 5, 0.5f, 0, 0);
            Tall(At(54f, 53f, 0f), 18f, 18f, 27f, 0x6a62a4, 3, 0.45f, 0xff4fa6, 1);
            Tall(At(35f, 38f, 0f), 13f, 13f, -8f, 0x8a78b4, 0, 0.5f, 0, 0);
        }

        private void Tall(Vector3 foot, float wide, float deep, float top, uint wall, int front, float lit, uint neon, int sign)
        {
            float turn = foot.z > 0f ? 24f : -14f;
            Solid.Place = Matrix4x4.TRS(foot, Quaternion.Euler(0f, turn, 0f), Vector3.one);
            Color32 colour = AsoDemoMesh.Paint(wall, 0.8f);
            Vector2 window = new Vector2(3.1f, 3.1f);
            Block(0f, 0f, Street, neon == 0 ? top : top - 9f, wide, deep, colour, front, sign * 7 + 3, lit, window);
            if (neon == 0) Roof(top, wide, deep, colour, 30f);
            else
            {
                Rim(0f, 0f, top - 9f, wide, deep, 1f, colour);
                Block(0f, 0f, top - 9f, top, wide * 0.72f, deep * 0.72f, colour, 2, 5f, 0.6f, window);
                Rim(0f, 0f, top, wide * 0.72f, deep * 0.72f, 1f, colour);
                Crown(top, wide * 0.72f, deep * 0.72f);
                Mast(2f, 1f, top, 9f);
                // Ledges, so that the walls catch the light of the moon.
                for (float y = -40f; y < top - 12f; y += 15.5f) Plain(new Vector3(0f, y, 0f), new Vector3(wide + 0.8f, 0.45f, deep + 0.8f), colour, "");
                SignBoard(new Vector3(wide / 2f + 0.7f, 4.5f, (foot.z > 0f ? -1f : 1f) * (deep / 2f - 2.9f)), 5.2f, neon, sign);
            }
            Solid.Place = Matrix4x4.identity;
        }

        private void Roads()
        {
            Color32 none = AsoDemoMesh.Paint(0xffffff, 0f);
            Deck(Expressway, 11f);
            for (int i = 6; i < Expressway.Length; i += 6) Plain(new Vector3(Expressway[i].x, (Street + Expressway[i].y) / 2f - 1f, Expressway[i].z), new Vector3(2.4f, Expressway[i].y - Street - 1.5f, 2.4f), AsoDemoMesh.Paint(0x6a5a90, 0.5f));
            // Streets between the houses, which shimmer through the haze below.
            Quaternion turn = Quaternion.Euler(0f, 11f, 0f);
            Solid.Kind = new Vector4(-2f, 0f, 0f, 0f);
            for (int i = -5; i <= 5; i++) Solid.Road(new[] { turn * At(2f, (i + 0.5f) * 27f, Street + 0.4f), turn * At(Quay, (i + 0.5f) * 27f, Street + 0.4f) }, 9f, none);
            for (int i = 0; i < 6; i++) Solid.Road(new[] { turn * At(12.5f + i * 27f, -190f, Street + 0.7f), turn * At(12.5f + i * 27f, 190f, Street + 0.7f) }, 8f, none);
            Solid.Road(new[] { At(Quay - 6f, -400f, Street + 1f), At(Quay - 6f, 400f, Street + 1f) }, 11f, none);
        }

        // A road with its walls, and lamps along it.
        private void Deck(IList<Vector3> path, float wide)
        {
            Solid.Kind = new Vector4(-2f, 0f, 0f, 0f);
            Solid.Road(path, wide, AsoDemoMesh.Paint(0xffffff, 0f));
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], b = path[i + 1];
                Vector3 across = Vector3.Cross(Vector3.up, (b - a).normalized).normalized * wide / 2f;
                Solid.Kind = new Vector4(-1f, 0f, 0f, 0f);
                Color32 wall = AsoDemoMesh.Paint(0x8674b0, 0f);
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
                Shine(lamp + Vector3.up * 6.2f, 4.2f, 0xff9a86, 0.42f);
            }
        }

        // A hanging bridge that runs out towards the moon.
        private void Bridge()
        {
            Vector3 along = (BridgeTo - BridgeFrom).normalized, across = Vector3.Cross(Vector3.up, along).normalized * 8f;
            Vector3[] path = Enumerable.Range(0, 25).Select(i => Vector3.Lerp(BridgeFrom, BridgeTo, i / 24f)).ToArray();
            Solid.Kind = new Vector4(-2f, 0f, 0f, 0f);
            Solid.Road(path, 15f, AsoDemoMesh.Paint(0xffffff, 0f));
            Color32 steel = AsoDemoMesh.Paint(0x8a72b8, 0.6f);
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
                    Mast(side * 8.6f, 0f, foot.y + Tower, 3f);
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
                Light.Halo(path[i], 2.3f, AsoDemoMesh.Paint(0xffc4d0, 0.9f));
            }
        }

        private void Rain()
        {
            for (int i = 0; i < 130; i++) Light.Rain(At(Some(4.9f, 15f), Some(-13f, 13f), Some(0f, 3f)), Some(0.16f, 0.34f), AsoDemoMesh.Paint(0xffb8dc, 0.30f), Some(0.55f, 0.8f), Some(0f, 1f));
        }
    }
}
