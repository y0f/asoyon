// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    public static class AsoScreenShape
    {
        private const string MirrorFlip = "_AsoMirrorFlip";

        // In the space of the screen object with its scale applied. Rotation: forward points away from the viewer, up to the top edge.
        // Front is the centre of the side the viewer sees.
        public readonly struct Face
        {
            public readonly Quaternion Rotation;
            public readonly Vector3 Front;
            public readonly Vector2 Size;

            public Face(Quaternion rotation, Vector3 front, Vector2 size)
            {
                Rotation = rotation;
                Front = front;
                Size = size;
            }
        }

        // Width divided by height, or 0 when the shape has none (sphere, no mesh) and the material keeps its own value.
        public static float Aspect(AsoScreen screen)
        {
            if (screen.aspect > 0f) return screen.aspect;
            if (screen.kind == AsoScreenKind.Sphere) return 0f;
            Vector2 size = FaceOf(screen).Size;
            return size.y > 0.0001f ? size.x / size.y : 0f;
        }

        // The picture side of the mesh, derived from its UVs. A mesh that faces all ways, like a cube, counts as a quad
        // on the front of its bounds.
        public static Face FaceOf(AsoScreen screen)
        {
            Vector3 scale = Absolute(screen.transform.lossyScale);
            Mesh mesh = MeshOf(screen);
            if (mesh == null) return new Face(Quaternion.identity, Vector3.zero, Vector2.zero);

            Vector3[] points = Array.ConvertAll(mesh.vertices, point => Vector3.Scale(point, scale));
            Vector2[] picture = mesh.uv;
            int[] corners = mesh.GetTriangles(Mathf.Clamp(screen.materialIndex, 0, mesh.subMeshCount - 1));
            Vector3 normal = Vector3.zero, up = Vector3.zero;
            float area = 0f;
            for (int i = 0; picture.Length > 0 && i < corners.Length; i += 3)
            {
                Vector3 one = points[corners[i + 1]] - points[corners[i]], two = points[corners[i + 2]] - points[corners[i]];
                Vector2 first = picture[corners[i + 1]] - picture[corners[i]], second = picture[corners[i + 2]] - picture[corners[i]];
                Vector3 cross = Vector3.Cross(one, two);
                float turn = Mathf.Sign(first.x * second.y - second.x * first.y);
                normal += cross;
                area += cross.magnitude;
                up += (two * first.x - one * second.x) * turn;
            }
            up = Vector3.ProjectOnPlane(up, normal);
            if (normal.magnitude < area * 0.5f || up.sqrMagnitude < 1e-12f) return FrontOf(mesh.bounds, scale);

            Quaternion rotation = Quaternion.LookRotation(-normal, up);
            Quaternion back = Quaternion.Inverse(rotation);
            Bounds flat = new Bounds(back * points[corners[0]], Vector3.zero);
            foreach (int corner in corners) flat.Encapsulate(back * points[corner]);
            return new Face(rotation, rotation * new Vector3(flat.center.x, flat.center.y, flat.min.z), flat.size);
        }

        private static Face FrontOf(Bounds bounds, Vector3 scale)
        {
            Vector3 size = Vector3.Scale(bounds.size, scale);
            Vector3 front = Vector3.Scale(new Vector3(bounds.center.x, bounds.center.y, bounds.min.z), scale);
            Vector2 seen = size.y < size.x && size.y < size.z ? new Vector2(size.x, size.z) : new Vector2(Mathf.Max(size.x, size.z), size.y);
            return new Face(Quaternion.identity, front, seen);
        }

        private static Mesh MeshOf(AsoScreen screen)
        {
            MeshFilter filter = screen.GetComponent<MeshFilter>();
            if (filter != null) return filter.sharedMesh;
            SkinnedMeshRenderer skinned = screen.GetComponent<SkinnedMeshRenderer>();
            return skinned != null ? skinned.sharedMesh : null;
        }

        private static Vector3 Absolute(Vector3 scale)
        {
            return new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        }

        // A copy, because the screens of a scene share their materials.
        public static Material WithoutMirrorFlip(Material material)
        {
            if (material == null || !material.HasProperty(MirrorFlip)) return material;
            Material copy = new Material(material);
            copy.SetFloat(MirrorFlip, 0f);
            return copy;
        }

        // Picks the packaged material for the kind and GI setting. A creator's own material is never replaced.
        public static Material MaterialFor(AsoScreen screen, Material current)
        {
            string path = current == null ? AsoAssets.Screen : AssetDatabase.GetAssetPath(current);
            if (path != AsoAssets.Screen && path != AsoAssets.ScreenGI && path != AsoAssets.Screen360) return current;
            string wanted = screen.kind == AsoScreenKind.Sphere ? AsoAssets.Screen360 : screen.realtimeGI ? AsoAssets.ScreenGI : AsoAssets.Screen;
            return path == wanted && current != null ? current : AsoAssets.Load<Material>(wanted);
        }
    }
}
