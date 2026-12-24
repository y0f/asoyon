using System.Collections;
using System.Threading;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.Udon;

namespace Asoyon.Tests
{
    // Runs the compiled Udon programs in play mode: only there does a delayed event fire, so only here is the
    // pump timer of AsoLoadScheduler under test. No test calls _T_Pump unless it says so.
    // Entering play mode reloads the domain; a test keeps nothing from before it and finds its objects by name.
    public class AsoLoadSchedulerPlayTests
    {
        private const string PKG = "Packages/io.github.y0f.asoyon/";
        private const double INTERVAL = AsoSchedCore.INTERVAL;
        // A client stamps its grant a moment after the pump read the clock.
        private const double EARLY = 0.02;
        private const double LATE = 0.5;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        private static void Build(params string[] clients)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Add("Scheduler", "Runtime/Udon/AsoLoadScheduler.asset");
            foreach (string client in clients) Add(client, "Tests/Udon/AsoSchedClientSim.asset");
        }

        private static void Add(string name, string program)
        {
            AbstractUdonProgramSource source = AssetDatabase.LoadAssetAtPath<AbstractUdonProgramSource>(PKG + program);
            Assert.IsNotNull(source, program);
            new GameObject(name).AddComponent<UdonBehaviour>().programSource = source;
        }

        private static UdonBehaviour Find(string name)
        {
            return GameObject.Find(name).GetComponent<UdonBehaviour>();
        }

        private static UdonBehaviour Client(string name, int priority = AsoK.PRIO_USER)
        {
            UdonBehaviour client = Find(name);
            client.SetProgramVariable("scheduler", Find("Scheduler"));
            client.SetProgramVariable("askPriority", priority);
            return client;
        }

        private static double Now()
        {
            return Time.realtimeSinceStartupAsDouble;
        }

        private static int Grants(UdonBehaviour client)
        {
            return (int)client.GetProgramVariable("grantCount");
        }

        private static double GrantedAt(UdonBehaviour client)
        {
            return (double)client.GetProgramVariable("lastGrantAt");
        }

        private static void AssertOneIntervalApart(UdonBehaviour first, UdonBehaviour second)
        {
            double apart = GrantedAt(second) - GrantedAt(first);
            Assert.GreaterOrEqual(apart, INTERVAL - EARLY);
            Assert.LessOrEqual(apart, INTERVAL + LATE);
        }

        [UnityTest]
        public IEnumerator ARequestIsGrantedByTheTimer()
        {
            Build("A");
            yield return new EnterPlayMode();
            yield return null;
            UdonBehaviour a = Client("A");

            a.SendCustomEvent("_Ask");
            Assert.AreEqual(0, Grants(a), "a grant never runs inside _Request");
            Assert.AreEqual(1, (int)Find("Scheduler").GetProgramVariable("PendingCount"));

            double until = Now() + 2.0;
            while (Grants(a) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));
            Assert.AreEqual(0, (int)Find("Scheduler").GetProgramVariable("PendingCount"));
        }

        [UnityTest]
        public IEnumerator TwoRequestsAreGrantedOneIntervalApart()
        {
            Build("A", "B");
            yield return new EnterPlayMode();
            yield return null;
            UdonBehaviour a = Client("A");
            UdonBehaviour b = Client("B");

            a.SendCustomEvent("_Ask");
            b.SendCustomEvent("_Ask");
            double until = Now() + INTERVAL + 2.0;
            while (Grants(b) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(b));
            AssertOneIntervalApart(a, b);

            until = Now() + 0.5;
            while (Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));
            Assert.AreEqual(1, Grants(b));
        }

        // The delay of an Udon event counts from the start of the frame (UdonManager.Update adds Time.deltaTime
        // once per frame), the scheduler computes it at the moment of the call. After a hitch inside the frame
        // the event fires that much before its time on the realtime clock.
        [UnityTest]
        public IEnumerator AnEventThatFiresEarlyAfterAHitchDoesNotStopTheTimer()
        {
            Build("A");
            yield return new EnterPlayMode();
            yield return null;
            UdonBehaviour a = Client("A", AsoK.PRIO_ACTIVE);

            Thread.Sleep(300);
            double asked = Now();
            a.SendCustomEvent("_Ask");

            double until = Now() + 2.0;
            while (Grants(a) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a), "no API call follows the request: only the timer can grant it");
            Assert.GreaterOrEqual(GrantedAt(a) - asked, AsoK.DEF_LOAD_DEBOUNCE - 0.001);
        }

        [UnityTest]
        public IEnumerator APumpSentBeforeTheDueTimeGrantsNothingAndTheGrantStillArrives()
        {
            Build("A", "B");
            yield return new EnterPlayMode();
            yield return null;
            UdonBehaviour a = Client("A");
            UdonBehaviour b = Client("B");

            a.SendCustomEvent("_Ask");
            b.SendCustomEvent("_Ask");
            double until = Now() + 2.0;
            while (Grants(a) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));

            Find("Scheduler").SendCustomEvent("_T_Pump");
            Assert.AreEqual(0, Grants(b));

            until = Now() + INTERVAL + 2.0;
            while (Grants(b) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(b));
            AssertOneIntervalApart(a, b);

            until = Now() + 0.5;
            while (Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));
            Assert.AreEqual(1, Grants(b));
        }

        [UnityTest]
        public IEnumerator ASupersededEventGrantsNothingTwice()
        {
            Build("A", "B");
            yield return new EnterPlayMode();
            yield return null;
            UdonBehaviour a = Client("A", AsoK.PRIO_ACTIVE);
            UdonBehaviour b = Client("B");

            // A arms the timer at the end of its debounce; B is due at once and arms an earlier one.
            a.SendCustomEvent("_Ask");
            b.SendCustomEvent("_Ask");
            double until = Now() + INTERVAL + 2.0;
            while (Grants(a) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(b));
            Assert.AreEqual(1, Grants(a));
            AssertOneIntervalApart(b, a);

            until = Now() + 0.5;
            while (Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));
            Assert.AreEqual(1, Grants(b));
        }

        [UnityTest]
        public IEnumerator ADisabledSchedulerGrantsEachRequestOnceAfterItIsEnabled()
        {
            Build("A", "B");
            yield return new EnterPlayMode();
            yield return null;
            UdonBehaviour a = Client("A");
            UdonBehaviour b = Client("B");
            GameObject scheduler = GameObject.Find("Scheduler");

            a.SendCustomEvent("_Ask");
            b.SendCustomEvent("_Ask");
            double until = Now() + 2.0;
            while (Grants(a) == 0 && Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));

            // Off across the time B is due.
            scheduler.SetActive(false);
            until = Now() + INTERVAL + 0.5;
            while (Now() < until) yield return null;
            scheduler.SetActive(true);

            until = Now() + 1.0;
            while (Now() < until) yield return null;
            Assert.AreEqual(1, Grants(a));
            Assert.AreEqual(1, Grants(b));
            Assert.GreaterOrEqual(GrantedAt(b) - GrantedAt(a), INTERVAL - EARLY);
        }
    }
}
