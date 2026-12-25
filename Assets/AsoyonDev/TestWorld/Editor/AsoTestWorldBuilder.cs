// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.IO;
using System.Linq;
using Asoyon.Editor;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRC.Core;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.TestWorld
{
    // Builds the world for the manual checklist. All surfaces are unlit, so there are no lights and no bake.
    public static class AsoTestWorldBuilder
    {
        public const string Folder = "Assets/AsoyonDev/TestWorld";
        public const string ScenePath = Folder + "/AsoyonTestWorld.unity";

        private const string Materials = Folder + "/Materials";
        private const string Textures = Folder + "/Textures";
        private const string Program = Folder + "/AsoTestStation.asset";

        // Metres. The players stand at the short ends and the boards along the long sides.
        private const float Width = 17f;
        private const float Length = 19f;
        private const float PlayerDistance = 6.5f;
        private const float WallHeight = 1.75f;
        private const float WallBottom = 0.45f;

        // Millimetres, the unit of the boards.
        private const float BoardWidth = 1560f;
        private const float BoardHeight = 1650f;
        private const float BoardPitch = 1660f;
        private const float Margin = 70f;
        private const float KeyHeight = 150f;
        private const float KeyGap = 30f;

        private static readonly Color32 Panel = new Color32(0x23, 0x18, 0x29, 0xff);
        private static readonly Color32 Key = new Color32(0x3d, 0x2c, 0x47, 0xff);
        private static readonly Color32 Bright = new Color32(0xf5, 0xea, 0xf2, 0xff);
        private static readonly Color32 Soft = new Color32(0xca, 0xba, 0xd2, 0xff);
        private static readonly Color32 Accent = new Color32(0xff, 0x8f, 0xc0, 0xff);

        // Public test files. OldShape is a 4:3 cartoon from 1956 in the public domain.
        private const string OldShape = "https://archive.org/download/Popeye_forPresident/Popeye_forPresident_512kb.mp4";
        private const string Insecure = "http://media.w3.org/2010/05/sintel/trailer.mp4";
        private const string Stream = "https://test-streams.mux.dev/x36xhzz/x36xhzz.m3u8";
        private const string Offline = "rtspt://stream.vrcdn.live/live/nothing-here";
        private const string Subtitle = "https://raw.githubusercontent.com/y0f/asoyon/main/Packages/io.github.y0f.asoyon/Samples/Demo/Subtitles/Sintel.en.txt";
        private const string Film = "https://www.youtube.com/watch?v=eRsGyueVLvQ";

        private sealed class Command
        {
            public readonly string Label;
            public readonly int Action;
            public readonly int Value;
            public readonly string Url;

            public Command(string label, int action, int value = 0, string url = "")
            {
                Label = label;
                Action = action;
                Value = value;
                Url = url;
            }
        }

        private sealed class Board
        {
            public readonly int Number;
            public readonly string Title;
            public readonly string Steps;
            public readonly Command[] Commands;

            public Board(int number, string title, string steps, params Command[] commands)
            {
                Number = number;
                Title = title;
                Steps = steps;
                Commands = commands;
            }
        }

        private static readonly Command PlayFilms = new Command("Play the films", AsoTestStation.DO_PLAY_LIST, 0);

        private static readonly Board[] Boards =
        {
            new Board(0, "How to test", "Start the log harness with the file of an item. Press Begin on one client, follow the steps, then press End.\nRun every item with AVPro and with Unity. Choose for everyone here.",
                new Command("AVPro", AsoTestStation.DO_BACKEND, 2), new Command("Unity", AsoTestStation.DO_BACKEND, 1), new Command("Show my remote", AsoTestStation.DO_REMOTE), new Command("Stop both players", AsoTestStation.DO_RESET)),
            new Board(1, "Join", "Let a client join while the film plays, is paused, still loads, and has ended.\nThe one who joins sees the same moment. The host stays the same.",
                PlayFilms, new Command("Pause or play", AsoTestStation.DO_PAUSE), new Command("5 s before the end", AsoTestStation.DO_NEAR_END, 5)),
            new Board(2, "The host quits", "Close the client that is the host: during a load, while playing, and one second before the end.\nExactly one other client takes over and the film goes on.",
                PlayFilms, new Command("10 s before the end", AsoTestStation.DO_NEAR_END, 10)),
            new Board(3, "Eight videos at once", "Three clients press within two seconds: 3, 3 and 2.\nAll of them list the same eight videos. Repeat while the host quits.",
                new Command("Queue 3", AsoTestStation.DO_QUEUE, 3, Film), new Command("Queue 2", AsoTestStation.DO_QUEUE, 2, Film)),
            new Board(4, "Three skips, one step", "Play the films, then press Skip on three clients. All wait for the same ten-second mark and skip together.\nOnly one video is skipped.",
                PlayFilms, new Command("Skip together", AsoTestStation.DO_SKIP_TOGETHER)),
            new Board(5, "Locked", "The host plays the films and locks. A client without rights then presses Every control, and tries the panel by hand.\nEach is refused with a message and nothing changes.",
                PlayFilms, new Command("Lock", AsoTestStation.DO_LOCK, 1), new Command("Unlock", AsoTestStation.DO_LOCK, 0), new Command("Every control", AsoTestStation.DO_EVERY_CONTROL, 0, Film)),
            new Board(6, "Two players", "Both players get a new film at once.\nThe one near you loads first, the other five seconds later. Neither fails.",
                new Command("Both play", AsoTestStation.DO_BOTH_PLAYERS, 0)),
            new Board(7, "Dead link", "The second video of this list does not exist.\nIt is marked as failed, the list goes on, and the log shows at most four loads for it.",
                new Command("Play the list", AsoTestStation.DO_PLAY_LIST, 1), new Command("5 s before the end", AsoTestStation.DO_NEAR_END, 5)),
            new Board(8, "Untrusted site", "Turn off Allow Untrusted URLs on one client, then on two, with and without the host.\nThe others play, nothing is skipped, and at the end the queue goes on.",
                new Command("Play", AsoTestStation.DO_PLAY_URL, 0, OldShape), new Command("Queue a film", AsoTestStation.DO_QUEUE, 1, Film), new Command("5 s before the end", AsoTestStation.DO_NEAR_END, 5)),
            new Board(9, "Seek storm", "Play a film, then press 20 seeks on one client, or 7 on three.\nAfterwards all clients show the same moment.",
                PlayFilms, new Command("20 seeks", AsoTestStation.DO_SEEK_STORM, 20), new Command("7 seeks", AsoTestStation.DO_SEEK_STORM, 7)),
            new Board(10, "A-B loop", "Play a film and loop three seconds of it for five minutes.\nNobody leaves the range, and the log has one seek for each pass.",
                PlayFilms, new Command("Loop 3 seconds", AsoTestStation.DO_LOOP, 3)),
            new Board(11, "Subtitles", "Play the list: English and Japanese are built in. Then add the link, with Allow Untrusted URLs on and off.\nPaste a gist link by hand too. A link loads only when it is chosen.",
                new Command("Play the list", AsoTestStation.DO_PLAY_LIST, 2), new Command("Add a link", AsoTestStation.DO_SUBTITLE, 0, Subtitle)),
            new Board(12, "Roll call", "One client blocks untrusted sites, another has just loaded something else.\nThe debug panel of the caller lists every client with its state.",
                new Command("Play", AsoTestStation.DO_PLAY_URL, 0, OldShape), new Command("Roll call", AsoTestStation.DO_ROLL_CALL)),
            new Board(13, "Old picture shape", "The small screen next to the player shows what avatars see.\nThe cartoon has black bars left and right on both screens, and circles are round.",
                new Command("Play the cartoon", AsoTestStation.DO_PLAY_URL, 0, OldShape)),
            new Board(14, "Quest sleeps", "A Quest is the host. Take the headset off for 10 seconds, then for 5 minutes.\nThe PC takes over. After waking, the Quest follows and changes nothing.",
                PlayFilms),
            new Board(15, "http on Quest", "Play the link on PC and Quest.\nThe PC plays it. The Quest names the reason, loads nothing, and the video is not skipped.",
                new Command("Play", AsoTestStation.DO_PLAY_URL, 0, Insecure)),
            new Board(16, "Live streams", "Play the offline stream, start it, stop it and start it again. Use your own stream link for that.\nThe player reconnects, and stops when told to.",
                new Command("HLS link", AsoTestStation.DO_PLAY_URL, 0, Stream), new Command("Offline stream", AsoTestStation.DO_PLAY_URL, 0, Offline)),
            new Board(17, "Quick changes on AVPro", "Play a film on AVPro. Then press Speed, wait, and press Quality.\nEach press makes six changes and at most one reload.",
                new Command("AVPro", AsoTestStation.DO_BACKEND, 2), PlayFilms, new Command("Speed", AsoTestStation.DO_CHANGE_BURST, 0), new Command("Quality", AsoTestStation.DO_CHANGE_BURST, 1)),
            new Board(18, "Other packages", "Add AudioLink, LTCGI, Light Volumes and VRSL to a copy of this scene and run Set Up Integrations.\nCheck picture, light and sound on PC and Quest, after a change of backend and while muted.",
                new Command("AVPro", AsoTestStation.DO_BACKEND, 2), new Command("Unity", AsoTestStation.DO_BACKEND, 1), PlayFilms),
        };

        [MenuItem("Tools/asoyon/Dev/Rebuild the test world")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AsoUiText.Ensure();
            MakeProgram();
            foreach (string folder in new[] { Materials, Textures })
            {
                if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Folder, Path.GetFileName(folder));
            }
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Saved first: the textures of a player go into a folder named after its scene.
            EditorSceneManager.SaveScene(scene, ScenePath);
            Room();
            World();

            AsoConfig main = MainPlayer();
            AsoConfig second = SecondPlayer();
            MoveTextures(second);
            GlobalScreen();
            AsoTestStation[] left = Boards.Take(10).Select(board => Station(board, main, second)).ToArray();
            AsoTestStation[] right = Boards.Skip(10).Select(board => Station(board, main, second)).ToArray();
            Wall("Boards left", new Vector3(-Width / 2f + 0.4f, WallBottom, 0f), -90f, Boards.Take(10).ToArray(), left);
            Wall("Boards right", new Vector3(Width / 2f - 0.4f, WallBottom, 0f), 90f, Boards.Skip(10).ToArray(), right);

            foreach (UdonSharpBehaviour behaviour in Object.FindObjectsOfType<AsoTestStation>()) UdonSharpEditorUtility.CopyProxyToUdon(behaviour);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[asoyon] Rebuilt " + ScenePath);
        }

        private static void MakeProgram()
        {
            if (File.Exists(Program)) return;
            UdonSharpProgramAsset program = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
            program.sourceCsScript = AssetDatabase.LoadAssetAtPath<MonoScript>(Folder + "/AsoTestStation.cs");
            program.ScriptVersion = UdonSharpProgramVersion.CurrentVersion;
            AssetDatabase.CreateAsset(program, Program);
            AsoDevSkeleton.CompileUdon();
            AssetDatabase.SaveAssets();
        }

        private static Material Paint(string name, string shader, Action<Material> set)
        {
            string path = Materials + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(AsoUiAssets.FindShader(shader));
                AssetDatabase.CreateAsset(material, path);
            }
            set(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Room()
        {
            Color none = Accent;
            none.a = 0f;
            Color faint = Accent;
            faint.a = 0.22f;
            Material floor = Paint("Floor", "asoyon/Dev/Room", material => material.SetColor("_Line", faint));
            Material wall = Paint("Wall", "asoyon/Dev/Room", material =>
            {
                material.SetColor("_Line", none);
                material.SetColor("_Near", Key);
                material.SetColor("_Far", Panel);
            });
            RenderSettings.skybox = Paint("Sky", "asoyon/Dev/Sky", material => { });
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.48f, 0.58f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.fog = false;

            Transform room = new GameObject("Room").transform;
            Block(room, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(Width, 0.2f, Length), floor);
            foreach (int side in new[] { -1, 1 })
            {
                Block(room, side < 0 ? "Wall left" : "Wall right", new Vector3(side * (Width / 2f - 0.34f), WallBottom + WallHeight / 2f - 0.05f, 0f), new Vector3(0.1f, WallHeight, BoardPitch * 0.01f + 0.2f), wall);
                Fence(room, new Vector3(side * (Width / 2f + 0.1f), 2f, 0f), new Vector3(0.2f, 4f, Length));
                Fence(room, new Vector3(0f, 2f, side * (Length / 2f + 0.1f)), new Vector3(Width, 4f, 0.2f));
            }
        }

        private static void Block(Transform room, string name, Vector3 position, Vector3 size, Material material)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(room, false);
            block.transform.localPosition = position;
            block.transform.localScale = size;
            Dress(block, material);
        }

        private static void Dress(GameObject item, Material material)
        {
            MeshRenderer renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static void Fence(Transform room, Vector3 position, Vector3 size)
        {
            GameObject fence = new GameObject("Fence");
            fence.transform.SetParent(room, false);
            fence.transform.localPosition = position;
            fence.AddComponent<BoxCollider>().size = size;
        }

        private static void World()
        {
            GameObject world = new GameObject("World");
            Transform spawn = new GameObject("Spawn").transform;
            spawn.SetParent(world.transform, false);
            GameObject eye = new GameObject("Reference Camera");
            eye.transform.SetParent(world.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            Camera camera = eye.AddComponent<Camera>();
            camera.nearClipPlane = 0.02f;
            camera.farClipPlane = 200f;
            camera.enabled = false;

            world.AddComponent<PipelineManager>();
            VRCSceneDescriptor descriptor = world.AddComponent<VRCSceneDescriptor>();
            descriptor.spawns = new[] { spawn };
            descriptor.RespawnHeightY = -10f;
            descriptor.ReferenceCamera = eye;
        }

        private static AsoConfig MainPlayer()
        {
            AsoConfig config = AsoMenuSetup.Create(AsoMenuSetup.Preset("With Playlist"), null).GetComponent<AsoConfig>();
            config.name = "Main player";
            config.transform.position = new Vector3(0f, 0f, PlayerDistance);
            config.debugPanel = true;
            // Without autoplay the log of a test holds nothing of an earlier video.
            config.autoplay = AsoAutoplay.None;

            AsoPlaylistEntry[] films = config.autoplayPlaylist.entries;
            List(config, "Dead link", films[0], new AsoPlaylistEntry { title = "This video does not exist", url = new VRCUrl("https://www.youtube.com/watch?v=aaaaaaaaaaa") }, films[1]);
            List(config, "Subtitles", new AsoPlaylistEntry
            {
                title = films[0].title,
                url = films[0].url,
                subtitles = new[] { Lines("en", "English"), Lines("ja", "Japanese") },
            });
            PrefabUtility.RecordPrefabInstancePropertyModifications(config);
            return config;
        }

        private static AsoPlaylistSubtitle Lines(string code, string label)
        {
            return new AsoPlaylistSubtitle { lang = code, label = label, file = AsoAssets.Load<TextAsset>(Folder + "/Subtitles/Test " + code + ".txt") };
        }

        private static void List(AsoConfig config, string name, params AsoPlaylistEntry[] entries)
        {
            AsoPlaylist list = AsoConfigEditor.AddPlaylist(config);
            list.name = name;
            list.playlistName = name;
            list.entries = entries;
        }

        private static AsoConfig SecondPlayer()
        {
            AsoConfig config = AsoMenuSetup.Create(AsoMenuSetup.Preset("With Playlist"), null).GetComponent<AsoConfig>();
            config.name = "Second player";
            config.transform.SetPositionAndRotation(new Vector3(0f, 0f, -PlayerDistance), Quaternion.Euler(0f, 180f, 0f));
            config.autoplay = AsoAutoplay.None;
            PrefabUtility.RecordPrefabInstancePropertyModifications(config);
            return config;
        }

        // Overwrites the assets of the last run next to the scene, so their GUIDs stay the same.
        private static void MoveTextures(AsoConfig config)
        {
            string made = AsoPlayerTextures.SceneFolder(config.gameObject.scene);
            SerializedObject data = new SerializedObject(config);
            foreach (string field in new[] { "outputTexture", "globalTexture", "rawTexture" })
            {
                SerializedProperty property = data.FindProperty(field);
                CustomRenderTexture texture = (CustomRenderTexture)property.objectReferenceValue;
                string name = "Second player " + char.ToUpperInvariant(field[0]) + field.Substring(1, field.Length - "Texture".Length - 1);
                Material material = Keep(texture.material, name + ".mat");
                texture.material = material;
                property.objectReferenceValue = Keep(texture, name + ".asset");
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.DeleteAsset(made);
            if (Directory.GetFileSystemEntries(AsoPlayerTextures.DataFolder).Length == 0) AssetDatabase.DeleteAsset(AsoPlayerTextures.DataFolder);
        }

        private static T Keep<T>(T made, string name) where T : Object
        {
            string path = Textures + "/" + name;
            T kept = AssetDatabase.LoadAssetAtPath<T>(path);
            if (kept == null)
            {
                AssetDatabase.MoveAsset(AssetDatabase.GetAssetPath(made), path);
                made.name = Path.GetFileNameWithoutExtension(path);
                return made;
            }
            EditorUtility.CopySerialized(made, kept);
            kept.name = Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(kept);
            return kept;
        }

        private static void GlobalScreen()
        {
            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "What avatars see";
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.position = new Vector3(4.6f, 1.95f, PlayerDistance);
            screen.transform.localScale = new Vector3(2.4f, 1.35f, 1f);
            Dress(screen, Paint("Global Video", "asoyon/Dev/Global Video", material => { }));
        }

        private static AsoTestStation Station(Board board, AsoConfig main, AsoConfig second)
        {
            AsoPlayerParts parts = new AsoPlayerParts(main);
            GameObject holder = new GameObject("Item " + board.Number + " " + board.Title);
            AsoTestStation station = holder.AddUdonSharpComponent<AsoTestStation>();
            station.number = board.Number;
            station.player = parts.Player;
            station.second = new AsoPlayerParts(second).Player;
            station.diagnostics = parts.Diagnostics;
            station.remote = main.GetComponentsInChildren<AsoUI>(true).First(panel => panel.handheld);
            station.actions = Array.ConvertAll(board.Commands, command => command.Action);
            station.values = Array.ConvertAll(board.Commands, command => command.Value);
            station.urls = Array.ConvertAll(board.Commands, command => new VRCUrl(command.Url));
            return station;
        }

        // One canvas for each wall, so its shapes and texts batch.
        private static void Wall(string name, Vector3 position, float turn, Board[] boards, AsoTestStation[] stations)
        {
            GameObject wall = new GameObject(name, typeof(RectTransform));
            RectTransform area = (RectTransform)wall.transform;
            area.pivot = new Vector2(0.5f, 0f);
            area.sizeDelta = new Vector2(boards.Length * BoardPitch, BoardHeight);
            area.SetPositionAndRotation(position, Quaternion.Euler(0f, turn, 0f));
            area.localScale = Vector3.one * 0.001f;
            Canvas canvas = wall.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;
            canvas.vertexColorAlwaysGammaSpace = true;
            wall.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 1f;
            wall.AddComponent<GraphicRaycaster>();
            wall.AddComponent<VRCUiShape>();
            BoxCollider touch = wall.AddComponent<BoxCollider>();
            touch.isTrigger = true;
            touch.size = new Vector3(area.sizeDelta.x, area.sizeDelta.y, 1f);
            touch.center = new Vector3(0f, BoardHeight / 2f, 0f);
            for (int i = 0; i < boards.Length; i++) Draw(area, boards[i], stations[i], i * BoardPitch + (BoardPitch - BoardWidth) / 2f);
        }

        private static void Draw(RectTransform wall, Board board, AsoTestStation station, float x)
        {
            RectTransform area = Part(wall, "Item " + board.Number, x, 0f, BoardWidth, BoardHeight);
            Shape(area.gameObject, Panel, 40f);
            float inner = BoardWidth - 2f * Margin;
            Label(area, "Number", Margin, 50f, 210f, 170f, 130f, true, Accent, board.Number == 0 ? "?" : board.Number.ToString());
            Label(area, "Title", Margin + 220f, 50f, inner - 220f, 170f, 78f, true, Bright, board.Title).enableWordWrapping = true;
            TextMeshProUGUI steps = Label(area, "Steps", Margin, 260f, inner, 720f, 70f, false, Soft, board.Steps);
            steps.enableWordWrapping = true;
            steps.alignment = TextAlignmentOptions.TopLeft;
            steps.paragraphSpacing = 40f;

            float half = (inner - KeyGap) / 2f;
            float top = BoardHeight - Margin - 3f * KeyHeight - 2f * KeyGap;
            for (int i = 0; i < board.Commands.Length; i++)
            {
                Button(area, board.Commands[i].Label, Margin + i % 2 * (half + KeyGap), top + i / 2 * (KeyHeight + KeyGap), half, Key, Bright, station, "_Key" + i);
            }
            float bottom = top + 2f * (KeyHeight + KeyGap);
            if (board.Number == 0)
            {
                station.status = Label(area, "Status", Margin, bottom, inner, KeyHeight, 54f, false, Soft, "");
                return;
            }
            const float mark = 380f;
            Button(area, "Begin", Margin, bottom, mark, Accent, Panel, station, nameof(AsoTestStation._Begin));
            Button(area, "End", Margin + mark + KeyGap, bottom, mark, Accent, Panel, station, nameof(AsoTestStation._End));
            station.status = Label(area, "Status", Margin + 2f * (mark + KeyGap) + 20f, bottom, inner - 2f * (mark + KeyGap) - 20f, KeyHeight, 54f, false, Soft, "");
        }

        private static void Button(RectTransform area, string label, float x, float y, float width, Color32 back, Color32 ink, AsoTestStation station, string call)
        {
            RectTransform key = Part(area, label, x, y, width, KeyHeight);
            Image shape = Shape(key.gameObject, back, 30f);
            shape.raycastTarget = true;
            Label(key, "Label", 20f, 0f, width - 40f, KeyHeight, 56f, true, ink, label).alignment = TextAlignmentOptions.Capline;
            Button button = key.gameObject.AddComponent<Button>();
            button.targetGraphic = shape;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            // Button colours multiply the colour of the image.
            ColorBlock colours = ColorBlock.defaultColorBlock;
            colours.normalColor = new Color(0.86f, 0.86f, 0.86f);
            colours.selectedColor = colours.normalColor;
            colours.highlightedColor = Color.white;
            colours.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            button.colors = colours;
            UdonBehaviour udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(station);
            UnityEventTools.AddStringPersistentListener(button.onClick, udon.SendCustomEvent, call);
            button.onClick.SetPersistentListenerState(0, UnityEventCallState.RuntimeOnly);
        }

        private static RectTransform Part(RectTransform parent, string name, float x, float y, float width, float height)
        {
            RectTransform part = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            part.SetParent(parent, false);
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0f, 1f);
            part.anchoredPosition = new Vector2(x, -y);
            part.sizeDelta = new Vector2(width, height);
            return part;
        }

        private static Image Shape(GameObject target, Color32 colour, float radius)
        {
            Image image = target.AddComponent<Image>();
            image.sprite = AssetDatabase.LoadAllAssetsAtPath(AsoUiAssets.SheetPath).OfType<Sprite>().First(sprite => sprite.name == "round");
            image.type = Image.Type.Sliced;
            // The corners of the shape are 32 units wide.
            image.pixelsPerUnitMultiplier = 32f / radius;
            image.material = AsoAssets.Load<Material>(AsoUiAssets.MaterialPath);
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, float x, float y, float width, float height, float size, bool strong, Color32 colour, string words)
        {
            TextMeshProUGUI text = Part(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = AsoUiAssets.LoadFont("Sans", strong ? "SemiBold" : "Medium");
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAlignmentOptions.CaplineLeft;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            text.text = words;
            return text;
        }
    }
}
