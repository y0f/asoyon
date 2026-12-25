// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Builds the demo scene from two painted pictures (Tools/demo), the pink state pictures (Tools/ui) and seven shaders.
    // The importer settings give PC the full size and Android a quarter of the pixels.
    public static class AsoDemoBuilder
    {
        public const string Folder = AsoAssets.Pkg + "/Samples/Demo";
        public const string ScenePath = Folder + "/Demo.unity";

        public const string AtlasPath = Folder + "/Atlas.png";
        private const string Address = AsoAssets.Home;
        private const string ReflectionPath = Folder + "/Reflection.png";
        private const string DarkPath = Folder + "/Reflection Dark.png";
        private const int ReflectionSize = 512;

        // Pixels along the light map. The full size takes many minutes; 1024 is enough to judge a change.
        public static int LightSize = 4096;

        // The size of the screen relative to the one of the prefab.
        private const float Scale = 4.2f / 3.2f;

        [MenuItem("Tools/asoyon/Dev/Rebuild the demo scene")]
        public static void Rebuild()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AsoUiText.Ensure();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Texture2D atlas = Picture("Atlas.png", 4096), view = Picture("Far View.png", 8192);

            GameObject player = Player();
            AsoDemoCity city = new AsoDemoCity();
            AsoDemoRoom room = new AsoDemoRoom(city.Light);

            Material solid = Paint("Room", "asoyon Demo/Room", atlas), floor = Paint("Floor", "asoyon Demo/Room", atlas), glass = Paint("Glass", "asoyon Demo/Glass");
            floor.SetFloat("_Floor", 1f);
            floor.EnableKeyword("_FLOOR");
            // The shapes have no backs. Without this the bake takes every pixel that sees one for a mistake and fills it from its neighbours,
            // which tears the shadows under the sofa and behind the cases.
            solid.doubleSidedGI = floor.doubleSidedGI = true;
            AsoScreen main = player.transform.Find("Screen").GetComponent<AsoScreen>();
            foreach (Material material in new[] { solid, floor })
            {
                material.SetTexture("_Screen", player.GetComponent<AsoConfig>().outputTexture);
                material.SetVector("_ScreenCenter", main.transform.position);
                material.SetVector("_ScreenRight", main.transform.right * main.transform.lossyScale.x / 2f);
                material.SetVector("_ScreenUp", main.transform.up * main.transform.lossyScale.y / 2f);
            }
            Material sky = Paint("Night", "asoyon Demo/Night"), water = Paint("Water", "asoyon Demo/Water");
            sky.SetTexture("_View", view);
            water.SetTexture("_View", view);
            glass.SetTexture("_View", view);

            GameObject world = new GameObject("Room"), outside = new GameObject("City");
            // The city is only seen from inside, and so are the backs of the things in the room, down to the height of a knee.
            Bounds eyes = new Bounds();
            eyes.SetMinMax(new Vector3(-AsoDemoRoom.X, 0.3f, -AsoDemoRoom.Z), new Vector3(AsoDemoRoom.X, AsoDemoRoom.Y, AsoDemoRoom.Z));
            Shape(world, "Floor", room.Floor.Make("Floor", AsoDemoSkin.Room), floor, ReceiveGI.Lightmaps);
            Shape(world, "Interior", room.Solid.Seen(eyes).Make("Interior", AsoDemoSkin.Room), solid, ReceiveGI.Lightmaps);
            Shape(world, "Props", room.Props.Seen(eyes).Make("Props", AsoDemoSkin.Room), solid, ReceiveGI.LightProbes);
            Shape(world, "Lamps", room.Tubes.Seen(eyes).Make("Lamps", AsoDemoSkin.Glow), Paint("Glow", "asoyon Demo/Glow", atlas), ReceiveGI.Lightmaps).shadowCastingMode = ShadowCastingMode.Off;
            Shape(outside, "Houses", city.Solid.Seen(eyes).Make("Houses", AsoDemoSkin.City), Paint("City", "asoyon Demo/City", atlas), null);
            Shape(outside, "Water", city.Water.Make("Water", AsoDemoSkin.City), water, null);
            MeshRenderer panes = Shape(outside, "Glass", room.Glass.Make("Glass", AsoDemoSkin.Room), glass, null);
            MeshRenderer halos = Shape(outside, "Halos", room.Halos.Make("Halos", AsoDemoSkin.Halo), Paint("Halo", "asoyon Demo/Halo"), null);
            Colliders(world);
            Switch(world);
            Link(world, atlas);
            Spawn();
            Lights(world, sky);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Lightmapping.lightingSettings = Settings();
            if (!Lightmapping.Bake()) throw new System.InvalidOperationException("The light of the demo scene could not be baked.");
            LightProps(Keep(room.Props.Add(room.Loose.Seen(eyes)).Make("Props", AsoDemoSkin.Room), "Props.asset"));
            foreach (string surface in new[] { "Floor", "Interior" }) AsoDemoShadow.Lay(AsoAssets.Load<Mesh>(Folder + "/" + surface + ".asset"), room.Shadows);
            Share("Demo/Lightmap-0_comp_light.exr", 2048);
            Reflect(new[] { player, panes.gameObject, halos.gameObject, world.transform.Find("Props").gameObject }, world.GetComponentsInChildren<MeshFilter>(), solid, floor, glass);
            Probe(world);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[asoyon] Rebuilt " + ScenePath + ": " + string.Join(", ", Object.FindObjectsOfType<MeshFilter>().Where(item => item.transform.IsChildOf(world.transform) || item.transform.IsChildOf(outside.transform)).Select(item => item.name + " " + item.sharedMesh.triangles.Length / 3)));
        }

        private static GameObject Player()
        {
            GameObject player = AsoMenuSetup.Create(AsoMenuSetup.Preset("With Playlist"), null);
            player.name = "asoyon";
            player.transform.SetPositionAndRotation(new Vector3(0f, 0f, AsoDemoRoom.ScreenSpot.z), Quaternion.identity);
            Arrange(player.transform);
            AsoConfig config = player.GetComponent<AsoConfig>();
            config.theme = AsoPalette.Pink;
            config.subtitlesDefaultOn = true;
            // The shaders of the room read the small mip levels of the picture.
            config.outputMipmaps = AsoMipmaps.On;
            config.outputTexture = Output();
            config.stateTextures = AsoAssets.StateTextures.Select(path => AsoAssets.Load<Texture>(Folder + "/States/" + Path.GetFileName(path))).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(config);
            AsoPlaylist films = config.autoplayPlaylist;
            films.entries[0].subtitles = new[] { Subtitles("Big Buck Bunny", "en"), Subtitles("Big Buck Bunny", "de"), Subtitles("Big Buck Bunny", "ja") };
            films.entries[1].subtitles = new[] { Subtitles("Sintel", "en") };
            films.entries[2].subtitles = new[] { Subtitles("Tears of Steel", "en") };
            PrefabUtility.RecordPrefabInstancePropertyModifications(films);
            return player;
        }

        // The panels for VR and phones stand right of the screen, where nothing is before them.
        // The one for VR is between 0.9 and 1.86 metres high, so that hands and laser reach every key.
        private static void Arrange(Transform player)
        {
            void Move(string part, Vector3 position, Vector3 scale)
            {
                Transform item = player.Find(part);
                item.localPosition = item.parent.InverseTransformPoint(position);
                item.localScale = scale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            }
            Vector3 spot = AsoDemoRoom.ScreenSpot;
            float z = spot.z;
            Move("Screen", spot, new Vector3(AsoDemoRoom.Screen.x, AsoDemoRoom.Screen.y, 1f));
            Move("Controls/Desktop", new Vector3(0f, 1.07f, z), Vector3.one * Scale);
            Move("Controls/VR", new Vector3(2.9f, 1.86f, z), Vector3.one);
            // At runtime the panel places the phone column at columnBeside.
            AsoUI panel = player.Find("Controls").GetComponent<AsoUI>();
            panel.columnBeside = panel.transform.InverseTransformPoint(new Vector3(2.82f, 2.8f, z));
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            UdonSharpEditorUtility.CopyProxyToUdon(panel);
            PrefabUtility.RecordPrefabInstancePropertyModifications(UdonSharpEditorUtility.GetBackingUdonBehaviour(panel));
            Move("Controls/Mobile", panel.transform.TransformPoint(panel.columnBeside), player.Find("Controls/Mobile").localScale);
            Move("Audio/Left", new Vector3(-AsoDemoRoom.Screen.x / 2f, spot.y, z), Vector3.one);
            Move("Audio/Right", new Vector3(AsoDemoRoom.Screen.x / 2f, spot.y, z), Vector3.one);
            Move("Audio/Center", spot, Vector3.one);
        }

        private static AsoPlaylistSubtitle Subtitles(string film, string language)
        {
            return new AsoPlaylistSubtitle { lang = language, file = AsoAssets.Load<TextAsset>(Folder + "/Subtitles/" + film + "." + language + ".txt") };
        }

        // The packaged texture has no mipmaps, so the demo needs its own copy.
        private static CustomRenderTexture Output()
        {
            CustomRenderTexture packaged = AsoAssets.Load<CustomRenderTexture>(AsoAssets.OutputTexture);
            Material material = Keep(new Material(packaged.material), "Demo Output.mat");
            CustomRenderTexture copy = Object.Instantiate(packaged);
            copy.Release();
            copy.useMipMap = true;
            copy.autoGenerateMips = true;
            copy.material = material;
            return Keep(copy, "Demo Output.asset");
        }

        private static Texture2D Picture(string file, int size)
        {
            string path = Folder + "/" + file;
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = size;
            importer.alphaIsTransparency = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            Compress(importer, size / 2, TextureImporterFormat.ASTC_4x4);
            importer.SaveAndReimport();
            return AsoAssets.Load<Texture2D>(path);
        }

        // Limits the size on Android.
        private static void Share(string file, int size)
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Folder + "/" + file);
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = size, format = TextureImporterFormat.Automatic, textureCompression = TextureImporterCompression.CompressedHQ, compressionQuality = 100 });
            importer.SaveAndReimport();
        }

        private static void Compress(TextureImporter importer, int size, TextureImporterFormat format)
        {
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = 2 * size, format = TextureImporterFormat.BC7, compressionQuality = 100 });
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = size, format = format, compressionQuality = 100 });
        }

        private static MeshRenderer Shape(GameObject world, string name, Mesh mesh, Material material, ReceiveGI? light)
        {
            if (light == ReceiveGI.Lightmaps)
            {
                UnwrapParam.SetDefaults(out UnwrapParam unwrap);
                unwrap.packMargin = 0.0035f;
                Unwrapping.GenerateSecondaryUVSet(mesh, unwrap);
            }
            GameObject item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(world.transform, false);
            item.GetComponent<MeshFilter>().sharedMesh = Keep(mesh, name + ".asset");
            MeshRenderer renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.stitchLightmapSeams = true;
            if (light == null) renderer.shadowCastingMode = ShadowCastingMode.Off;
            else
            {
                GameObjectUtility.SetStaticEditorFlags(item, StaticEditorFlags.ContributeGI);
                renderer.receiveGI = light.Value;
            }
            return renderer;
        }

        // Props have no place in the light map: each vertex takes the light that the bake found there.
        private static void LightProps(Mesh mesh)
        {
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            Color[] found = new Color[1];
            Vector3[] light = new Vector3[points.Length], direction = new Vector3[1];
            for (int i = 0; i < points.Length; i++)
            {
                LightProbes.GetInterpolatedProbe(points[i], null, out SphericalHarmonicsL2 probe);
                direction[0] = normals[i];
                probe.Evaluate(direction, found);
                light[i] = new Vector3(Mathf.Max(found[0].r, 0f), Mathf.Max(found[0].g, 0f), Mathf.Max(found[0].b, 0f));
            }
            mesh.SetUVs(3, light);
            EditorUtility.SetDirty(mesh);
        }

        // Renders the finished room, lit and dark, as the reflection of floor and glass.
        // The reflection is looked up as if all of it lay on the walls. What stands free in the room would show in the wrong place, as a stain, so it is left out, and so are the props.
        private static void Reflect(GameObject[] without, MeshFilter[] shapes, params Material[] materials)
        {
            foreach (GameObject item in without) item.SetActive(false);
            Mesh[] whole = shapes.Select(shape => shape.sharedMesh).ToArray();
            foreach (MeshFilter shape in shapes) shape.sharedMesh = AtTheWalls(shape.sharedMesh);
            Cubemap black = new Cubemap(1, TextureFormat.RGB24, false);
            for (int face = 0; face < 6; face++) black.SetPixel((CubemapFace)face, 0, 0, Color.black);
            black.Apply();
            foreach (Material material in materials)
            {
                material.SetTexture("_Room", black);
                material.SetTexture("_RoomDark", black);
            }
            Shader.SetGlobalFloat("_Udon_AsoDemoPlain", 1f);
            Shader.SetGlobalFloat("_Udon_AsoDemoLit", 1f);
            Seen(ReflectionPath);
            Shader.SetGlobalFloat("_Udon_AsoDemoLit", 0f);
            Seen(DarkPath);
            // Back to the black light, in which the room starts.
            Shader.SetGlobalFloat("_Udon_AsoDemoPlain", 0f);
            Object.DestroyImmediate(black);
            for (int i = 0; i < shapes.Length; i++)
            {
                Object.DestroyImmediate(shapes[i].sharedMesh);
                shapes[i].sharedMesh = whole[i];
            }
            foreach (GameObject item in without) item.SetActive(true);
            foreach (Material material in materials)
            {
                material.SetTexture("_Room", AsoAssets.Load<Cubemap>(ReflectionPath));
                material.SetTexture("_RoomDark", AsoAssets.Load<Cubemap>(DarkPath));
                EditorUtility.SetDirty(material);
            }
        }

        // A copy without the triangles that are far from every wall: furniture up to the depth of the counter, higher up only what hangs on a wall.
        private static Mesh AtTheWalls(Mesh mesh)
        {
            Vector3[] points = mesh.vertices;
            int[] triangles = mesh.triangles;
            List<int> kept = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 middle = (points[triangles[i]] + points[triangles[i + 1]] + points[triangles[i + 2]]) / 3f;
                float wall = Mathf.Min(AsoDemoRoom.X - Mathf.Abs(middle.x), AsoDemoRoom.Z - Mathf.Abs(middle.z));
                if (middle.y < 0.03f || middle.y > 3.4f || wall < (middle.y < 1.25f ? 0.76f : 0.3f)) kept.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] });
            }
            Mesh copy = Object.Instantiate(mesh);
            copy.SetTriangles(kept, 0);
            return copy;
        }

        // The six faces lie side by side in one file.
        private static void Seen(string path)
        {
            Cubemap cube = new Cubemap(ReflectionSize, TextureFormat.RGB24, false);
            Camera camera = new GameObject("Reflection").AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 1.5f, 0f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 2500f;
            camera.allowHDR = false;
            if (!camera.RenderToCubemap(cube)) throw new System.InvalidOperationException("The reflection of the demo scene could not be drawn.");
            Texture2D strip = new Texture2D(6 * ReflectionSize, ReflectionSize, TextureFormat.RGB24, false);
            for (int face = 0; face < 6; face++)
            {
                Color[] pixels = cube.GetPixels((CubemapFace)face);
                for (int row = 0; row < ReflectionSize; row++) strip.SetPixels(face * ReflectionSize, ReflectionSize - 1 - row, ReflectionSize, 1, pixels.Skip(row * ReflectionSize).Take(ReflectionSize).ToArray());
            }
            File.WriteAllBytes(path, strip.EncodeToPNG());
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(cube);
            Object.DestroyImmediate(strip);

            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureShape = TextureImporterShape.TextureCube;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
            settings.seamlessCubemap = true;
            importer.SetTextureSettings(settings);
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = ReflectionSize;
            Compress(importer, ReflectionSize / 2, TextureImporterFormat.ASTC_6x6);
            importer.SaveAndReimport();
        }

        // The same reflection for avatars and their items, which have shaders of their own.
        private static void Probe(GameObject world)
        {
            ReflectionProbe probe = new GameObject("Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(world.transform, false);
            probe.transform.position = new Vector3(0f, 1.5f, 0f);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = AsoAssets.Load<Cubemap>(ReflectionPath);
            probe.boxProjection = true;
            probe.center = new Vector3(0f, AsoDemoRoom.Y / 2f - 1.5f, 0f);
            probe.size = new Vector3(2f * AsoDemoRoom.X, AsoDemoRoom.Y, 2f * AsoDemoRoom.Z);
        }

        private static void Switch(GameObject world)
        {
            GameObject lamp = new GameObject("Light Switch");
            lamp.transform.SetParent(world.transform, false);
            lamp.transform.position = AsoDemoRoom.SwitchSpot;
            SphereCollider reach = lamp.AddComponent<SphereCollider>();
            reach.radius = 0.1f;
            reach.isTrigger = true;
            Program(lamp, "AsoDemoLights", "Lights on");
        }

        // Loaded by file, not by type: the sample has its own assembly, which a project may lack.
        private static UdonSharp.UdonSharpBehaviour Program(GameObject item, string script, string says)
        {
            UdonSharp.UdonSharpBehaviour behaviour = (UdonSharp.UdonSharpBehaviour)UdonSharpUndo.AddComponent(item, AsoAssets.Load<MonoScript>(Folder + "/" + script + ".cs").GetClass());
            VRC.Udon.UdonBehaviour program = UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour);
            program.interactText = says;
            program.proximity = 2.5f;
            return behaviour;
        }

        // The sign at the door opens a panel with the address as selectable text and as a code.
        private static void Link(GameObject world, Texture2D atlas)
        {
            const float Wide = 800f, High = 960f;
            GameObject sign = new GameObject("Link", typeof(BoxCollider));
            sign.transform.SetParent(world.transform, false);
            sign.transform.SetPositionAndRotation(AsoDemoRoom.LinkSpot, Quaternion.Euler(0f, 180f, 0f));
            BoxCollider reach = sign.GetComponent<BoxCollider>();
            reach.size = new Vector3(AsoDemoRoom.Link.x, AsoDemoRoom.Link.y, 0.05f);
            reach.isTrigger = true;
            UdonSharp.UdonSharpBehaviour program = Program(sign, "AsoDemoLink", "Source on GitHub");

            RectTransform Part(Transform parent, string name, float x, float y, float width, float height)
            {
                RectTransform part = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                part.SetParent(parent, false);
                part.anchorMin = part.anchorMax = part.pivot = new Vector2(0f, 1f);
                part.anchoredPosition = new Vector2(x, -y);
                part.sizeDelta = new Vector2(width, height);
                return part;
            }
            Image Plate(Transform parent, string name, float x, float y, float width, float height, uint colour)
            {
                Image plate = Part(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
                plate.color = AsoDemoMesh.Paint(colour, 1f);
                return plate;
            }
            Text Line(Transform parent, string name, float x, float y, float width, float height, int size, string says, uint colour)
            {
                Text line = Part(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
                line.font = AsoAssets.Load<Font>(AsoAssets.Pkg + "/Runtime/Fonts/asoyon Sans Input.ttf");
                line.fontSize = size;
                line.color = AsoDemoMesh.Paint(colour, 1f);
                line.alignment = TextAnchor.MiddleCenter;
                line.horizontalOverflow = HorizontalWrapMode.Overflow;
                line.raycastTarget = false;
                line.supportRichText = false;
                line.text = says;
                return line;
            }

            GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(VRCUiShape), typeof(BoxCollider));
            RectTransform sheet = (RectTransform)panel.transform;
            sheet.SetParent(sign.transform, false);
            sheet.sizeDelta = new Vector2(Wide, High);
            sheet.localScale = Vector3.one * 0.001f;
            sheet.localPosition = new Vector3(0f, -0.2f, -0.05f);
            panel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            panel.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            BoxCollider touch = panel.GetComponent<BoxCollider>();
            touch.size = new Vector3(Wide, High, 1f);
            touch.isTrigger = true;

            Plate(sheet, "Back", 0f, 0f, Wide, High, 0x231829);
            Line(sheet, "Title", 60f, 36f, 560f, 72f, 40, "Source on GitHub", 0xffffff).alignment = TextAnchor.MiddleLeft;
            Image close = Plate(sheet, "Close", Wide - 116f, 28f, 88f, 88f, 0x3b2b45);
            Line(close.transform, "Cross", 0f, 0f, 88f, 84f, 56, "\u00d7", 0xffb9d9);
            Button key = close.gameObject.AddComponent<Button>();
            key.navigation = new Navigation { mode = Navigation.Mode.None };
            UnityEventTools.AddStringPersistentListener(key.onClick, UdonSharpEditorUtility.GetBackingUdonBehaviour(program).SendCustomEvent, "_Close");
            RawImage code = Part(sheet, "Code", 120f, 140f, 560f, 560f).gameObject.AddComponent<RawImage>();
            code.texture = atlas;
            code.uvRect = AsoDemoAtlas.Code;
            code.raycastTarget = false;

            Image field = Plate(sheet, "Address", 40f, 740f, Wide - 80f, 96f, 0x150d1b);
            Text address = Line(field.transform, "Text", 16f, 0f, Wide - 112f, 96f, 38, Address, 0xffffff);
            InputField input = field.gameObject.AddComponent<InputField>();
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            input.textComponent = address;
            input.text = Address;
            input.readOnly = true;
            input.selectionColor = AsoDemoMesh.Paint(0xff8fc0, 0.5f);
            Line(sheet, "Hint", 40f, 852f, Wide - 80f, 72f, 28, "Scan the code, or select the address and copy it.", 0xc9b6cf);
            panel.SetActive(false);

            SerializedObject fields = new SerializedObject(program);
            fields.FindProperty("panel").objectReferenceValue = panel;
            fields.FindProperty("sign").objectReferenceValue = reach;
            fields.ApplyModifiedPropertiesWithoutUndo();
            UdonSharpEditorUtility.CopyProxyToUdon(program);
        }

        private static void Colliders(GameObject world)
        {
            GameObject holder = new GameObject("Colliders");
            holder.transform.SetParent(world.transform, false);
            void Block(float x, float y, float z, float width, float height, float depth)
            {
                BoxCollider box = holder.AddComponent<BoxCollider>();
                box.center = new Vector3(x, y, z);
                box.size = new Vector3(width, height, depth);
            }
            const float X = AsoDemoRoom.X, Y = AsoDemoRoom.Y, Z = AsoDemoRoom.Z;
            Block(0f, -0.25f, 0f, 2f * X + 1f, 0.5f, 2f * Z + 1f);
            Block(0f, Y + 0.25f, 0f, 2f * X + 1f, 0.5f, 2f * Z + 1f);
            foreach (int side in new[] { -1, 1 })
            {
                Block(side * (X + 0.25f), Y / 2f, 0f, 0.5f, Y, 2f * Z + 1f);
                Block(0f, Y / 2f, side * (Z + 0.25f), 2f * X + 1f, Y, 0.5f);
            }
            foreach (int side in new[] { -1, 1 }) Block(side * 3.86f, 0.59f, 3.3f, 0.33f, 1.18f, 0.36f);
            // Sofa and its back, table, window seat, counter, cupboard, plant.
            Block(0f, 0.25f, -0.95f, 3.42f, 0.5f, 1.06f);
            Block(0f, 0.4f, -1.4f, 3.42f, 0.8f, 0.2f);
            Block(0f, 0.2f, 0.5f, 1f, 0.4f, 1f);
            Block(-3.82f, 0.2f, -2.42f, 0.74f, 0.42f, 1.94f);
            Block(X - 0.34f, AsoDemoRoom.Counter / 2f, AsoDemoRoom.CounterSpot, 0.68f, AsoDemoRoom.Counter, 2.66f);
            Block(AsoDemoRoom.Cupboard, 0.33f, -Z + 0.24f, 2.5f, 0.66f, 0.46f);
            Block(-3.72f, 0.25f, -1.08f, 0.4f, 0.5f, 0.4f);
        }

        private static void Spawn()
        {
            GameObject world = new GameObject("VRCWorld");
            VRCSceneDescriptor descriptor = world.AddComponent<VRCSceneDescriptor>();
            world.transform.position = new Vector3(0f, 0f, -2.6f);
            descriptor.spawns = new[] { world.transform };
            descriptor.RespawnHeightY = -20f;
            GameObject eye = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            eye.transform.position = new Vector3(0f, 1.6f, -2.6f);
            Camera camera = eye.GetComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            // Reaches the far shore.
            camera.farClipPlane = 1500f;
            descriptor.ReferenceCamera = eye;
        }

        private static void Lights(GameObject world, Material sky)
        {
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color32(0x42, 0x40, 0x62, 0xff);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            GameObject holder = new GameObject("Baked Lights");
            holder.transform.SetParent(world.transform, false);
            Light Baked(string name, LightType type, Vector3 position, uint color, float intensity)
            {
                Light light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(holder.transform, false);
                light.transform.position = position;
                light.type = type;
                light.color = AsoDemoMesh.Paint(color);
                light.intensity = intensity;
                light.lightmapBakeType = LightmapBakeType.Baked;
                light.shadows = LightShadows.Soft;
                light.shadowRadius = 0.12f;
                return light;
            }
            // Far higher than the moon in the sky, so that the shadow of the table stays below it.
            Light moon = Baked("Moon", LightType.Directional, Vector3.zero, 0xe6b8c8, 1.7f);
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(1f, -1.25f, -0.34f));
            moon.shadowAngle = 14f;
            Light city = Baked("City", LightType.Rectangle, new Vector3(-4.12f, 1.74f, 0f), 0xa694c4, 5.4f);
            city.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            city.areaSize = new Vector2(6.5f, 3.1f);
            // Keeps the dark side of things blue instead of black.
            Light tube = Baked("Tube", LightType.Rectangle, new Vector3(2.9f, 3f, 0.2f), 0x5cb0e0, 17f);
            tube.transform.rotation = Quaternion.Euler(50f, -90f, 0f);
            tube.areaSize = new Vector2(5.6f, 0.16f);
            // Behind the lip of the ceiling: one light on the pale side, one on the ceiling. 
            foreach ((Vector3 spot, float turn, float wide) in new[] { (new Vector3(-3.44f, 3.5f, -0.375f), 90f, 4.5f), (new Vector3(-0.4f, 3.5f, -2.64f), 0f, 6f), (new Vector3(2.64f, 3.5f, -0.375f), -90f, 4.5f), (new Vector3(-0.4f, 3.5f, 1.89f), 180f, 6f) })
            {
                foreach ((float tilt, float back, float strength) in new[] { (-38f, 0f, 14f), (-20f, 180f, 9f) })
                {
                    Light cove = Baked("Cove", LightType.Rectangle, spot, 0xf47cb4, strength);
                    cove.transform.rotation = Quaternion.Euler(tilt, turn + back, 0f);
                    cove.areaSize = new Vector2(wide, 0.05f);
                }
            }
            // The neon sign: three lights along its tube for the wall behind it, and one before it for the counter and the stools.
            Vector3 sign = AsoDemoRoom.NeonSpot;
            foreach (Vector3 off in new[] { new Vector3(-0.07f, 0.22f, 0.2f), new Vector3(-0.07f, -0.24f, 0.18f), new Vector3(-0.07f, 0f, -0.28f) }) Baked("Neon", LightType.Point, sign + off, 0xff4f9e, 1.5f).range = 2.6f;
            Baked("Neon", LightType.Point, sign + Vector3.left * 0.45f, 0xff5aa6, 3f).range = 4.5f;
            Baked("Wax", LightType.Point, AsoDemoRoom.LavaSpot + new Vector3(0f, 0.3f, 0.12f), 0xff4f8c, 0.8f).range = 2.2f;
            // Three pools on the counter, apart from each other, that just reach the stools.
            foreach (Vector3 lamp in AsoDemoRoom.Pendants)
            {
                Light pool = Baked("Counter", LightType.Spot, lamp + Vector3.down * 0.11f, 0xffb884, 10f);
                pool.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                pool.range = 4f;
                pool.spotAngle = 36f;
                pool.innerSpotAngle = 4f;
            }
            // The ends of the counter and the speaker beside it face away from every other light.
            Baked("Corner", LightType.Point, new Vector3(2.7f, 1.7f, 3.1f), 0x7a86e0, 0.9f).range = 3.4f;
            Baked("Door", LightType.Point, new Vector3(2.5f, 2.9f, -2.5f), 0xa898c8, 0.9f).range = 3.2f;
            Baked("Cupboard Lamp", LightType.Point, new Vector3(AsoDemoRoom.Cupboard - 0.9f, 0.98f, -3.2f), 0xffa86c, 2f).range = 4f;

            LightProbeGroup probes = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            probes.transform.SetParent(world.transform, false);
            probes.probePositions = (from x in new[] { -5.1f, -4f, -3.3f, -2.2f, -1.1f, 0f, 1.1f, 2.2f, 3.1f, 3.72f } from y in new[] { 0.1f, 0.6f, 1.15f, 1.7f, 2.3f, 3f } from z in new[] { -3.35f, -2.7f, -1.7f, -0.7f, 0.3f, 1.3f, 2.3f, 3.1f } select new Vector3(x, y, z)).ToArray();
        }

        private static LightingSettings Settings()
        {
            return Keep(new LightingSettings
            {
                bakedGI = true,
                realtimeGI = false,
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                directionalityMode = LightmapsMode.NonDirectional,
                lightmapResolution = 92f * LightSize / 4096f,
                lightmapMaxSize = LightSize,
                lightmapPadding = Mathf.Max(2, LightSize * 6 / 4096),
                lightmapCompression = LightmapCompression.HighQuality,
                directSampleCount = 256,
                indirectSampleCount = 256,
                environmentSampleCount = 128,
                maxBounces = 4,
                ao = true,
                aoMaxDistance = 0.3f,
                aoExponentIndirect = 1.2f,
                filteringMode = LightingSettings.FilterMode.Auto,
            }, "Demo.lighting");
        }

        private static Material Paint(string name, string shader, Texture2D atlas = null)
        {
            Material material = new Material(Shader.Find(shader));
            if (atlas != null) material.SetTexture("_Atlas", atlas);
            return Keep(material, name + ".mat");
        }

        // Keeps the id of an existing asset, so a rebuild changes no reference.
        private static T Keep<T>(T made, string file) where T : Object
        {
            string path = Folder + "/" + file;
            made.name = Path.GetFileNameWithoutExtension(file);
            T present = AssetDatabase.LoadAssetAtPath<T>(path);
            if (present == null)
            {
                AssetDatabase.CreateAsset(made, path);
                return made;
            }
            if (made is Mesh mesh) Copy(mesh, present as Mesh);
            else EditorUtility.CopySerialized(made, present);
            Object.DestroyImmediate(made);
            EditorUtility.SetDirty(present);
            return present;
        }

        // Replaces EditorUtility.CopySerialized, which leaves the old shape on the graphics card.
        private static void Copy(Mesh from, Mesh to)
        {
            to.Clear();
            to.indexFormat = from.indexFormat;
            to.SetVertices(from.vertices);
            to.SetNormals(from.normals);
            to.SetColors(from.colors32);
            for (int channel = 0; channel < 4; channel++)
            {
                int size = from.GetVertexAttributeDimension(VertexAttribute.TexCoord0 + channel);
                List<Vector4> values = new List<Vector4>();
                from.GetUVs(channel, values);
                if (size == 2) to.SetUVs(channel, values.ConvertAll(value => (Vector2)value));
                else if (size > 2) to.SetUVs(channel, values);
            }
            to.SetTriangles(from.triangles, 0);
            to.RecalculateBounds();
        }
    }
}
