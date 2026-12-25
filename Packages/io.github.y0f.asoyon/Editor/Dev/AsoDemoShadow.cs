// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Asoyon.Editor
{
    // The dark line where a thing touches a surface. It is finer than a pixel of the light map, so the finished mesh gets
    // a copy of the surface around the thing: with the same picture and light, but darker towards the thing.
    public sealed class AsoDemoShadow
    {
        public Vector3 Spot;
        // Degrees around the upright axis.
        public float Turn;
        // Half the size of the foot, and the radius of its corners.
        public Vector2 Half;
        public float Corner;
        // How far the shadow runs, and the light that is left at the foot.
        public float Reach;
        public float Dark;
        // How far the surface may rise or sink from the spot.
        public float Slack = 0.004f;
        // How far each ring lies from the foot and the light that is left there, when the usual three bands do not fit.
        public (float off, float light)[] Rings;

        private const int Around = 32;

        private struct Mark
        {
            public Vector2 At;
            public float Light;
        }

        public static AsoDemoShadow Round(Vector3 spot, float radius, float reach, float dark)
        {
            return new AsoDemoShadow { Spot = spot, Half = Vector2.one * radius, Corner = radius, Reach = reach, Dark = dark };
        }

        // Call it after the bake, or the copies would keep the light from the surface below them.
        public static void Lay(Mesh mesh, IEnumerable<AsoDemoShadow> shadows)
        {
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            List<Color32> colors = new List<Color32>();
            List<Vector2> pictures = new List<Vector2>(), lights = new List<Vector2>(), kinds = new List<Vector2>();
            mesh.GetVertices(points);
            mesh.GetNormals(normals);
            mesh.GetColors(colors);
            mesh.GetUVs(0, pictures);
            mesh.GetUVs(1, lights);
            mesh.GetUVs(2, kinds);
            List<int> triangles = mesh.triangles.ToList();
            int surface = triangles.Count;
            foreach (AsoDemoShadow shadow in shadows)
            {
                Mark[][] parts = shadow.Parts().ToArray();
                for (int i = 0; i < surface; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (!shadow.Meets(points[a], points[b], points[c])) continue;
                    foreach (Mark[] part in parts)
                    {
                        List<Mark> piece = Cut(part, Flat(points[a]), Flat(points[b]), Flat(points[c]));
                        if (piece.Count < 3) continue;
                        int first = points.Count;
                        foreach (Mark corner in piece)
                        {
                            Vector3 share = Share(corner.At, Flat(points[a]), Flat(points[b]), Flat(points[c]));
                            points.Add(points[a] * share.x + points[b] * share.y + points[c] * share.z + Vector3.up * 0.0004f);
                            normals.Add((normals[a] * share.x + normals[b] * share.y + normals[c] * share.z).normalized);
                            pictures.Add(pictures[a] * share.x + pictures[b] * share.y + pictures[c] * share.z);
                            lights.Add(lights[a] * share.x + lights[b] * share.y + lights[c] * share.z);
                            // What glows under black light is shaded as well.
                            kinds.Add(new Vector2(kinds[a].x, kinds[a].y * corner.Light));
                            Color paint = (Color)colors[a] * share.x + (Color)colors[b] * share.y + (Color)colors[c] * share.z;
                            colors.Add(paint * corner.Light);
                        }
                        for (int k = 2; k < piece.Count; k++) triangles.AddRange(new[] { first, first + k - 1, first + k });
                    }
                }
            }
            if (points.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, pictures);
            mesh.SetUVs(1, lights);
            mesh.SetUVs(2, kinds);
            mesh.SetTriangles(triangles, 0);
        }

        private bool Meets(Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).normalized.y < 0.7f) return false;
            float far = Half.magnitude + Reach;
            Vector3 low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
            return low.x < Spot.x + far && high.x > Spot.x - far && low.z < Spot.z + far && high.z > Spot.z - far && low.y > Spot.y - Slack && high.y < Spot.y + Slack;
        }

        // Rings of triangles around the foot, clockwise as seen from above.
        private IEnumerable<Mark[]> Parts()
        {
            (float off, float light)[] rings = Rings ?? new[] { (-0.004f, Dark), (Reach * 0.12f, Mathf.Lerp(Dark, 1f, 0.25f)), (Reach * 0.45f, Mathf.Lerp(Dark, 1f, 0.72f)), (Reach, 1f) };
            for (int ring = 0; ring < rings.Length - 1; ring++)
            {
                for (int s = 0; s < Around; s++)
                {
                    Mark a = At(s, rings[ring]), b = At(s, rings[ring + 1]), c = At(s + 1, rings[ring + 1]), d = At(s + 1, rings[ring]);
                    yield return new[] { a, d, c };
                    yield return new[] { a, c, b };
                }
            }
        }

        private Mark At(int step, (float off, float light) ring)
        {
            int quarter = step % Around / (Around / 4);
            float angle = (quarter + step % (Around / 4) / (Around / 4f - 1f)) * Mathf.PI / 2f, radius = Mathf.Max(Corner + ring.off, 0f);
            Vector2 inner = Half - Vector2.one * Corner;
            Vector3 place = new Vector3((quarter == 0 || quarter == 3 ? inner.x : -inner.x) + Mathf.Cos(angle) * radius, 0f, (quarter < 2 ? inner.y : -inner.y) + Mathf.Sin(angle) * radius);
            place = Spot + Quaternion.Euler(0f, Turn, 0f) * place;
            return new Mark { At = Flat(place), Light = ring.light };
        }

        private static Vector2 Flat(Vector3 point)
        {
            return new Vector2(point.x, point.z);
        }

        private static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        // The shares of the three corners in a place on their triangle.
        private static Vector3 Share(Vector2 at, Vector2 a, Vector2 b, Vector2 c)
        {
            float whole = Cross(b - a, c - a), second = Cross(at - a, c - a) / whole, third = Cross(b - a, at - a) / whole;
            return new Vector3(1f - second - third, second, third);
        }

        // The piece of a part that lies on the triangle.
        private static List<Mark> Cut(IEnumerable<Mark> part, params Vector2[] triangle)
        {
            List<Mark> piece = part.ToList();
            float way = Mathf.Sign(Cross(triangle[1] - triangle[0], triangle[2] - triangle[0]));
            for (int side = 0; side < 3 && piece.Count > 0; side++)
            {
                Vector2 from = triangle[side], along = triangle[(side + 1) % 3] - from;
                float Inside(Mark corner) { return Cross(along, corner.At - from) * way; }
                List<Mark> kept = new List<Mark>();
                for (int i = 0; i < piece.Count; i++)
                {
                    Mark one = piece[i], next = piece[(i + 1) % piece.Count];
                    float here = Inside(one), there = Inside(next);
                    if (here >= 0f) kept.Add(one);
                    if (here >= 0f == there >= 0f) continue;
                    float t = here / (here - there);
                    kept.Add(new Mark { At = Vector2.Lerp(one.At, next.At, t), Light = Mathf.Lerp(one.Light, next.Light, t) });
                }
                piece = kept;
            }
            return piece;
        }
    }
}
