using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Asoyon.Core;
using Asoyon.Editor;
using Asoyon.Tests.Sim;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Asoyon.Tests
{
    public class AsoDiagnosticsTests
    {
        private const string Harness = "Tools/harness/";
        private const string Update = "ASO_WRITE_LOGS";
        private static readonly Regex Format = new Regex(@"^\[asoyon\] [IWEV] [A-Z]+(\.[A-Z_]+)+ t=-?\d+ p=\S+( [a-z]+=\S+)*$");

        private readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _made) UnityEngine.Object.DestroyImmediate(go);
            _made.Clear();
        }

        private AsoDiagnostics Make(string root = "Main")
        {
            GameObject parent = new GameObject(root);
            _made.Add(parent);
            GameObject go = new GameObject("Diagnostics");
            go.transform.SetParent(parent.transform);
            return go.AddComponent<AsoDiagnostics>();
        }

        private sealed class Sink : IAsoLogSink
        {
            private readonly AsoDiagnostics _target;

            public Sink(AsoDiagnostics target) { _target = target; }
            public void Step(object[] bag, int[] cmdI, double[] cmdD, int count) { _target._OnStep(bag, cmdI, cmdD, count); }
            public void Request(object[] bag, int kind, int reqId) { _target._OnRequest(bag, kind, reqId); }
        }

        private static string Newest(AsoDiagnostics diagnostics)
        {
            string line = diagnostics.LogLine(0);
            return line.Substring(line.IndexOf(" p=", StringComparison.Ordinal) + 1);
        }

        // The stored logs are the input of the harness tests. Values may differ between runs; a changed line shape means they must be updated.
        [Test]
        public void TheLogsOfTheHarnessTestsAreCurrent([ValueSource(typeof(AsoLogRuns), nameof(AsoLogRuns.Names))] string name)
        {
            List<List<string>> clients = AsoLogRuns.Record(name, id => new Sink(Make()));
            string folder = Harness + "tests/logs/" + name;
            if (Environment.GetEnvironmentVariable(Update) != null)
            {
                if (Directory.Exists(folder)) foreach (string old in Directory.GetFiles(folder, "c*.txt")) File.Delete(old);
                Directory.CreateDirectory(folder);
                for (int i = 0; i < clients.Count; i++) File.WriteAllText(folder + "/c" + (i + 1) + ".txt", string.Join("\n", clients[i]) + "\n");
            }
            SortedSet<string> now = new SortedSet<string>();
            foreach (List<string> lines in clients)
            {
                foreach (string line in lines)
                {
                    StringAssert.IsMatch(Format.ToString(), line);
                    now.Add(AsoLogRuns.Shape(line));
                }
            }
            SortedSet<string> stored = new SortedSet<string>();
            string[] files = Directory.GetFiles(folder, "c*.txt");
            foreach (string file in files) foreach (string line in File.ReadAllLines(file)) stored.Add(AsoLogRuns.Shape(line));
            Assert.AreEqual(clients.Count, files.Length);
            CollectionAssert.AreEqual(now, stored, "Run this test with " + Update + "=1 and look at the difference.");
        }

        [Test]
        public void TheRunsReachEveryCodeTheKernelCanCause()
        {
            string all = "";
            foreach (string file in Directory.GetFiles(Harness + "tests/logs", "*.txt", SearchOption.AllDirectories)) all += File.ReadAllText(file);
            foreach (string code in new[]
            {
                "SYNC.SEEK", "LOAD.GRANT", "LOAD.READY", "LOAD.FAIL", "LOAD.STOP", "AUTH.CLAIM", "AUTH.BECOME", "AUTH.PASSIVE", "AUTH.TAKEOVER",
                "REQ.SEND", "REQ.RESULT", "REQ.REFUSE", "NET.SERIALIZE", "NET.BYTES", "MEDIA.START", "MEDIA.END", "MEDIA.ADVANCE", "QUEUE.STATE",
            })
            {
                StringAssert.Contains(" " + code + " ", all);
            }
        }

        [Test]
        public void EveryLogCodeIsInTheKeyTable()
        {
            AsoDiagnostics diagnostics = Make();
            SortedSet<string> named = new SortedSet<string>();
            int constants = 0;
            LogAssert.ignoreFailingMessages = true;
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (!field.Name.StartsWith("LC_", StringComparison.Ordinal)) continue;
                constants++;
                diagnostics._Log(AsoK.LOG_INFO, (int)field.GetValue(null), "");
                string code = diagnostics.LogLine(0).Split(' ')[2];
                Assert.AreEqual(field.Name.Substring(3).Replace('_', '.'), code.Replace('_', '.'));
                named.Add(code);
            }
            Assert.AreEqual(constants, named.Count);
            SortedSet<string> listed = new SortedSet<string>();
            foreach (Match match in Regex.Matches(File.ReadAllText(Harness + "asoharness/codes.toml"), "^\"([A-Z._]+)\" =", RegexOptions.Multiline))
            {
                listed.Add(match.Groups[1].Value);
            }
            CollectionAssert.AreEqual(named, listed);
        }

        [TestCase("a=1 b=2", "p=Main a=1 b=2")]
        [TestCase("", "p=Main")]
        [TestCase(null, "p=Main")]
        [TestCase("title=Night ferry & co", "p=Main title=Night_ferry_&_co")]
        [TestCase("no key at all", "p=Main text=no_key_at_all")]
        [TestCase("=x a=1", "p=Main text==x a=1")]
        [TestCase("a=1\n[asoyon] I b=2", "p=Main a=1_[asoyon]_I b=2")]
        public void ALineKeepsItsFormatWhateverItIsGiven(string given, string expected)
        {
            AsoDiagnostics diagnostics = Make();
            diagnostics._Log(AsoK.LOG_INFO, AsoK.LC_TITLE_SET, given);
            Assert.AreEqual(expected, Newest(diagnostics));
        }

        [TestCase("url=https://user:secret@example.com/watch?v=abc&token=1 a=2")]
        [TestCase("https://example.com/watch?v=token a=2")]
        [TestCase("message=failed:https://example.com/token")]
        public void AUrlIsReducedToItsHostAndAHash(string given)
        {
            AsoDiagnostics diagnostics = Make();
            diagnostics._Log(AsoK.LOG_INFO, AsoK.LC_SUB_ERROR, given);
            string line = diagnostics.LogLine(0);
            StringAssert.IsMatch(Format.ToString(), line);
            StringAssert.DoesNotContain("token", line);
            StringAssert.DoesNotContain("secret", line);
            StringAssert.DoesNotContain("watch", line);
            StringAssert.DoesNotContain("://", line);
            StringAssert.IsMatch("#[0-9a-fA-F]{8}", line);
        }

        [Test]
        public void TheNameIsThePrefabRootWithoutSpaces()
        {
            AsoDiagnostics diagnostics = Make("Cinema  2\tleft");
            diagnostics._Log(AsoK.LOG_WARN, AsoK.LC_KERNEL_INBOX_FULL, "n=1");
            Assert.AreEqual("[asoyon] W KERNEL.INBOX_FULL t=0 p=Cinema__2_left n=1", diagnostics.LogLine(0));
        }

        [Test]
        public void VerboseLinesNeedThePanel()
        {
            AsoDiagnostics diagnostics = Make();
            diagnostics._Log(AsoK.LOG_VERBOSE, AsoK.LC_SUB_LOAD, "n=1");
            Assert.AreEqual(0, diagnostics.LogCount);
            diagnostics.panelEnabled = true;
            diagnostics._Log(AsoK.LOG_VERBOSE, AsoK.LC_SUB_LOAD, "n=1");
            Assert.AreEqual(1, diagnostics.LogCount);
            StringAssert.StartsWith("[asoyon] V SUB.LOAD ", diagnostics.LogLine(0));
        }

        [Test]
        public void TheRingKeepsTheNewestLines()
        {
            AsoDiagnostics diagnostics = Make();
            for (int i = 0; i < AsoDiagnostics.RING + 7; i++) diagnostics._Log(AsoK.LOG_INFO, AsoK.LC_NET_BYTES, "n=" + i);
            Assert.AreEqual(AsoDiagnostics.RING, diagnostics.LogCount);
            Assert.AreEqual("p=Main n=206", Newest(diagnostics));
            StringAssert.EndsWith(" n=7", diagnostics.LogLine(AsoDiagnostics.RING - 1));
            Assert.AreEqual("", diagnostics.LogLine(AsoDiagnostics.RING));
            Assert.AreEqual("", diagnostics.LogLine(-1));
        }

        [TestCase(12.3456, "t=12345")]
        [TestCase(2147483.647, "t=2147483647")]
        [TestCase(2147483.6485, "t=-2147483648")]
        [TestCase(-0.0015, "t=-2")]
        [TestCase(double.NaN, "t=0")]
        public void TheTimeWrapsAsAnInt32(double server, string expected)
        {
            object[] bag = C2Bag.New();
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = server;
            AsoDiagnostics diagnostics = Make();
            diagnostics._OnStep(bag, new[] { AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_NET_BYTES, 9 }, new[] { (double)AsoK.SYNC_CORE }, 1);
            StringAssert.Contains(" " + expected + " ", diagnostics.LogLine(0));
        }

        private static object[] Loading()
        {
            object[] bag = C2Bag.New();
            int[] bi = C2Bag.I(bag);
            double[] bd = C2Bag.D(bag);
            bi[AsoK.I_MEDIA_ID] = bi[AsoK.I_APPLIED_MEDIA_ID] = 8;
            bi[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            bi[AsoK.I_ATTEMPT] = 2;
            bi[AsoK.I_WAIT_PRIO] = AsoK.PRIO_RETRY;
            bi[AsoK.I_URL_HASH] = 0x1f;
            bi[AsoK.I_REV] = 21;
            bi[AsoK.I_QREV] = 22;
            bi[AsoK.I_HREV] = 23;
            bi[AsoK.I_OWNER_ID] = 4;
            bd[AsoK.D_WAIT_SLOT_SINCE] = bd[AsoK.D_NOW_LOCAL] - 1.5;
            bd[AsoK.D_SEEK_LEAD] = 0.42;
            ((VRC.SDKBase.VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT] = new VRC.SDKBase.VRCUrl("https://alt.example/a?token=1");
            int[] pending = (int[])bag[AsoK.BAG_PEND_I];
            pending[AsoK.P_STRIDE + AsoK.P_REQ_ID] = 77;
            pending[AsoK.P_STRIDE + AsoK.P_KIND] = AsoK.REQ_SEEK;
            pending[AsoK.P_STRIDE + AsoK.P_TRIES] = 3;
            return bag;
        }

        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_SYNC_SEEK, AsoK.SEEK_WRAP, -0.4124, "I SYNC.SEEK err=-412 lead=420 cause=WRAP")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_SYNC_SEEK, AsoK.SEEK_DRIFT, 0.3, "I SYNC.SEEK err=300 lead=420 cause=DRIFT")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_WARN, AsoK.LC_SYNC_GAVE_UP, 0, 1.2, "W SYNC.GAVE_UP tol=1200")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_ERROR, AsoK.LC_KERNEL_CMD_FULL, 6, 0.0, "E KERNEL.CMD_FULL n=6")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_NET_BYTES, 412, (double)AsoK.SYNC_CORE, "I NET.BYTES obj=CORE n=412")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_NET_BYTES, 9, (double)AsoK.SYNC_QUEUE, "I NET.BYTES obj=QUEUE n=9")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_NET_BYTES, 9, (double)AsoK.SYNC_HISTORY, "I NET.BYTES obj=HISTORY n=9")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_MEDIA_ADVANCE, AsoK.REASON_FAIL, 1.0, "I MEDIA.ADVANCE media=8 from=7 reason=FAIL dir=1")]
        [TestCase(AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_MEDIA_ADVANCE, AsoK.REASON_END, -1.0, "I MEDIA.ADVANCE media=8 from=7 reason=END dir=-1")]
        [TestCase(AsoK.CMD_BACKEND_LOAD, AsoK.U_ALT, 0, 0, 0.0, "I LOAD.GRANT media=8 prio=2 wait=1500 attempt=2 backend=AVPro host=alt.example hash=0000001f")]
        [TestCase(AsoK.CMD_RAISE, AsoK.RAISE_RETRY, AsoK.FAIL_TIMEOUT, 0, 2.5, "W LOAD.FAIL media=7 class=TIMEOUT attempt=0 retry=2500")]
        [TestCase(AsoK.CMD_RAISE, AsoK.RAISE_ERROR, AsoK.FAIL_BLOCKED, 0, 0.0, "W LOAD.FAIL media=7 class=BLOCKED attempt=0")]
        [TestCase(AsoK.CMD_RAISE, AsoK.RAISE_END, 0, 0, 0.0, "I MEDIA.END media=7")]
        [TestCase(AsoK.CMD_SEND_REQUEST, 1, 0, 0, 0.0, "W REQ.RESEND id=77 kind=SEEK tries=3")]
        [TestCase(AsoK.CMD_SERIALIZE_CORE, 0, 0, 0, 0.0, "I NET.SERIALIZE obj=CORE rev=21")]
        [TestCase(AsoK.CMD_SERIALIZE_HISTORY, 0, 0, 0, 0.0, "I NET.SERIALIZE obj=HISTORY rev=23")]
        [TestCase(AsoK.CMD_TAKE_OWNERSHIP, 0, 0, 0, 0.0, "W AUTH.TAKEOVER from=4")]
        [TestCase(AsoK.CMD_SEND_SYNC_PLEASE, AsoK.SYNC_CORE | AsoK.SYNC_HISTORY, 0, 0, 0.0, "W NET.REPAIR obj=CORE+HISTORY")]
        public void EachCommandWritesItsValues(int cmd, int i0, int i1, int i2, double number, string expected)
        {
            AsoDiagnostics diagnostics = Make();
            object[] bag = Loading();
            diagnostics._OnStep(bag, new[] { AsoK.CMD_RAISE, AsoK.RAISE_MEDIA_CHANGED, 7, 0 }, new double[1], 1);
            diagnostics._OnStep(bag, new[] { cmd, i0, i1, i2 }, new[] { number }, 1);
            string[] parts = expected.Split(new[] { ' ' }, 3);
            Assert.AreEqual("[asoyon] " + parts[0] + " " + parts[1] + " t=1000000 p=Main " + parts[2], diagnostics.LogLine(0));
        }

        [Test]
        public void KindsResultsAndFailuresAreNamedLikeTheirConstants()
        {
            AsoDiagnostics diagnostics = Make();
            object[] bag = Loading();
            foreach (FieldInfo field in typeof(AsoK).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.Name.StartsWith("REQ_", StringComparison.Ordinal))
                {
                    int kind = (int)field.GetValue(null);
                    diagnostics._OnRequest(bag, kind, 100 + kind);
                    StringAssert.EndsWith(" id=" + (100 + kind) + " kind=" + field.Name.Substring(4), diagnostics.LogLine(0));
                }
                else if (field.Name.StartsWith("RES_", StringComparison.Ordinal))
                {
                    C2Bag.I(bag)[AsoK.I_LAST_REFUSAL] = (int)field.GetValue(null);
                    diagnostics._OnRequest(bag, AsoK.REQ_STOP, -1);
                    StringAssert.EndsWith("W REQ.REFUSE t=1000000 p=Main id=0 kind=STOP res=" + field.Name.Substring(4), diagnostics.LogLine(0));
                }
                else if (field.Name.StartsWith("FAIL_", StringComparison.Ordinal))
                {
                    diagnostics._OnStep(bag, new[] { AsoK.CMD_RAISE, AsoK.RAISE_ERROR, (int)field.GetValue(null), 0 }, new double[1], 1);
                    StringAssert.Contains(" class=" + field.Name.Substring(5) + " ", diagnostics.LogLine(0));
                }
            }
        }

        private static void At(AsoDiagnostics diagnostics, object[] bag, double server)
        {
            C2Bag.D(bag)[AsoK.D_NOW_SERVER] = server;
            diagnostics._OnStep(bag, new[] { AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_NET_BYTES, 9 }, new[] { (double)AsoK.SYNC_CORE }, 1);
        }

        private static int Time(AsoDiagnostics diagnostics)
        {
            return int.Parse(Regex.Match(diagnostics.LogLine(0), " t=(-?[0-9]+) ").Groups[1].Value);
        }

        [Test]
        public void ALineBetweenTwoStepsHasTheTimeOfTheStepBeforeIt()
        {
            object[] bag = C2Bag.New();
            C2Bag.D(bag)[AsoK.D_NOW_LOCAL] = UnityEngine.Time.realtimeSinceStartupAsDouble - 3.0;
            AsoDiagnostics diagnostics = Make();
            At(diagnostics, bag, 50.0);
            diagnostics._Log(AsoK.LOG_INFO, AsoK.LC_TITLE_SET, "a=1");
            Assert.AreEqual(50000, Time(diagnostics));
            At(diagnostics, bag, 50.2);
            Assert.AreEqual(50200, Time(diagnostics));
        }

        [Test]
        public void TheLogNeverGoesBackExceptAtTheWrap()
        {
            object[] bag = C2Bag.New();
            AsoDiagnostics diagnostics = Make();
            diagnostics._Log(AsoK.LOG_INFO, AsoK.LC_TITLE_SET, "a=1");
            Assert.AreEqual(0, Time(diagnostics), "before the first step");
            foreach (double[] step in new[]
            {
                new[] { -2000000.0, -2000000000 }, new[] { -2000001.0, -2000000000 }, new[] { double.NaN, -2000000000 }, new[] { -1999999.5, -1999999500 },
            })
            {
                At(diagnostics, bag, step[0]);
                Assert.AreEqual((int)step[1], Time(diagnostics), "at " + step[0]);
            }
            diagnostics = Make();
            foreach (double[] step in new[]
            {
                new[] { 2147483.647, 2147483647 }, new[] { 2147483.6485, -2147483648 }, new[] { 2147483.647, -2147483648 }, new[] { 2147484.0, -2147483296 },
            })
            {
                At(diagnostics, bag, step[0]);
                Assert.AreEqual((int)step[1], Time(diagnostics), "at " + step[0]);
            }
        }

        [Test]
        public void TheFlagsNeverTouchTheirName()
        {
            AsoUiText.Ensure();
            GameObject part = UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(AsoDebugPanelBuilder.PartPath));
            _made.Add(part);
            part.SetActive(true);
            TMP_Text names = part.transform.Find("Shared/Names").GetComponent<TMP_Text>();
            TMP_Text values = part.transform.Find("Shared/Values").GetComponent<TMP_Text>();
            float column = names.rectTransform.rect.width;
            string[][] table = AsoLocFiles.LoadTable("Packages/io.github.y0f.asoyon/Runtime/Localization", out string[] codes, out _, out _);
            MethodInfo list = typeof(AsoDiagnostics).GetMethod("FlagNames", BindingFlags.Instance | BindingFlags.NonPublic);
            AsoDiagnostics diagnostics = Make();
            float widest = 0f;
            for (int flags = 0; flags < 256; flags++) widest = Mathf.Max(widest, values.GetPreferredValues((string)list.Invoke(diagnostics, new object[] { flags })).x);
            for (int i = 0; i < codes.Length; i++)
            {
                float name = names.GetPreferredValues(table[i][AsoStr.DIAGNOSTICS_ROWS_SHARED].Split('\n')[1]).x;
                Assert.LessOrEqual(name + 16f + widest, column, codes[i]);
            }
        }

        [Test]
        public void ASteadyTickWritesNoLine()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, C2Bag.Me);
            C2Bag.Authority(bag);
            AsoDiagnostics diagnostics = Make();
            int[] cmd = { AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0, AsoK.CMD_SEND_BEAT, 1, 0, 0 };
            diagnostics._OnStep(bag, cmd, new double[2], 2);
            Assert.AreEqual(1, diagnostics.LogCount, "it became the authority");
            StringAssert.Contains(" AUTH.BECOME ", diagnostics.LogLine(0));
            for (int i = 0; i < 5; i++) diagnostics._OnStep(bag, cmd, new double[2], 2);
            Assert.AreEqual(1, diagnostics.LogCount);
        }

        // Otherwise the canvas converts vertex colours to linear with eight bits, which shifts the dark tones.
        [Test]
        public void ThePanelHandsItsColoursToTheShaderUnchanged()
        {
            GameObject part = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(AsoDebugPanelBuilder.PartPath);
            Assert.IsTrue(part.GetComponent<Canvas>().vertexColorAlwaysGammaSpace);
        }

        [Test]
        public void ThePanelTextsHaveOneNamePerValueInEveryLanguage()
        {
            string[][] table = AsoLocFiles.LoadTable("Packages/io.github.y0f.asoyon/Runtime/Localization", out string[] codes, out _, out _);
            Assert.AreEqual(19, codes.Length);
            for (int i = 0; i < codes.Length; i++)
            {
                Assert.AreEqual(14, table[i][AsoStr.DIAGNOSTICS_ROWS_SHARED].Split('\n').Length, codes[i]);
                Assert.AreEqual(12, table[i][AsoStr.DIAGNOSTICS_ROWS_LOCAL].Split('\n').Length, codes[i]);
                Assert.AreEqual(3, table[i][AsoStr.DIAGNOSTICS_ROWS_SCHEDULER].Split('\n').Length, codes[i]);
                Assert.AreEqual(5, table[i][AsoStr.DIAGNOSTICS_ROWS_NETWORK].Split('\n').Length, codes[i]);
                Assert.AreEqual(3, table[i][AsoStr.DIAGNOSTICS_ROWS_KERNEL].Split('\n').Length, codes[i]);
            }
        }
    }
}
