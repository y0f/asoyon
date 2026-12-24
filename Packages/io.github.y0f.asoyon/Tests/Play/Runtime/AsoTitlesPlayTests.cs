using System.Collections;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon.Tests
{
    // AsoTitles as a compiled program against a web server on this machine: only here do the delays of 10.6, the string
    // download and its callback run. An AsoPlayerSim stands in for the player.
    public class AsoTitlesPlayTests
    {
        private const string PKG = "Packages/io.github.y0f.asoyon/";
        private const string Page = "<html><head><title>Night ferry &amp; co - Site</title></head></html>";
        private const string Title = "Night ferry & co";
        private const int Me = 2;

        private HttpListener _server;
        private int _port;
        private int _hits;
        private volatile int _delayMs;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_server != null) _server.Close();
            _server = null;
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        private static void Build(params string[] names)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string name in names)
            {
                Add("Player " + name, "Tests/Udon/AsoPlayerSim.asset");
                Add("Titles " + name, "Runtime/Udon/AsoTitles.asset");
            }
        }

        private static void Add(string name, string program)
        {
            AbstractUdonProgramSource source = AssetDatabase.LoadAssetAtPath<AbstractUdonProgramSource>(PKG + program);
            Assert.IsNotNull(source, program);
            new GameObject(name).AddComponent<UdonBehaviour>().programSource = source;
        }

        private static UdonBehaviour Player(string name)
        {
            return GameObject.Find("Player " + name).GetComponent<UdonBehaviour>();
        }

        private static UdonBehaviour Titles(string name)
        {
            return GameObject.Find("Titles " + name).GetComponent<UdonBehaviour>();
        }

        private void Serve()
        {
            TcpListener probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            _port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            _server = new HttpListener();
            _server.Prefixes.Add("http://127.0.0.1:" + _port + "/");
            _server.Start();
            Thread thread = new Thread(Answer) { IsBackground = true };
            thread.Start(_server);
        }

        private void Answer(object state)
        {
            HttpListener server = (HttpListener)state;
            byte[] body = Encoding.UTF8.GetBytes(Page);
            while (server.IsListening)
            {
                try
                {
                    HttpListenerContext context = server.GetContext();
                    Interlocked.Increment(ref _hits);
                    if (_delayMs > 0) Thread.Sleep(_delayMs);
                    context.Response.StatusCode = context.Request.Url.AbsolutePath == "/missing" ? 404 : 200;
                    context.Response.OutputStream.Write(body, 0, body.Length);
                    context.Response.Close();
                }
                catch (HttpListenerException)
                {
                    return;
                }
                catch (System.ObjectDisposedException)
                {
                    return;
                }
            }
        }

        private void Load(string name, int mediaId, int addedBy, bool authority, bool canDo, string path = "/watch")
        {
            UdonBehaviour player = Player(name);
            player.SetProgramVariable("simMediaId", mediaId);
            player.SetProgramVariable("simMain", new VRCUrl("http://127.0.0.1:" + _port + path));
            player.SetProgramVariable("simAlt", VRCUrl.Empty);
            player.SetProgramVariable("simTitle", "");
            player.SetProgramVariable("simAddedBy", addedBy);
            player.SetProgramVariable("simAuthority", authority);
            player.SetProgramVariable("simCanDo", canDo);
            UdonBehaviour titles = Titles(name);
            titles.SetProgramVariable("player", player);
            titles.SetProgramVariable("titlesEnabled", true);
            titles.SetProgramVariable("defHost", new[] { "example.com", "127.0.0.1" });
            titles.SetProgramVariable("defBefore", new[] { "<b>", "<title>" });
            titles.SetProgramVariable("defAfter", new[] { "</b>", " - Site</title>" });
            titles.SetProgramVariable("defMaxChars", new[] { 1000, 1000 });
            titles.SendCustomEvent("_OnMediaReady");
        }

        private static int Shared(string name)
        {
            return (int)Player(name).GetProgramVariable("setTitleCalls");
        }

        private static string Local(string name)
        {
            return (string)AsoUdonCall.Call(Titles(name), typeof(AsoTitles), "get_LocalTitle");
        }

        private static IEnumerator Wait(double seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheAdderFetchesOnceAndSharesTheTitle()
        {
            Build("Adder", "Refused");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(Me, "Adder", "Me");
            Serve();
            Load("Adder", 5, Me, false, true);
            yield return Wait(1.7);
            Assert.AreEqual(0, _hits, "not before 2 seconds");
            yield return Wait(2.0);
            Assert.AreEqual(1, _hits);
            Assert.AreEqual(Title, Local("Adder"));
            Assert.AreEqual(1, Player("Adder").GetProgramVariable("localTitleEvents"));
            Assert.AreEqual(1, Shared("Adder"));
            Assert.AreEqual(Title, AsoUdonCall.Received(Player("Adder"), "title"));

            Titles("Adder").SendCustomEvent("_OnMediaReady");
            Load("Refused", 5, Me, true, false);
            yield return Wait(4.0);
            Assert.AreEqual(1, _hits, "a reload fetches nothing, and neither does a client that may not set the title");

            Player("Adder").SetProgramVariable("simMediaId", 6);
            Assert.AreEqual("", Local("Adder"), "the title belongs to the media it was fetched for");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator TheAuthorityStepsInAfterEightMoreSeconds()
        {
            Build("Silent", "Titled", "Viewer", "NoAdder");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(Me, "Adder", "Me");
            Serve();
            Load("Silent", 1, 99, true, true);
            Load("Titled", 2, 99, true, true);
            Load("Viewer", 3, 99, false, true);
            Load("NoAdder", 4, -1, true, true);
            yield return Wait(4.0);
            Assert.AreEqual(1, _hits, "media without an adder does not wait for one");
            Assert.AreEqual(1, Shared("NoAdder"));
            Player("Titled").SetProgramVariable("simTitle", "Set by its adder");
            yield return Wait(5.7);
            Assert.AreEqual(1, _hits);
            yield return Wait(2.5);
            Assert.AreEqual(2, _hits);
            Assert.AreEqual(1, Shared("Silent"));
            Assert.AreEqual(0, Shared("Titled"));
            Assert.AreEqual(0, Shared("Viewer"));

            Player("Viewer").SetProgramVariable("simAuthority", true);
            yield return Wait(10.5);
            Assert.AreEqual(1, Shared("Viewer"), "a client that becomes the authority later takes over the duty");
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator AHitchDoesNotLeaveTheTitleToAnOlderTimer()
        {
            Build("Hitch");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(Me, "Adder", "Me");
            Serve();
            Load("Hitch", 1, 99, false, true);
            yield return Wait(3.0);
            // The load of the next media stops the frame, so its delayed event comes that much too early.
            Thread.Sleep(1200);
            Load("Hitch", 2, Me, false, true);
            yield return Wait(4.0);
            Assert.AreEqual(1, Shared("Hitch"));
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ATitleGivesWayToASubtitleAndALateOneIsDropped()
        {
            Build("Subtitle", "Late", "Missing", "Busy");
            yield return new EnterPlayMode();
            yield return null;
            AsoFakePlayers.Join(Me, "Adder", "Me");
            Serve();
            LogAssert.ignoreFailingMessages = true;
            Player("Subtitle").SetProgramVariable("simDownloadPending", true);
            Load("Subtitle", 1, Me, false, true);
            yield return Wait(4.0);
            Assert.AreEqual(0, _hits);
            Player("Subtitle").SetProgramVariable("simDownloadPending", false);
            yield return Wait(1.7);
            Assert.AreEqual(1, Shared("Subtitle"));

            Load("Missing", 1, Me, false, true, "/missing");
            Player("Busy").SetProgramVariable("simRefusal", AsoK.RES_RATE_LIMITED);
            Load("Busy", 1, Me, false, true);
            _delayMs = 1000;
            Load("Late", 1, Me, false, true);
            yield return Wait(2.5);
            Player("Late").SetProgramVariable("simMediaId", 2);
            // The SDK serves one string download per 5 seconds, in the editor too.
            double until = Time.realtimeSinceStartupAsDouble + 30.0;
            while (_hits < 4 && Time.realtimeSinceStartupAsDouble < until) yield return null;
            Assert.AreEqual(4, _hits);
            yield return Wait(2.0);
            Assert.AreEqual(0, Shared("Late"));
            Assert.AreEqual("", Local("Late"));
            Assert.AreEqual(0, Shared("Missing"));
            Assert.AreEqual("", Local("Missing"));
            Assert.GreaterOrEqual(Shared("Busy"), 1);
            Assert.AreEqual(Title, Local("Busy"));
            Assert.AreEqual(1, Player("Busy").GetProgramVariable("localTitleEvents"));
            Player("Busy").SetProgramVariable("simRefusal", AsoK.RES_OK);
            yield return Wait(5.7);
            Assert.AreEqual(1, Player("Busy").GetProgramVariable("acceptedTitles"), "a request refused for its rate is asked again");
        }
    }
}
