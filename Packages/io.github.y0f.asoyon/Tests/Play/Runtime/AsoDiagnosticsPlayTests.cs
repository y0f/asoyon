using System;
using System.Collections;
using System.Collections.Generic;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    // AsoDiagnostics as a compiled program, with an AsoPlayerSim for the player.
    public class AsoDiagnosticsPlayTests
    {
        private const string PKG = "Packages/io.github.y0f.asoyon/";
        private const int HOST = 2;
        private const int GUEST = 3;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        private static void Build(params string[] names)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AsoStrings strings = new GameObject("Strings").AddUdonSharpComponent<AsoStrings>();
            strings.table = AsoLocFiles.LoadTable(PKG + "Runtime/Localization", out strings.codes, out strings.names, out strings.draft);
            UdonSharpEditorUtility.CopyProxyToUdon(strings);
            foreach (string name in names)
            {
                GameObject sync = new GameObject("Player " + name);
                sync.transform.SetParent(new GameObject(name).transform);
                sync.AddComponent<UdonBehaviour>().programSource = AssetDatabase.LoadAssetAtPath<AbstractUdonProgramSource>(PKG + "Tests/Udon/AsoPlayerSim.asset");
                GameObject own = new GameObject("Diagnostics " + name);
                own.transform.SetParent(sync.transform.parent);
                AsoDiagnostics diagnostics = own.AddUdonSharpComponent<AsoDiagnostics>();
                diagnostics.strings = strings;
                diagnostics.version = "1.2.3";
                UdonSharpEditorUtility.CopyProxyToUdon(diagnostics);
            }
        }

        private static UdonBehaviour Player(string name) { return GameObject.Find("Player " + name).GetComponent<UdonBehaviour>(); }
        private static UdonBehaviour Diagnostics(string name) { return GameObject.Find("Diagnostics " + name).GetComponent<UdonBehaviour>(); }

        private static object Call(string name, string method, params object[] args)
        {
            return AsoUdonCall.Call(Diagnostics(name), typeof(AsoDiagnostics), method, args);
        }

        private static void Connect(string name, object[] bag)
        {
            Player(name).SetProgramVariable("simBag", bag);
            Player(name).SetProgramVariable("diagnostics", Diagnostics(name));
            Diagnostics(name).SetProgramVariable("player", Player(name));
        }

        private static IEnumerator Wait(double seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
        }

        private static object[] Playing()
        {
            object[] bag = C2Bag.New();
            C2Bag.Clock(bag, 7374.906, Time.realtimeSinceStartupAsDouble);
            C2Bag.Playing(bag, 412, 2480.0, 0.0);
            int[] bi = C2Bag.I(bag);
            double[] bd = C2Bag.D(bag);
            bi[AsoK.I_ROLE] = AsoK.R_VIEWER;
            bi[AsoK.I_HAS_STATE] = 1;
            bi[AsoK.I_FOLLOW_SHARED] = 1;
            bi[AsoK.I_APPLIED_MEDIA_ID] = 412;
            bi[AsoK.I_LOCAL] = AsoK.L_PLAYING;
            bi[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            bi[AsoK.I_ATTEMPT] = 1;
            bi[AsoK.I_DURATION_SRC] = AsoK.SRC_REPORTS;
            bi[AsoK.I_FLAGS] = AsoK.F_BOOTED | (AsoK.REPEAT_ALL << AsoK.F_REPEAT_SHIFT);
            bi[AsoK.I_OWNER_ID] = GUEST;
            bi[AsoK.I_AUTH_ID] = 3;
            bi[AsoK.I_AUTH_SEQ] = 17;
            bi[AsoK.I_REV] = bi[AsoK.I_BEAT_REV] = 88;
            bi[AsoK.I_QREV] = bi[AsoK.I_BEAT_QREV] = 41;
            bi[AsoK.I_HREV] = bi[AsoK.I_BEAT_HREV] = 12;
            ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://clips.example/talk.mp4");
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
            bd[AsoK.D_ANCHOR_MEDIA] = 767.4;
            bd[AsoK.D_START_DELAY] = 0.0;
            bd[AsoK.D_SAMPLE_POS] = 767.376;
            bd[AsoK.D_LOCAL_DURATION] = 2480.0;
            bd[AsoK.D_SAMPLE_DUR] = 2480.0;
            bd[AsoK.D_DUR_AT_READY] = 2480.0;
            bd[AsoK.D_TOL] = 0.3;
            bd[AsoK.D_SEEK_LEAD] = 0.42;
            bd[AsoK.D_BUFFER_SINCE] = AsoK.NO_TIME;
            bd[AsoK.D_LAST_OWNER_SIGNAL] = bd[AsoK.D_NOW_LOCAL] - 1.8;
            int[] pending = (int[])bag[AsoK.BAG_PEND_I];
            pending[AsoK.P_REQ_ID] = 2041;
            pending[AsoK.P_KIND] = AsoK.REQ_SEEK;
            pending[AsoK.P_TRIES] = 1;
            ((double[])bag[AsoK.BAG_PEND_D])[AsoK.PD_FIRST_SENT] = bd[AsoK.D_NOW_LOCAL] - 0.3;
            return bag;
        }

        private sealed class Compiled : IAsoLogSink
        {
            private readonly string _name;

            public Compiled(string name) { _name = name; }
            public void Step(object[] bag, int[] cmdI, double[] cmdD, int count) { Call(_name, "_OnStep", bag, cmdI, cmdD, count); }
            public void Request(object[] bag, int kind, int reqId) { Call(_name, "_OnRequest", bag, kind, reqId); }
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator TheCompiledProgramWritesTheLogsTheHarnessTestsJudge()
        {
            string[] runs = { "04-skip-race", "05-locked", "07-dead-url", "session" };
            List<string> names = new List<string>();
            foreach (string run in runs) for (int id = 1; id <= 4; id++) names.Add(run + id);
            Build(names.ToArray());
            yield return new EnterPlayMode();
            yield return null;
            foreach (string run in new[] { "04-skip-race", "05-locked", "07-dead-url", "session" })
            {
                List<List<string>> clients = AsoLogRuns.Record(run, id => new Compiled(run + id));
                string[] files = System.IO.Directory.GetFiles("Tools/harness/tests/logs/" + run, "c*.txt");
                Array.Sort(files);
                Assert.AreEqual(files.Length, clients.Count, run);
                SortedSet<string> stored = new SortedSet<string>();
                SortedSet<string> now = new SortedSet<string>();
                foreach (string file in files) foreach (string line in System.IO.File.ReadAllLines(file)) stored.Add(AsoLogRuns.Shape(line));
                foreach (List<string> lines in clients) foreach (string line in lines) now.Add(AsoLogRuns.Shape(line));
                CollectionAssert.AreEqual(stored, now, run);
            }
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ARollCallAsksOnceAndRecordsOnlyItsOwnAnswers()
        {
            Build("Host", "Viewer", "Refused");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(HOST, "Other", "Host", "Mirelle");
            object[] bag = Playing();
            Connect("Host", bag);
            Connect("Viewer", Playing());
            Connect("Refused", bag);

            Player("Refused").SetProgramVariable("simRollCallRefused", true);
            Diagnostics("Refused").SendCustomEvent("_StartRollCall");
            Assert.AreEqual(false, Call("Refused", "get_RollCallDone"));
            Assert.AreEqual(0, Call("Refused", "get_LogCount"));

            Diagnostics("Host").SendCustomEvent("_StartRollCall");
            Diagnostics("Host").SendCustomEvent("_StartRollCall");
            Assert.AreEqual(1, Player("Host").GetProgramVariable("rollCalls"), "one per ten seconds");
            int nonce = AsoUdonCall.ReceivedInt(Player("Host"), "nonce");
            Assert.AreNotEqual(0, nonce);
            Assert.AreEqual("\n~Waiting", Call("Host", "RollSummary", GUEST));

            Call("Viewer", "_OnRollCall", nonce);
            Assert.AreEqual(0, Player("Viewer").GetProgramVariable("rollReplies"), "RollCall returns before the answer");
            yield return Wait(3.4);
            UdonBehaviour viewer = Player("Viewer");
            Assert.AreEqual(1, viewer.GetProgramVariable("rollReplies"));
            Assert.AreEqual(nonce, AsoUdonCall.ReceivedInt(viewer, "nonce"));
            Assert.AreEqual(412, AsoUdonCall.ReceivedInt(viewer, "packedB"));
            int a = AsoUdonCall.ReceivedInt(viewer, "packedA");
            Assert.AreEqual(AsoK.L_PLAYING, a & 0xF);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, (a >> 8) & 3);
            Assert.AreEqual(1, (a >> 16) & 0xF);
            Assert.AreEqual(2 | (3 << 4), (a >> 20) & 0xFF, "version 1.2.3");
            Assert.AreEqual(0, a & ((1 << 28) | (1 << 29) | (1 << 30)));
            int c = AsoUdonCall.ReceivedInt(viewer, "packedC");
            Assert.AreEqual(-24, (c << 16) >> 16);
            Assert.AreEqual(15, (c >> 16) & 0xFF);
            string text = AsoUdonCall.Received(viewer, "text");
            StringAssert.IsMatch("^0x0 [A-Za-z-]+$", text);
            Assert.LessOrEqual(text.Length, 24);

            Call("Host", "_OnRollReply", 1, nonce + 1, a, 412, c, text);
            Assert.AreEqual(0, Call("Host", "get_RollAnswerCount"), "the answer to somebody else's call");
            Call("Host", "_OnRollReply", GUEST, nonce, a, 412, c, "1920x1080 en");
            Call("Host", "_OnRollReply", GUEST, nonce, a, 412, c, "1920x1080 en");
            Assert.AreEqual(1, Call("Host", "get_RollAnswerCount"), "one per player");
            Assert.AreEqual(true, Call("Host", "RollAnswered", GUEST));
            Assert.AreEqual(false, Call("Host", "RollAnswered", 1));
            Assert.AreEqual("PC \u00B7 AVPro \u00B7 1920\u00D71080\nPlaying", Call("Host", "RollSummary", GUEST));

            yield return Wait(3.0);
            Assert.AreEqual(true, Call("Host", "get_RollCallDone"));
            Call("Host", "_OnRollReply", 1, nonce, a, 412, c, text);
            Assert.AreEqual(false, Call("Host", "RollAnswered", 1), "too late");
            C2Bag.Roster(bag, 1, HOST, GUEST);
            Assert.AreEqual("", Call("Host", "RollSummary", 1));
            C2Bag.SetRs(bag, 1, AsoK.RS_FLAGS, AsoK.RF_SUSPENDED);
            Assert.AreEqual("suspended", Call("Host", "RollSummary", 1));
            string line = (string)Call("Host", "LogLine", 0);
            StringAssert.EndsWith("id=3 media=412 state=L_PLAYING class=NONE err=-24 seeks=0", line);
        }

        // state, class, platform, flags, attempt, media, error in ms, seeks, what the host reads
        private static readonly object[][] Answers =
        {
            new object[] { AsoK.L_STOPPED, AsoK.FAIL_BLOCKED, AsoK.PLATFORM_PC, 0, 1, 412, 0, "PC \u00B7 Untrusted URLs off\n!Blocked" },
            new object[] { AsoK.L_STOPPED, AsoK.FAIL_INSECURE, AsoK.PLATFORM_ANDROID, 0, 1, 412, 0, "Android \u00B7 http link\n!Failed" },
            new object[] { AsoK.L_LOADING, AsoK.FAIL_NONE, AsoK.PLATFORM_ANDROID, 0, 2, 412, 0, "Android \u00B7 AVPro \u00B7 attempt 2\n~Loading" },
            new object[] { AsoK.L_PLAYING, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 1 << 12, 1, 412, -1800, "PC, VR \u00B7 1.8 s behind\nPlaying" },
            new object[] { AsoK.L_PLAYING, AsoK.FAIL_NONE, AsoK.PLATFORM_IOS, 1 << 15, 1, 412, 2500, "iOS \u00B7 sync gave up \u00B7 2.5 s ahead\nPlaying" },
            new object[] { AsoK.L_PLAYING, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 1 << 28, 1, 412, -90000, "PC \u00B7 not following\nPlaying" },
            new object[] { AsoK.L_NONE, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 1 << 29, 0, 0, 0, "PC \u00B7 no shared state yet\n~Nothing loaded" },
            new object[] { AsoK.L_PLAYING, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 0, 1, 411, 0, "PC \u00B7 on other media\nPlaying" },
            new object[] { AsoK.L_PLAYING, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 1 << 30, 1, 412, 0, "PC \u00B7 plays it as live\nPlaying" },
            new object[] { AsoK.L_WAIT_SLOT, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 0, 1, 412, 0, "PC \u00B7 AVPro \u00B7 attempt 1\n~Waiting" },
            new object[] { AsoK.L_RETRY_WAIT, AsoK.FAIL_TIMEOUT, AsoK.PLATFORM_PC, 0, 3, 412, 0, "PC \u00B7 AVPro \u00B7 attempt 3\n~Retrying" },
            new object[] { AsoK.L_HOLD, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 0, 1, 412, 0, "PC \u00B7 AVPro \u00B7 1920\u00D71080\n~Waiting" },
            new object[] { AsoK.L_HOLD, AsoK.FAIL_NONE, AsoK.PLATFORM_PC, 1 << 28, 1, 412, 0, "PC \u00B7 not following\nPaused" },
        };

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator TheHostReadsWhatIsWrong()
        {
            Build("Host");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(HOST, "Other", "Host", "Mirelle");
            object[] bag = Playing();
            Connect("Host", bag);
            Diagnostics("Host").SendCustomEvent("_StartRollCall");
            int nonce = AsoUdonCall.ReceivedInt(Player("Host"), "nonce");
            foreach (object[] row in Answers)
            {
                int a = (int)row[0] | ((int)row[1] << 4) | (AsoK.BACKEND_AVPRO << 8) | ((int)row[2] << 10) | (int)row[3] | ((int)row[4] << 16);
                int c = (Mathf.Clamp((int)row[6], short.MinValue, short.MaxValue) & 0xFFFF) | (15 << 16);
                Call("Host", "_OnRollReply", GUEST, nonce, a, row[5], c, "1920x1080 de");
                Assert.AreEqual(row[7], Call("Host", "RollSummary", GUEST));
            }

            int held = AsoK.L_HOLD | (AsoK.BACKEND_AVPRO << 8) | (1 << 16);
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            Call("Host", "_OnRollReply", GUEST, nonce, held, 412, 0, "1920x1080 de");
            Assert.AreEqual("PC \u00B7 AVPro \u00B7 1920\u00D71080\nPaused", Call("Host", "RollSummary", GUEST), "nobody waits for a picture that is paused for all");
            Call("Host", "_OnRollReply", GUEST, nonce, held, 412, 0, new string('W', 70));
            Assert.AreEqual("PC \u00B7 AVPro \u00B7 " + new string('W', 24) + "\nPaused", Call("Host", "RollSummary", GUEST), "a reply is cut to the 24 characters it may have");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator ThePanelShowsTheStateOfDesignPageDiagnostics()
        {
            Build("Main");
            GameObject panel = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AsoDebugPanelBuilder.PartPath));
            AsoDiagnostics proxy = GameObject.Find("Diagnostics Main").GetComponent<AsoDiagnostics>();
            proxy.version = "1.0.0";
            AsoDebugPanelBuilder.Wire(proxy, panel);
            Assert.IsFalse(panel.activeSelf, "hidden until somebody asks for it");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(HOST, "Other", "Host", "Mirelle");
            object[] bag = Playing();
            Connect("Main", bag);
            Diagnostics("Main").SendCustomEvent("_OnAsoLanguageChanged");
            Script("Main", bag);
            Call("Main", "_SetPanelVisible", true);
            Assert.AreEqual(true, Call("Main", "get_PanelVisible"));
            Transform root = Find("Debug Panel");
            Assert.IsTrue(root.gameObject.activeSelf);

            Assert.AreEqual("Diagnostics", Read(root, "Title"));
            Assert.AreEqual("asoyon 1.0.0, refreshed every second", Read(root, "Version"));
            Assert.AreEqual("PLAYING|REPEAT_ALL|412|clips.example|7 374 906 ms|0.0 s|767.4 s|2480.0 s, reported|Mirelle|viewer|3 / 17|88 / 41 / 12|88 / 41 / 12|412 / 2 940 / 1 106",
                Read(root, "Shared/Values"));
            Assert.AreEqual("phase|flags|mediaId|host|anchor|elapsed|position|duration|authority|role|epoch|rev q h|beat rev q h|bytes", Read(root, "Shared/Names"));
            Assert.AreEqual("L_PLAYING|AVPro|1|none|767.38 s|-24 ms|300 ms|0.42 s|2|0|no|0.0 s", Read(root, "Local/Values"));
            Assert.AreEqual("-|-|-", Read(root, "Scheduler/Values"));
            Assert.AreEqual("owner signal|pending|#2041 seek|clogged|queued events|round trip", Read(root, "Network/Names"));
            StringAssert.StartsWith("1.8 s ago|1<color=#ff8fc0>|0.3 s WAIT_ACK 1</color>|", Read(root, "Network/Values"));
            Assert.AreEqual("0.21 ms|0.34 ms|6", Read(root, "Kernel/Values"));
            string[] log = Read(root, "Log/Text").Split('|');
            Assert.AreEqual(AsoDiagnostics.PANEL_LINES, log.Length);
            StringAssert.IsMatch("^<color=#f5eaf2>I<pos=36>REQ.SEND<pos=216>\\d+<pos=336>id=2041 kind=SEEK</color>$", log[0]);
            StringAssert.StartsWith("<color=#ffc27a>W<pos=36>LOAD.FAIL", log[8]);
            float kernelY = ((RectTransform)root.Find("Kernel")).anchoredPosition.y;

            int[] pending = (int[])bag[AsoK.BAG_PEND_I];
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                pending[slot * AsoK.P_STRIDE + AsoK.P_REQ_ID] = 2041 + slot;
                pending[slot * AsoK.P_STRIDE + AsoK.P_KIND] = AsoK.REQ_SET_PAUSED;
            }
            // The stamps of player 1023: three in a row are wider than the column (NewStamp).
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_REV] = (1023 << 20) | 112;
            bi[AsoK.I_QREV] = (1023 << 20) | 9;
            bi[AsoK.I_HREV] = (7 << 20) | 4;
            bi[AsoK.I_BEAT_REV] = (3 << 20) | 1;
            yield return Wait(1.3);
            string[] shared = Read(root, "Shared/Values").Split('|');
            Assert.AreEqual("1023.112 / 1023.9 / 7.4", shared[11]);
            Assert.AreEqual("3145729 / 41 / 12", shared[12], "a stamp that fits reads as it does in the log");
            StringAssert.StartsWith("owner signal|pending|#2041 set paused|#2042 set paused|", Read(root, "Network/Names"));
            Assert.AreEqual(5 + 7, Read(root, "Network/Names").Split('|').Length, "the panel has room for seven");
            StringAssert.StartsWith("1.8 s ago|8<", Read(root, "Network/Values"));
            Assert.AreEqual(kernelY - 6 * 26f, ((RectTransform)root.Find("Kernel")).anchoredPosition.y);

            root.Find("Close").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(root.gameObject.activeSelf);
            Assert.AreEqual(false, Call("Main", "get_PanelVisible"));
            pending[AsoK.P_REQ_ID] = 7;
            yield return Wait(1.3);
            StringAssert.DoesNotContain("#7 ", Read(root, "Network/Names"), "nothing is refreshed while hidden");
        }

        // What a panel in use shows.
        private static void Script(string name, object[] bag)
        {
            double now = C2Bag.D(bag)[AsoK.D_NOW_SERVER];
            Line(name, bag, 7271.550, AsoK.LOG_INFO, AsoK.LC_LOAD_GRANT, "media=411 prio=1 wait=0");
            Line(name, bag, 7301.550, AsoK.LOG_WARN, AsoK.LC_LOAD_FAIL, "media=411 class=TIMEOUT attempt=1");
            Line(name, bag, 7374.906, AsoK.LOG_INFO, AsoK.LC_MEDIA_START, "media=412 host=clips.example");
            Line(name, bag, 7374.911, AsoK.LOG_INFO, AsoK.LC_LOAD_GRANT, "media=412 prio=1 wait=0");
            Line(name, bag, 7376.185, AsoK.LOG_INFO, AsoK.LC_LOAD_READY, "media=412 ms=1274 backend=AVPro");
            Line(name, bag, 7377.011, AsoK.LOG_INFO, AsoK.LC_SUB_LOAD, "media=412 lang=ja cues=684");
            Line(name, bag, 8102.483, AsoK.LOG_INFO, AsoK.LC_REQ_SEND, "id=2040 kind=SET_REPEAT");
            Line(name, bag, 8102.571, AsoK.LOG_INFO, AsoK.LC_REQ_RESULT, "id=2040 res=OK");
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = 8131.220;
            Diagnostics(name).SetProgramVariable("_seeks", 1);
            Call(name, "_OnStep", bag, new[] { AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_SYNC_SEEK, AsoK.SEEK_DRIFT }, new[] { -0.412 }, 1);
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = 8142.001;
            Call(name, "_OnRequest", bag, AsoK.REQ_SEEK, 2041);
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = now;
        }

        private static void Line(string name, object[] bag, double server, int level, int code, string text)
        {
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = server;
            Call(name, "_Log", level, code, text);
        }

        private static Transform Find(string name)
        {
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) if (root.name == name) return root.transform;
            return null;
        }

        private static string Read(Transform root, string path)
        {
            return root.Find(path).GetComponent<TMP_Text>().text.Replace('\n', '|').Replace('\u00A0', ' ');
        }
    }
}
