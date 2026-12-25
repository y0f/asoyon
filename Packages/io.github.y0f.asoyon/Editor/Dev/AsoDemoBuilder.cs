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
    // Builds the demo scene from three painted pictures (Tools/demo), the pink state pictures (Tools/ui) and seven shaders.
    // The importer settings give PC the full size and Android a quarter of the pixels.
    public static class AsoDemoBuilder
    {
        public const string Folder = AsoAssets.Pkg + "/Samples/Demo";
        public const string ScenePath = Folder + "/Demo.unity";

        public const string AtlasPath = Folder + "/Atlas.png";
        private const string Address = "https://github.com/y0f/asoyon";
        private const string ReflectionPath = Folder + "/Reflection.png";
        private const string DarkPath = Folder + "/Reflection Dark.png";
        private const int ReflectionSize = 1024;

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
            Texture2D atlas = Picture("Atlas.png", 4096), parts = Picture("Parts.png", 4096), view = Picture("Far View.png", 8192);

            GameObject player = Player();
            AsoDemoCity city = new AsoDemoCity();
            AsoDemoRoom room = new AsoDemoRoom(city.Light);

            Material solid = Paint("Room", "asoyon Demo/Room", atlas, parts), floor = Paint("Floor", "asoyon Demo/Room", atlas, parts), glass = Paint("Glass", "asoyon Demo/Glass");
            floor.SetFloat("_Floor", 1f);
            floor.EnableKeyword("_FLOOR");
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
            Shape(world, "Floor", room.Floor.Make("Floor", AsoDemoSkin.Room), floor, ReceiveGI.Lightmaps);
            Shape(world, "Interior", room.Solid.Make("Interior", AsoDemoSkin.Room), solid, ReceiveGI.Lightmaps);
            MeshRenderer props = Shape(world, "Props", room.Props.Make("Props", AsoDemoSkin.Room), solid, ReceiveGI.LightProbes);
            Shape(world, "Lamps", room.Tubes.Make("Lamps", AsoDemoSkin.Glow), Paint("Glow", "asoyon Demo/Glow", atlas, parts), ReceiveGI.Lightmaps).shadowCastingMode = ShadowCastingMode.Off;
            Shape(outside, "Houses", city.Solid.Make("Houses", AsoDemoSkin.City), Paint("City", "asoyon Demo/City", atlas, parts), null);
            Shape(outside, "Water", city.Water.Make("Water", AsoDemoSkin.City), water, null);
            MeshRenderer panes = Shape(outside, "Glass", room.Glass.Make("Glass", AsoDemoSkin.Room), glass, null);
            Shape(outside, "Halos", room.Halos.Make("Halos", AsoDemoSkin.Halo), Paint("Halo", "asoyon Demo/Halo", atlas, parts), null);
            Colliders(world);
            GameObject second = SecondScreen(world, player);
            Switch(world);
            Link(world, atlas);
            Spawn();
            Lights(world, sky);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Lightmapping.lightingSettings = Settings();
            if (!Lightmapping.Bake()) throw new System.InvalidOperationException("The light of the demo scene could not be baked.");
            LightProps(props.GetComponent<MeshFilter>().sharedMesh);
            Share("Demo/Lightmap-0_comp_light.exr", 2048);
            Reflect(new[] { player, second, panes.gameObject }, solid, floor, glass);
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
        private static void Reflect(GameObject[] without, params Material[] materials)
        {
            foreach (GameObject item in without) item.SetActive(false);
            Cubemap black = new Cubemap(1, TextureFormat.RGB24, false);
            for (int face = 0; face < 6; face++) black.SetPixel((CubemapFace)face, 0, 0, Color.black);
            black.Apply();
            foreach (Material material in materials)
            {
                material.SetTexture("_Room", black);
                material.SetTexture("_RoomDark", black);
            }
            Shader.SetGlobalFloat("_Udon_AsoDemoDark", 0f);
            Seen(ReflectionPath);
            Shader.SetGlobalFloat("_Udon_AsoDemoDark", 1f);
            Seen(DarkPath);
            Shader.SetGlobalFloat("_Udon_AsoDemoDark", 0f);
            Object.DestroyImmediate(black);
            foreach (GameObject item in without) item.SetActive(true);
            foreach (Material material in materials)
            {
                material.SetTexture("_Room", AsoAssets.Load<Cubemap>(ReflectionPath));
                material.SetTexture("_RoomDark", AsoAssets.Load<Cubemap>(DarkPath));
                EditorUtility.SetDirty(material);
            }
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
            lamp.transform.position = AsoDemoRoom.LampSpot;
            SphereCollider reach = lamp.AddComponent<SphereCollider>();
            reach.radius = 0.1f;
            reach.isTrigger = true;
            Program(lamp, "AsoDemoLights", "Lights off");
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
            // The loudspeaker.
            Block(3.9f, 0.83f, 3.36f, 0.32f, 1.66f, 0.34f);
            // Sofa and its back, table, window seat, counter, shelves, cupboard.
            Block(0f, 0.26f, -0.96f, 3.5f, 0.52f, 1f);
            Block(0f, 0.5f, -1.42f, 3.5f, 0.94f, 0.2f);
            Block(0f, 0.195f, 0.5f, 1f, 0.39f, 1f);
            Block(-3.8f, 0.2f, -2.42f, 0.74f, 0.4f, 1.9f);
            Block(X - 0.34f, 0.51f, 0.7f, 0.68f, 1.02f, 2.66f);
            Block(X - 0.18f, 1.55f, -2.66f, 0.36f, 3.1f, 1.34f);
            // The rack.
            Block(X - 0.24f, 1.08f, -1.53f, 0.48f, 2.16f, 0.64f);
            Block(-0.85f, 0.33f, -Z + 0.24f, 2.56f, 0.66f, 0.46f);
            // The big plant.
            Block(-3.62f, 0.25f, 2.9f, 0.45f, 0.5f, 0.45f);
            // The projector.
            Block(AsoDemoRoom.ModelSpot.x, 0.41f, AsoDemoRoom.ModelSpot.z, 0.5f, 0.82f, 0.5f);
        }

        private static GameObject SecondScreen(GameObject world, GameObject player)
        {
            GameObject screen = (GameObject)PrefabUtility.InstantiatePrefab(AsoAssets.Load<GameObject>(AsoAssets.Pkg + "/Runtime/Prefabs/Parts/Screen.prefab"), world.transform);
            screen.name = "Second Screen";
            screen.transform.SetPositionAndRotation(AsoDemoRoom.SecondSpot, Quaternion.Euler(0f, 90f, 0f));
            screen.transform.localScale = new Vector3(AsoDemoRoom.Second.x, AsoDemoRoom.Second.y, 1f);
            AsoScreen part = screen.GetComponent<AsoScreen>();
            part.config = player.GetComponent<AsoConfig>();
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            Transform overlay = screen.transform.Find(AsoBakeText.OverlayName);
            if (overlay != null) AsoScreenEditor.FitOverlay(part, overlay);
            else AsoScreenEditor.AddOverlay(part);
            return screen;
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
            RenderSettings.ambientLight = new Color32(0x3e, 0x34, 0x66, 0xff);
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
            // Higher than the moon in the sky, so that the shape of the window falls on the floor and the sofa.
            Light moon = Baked("Moon", LightType.Directional, Vector3.zero, 0xff9cc6, 5.2f);
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(1f, -0.52f, -0.34f));
            moon.shadowAngle = 0.6f;
            Light city = Baked("City", LightType.Rectangle, new Vector3(-4.12f, 1.74f, 0f), 0xd070d0, 1.3f);
            city.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            city.areaSize = new Vector2(6.5f, 3.1f);
            Light bar = Baked("Bar", LightType.Rectangle, new Vector3(3.5f, 0.9f, 0.7f), 0x4fd2ee, 24f);
            bar.transform.rotation = Quaternion.Euler(35f, -90f, 0f);
            bar.areaSize = new Vector2(2.5f, 0.1f);
            // Keeps the dark side of things blue instead of black.
            Light tube = Baked("Tube", LightType.Rectangle, new Vector3(2.7f, 3.4f, 0.2f), 0x3fb4ec, 15f);
            tube.transform.rotation = Quaternion.Euler(50f, -90f, 0f);
            tube.areaSize = new Vector2(5.6f, 0.16f);
            // The tubes in the ceiling are too thin to light it by themselves.
            foreach ((Vector3 spot, float turn, float wide, uint colour) in new[] { (new Vector3(-3.5f, 3.5f, 0.2f), 90f, 5.8f, 0xff6db0u), (new Vector3(-0.4f, 3.5f, -2.7f), 0f, 6.2f, 0xff6db0u), (new Vector3(2.7f, 3.5f, 0.2f), -90f, 5.8f, 0x3fc0ecu) })
            {
                Light cove = Baked("Cove", LightType.Rectangle, spot, colour, 14f);
                cove.transform.rotation = Quaternion.Euler(-38f, turn, 0f);
                cove.areaSize = new Vector2(wide, 0.06f);
            }
            // Cyan on the wall of the bar, from the tray, on the front of the counter and, from the cove, on all that faces the room.
            foreach ((Vector3 spot, float tilt, float wide, float strength) in new[] { (new Vector3(3.86f, 3.18f, 0.2f), 62f, 6.4f, 44f), (new Vector3(3.55f, 0.93f, 0.7f), 66f, 2.5f, 18f), (new Vector3(2.85f, 3.38f, 0.2f), 34f, 5.6f, 34f) })
            {
                Light wash = Baked("Wash", LightType.Rectangle, spot, 0x35bce8, strength);
                wash.transform.rotation = Quaternion.Euler(tilt, 90f, 0f);
                wash.areaSize = new Vector2(wide, 0.06f);
            }
            for (int i = 0; i < 3; i++) Baked("Counter", LightType.Point, new Vector3(3.62f, 2.68f, -0.1f + i * 0.8f), 0xffb27a, 0.6f).range = 3.4f;
            foreach (float y in new[] { 1.0f, 2.05f }) Baked("Shelf", LightType.Point, new Vector3(3.62f, y, -2.66f), 0xffa060, 1.5f).range = 2.4f;
            Baked("Model", LightType.Point, AsoDemoRoom.ModelSpot + Vector3.up * 1.3f, 0x4fd2ee, 1.3f).range = 2.8f;
            Baked("Table Lamp", LightType.Point, new Vector3(-0.14f, 0.62f, 0.74f), 0xffa86c, 0.8f).range = 2.6f;
            Baked("Cupboard Lamp", LightType.Point, new Vector3(-1.75f, 0.98f, -3.2f), 0xffa86c, 1.2f).range = 3.2f;
            Baked("Logo", LightType.Point, new Vector3(-0.85f, 2.2f, -3.05f), 0xff5fa8, 1.4f).range = 4f;
            Baked("Sign", LightType.Point, new Vector3(3.9f, 2.02f, 2.72f), 0xe2ec4a, 0.3f).range = 2f;

            LightProbeGroup probes = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            probes.transform.SetParent(world.transform, false);
            probes.probePositions = (from x in new[] { -4f, -3.3f, -2.2f, -1.1f, 0f, 1.1f, 2.2f, 3.1f, 3.72f } from y in new[] { 0.1f, 0.6f, 1.15f, 1.7f, 2.3f, 3f } from z in new[] { -3.35f, -2.7f, -1.7f, -0.7f, 0.3f, 1.3f, 2.3f, 3.1f } select new Vector3(x, y, z)).ToArray();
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
                directSampleCount = 64,
                indirectSampleCount = 256,
                environmentSampleCount = 128,
                maxBounces = 4,
                ao = true,
                aoMaxDistance = 0.6f,
                aoExponentIndirect = 1.2f,
                filteringMode = LightingSettings.FilterMode.Auto,
            }, "Demo.lighting");
        }

        private static Material Paint(string name, string shader, Texture2D atlas = null, Texture2D parts = null)
        {
            Material material = new Material(Shader.Find(shader));
            if (atlas != null) material.SetTexture("_Atlas", atlas);
            if (parts != null) material.SetTexture("_Parts", parts);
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
