using System;
using System.Collections;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    // The bridge, used through the names of its variables and events, as a graph does.
    public class AsoGraphBridgePlayTests
    {
        private const string OTHER = "https://example.com/other.mp4";
        private const string THIRD = "https://example.com/third.mp4";

        private AsoShellRig a;
        private UdonBehaviour bridge;
        private UdonBehaviour spy;

        [UnityTearDown]
        public IEnumerator Leave()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            AsoShellRig.RestoreScene();
        }

        private static void Content(AsoShellRig.Parts p)
        {
            AsoContent content = p.Add<AsoContent>("Content");
            content.listName = new[] { "list" };
            content.listStart = new[] { 0, 2 };
            content.trackMain = new[] { new VRCUrl(OTHER), new VRCUrl(THIRD) };
            content.trackAlt = new[] { VRCUrl.Empty, VRCUrl.Empty };
            content.trackTitle = new[] { "one", "two" };
            content.trackFlags = new byte[2];
            p.Player.content = content;
        }

        private void Find()
        {
            a = new AsoShellRig("A");
            bridge = a.Of("Graph Bridge", typeof(AsoGraphBridge));
            spy = a.Of("Names", typeof(AsoNameSpy));
        }

        private void Send(string name, string variable = null, object value = null)
        {
            if (variable != null) bridge.SetProgramVariable(variable, value);
            bridge.SendCustomEvent(name);
        }

        private T Out<T>(string variable)
        {
            return (T)spy.GetProgramVariable(variable);
        }

        private int Times(string entry)
        {
            return AsoShellRig.Entries(spy).FindAll(e => e == entry).Count;
        }

        private IEnumerator Heard(string entry, double seconds = 5)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (Times(entry) == 0 && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            if (Times(entry) == 0) Assert.Fail(entry + " among " + string.Join(" | ", AsoShellRig.Entries(spy)) + "; the player: " + string.Join(" | ", AsoShellRig.Entries(a.Spy)));
        }

        // The clients report the duration a moment after the media began.
        private IEnumerator Measured()
        {
            yield return AsoShellRig.Until(() => (float)a.Call("get_Duration") == 60f, 5, "the duration is known");
        }

        private IEnumerator Leads(string command, string entry, string variable = null, object value = null)
        {
            AsoShellRig.Forget(spy);
            Send(command, variable, value);
            yield return Heard(entry);
            Assert.AreEqual(1, Times(entry), command);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator AGraphPlaysAndListensThroughTheBridge()
        {
            AsoShellRig.NewScene();
            AsoShellRig.Build("A", p =>
            {
                Content(p);
                AsoNameSpy names = p.Add<AsoNameSpy>("Names");
                AsoGraphBridge bridge = p.Add<AsoGraphBridge>("Graph Bridge");
                bridge.player = p.Player;
                names.answerTo = bridge;
                bridge.targets = new[] { UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(names), UdonSharpEditor.UdonSharpEditorUtility.GetBackingUdonBehaviour(p.Add<AsoNameSpy>("Second")) };
                foreach (System.Reflection.FieldInfo field in typeof(AsoGraphBridge).GetFields())
                {
                    if (field.Name.StartsWith("write", StringComparison.Ordinal)) field.SetValue(bridge, true);
                }
            });
            yield return new EnterPlayMode();
            yield return AGraphPlaysAndListensThroughTheBridgeInPlay();
        }

        private IEnumerator AGraphPlaysAndListensThroughTheBridgeInPlay()
        {
            Find();
            yield return a.Acting();
            Send("_AsoPlayUrl", "asoInUrl", new VRCUrl(AsoShellRig.MAIN));
            yield return Heard("_AsoOnPlay", 20);
            AsoShellRig.AssertOrder(spy, "_AsoOnAuthorityChanged", "_AsoOnMediaChanged", "_AsoOnReady", "_AsoOnPlay");
            Assert.AreEqual(AsoShellRig.MAIN, Out<VRCUrl>("asoOutUrl").Get());
            Assert.AreEqual(AsoK.PHASE_PLAYING, Out<int>("asoOutPhase"));
            Assert.AreEqual(1, Out<VRCPlayerApi>("asoOutAuthority").playerId);
            Assert.AreEqual(0.5f, Out<float>("asoOutVolume"));
            Assert.AreEqual(1f, Out<float>("asoOutSpeed"));
            Assert.AreEqual(0, Out<int>("asoOutError"));

            yield return Measured();
            yield return Leads("_AsoSeek", "_AsoOnSeek", "asoInSeconds", 25f);
            Assert.AreEqual(25f, Out<float>("asoOutPosition"), 0.5f);
            Assert.AreEqual(60f, Out<float>("asoOutDuration"));
            yield return Leads("_AsoSetLocked", "_AsoOnLockChanged", "asoInBool", true);
            Assert.IsTrue(Out<bool>("asoOutLocked"));
            Send("_AsoSetLocked", "asoInBool", false);

            // The first target answers from inside the event; the second still hears both events in order.
            UdonBehaviour second = a.Of("Second", typeof(AsoNameSpy));
            AsoShellRig.Forget(second);
            spy.SetProgramVariable("answerOn", "_AsoOnSeek");
            spy.SetProgramVariable("answerWith", "_AsoSetLocked");
            bridge.SetProgramVariable("asoInBool", true);
            Send("_AsoSeek", "asoInSeconds", 10f);
            yield return AsoShellRig.Until(() => AsoShellRig.Entries(second).Contains("_AsoOnLockChanged"), 5, "the answer");
            AsoShellRig.AssertOrder(second, "_AsoOnSeek", "_AsoOnLockChanged");
            Send("_AsoSetLocked", "asoInBool", false);
            yield return AsoShellRig.Wait(2.1);
            Send("_AsoSetSpeed", "asoInFloat", 1.5f);
            Assert.AreEqual(1.5f, (float)a.Call("get_Speed"));
            Send("_AsoSetOffset", "asoInFloat", 0.5f);
            Assert.AreEqual(0.5f, (float)a.Call("get_UserOffset"));
            Send("_AsoSetRepeat", "asoInInt", AsoK.REPEAT_ALL);
            Assert.AreEqual(AsoK.REPEAT_ALL, a.Call("get_RepeatMode"));
            Send("_AsoSetShuffle", "asoInBool", true);
            Assert.AreEqual(true, a.Call("get_Shuffle"));
            Send("_AsoSetVolume", "asoInFloat", 0.25f);
            Send("_AsoSetMuted", "asoInBool", true);
            yield return AsoShellRig.Wait(2.1);
            yield return Leads("_AsoEnqueue", "_AsoOnQueueChanged", "asoInUrl", new VRCUrl(OTHER));
            Assert.AreEqual(0.25f, Out<float>("asoOutVolume"));
            Assert.IsTrue(Out<bool>("asoOutMuted"));

            bridge.SetProgramVariable("asoInInt", 0);
            yield return Leads("_AsoPlayTrack", "_AsoOnMediaChanged", "asoInInt2", 1);
            Assert.AreEqual(THIRD, Out<VRCUrl>("asoOutUrl").Get());
            Assert.AreEqual("two", Out<string>("asoOutTitle"));
            Assert.AreEqual(1, Times("_AsoOnTitleChanged"));
            yield return AsoShellRig.Wait(3);
            a.Request("SetPaused", true);
            yield return Heard("_AsoOnPause");
            Assert.IsTrue(Out<bool>("asoOutPaused"));
            a.Request("_StopMedia");
            yield return Heard("_AsoOnStop");
            Assert.AreEqual(AsoK.PHASE_IDLE, Out<int>("asoOutPhase"));
        }
    }
}
