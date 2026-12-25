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

        // Without edges the panels added next get no highlight along their border.
        public bool Edges = true;

        // Extra texture coordinates for the shaders of the lamps, the city and the halos.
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
            Vector2 size = Edges ? new Vector2((d - a).magnitude, (b - a).magnitude) : Vector2.zero;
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
            bool before = Edges;
            Edges = false;
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Panel(P(i, 0f, 0f), P(next, 0f, 0f), P(next, 0f, deep - bevel), P(i, 0f, deep - bevel), color);
                Panel(P(i, 0f, deep - bevel), P(next, 0f, deep - bevel), P(next, bevel, deep), P(i, bevel, deep), color);
            }
            Edges = before;
        }

        public void Slab(Vector3 back, Quaternion turn, Vector2 size, float deep, Color32 color, float bevel = 0.006f)
        {
            Rim(back, turn, size, deep, bevel, color);
            Card(back + turn * Vector3.back * deep, turn, size - Vector2.one * bevel * 2f, Skin, color);
        }

        // A box with sloped edges.
        public void Bevel(Vector3 center, Vector3 size, float bevel, Color32 color)
        {
            Vector3 half = size / 2f;
            Vector3 P(int axis, Vector3 sign)
            {
                Vector3 reach = half - Vector3.one * bevel;
                reach[axis] = half[axis];
                return center + Vector3.Scale(reach, sign);
            }
            Vector3 Sign(int axis, int u, int v, float a, float b, float c)
            {
                Vector3 sign = Vector3.zero;
                sign[axis] = a;
                sign[u] = b;
                sign[v] = c;
                return sign;
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + c) / 2f - center) < 0f;
                if (turned) Panel(d, c, b, a, color);
                else Panel(a, b, c, d, color);
            }
            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3, v = (axis + 2) % 3;
                foreach (float side in new[] { -1f, 1f })
                {
                    Quad(P(axis, Sign(axis, u, v, side, -1f, -1f)), P(axis, Sign(axis, u, v, side, -1f, 1f)), P(axis, Sign(axis, u, v, side, 1f, 1f)), P(axis, Sign(axis, u, v, side, 1f, -1f)));
                    foreach (float other in new[] { -1f, 1f })
                    {
                        Vector3 low = Sign(axis, u, v, side, other, -1f), high = Sign(axis, u, v, side, other, 1f);
                        Quad(P(axis, low), P(axis, high), P(u, high), P(u, low));
                    }
                }
            }
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float y in new[] { -1f, 1f })
                {
                    foreach (float z in new[] { -1f, 1f })
                    {
                        Vector3 sign = new Vector3(x, y, z), normal = sign.normalized;
                        int first = vertices.Count;
                        for (int axis = 0; axis < 3; axis++) Point(P(axis, sign), normal, color, Vector2.one * 0.5f, Vector4.zero);
                        Face(first, first + 1, first + 2);
                    }
                }
            }
        }

        // A line of light that has the same width from every side.
        public void Wire(Vector3 from, Vector3 to, float width, Color32 color)
        {
            Vector3 along = (to - from) / 2f;
            Vector3 across = Vector3.Cross(along, Mathf.Abs(along.normalized.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            FlatGlow((from + to) / 2f, along * 1.12f, across * width, color);
            FlatGlow((from + to) / 2f, along * 1.12f, Vector3.Cross(along.normalized, across) * width, color);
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
        public void Halo(Vector3 center, float radius, Color32 color, float speed = 0f, float phase = 0f)
        {
            Kind = new Vector4(0f, radius, speed, phase);
            Corners(center, Vector3.zero, Vector3.zero, color);
        }

        public void Rain(Vector3 center, float length, Color32 color, float speed, float phase)
        {
            Kind = new Vector4(2f, length, speed, phase);
            Corners(center, Vector3.zero, Vector3.zero, color);
        }

        public void FlatGlow(Vector3 center, Vector3 right, Vector3 up, Color32 color)
        {
            Kind = new Vector4(1f, 0f, 0f, 0f);
            Corners(center, right, up, color);
        }

        // Only shows in the dark.
        public void Phosphor(Vector3 center, Vector3 right, Vector3 up, float strength)
        {
            Kind = new Vector4(4f, 0f, 0f, 0f);
            Corners(center, right, up, Paint(0x7ce6bf, strength));
        }

        // A level line of the same paint, with mitred corners.
        public void PhosphorLine(IList<Vector3> path, float width, float strength)
        {
            Kind = new Vector4(4f, 0f, 0f, 0f);
            Color32 color = Paint(0x7ce6bf, strength);
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 before = (path[Mathf.Max(i, 1)] - path[Mathf.Max(i, 1) - 1]).normalized, after = i < path.Count - 1 ? (path[i + 1] - path[i]).normalized : before;
                Vector3 along = (before + after).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, along) * width / 2f / Vector3.Dot(along, before);
                foreach (int side in new[] { -1, 1 }) pictures[Point(path[i] + across * side, Vector3.up, color, Vector2.zero, Vector4.zero)] = new Vector2(0f, side);
                int n = vertices.Count;
                if (i > 0) Side(n - 4, n - 3, n - 1, n - 2);
            }
        }

        // The clock from 0 to 1 decides when the picture fails. With 0 it never does.
        public void Sign(Vector3 center, Quaternion turn, Vector2 size, Rect picture, Color32 color, float clock)
        {
            Kind = new Vector4(3f, picture.width, 0f, clock);
            Card(center, turn, size, picture, color);
        }

        public void Hologram(Vector3 center, Quaternion turn, Vector2 size, Rect picture, Color32 color, float lines, float clock)
        {
            Kind = new Vector4(5f, picture.width, lines, clock);
            Card(center, turn, size, picture, color);
        }

        // A disc that covers its way again and again.
        public void Traveller(Vector3 center, Vector3 way, float radius, Color32 color, float speed, float phase)
        {
            Kind = new Vector4(6f, radius, speed, phase);
            Corners(center, Vector3.zero, Vector3.zero, color, way);
        }

        // For the shader of the lamps.
        public void Display(Vector3 center, Quaternion turn, Vector2 size, Rect picture, Color32 color, float lines, float clock)
        {
            Kind = new Vector4(1f, picture.width, lines, clock);
            Card(center, turn, size, picture, color);
            Kind = Vector4.zero;
        }

        private void Corners(Vector3 center, Vector3 right, Vector3 up, Color32 color, Vector3 way = default)
        {
            int first = vertices.Count;
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f) })
            {
                pictures[Point(center + right * corner.x + up * corner.y, Vector3.up, color, Vector2.zero, new Vector4(way.x, way.y, way.z, 0f))] = corner;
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

        public void Tube(IList<Vector3> path, float radius, Color32 color, int sides = 6)
        {
            int first = vertices.Count;
            Vector3 across = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                // Carried along the path, because a new axis at each point would twist the tube shut.
                across = (i == 0 ? Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up) : Vector3.ProjectOnPlane(across, along)).normalized;
                Vector3 other = Vector3.Cross(along, across);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    Vector3 normal = across * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    Point(path[i] + normal * radius, normal, color, new Vector2((float)s / sides, 0.5f), Vector4.zero);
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

        public void Soft(Vector3 center, Vector3 size, float radius, Color32 color, bool pictured = false)
        {
            // With pictured, the picture covers the front and the back, and its rim the sides.
            const int Steps = 3;
            Vector3 half = size / 2f;
            Vector3 inner = Vector3.Max(half - Vector3.one * radius, Vector3.zero);
            for (int face = 0; face < 6; face++)
            {
                int axis = face / 2, u = (axis + 1) % 3, v = (axis + 2) % 3, first = vertices.Count, line = 2 * Steps + 2;
                for (int i = 0; i < line; i++)
                {
                    for (int j = 0; j < line; j++)
                    {
                        Vector3 corner = Vector3.zero, outward = Vector3.zero;
                        corner[axis] = face % 2 == 0 ? inner[axis] : -inner[axis];
                        corner[u] = i <= Steps ? -inner[u] : inner[u];
                        corner[v] = j <= Steps ? -inner[v] : inner[v];
                        outward[axis] = face % 2 == 0 ? 1f : -1f;
                        outward[u] = Mathf.Tan(Mathf.PI / 4f * (i <= Steps ? (float)i / Steps - 1f : (float)(i - Steps - 1) / Steps));
                        outward[v] = Mathf.Tan(Mathf.PI / 4f * (j <= Steps ? (float)j / Steps - 1f : (float)(j - Steps - 1) / Steps));
                        outward.Normalize();
                        Vector3 reach = half - inner;
                        Vector3 place = corner + Vector3.Scale(outward, reach);
                        Point(center + place, outward, color, pictured ? new Vector2(place.x / size.x + 0.5f, place.y / size.y + 0.5f) : new Vector2(place[u] / size[u] + 0.5f, place[v] / size[v] + 0.5f), Vector4.zero);
                    }
                }
                for (int i = 0; i < line - 1; i++)
                {
                    for (int j = 0; j < line - 1; j++) Side(first + i * line + j, first + i * line + j + 1, first + (i + 1) * line + j + 1, first + (i + 1) * line + j);
                }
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
                    Point(foot + outward * outline[i].x + Vector3.up * outline[i].y, outward * along.y - Vector3.up * along.x, color, new Vector2((float)s / sides, (float)i / (outline.Length - 1)), Vector4.zero);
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

        public void Cylinder(Vector3 foot, float radius, float height, Color32 color, int sides = 20)
        {
            Lathe(foot, color, sides, new Vector2(0f, 0f), new Vector2(radius, 0f), new Vector2(radius, 0f), new Vector2(radius, height), new Vector2(radius, height), new Vector2(0f, height));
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
            const int Around = 8;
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
        public void Leaf(Vector3 foot, float turn, float length, float lean, float width, Color32 color, bool broad)
        {
            int steps = length > 0.5f ? 11 : 6;
            Rect before = Skin;
            Skin = broad ? AsoDemoAtlas.Leaf : AsoDemoAtlas.Blade;
            Quaternion around = Quaternion.Euler(0f, turn, 0f);
            Vector3 outward = around * Vector3.forward, across = around * Vector3.right;
            float stem = broad ? 0.32f : 0f;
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
                    float blade = Mathf.Clamp01((t - stem) / (1f - stem));
                    float half = i == steps ? 0f : Mathf.Max(width * (broad ? Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(blade, 0.62f)), 0.8f) : Mathf.Sin(Mathf.PI * (0.16f + 0.84f * blade))) / 2f, Mathf.Min(0.006f, width * 0.06f));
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

        public Mesh Make(string name, AsoDemoSkin skin)
        {
            Mesh mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, pictures);
            // The second channel of the lamps belongs to the light map.
            if (skin != AsoDemoSkin.Room) mesh.SetUVs(skin == AsoDemoSkin.Glow ? 3 : 1, kinds);
            mesh.SetUVs(2, faces);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
