using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Asoyon.Editor;
using NUnit.Framework;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    public class AsoSetupTests
    {
        private static readonly string[] Presets = { "Basic", "With Playlist", "Stream", "Multi-screen", "Mobile-first", "Pickup Screen" };

        private static IEnumerable<string> Prefabs()
        {
            yield return AsoMenuSetup.PrefabPath;
            foreach (string preset in Presets) yield return AsoMenuSetup.Preset(preset);
        }

        private AsoPlayerScene scene;

        [SetUp]
        public void SetUp()
        {
            scene = new AsoPlayerScene();
        }

        [TearDown]
        public void TearDown()
        {
            scene.Dispose();
        }

        [Test]
        public void OneCommandGivesAPlayerThatBakes([ValueSource(nameof(Prefabs))] string path)
        {
            GameObject player = scene.Add(path).gameObject;
            Assert.AreEqual(1, AsoSceneProcessor.InScene<AsoLoadScheduler>(scene.Scene).Count);
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabInstance(player));
            scene.Bake();
            AsoPlayer baked = AsoPlayerScene.Of<AsoPlayer>(player);
            Assert.IsNotNull(baked.scheduler);
            Assert.IsNotEmpty(baked.output.screenRenderers);
        }

        [Test]
        public void ThePanelsStandClearOfTheScreens([ValueSource(nameof(Prefabs))] string path)
        {
            GameObject player = scene.Add(path).gameObject;
            Dictionary<string, Rect> front = new Dictionary<string, Rect>();
            foreach (AsoScreen screen in player.GetComponentsInChildren<AsoScreen>(true)) front.Add(screen.name, Front(player, screen.transform, new Rect(-0.5f, -0.5f, 1f, 1f)));
            foreach (string name in new[] { "Side Panel", "Debug Panel" })
            {
                RectTransform panel = player.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == name);
                front.Add(name, Front(player, panel, panel.rect));
            }
            foreach (KeyValuePair<string, Rect> a in front)
            {
                foreach (KeyValuePair<string, Rect> b in front)
                {
                    if (a.Key != b.Key) Assert.IsFalse(a.Value.Overlaps(b.Value), a.Key + " " + a.Value + " is over " + b.Key + " " + b.Value);
                }
            }
        }

        [Test]
        public void NoOverrideIsLeftOfARebuiltPart([ValueSource(nameof(Prefabs))] string path)
        {
            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (Transform part in player.GetComponentsInChildren<Transform>(true).Where(item => PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject)))
            {
                PropertyModification[] changes = PrefabUtility.GetPropertyModifications(part.gameObject);
                Assert.AreEqual(0, changes.Count(change => change.target == null), part.name);
            }
        }

        private static Rect Front(GameObject player, Transform part, Rect area)
        {
            Vector3 a = player.transform.InverseTransformPoint(part.TransformPoint(area.min)), b = player.transform.InverseTransformPoint(part.TransformPoint(area.max));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        [Test]
        public void TheSchedulerIsSharedAndASecondPlayerGetsItsOwnTextures()
        {
            AsoConfig first = scene.Add(), second = scene.Add();
            Assert.AreEqual(1, AsoSceneProcessor.InScene<AsoLoadScheduler>(scene.Scene).Count);
            Assert.AreNotEqual(first.name, second.name);
            Assert.IsTrue(first.publishGlobals);
            Assert.IsFalse(second.publishGlobals, "one player at a time sets the shader globals");
            Assert.IsTrue(AsoPlayerTextures.IsPackaged(first.outputTexture));
            Assert.IsFalse(AsoPlayerTextures.IsPackaged(second.outputTexture));
            Assert.IsFalse(AsoPlayerTextures.Shared(second));
            UdonBehaviour udon = AsoSceneProcessor.InScene<UdonBehaviour>(scene.Scene).Single(item => item.name == AsoMenuSetup.SchedulerName);
            Assert.IsNotNull(udon.programSource);
        }

        [Test]
        public void UndoTakesTheWholePlayerAway()
        {
            scene.Add();
            Undo.PerformUndo();
            Assert.IsEmpty(AsoSceneProcessor.InScene<AsoConfig>(scene.Scene));
            Assert.IsEmpty(AsoSceneProcessor.InScene<AsoLoadScheduler>(scene.Scene));
        }

        [Test]
        public void PrefabsHaveNoMissingReference([ValueSource(nameof(Prefabs))] string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            foreach (Component component in prefab.GetComponentsInChildren<Component>(true))
            {
                Assert.IsNotNull(component, "missing script in " + path);
                SerializedProperty property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Assert.IsFalse(property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0, component.name + " " + component.GetType().Name + "." + property.propertyPath);
                }
            }
            foreach (UdonSharpBehaviour behaviour in prefab.GetComponentsInChildren<UdonSharpBehaviour>(true)) Assert.IsNotNull(UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour), behaviour.GetType().Name);
        }

        [Test]
        public void PresetsAreVariantsOfThePlayer()
        {
            GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(AsoMenuSetup.PrefabPath);
            foreach (string preset in Presets)
            {
                GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(AsoMenuSetup.Preset(preset));
                Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(variant), preset);
                Assert.AreSame(player, PrefabUtility.GetCorrespondingObjectFromSource(variant), preset);
            }
        }

        [Test]
        public void EachPresetIsWhatItsNameSays()
        {
            AsoConfig playlist = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            Assert.AreEqual(AsoAutoplay.Playlist, playlist.autoplay);
            Assert.AreEqual(3, playlist.autoplayPlaylist.entries.Select(entry => entry.url.Get()).Distinct().Count(url => url.StartsWith("https://")));
            Assert.AreEqual(AsoBackendChoice.AVPro, scene.Add(AsoMenuSetup.Preset("Stream")).defaultBackend);
            Assert.AreEqual(3, scene.Add(AsoMenuSetup.Preset("Multi-screen")).GetComponentsInChildren<AsoScreen>().Length);
            Assert.AreEqual(480, scene.Add(AsoMenuSetup.Preset("Mobile-first")).defaultMaxResolutionMobile);
            GameObject screen = scene.Add(AsoMenuSetup.Preset("Pickup Screen")).GetComponentInChildren<AsoScreen>().gameObject;
            Assert.IsNotNull(screen.GetComponent<VRCPickup>());
            Assert.IsNotNull(screen.GetComponent<VRCObjectSync>());
        }

        [TestCase("Controls", "Screen/Controls Anchor")]
        [TestCase("Audio", "Screen")]
        public void ThePartsOfAPickupScreenHangOnTheScreen(string part, string leader)
        {
            Transform player = scene.Add(AsoMenuSetup.Preset("Pickup Screen")).transform;
            Transform follower = player.Find(part), source = player.Find(leader);
            ParentConstraint constraint = follower.GetComponent<ParentConstraint>();
            Assert.IsNotNull(constraint);
            Assert.IsTrue(constraint.constraintActive);
            Assert.AreEqual(1, constraint.sourceCount);
            Assert.AreSame(source, constraint.GetSource(0).sourceTransform);
            Assert.AreEqual(1f, constraint.GetSource(0).weight);
            Assert.AreEqual(Vector3.zero, constraint.GetTranslationOffset(0));
            Assert.AreEqual(Vector3.zero, constraint.GetRotationOffset(0));
            Assert.AreEqual(0f, Vector3.Distance(source.position, follower.position), 0.0001f, "nothing jumps when the world starts");
        }

        [TestCase(typeof(AsoPlayer), "Player")]
        [TestCase(typeof(AsoQueueStore), "Queue Store")]
        [TestCase(typeof(AsoHistoryStore), "History Store")]
        [TestCase(typeof(AsoBackendUnity), "Backend Unity")]
        [TestCase(typeof(AsoBackendAVPro), "Backend AVPro")]
        [TestCase(typeof(AsoLoadScheduler), "Load Scheduler")]
        [TestCase(typeof(AsoOutput), "Output")]
        [TestCase(typeof(AsoAudio), "Audio")]
        [TestCase(typeof(AsoContent), "Content")]
        [TestCase(typeof(AsoTitles), "Titles")]
        [TestCase(typeof(AsoSubtitles), "Subtitles")]
        [TestCase(typeof(AsoPrefs), "Prefs")]
        [TestCase(typeof(AsoStrings), "Strings")]
        [TestCase(typeof(AsoDiagnostics), "Diagnostics")]
        [TestCase(typeof(AsoUI), "UI")]
        [TestCase(typeof(AsoUIRow), "UI Row")]
        [TestCase(typeof(AsoShortcuts), "Shortcuts")]
        [TestCase(typeof(AsoOverlay), "Overlay")]
        public void TheInspectorNamesThePart(Type part, string title)
        {
            Assert.AreEqual(title, AsoInternalEditor.TitleOf(part));
        }

        [Test]
        public void TheBarIsAsWideAsTheScreenAboveIt([ValueSource(nameof(Presets))] string preset)
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset(preset));
            Bounds screen = config.transform.Find("Screen").GetComponent<Renderer>().bounds;
            Vector3[] corners = new Vector3[4];
            ((RectTransform)config.transform.Find("Controls/Desktop/Bar")).GetWorldCorners(corners);
            Assert.AreEqual(screen.min.x, corners.Min(corner => corner.x), 0.001f);
            Assert.AreEqual(screen.max.x, corners.Max(corner => corner.x), 0.001f);
            float gap = screen.min.y - corners.Max(corner => corner.y);
            Assert.That(gap, Is.InRange(0f, 0.04f), "right under it");
        }

        [Test]
        public void TheOutputTextureFollowsTheScreenAndThePackageKeepsItsOwn()
        {
            AsoConfig config = scene.Add();
            CustomRenderTexture packaged = config.outputTexture;
            Vector2Int before = new Vector2Int(packaged.width, packaged.height);
            Assert.IsTrue(AsoPlayerTextures.Matches(config), "the prefab is right as it comes");

            config.outputAspect = AsoOutputAspect.Custom;
            config.outputAspectCustom = 2f;
            config.outputMipmaps = AsoMipmaps.On;
            Assert.IsFalse(AsoPlayerTextures.Matches(config));
            AsoPlayerTextures.Apply(config);
            Assert.IsTrue(AsoPlayerTextures.Matches(config));
            Assert.AreNotSame(packaged, config.outputTexture);
            Assert.AreNotSame(packaged.material, config.outputTexture.material);
            Assert.AreEqual(new Vector2Int(2160, 1080), new Vector2Int(config.outputTexture.width, config.outputTexture.height));
            Assert.IsTrue(config.outputTexture.useMipMap);
            Assert.AreEqual(before, new Vector2Int(packaged.width, packaged.height));
            Assert.IsFalse(packaged.useMipMap);

            config.outputAspectCustom = 8f;
            Assert.AreEqual(new Vector2Int(4096, 512), AsoPlayerTextures.WantedSize(config));
            CustomRenderTexture own = config.outputTexture;
            AsoPlayerTextures.Apply(config);
            Assert.AreSame(own, config.outputTexture, "its own copy is changed in place");
        }

        // Unity fills an existing VRCUrl in place, so fields that start as the shared VRCUrl.Empty would all hold the last link read.
        [Test]
        public void EachLinkIsReadIntoItsOwnField()
        {
            AsoConfig config = scene.Add();
            config.defaultUrl = new VRCUrl("https://a.example/1");
            AsoPlaylist list = AsoConfigEditor.AddPlaylist(config);
            list.entries = new[]
            {
                new AsoPlaylistEntry
                {
                    url = new VRCUrl("https://a.example/2"),
                    variants = new[] { new AsoPlaylistVariant { url = new VRCUrl("https://a.example/3") } },
                    subtitles = new[] { new AsoPlaylistSubtitle { url = new VRCUrl("https://a.example/4") } },
                },
                new AsoPlaylistEntry { url = new VRCUrl("https://a.example/5"), urlMobile = new VRCUrl("https://a.example/6") },
            };
            AsoConfig copy = UnityEngine.Object.Instantiate(config);
            AsoPlaylistEntry[] entries = copy.GetComponentInChildren<AsoPlaylist>().entries;
            VRCUrl[] links =
            {
                copy.defaultUrl, copy.defaultUrlMobile, entries[0].url, entries[0].urlMobile, entries[0].variants[0].url, entries[0].subtitles[0].url,
                entries[1].url, entries[1].urlMobile,
            };
            string[] expected = { "1", "", "2", "", "3", "4", "5", "6" };
            CollectionAssert.AreEqual(expected.Select(number => number.Length > 0 ? "https://a.example/" + number : ""), AsoPlayerScene.Text(links));
            Assert.AreEqual("", VRCUrl.Empty.Get());
        }

        [Test]
        public void SeveralSelectedObjectsGetOnePlayer()
        {
            GameObject[] selected = { new GameObject("One"), new GameObject("Two"), new GameObject("Three") };
            Selection.objects = selected;
            MethodInfo command = typeof(AsoMenuSetup).GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(string), typeof(MenuCommand) }, null);
            foreach (GameObject context in selected) command.Invoke(null, new object[] { AsoMenuSetup.PrefabPath, new MenuCommand(context) });
            Assert.AreEqual(1, AsoSceneProcessor.InScene<AsoConfig>(scene.Scene).Count);
        }

        [Test]
        public void APrefabOpenForEditingGetsThePlayerInsideItsRoot()
        {
            string path = Saved(new GameObject("Room"), "Room");
            PrefabStage stage = PrefabStageUtility.OpenPrefab(path);
            try
            {
                AsoConfig config = scene.Add();
                Assert.AreSame(stage.prefabContentsRoot.transform, config.transform.parent);
                Assert.AreEqual(1, stage.scene.rootCount, "a scheduler next to the root would be lost");
            }
            finally
            {
                stage.ClearDirtiness();
                StageUtility.GoToMainStage();
            }
        }

        private static string Saved(GameObject root, string name)
        {
            if (!AssetDatabase.IsValidFolder(AsoPlayerTextures.DataFolder)) AssetDatabase.CreateFolder("Assets", "AsoyonData");
            string path = AsoPlayerTextures.DataFolder + "/" + name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return path;
        }

        [Test]
        public void APartTakesThePlaceOfItsStandIn()
        {
            GameObject part = new GameObject("Part");
            new GameObject("Bar").transform.SetParent(part.transform);
            string path = Saved(part, "Part");
            GameObject root = new GameObject("Root");
            foreach (string name in new[] { "First", "Controls", "Last" }) new GameObject(name).transform.SetParent(root.transform);

            Transform nested = AsoPrefabBuilder.Nest(root.transform, "Controls", path);
            Assert.AreEqual(3, root.transform.childCount);
            Assert.AreSame(nested, root.transform.GetChild(1));
            Assert.AreEqual("Controls", nested.name);
            Assert.IsNotNull(nested.Find("Bar"));
            Assert.AreSame(nested, AsoPrefabBuilder.Nest(root.transform, "Controls", path), "a second run keeps it");

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Absent.prefab does not exist"));
            Assert.AreSame(nested, AsoPrefabBuilder.Nest(root.transform, "Controls", "Assets/Absent.prefab"));
        }

        [Test]
        public void HandlesPlacedByTheLayoutAreNotSavedAsOverrides()
        {
            GameObject part = new GameObject("Part", typeof(RectTransform));
            RectTransform handle = new GameObject("Handle", typeof(RectTransform)).GetComponent<RectTransform>();
            handle.SetParent(part.transform, false);
            GameObject root = new GameObject("Root");
            Transform nested = AsoPrefabBuilder.Nest(root.transform, "Part", Saved(part, "Part"));
            ((RectTransform)nested.Find("Handle")).anchorMax = new Vector2(0.25f, 0f);
            nested.Find("Handle").localScale = Vector3.one * 2f;
            foreach (Transform item in nested.GetComponentsInChildren<Transform>()) PrefabUtility.RecordPrefabInstancePropertyModifications(item);

            AsoPrefabBuilder.DropLayout(root);
            string[] left = PrefabUtility.GetPropertyModifications(nested.gameObject).Where(change => change.target.name == "Handle").Select(change => change.propertyPath).ToArray();
            CollectionAssert.DoesNotContain(left, "m_AnchorMax.x");
            CollectionAssert.Contains(left, "m_LocalScale.x");
        }

        [Test]
        public void SubtitlesAreLaidOverEveryPictureInItsSize()
        {
            GameObject part = new GameObject("Lines", typeof(Canvas));
            part.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            part.transform.localScale = Vector3.one * 0.01f;
            string path = Saved(part, "Lines");
            AsoConfig config = scene.Add();
            Transform controls = new GameObject("Controls").transform;
            UnityEngine.Object.DestroyImmediate(config.transform.Find("Controls").gameObject);
            controls.SetParent(config.transform);
            Transform view = new GameObject("Overlay").transform;
            view.SetParent(controls);
            Transform holder = new GameObject("Subtitles").transform;
            holder.SetParent(view, false);

            AsoPrefabBuilder.Overlays(config.gameObject, path);
            AsoPrefabBuilder.Overlays(config.gameObject, path);
            Transform screen = config.GetComponentInChildren<AsoScreen>().transform.Find(AsoBakeText.OverlayName);
            Assert.AreEqual(0.01f, screen.lossyScale.x, 1e-5f);
            Assert.AreEqual(1, holder.childCount);
            Assert.AreEqual(0.01f / 1.8f, holder.GetChild(0).localScale.y, 1e-6f, "a picture one unit high");
        }

        [Test]
        public void TheSubtitlesLieOnTheSideOfTheMeshThatShowsThePicture([Values(PrimitiveType.Quad, PrimitiveType.Cube, PrimitiveType.Plane)] PrimitiveType type)
        {
            GameObject wall = GameObject.CreatePrimitive(type);
            Vector3 scale = type == PrimitiveType.Plane ? new Vector3(0.64f, 1f, 0.36f) : new Vector3(6.4f, 3.6f, 0.4f);
            wall.transform.localScale = scale;
            wall.transform.rotation = Quaternion.Euler(20f, 40f, 0f);
            AsoScreen screen = wall.AddComponent<AsoScreen>();
            Assert.AreEqual(16f / 9f, AsoScreenShape.Aspect(screen), 0.001f);

            Transform overlay = new GameObject("Overlay").transform;
            overlay.SetParent(wall.transform, false);
            AsoScreenEditor.FitOverlay(screen, overlay);
            // The overlay is made for a screen of 3.2 x 1.8 m, so it is twice as large here.
            Assert.AreEqual(2f, overlay.TransformVector(Vector3.right).magnitude, 0.001f);
            Assert.AreEqual(2f, overlay.TransformVector(Vector3.up).magnitude, 0.001f);
            Vector3 toViewer = type == PrimitiveType.Plane ? wall.transform.up : -wall.transform.forward;
            float depth = type == PrimitiveType.Cube ? 0.2f : 0f;
            Assert.AreEqual(depth + 0.005f, Vector3.Dot(overlay.position - wall.transform.position, toViewer), 0.001f);
            Assert.AreEqual(1f, Vector3.Dot(-overlay.forward, toViewer), 0.001f);
        }

        [Test]
        public void ThePreviewLeavesTheSceneUnchanged()
        {
            const string path = "Assets/AsoSetupTests.unity";
            try
            {
                AsoConfig config = scene.Add();
                GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
                AsoConfigEditor.AddScreen(config, wall.GetComponent<Renderer>());
                Assert.IsTrue(EditorSceneManager.SaveScene(scene.Scene, path));
                Dictionary<string, string> values = AsoBakePreview.Of(config.GetComponentInChildren<AsoPlayer>(true)).ToDictionary(pair => pair.Key, pair => pair.Value);
                StringAssert.Contains(AsoMenuSetup.SchedulerName, values["scheduler"]);
                Assert.IsFalse(EditorSceneManager.GetActiveScene().isDirty);
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test]
        public void ThePreviewShowsBakedValuesAndLeavesThePlayerAlone()
        {
            AsoConfig config = scene.Add();
            config.queueCap = 13;
            AsoPlayer player = config.GetComponentInChildren<AsoPlayer>(true);
            int objects = scene.Scene.rootCount;
            Dictionary<string, string> values = AsoBakePreview.Of(player).ToDictionary(pair => pair.Key, pair => pair.Value);
            StringAssert.Contains("AsoOutput", values["output"]);
            StringAssert.StartsWith(Asoyon.Core.AsoK.CI_COUNT + ": ", values["cfgI"]);
            Assert.IsNull(player.output);
            Assert.IsNotNull(config);
            Assert.AreEqual(objects, scene.Scene.rootCount);
        }

        [Test]
        public void HostsOfThePackageAreUpToDate()
        {
            string built = AsoTrustedHostGenerator.Build(File.ReadAllText(AsoTrustedHostGenerator.SourcePath));
            Assert.AreEqual(built, File.ReadAllText(AsoTrustedHosts.DataPath).Replace("\r\n", "\n"));
        }

        [TestCase("no bar")]
        [TestCase("Site | https://a.example")]
        [TestCase("Site | a.example/path")]
        [TestCase("Site | a.example, A.example")]
        public void AWrongHostStopsTheGenerator(string source)
        {
            Assert.Throws<FormatException>(() => AsoTrustedHostGenerator.Build(source));
        }

        [TestCase("youtube.com", true, "youtube.com")]
        [TestCase("*.youtube.com", true, null)]
        [TestCase(" YouTube.com ", true, "youtube.com")]
        [TestCase("https://www.youtube.com/watch?v=1", false, "www.youtube.com")]
        [TestCase("a.example/x", false, "a.example")]
        [TestCase("", false, null)]
        [TestCase(null, false, null)]
        public void DomainRulesAreCheckedLikeTheFilterReadsThem(string rule, bool valid, string suggestion)
        {
            Assert.AreEqual(valid, AsoDomainRule.IsValid(rule));
            if (suggestion != null) Assert.AreEqual(suggestion, AsoDomainRule.Suggest(rule));
        }
    }
}
