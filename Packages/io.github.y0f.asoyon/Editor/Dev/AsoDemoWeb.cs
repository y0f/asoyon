// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Components;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Writes the built demo scene for the walk on the website: the shapes and a manifest to Tools/site/walk, and the pictures
    // as PNG to Library/Walk, from where Tools/demo/pack_walk.py packs them. The page draws them with ports of the demo shaders.
    //   Unity -batchmode -quit -executeMethod Asoyon.Editor.AsoDemoWeb.Export, then python Tools/demo/pack_walk.py
    // ASOYON_WALK_FILM names the picture on the screen; without it the screen shows the standby picture.
    public static class AsoDemoWeb
    {
        private const string Out = "Tools/site/walk";
        private const string Stage = "Library/Walk";
        // The share of the light map that the room uses, from its lower left corner. The page gets only that part.
        private static Vector2 lightShare;
        // The room shader limits strong light softly, so more than this looks the same.
        private const float LightLimit = 8f;
        // Every picture but the light map and the film comes twice: at half its size, which is enough to show the room at once
        // and all a phone gets, and under this name at the size the room uses.
        private const string Sharp = "-sharp";
        private const int ControlsWide = 2048;

        [Serializable]
        private sealed class Manifest
        {
            public string shapesFile = "room.bin";
            public List<Shape> shapes = new List<Shape>();
            public string[] pictures = { "atlas", "view", "room", "room-dark", "light", "film", "controls" };
            // In the order the page fetches them.
            public string[] sharp = { "controls", "atlas", "view", "room", "room-dark" };
            // The light map holds the square root of the light, as a share of this.
            public float lightRange;
            public Vector3 spawn;
            public float spawnTurn;
            public Vector3 floorMin, floorMax;
            public List<Box> boxes = new List<Box>();
            public Vector3 lightSwitch;
            public float lightSwitchRadius, lightSwitchReach;
            public Card screen, controls;
            public float screenLight, screenMirror;
        }

        [Serializable]
        private sealed class Shape
        {
            public string name, material;
            public int vertices, indexOffset, indexCount, indexBytes;
            public List<Channel> channels = new List<Channel>();
        }

        // A value is its stored number times scale plus bias.
        [Serializable]
        private sealed class Channel
        {
            public string name, type;
            public int size, offset;
            public float[] scale, bias;
        }

        [Serializable]
        private struct Box
        {
            public Vector3 center, size;
        }

        // A flat picture in the room: its middle and half its width and height.
        [Serializable]
        private struct Card
        {
            public Vector3 center, right, up;
        }

        [MenuItem("Tools/asoyon/Dev/Export the demo room for the website")]
        public static void Export()
        {
            AsoUiText.Ensure();
            GameObject[] roots = EditorSceneManager.OpenScene(AsoDemoBuilder.ScenePath).GetRootGameObjects();
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory(Stage);
            GameObject room = roots.First(root => root.name == "Room"), city = roots.First(root => root.name == "City");
            MeshRenderer[] renderers = room.GetComponentsInChildren<MeshRenderer>().Concat(city.GetComponentsInChildren<MeshRenderer>()).ToArray();
            Manifest manifest = new Manifest();
            Texture2D baked = LightmapSettings.lightmaps[0].lightmapColor;
            Vector2 used = renderers.Where(Lit).SelectMany(renderer => renderer.GetComponent<MeshFilter>().sharedMesh.uv2.Select(at => At(renderer, at))).Aggregate(Vector2.zero, Vector2.Max);
            // A few pixels more, for the samples at the edge of the outermost surface.
            lightShare = new Vector2(Mathf.Min(Mathf.Ceil(used.x * baked.width / 4f + 1f) * 4f / baked.width, 1f), Mathf.Min(Mathf.Ceil(used.y * baked.height / 4f + 1f) * 4f / baked.height, 1f));

            using (MemoryStream bytes = new MemoryStream())
            {
                BinaryWriter file = new BinaryWriter(bytes);
                foreach (MeshRenderer renderer in renderers) manifest.shapes.Add(Write(file, renderer));
                using (FileStream packed = File.Create(Out + "/" + manifest.shapesFile))
                using (GZipStream zip = new GZipStream(packed, System.IO.Compression.CompressionLevel.Optimal)) zip.Write(bytes.GetBuffer(), 0, (int)bytes.Length);
            }

            Material floor = room.transform.Find("Floor").GetComponent<MeshRenderer>().sharedMaterial;
            Picture(floor.GetTexture("_Atlas"), "atlas");
            Picture(RenderSettings.skybox.GetTexture("_View"), "view");
            Picture(floor.GetTexture("_Room"), "room");
            Picture(floor.GetTexture("_RoomDark"), "room-dark");
            string film = Environment.GetEnvironmentVariable("ASOYON_WALK_FILM");
            Picture(string.IsNullOrEmpty(film) ? AsoDemoBuilder.Folder + "/States/asoyon Standby.png" : film, "film", 1);
            manifest.lightRange = Light(baked);

            manifest.screen = new Card { center = floor.GetVector("_ScreenCenter"), right = floor.GetVector("_ScreenRight"), up = floor.GetVector("_ScreenUp") };
            manifest.screenLight = floor.GetFloat("_ScreenLight");
            manifest.screenMirror = floor.GetFloat("_ScreenMirror");
            Transform spawn = Object.FindObjectOfType<VRCSceneDescriptor>().spawns[0];
            manifest.spawn = spawn.position;
            manifest.spawnTurn = spawn.eulerAngles.y;
            manifest.floorMin = new Vector3(-AsoDemoRoom.X, 0f, -AsoDemoRoom.Z);
            manifest.floorMax = new Vector3(AsoDemoRoom.X, AsoDemoRoom.Y, AsoDemoRoom.Z);
            Bounds inside = new Bounds();
            inside.SetMinMax(manifest.floorMin, manifest.floorMax);
            // The other blocks are the walls, the floor and the ceiling, which the page knows as the size of the room.
            foreach (BoxCollider block in room.transform.Find("Colliders").GetComponents<BoxCollider>())
            {
                if (inside.Contains(block.center)) manifest.boxes.Add(new Box { center = block.center, size = block.size });
            }
            Transform lamp = room.transform.Find("Light Switch");
            manifest.lightSwitch = lamp.position;
            manifest.lightSwitchRadius = lamp.GetComponent<SphereCollider>().radius;
            manifest.lightSwitchReach = lamp.GetComponent<VRC.Udon.UdonBehaviour>().proximity;
            manifest.controls = Controls();

            File.WriteAllText(Out + "/room.json", JsonUtility.ToJson(manifest).Replace("\r", "") + "\n");
            Debug.Log("[asoyon] Exported the demo room to " + Out + ": " + string.Join(", ", manifest.shapes.Select(shape => shape.name + " " + shape.vertices + "/" + shape.indexCount / 3)));
        }

        private static Shape Write(BinaryWriter file, MeshRenderer renderer)
        {
            Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 place = renderer.transform.localToWorldMatrix;
            Shape shape = new Shape { name = renderer.name, material = renderer.sharedMaterial.name, vertices = mesh.vertexCount };

            float[] points = mesh.vertices.SelectMany(point => Each(place.MultiplyPoint3x4(point), 3)).ToArray();
            // A fifth of a millimetre, or the numbers as they are: the city is too large for sixteen bits.
            shape.channels.Add(Numbers(file, "position", 3, points, 0.0001f));
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal))
            {
                Channel normal = Start(file, "normal", "i8", 3, 1f / 127f);
                foreach (Vector3 n in mesh.normals) foreach (float part in Each(place.MultiplyVector(n).normalized, 3)) file.Write((sbyte)Mathf.RoundToInt(part * 127f));
                shape.channels.Add(normal);
            }
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color))
            {
                Channel color = Start(file, "color", "u8", 4, 1f / 255f);
                foreach (Color32 c in mesh.colors32) file.Write(new[] { c.r, c.g, c.b, c.a });
                shape.channels.Add(color);
            }
            for (int channel = 0; channel < 4; channel++)
            {
                int size = mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0 + channel);
                if (size == 0) continue;
                List<Vector4> values = new List<Vector4>();
                mesh.GetUVs(channel, values);
                bool light = channel == 1 && Lit(renderer);
                float[] numbers = values.SelectMany(value => Each(light ? At(renderer, value) / lightShare : (Vector4)value, size)).ToArray();
                shape.channels.Add(Numbers(file, "uv" + channel, size, numbers, float.MaxValue));
            }

            Align(file);
            int[] triangles = mesh.triangles;
            shape.indexOffset = (int)file.BaseStream.Position;
            shape.indexCount = triangles.Length;
            shape.indexBytes = mesh.vertexCount > 65536 ? 4 : 2;
            foreach (int index in triangles)
            {
                if (shape.indexBytes == 4) file.Write(index);
                else file.Write((ushort)index);
            }
            return shape;
        }

        private static bool Lit(MeshRenderer renderer)
        {
            return renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 65534;
        }

        // The place in the light map, as the shader works it out.
        private static Vector2 At(MeshRenderer renderer, Vector2 uv)
        {
            Vector4 place = renderer.lightmapScaleOffset;
            return new Vector2(uv.x * place.x + place.z, uv.y * place.y + place.w);
        }

        private static IEnumerable<float> Each(Vector4 value, int size)
        {
            for (int part = 0; part < size; part++) yield return value[part];
        }

        private static void Align(BinaryWriter file)
        {
            while (file.BaseStream.Position % 4 != 0) file.Write((byte)0);
        }

        private static Channel Start(BinaryWriter file, string name, string type, int size, float scale)
        {
            Align(file);
            return new Channel { name = name, type = type, size = size, offset = (int)file.BaseStream.Position, scale = Enumerable.Repeat(scale, size).ToArray(), bias = new float[size] };
        }

        // Sixteen bits between the least and the greatest value of each part. Whole numbers stay exact, because the shaders compare them.
        private static Channel Numbers(BinaryWriter file, string name, int size, float[] values, float tolerance)
        {
            Channel channel = Start(file, name, "u16", size, 1f);
            bool fits = true;
            for (int part = 0; part < size; part++)
            {
                float low = float.MaxValue, high = float.MinValue;
                bool whole = true;
                for (int i = part; i < values.Length; i += size)
                {
                    low = Mathf.Min(low, values[i]);
                    high = Mathf.Max(high, values[i]);
                    whole &= values[i] == Mathf.Round(values[i]);
                }
                channel.bias[part] = low;
                if (whole) fits &= high - low <= 65535f;
                else
                {
                    channel.scale[part] = (high - low) / 65535f;
                    fits &= channel.scale[part] / 2f <= tolerance;
                }
            }
            if (!fits)
            {
                channel.type = "f32";
                channel.scale = Enumerable.Repeat(1f, size).ToArray();
                channel.bias = new float[size];
                foreach (float value in values) file.Write(value);
                return channel;
            }
            for (int i = 0; i < values.Length; i++) file.Write((ushort)Mathf.RoundToInt((values[i] - channel.bias[i % size]) / channel.scale[i % size]));
            return channel;
        }

        private static void Picture(Texture texture, string name)
        {
            string path = AssetDatabase.GetAssetPath(texture);
            Picture(path, name, 2);
            Picture(path, name + Sharp, 1);
        }

        // From the file, not from the compressed texture. At half the size one bilinear sample is the mean of four pixels.
        private static void Picture(string path, string name, int smaller)
        {
            Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            source.LoadImage(File.ReadAllBytes(path));
            Save(Read(source, source.width / smaller, source.height / smaller, RenderTextureReadWrite.sRGB, TextureFormat.RGBA32), name);
            Object.DestroyImmediate(source);
        }

        private static Texture2D Read(Texture texture, int wide, int high, RenderTextureReadWrite space, TextureFormat format)
        {
            RenderTexture target = RenderTexture.GetTemporary(wide, high, 0, format == TextureFormat.RGBAFloat ? RenderTextureFormat.ARGBFloat : RenderTextureFormat.ARGB32, space);
            Graphics.Blit(texture, target);
            Texture2D read = Pixels(target, format);
            RenderTexture.ReleaseTemporary(target);
            return read;
        }

        private static Texture2D Pixels(RenderTexture target, TextureFormat format)
        {
            Texture2D read = new Texture2D(target.width, target.height, format, false, format == TextureFormat.RGBAFloat);
            RenderTexture.active = target;
            read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            return read;
        }

        private static void Save(Texture2D picture, string name)
        {
            File.WriteAllBytes(Stage + "/" + name + ".png", picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
        }

        // The light map as eight bits of the square root of the light: steps as fine as those of the screen, in a picture any browser reads.
        // Returns the light that 255 stands for.
        private static float Light(Texture2D baked)
        {
            if (baked.format != TextureFormat.BC6H) throw new InvalidOperationException("The light map is " + baked.format + ". Export with the build target Windows, where it holds the light itself.");
            Texture2D full = Read(baked, baked.width, baked.height, RenderTextureReadWrite.Linear, TextureFormat.RGBAFloat);
            NativeArray<float> from = full.GetRawTextureData<float>();
            int wide = Mathf.RoundToInt(lightShare.x * baked.width), high = Mathf.RoundToInt(lightShare.y * baked.height);
            float[] light = new float[wide * high * 3];
            bool[] known = new bool[wide * high];
            float most = 0f;
            // A pixel that no surface covers is black, and would darken the edge of the surface beside it.
            for (int y = 0; y < high; y++)
            {
                for (int x = 0; x < wide; x++)
                {
                    int at = (y * baked.width + x) * 4, to = y * wide + x;
                    for (int part = 0; part < 3; part++)
                    {
                        light[to * 3 + part] = from[at + part];
                        known[to] |= from[at + part] > 0f;
                        most = Mathf.Max(most, from[at + part]);
                    }
                }
            }
            Object.DestroyImmediate(full);
            for (int pass = 0; pass < 8; pass++) Spread(light, known, wide, high);

            float range = Mathf.Min(most, LightLimit);
            Color32[] pixels = new Color32[wide * high];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(Root(light[i * 3] / range), Root(light[i * 3 + 1] / range), Root(light[i * 3 + 2] / range), 255);
            }
            Texture2D picture = new Texture2D(wide, high, TextureFormat.RGBA32, false, true);
            picture.SetPixels32(pixels);
            Save(picture, "light");
            Debug.Log("[asoyon] The strongest light in the light map is " + most + ", the page gets up to " + range);
            return range;
        }

        private static byte Root(float share)
        {
            return (byte)Mathf.RoundToInt(Mathf.Sqrt(Mathf.Clamp01(share)) * 255f);
        }

        // Each empty pixel beside a known one takes the mean of its known neighbours.
        private static void Spread(float[] light, bool[] known, int wide, int high)
        {
            bool[] before = (bool[])known.Clone();
            for (int y = 0; y < high; y++)
            {
                for (int x = 0; x < wide; x++)
                {
                    int to = y * wide + x;
                    if (before[to]) continue;
                    float r = 0f, g = 0f, b = 0f;
                    int found = 0;
                    for (int v = Mathf.Max(y - 1, 0); v <= Mathf.Min(y + 1, high - 1); v++)
                    {
                        for (int u = Mathf.Max(x - 1, 0); u <= Mathf.Min(x + 1, wide - 1); u++)
                        {
                            int at = v * wide + u;
                            if (!before[at]) continue;
                            r += light[at * 3];
                            g += light[at * 3 + 1];
                            b += light[at * 3 + 2];
                            found++;
                        }
                    }
                    if (found == 0) continue;
                    known[to] = true;
                    light[to * 3] = r / found;
                    light[to * 3 + 1] = g / found;
                    light[to * 3 + 2] = b / found;
                }
            }
        }

        // The controls under the screen with a film in the player, as the README picture shows them. Drawn once on black and once
        // on white: the difference between the two is how much of the wall shows through.
        private static Card Controls()
        {
            AsoConfig config = Object.FindObjectOfType<AsoConfig>();
            AsoUI ui = Object.FindObjectsOfType<AsoUI>(true).First(panel => !panel.handheld);
            Color[] tones = AsoPalette.Derive(config.theme);
            ui._Paint(tones);
            ui.palettes = AsoPalette.Choices(tones);
            AsoUiDouble twin = new AsoUiDouble("en");
            AsoUiExample.Example(twin, "en");
            twin["AsoPlayer.Position"] = 754.2f;
            twin["AsoPlayer.Duration"] = 1450f;
            twin["AsoPlayer.ABStart"] = 0f;
            twin["AsoPlayer.ABEnd"] = 0f;
            AsoUiExample.Connect(ui, twin);
            ui._Activate(AsoUI.LAYOUT_DESKTOP);
            AsoUiExample.Settle(ui);

            foreach (GameObject other in ui.gameObject.scene.GetRootGameObjects()) other.SetActive(other == config.transform.root.gameObject);
            config.transform.Find("Screen").gameObject.SetActive(false);
            Vector3[] corners = new Vector3[4];
            ((RectTransform)config.transform.Find("Controls/Desktop/Bar")).GetWorldCorners(corners);
            // Lower left, upper left, upper right, lower right.
            Card card = new Card { center = (corners[0] + corners[2]) / 2f, right = (corners[3] - corners[0]) / 2f, up = (corners[1] - corners[0]) / 2f };
            Vector3 front = Vector3.Cross(card.up, card.right).normalized;

            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(card.center + front, Quaternion.LookRotation(-front, card.up));
            camera.orthographic = true;
            camera.orthographicSize = card.up.magnitude;
            camera.aspect = card.right.magnitude / card.up.magnitude;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 1.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = false;
            Draw(camera, "controls", ControlsWide, card);
            Draw(camera, "controls" + Sharp, ControlsWide * 2, card);
            Object.DestroyImmediate(camera.gameObject);
            twin.Dispose();
            return card;
        }

        private static void Draw(Camera camera, string name, int wide, Card card)
        {
            int high = Mathf.RoundToInt(wide * card.up.magnitude / card.right.magnitude);
            RenderTexture target = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            Color[][] seen = new Color[2][];
            for (int i = 0; i < 2; i++)
            {
                camera.backgroundColor = i == 0 ? Color.black : Color.white;
                camera.Render();
                Texture2D read = Pixels(target, TextureFormat.RGBA32);
                seen[i] = read.GetPixels();
                Object.DestroyImmediate(read);
            }
            camera.targetTexture = null;
            Object.DestroyImmediate(target);

            Color[] pixels = new Color[seen[0].Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color black = seen[0][i].linear, white = seen[1][i].linear;
                float cover = Mathf.Clamp01(1f - ((white.r - black.r) + (white.g - black.g) + (white.b - black.b)) / 3f);
                Color paint = cover > 0f ? new Color(black.r / cover, black.g / cover, black.b / cover).gamma : Color.black;
                pixels[i] = new Color(paint.r, paint.g, paint.b, cover);
            }
            Texture2D picture = new Texture2D(wide, high, TextureFormat.RGBA32, false);
            picture.SetPixels(pixels);
            Save(picture, name);
        }
    }
}
