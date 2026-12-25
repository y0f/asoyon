using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Asoyon.Core;
using Asoyon.Editor;
using Asoyon.Tests.Sim;
using NUnit.Framework;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    public class AsoBakeTests
    {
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

        private AsoPlayer Bake(AsoConfig config, bool mobile = false)
        {
            GameObject player = config.gameObject;
            scene.Bake(mobile);
            return AsoPlayerScene.Of<AsoPlayer>(player);
        }

        private static string Snake(string camel)
        {
            return string.Concat(camel.Select(c => char.IsUpper(c) ? "_" + c : c.ToString())).ToUpperInvariant();
        }

        private static int Constant(string name)
        {
            FieldInfo field = typeof(AsoK).GetField(name);
            return field == null ? -1 : (int)field.GetRawConstantValue();
        }

        [Test]
        public void TheDefaultsAreTheConstantsOfTheKernel()
        {
            AsoPlayer player = Bake(scene.Add());
            CollectionAssert.AreEqual(SimBag.DefaultCfgD(), player.cfgD);
            int[] expected = SimBag.DefaultCfgI();
            expected[AsoK.CI_AUTOPLAY_LIST] = -1;
            expected[AsoK.CI_LOCK_TIER] = AsoK.TIER_MASTER;
            expected[AsoK.CI_GRANT_TIER] = AsoK.TIER_MASTER;
            expected[AsoK.CI_ROLL_CALL_TIER] = AsoK.TIER_MASTER;
            CollectionAssert.AreEqual(expected, player.cfgI);
        }

        [Test]
        public void EveryTimingConstantReachesItsOwnSlot()
        {
            AsoConfig config = scene.Add();
            FieldInfo[] fields = typeof(AsoTiming).GetFields();
            Assert.AreEqual(AsoK.CD_VIEWER_WAIT + 4, fields.Length, "all constants");
            for (int i = 0; i < fields.Length; i++) fields[i].SetValue(config.timing, fields[i].FieldType == typeof(int) ? (object)(1000 + i) : 1000.5 + i);
            AsoPlayer player = Bake(config);
            for (int i = 0; i < fields.Length; i++)
            {
                string name = Snake(fields[i].Name);
                if (fields[i].FieldType == typeof(int)) Assert.AreEqual(1000 + i, player.cfgI[Constant("CI_" + name)], name);
                else Assert.AreEqual(1000.5 + i, player.cfgD[Constant("CD_" + name)], name);
            }
        }

        [Test]
        public void EveryPlaybackAndPermissionSettingReachesThePlayer()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoPlaylist second = AsoConfigEditor.AddPlaylist(config);
            config.defaultUrl = new VRCUrl("https://a.example/1.mp4");
            config.defaultUrlMobile = new VRCUrl("https://a.example/2.mp4");
            config.autoplay = AsoAutoplay.Playlist;
            config.autoplayPlaylist = second;
            config.defaultRepeat = AsoRepeat.One;
            config.defaultShuffle = true;
            config.defaultBackend = AsoBackendChoice.AVPro;
            config.preferUnityForFiles = false;
            config.defaultLocked = true;
            config.lockTier = AsoTier.Granted;
            config.masterCounts = false;
            config.instanceOwnerCounts = false;
            config.allowlistNames = new[] { " Mio ", "", null, "Ren", "Mio" };
            config.grantTier = AsoTier.Allowlist;
            config.domainFilterMode = AsoDomainFilter.BlockList;
            config.domainList = new[] { "*.b.example", " " };
            config.lockedAllowsEnqueue = true;
            config.queueRemoveOnLeave = true;
            config.transferRule = AsoTransferRule.Strict;
            config.rollCallTier = AsoTier.InstanceOwner;
            config.maxUrlLength = 700;
            config.maxSubtitleUrlLength = 100;
            config.queueCap = 11;
            config.historyCap = 12;
            config.queueByteBudget = 3000;
            config.historyByteBudget = 1500;
            config.queuePerPlayerLimit = 3;
            config.speedMin = 0.3f;
            config.speedMax = 1.7f;
            config.nearRadius = 12.1f;
            config.viewerWait = 2.6f;

            AsoPlayer player = Bake(config);
            Assert.AreEqual("https://a.example/1.mp4", player.defaultUrl.Get());
            Assert.AreEqual("https://a.example/2.mp4", player.defaultUrlMobile.Get());
            Dictionary<int, int> expected = new Dictionary<int, int>
            {
                { AsoK.CI_AUTOPLAY, 2 }, { AsoK.CI_AUTOPLAY_LIST, 1 }, { AsoK.CI_DEFAULT_REPEAT, AsoK.REPEAT_ONE }, { AsoK.CI_DEFAULT_SHUFFLE, 1 },
                { AsoK.CI_DEFAULT_BACKEND, AsoK.BACKEND_AVPRO }, { AsoK.CI_PREFER_UNITY_FILES, 0 }, { AsoK.CI_DEFAULT_LOCKED, 1 },
                { AsoK.CI_LOCK_TIER, AsoK.TIER_GRANTED }, { AsoK.CI_MASTER_COUNTS, 0 }, { AsoK.CI_INSTANCE_OWNER_COUNTS, 0 },
                { AsoK.CI_GRANT_TIER, AsoK.TIER_ALLOWLIST }, { AsoK.CI_DOMAIN_MODE, AsoHost.MODE_BLOCK }, { AsoK.CI_MAX_URL, 700 },
                { AsoK.CI_MAX_SUB_URL, 100 }, { AsoK.CI_QUEUE_CAP, 11 }, { AsoK.CI_HISTORY_CAP, 12 }, { AsoK.CI_QUEUE_BYTES, 3000 },
                { AsoK.CI_HISTORY_BYTES, 1500 }, { AsoK.CI_QUEUE_PER_PLAYER, 3 }, { AsoK.CI_ROLL_CALL_TIER, AsoK.TIER_INSTANCE_OWNER },
                { AsoK.CI_LOCKED_ALLOWS_ENQUEUE, 1 }, { AsoK.CI_QUEUE_REMOVE_ON_LEAVE, 1 }, { AsoK.CI_TRANSFER_RULE, AsoK.TRANSFER_STRICT },
            };
            foreach (KeyValuePair<int, int> entry in expected) Assert.AreEqual(entry.Value, player.cfgI[entry.Key], "cfgI " + entry.Key);
            Assert.AreEqual(AsoK.CI_COUNT, expected.Count + 4, "the other four are timing constants");
            Assert.AreEqual(0.3, player.cfgD[AsoK.CD_SPEED_MIN]);
            Assert.AreEqual(1.7, player.cfgD[AsoK.CD_SPEED_MAX]);
            Assert.AreEqual(12.1, player.cfgD[AsoK.CD_NEAR_RADIUS]);
            Assert.AreEqual(2.6, player.cfgD[AsoK.CD_VIEWER_WAIT]);
            CollectionAssert.AreEqual(new[] { "Mio", "Ren" }, player.cfgAllowNames);
            CollectionAssert.AreEqual(new[] { "*.b.example" }, player.cfgDomains);
            Assert.IsTrue(AsoHost.InList("www.youtube.com", player.cfgTrustedHosts));
            Assert.IsFalse(AsoHost.InList("evil-youtube.com", player.cfgTrustedHosts));
        }

        private static object[] PermissionBag(int[] cfgI, int[] tiers, bool locked)
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            int[] state = new int[512];
            state[AsoK.I_FLAGS] = locked ? AsoK.F_LOCKED : 0;
            bag[AsoK.BAG_I] = state;
            bag[AsoK.BAG_CFG_I] = cfgI;
            bag[AsoK.BAG_CFG_TIERS] = tiers;
            return bag;
        }

        [Test]
        public void TheTierTableAnswersLikeTheRuntimeDefaults([Values] AsoTier lockTier, [Values] AsoTier grantTier, [Values] bool enqueue)
        {
            AsoConfig config = scene.Add();
            config.lockTier = lockTier;
            config.grantTier = grantTier;
            config.lockedAllowsEnqueue = enqueue;
            // An asset saved before an action was added has a shorter row.
            config.actionTiersLocked = new AsoActionTier[0];
            AsoPlayer player = Bake(config);
            Assert.AreEqual(2 * AsoK.ACT_COUNT, player.cfgTiers.Length);
            foreach (bool locked in new[] { false, true })
            {
                for (int action = 0; action < AsoK.ACT_COUNT; action++)
                {
                    for (int tier = 0; tier <= AsoK.TIER_ALLOWLIST; tier++)
                    {
                        int byRule = AsoPerm.Check(PermissionBag(player.cfgI, null, locked), action, tier, false);
                        int byTable = AsoPerm.Check(PermissionBag(player.cfgI, player.cfgTiers, locked), action, tier, false);
                        Assert.AreEqual(byRule, byTable, "action " + action + " tier " + tier + " locked " + locked);
                    }
                }
            }
        }

        [Test]
        public void AChangedCellDecidesTheAction()
        {
            AsoConfig config = scene.Add();
            config.actionTiersUnlocked[AsoK.ACT_SEEK] = AsoActionTier.InstanceOwner;
            config.actionTiersLocked[AsoK.ACT_PAUSE] = AsoActionTier.Everyone;
            AsoPlayer player = Bake(config);
            Assert.AreEqual(AsoK.RES_PERMISSION, AsoPerm.Check(PermissionBag(player.cfgI, player.cfgTiers, false), AsoK.ACT_SEEK, AsoK.TIER_MASTER, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(PermissionBag(player.cfgI, player.cfgTiers, false), AsoK.ACT_SEEK, AsoK.TIER_INSTANCE_OWNER, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(PermissionBag(player.cfgI, player.cfgTiers, true), AsoK.ACT_PAUSE, AsoK.TIER_EVERYONE, false));
        }

        [Test]
        public void AGrantCellBelowTheLockKeepsGrantsOutOfTheLock()
        {
            AsoConfig config = scene.Add();
            config.actionTiersUnlocked[AsoK.ACT_GRANT] = AsoActionTier.Everyone;
            AsoPlayer player = Bake(config);
            Assert.AreEqual(AsoK.RES_LOCKED, AsoPerm.Check(PermissionBag(player.cfgI, player.cfgTiers, true), AsoK.ACT_SEEK, AsoK.TIER_GRANTED, false));
            Assert.AreEqual(AsoK.RES_OK, AsoPerm.Check(PermissionBag(player.cfgI, player.cfgTiers, true), AsoK.ACT_SEEK, AsoK.TIER_MASTER, false));
            Assert.AreEqual(AsoK.TIER_EVERYONE, player.cfgTiers[AsoK.ACT_GRANT]);
            Assert.AreEqual(AsoK.TIER_MASTER, player.cfgTiers[AsoK.ACT_COUNT + AsoK.ACT_GRANT]);
        }

        [Test]
        public void EveryBehaviourKnowsItsNeighbours()
        {
            AsoConfig config = scene.Add();
            GameObject root = config.gameObject;
            AsoPlayer player = Bake(config);
            AsoUI panel = AsoPlayerScene.Of<AsoUI>(root);
            Assert.AreSame(AsoPlayerScene.Of<AsoQueueStore>(root), player.queueStore);
            Assert.AreSame(AsoPlayerScene.Of<AsoHistoryStore>(root), player.historyStore);
            Assert.AreSame(AsoPlayerScene.Of<AsoOutput>(root), player.output);
            Assert.AreSame(AsoPlayerScene.Of<AsoAudio>(root), player.audioOut);
            Assert.AreSame(AsoPlayerScene.Of<AsoContent>(root), player.content);
            Assert.AreSame(AsoPlayerScene.Of<AsoTitles>(root), player.titles);
            Assert.AreSame(AsoPlayerScene.Of<AsoSubtitles>(root), player.subtitles);
            Assert.AreSame(AsoPlayerScene.Of<AsoPrefs>(root), player.prefs);
            Assert.AreSame(AsoPlayerScene.Of<AsoDiagnostics>(root), player.diagnostics);
            Assert.AreSame(Object.FindObjectOfType<AsoLoadScheduler>(), player.scheduler);
            Assert.IsNotNull(player.scheduler);
            CollectionAssert.AreEqual(new[] { AsoK.BACKEND_UNITY, AsoK.BACKEND_AVPRO }, player.backends.Select(backend => backend.kind));
            CollectionAssert.Contains(player.listeners, panel);

            AsoStrings strings = AsoPlayerScene.Of<AsoStrings>(root);
            Assert.AreSame(player.prefs, strings.prefs);
            AsoUI[] panels = root.GetComponentsInChildren<AsoUI>(true);
            CollectionAssert.Contains(panels, panel);
            CollectionAssert.AreEquivalent(panels.Concat(new UdonSharpBehaviour[] { player.subtitles, player.diagnostics }), strings.subscribers);
            CollectionAssert.AreEqual(new UdonSharpBehaviour[] { strings, player, player.subtitles, player.diagnostics }.Concat(panels), player.prefs.subscribers);
        }

        // Finds the fields by reflection, so a reference added later is covered too.
        [Test]
        public void EveryReferenceToANeighbourIsFilled()
        {
            AsoConfig config = scene.Add();
            GameObject root = config.gameObject;
            Bake(config);
            UdonSharpBehaviour[] all = root.GetComponentsInChildren<UdonSharpBehaviour>(true);
            Type[] single = { typeof(AsoPlayer), typeof(AsoQueueStore), typeof(AsoHistoryStore), typeof(AsoOutput), typeof(AsoAudio), typeof(AsoContent), typeof(AsoTitles), typeof(AsoSubtitles), typeof(AsoPrefs), typeof(AsoStrings), typeof(AsoDiagnostics) };
            foreach (UdonSharpBehaviour behaviour in all)
            {
                foreach (FieldInfo field in behaviour.GetType().GetFields().Where(field => single.Contains(field.FieldType)))
                {
                    Assert.AreSame(all.Single(other => other.GetType() == field.FieldType), field.GetValue(behaviour), behaviour.GetType().Name + "." + field.Name);
                }
            }
        }

        [Test]
        public void WhatLiesInAPanelFollowsThePlayerOfThatPanel()
        {
            scene.Add();
            AsoPlayer second = scene.Add().GetComponentInChildren<AsoPlayer>(true);
            AsoUI panel = new GameObject("Wall panel").AddUdonSharpComponent<AsoUI>();
            panel.player = second;
            AsoShortcuts shortcuts = Under(panel, "Shortcuts").AddUdonSharpComponent<AsoShortcuts>();
            AsoOverlay overlay = Under(panel, "Overlay").AddUdonSharpComponent<AsoOverlay>();
            TMP_Text label = Under(panel, "Label").AddComponent<TextMeshProUGUI>();
            label.gameObject.AddComponent<AsoLocalizedText>().key = AsoStr.Keys.First(k => k != null);
            scene.Bake();
            Assert.AreSame(second, shortcuts.player);
            Assert.AreSame(second, overlay.player);
            CollectionAssert.AreEqual(new[] { label }, panel.locTargets);
        }

        [Test]
        public void AnAreaGetsTheOnlyPlayer()
        {
            AsoPlayer player = scene.Add().GetComponentInChildren<AsoPlayer>(true);
            AsoArea area = new GameObject("Room", typeof(BoxCollider)).AddUdonSharpComponent<AsoArea>();
            scene.Bake();
            Assert.AreSame(player, area.player);
        }

        private static GameObject Under(Component parent, string name)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        [Test]
        public void ASceneWithoutASchedulerIsReported()
        {
            AsoConfig config = scene.Add();
            Object.DestroyImmediate(Object.FindObjectOfType<AsoLoadScheduler>().gameObject);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("ASO0005"));
            Assert.IsNull(Bake(config).scheduler);
        }

        [Test]
        public void ExtensionListsHoldEachBehaviourOnce()
        {
            AsoConfig config = scene.Add();
            AsoUI outside = new GameObject("Wall panel").AddUdonSharpComponent<AsoUI>();
            AsoUI[] own = config.GetComponentsInChildren<AsoUI>(true);
            config.listeners = new AsoListener[] { null, outside, own[0] };
            AsoPlayer player = Bake(config);
            CollectionAssert.AreEquivalent(own.Append(outside), player.listeners);
            Assert.AreSame(player, outside.player);
            Assert.IsEmpty(player.hooks);
            Assert.IsEmpty(player.urlFilters);
        }

        [Test]
        public void BackendSettingsFollowThePlatform([Values] bool mobile)
        {
            AsoConfig config = scene.Add();
            config.defaultMaxResolution = 1440;
            config.defaultMaxResolutionMobile = 480;
            config.defaultLowLatency = true;
            GameObject root = config.gameObject;
            AsoPlayer player = Bake(config, mobile);
            int resolution = mobile ? 480 : 1440;
            AsoBackendUnity unity = (AsoBackendUnity)player.backends[0];
            AsoBackendAVPro avpro = (AsoBackendAVPro)player.backends[1];
            Assert.AreEqual(resolution, unity.defaultMaxResolution);
            Assert.AreEqual(resolution, avpro.defaultMaxResolution);
            Assert.IsTrue(unity.defaultLowLatency && avpro.defaultLowLatency);

            SerializedObject video = new SerializedObject(unity.videoPlayer);
            Assert.AreEqual("MaterialOverride", video.FindProperty("renderMode").enumNames[video.FindProperty("renderMode").enumValueIndex]);
            Assert.AreSame(unity.captureRenderer, video.FindProperty("targetMaterialRenderer").objectReferenceValue);
            Assert.AreEqual("_MainTex", video.FindProperty("targetMaterialProperty").stringValue);
            Assert.AreEqual(resolution, video.FindProperty("maximumResolution").intValue);
            Assert.AreEqual(1, video.FindProperty("targetAudioSources").arraySize);
            Assert.AreEqual("Center", video.FindProperty("targetAudioSources").GetArrayElementAtIndex(0).objectReferenceValue.name);

            SerializedObject frame = new SerializedObject(avpro.GetComponent<VRCAVProVideoScreen>());
            Assert.AreSame(avpro.videoPlayer, frame.FindProperty("videoPlayer").objectReferenceValue);
            Assert.IsTrue(frame.FindProperty("useSharedMaterial").boolValue);
            foreach (string field in new[] { "autoPlay", "loop", "EnableAutomaticResync" }) Assert.IsFalse(new SerializedObject(avpro.videoPlayer).FindProperty(field).boolValue, field);
            foreach (AsoBackend backend in player.backends)
            {
                Renderer capture = backend.GetComponent<Renderer>();
                Assert.IsFalse(capture.enabled);
                Assert.AreEqual("asoyon/Capture", capture.sharedMaterial.shader.name);
                Assert.IsNotNull(backend.GetComponent<Animator>().runtimeAnimatorController);
            }
            Assert.AreEqual(!mobile, AsoPlayerScene.Of<AsoUI>(root).desktopRoot.activeSelf);
        }

        [Test]
        public void SpeakersCarryTheirBackendChannelAndRole()
        {
            AsoConfig config = scene.Add();
            AudioSource extra = new GameObject("Balcony").AddComponent<AudioSource>();
            AsoSpeaker speaker = AsoConfigEditor.AddSpeaker(config, extra);
            speaker.channel = AsoSpeakerChannel.Three;
            speaker.audioLinkRole = AsoAudioLinkRole.Tap;
            speaker.level = 0.3f;
            VRCSpatialAudioSource spatial = extra.gameObject.AddComponent<VRCSpatialAudioSource>();
            spatial.UseAudioSourceVolumeCurve = false;
            spatial.Far = 12f;
            AudioSource music = new GameObject("Music").AddComponent<AudioSource>();
            config.bgmSources = new[] { null, music };
            config.bgmFadeSeconds = 2f;
            config.bgmResumeDelay = 4f;
            config.muteAudioLinkDuringSilence = false;
            config.defaultVolume = 0.7f;
            config.defaultSpatialAudio = false;

            AsoAudio audio = Bake(config).audioOut;
            CollectionAssert.AreEquivalent(new[] { "Left", "Right", "Center", "Balcony" }, audio.speakers.Select(source => source.name));
            int left = Array.FindIndex(audio.speakers, source => source.name == "Left");
            int center = Array.FindIndex(audio.speakers, source => source.name == "Center");
            int balcony = Array.IndexOf(audio.speakers, extra);
            Assert.AreEqual(1 << AsoK.BACKEND_AVPRO, audio.speakerBackends[left]);
            Assert.AreEqual(1 << AsoK.BACKEND_UNITY, audio.speakerBackends[center]);
            Assert.AreEqual(1 << AsoK.BACKEND_UNITY | 1 << AsoK.BACKEND_AVPRO, audio.speakerBackends[balcony]);
            Assert.AreEqual(AsoK.SPK_ROLE_MAIN, audio.speakerAudioLinkRole[left]);
            Assert.AreEqual(AsoK.SPK_ROLE_TAP, audio.speakerAudioLinkRole[balcony]);
            int right = Array.FindIndex(audio.speakers, source => source.name == "Right");
            Assert.AreEqual(new[] { -1, 1, 0, 0 }, new[] { left, right, center, balcony }.Select(i => audio.speakerSides[i]).ToArray());
            Assert.AreEqual(1f, audio.speakerLevels[left], "the volume of the Audio Source is not a level");
            Assert.AreEqual(0.3f, audio.speakerLevels[balcony]);
            Assert.AreEqual(audio.speakers[left].maxDistance, audio.speakerReach[left]);
            Assert.AreEqual(12f, audio.speakerReach[balcony], "VRChat fades it out at Far");
            SerializedObject channel = new SerializedObject(extra.GetComponent<VRCAVProVideoSpeaker>());
            Assert.AreEqual("Three", ((VRCAVProVideoSpeaker.ChannelMode)channel.FindProperty("mode").intValue).ToString());
            Assert.IsNotNull(channel.FindProperty("videoPlayer").objectReferenceValue);
            CollectionAssert.AreEqual(new[] { music }, audio.bgmSources);
            Assert.AreEqual(2f, audio.bgmFadeSeconds);
            Assert.AreEqual(4f, audio.bgmResumeDelay);
            Assert.IsFalse(audio.muteAudioLinkDuringSilence);
            Assert.AreEqual(0.7f, audio.defaultVolume);
            Assert.IsFalse(audio.defaultSpatial);
        }

        [Test]
        public void EverythingInThePopupMeansBothBackends()
        {
            AsoConfig config = scene.Add();
            AsoSpeaker speaker = config.GetComponentsInChildren<AsoSpeaker>().First(item => item.name == "Center");
            speaker.backends = (AsoSpeakerBackends)(-1);
            StringAssert.Contains("both backends", AsoSpeakerEditor.Describe(speaker));
            AsoAudio audio = Bake(config).audioOut;
            int center = Array.FindIndex(audio.speakers, source => source.name == "Center");
            Assert.AreEqual(1 << AsoK.BACKEND_UNITY | 1 << AsoK.BACKEND_AVPRO, audio.speakerBackends[center]);
        }

        [Test]
        public void AMaterialThatShowsTheOutputIsUsedAsItIs()
        {
            AsoConfig config = scene.Add();
            Material shared = new Material(Shader.Find("Standard")) { mainTexture = config.outputTexture };
            Renderer wall = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            wall.sharedMaterial = shared;
            Assert.AreEqual(AsoScreenMode.OutputTexture, AsoConfigEditor.AddScreen(config, wall).mode);
            Bake(config);
            Assert.AreSame(shared, wall.sharedMaterial);
        }

        [Test]
        public void AnUntouchedObjectBecomesADirectScreenWithSubtitles()
        {
            AsoConfig config = scene.Add();
            Renderer wall = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
            AsoScreen screen = AsoConfigEditor.AddScreen(config, wall);
            Assert.AreEqual(AsoScreenMode.Direct, screen.mode);
            Assert.AreSame(AsoAssets.Load<Material>(AsoAssets.Screen), wall.sharedMaterial);
            AsoConfigEditor.AddScreen(config, wall);
            Assert.AreEqual(1, wall.transform.childCount, "a second time adds nothing");
            TMP_Text text = wall.transform.Find(AsoBakeText.OverlayName).GetComponentInChildren<TMP_Text>(true);
            CollectionAssert.Contains(Bake(config).subtitles.targets, text);
        }

        [Test]
        public void ADomeGetsNoSubtitleText()
        {
            AsoConfig config = scene.Add();
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.AddComponent<AsoScreen>().kind = AsoScreenKind.Sphere;
            AsoConfigEditor.AddScreen(config, dome.GetComponent<Renderer>());
            Assert.AreEqual(0, dome.transform.childCount);
            Assert.AreSame(AsoAssets.Load<Material>(AsoAssets.Screen360), dome.GetComponent<Renderer>().sharedMaterial);
        }

        [Test]
        public void TheAudioLinkWiringOfTheSetupIsKept()
        {
            AsoConfig config = scene.Add();
            AsoAudio audio = config.GetComponentInChildren<AsoAudio>(true);
            audio.audioLink = config.GetComponentInChildren<AsoUI>(true);
            audio.claimsAudioLink = true;
            Bake(config);
            Assert.IsNotNull(audio.audioLink);
            Assert.IsTrue(audio.claimsAudioLink);
        }

        [Test]
        public void ScreensCarryEverySetting()
        {
            AsoConfig config = scene.Add();
            config.publishGlobals = false;
            config.defaultFit = AsoFit.Cover;
            config.matchVideoResolution = true;
            config.giInterval = 0.4f;
            Texture own = new Texture2D(4, 4);
            config.stateTextures = new[] { null, own };

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.transform.localScale = new Vector3(4f, 1f, 1f);
            Renderer renderer = wall.GetComponent<Renderer>();
            Material standard = new Material(Shader.Find("Standard"));
            renderer.sharedMaterial = standard;
            AsoScreen screen = AsoConfigEditor.AddScreen(config, renderer);
            Assert.AreEqual(AsoScreenMode.OutputTexture, screen.mode, "a foreign shader reads the shared texture");
            screen.fit = AsoScreenFit.Stretch;
            screen.showSubtitles = false;

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Renderer domeRenderer = dome.GetComponent<Renderer>();
            domeRenderer.sharedMaterial = null;
            AsoScreen sphere = dome.AddComponent<AsoScreen>();
            sphere.kind = AsoScreenKind.Sphere;
            sphere.realtimeGI = true;

            AsoPlayer player = Bake(config);
            AsoOutput output = player.output;
            Assert.AreEqual(3, output.screenRenderers.Length);
            int i = Array.IndexOf(output.screenRenderers, renderer);
            int k = Array.IndexOf(output.screenRenderers, domeRenderer);
            int main = 3 - i - k;
            Assert.AreEqual(AsoK.SCREEN_OUTPUT_TEXTURE, output.screenMode[i]);
            Assert.AreEqual(AsoK.FIT_STRETCH, output.screenFit[i]);
            Assert.AreEqual(4f, output.screenAspect[i], 0.001f);
            Assert.AreEqual("_MainTex", output.screenTextureProperty[i]);
            Assert.IsFalse(output.screenSubtitles[i]);
            Assert.AreSame(output.outputTexture, renderer.sharedMaterial.mainTexture);
            Assert.IsNull(standard.mainTexture, "the creator's material is copied, not written");
            Assert.AreEqual(AsoK.KIND_SPHERE, output.screenKind[k]);
            Assert.AreEqual(0f, output.screenAspect[k]);
            Assert.IsTrue(output.screenGI[k]);
            Assert.AreEqual("asoyon/Screen360", domeRenderer.sharedMaterial.shader.name);
            Assert.AreEqual(AsoK.SCREEN_DIRECT, output.screenMode[main]);
            Assert.AreEqual(AsoK.FIT_DEFAULT, output.screenFit[main]);
            Assert.AreEqual(3.2f / 1.8f, output.screenAspect[main], 0.001f);
            Assert.AreEqual("asoyon/Screen", output.screenRenderers[main].sharedMaterial.shader.name);

            Assert.IsFalse(output.publishGlobals);
            Assert.AreEqual(AsoK.FIT_COVER, output.defaultFit);
            Assert.IsTrue(output.matchVideoResolution);
            Assert.AreEqual(0.4f, output.giInterval);
            Assert.AreEqual(6, output.stateTextures.Length);
            Assert.AreSame(own, output.stateTextures[AsoK.TEX_LOADING]);
            Assert.AreEqual("asoyon Standby", output.stateTextures[AsoK.TEX_STANDBY].name);
            Assert.AreEqual("asoyon Audio Only", output.stateTextures[AsoK.TEX_AUDIO_ONLY].name);
            CollectionAssert.AreEquivalent(output.screenRenderers.Select(r => r.transform), player.screenAnchors);
            Assert.IsFalse(EditorUtility.IsPersistent(output.skyboxMaterial), "the frame is written into it");
        }

        public static IEnumerable<TestCaseData> Readers()
        {
            Action<AsoConfig> nobody = config => { };
            Action<AsoConfig> always = config => config.outputAlwaysLive = true;
            Action<AsoConfig> screen = config => config.GetComponentInChildren<AsoScreen>().mode = AsoScreenMode.OutputTexture;
            Action<AsoConfig> material = config => GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Unlit/Texture")) { mainTexture = config.outputTexture };
            Action<AsoConfig> image = config => new GameObject("Image").AddComponent<RawImage>().texture = config.outputTexture;
            Action<AsoConfig> light = config =>
            {
                Light sun = new GameObject("Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.cookie = config.outputTexture;
            };
            Action<AsoConfig> listener = config => config.listeners = new AsoListener[] { new GameObject("Spy").AddComponent<AsoListenerSpy>() };
            yield return new TestCaseData(nobody, true).SetName("TheOutputTextureIsUnread, nobody");
            yield return new TestCaseData(always, false).SetName("TheOutputTextureIsUnread, the setting");
            yield return new TestCaseData(screen, false).SetName("TheOutputTextureIsUnread, a screen");
            yield return new TestCaseData(material, false).SetName("TheOutputTextureIsUnread, a material");
            yield return new TestCaseData(image, false).SetName("TheOutputTextureIsUnread, an image");
            yield return new TestCaseData(light, false).SetName("TheOutputTextureIsUnread, a light");
            yield return new TestCaseData(listener, false).SetName("TheOutputTextureIsUnread, a listener");
        }

        [TestCaseSource(nameof(Readers))]
        public void TheOutputTextureIsUnreadOnlyWhenNothingInTheSceneTakesIt(Action<AsoConfig> add, bool unread)
        {
            AsoConfig config = scene.Add();
            add(config);
            Assert.AreEqual(unread, Bake(config).output.outputUnread);
        }

        [TestCase(true, false, false, true)]
        [TestCase(true, true, false, false)]
        [TestCase(true, true, true, true)]
        [TestCase(false, true, true, false)]
        public void PhonesShareThePictureOnlyWhenAsked(bool share, bool mobile, bool alsoMobile, bool shared)
        {
            AsoConfig config = scene.Add();
            config.publishGlobals = share;
            config.publishGlobalsMobile = alsoMobile;
            AsoOutput output = Bake(config, mobile).output;
            Assert.AreEqual(shared, output.publishGlobals);
            Assert.AreEqual(mobile ? AsoBakeMedia.MobileGlobalInterval : 0f, output.globalInterval);
        }

        [Test]
        public void PhonesShareThePictureWithAShaderOfTheWorld()
        {
            const string path = "Assets/AsoGlobalReader.shader";
            const string source = "Shader \"Hidden/AsoGlobalReader\" { SubShader { Pass { CGPROGRAM\n#pragma vertex vert_img\n#pragma fragment frag\n#include \"UnityCG.cginc\"\n"
                + "sampler2D _Udon_VideoTex;\nfixed4 frag(v2f_img i) : SV_Target { return tex2D(_Udon_VideoTex, i.uv); }\nENDCG } } }";
            try
            {
                File.WriteAllText(path, source);
                AssetDatabase.ImportAsset(path);
                AsoConfig config = scene.Add();
                Renderer wall = GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>();
                wall.sharedMaterial = new Material(AssetDatabase.LoadAssetAtPath<Shader>(path));
                Assert.IsTrue(Bake(config, true).output.publishGlobals);
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AScreenAndItsSubtitlesFollowTheMirrorSetting(bool readable)
        {
            AsoConfig config = scene.Add();
            AsoScreen screen = config.GetComponentInChildren<AsoScreen>();
            Assert.IsTrue(screen.readableInMirrors, "on by default");
            screen.readableInMirrors = readable;
            Renderer renderer = screen.GetComponent<Renderer>();
            Material before = renderer.sharedMaterial;
            Bake(config);
            float flip = readable ? 1f : 0f;
            TMP_Text text = renderer.transform.Find(AsoBakeText.OverlayName).GetComponentInChildren<TMP_Text>(true);
            Assert.AreEqual(flip, renderer.sharedMaterial.GetFloat("_AsoMirrorFlip"));
            Assert.AreEqual(flip, text.fontSharedMaterial.GetFloat("_AsoMirrorFlip"));
            Assert.AreEqual(1f, before.GetFloat("_AsoMirrorFlip"), "the packaged material is not written");
        }

        [Test]
        public void PanelsShortcutsAndTheDebugPanelAreJoined()
        {
            AsoConfig config = scene.Add();
            config.theme.accent = new Color32(0x7f, 0xe0, 0xc0, 0xff);
            GameObject root = config.gameObject;
            AsoPlayer player = Bake(config);
            AsoUI[] panels = root.GetComponentsInChildren<AsoUI>(true);
            AsoUI remote = panels.Single(panel => panel.handheld);
            AsoUI wall = panels.Single(panel => !panel.handheld);
            Assert.AreSame(remote, wall.remote);
            Assert.IsNull(remote.remote);
            CollectionAssert.AreEquivalent(panels, AsoPlayerScene.Of<AsoShortcuts>(root).panels);
            CollectionAssert.IsSubsetOf(panels, player.listeners);
            CollectionAssert.IsSubsetOf(panels, player.prefs.subscribers);

            AsoDiagnostics diagnostics = player.diagnostics;
            Assert.AreEqual(AsoAssets.Version, diagnostics.version);
            Assert.AreEqual("<color=#7fe0c0>", diagnostics.litTag);
            foreach (AsoUI panel in panels)
            {
                Assert.AreEqual(config.theme.accent, panel.palette[AsoUI.PAL_ACCENT]);
                CollectionAssert.AreEqual(AsoPalette.Choices(panel.palette), panel.palettes);
                CollectionAssert.AreEqual(panel.palettes, diagnostics.palettes);
                Assert.AreEqual(panel.palette[AsoUI.PAL_ACCENT], panel.keyFill[AsoUI.K_PLAY].color);
            }
            Assert.AreSame(diagnostics.panel, diagnostics.GetComponentInChildren<Canvas>(true).gameObject);
            Assert.IsTrue(diagnostics.groupValues.Length > 0 && diagnostics.groupValues.All(text => text != null));
            Assert.AreEqual(1, diagnostics.panel.GetComponentInChildren<UnityEngine.UI.Button>(true).onClick.GetPersistentEventCount());
        }

        [Test]
        public void ACreatorCanHideTheLinkOfTheVideo([Values] bool shown)
        {
            AsoConfig config = scene.Add();
            config.showLink = shown;
            GameObject root = config.gameObject;
            Bake(config);
            AsoUI panel = root.GetComponentsInChildren<AsoUI>(true).Single(one => !one.handheld);
            Assert.AreEqual(shown, panel.currentLinkRow.activeSelf);
        }

        [Test]
        public void ASecondPanelDoesNotAnswerTheKeysAgain()
        {
            AsoConfig config = scene.Add();
            GameObject root = config.gameObject;
            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AsoUiBuilder.ControlsPath));
            copy.GetComponent<AsoUI>().player = root.GetComponentInChildren<AsoPlayer>(true);
            Bake(config);
            AsoShortcuts keys = Object.FindObjectsOfType<AsoShortcuts>(true).Single(one => one.subtitlesKey != KeyCode.None);
            Assert.AreEqual(KeyCode.F8, keys.fullscreenKey);
            CollectionAssert.Contains(keys.panels, copy.GetComponent<AsoUI>());
        }

        [TestCase(KeyCode.F8, "F8 / Esc")]
        [TestCase(KeyCode.F4, "F4 / Esc")]
        [TestCase(KeyCode.None, "Esc")]
        public void FullscreenNamesTheKeysThatLeaveIt(KeyCode key, string expected)
        {
            AsoConfig config = scene.Add();
            GameObject root = config.gameObject;
            AsoPlayerScene.Of<AsoShortcuts>(root).fullscreenKey = key;
            Bake(config);
            Assert.AreEqual(expected, AsoPlayerScene.Of<AsoOverlay>(root).exitKeys);
        }

        [Test]
        public void ShortcutsMeasureToTheScreensOrToThePlayer()
        {
            AsoConfig config = scene.Add();
            config.shortcutRadius = 7f;
            config.debugPanel = true;
            config.subtitlesDefaultOn = true;
            config.automaticTitles = false;
            config.persistenceScope = "lobby:";
            GameObject root = config.gameObject;
            Object.DestroyImmediate(root.transform.Find("Screen").gameObject);
            AsoPlayer player = Bake(config);
            AsoShortcuts shortcuts = AsoPlayerScene.Of<AsoShortcuts>(root);
            Assert.AreEqual(7f, shortcuts.radius);
            CollectionAssert.AreEqual(new[] { root.transform }, shortcuts.screens);
            CollectionAssert.AreEqual(new[] { root.transform }, player.screenAnchors);
            Assert.AreEqual(7f, AsoPlayerScene.Of<AsoOverlay>(root).radius);
            Assert.IsTrue(player.diagnostics.panelEnabled);
            Assert.IsTrue(player.subtitles.defaultOn);
            Assert.IsFalse(player.titles.titlesEnabled);
            Assert.AreEqual("lobby:", player.prefs.scope);
        }

        [Test]
        public void PlaylistsAreFlattenedTheWayTheCoreReadsThem()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoPlaylist list = AsoConfigEditor.AddPlaylist(config);
            list.playlistName = " Songs ";
            TextAsset text = new TextAsset("1\n00:00:01,000 --> 00:00:02,000\nhi\n");
            list.entries = new[]
            {
                new AsoPlaylistEntry { title = "Plain", url = new VRCUrl("https://a.example/1.mp4"), urlMobile = new VRCUrl("https://a.example/1m.mp4") },
                new AsoPlaylistEntry
                {
                    title = "<b>Rich</b>", url = new VRCUrl("rtspt://a.example/live"), live = true, backend = AsoBackendChoice.AVPro,
                    variants = new[]
                    {
                        new AsoPlaylistVariant { url = new VRCUrl("https://a.example/hd.m3u8"), platforms = AsoPlatforms.PC, maxResolution = 1080 },
                        new AsoPlaylistVariant { url = new VRCUrl("https://a.example/low.m3u8"), platforms = AsoPlatforms.Android | AsoPlatforms.IOS, backend = AsoBackendChoice.AVPro, lowLatency = true },
                    },
                    subtitles = new[]
                    {
                        new AsoPlaylistSubtitle { lang = "ja", file = text },
                        new AsoPlaylistSubtitle { lang = "xx" },
                        new AsoPlaylistSubtitle { lang = "de", label = "Deutsch", url = new VRCUrl("https://a.example/de.srt") },
                    },
                },
            };

            AsoContent content = Bake(config).content;
            CollectionAssert.AreEqual(new[] { "Blender films", "Songs" }, content.listName);
            CollectionAssert.AreEqual(new[] { 0, 3, 5 }, content.listStart);
            Assert.AreEqual(5, content.trackMain.Length);
            Assert.AreEqual("https://a.example/1m.mp4", content.trackAlt[3].Get());
            Assert.AreEqual("", content.trackAlt[4].Get());
            Assert.AreEqual(AsoText.CleanTitle("<b>Rich</b>"), content.trackTitle[4]);
            Assert.AreEqual(AsoK.EF_PLAYLIST, content.trackFlags[3]);
            Assert.AreEqual(AsoK.EF_PLAYLIST | AsoK.EF_LIVE | AsoK.EF_BAKED_SUBS | AsoK.BACKEND_AVPRO << AsoK.EF_BACKEND_SHIFT, content.trackFlags[4]);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 2 }, content.variantStart);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 2 }, content.subStart);
            CollectionAssert.AreEqual(new[] { "ja", "de" }, content.subLang);
            CollectionAssert.AreEqual(new[] { "ja", "Deutsch" }, content.subLabel);
            Assert.AreSame(text, content.subAsset[0]);
            Assert.IsNull(content.subAsset[1]);
            CollectionAssert.AreEqual(new[] { "", "https://a.example/de.srt" }, AsoPlayerScene.Text(content.subUrl));

            int Pick(int platform, int resolution, bool low) => AsoRemap.PickVariant(content.variantRule, 0, 2, platform, AsoK.BACKEND_AVPRO, resolution, low);
            Assert.AreEqual(0, Pick(AsoK.PLATFORM_PC, 1080, false));
            Assert.AreEqual(-1, Pick(AsoK.PLATFORM_PC, 720, false), "the viewer asked for less than the version has");
            Assert.AreEqual(1, Pick(AsoK.PLATFORM_ANDROID, 720, true));
            Assert.AreEqual(-1, Pick(AsoK.PLATFORM_ANDROID, 720, false));
        }

        [Test]
        public void EveryResolutionTierIsTheOneOfTheCore()
        {
            foreach (int height in AsoBakeContent.Tiers)
            {
                int[] rules = { AsoBakeContent.Rule(new AsoPlaylistVariant { maxResolution = height }) };
                Assert.AreEqual(0, AsoRemap.PickVariant(rules, 0, 1, AsoK.PLATFORM_PC, AsoK.BACKEND_AVPRO, height, false), height.ToString());
                Assert.AreEqual(-1, AsoRemap.PickVariant(rules, 0, 1, AsoK.PLATFORM_PC, AsoK.BACKEND_AVPRO, height - 1, false), height.ToString());
            }
        }

        [Test]
        public void APlaylistThatIsSwitchedOffIsLeftOut()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoPlaylist films = config.autoplayPlaylist;
            GameObject folder = new GameObject("Seasonal");
            folder.transform.SetParent(films.transform.parent);
            AsoPlaylist winter = new GameObject("Winter").AddComponent<AsoPlaylist>();
            winter.transform.SetParent(folder.transform);
            AsoPlaylist songs = AsoConfigEditor.AddPlaylist(config);
            songs.playlistName = "Songs";
            config.autoplayPlaylist = songs;
            films.gameObject.SetActive(false);
            folder.SetActive(false);
            Assert.AreEqual(3, AsoBakeContent.Playlists(config).Length, "the editor shows them all");

            AsoPlayer player = Bake(config);
            CollectionAssert.AreEqual(new[] { "Songs" }, player.content.listName);
            Assert.AreEqual(0, player.cfgI[AsoK.CI_AUTOPLAY_LIST]);
        }

        [Test]
        public void AStartPlaylistThatIsSwitchedOffDoesNotStart()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            config.autoplayPlaylist.gameObject.SetActive(false);
            Assert.AreEqual(-1, AsoBakePlayer.Ints(config)[AsoK.CI_AUTOPLAY_LIST]);
        }

        [Test]
        public void APlayerThatIsSwitchedOffKeepsItsPlaylists()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            config.gameObject.SetActive(false);
            CollectionAssert.AreEqual(new[] { "Blender films" }, Bake(config).content.listName);
        }

        [Test]
        public void AnAutoplayPlaylistOfAnotherPlayerIsNotStarted()
        {
            AsoConfig first = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoConfig second = scene.Add();
            second.autoplay = AsoAutoplay.Playlist;
            second.autoplayPlaylist = first.autoplayPlaylist;
            Assert.AreEqual(-1, AsoBakePlayer.Ints(second)[AsoK.CI_AUTOPLAY_LIST]);
        }

        [Test]
        public void TextsAndLanguagesAreBaked()
        {
            AsoConfig config = scene.Add();
            config.languages = AsoLanguages.German;
            GameObject root = config.gameObject;
            AsoUI panel = AsoPlayerScene.Of<AsoUI>(root);
            string key = AsoStr.Keys.First(k => k != null);
            TMP_Text label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(panel.transform, false);
            AsoLocalizedText text = label.gameObject.AddComponent<AsoLocalizedText>();
            text.key = key;
            text.formatArgument = "8";
            GameObject broken = new GameObject("Broken", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(AsoLocalizedText));
            broken.transform.SetParent(panel.transform, false);
            broken.GetComponent<AsoLocalizedText>().key = "ui.no.such.key";

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("ASO0050.*ui.no.such.key"));
            Bake(config);
            CollectionAssert.DoesNotContain(panel.locTargets, broken.GetComponent<TMP_Text>());
            int at = Array.IndexOf(panel.locTargets, label);
            Assert.AreEqual(Array.IndexOf(AsoStr.Keys, key), panel.locKeys[at]);
            Assert.AreEqual("8", panel.locArgs[at]);
            AsoStrings strings = AsoPlayerScene.Of<AsoStrings>(root);
            Assert.AreEqual("en", strings.codes[0]);
            CollectionAssert.DoesNotContain(strings.codes, "ja");
            Assert.AreEqual(strings.codes.Length, strings.table.Length);
            Assert.AreEqual(strings.codes.Length, strings.names.Length);
            Assert.AreEqual(strings.codes.Length, strings.draft.Length);
            Assert.AreEqual(AsoStr.COUNT, strings.table[0].Length);
            Assert.IsNotEmpty(strings.table[0][panel.locKeys[at]]);
        }

        [Test]
        public void SubtitleTargetsAreTheOverlaysOfTheScreensThatShowThem()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("Multi-screen"));
            AsoScreen[] screens = config.GetComponentsInChildren<AsoScreen>(true);
            List<TMP_Text> texts = new List<TMP_Text>();
            foreach (AsoScreen screen in screens)
            {
                Transform overlay = screen.transform.Find(AsoBakeText.OverlayName);
                if (overlay != null) Object.DestroyImmediate(overlay.gameObject);
                overlay = new GameObject(AsoBakeText.OverlayName, typeof(RectTransform)).transform;
                overlay.SetParent(screen.transform, false);
                TMP_Text text = overlay.gameObject.AddComponent<TextMeshProUGUI>();
                texts.Add(text);
            }
            screens[1].showSubtitles = false;
            AsoSubtitles subtitles = Bake(config).subtitles;
            CollectionAssert.IsSubsetOf(new[] { texts[0], texts[2] }, subtitles.targets);
            CollectionAssert.DoesNotContain(subtitles.targets, texts[1]);
            CollectionAssert.AllItemsAreUnique(subtitles.targets);
            Assert.IsFalse(texts[1].gameObject.activeSelf);
        }

        [Test]
        public void TheFullscreenViewShowsSubtitlesToo()
        {
            AsoConfig config = scene.Add();
            GameObject holder = Under(config.GetComponentInChildren<AsoOverlay>(true), "Subtitles");
            TMP_Text text = Under(holder.transform, AsoBakeText.OverlayName).AddComponent<TextMeshProUGUI>();
            CollectionAssert.Contains(Bake(config).subtitles.targets, text);
        }

        [Test]
        public void GlyphRangesHoldWhatEveryFontCanDraw()
        {
            TMP_FontAsset first = Font("abc"), second = Font("bcdz");
            first.fallbackFontAssetTable = new List<TMP_FontAsset> { Font("zyx"), first, null };
            CollectionAssert.AreEqual(new int[] { 'a', 'c', 'x', 'z' }, AsoGlyphs.Ranges(new[] { first, null, first }));
            CollectionAssert.AreEqual(new int[] { 'b', 'c', 'z', 'z' }, AsoGlyphs.Ranges(new[] { first, second }));
            Assert.IsEmpty(AsoGlyphs.Ranges(new TMP_FontAsset[0]));
        }

        private static TMP_FontAsset Font(string characters)
        {
            TMP_FontAsset font = ScriptableObject.CreateInstance<TMP_FontAsset>();
            foreach (char c in characters) font.characterTable.Add(new TMP_Character { unicode = c });
            return font;
        }

        [Test]
        public void TwoPlayersShareNothing()
        {
            GameObject first = scene.Add().gameObject;
            // A copy made by hand, so it still has the textures of the first player.
            GameObject second = Object.Instantiate(first);
            // The raw texture is only drawn when something reads it.
            GameObject.CreatePrimitive(PrimitiveType.Quad).GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(AsoVrslSetup.DmxMaterial);
            scene.Bake();
            AsoPlayer a = AsoPlayerScene.Of<AsoPlayer>(first), b = AsoPlayerScene.Of<AsoPlayer>(second);
            Assert.AreNotSame(a, b);
            Assert.AreSame(a.scheduler, b.scheduler, "loads are counted per scene");
            Assert.AreNotSame(a.output.outputTexture, b.output.outputTexture);
            Assert.AreNotSame(a.output.globalTexture, b.output.globalTexture);
            Assert.AreNotSame(a.output.rawTexture, b.output.rawTexture);
            Assert.AreNotSame(a.output.outputTexture.material, b.output.outputTexture.material);
            Assert.AreNotSame(a.output.skyboxMaterial, b.output.skyboxMaterial);
            Assert.AreNotSame(a.backends[1].GetComponent<Renderer>().sharedMaterial, b.backends[1].GetComponent<Renderer>().sharedMaterial);

            HashSet<Object> owned = new HashSet<Object>(References(first));
            owned.IntersectWith(References(second));
            owned.RemoveWhere(item => EditorUtility.IsPersistent(item) || item == a.scheduler);
            Assert.IsEmpty(owned.Select(item => item.name + " " + item.GetType().Name));
            foreach (int[] array in new[] { a.cfgI, a.cfgTiers }) Assert.IsTrue(array != b.cfgI && array != b.cfgTiers);

            // Tested on the second player, because the first draws into the assets of the package.
            Texture2D frame = new Texture2D(8, 8);
            b.output._SetSource(frame, false, false, 8, 8);
            b.output._SetState(AsoK.OUT_PLAYING);
            Assert.AreSame(frame, b.output.outputTexture.material.GetTexture("_MainTex"));
            Assert.AreNotSame(frame, a.output.outputTexture.material.GetTexture("_MainTex"));
        }

        private static IEnumerable<Object> References(GameObject root)
        {
            foreach (UdonSharpBehaviour behaviour in root.GetComponentsInChildren<UdonSharpBehaviour>(true))
            {
                foreach (FieldInfo field in behaviour.GetType().GetFields())
                {
                    object value = field.GetValue(behaviour);
                    if (value is Object item && item != null) yield return item;
                    if (!(value is Object[] items)) continue;
                    foreach (Object element in items)
                    {
                        if (element != null) yield return element;
                    }
                }
            }
        }

        [Test]
        public void ASecondRunChangesNothing()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            GameObject root = config.gameObject;
            scene.Bake();
            string once = Dump(root);
            scene.Bake();
            Assert.AreEqual(once, Dump(root));
            Assert.IsEmpty(AsoSceneProcessor.InScene<MonoBehaviour>(scene.Scene).Where(b => b.GetType().Assembly == typeof(AsoConfig).Assembly));
        }

        private static string Dump(GameObject root)
        {
            return string.Join("\n", root.GetComponentsInChildren<UdonSharpBehaviour>(true)
                .Select(behaviour => behaviour.GetType().Name + "\n" + string.Join("\n", AsoBakePreview.Read(behaviour))));
        }

        [Test]
        public void TheSavedSceneAndThePackageStayAsTheyAre()
        {
            const string path = "Assets/AsoBakeTests.unity";
            string[] files = Directory.GetFiles(AsoAssets.Pkg + "/Runtime", "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".asset") || f.EndsWith(".mat") || f.EndsWith(".prefab")).ToArray();
            string[] before = files.Select(File.ReadAllText).ToArray();
            try
            {
                scene.Add();
                Assert.IsTrue(EditorSceneManager.SaveScene(scene.Scene, path));
                string saved = File.ReadAllText(path);
                scene.Bake();
                AssetDatabase.SaveAssets();
                Assert.AreEqual(saved, File.ReadAllText(path));
                for (int i = 0; i < files.Length; i++) Assert.AreEqual(before[i], File.ReadAllText(files[i]), files[i]);

                Scene reopened = EditorSceneManager.OpenScene(path);
                Assert.AreEqual(1, AsoSceneProcessor.InScene<AsoConfig>(reopened).Count);
                Assert.IsTrue(AsoSceneProcessor.InScene<AsoPlayer>(reopened)[0].cfgI == null || AsoSceneProcessor.InScene<AsoPlayer>(reopened)[0].cfgI.Length == 0, "baked values are not in the scene file");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test]
        public void TheBakedValuesReachTheUdonPrograms()
        {
            AsoConfig config = scene.Add();
            config.queueCap = 17;
            AsoPlayer player = Bake(config);
            foreach (UdonSharpBehaviour behaviour in player.transform.root.GetComponentsInChildren<UdonSharpBehaviour>(true)) UdonSharpEditorUtility.CopyProxyToUdon(behaviour);
            UdonBehaviour udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(player);
            Assert.IsTrue(udon.publicVariables.TryGetVariableValue("cfgI", out int[] baked));
            Assert.AreEqual(17, baked[AsoK.CI_QUEUE_CAP]);
            Assert.IsTrue(udon.publicVariables.TryGetVariableValue("output", out UdonBehaviour output));
            Assert.AreSame(UdonSharpEditorUtility.GetBackingUdonBehaviour(player.output), output);
            UdonBehaviour strings = UdonSharpEditorUtility.GetBackingUdonBehaviour(player.prefs.subscribers[0]);
            Assert.IsTrue(strings.publicVariables.TryGetVariableValue("codes", out string[] codes));
            Assert.AreEqual("en", codes[0]);
        }

        [Test]
        public void AMissingChildStopsTheBuildAndNamesIt()
        {
            AsoConfig config = scene.Add();
            Object.DestroyImmediate(config.transform.Find("Prefs").gameObject);
            BuildFailedException failure = Assert.Throws<BuildFailedException>(() => scene.Bake());
            StringAssert.Contains("ASO0001", failure.Message);
            StringAssert.Contains("Prefs", failure.Message);
        }

        [Test]
        public void NoUdonBehaviourComesOrGoes()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("Pickup Screen"));
            GameObject root = config.gameObject;
            int objects = root.GetComponentsInChildren<Transform>(true).Length;
            int[] before = root.GetComponentsInChildren<UdonBehaviour>(true).Select(udon => udon.GetInstanceID()).ToArray();
            scene.Bake(true);
            CollectionAssert.AreEqual(before, root.GetComponentsInChildren<UdonBehaviour>(true).Select(udon => udon.GetInstanceID()));
            Assert.AreEqual(objects, root.GetComponentsInChildren<Transform>(true).Length);
        }

        [Test]
        public void AnItemThatCouldBelongToTwoPlayersIsReportedAndLeftOut()
        {
            scene.Add();
            scene.Add();
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.AddComponent<AsoScreen>();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("ASO0009"));
            scene.Bake();
            foreach (AsoOutput output in AsoSceneProcessor.InScene<AsoOutput>(scene.Scene)) CollectionAssert.DoesNotContain(output.screenRenderers, wall.GetComponent<Renderer>());
        }

        [Test]
        public void AnEmptySceneIsLeftAlone()
        {
            new GameObject("Something");
            Assert.DoesNotThrow(() => scene.Bake());
        }
    }
}
