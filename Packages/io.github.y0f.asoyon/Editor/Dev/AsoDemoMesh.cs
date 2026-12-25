// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Asoyon.Editor
{
    // Selects the extra texture coordinates that the mesh keeps for its shader.
    public enum AsoDemoSkin { Room, Glow, City, Halo }

    public sealed class AsoDemoMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<Vector2> pictures = new List<Vector2>();
        private readonly List<Vector4> kinds = new List<Vector4>();
        private readonly List<Vector4> faces = new List<Vector4>();
        private readonly List<int> triangles = new List<int>();

        // Applied to the shapes added next.
        public Matrix4x4 Place = Matrix4x4.identity;

        // The part of the atlas on each side of the shapes added next.
        public Rect Skin = AsoDemoAtlas.White;

        // Extra texture coordinates for the shaders of the lamps, the city and the halos. In the room: what a surface does under black light, and how strongly.
        public Vector4 Kind;

        public static Color32 Paint(uint rgb, float alpha = 0.1f)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)(Mathf.Clamp01(alpha) * 255f));
        }

        public static Color32 Shade(Color32 color, float by)
        {
            return new Color32((byte)Mathf.Clamp(color.r * by, 0, 255), (byte)Mathf.Clamp(color.g * by, 0, 255), (byte)Mathf.Clamp(color.b * by, 0, 255), color.a);
        }

        private int Point(Vector3 position, Vector3 normal, Color32 color, Vector2 picture, Vector4 face)
        {
            vertices.Add(Place.MultiplyPoint3x4(position));
            normals.Add(Place.MultiplyVector(normal).normalized);
            colors.Add(color);
            pictures.Add(Rect.NormalizedToPoint(Skin, picture));
            kinds.Add(Kind);
            faces.Add(face);
            return vertices.Count - 1;
        }

        // The corners run clockwise as seen from the front, from the lower left. repeat is how often a house front fits.
        public void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, Vector2? repeat = null)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Vector2 size = new Vector2((d - a).magnitude, (b - a).magnitude);
            int first = vertices.Count;
            int i = 0;
            foreach (Vector3 corner in new[] { a, b, c, d })
            {
                Vector2 at = new Vector2(i == 2 || i == 3 ? 1f : 0f, i == 1 || i == 2 ? 1f : 0f);
                int point = Point(corner, normal, color, at, new Vector4(at.x * size.x, at.y * size.y, size.x, size.y));
                if (repeat != null) pictures[point] = Vector2.Scale(at, repeat.Value);
                i++;
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        // without names sides to omit: l and r are -x and +x, d and u are -y and +y, f and b are -z and +z.
        public void Box(Vector3 center, Vector3 size, Color32 color, string without = "", Vector2? window = null)
        {
            Vector3 h = size / 2f;
            Vector3 P(int x, int y, int z) { return center + new Vector3(x * h.x, y * h.y, z * h.z); }
            Vector2? Windows(float wide) { return window == null ? (Vector2?)null : new Vector2(Mathf.Max(1f, Mathf.Round(wide / window.Value.x)), Mathf.Max(1f, Mathf.Round(size.y / window.Value.y))); }
            if (!without.Contains("f")) Panel(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), color, Windows(size.x));
            if (!without.Contains("b")) Panel(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), color, Windows(size.x));
            if (!without.Contains("l")) Panel(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), color, Windows(size.z));
            if (!without.Contains("r")) Panel(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), color, Windows(size.z));
            if (!without.Contains("u")) Panel(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), color);
            if (!without.Contains("d")) Panel(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), color);
        }

        // The sloped edge and the sides of a slab that stands off a wall. A card fills its front.
        public void Rim(Vector3 back, Quaternion turn, Vector2 size, float deep, float bevel, Color32 color)
        {
            Vector3 P(int corner, float inset, float off)
            {
                float x = corner == 0 || corner == 1 ? -1f : 1f, y = corner == 0 || corner == 3 ? -1f : 1f;
                return back + turn * new Vector3(x * (size.x / 2f - inset), y * (size.y / 2f - inset), -off);
            }
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Panel(P(i, 0f, 0f), P(next, 0f, 0f), P(next, 0f, deep - bevel), P(i, 0f, deep - bevel), color);
                Panel(P(i, 0f, deep - bevel), P(next, 0f, deep - bevel), P(next, bevel, deep), P(i, bevel, deep), color);
            }
        }

        public void Slab(Vector3 back, Quaternion turn, Vector2 size, float deep, Color32 color, float bevel = 0.006f)
        {
            Rim(back, turn, size, deep, bevel, color);
            Card(back + turn * Vector3.back * deep, turn, size - Vector2.one * bevel * 2f, Skin, color);
        }

        // A box with sloped edges. The normals of the faces run on over the slopes, so the edges look round, and a little lighter, as if worn.
        // With a grain the picture is wood: it runs along the axis with that number at its real size, and mirrors where it ends.
        public void Bevel(Vector3 center, Vector3 size, float bevel, Color32 color, int grain = -1, float worn = 1.3f)
        {
            Vector3 half = size / 2f;
            Color32 edge = Shade(color, worn);
            Rect skin = Skin;
            Vector3 Out(int axis, float side)
            {
                Vector3 normal = Vector3.zero;
                normal[axis] = side;
                return normal;
            }
            int Corner(int axis, Vector3 sign, Color32 tone)
            {
                Vector3 place = half - Vector3.one * bevel;
                place[axis] = half[axis];
                place = Vector3.Scale(place, sign);
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                if (v != grain && (u == grain || (grain < 0 ? u == 1 : size[u] > size[v]))) (u, v) = (v, u);
                Vector2 picture = new Vector2((place[u] + half[u]) / size[u], (place[v] + half[v]) / size[v]);
                if (grain == axis) (picture, Skin) = (new Vector2(picture.y * Mathf.Min(size[v] * 2f, 1f), picture.x * Mathf.Min(size[u] * 8f, 1f)), AsoDemoAtlas.EndGrain);
                else if (grain >= 0) picture = new Vector2(Mathf.PingPong((place[u] + half[u]) / AsoDemoAtlas.WoodWide, 1f), Mathf.PingPong((place[v] + half[v]) / AsoDemoAtlas.WoodLong, 1f));
                int point = Point(center + place, Out(axis, sign[axis]), tone, picture, Vector4.zero);
                Skin = skin;
                return point;
            }
            // The parts of a side, cut where the picture turns back.
            IEnumerable<(float, float)> Runs(int axis)
            {
                List<float> cuts = new List<float> { -1f };
                float span = axis == grain ? AsoDemoAtlas.WoodLong : AsoDemoAtlas.WoodWide;
                if (grain >= 0) for (float at = span; at < size[axis] - bevel; at += span) cuts.Add((at - half[axis]) / (half[axis] - bevel));
                cuts.Add(1f);
                return cuts.Zip(cuts.Skip(1), (from, to) => (from, to));
            }
            foreach (float a in new[] { -1f, 1f })
            {
                foreach (float b in new[] { -1f, 1f })
                {
                    foreach (float c in new[] { -1f, 1f })
                    {
                        Vector3 sign = new Vector3(a, b, c);
                        Face(Corner(0, sign, edge), Corner(1, sign, edge), Corner(2, sign, edge));
                    }
                    for (int axis = 0; axis < 3; axis++)
                    {
                        int u = (axis + 1) % 3, v = (axis + 2) % 3;
                        foreach ((float from, float to) in Runs(v))
                        {
                            Vector3 low = Vector3.zero, high = Vector3.zero;
                            low[axis] = high[axis] = a;
                            low[u] = high[u] = b;
                            low[v] = from;
                            high[v] = to;
                            Side(Corner(axis, low, edge), Corner(axis, high, edge), Corner(u, high, edge), Corner(u, low, edge));
                        }
                    }
                }
                for (int axis = 0; axis < 3; axis++)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    Vector3 At(float x, float y)
                    {
                        Vector3 sign = Out(axis, a);
                        sign[u] = x;
                        sign[v] = y;
                        return sign;
                    }
                    foreach ((float left, float right) in Runs(u))
                    {
                        foreach ((float low, float high) in Runs(v)) Side(Corner(axis, At(left, low), color), Corner(axis, At(left, high), color), Corner(axis, At(right, high), color), Corner(axis, At(right, low), color));
                    }
                }
            }
        }

        // Visible from its -z side.
        public void Card(Vector3 center, Quaternion turn, Vector2 size, Rect picture, Color32 color)
        {
            Rect before = Skin;
            Skin = picture;
            Vector3 x = turn * Vector3.right * size.x / 2f, y = turn * Vector3.up * size.y / 2f;
            Panel(center - x - y, center - x + y, center + x + y, center + x - y, color);
            Skin = before;
        }

        // The shader turns the disc to the viewer, so all corners are at the center.
        // A night light stays on in the dark, and a sign stays on dimmed.
        public void Halo(Vector3 center, float radius, Color32 color, float speed = 0f, float phase = 0f, bool night = false, bool sign = false)
        {
            Kind = new Vector4(sign ? 3f : night ? 2f : 0f, radius, speed, phase);
            Corners(center, color);
        }

        public void Rain(Vector3 center, float length, Color32 color, float speed, float phase)
        {
            Kind = new Vector4(1f, length, speed, phase);
            Corners(center, color);
        }

        private void Corners(Vector3 center, Color32 color)
        {
            int first = vertices.Count;
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
            {
                pictures[Point(center, Vector3.up, color, Vector2.zero, Vector4.zero)] = corner;
            }
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        // The band is visible from above, and its picture runs in metres along the path.
        public void Road(IList<Vector3> path, float width, Color32 color)
        {
            float run = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, along).normalized * width / 2f;
                if (i > 0) run += (path[i] - path[i - 1]).magnitude;
                pictures[Point(path[i] - across, Vector3.up, color, Vector2.zero, Vector4.zero)] = new Vector2(run, 0f);
                pictures[Point(path[i] + across, Vector3.up, color, Vector2.zero, Vector4.zero)] = new Vector2(run, 1f);
                int n = vertices.Count;
                if (i > 0) Side(n - 4, n - 3, n - 1, n - 2);
            }
        }

        // With an end radius the tube grows thinner or thicker along its way.
        public void Tube(IList<Vector3> path, float radius, Color32 color, int sides = 6, float? end = null)
        {
            int first = vertices.Count;
            Vector3 across = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                // Carried along the path, because a new axis at each point would twist the tube shut.
                across = (i == 0 ? Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up) : Vector3.ProjectOnPlane(across, along)).normalized;
                Vector3 other = Vector3.Cross(along, across);
                float thick = Mathf.Lerp(radius, end ?? radius, (float)i / (path.Count - 1));
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 normal = across * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    Point(path[i] + normal * thick, normal, color, new Vector2((float)s / sides, 0.5f), Vector4.zero);
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + i * (sides + 1) + s;
                    Side(a, a + 1, a + sides + 2, a + sides + 1);
                }
            }
        }

        // slack is how far the middle hangs down.
        public static Vector3[] Hang(Vector3 from, Vector3 to, float slack, int steps = 8)
        {
            return Enumerable.Range(0, steps + 1).Select(i => (float)i / steps).Select(t => Vector3.Lerp(from, to, t) + Vector3.down * slack * 4f * t * (1f - t)).ToArray();
        }

        // A cushion with round edges. Its crown is how far the two faces on that axis swell in the middle.
        public void Soft(Vector3 center, Vector3 size, float radius, Color32 color, int crowned = -1, float crown = 0f, string without = "")
        {
            const int Steps = 3;
            Vector3 half = size / 2f, inner = half - Vector3.one * radius;
            for (int face = 0; face < 6; face++)
            {
                if (without.Contains("rludbf"[face])) continue;
                int axis = face / 2, u = (axis + 1) % 3, v = (axis + 2) % 3, first = vertices.Count;
                float side = face % 2 == 0 ? 1f : -1f, swell = axis == crowned ? crown : 0f;
                // Where each row stands on the flat part, from -1 to 1, and how far it leans over the edge.
                int flat = swell > 0f ? 6 : 2, line = 2 * Steps + flat + 1;
                (float at, float lean) Row(int i)
                {
                    if (i < Steps) return (-1f, Mathf.Tan(Mathf.PI / 4f * ((float)i / Steps - 1f)));
                    return i > Steps + flat ? (1f, Mathf.Tan(Mathf.PI / 4f * (i - Steps - flat) / Steps)) : ((i - Steps) * 2f / flat - 1f, 0f);
                }
                for (int i = 0; i < line; i++)
                {
                    for (int j = 0; j < line; j++)
                    {
                        (float a, float leanA) = Row(i);
                        (float b, float leanB) = Row(j);
                        float fallA = 1f - a * a, fallB = 1f - b * b;
                        Vector3 outward = Vector3.zero, place = Vector3.zero;
                        outward[axis] = side;
                        outward[u] = leanA;
                        outward[v] = leanB;
                        outward.Normalize();
                        place[axis] = side * (inner[axis] + swell * fallA * fallA * fallB * fallB);
                        place[u] = a * inner[u];
                        place[v] = b * inner[v];
                        place += outward * radius;
                        outward[u] += swell * 4f * a * fallA * fallB * fallB / inner[u];
                        outward[v] += swell * 4f * b * fallB * fallA * fallA / inner[v];
                        // Mirrored in the middle, which doubles the size of the weave in the picture.
                        Point(center + place, outward, color, new Vector2(Mathf.Abs(place[u]) / half[u], Mathf.Abs(place[v]) / half[v]), Vector4.zero);
                    }
                }
                for (int i = 0; i < line - 1; i++)
                {
                    for (int j = 0; j < line - 1; j++) Side(first + i * line + j, first + i * line + j + 1, first + (i + 1) * line + j + 1, first + (i + 1) * line + j);
                }
            }
        }

        // The piping on the edge of such a cushion, around its face on the axis.
        public void Piping(Vector3 center, Vector3 size, float radius, int axis, float side, Color32 color)
        {
            const int Steps = 6;
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            Vector3 inner = size / 2f - Vector3.one * radius;
            Tube(Enumerable.Range(0, 4 * Steps + 5).Select(i =>
            {
                int corner = i / (Steps + 1) % 4;
                float angle = (corner + i % (Steps + 1) / (float)Steps) * Mathf.PI / 2f;
                Vector3 place = Vector3.zero;
                place[axis] = side * (inner[axis] + radius * 0.72f);
                place[u] = (corner == 0 || corner == 3 ? 1f : -1f) * inner[u] + Mathf.Cos(angle) * radius * 0.72f;
                place[v] = (corner < 2 ? 1f : -1f) * inner[v] + Mathf.Sin(angle) * radius * 0.72f;
                return center + place;
            }).ToArray(), 0.0055f, color, 6);
        }

        // A stuffed cushion with round corners. It is fullest below the middle, where the filling has sunk, and flat where it rests.
        // The seam runs around its outline and is returned as a path for piping.
        public Vector3[] Pillow(float size, float thick, Color32 color)
        {
            const int Steps = 14;
            Vector3 At(float x, float y, float side)
            {
                // Corners that are round, not pointed: the square is pulled towards a circle there.
                float round = 1f - 0.2f * x * x * y * y, low = 0.5f - 0.5f * y;
                float full = Mathf.Pow(Mathf.Max((1f - x * x * x * x) * (1f - y * y * y * y), 0f), 0.5f);
                float fold = 0.035f * Mathf.Sin(7f * (x - y) + side) * Mathf.Pow(Mathf.Abs(x * y), 1.5f) + 0.03f * Mathf.Sin(3f * x + 2f * y + side);
                float wide = 1f + 0.07f * low * (1f - x * x), tall = 1f - 0.06f * low * low;
                return new Vector3(x * round * wide * size / 2f, y * round * tall * size / 2f, side * full * (1f + fold + 0.22f * low) * thick / 2f);
            }
            float Row(int i) { return Mathf.Sin(Mathf.PI / 2f * (2f * i / Steps - 1f)); }
            foreach (float side in new[] { -1f, 1f })
            {
                int first = vertices.Count;
                for (int i = 0; i <= Steps; i++)
                {
                    for (int j = 0; j <= Steps; j++)
                    {
                        float x = Row(i), y = Row(j), nearX = Mathf.Clamp(x, -0.97f, 0.97f), nearY = Mathf.Clamp(y, -0.97f, 0.97f);
                        Vector3 normal = Vector3.Cross(At(nearX + 0.02f, nearY, side) - At(nearX - 0.02f, nearY, side), At(nearX, nearY + 0.02f, side) - At(nearX, nearY - 0.02f, side)) * side;
                        float seam = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                        Point(At(x, y, side), normal, Shade(color, Mathf.Lerp(1.08f, 0.72f, Mathf.Pow(seam, 6f))), new Vector2(Mathf.Abs(x), Mathf.Abs(y)), Vector4.zero);
                    }
                }
                for (int i = 0; i < Steps; i++)
                {
                    for (int j = 0; j < Steps; j++)
                    {
                        int a = first + i * (Steps + 1) + j;
                        Side(a, a + 1, a + Steps + 2, a + Steps + 1);
                    }
                }
            }
            List<Vector3> seamed = new List<Vector3>();
            for (int i = 0; i <= 4 * Steps; i++)
            {
                int edge = i / Steps % 4;
                float along = Row(i % Steps);
                seamed.Add(At(edge == 0 ? along : edge == 1 ? 1f : edge == 2 ? -along : -1f, edge == 0 ? -1f : edge == 1 ? along : edge == 2 ? 1f : -along, 0f));
            }
            return seamed.ToArray();
        }

        // A round sheet with its picture seen from above. As wood it has two halves of veneer that mirror each other.
        public void Disc(Vector3 center, float radius, Color32 color, int sides, bool wood = false)
        {
            for (int half = 0; half < (wood ? 2 : 1); half++)
            {
                Vector2 Picture(Vector2 at) { return wood ? new Vector2(Mathf.Abs(at.x) * radius / AsoDemoAtlas.WoodWide, at.y * radius / AsoDemoAtlas.WoodLong + 0.5f) : at / 2f + Vector2.one * 0.5f; }
                int middle = Point(center, Vector3.up, color, Picture(Vector2.zero), Vector4.zero);
                for (int s = 0; s <= (wood ? sides / 2 : sides); s++)
                {
                    float angle = s * Mathf.PI * 2f / sides + (wood ? (half - 0.5f) * Mathf.PI : 0f);
                    Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Point(center + new Vector3(at.x, 0f, at.y) * radius, Vector3.up, color, Picture(at), Vector4.zero);
                    if (s > 0) Face(middle, middle + s, middle + s + 1);
                }
            }
        }

        // The soft shadow below a small round thing on a plain surface: its colour runs out into that of the surface.
        public void Pool(Vector3 center, float inner, float outer, Color32 surface)
        {
            const int Sides = 20;
            int first = vertices.Count;
            foreach ((float radius, float light) in new[] { (inner * 0.9f, 0.12f), (Mathf.Lerp(inner, outer, 0.22f), 0.35f), (Mathf.Lerp(inner, outer, 0.55f), 0.75f), (outer, 1f) })
            {
                for (int s = 0; s <= Sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / Sides;
                    Point(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, Vector3.up, Shade(surface, light), Vector2.one / 2f, Vector4.zero);
                    int n = vertices.Count - 1;
                    if (n - first > Sides && s > 0) Side(n - Sides - 2, n - Sides - 1, n, n - 1);
                }
            }
        }

        // A sheet with a round hole in the middle, visible from its -z side.
        public void Hole(Vector3 center, Quaternion turn, Vector2 size, float radius, Color32 color, int sides)
        {
            int first = vertices.Count;
            for (int s = 0; s <= sides; s++)
            {
                float angle = (s + 0.5f) * Mathf.PI * 2f / sides;
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // With a number of sides that divides by 8 the corners of the sheet lie between two points, so the points go to the corner.
                Vector2 rim = way / Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.y));
                if (s % (sides / 4) == sides / 8 || s % (sides / 4) == sides / 8 - 1) rim = new Vector2(Mathf.Sign(way.x), Mathf.Sign(way.y));
                foreach (Vector2 at in new[] { way * radius, Vector2.Scale(rim, size / 2f) }) Point(center + turn * new Vector3(at.x, at.y, 0f), turn * Vector3.back, color, new Vector2(at.x / size.x + 0.5f, at.y / size.y + 0.5f), Vector4.zero);
                if (s > 0) Side(first + 2 * s - 2, first + 2 * s - 1, first + 2 * s + 1, first + 2 * s);
            }
        }

        // A rim around a rectangle on the ground, its corners cut to meet. The outline holds (inset, height) points from the outside in.
        public void Frame(Vector2 size, Color32 color, params Vector2[] outline)
        {
            Vector3 At(int corner, Vector2 point)
            {
                float x = corner == 0 || corner == 3 ? -1f : 1f, z = corner < 2 ? -1f : 1f;
                return new Vector3(x * (size.x / 2f - point.x), point.y, z * (size.y / 2f - point.x));
            }
            for (int corner = 0; corner < 4; corner++)
            {
                int next = (corner + 1) % 4;
                for (int i = 0; i < outline.Length - 1; i++) Panel(At(corner, outline[i]), At(corner, outline[i + 1]), At(next, outline[i + 1]), At(next, outline[i]), color);
            }
        }

        // A plate with round corners, visible from its -z side: a face, a sloped edge and a side.
        public void Pad(Vector3 center, Quaternion turn, Vector2 size, float corner, float deep, float bevel, Color32 color)
        {
            const int Steps = 6;
            int around = 4 * (Steps + 1);
            Vector3 back = turn * Vector3.back;
            (Vector2 at, Vector2 way) Edge(int i)
            {
                int quarter = i / (Steps + 1) % 4;
                float angle = (quarter + i % (Steps + 1) / (float)Steps) * Mathf.PI / 2f;
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                return (new Vector2((quarter == 0 || quarter == 3 ? 1f : -1f) * (size.x / 2f - corner), (quarter < 2 ? 1f : -1f) * (size.y / 2f - corner)) + way * corner, way);
            }
            Vector2 Share(Vector2 at) { return new Vector2(at.x / size.x + 0.5f, at.y / size.y + 0.5f); }
            int middle = Point(center + back * deep, back, color, Vector2.one / 2f, Vector4.zero), first = vertices.Count;
            for (int i = 0; i <= around; i++)
            {
                (Vector2 at, Vector2 way) = Edge(i % around);
                Vector3 outward = turn * new Vector3(way.x, way.y, 0f);
                Vector2 inner = at - way * bevel;
                Point(center + turn * new Vector3(inner.x, inner.y, -deep), back, color, Share(inner), Vector4.zero);
                Point(center + turn * new Vector3(inner.x, inner.y, -deep), (back + outward * 0.4f).normalized, color, Share(inner), Vector4.zero);
                Point(center + turn * new Vector3(at.x, at.y, bevel - deep), outward, color, Share(at), Vector4.zero);
                Point(center + turn * new Vector3(at.x, at.y, 0f), outward, color, Share(at), Vector4.zero);
                if (i == 0) continue;
                int a = first + 4 * (i - 1), b = a + 4;
                Face(middle, a, b);
                Side(a + 1, b + 1, b + 2, a + 2);
                Side(a + 2, b + 2, b + 3, a + 3);
            }
        }

        private void Side(int a, int b, int c, int d)
        {
            Face(a, b, c);
            Face(a, c, d);
        }

        // Winds the triangle to face its normals.
        private void Face(int a, int b, int c)
        {
            Vector3 front = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            bool turned = Vector3.Dot(front, normals[a] + normals[b] + normals[c]) < 0f;
            triangles.AddRange(turned ? new[] { a, c, b } : new[] { a, b, c });
        }

        // The outline holds (radius, height) points. A doubled point makes a hard edge.
        public void Lathe(Vector3 foot, Color32 color, int sides, params Vector2[] outline)
        {
            Lathe(foot, color, sides, outline, null);
        }

        // With tones each point of the outline has its own share of the colour.
        public void Lathe(Vector3 foot, Color32 color, int sides, Vector2[] outline, float[] tones)
        {
            int first = vertices.Count;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 before = i > 0 && outline[i - 1] != outline[i] ? outline[i] - outline[i - 1] : Vector2.zero;
                Vector2 after = i < outline.Length - 1 && outline[i + 1] != outline[i] ? outline[i + 1] - outline[i] : Vector2.zero;
                Vector2 along = (before.normalized + after.normalized).normalized;
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Point(foot + outward * outline[i].x + Vector3.up * outline[i].y, outward * along.y - Vector3.up * along.x, tones == null ? color : Shade(color, tones[i]), new Vector2((float)s / sides, (float)i / (outline.Length - 1)), Vector4.zero);
                }
            }
            for (int i = 0; i < outline.Length - 1; i++)
            {
                if (outline[i] == outline[i + 1]) continue;
                for (int s = 0; s < sides; s++)
                {
                    int a = first + i * (sides + 1) + s, b = a + sides + 1;
                    if (outline[i].x > 0f) Face(a, b, a + 1);
                    if (outline[i + 1].x > 0f) Face(a + 1, b, b + 1);
                }
            }
        }

        public void Ball(Vector3 center, Vector2 radius, Color32 color, int sides = 20, int rings = 10)
        {
            Vector2[] outline = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float angle = Mathf.PI * i / rings - Mathf.PI / 2f;
                outline[i] = new Vector2(i == 0 || i == rings ? 0f : Mathf.Cos(angle) * radius.x, Mathf.Sin(angle) * radius.y);
            }
            Lathe(center, color, sides, outline);
        }

        public void Ring(Vector3 center, float radius, float thickness, Color32 color, int sides = 32)
        {
            const int Around = 6;
            int first = vertices.Count;
            for (int s = 0; s < sides; s++)
            {
                for (int end = 0; end < 2; end++)
                {
                    float turn = (s + end) * Mathf.PI * 2f / sides;
                    Vector3 outward = new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0f);
                    for (int t = 0; t <= Around; t++)
                    {
                        float angle = t * Mathf.PI * 2f / Around;
                        Vector3 normal = outward * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
                        Point(center + outward * radius + normal * thickness, normal, color, new Vector2(0.5f, 0.5f), Vector4.zero);
                    }
                }
                for (int t = 0; t < Around; t++)
                {
                    int a = first + s * 2 * (Around + 1) + t, b = a + Around + 1;
                    Side(a, a + 1, b + 1, b);
                }
            }
        }

        // Folded along the middle and visible from both sides.
        public void Leaf(Vector3 foot, float turn, float length, float lean, float width, Color32 color)
        {
            int steps = length > 0.5f ? 11 : 6;
            Rect before = Skin;
            Skin = AsoDemoAtlas.Leaf;
            Quaternion around = Quaternion.Euler(0f, turn, 0f);
            Vector3 outward = around * Vector3.forward, across = around * Vector3.right;
            const float Stem = 0.32f;
            for (int side = -1; side <= 1; side += 2)
            {
                int first = vertices.Count;
                Vector3 spine = foot;
                for (int i = 0; i <= steps; i++)
                {
                    float t = (float)i / steps, bend = lean * (0.3f + 0.9f * t * t);
                    Vector3 along = outward * Mathf.Sin(bend) + Vector3.up * Mathf.Cos(bend);
                    if (i > 0) spine += along * length / steps;
                    Vector3 up = (Vector3.up * Mathf.Sin(bend) - outward * Mathf.Cos(bend)) * side;
                    float blade = Mathf.Clamp01((t - Stem) / (1f - Stem));
                    float half = i == steps ? 0f : Mathf.Max(width * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(blade, 0.62f)), 0.8f) / 2f, Mathf.Min(0.006f, width * 0.06f));
                    Vector3 fold = up * side * half * 0.42f;
                    Color32 tone = Shade(color, 0.7f + 0.45f * t);
                    Point(spine - across * half + fold, up - across * side * 0.35f, tone, new Vector2(0.02f, t), Vector4.zero);
                    Point(spine, up, tone, new Vector2(0.5f, t), Vector4.zero);
                    Point(spine + across * half + fold, up + across * side * 0.35f, tone, new Vector2(0.98f, t), Vector4.zero);
                }
                for (int i = 0; i < steps; i++)
                {
                    int a = first + i * 3;
                    Side(a, a + 1, a + 4, a + 3);
                    Side(a + 1, a + 2, a + 5, a + 4);
                }
            }
            Skin = before;
        }

        // Hands the triangles that face straight up to one mesh and all others to another.
        public void Split(AsoDemoMesh level, AsoDemoMesh rest)
        {
            for (int i = 0; i < triangles.Count; i += 3)
            {
                bool flat = Enumerable.Range(i, 3).All(corner => normals[triangles[corner]].y > 0.999f);
                AsoDemoMesh to = flat ? level : rest;
                foreach (int corner in triangles.GetRange(i, 3))
                {
                    to.triangles.Add(to.vertices.Count);
                    to.vertices.Add(vertices[corner]);
                    to.normals.Add(normals[corner]);
                    to.colors.Add(colors[corner]);
                    to.pictures.Add(pictures[corner]);
                    to.kinds.Add(to.Kind);
                    to.faces.Add(faces[corner]);
                }
            }
        }

        public AsoDemoMesh Add(AsoDemoMesh other)
        {
            int first = vertices.Count;
            vertices.AddRange(other.vertices);
            normals.AddRange(other.normals);
            colors.AddRange(other.colors);
            pictures.AddRange(other.pictures);
            kinds.AddRange(other.kinds);
            faces.AddRange(other.faces);
            triangles.AddRange(other.triangles.Select(index => index + first));
            return this;
        }

        // Drops each triangle that turns its back on every place in the box where an eye can be.
        public AsoDemoMesh Seen(Bounds eyes)
        {
            List<int> kept = new List<int>();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = vertices[triangles[i]], front = Vector3.Cross(vertices[triangles[i + 1]] - a, vertices[triangles[i + 2]] - a);
                Vector3 nearest = eyes.center + Vector3.Scale(eyes.extents, new Vector3(Mathf.Sign(front.x), Mathf.Sign(front.y), Mathf.Sign(front.z)));
                if (Vector3.Dot(front, nearest - a) > 0f) kept.AddRange(triangles.GetRange(i, 3));
            }
            int[] used = kept.Distinct().OrderBy(index => index).ToArray();
            Dictionary<int, int> now = Enumerable.Range(0, used.Length).ToDictionary(i => used[i]);
            void Keep<T>(List<T> list)
            {
                T[] rest = used.Select(index => list[index]).ToArray();
                list.Clear();
                list.AddRange(rest);
            }
            Keep(vertices);
            Keep(normals);
            Keep(colors);
            Keep(pictures);
            Keep(kinds);
            Keep(faces);
            triangles.Clear();
            triangles.AddRange(kept.Select(index => now[index]));
            return this;
        }

        public Mesh Make(string name, AsoDemoSkin skin)
        {
            Mesh mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, pictures);
            // The second channel of the lamps belongs to the light map.
            if (skin == AsoDemoSkin.Room) mesh.SetUVs(2, kinds.ConvertAll(kind => (Vector2)kind));
            else mesh.SetUVs(skin == AsoDemoSkin.Glow ? 3 : 1, kinds);
            if (skin == AsoDemoSkin.City) mesh.SetUVs(2, faces);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
