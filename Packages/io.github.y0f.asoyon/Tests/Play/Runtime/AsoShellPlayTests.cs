using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDK3.ClientSim;
using VRC.SDK3.Components.Video;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

namespace Asoyon.Tests
{
    // The compiled shell in ClientSim with one local player. Entering play mode reloads the domain, which empties the closures
    // of the running iterator, so the part in play mode is an iterator of its own.
    public class AsoShellPlayTests
    {
        private const string OTHER = "https://example.com/other.mp4";
        private const string THIRD = "https://example.com/third.mp4";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            AsoShellRig.RestoreScene();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheDefaultUrlPlaysAndEveryControlAnswers()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                p.Player.defaultUrl = new VRCUrl(AsoShellRig.MAIN);
                p.Player.cfgI[AsoK.CI_AUTOPLAY] = 1;
            });
            yield return new EnterPlayMode();
            yield return TheDefaultUrlPlaysAndEveryControlAnswersInPlay();
        }

        private static IEnumerator TheDefaultUrlPlaysAndEveryControlAnswersInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return AsoShellRig.Until(() => a.Bag != null && a.Local == AsoK.L_PLAYING, 20, "the default URL plays");
            Assert.AreEqual(AsoShellRig.MAIN, a.Url);
            Assert.AreEqual(1, a.Loads, "one load for one media");
            AsoShellRig.AssertOrder(a.Spy, "AuthorityChanged 1", "MediaChanged", "Loading", "Ready", "Play");
            Assert.AreEqual(1, a.Count("MediaChanged"));
            yield return AsoShellRig.Until(() => a.Position > 0.5f, 5, "the backend runs");
            Assert.AreEqual(1, a.Count("TextureChanged True"));
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Texture>("Packages/io.github.y0f.asoyon/Runtime/RenderTextures/asoyon Output.asset"),
                a.Spy.GetProgramVariable("lastTexture"), "listeners get the output texture, not the decoder's");
            Assert.AreEqual(AsoK.OUT_PLAYING, a.Output.GetProgramVariable("outState"));

            AsoShellRig.Forget(a.Spy);
            int request = a.Request("SetPaused", true);
            Assert.Greater(request, 0);
            Assert.AreEqual(AsoK.RES_OK, a.ResultOf(request), "the authority answers itself without the network");
            Assert.AreEqual(1, a.Count("Pause"));
            Assert.IsFalse(a.BackendPlays);
            float held = a.Position;
            yield return AsoShellRig.Wait(1.0);
            Assert.AreEqual(held, a.Position);

            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetPaused", false));
            Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 30f));
            Assert.AreEqual(1, a.Count("Seek"));
            yield return AsoShellRig.Until(() => a.BackendPlays && a.Position > 30f && a.Position < 33f, 5, "plays on from 30 s");
            Assert.AreEqual(a.Position, (float)a.Call("get_Position"), 0.5f);
            Assert.AreEqual(60f, (float)a.Call("get_Duration"));

            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetSpeed", 1.5f));
            Assert.AreEqual(1, a.Count("SpeedChanged 1" + System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator + "5"));
            yield return AsoShellRig.Until(() => (float)a.Backend.GetProgramVariable("rate") == 1.5f, 3, "the backend runs at 1.5");
            Assert.AreEqual(1.5f, a.Audio.GetProgramVariable("speakerPitch"));
            // The authority accepts one change of speed per two seconds.
            yield return AsoShellRig.Wait(2.1);
            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetSpeed", 1f));

            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetRepeat", AsoK.REPEAT_ONE));
            Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 58.5f));
            yield return AsoShellRig.Until(() => a.Count("Loop") == 1, 8, "the media loops");
            Assert.AreEqual(0, a.Count("End"), "a loop is not an end");
            Assert.AreEqual(1, a.Loads, "nothing of this needed another load");

            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetVideoMode", AsoK.STEREO_SBS, true, AsoK.PROJECTION_360));
            Assert.AreEqual(1, a.Count("VideoModeChanged " + AsoK.STEREO_SBS + "," + AsoK.PROJECTION_360), "the full-frame flag is not in the mode");
            Assert.AreEqual(true, a.Call("get_StereoFull"));
            Assert.AreEqual(AsoK.STEREO_SBS, a.Output.GetProgramVariable("stereoMode"));

            Assert.AreEqual(AsoK.RES_OK, a.Ask("_StopMedia"));
            Assert.AreEqual(1, a.Count("Stop"));
            Assert.AreEqual(AsoK.L_NONE, a.Local);
            Assert.IsFalse(a.BackendPlays);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AnUnreadTextureStartsForAScriptAndMusicPlaysWhereTheVideoIsNotHeard()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                p.Player.listeners = new AsoListener[0];
                p.Output.outputUnread = true;
                AudioSource speaker = Source("Speaker", 1f), music = Source("Music", 0.5f);
                speaker.transform.position = new Vector3(500f, 0f, 0f);
                speaker.maxDistance = 40f;
                p.Audio.speakers = new[] { speaker };
                p.Audio.speakerLevels = new[] { 0.5f };
                p.Audio.defaultSpatial = true;
                p.Audio.bgmSources = new[] { music };
            });
            yield return new EnterPlayMode();
            yield return AnUnreadTextureStartsForAScriptAndMusicPlaysWhereTheVideoIsNotHeardInPlay();
        }

        private static AudioSource Source(string name, float volume)
        {
            AudioSource source = new GameObject(name).AddComponent<AudioSource>();
            source.volume = volume;
            return source;
        }

        private static IEnumerator AnUnreadTextureStartsForAScriptAndMusicPlaysWhereTheVideoIsNotHeardInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Acting();
            Assert.Greater(a.Request("PlayUrl", new VRCUrl(AsoShellRig.MAIN), VRCUrl.Empty), 0);
            yield return AsoShellRig.Until(() => a.Local == AsoK.L_PLAYING && a.BackendPlays, 20, "the video plays");
            CustomRenderTexture picture = (CustomRenderTexture)a.Output.GetProgramVariable("outputTexture");
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, picture.updateMode, "nothing reads it");
            Assert.AreSame(picture, a.Call("get_VideoTexture"));
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, picture.updateMode, "a script has it now");

            AudioSource speaker = GameObject.Find("Speaker").GetComponent<AudioSource>(), music = GameObject.Find("Music").GetComponent<AudioSource>();
            Assert.AreEqual(0.125f, speaker.volume, 1e-6f, "half the level at half the volume");
            yield return AsoShellRig.Wait(1.5);
            Assert.AreEqual(0.5f, music.volume, 1e-6f, "the video is out of reach");
            speaker.transform.position = Networking.LocalPlayer.GetPosition();
            yield return AsoShellRig.Until(() => music.volume == 0f, 5, "the music makes way");
            speaker.transform.position = new Vector3(500f, 0f, 0f);
            yield return AsoShellRig.Until(() => music.volume == 0.5f, 5, "the music returns");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator AListenerAddedLaterGetsALivePicture()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                p.Player.listeners = new AsoListener[0];
                p.Output.outputUnread = true;
            });
            yield return new EnterPlayMode();
            yield return AListenerAddedLaterGetsALivePictureInPlay();
        }

        private static IEnumerator AListenerAddedLaterGetsALivePictureInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Acting();
            a.Call("_AddListener", a.Spy);
            yield return a.Play();
            CustomRenderTexture picture = (CustomRenderTexture)a.Output.GetProgramVariable("outputTexture");
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, picture.updateMode);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheQueueIsEditedAndAdvancesByItself()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A");
            yield return new EnterPlayMode();
            yield return TheQueueIsEditedAndAdvancesByItselfInPlay();
        }

        private static IEnumerator TheQueueIsEditedAndAdvancesByItselfInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Play();

            AsoShellRig.Forget(a.Spy);
            string[] urls = { OTHER, "https://example.com/gone.mp4", THIRD };
            foreach (string url in urls) yield return a.Asks(AsoK.RES_OK, "Enqueue", new VRCUrl(url), VRCUrl.Empty, url.Substring(20), 0);
            Assert.AreEqual(3, a.Count("QueueChanged"), "the authority hears of its own edits");
            Assert.AreEqual(3, StoreCall(a.Queue, "get_Count"));
            Assert.AreEqual("other.mp4", StoreCall(a.Queue, "TitleAt", 0));
            Assert.AreEqual(1, StoreCall(a.Queue, "AddedByAt", 0));
            int gone = (int)StoreCall(a.Queue, "IdAt", 1);
            int third = (int)StoreCall(a.Queue, "IdAt", 2);
            yield return a.Asks(AsoK.RES_OK, "QueueRemove", gone);
            yield return a.Asks(AsoK.RES_OK, "QueueMove", third, StoreCall(a.Queue, "IdAt", 0));
            Assert.AreEqual(0, StoreCall(a.Queue, "IndexOf", third));
            Assert.AreEqual(-1, StoreCall(a.Queue, "IndexOf", gone));
            Assert.AreEqual(THIRD, ((VRCUrl)StoreCall(a.Queue, "MainAt", 0)).Get());

            AsoShellRig.Forget(a.Spy);
            Assert.AreEqual(AsoK.RES_OK, a.Ask("Advance", 1));
            Assert.AreEqual(THIRD, a.Url);
            Assert.AreEqual("third.mp4", a.Title);
            Assert.AreEqual(0, a.Count("End"), "a skip is not an end");
            Assert.AreEqual(1, StoreCall(a.History, "get_Count"));
            Assert.AreEqual(AsoShellRig.MAIN, ((VRCUrl)StoreCall(a.History, "MainAt", 0)).Get());
            yield return AsoShellRig.Until(() => a.Local == AsoK.L_PLAYING, 20, "the third plays");

            Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 58.5f));
            yield return AsoShellRig.Until(() => a.Url == OTHER && a.Local == AsoK.L_PLAYING, 30, "the queue advances at the end");
            AsoShellRig.AssertOrder(a.Spy, "Play", "Seek " + 58.5f, "End", "MediaChanged", "Loading", "Ready", "Play");
            Assert.AreEqual(0, StoreCall(a.Queue, "get_Count"), "the playing entry is not listed");
            Assert.AreEqual(2, StoreCall(a.History, "get_Count"));
            Assert.AreEqual(3, a.Loads);

            yield return a.Asks(AsoK.RES_OK, "Enqueue", new VRCUrl(THIRD), VRCUrl.Empty, "", 0);
            yield return a.Asks(AsoK.RES_OK, "_QueueClear");
            Assert.AreEqual(0, StoreCall(a.Queue, "get_Count"));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator WhatAViewerChoseIsThereAtTheNextVisit()
        {
            AsoShellRig.NewScene();
            // A new scope, so that nothing an earlier run stored is read.
            string scope = Guid.NewGuid().ToString("N").Substring(0, 8);
            // B is the player of a later visit: it starts after A has stored everything.
            foreach (string name in new[] { "A", "B" }) AsoShellRig.Build(name, p => Remember(p, scope));
            GameObject.Find("B").SetActive(false);
            yield return new EnterPlayMode();
            yield return WhatAViewerChoseIsThereAtTheNextVisitInPlay();
        }

        private static void Remember(AsoShellRig.Parts p, string scope)
        {
            AsoPrefs prefs = p.Add<AsoPrefs>("Prefs");
            prefs.scope = scope;
            prefs.subscribers = new UdonSharp.UdonSharpBehaviour[] { p.Player };
            p.Player.prefs = prefs;
        }

        private static IEnumerator WhatAViewerChoseIsThereAtTheNextVisitInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            UdonBehaviour prefs = a.Of("Prefs", typeof(AsoPrefs));
            yield return AsoShellRig.Until(() => Equals(prefs.GetProgramVariable("restored"), true), 15, "the stored values arrive");
            AsoUdonCall.Call(a.Audio, typeof(AsoAudio), "_SetVolume", 0.3f);
            AsoUdonCall.Call(a.Audio, typeof(AsoAudio), "_SetMuted", true);
            string told = "LocalStateChanged " + AsoK.L_NONE;
            AsoShellRig.Forget(a.Spy);
            a.Call("SetUserOffset", 0.75f);
            a.Call("SetLocalBackend", AsoK.BACKEND_UNITY);
            a.Call("SetLocalVariant", 720, true);
            a.Call("SetUrlChoice", AsoK.URL_ALT);
            Assert.AreEqual(4, a.Count(told), "a second panel shows what was set on the first");
            // AsoPrefs writes two seconds after the last change.
            yield return AsoShellRig.Wait(4);
            a.Root.SetActive(false);

            AsoShellRig b = new AsoShellRig("B");
            b.Root.SetActive(true);
            yield return AsoShellRig.Until(() => b.Bag != null, 5, "B starts");
            Assert.AreEqual(0.5f, b.Audio.GetProgramVariable("Volume"), "the default until the values arrive");
            b.Of("Prefs", typeof(AsoPrefs)).RunEvent("_onPlayerRestored", ("player", Networking.LocalPlayer));
            Assert.AreEqual(0.3f, b.Audio.GetProgramVariable("Volume"));
            Assert.AreEqual(true, b.Audio.GetProgramVariable("Muted"));
            Assert.AreEqual(0.75f, (float)b.Call("get_UserOffset"));
            Assert.AreEqual(AsoK.BACKEND_UNITY, b.I(AsoK.I_LOCAL_BACKEND));
            Assert.AreEqual(720, b.I(AsoK.I_VARIANT_RES));
            Assert.AreEqual(1, b.I(AsoK.I_VARIANT_LOWLAT));
            Assert.AreEqual(AsoK.URL_ALT, b.I(AsoK.I_URL_CHOICE));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ABackendThatFailsAfterASwitchGivesWayToTheOneBefore()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                Remember(p, "switch");
                AsoBackendSim second = p.Add<AsoBackendSim>("Second");
                second.player = p.Player;
                second.kind = AsoK.BACKEND_AVPRO;
                second.loadDelay = 0.2f;
                second.outcomes = new[] { (int)VideoError.AccessDenied };
                p.Player.backends = new AsoBackend[] { p.Backend, second };
            });
            yield return new EnterPlayMode();
            yield return ABackendThatFailsAfterASwitchGivesWayToTheOneBeforeInPlay();
        }

        private static IEnumerator ABackendThatFailsAfterASwitchGivesWayToTheOneBeforeInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            UdonBehaviour prefs = a.Of("Prefs", typeof(AsoPrefs)), second = a.Of("Second", typeof(AsoBackendSim));
            yield return AsoShellRig.Until(() => Equals(prefs.GetProgramVariable("restored"), true), 15, "the stored values arrive");
            yield return a.Play();
            yield return AsoShellRig.Until(() => a.Position > 3f, 10, "it plays for a while");
            // The editor has no AVPro and the player would skip it.
            ((int[])a.Bag[AsoK.BAG_I])[AsoK.I_IN_EDITOR] = 0;
            AsoShellRig.Forget(a.Spy);
            a.Call("SetLocalBackend", AsoK.BACKEND_AVPRO);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, a.I(AsoK.I_ACTIVE_BACKEND));
            string told = "BackendSwitchFailed " + AsoK.BACKEND_AVPRO;
            yield return AsoShellRig.Until(() => a.Count(told) == 1 && a.Local == AsoK.L_PLAYING && a.BackendPlays, 30, "the one before plays again");
            Assert.AreEqual(1, (int)second.GetProgramVariable("loadCount"));
            Assert.AreEqual(2, a.Loads);
            Assert.AreEqual(AsoK.BACKEND_UNITY, a.I(AsoK.I_ACTIVE_BACKEND));
            Assert.Greater(a.Position, 3f, "at the clock of the others");
            Assert.AreEqual(AsoK.BACKEND_AUTO, a.I(AsoK.I_LOCAL_BACKEND));
            Assert.AreEqual(AsoK.BACKEND_AUTO, (int)AsoUdonCall.Call(prefs, typeof(AsoPrefs), "_GetInt", AsoPrefs.KEY_BACKEND, -1), "the next visit starts with the one that works");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator EveryActionIsRefusedBelowItsTier()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A");
            yield return new EnterPlayMode();
            yield return EveryActionIsRefusedBelowItsTierInPlay();
        }

        private static IEnumerator EveryActionIsRefusedBelowItsTierInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Play();
            yield return a.Asks(AsoK.RES_OK, "Enqueue", new VRCUrl(OTHER), VRCUrl.Empty, "", 0);
            yield return a.Asks(AsoK.RES_OK, "AddSubtitleUrl", new VRCUrl("https://example.com/a.vtt"), "en");

            int[] tiers = new int[2 * AsoK.ACT_COUNT];
            a.Bag[AsoK.BAG_CFG_TIERS] = tiers;
            // Whoever added the media may set its title and subtitles, so it is set to nobody.
            ((int[])a.Bag[AsoK.BAG_I])[AsoK.I_ADDED_BY] = 0;
            VRCPlayerApi me = Networking.LocalPlayer;
            // Action, method, arguments. None of them changes the media id, which would make the next one stale.
            List<object[]> calls = new List<object[]>
            {
                new object[] { AsoK.ACT_PAUSE, "SetPaused", new object[] { true } },
                new object[] { AsoK.ACT_SEEK, "Seek", new object[] { 5f } },
                new object[] { AsoK.ACT_SPEED, "SetSpeed", new object[] { 1.25f } },
                new object[] { AsoK.ACT_AB, "SetAB", new object[] { 2f, 9f } },
                new object[] { AsoK.ACT_REPEAT, "SetRepeat", new object[] { AsoK.REPEAT_ALL } },
                new object[] { AsoK.ACT_SHUFFLE, "SetShuffle", new object[] { true } },
                new object[] { AsoK.ACT_VIDEO_MODE, "SetVideoMode", new object[] { AsoK.STEREO_OU, false, 0 } },
                new object[] { AsoK.ACT_BACKEND_HINT, "SetBackendHint", new object[] { AsoK.BACKEND_UNITY } },
                new object[] { AsoK.ACT_TITLE, "SetTitle", new object[] { "t" } },
                new object[] { AsoK.ACT_LOCK, "SetLocked", new object[] { false } },
                new object[] { AsoK.ACT_GRANT, "Grant", new object[] { me, true } },
                new object[] { AsoK.ACT_SUBTITLE, "AddSubtitleUrl", new object[] { new VRCUrl("https://example.com/b.vtt"), "nl" } },
                new object[] { AsoK.ACT_ENQUEUE, "Enqueue", new object[] { new VRCUrl(THIRD), VRCUrl.Empty, "", 0 } },
                new object[] { AsoK.ACT_QUEUE_CLEAR, "_QueueClear", new object[0] },
                new object[] { AsoK.ACT_RELOAD_ALL, "_ReloadForEveryone", new object[0] },
                new object[] { AsoK.ACT_PLAY_URL, "PlayUrl", new object[] { new VRCUrl(OTHER), VRCUrl.Empty } },
                new object[] { AsoK.ACT_ADVANCE, "Advance", new object[] { 1 } },
                new object[] { AsoK.ACT_STOP, "_StopMedia", new object[0] }
            };
            Func<VRCPlayerApi, bool> master = VRCPlayerApi._isMasterDelegate;
            Func<VRCPlayerApi, bool> instanceOwner = VRCPlayerApi._isInstanceOwnerDelegate;
            try
            {
                int tier = 0;
                VRCPlayerApi._isMasterDelegate = p => tier == AsoK.TIER_MASTER;
                VRCPlayerApi._isInstanceOwnerDelegate = p => tier == AsoK.TIER_INSTANCE_OWNER;
                foreach (int held in new[] { AsoK.TIER_EVERYONE, AsoK.TIER_MASTER, AsoK.TIER_INSTANCE_OWNER })
                {
                    tier = held;
                    Roster(a, me);
                    Assert.AreEqual(held, a.Call("get_LocalTier"));
                    Assert.AreEqual(held, a.Call("TierOf", me));
                    foreach (object[] call in calls)
                    {
                        int action = (int)call[0];
                        for (int needed = held; needed <= Math.Min(held + 1, AsoK.TIER_ALLOWLIST); needed++)
                        {
                            string what = call[1] + " at tier " + held + " when it needs " + needed;
                            for (int i = 0; i < tiers.Length; i++) tiers[i] = AsoK.TIER_EVERYONE;
                            tiers[action] = needed;
                            Assert.AreEqual(needed <= held, a.Call("CanDo", action), what);
                            if (needed <= held) continue;
                            string before = a.Shared();
                            Assert.AreEqual(AsoK.RES_PERMISSION, a.Ask((string)call[1], (object[])call[2]), what);
                            Assert.AreEqual(AsoK.RES_PERMISSION, a.Call("get_LastRefusal"), what);
                            Assert.AreEqual(before, a.Shared(), what);
                        }
                    }
                }

                tier = AsoK.TIER_INSTANCE_OWNER;
                Roster(a, me);
                for (int i = 0; i < tiers.Length; i++) tiers[i] = i < AsoK.ACT_COUNT ? AsoK.TIER_EVERYONE : AsoK.TIER_MASTER;
                Assert.AreEqual(AsoK.RES_OK, a.Ask("SetLocked", true));
                Assert.AreEqual(1, a.Count("LockChanged True"));
                Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 10f), "the lock does not stop its keeper");
                tier = AsoK.TIER_EVERYONE;
                Roster(a, me);
                Assert.AreEqual(false, a.Call("CanDo", AsoK.ACT_SEEK));
                Assert.AreEqual(AsoK.RES_LOCKED, a.Ask("Seek", 20f));
                Assert.AreEqual(AsoK.RES_LOCKED, a.Ask("PlayUrl", new VRCUrl(OTHER), VRCUrl.Empty));
                tier = AsoK.TIER_INSTANCE_OWNER;
                Roster(a, me);
                Assert.AreEqual(AsoK.RES_OK, a.Ask("SetLocked", false));
                Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 20f));

                // A grant changes what a viewer may do, so it raises an event like the lock does.
                for (int granted = 1; granted >= 0; granted--)
                {
                    AsoShellRig.Forget(a.Spy);
                    Assert.AreEqual(AsoK.RES_OK, a.Ask("Grant", me, granted != 0));
                    Assert.AreEqual(1, a.Count("LockChanged False"), "granted " + granted);
                }
            }
            finally
            {
                VRCPlayerApi._isMasterDelegate = master;
                VRCPlayerApi._isInstanceOwnerDelegate = instanceOwner;
            }
        }

        private static void Roster(AsoShellRig rig, VRCPlayerApi me)
        {
            rig.Player.RunEvent("_onMasterTransferred", ("newMaster", me));
        }

        private static object StoreCall(UdonBehaviour store, string method, params object[] args)
        {
            Type type = ((UdonSharp.UdonSharpProgramAsset)store.programSource).sourceCsScript.GetClass();
            return AsoUdonCall.Call(store, type, method, args);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator WhatArrivesBeforeStartIsKeptAndHaltsNothing()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p => p.Root.SetActive(false));
            yield return new EnterPlayMode();
            yield return WhatArrivesBeforeStartIsKeptAndHaltsNothingInPlay();
        }

        private static IEnumerator WhatArrivesBeforeStartIsKeptAndHaltsNothingInPlay()
        {
            yield return null;
            AsoShellRig a = new AsoShellRig("A");
            a.Root.SetActive(true);
            Assert.IsNull(a.Bag, "Start has not run");

            a.Player.SetProgramVariable("mediaId", 77);
            a.Player.SetProgramVariable("urlMain", new VRCUrl(AsoShellRig.MAIN));
            a.Player.SetProgramVariable("title", "from the network");
            a.Player.SetProgramVariable("phase", (byte)AsoK.PHASE_LOADING);
            a.Player.SetProgramVariable("authId", 5);
            a.Player.SetProgramVariable("authSeq", 3);
            a.Player.SetProgramVariable("rev", 9);
            a.Player.SetProgramVariable("speed", 1f);
            foreach (UdonBehaviour udon in new[] { a.Queue, a.Player })
            {
                Assert.IsTrue(udon.RunEventAdvanced("_onDeserialization", true, true, ("result", default(DeserializationResult))));
            }
            Assert.IsNotNull(a.Bag, "an entry point initialises the player");
            Assert.AreEqual(77, ((int[])a.Bag[AsoK.BAG_RX_I])[AsoK.I_MEDIA_ID]);

            foreach (MethodInfo method in NetMethods())
            {
                AsoShellRig.SendNetworkEvent(a.Player, NetworkEventTarget.All, method.Name, Arguments(method));
            }
            Assert.IsTrue(a.Player.enabled);
            yield return a.Acting();
            Assert.IsTrue((bool)a.Call("get_IsAuthority"));
            yield return a.Play(OTHER);
        }

        private static List<MethodInfo> NetMethods()
        {
            List<MethodInfo> methods = new List<MethodInfo>();
            foreach (MethodInfo method in typeof(AsoPlayer).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                if (method.IsDefined(typeof(NetworkCallableAttribute), false)) methods.Add(method);
            }
            Assert.AreEqual(29, methods.Count);
            return methods;
        }

        private static object[] Arguments(MethodInfo method)
        {
            ParameterInfo[] parameters = method.GetParameters();
            object[] values = new object[parameters.Length];
            for (int i = 0; i < values.Length; i++)
            {
                Type type = parameters[i].ParameterType;
                values[i] = type == typeof(VRCUrl) ? new VRCUrl("https://example.com/net") : type == typeof(string) ? "x" : Activator.CreateInstance(type);
            }
            return values;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheNetworkSurfaceLetsNobodyIn()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A");
            yield return new EnterPlayMode();
            yield return TheNetworkSurfaceLetsNobodyInInPlay();
        }

        private static IEnumerator TheNetworkSurfaceLetsNobodyInInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Play();
            string before = a.Shared();
            int media = a.I(AsoK.I_MEDIA_ID);

            // Any client can send every exported event without parameters to a synced behaviour.
            LogAssert.ignoreFailingMessages = true;
            int sent = 0;
            foreach (UdonBehaviour udon in a.Synced().Keys)
            {
                foreach (string name in udon.GetPrograms())
                {
                    if (udon.GetNetworkCallingMetadata(name) != null) continue;
                    udon.SendCustomNetworkEvent(NetworkEventTarget.All, name);
                    sent++;
                }
            }
            LogAssert.ignoreFailingMessages = false;
            Assert.Greater(sent, 100);
            Assert.AreEqual(before, a.Shared());
            Assert.AreEqual(media, a.I(AsoK.I_MEDIA_ID));
            Assert.AreEqual(AsoK.L_PLAYING, a.Local);
            Assert.IsTrue(a.BackendPlays);

            // A network event of another behaviour that calls the request API is refused by the request itself.
            int calls = 0;
            AsoShellRig.InNetworkCall(Networking.LocalPlayer, () =>
            {
                foreach (MethodInfo method in typeof(AsoPlayer).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (method.ReturnType != typeof(int) || method.IsSpecialName || method.Name == "TierOf" || method.Name == "SubtitleAddedByAt") continue;
                    object[] args = Arguments(method, Networking.LocalPlayer);
                    Assert.AreEqual(-1, a.Request(method.Name, args), method.Name);
                    calls++;
                }
                foreach (string name in new[] { "_Play", "_Pause", "_PlayPause", "_Next", "_Previous", "_Stop", "_Lock", "_Unlock", "_RepeatOne", "_ShuffleOn", "_ClearAB" })
                {
                    a.Player.SendCustomEvent(name);
                }
            });
            Assert.AreEqual(25, calls);
            yield return AsoShellRig.Wait(0.5);
            Assert.AreEqual(before, a.Shared());

            // The same events outside a network call are allowed; graph buttons use them.
            a.Player.SendCustomEvent("_Pause");
            Assert.IsFalse(a.BackendPlays);
            a.Player.SendCustomEvent("_PlayPause");
            a.Player.SendCustomEvent("_RepeatAll");
            Assert.AreEqual(AsoK.REPEAT_ALL, a.Call("get_RepeatMode"));
            Assert.AreEqual(false, a.Call("get_IsPaused"));
        }

        private static object[] Arguments(MethodInfo method, VRCPlayerApi player)
        {
            ParameterInfo[] parameters = method.GetParameters();
            object[] values = new object[parameters.Length];
            for (int i = 0; i < values.Length; i++)
            {
                Type type = parameters[i].ParameterType;
                values[i] = type == typeof(VRCPlayerApi) ? player : type == typeof(VRCUrl) ? new VRCUrl(OTHER) : type == typeof(string) ? "x" : Activator.CreateInstance(type);
            }
            return values;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RequestsFromInsideCallbacksWaitTheirTurn()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                AsoListenerSpy second = p.Add<AsoListenerSpy>("Second");
                second.journal = p.Spy;
                second.prefix = "2:";
                p.Player.listeners = new AsoListener[] { p.Spy, null, second };
            });
            yield return new EnterPlayMode();
            yield return RequestsFromInsideCallbacksWaitTheirTurnInPlay();
        }

        private static IEnumerator RequestsFromInsideCallbacksWaitTheirTurnInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Acting();
            a.Spy.SetProgramVariable("nestLeft", 40);
            Assert.Greater(a.Request("PlayUrl", new VRCUrl(AsoShellRig.MAIN), VRCUrl.Empty), 0);
            yield return AsoShellRig.Until(() => a.Local == AsoK.L_PLAYING, 20, "plays");
            foreach (bool paused in new[] { true, false }) a.Request("SetPaused", paused);
            a.Request("Seek", 12f);
            a.Request("SetVideoMode", AsoK.STEREO_SBS, false, 0);
            // More than the rate limit allows, so some are refused, but each one gets exactly one answer.
            int nestedCount = (int)a.Spy.GetProgramVariable("nested") - (int)a.Spy.GetProgramVariable("nestedRefused");
            Assert.Greater(nestedCount, 20);
            yield return AsoShellRig.Until(() => a.I(AsoK.I_PENDING_COUNT) == 0, 30, "every request is answered");
            List<string> results = AsoShellRig.Entries(a.Spy).FindAll(e => e.StartsWith("RequestResult "));
            HashSet<string> answered = new HashSet<string>();
            foreach (string result in results) Assert.IsTrue(answered.Add(result.Split(',')[0]), result + " came twice");
            Assert.GreaterOrEqual(answered.Count, nestedCount);
            Assert.AreEqual(0, a.I(AsoK.I_INBOX_DROPPED));
            StringAssert.StartsWith("nested ", a.Title);
            a.Spy.SetProgramVariable("nestLeft", 0);

            // Both listeners hear the same events in the same order, the first listener always first.
            List<string> entries = AsoShellRig.Entries(a.Spy);
            Assert.AreEqual(0, entries.Count % 2);
            for (int i = 0; i < entries.Count; i += 2) Assert.AreEqual("2:" + entries[i], entries[i + 1], "entry " + i);

            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetAB", 0f, 0f));
            a.Call("_AddHook", a.Hook);
            a.Hook.SetProgramVariable("seekLeft", 1);
            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetSpeed", 1.25f));
            int nested = (int)a.Hook.GetProgramVariable("seekRequest");
            Assert.Greater(nested, 0);
            Assert.AreEqual(AsoK.RES_OK, a.ResultOf(nested), "a request from inside a hook is handled after the one it was asked about");
            Assert.AreEqual(2, a.Hook.GetProgramVariable("calls"));
            yield return AsoShellRig.Until(() => a.Position > 20f && a.Position < 23f, 5, "the seek of the hook");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HooksAndFiltersHaveTheLastWord()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                p.Player.hooks = new AsoHook[] { p.Hook };
                p.Player.urlFilters = new AsoUrlFilter[] { p.Filter };
                p.Filter.refuse = "forbidden";
            });
            yield return new EnterPlayMode();
            yield return HooksAndFiltersHaveTheLastWordInPlay();
        }

        private static IEnumerator HooksAndFiltersHaveTheLastWordInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Play();
            Assert.AreEqual(AsoK.ACT_PLAY_URL, a.Hook.GetProgramVariable("lastAction"));
            Assert.AreEqual(AsoShellRig.MAIN, a.Hook.GetProgramVariable("lastMain"));
            Assert.AreEqual(1, a.Hook.GetProgramVariable("lastCaller"));
            Assert.AreEqual(1, a.Filter.GetProgramVariable("lastCaller"));

            string before = a.Shared();
            int asked = (int)a.Hook.GetProgramVariable("calls");
            VRCUrl forbidden = new VRCUrl("https://example.com/forbidden.mp4");
            Assert.AreEqual(AsoK.RES_FILTER, a.Ask("PlayUrl", forbidden, VRCUrl.Empty));
            yield return a.Asks(AsoK.RES_FILTER, "Enqueue", forbidden, VRCUrl.Empty, "", 0);
            yield return a.Asks(AsoK.RES_FILTER, "EnqueueWithSubtitle", new VRCUrl(OTHER), VRCUrl.Empty, "", 0, forbidden, "en");
            yield return a.Asks(AsoK.RES_FILTER, "AddSubtitleUrl", forbidden, "en");
            Assert.AreEqual(asked, a.Hook.GetProgramVariable("calls"), "a hook is not asked about what a filter refused");
            Assert.AreEqual(before, a.Shared());

            a.Hook.SetProgramVariable("vetoAction", AsoK.ACT_SEEK);
            Assert.AreEqual(AsoK.RES_HOOK, a.Ask("Seek", 42f));
            Assert.AreEqual(42f, a.Hook.GetProgramVariable("lastValue"));
            Assert.AreEqual(before, a.Shared());
            Assert.AreEqual(AsoK.RES_OK, a.Ask("SetSpeed", 1.25f), "the veto of one call does not stick to the next");

            yield return a.Asks(AsoK.RES_OK, "Enqueue", new VRCUrl(OTHER), VRCUrl.Empty, "", 0);
            int entry = a.QueueIds[a.QueueIds.Length - 1];
            Assert.AreEqual(entry, a.Hook.GetProgramVariable("lastId"));
            a.Hook.SetProgramVariable("vetoAction", AsoK.ACT_QUEUE_REMOVE_OWN);
            yield return a.Asks(AsoK.RES_HOOK, "QueueRemove", entry);
            Assert.AreEqual(entry, a.Hook.GetProgramVariable("lastId"));

            // Lets the rate limit of the player recover.
            yield return AsoShellRig.Wait(5.0);
            a.Call("_RemoveHook", a.Hook);
            a.Call("_RemoveUrlFilter", a.Filter);
            yield return a.Asks(AsoK.RES_OK, "QueueRemove", entry);
            Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 42f));
            Assert.AreEqual(AsoK.RES_OK, a.Ask("PlayUrl", forbidden, VRCUrl.Empty));
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AFailedLoadIsRetriedThroughTheScheduler()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p => p.Backend.outcomes = new[] { 3, 3, AsoBackendSim.OUTCOME_READY });
            yield return new EnterPlayMode();
            yield return AFailedLoadIsRetriedThroughTheSchedulerInPlay();
        }

        private static IEnumerator AFailedLoadIsRetriedThroughTheSchedulerInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Acting();
            Assert.AreEqual(AsoK.RES_OK, a.Ask("PlayUrl", new VRCUrl(AsoShellRig.MAIN), VRCUrl.Empty));
            List<double> loads = new List<double>();
            double limit = Time.realtimeSinceStartupAsDouble + 90.0;
            while (a.Local != AsoK.L_PLAYING && Time.realtimeSinceStartupAsDouble < limit)
            {
                if (a.Loads > loads.Count) loads.Add(Time.realtimeSinceStartupAsDouble);
                yield return null;
            }
            Assert.AreEqual(3, a.Loads);
            Assert.AreEqual(AsoK.L_PLAYING, a.Local);
            Assert.AreEqual(2, a.Count("Retry " + AsoK.FAIL_PLAYER));
            Assert.AreEqual(0, a.Count("Error"));
            for (int i = 1; i < loads.Count; i++) Assert.GreaterOrEqual(loads[i] - loads[i - 1], 5.2, "every load waits for its slot");
            Assert.AreEqual(0, a.Scheduler.GetProgramVariable("PendingCount"));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ReloadStartsMediaThatFailedForEveryoneAgain()
        {
            AsoShellRig.NewScene();
            // Access denied stops at once, so the media fails after one load.
            AsoShellRig.Build("A", p => p.Backend.outcomes = new[] { 2, AsoBackendSim.OUTCOME_READY });
            yield return new EnterPlayMode();
            yield return ReloadStartsMediaThatFailedForEveryoneAgainInPlay();
        }

        private static IEnumerator ReloadStartsMediaThatFailedForEveryoneAgainInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return a.Acting();
            Assert.AreEqual(AsoK.RES_OK, a.Ask("PlayUrl", new VRCUrl(AsoShellRig.MAIN), VRCUrl.Empty));
            yield return AsoShellRig.Until(() => a.I(AsoK.I_PHASE) == AsoK.PHASE_FAILED, 30, "the media fails for everyone");
            a.Call("_ReloadLocal");
            yield return AsoShellRig.Until(() => a.Local == AsoK.L_PLAYING, 30, "it plays after the restart");
            Assert.AreEqual(2, a.Loads);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator DisablingTheRootLeavesOneTickChainAndTheMediaResumes()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p => p.Audio.bgmSources = new[] { new GameObject("Music").AddComponent<AudioSource>() });
            yield return new EnterPlayMode();
            yield return DisablingTheRootLeavesOneTickChainAndTheMediaResumesInPlay();
        }

        private static IEnumerator DisablingTheRootLeavesOneTickChainAndTheMediaResumesInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            AudioSource music = GameObject.Find("Music").GetComponent<AudioSource>();
            yield return a.Play();
            Assert.AreEqual(1, a.Count("AuthorityChanged"), "one authority from the start");
            Assert.AreEqual(1, a.Count("AuthorityChanged 1"));
            Assert.AreEqual(0f, music.volume, "the music of the world makes room");

            int[] ticks = new int[1];
            yield return CountTicks(a, 5.0, ticks);
            int normal = ticks[0];
            Assert.That(normal, Is.InRange(8, 11), "one tick per half second");

            for (int i = 0; i < 4; i++)
            {
                a.Root.SetActive(false);
                yield return null;
                a.Root.SetActive(true);
                yield return null;
            }
            yield return CountTicks(a, 5.0, ticks);
            Assert.That(ticks[0], Is.InRange(8, 11), "one chain, however often it was switched");

            a.Root.SetActive(false);
            yield return AsoShellRig.Wait(4.0);
            Assert.AreEqual(1f, music.volume, "a player that is off is not heard");
            a.Root.SetActive(true);
            yield return CountTicks(a, 5.0, ticks);
            Assert.That(ticks[0], Is.InRange(8, 12), "one chain after four seconds off");
            Assert.IsTrue(a.Acts, "an owner that comes back acts again");
            yield return AsoShellRig.Until(() => a.Local == AsoK.L_PLAYING && a.BackendPlays, 20, "plays again");
            Assert.AreEqual(a.Position, (float)a.Call("get_SharedPosition"), 1f);
            Assert.AreEqual(0f, music.volume);

            // A pump that never ends looks from outside like a kernel that takes no tick.
            a.Player.SetProgramVariable("_inPump", true);
            yield return CountTicks(a, 10.0, ticks);
            a.Player.SetProgramVariable("_inPump", false);
            Assert.That(ticks[0], Is.InRange(17, 21), "the chain does not depend on the kernel");

            yield return a.Asks(AsoK.RES_OK, "Seek", 58.5f);
            yield return AsoShellRig.Until(() => a.I(AsoK.I_PHASE) == AsoK.PHASE_ENDED, 20, "ends");
            a.Call("_PlayPause");
            yield return AsoShellRig.Until(() => a.Local == AsoK.L_PLAYING && a.Position < 10f, 5, "one button replays what ended");
        }

        private static IEnumerator CountTicks(AsoShellRig rig, double seconds, int[] count)
        {
            count[0] = 0;
            double due = (double)rig.Player.GetProgramVariable("_tickDue");
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (Time.realtimeSinceStartupAsDouble < limit)
            {
                double now = (double)rig.Player.GetProgramVariable("_tickDue");
                if (now != due) count[0]++;
                due = now;
                yield return null;
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OwnerEdgeCasesHaltNothing()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A");
            yield return new EnterPlayMode();
            yield return OwnerEdgeCasesHaltNothingInPlay();
        }

        private static IEnumerator OwnerEdgeCasesHaltNothingInPlay()
        {
            AsoShellRig a = new AsoShellRig("A");
            yield return AsoShellRig.Until(() => a.Bag != null, 5, "started");

            // Owner, but its claim is not confirmed yet: nothing is sent, and the request completes once it acts.
            Assert.IsFalse(a.Acts);
            int request = a.Request("SetRepeat", AsoK.REPEAT_ALL);
            Assert.Greater(request, 0);
            Assert.AreEqual(-1, a.ResultOf(request));
            yield return AsoShellRig.Until(() => a.ResultOf(request) == AsoK.RES_OK, 15, "the early request is answered");
            Assert.IsTrue(a.Acts);
            yield return a.Play();

            a.Player.SetProgramVariable("testOwnerId", -1);
            for (int i = 0; i < 5; i++)
            {
                a.Player.SendCustomEvent("_T_Pump");
                a.Player.RunEvent("_onMasterTransferred", ("newMaster", Networking.LocalPlayer));
                yield return null;
            }
            Assert.AreNotEqual(AsoK.R_AUTHORITY, a.I(AsoK.I_ROLE), "nobody owns the player");
            Assert.IsTrue(a.BackendPlays);
            a.Player.SetProgramVariable("testOwnerId", 0);
            yield return AsoShellRig.Until(() => a.Acts, 20, "acts again");

            ClientSimMain.SpawnRemotePlayer("Guest");
            yield return null;
            VRCPlayerApi guest = VRCPlayerApi.AllPlayers[1];
            Assert.IsTrue((bool)a.Call("IsGranted", guest.playerId) == false);
            Assert.AreEqual(2, a.I(AsoK.I_ROSTER_COUNT));
            Assert.AreEqual(AsoK.RES_OK, a.Ask("Grant", guest, true));
            Assert.AreEqual(true, a.Call("IsGranted", guest.playerId));
            ClientSimMain.RemovePlayer(guest);
            yield return null;
            Assert.IsFalse(Utilities.IsValid(guest));
            Assert.AreEqual(1, a.I(AsoK.I_ROSTER_COUNT));

            a.Player.RunEvent("_onPlayerLeft", ("player", guest));
            a.Player.RunEvent("_onPlayerSuspendChanged", ("player", guest));
            a.Player.RunEvent("_onOwnershipTransferred", ("player", guest));
            a.Player.RunEvent("_onOwnershipRequest", ("requestingPlayer", guest), ("requestedOwner", guest));
            Assert.AreEqual(false, a.Player.GetProgramVariable("__returnValue"));
            Assert.AreEqual(AsoK.RES_OK, a.Ask("Seek", 10f), "the program still runs");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator PlaybackCrossesTheWrapOfTheServerClock()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p => p.Root.SetActive(false));
            yield return new EnterPlayMode();
            yield return PlaybackCrossesTheWrapOfTheServerClockInPlay();
        }

        private static IEnumerator PlaybackCrossesTheWrapOfTheServerClockInPlay()
        {
            yield return null;
            Func<double> clock = Networking._GetServerTimeInSeconds;
            Func<double, double, double> delta = Networking._CalculateServerDeltaTime;
            try
            {
                double start = Sim.SimClock.StartBeforeWrap(12.0) - Time.realtimeSinceStartupAsDouble;
                Networking._GetServerTimeInSeconds = () => Sim.SimClock.Wrap(start + Time.realtimeSinceStartupAsDouble);
                Networking._CalculateServerDeltaTime = AsoTime.ModelDelta;
                AsoShellRig a = new AsoShellRig("A");
                a.Root.SetActive(true);
                yield return a.Play();
                Assert.Greater(Networking.GetServerTimeInSeconds(), 0.0, "the media starts before the wrap");
                yield return AsoShellRig.Until(() => Networking.GetServerTimeInSeconds() < 0.0, 20, "the clock wraps");
                int seeks = (int)a.Backend.GetProgramVariable("seekCount");
                yield return AsoShellRig.Wait(3.0);
                Assert.AreEqual(a.Position, (float)a.Call("get_SharedPosition"), 0.5f);
                Assert.AreEqual(seeks, a.Backend.GetProgramVariable("seekCount"), "the wrap moves nobody");
                Assert.AreEqual(AsoK.L_PLAYING, a.Local);
            }
            finally
            {
                Networking._GetServerTimeInSeconds = clock;
                Networking._CalculateServerDeltaTime = delta;
            }
        }
    }
}
