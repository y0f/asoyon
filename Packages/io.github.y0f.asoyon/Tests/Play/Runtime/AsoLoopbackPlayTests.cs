using System;
using System.Collections;
using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Two compiled players that communicate only through typed events and synced variables.
    public class AsoLoopbackPlayTests
    {
        private const string OTHER = "https://example.com/other.mp4";
        private const string THIRD = "https://example.com/third.mp4";

        [UnityTearDown]
        public IEnumerator Leave()
        {
            // A failed assertion does not run the end of a using block inside an iterator.
            if (AsoLoopback.Open != null) AsoLoopback.Open.Dispose();
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            AsoShellRig.RestoreScene();
        }

        private static void Build()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", Change);
            AsoShellRig.Build("B", Change);
            GameObject.Find("B").SetActive(false);
        }

        private static void Change(AsoShellRig.Parts p)
        {
            AsoContent content = p.Add<AsoContent>("Content");
            content.listName = new[] { "list" };
            content.listStart = new[] { 0, 2 };
            content.trackMain = new[] { new VRCUrl(OTHER), new VRCUrl(THIRD) };
            content.trackAlt = new[] { VRCUrl.Empty, VRCUrl.Empty };
            content.trackTitle = new[] { "one", "two" };
            content.trackFlags = new byte[2];
            p.Player.content = content;
            p.Player.cfgI[AsoK.CI_LOCK_TIER] = AsoK.TIER_GRANTED;
        }

        private static IEnumerator Both(AsoLoopback net)
        {
            yield return net.A.Play();
            yield return net.Join();
            yield return AsoShellRig.Until(() => net.B.Local == AsoK.L_PLAYING, 20, "the late joiner plays");
        }

        // The shared state is equal on both sides, stamps included, and nothing waits to be sent.
        private static IEnumerator Same(AsoLoopback net, string what)
        {
            yield return AsoShellRig.Until(() => net.A.Shared() == net.B.Shared()
                && Array.TrueForAll(new[] { AsoK.I_REV, AsoK.I_QREV, AsoK.I_HREV }, i => net.A.I(i) == net.B.I(i)), 12, "both hold the same state after " + what);
            Assert.AreEqual(State(net.A), State(net.B), "what the viewer made of it after " + what);
        }

        // Read from the bag, so that a synced variable that is applied to the wrong slot or not at all is found.
        private static string State(AsoShellRig rig)
        {
            int[] numbers =
            {
                AsoK.I_MEDIA_ID, AsoK.I_ENTRY_ID, AsoK.I_ADDED_BY, AsoK.I_PHASE, AsoK.I_DURATION_SRC, AsoK.I_DISC_SEQ, AsoK.I_FLAGS,
                AsoK.I_LIST_INDEX, AsoK.I_TRACK_INDEX, AsoK.I_SHUFFLE_SEED, AsoK.I_RELOAD_SEQ, AsoK.I_HIST_CURSOR, AsoK.I_FAIL_REASON,
                AsoK.I_AUTH_ID, AsoK.I_AUTH_SEQ, AsoK.I_REV, AsoK.I_QREV_SEEN, AsoK.I_QREV, AsoK.I_QAUTH_ID, AsoK.I_REV_SEEN,
                AsoK.I_QPLAYING_ID, AsoK.I_HREV, AsoK.I_HAUTH_ID, AsoK.I_HLAST_MEDIA_ID
            };
            int[] doubles = { AsoK.D_ANCHOR_SERVER, AsoK.D_ANCHOR_MEDIA };
            int[] floats =
            {
                AsoK.D_START_DELAY, AsoK.D_SPEED, AsoK.D_DURATION, AsoK.D_AB_START, AsoK.D_AB_END
            };
            int[] arrays =
            {
                AsoK.BAG_U, AsoK.BAG_S, AsoK.BAG_SUB_URL, AsoK.BAG_SUB_LANG, AsoK.BAG_SUB_BY, AsoK.BAG_GRANTS,
                AsoK.BAG_Q_ID, AsoK.BAG_Q_MAIN, AsoK.BAG_Q_ALT, AsoK.BAG_Q_TITLE, AsoK.BAG_Q_BY, AsoK.BAG_Q_FLAGS, AsoK.BAG_Q_SUB, AsoK.BAG_Q_SUBLANG,
                AsoK.BAG_H_ID, AsoK.BAG_H_MAIN, AsoK.BAG_H_ALT, AsoK.BAG_H_TITLE, AsoK.BAG_H_BY, AsoK.BAG_H_FLAGS, AsoK.BAG_H_SUB, AsoK.BAG_H_SUBLANG
            };
            List<string> lines = new List<string>();
            foreach (int i in numbers) lines.Add("I" + i + "=" + rig.I(i));
            foreach (int i in doubles) lines.Add("D" + i + "=" + ((double[])rig.Bag[AsoK.BAG_D])[i].ToString("R"));
            foreach (int i in floats) lines.Add("D" + i + "=" + ((float)((double[])rig.Bag[AsoK.BAG_D])[i]).ToString("R"));
            foreach (int i in arrays)
            {
                List<string> items = new List<string>();
                foreach (object item in (Array)rig.Bag[i]) items.Add(item is VRCUrl url ? url.Get() : Convert.ToString(item));
                lines.Add("B" + i + "=" + string.Join(",", items));
            }
            return string.Join("\n", lines);
        }

        private static IEnumerator Together(AsoLoopback net, string what)
        {
            yield return AsoShellRig.Until(() => net.A.Url == net.B.Url && net.A.Local == AsoK.L_PLAYING && net.B.Local == AsoK.L_PLAYING
                && Math.Abs(net.A.Position - net.B.Position) < 0.4f, 20, "both play the same moment after " + what);
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator EveryRequestOfAViewerTravelsAndComesBack()
        {
            Build();
            yield return new EnterPlayMode();
            yield return EveryRequestOfAViewerTravelsAndComesBackInPlay();
        }

        private static IEnumerator EveryRequestOfAViewerTravelsAndComesBackInPlay()
        {
            using (AsoLoopback net = new AsoLoopback(new AsoShellRig("A"), new AsoShellRig("B")))
            {
                yield return Both(net);
                AsoShellRig a = net.A;
                AsoShellRig b = net.B;
                yield return Together(net, "joining");
                Assert.AreEqual(1, a.Loads);
                Assert.AreEqual(1, b.Loads);
                Assert.AreEqual(1, b.Count("MediaChanged"));
                Assert.AreEqual(1, ((VRCPlayerApi)b.Call("get_Authority")).playerId);

                yield return a.Asks(AsoK.RES_OK, "Grant", net.PlayerB, true);
                yield return Same(net, "a grant");
                Assert.AreEqual(AsoK.TIER_GRANTED, b.Call("get_LocalTier"));

                // Every request once, in an order in which each one has an effect.
                yield return Asked(net, "SetPaused", true);
                Assert.IsFalse(a.BackendPlays);
                yield return AsoShellRig.Until(() => !b.BackendPlays, 3, "the asker pauses with the rest");
                yield return Asked(net, "SetPaused", false);
                yield return Asked(net, "Seek", 20f);
                yield return Together(net, "a seek");
                Assert.Greater(b.Position, 19f);
                yield return Asked(net, "SetSpeed", 1.25f);
                yield return Asked(net, "SetRepeat", AsoK.REPEAT_ALL);
                yield return Asked(net, "SetRepeat", AsoK.REPEAT_NONE);
                yield return Asked(net, "SetShuffle", true);
                yield return Asked(net, "SetShuffle", false);
                yield return Asked(net, "SetAB", 10f, 40f);
                yield return Asked(net, "SetVideoMode", AsoK.STEREO_OU, false, AsoK.PROJECTION_180);
                yield return Asked(net, "SetTitle", "A title with \u00e9 and \u65e5\u672c");
                Assert.AreEqual("A title with \u00e9 and \u65e5\u672c", a.Title);
                yield return Asked(net, "AddSubtitleUrl", new VRCUrl("https://example.com/a.vtt"), "en");
                Assert.AreEqual(1, a.Call("get_SubtitleUrlCount"));
                yield return Asked(net, "RemoveSubtitleUrl", 0);
                yield return Asked(net, "Enqueue", new VRCUrl(OTHER), VRCUrl.Empty, "other", 0);
                yield return Asked(net, "EnqueueWithSubtitle", new VRCUrl(THIRD), VRCUrl.Empty, "third", 0, new VRCUrl("https://example.com/c.vtt"), "nl");
                yield return Asked(net, "Enqueue", new VRCUrl(AsoShellRig.MAIN), VRCUrl.Empty, "again", 0);
                yield return Asked(net, "Enqueue", new VRCUrl(OTHER), VRCUrl.Empty, "", 0);
                yield return Asked(net, "SetQueueTitle", b.QueueIds[3], "Found later");
                Assert.AreEqual("Found later", ((string[])a.Bag[AsoK.BAG_Q_TITLE])[AsoQueue.IndexOf(a.Bag, b.QueueIds[3])]);
                yield return Asked(net, "QueueRemove", b.QueueIds[3]);
                yield return Asked(net, "QueueMove", b.QueueIds[2], b.QueueIds[0]);
                yield return Asked(net, "QueueRemove", b.QueueIds[0]);
                yield return Asked(net, "SetBackendHint", AsoK.BACKEND_UNITY);
                yield return Asked(net, "_ReloadForEveryone");
                yield return Together(net, "a reload for everyone");
                yield return Asked(net, "PlayEntry", b.QueueIds[1]);
                yield return Together(net, "an entry of the queue");
                Assert.AreEqual(THIRD, a.Url);
                yield return Asked(net, "Advance", 1);
                Assert.AreEqual(OTHER, a.Url);
                yield return Asked(net, "Enqueue", new VRCUrl(THIRD), VRCUrl.Empty, "third", 0);
                yield return Asked(net, "_QueueClear");
                yield return Asked(net, "PlayTrack", 0, 1);
                yield return Together(net, "a track");
                Assert.AreEqual(THIRD, a.Url);
                yield return Asked(net, "PlayUrl", new VRCUrl(OTHER), VRCUrl.Empty);
                yield return Together(net, "a new address");
                yield return Asked(net, "SetLocked", true);
                yield return Asked(net, "Seek", 5f);
                yield return Asked(net, "Grant", net.PlayerB, false);
                Assert.AreEqual(AsoK.RES_LOCKED, b.Ask("Seek", 9f), "refused before anything is sent");
                yield return a.Asks(AsoK.RES_OK, "SetLocked", false);
                yield return Same(net, "the end of the lock");
                yield return Asked(net, "_StopMedia");
                Assert.AreEqual(AsoK.L_NONE, a.Local);
                yield return AsoShellRig.Until(() => b.Local == AsoK.L_NONE, 3, "the viewer stops too");

                HashSet<string> sent = new HashSet<string>(net.Events);
                foreach (System.Reflection.MethodInfo method in typeof(AsoPlayer).GetMethods())
                {
                    if (method.Name.StartsWith("NetReq", StringComparison.Ordinal)) Assert.IsTrue(sent.Contains("B " + method.Name), method.Name + " was sent");
                }
                Assert.IsTrue(sent.Contains("A NetAck"));
                Assert.IsTrue(sent.Contains("B NetReport"));
                Assert.IsFalse(net.Events.Exists(e => e.StartsWith("A NetReq", StringComparison.Ordinal)), "the authority asks itself without the network");
            }
        }

        private static IEnumerator Asked(AsoLoopback net, string method, params object[] args)
        {
            // Stays below the rate limit of ten requests per player in five seconds.
            yield return AsoShellRig.Wait(0.6);
            yield return net.B.Asks(AsoK.RES_OK, method, args);
            yield return Same(net, method);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ALostStateIsMadeGood()
        {
            Build();
            yield return new EnterPlayMode();
            yield return ALostStateIsMadeGoodInPlay();
        }

        private static IEnumerator ALostStateIsMadeGoodInPlay()
        {
            using (AsoLoopback net = new AsoLoopback(new AsoShellRig("A"), new AsoShellRig("B")))
            {
                yield return Both(net);
                yield return Together(net, "joining");
                yield return Same(net, "joining");
                net.LoseStates = 1;
                Assert.AreEqual(AsoK.RES_OK, net.A.Ask("Seek", 40f));
                yield return AsoShellRig.Until(() => net.LoseStates == 0, 5, "the state goes out");
                Assert.AreNotEqual(net.A.Shared(), net.B.Shared());
                yield return AsoShellRig.Until(() => net.A.Shared() == net.B.Shared(), 20, "the viewer notices from the heartbeat and asks");
                yield return Together(net, "the repair");
                Assert.Greater(net.B.Position, 39f);
                Assert.Contains("A NetBeat", net.Events);
                Assert.Contains("B NetSyncPlease", net.Events);
            }
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator OwnershipMovesAndPlaybackGoesOn()
        {
            Build();
            yield return new EnterPlayMode();
            yield return OwnershipMovesAndPlaybackGoesOnInPlay();
        }

        private static IEnumerator OwnershipMovesAndPlaybackGoesOnInPlay()
        {
            using (AsoLoopback net = new AsoLoopback(new AsoShellRig("A"), new AsoShellRig("B")))
            {
                yield return Both(net);
                yield return Together(net, "joining");
                yield return net.A.Asks(AsoK.RES_OK, "Enqueue", new VRCUrl(OTHER), VRCUrl.Empty, "other", 0);
                yield return Same(net, "an entry");
                AsoShellRig.Forget(net.A.Spy);
                Assert.AreEqual(1, net.B.Count("AuthorityChanged"), "who joins hears of one authority");
                Assert.AreEqual(1, net.B.Count("AuthorityChanged " + net.PlayerA.playerId));
                AsoShellRig.Forget(net.B.Spy);
                net.SetOwner(net.PlayerB, net.A.Player.gameObject);
                yield return net.B.Acting();
                yield return Same(net, "the handover");
                Assert.AreEqual(AsoK.R_VIEWER, net.A.I(AsoK.I_ROLE));
                foreach (AsoShellRig rig in new[] { net.A, net.B })
                {
                    Assert.AreEqual(1, rig.Count("AuthorityChanged"), "one change of authority, told once: " + string.Join(" | ", AsoShellRig.Entries(rig.Spy)));
                    Assert.AreEqual(1, rig.Count("AuthorityChanged " + net.PlayerB.playerId));
                }
                Assert.AreEqual(net.PlayerB.playerId, ((VRCPlayerApi)net.A.Call("get_Authority")).playerId);
                Assert.AreEqual(1, net.A.Loads);
                Assert.AreEqual(1, net.B.Loads, "nobody loads again for a new authority");
                yield return Together(net, "the handover");

                yield return net.A.Asks(AsoK.RES_OK, "Seek", 30f);
                Assert.Contains("A NetReqSeek", net.Events);
                yield return Together(net, "a seek of the old authority");
                Assert.Greater(net.B.Position, 29f);
                yield return net.A.Asks(AsoK.RES_OK, "Seek", 58.5f);
                yield return AsoShellRig.Until(() => net.A.Url == OTHER && net.B.Url == OTHER, 30, "the new authority advances");
                yield return Together(net, "the advance");
                Assert.AreEqual(1, net.A.Count("End"), "both hear that the media ended");
                Assert.AreEqual(1, net.B.Count("End"));
            }
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ACallbackInsideANetworkEventMayAsk()
        {
            Build();
            yield return new EnterPlayMode();
            yield return ACallbackInsideANetworkEventMayAskInPlay();
        }

        private static IEnumerator ACallbackInsideANetworkEventMayAskInPlay()
        {
            using (AsoLoopback net = new AsoLoopback(new AsoShellRig("A"), new AsoShellRig("B")))
            {
                yield return Both(net);
                yield return Together(net, "joining");
                yield return net.A.Asks(AsoK.RES_OK, "Grant", net.PlayerB, true);
                yield return Same(net, "a grant");

                // The listener of the authority sends a request while the request of the viewer is handled.
                net.A.Spy.SetProgramVariable("nestOn", "Seek ");
                net.A.Spy.SetProgramVariable("nestLeft", 1);
                yield return net.B.Asks(AsoK.RES_OK, "Seek", 20f);
                yield return AsoShellRig.Until(() => net.B.Title == "nested 1", 5, "the title the authority's listener asked for");
                Assert.AreEqual(0, net.A.Spy.GetProgramVariable("nestedRefused"));

                // The listener of the viewer sends a request while the answer of the authority is handled.
                net.B.Spy.SetProgramVariable("nestOn", "RequestResult ");
                net.B.Spy.SetProgramVariable("nestLeft", 1);
                yield return net.B.Asks(AsoK.RES_OK, "SetSpeed", 1.25f);
                Assert.AreEqual(0, net.B.Spy.GetProgramVariable("nestedRefused"));
                yield return AsoShellRig.Until(() => net.B.I(AsoK.I_PENDING_COUNT) == 0, 5, "the request of the callback is answered");
            }
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator WhatTravelsIsShortAndWhatChangesIsTold()
        {
            Build();
            yield return new EnterPlayMode();
            yield return WhatTravelsIsShortAndWhatChangesIsToldInPlay();
        }

        private static IEnumerator WhatTravelsIsShortAndWhatChangesIsToldInPlay()
        {
            using (AsoLoopback net = new AsoLoopback(new AsoShellRig("A"), new AsoShellRig("B")))
            {
                yield return Both(net);
                yield return Together(net, "joining");
                yield return net.A.Asks(AsoK.RES_OK, "Grant", net.PlayerB, true);
                yield return Same(net, "a grant");
                string longText = new string('x', 100000);
                yield return Asked(net, "SetTitle", longText);
                yield return Asked(net, "Enqueue", new VRCUrl(OTHER), VRCUrl.Empty, longText, 0);
                yield return Asked(net, "EnqueueWithSubtitle", new VRCUrl(THIRD), VRCUrl.Empty, longText, 0, new VRCUrl("https://example.com/c.vtt"), longText);
                yield return Asked(net, "AddSubtitleUrl", new VRCUrl("https://example.com/a.vtt"), longText);
                Assert.AreEqual(longText.Substring(0, AsoK.TITLE_MAX), net.A.Title);
                Assert.LessOrEqual(net.LongestText, AsoK.TITLE_MAX, "no event carries more than the player keeps");

                net.CoreLast = true;
                yield return Asked(net, "Advance", 1);
                yield return Together(net, "the advance");
                int playing = net.B.I(AsoK.I_QPLAYING_ID);
                Assert.AreEqual(net.B.I(AsoK.I_ENTRY_ID), playing);
                Assert.AreNotEqual(0, playing);
                Assert.AreEqual(playing, net.B.Spy.GetProgramVariable("queuePlayingId"), "the queue without the entry that plays is news as well");
            }
        }
    }
}
