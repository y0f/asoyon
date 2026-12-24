using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Asoyon.Core;
using Asoyon.Tests.Sim;
using NUnit.Framework;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Components;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;

namespace Asoyon.Tests
{
    // One complete player with a simulated backend: Build makes it in the open scene, the constructor finds it again in play mode,
    // where everything goes through the compiled Udon programs.
    public sealed class AsoShellRig
    {
        public const string MAIN = "https://example.com/main.mp4";
        private const string SceneKey = "Asoyon.AsoShellRig.scene";
        private const string Textures = "Packages/io.github.y0f.asoyon/Runtime/RenderTextures/";

        // What a test changes before the scene is entered.
        public sealed class Parts
        {
            public GameObject Root;
            public AsoPlayer Player;
            public AsoBackendSim Backend;
            public AsoAudio Audio;
            public AsoOutput Output;
            public AsoLoadScheduler Scheduler;
            public AsoListenerSpy Spy;
            public AsoHookSpy Hook;
            public AsoFilterSpy Filter;

            public T Add<T>(string name) where T : UdonSharpBehaviour
            {
                GameObject child = new GameObject(name);
                child.transform.SetParent(Root.transform);
                return child.AddUdonSharpComponent<T>();
            }
        }

        public readonly GameObject Root;
        public readonly UdonBehaviour Player;
        public readonly UdonBehaviour Queue;
        public readonly UdonBehaviour History;
        public readonly UdonBehaviour Backend;
        public readonly UdonBehaviour Audio;
        public readonly UdonBehaviour Output;
        public readonly UdonBehaviour Scheduler;
        public readonly UdonBehaviour Spy;
        public readonly UdonBehaviour Hook;
        public readonly UdonBehaviour Filter;

        private readonly UdonBehaviour caller;

        public AsoShellRig(string name)
        {
            Root = Array.Find(SceneManager.GetActiveScene().GetRootGameObjects(), o => o.name == name);
            Assert.IsNotNull(Root, name);
            Player = Of("Sync", typeof(AsoPlayer));
            Queue = Of("Sync", typeof(AsoQueueStore));
            History = Of("Sync", typeof(AsoHistoryStore));
            Backend = Of("Backend", typeof(AsoBackendSim));
            Audio = Of("Audio", typeof(AsoAudio));
            Output = Of("Output", typeof(AsoOutput));
            Scheduler = Of("Scheduler", typeof(AsoLoadScheduler));
            Spy = Of("Spy", typeof(AsoListenerSpy));
            Hook = Of("Hook", typeof(AsoHookSpy));
            Filter = Of("Filter", typeof(AsoFilterSpy));
            caller = Of("Caller", typeof(AsoPlayerCaller));
        }

        public UdonBehaviour Of(string child, Type type)
        {
            foreach (UdonBehaviour udon in Root.transform.Find(child).GetComponents<UdonBehaviour>())
            {
                if (((UdonSharpProgramAsset)udon.programSource).sourceCsScript.GetClass() == type) return udon;
            }
            throw new MissingComponentException(child + " has no " + type.Name);
        }

        // As VRChat runs a received event; the SDK keeps the method to itself.
        public static void InNetworkCall(VRCPlayerApi caller, Action body)
        {
            typeof(NetworkCalling).GetMethod("WithNetworkCallingContext", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { caller, body });
        }

        // SendCustomNetworkEvent has one overload per number of arguments; this takes them as they come.
        public static void SendNetworkEvent(UdonBehaviour receiver, NetworkEventTarget target, string name, object[] args)
        {
            Delegate send = (Delegate)typeof(NetworkCalling).GetProperty("SendCustomNetworkEventProxy", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            send.DynamicInvoke(receiver, target, name, new Memory<object>(args));
        }

        public static void NewScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                // Without an editor in front of it there is nobody's work to lose, only what the test before this one left.
                if (!Application.isBatchMode && SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("An open scene has unsaved changes; this test replaces the open scenes.");
            }
            SessionState.SetString(SceneKey, SceneManager.GetActiveScene().path);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject world = new GameObject("World");
            world.AddComponent<VRCSceneDescriptor>().spawns = new[] { world.transform };
        }

        public static void RestoreScene()
        {
            string scene = SessionState.GetString(SceneKey, null);
            if (scene == null) return;
            SessionState.EraseString(SceneKey);
            // The output writes into the render textures and materials of the package, which outlive play mode: what is on disk counts again.
            foreach (string texture in new[] { "Output", "Global", "Raw" })
            {
                CustomRenderTexture target = AssetDatabase.LoadAssetAtPath<CustomRenderTexture>(Textures + "asoyon " + texture + ".asset");
                target.updateMode = CustomRenderTextureUpdateMode.OnDemand;
                if (target.material != null) Resources.UnloadAsset(target.material);
            }
            if (scene.Length > 0) EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        public static void Build(string name, Action<Parts> change = null)
        {
            Parts p = new Parts { Root = new GameObject(name) };
            GameObject sync = new GameObject("Sync");
            sync.transform.SetParent(p.Root.transform);
            p.Player = sync.AddUdonSharpComponent<AsoPlayer>();
            AsoQueueStore queue = sync.AddUdonSharpComponent<AsoQueueStore>();
            AsoHistoryStore history = sync.AddUdonSharpComponent<AsoHistoryStore>();
            p.Scheduler = p.Add<AsoLoadScheduler>("Scheduler");
            p.Backend = p.Add<AsoBackendSim>("Backend");
            p.Audio = p.Add<AsoAudio>("Audio");
            p.Output = p.Add<AsoOutput>("Output");
            p.Spy = p.Add<AsoListenerSpy>("Spy");
            p.Hook = p.Add<AsoHookSpy>("Hook");
            p.Filter = p.Add<AsoFilterSpy>("Filter");
            p.Add<AsoPlayerCaller>("Caller").player = p.Player;
            p.Add<AsoLoopbackBridge>("Bridge");

            queue.player = p.Player;
            history.player = p.Player;
            p.Backend.player = p.Player;
            p.Backend.kind = AsoK.BACKEND_UNITY;
            p.Backend.loadDelay = 0.2f;
            p.Backend.texture = AssetDatabase.LoadAssetAtPath<Texture>("Packages/io.github.y0f.asoyon/Runtime/Textures/asoyon Standby.png");
            p.Audio.player = p.Player;
            p.Audio.defaultVolume = 0.5f;
            p.Output.player = p.Player;
            p.Output.outputTexture = AssetDatabase.LoadAssetAtPath<CustomRenderTexture>(Textures + "asoyon Output.asset");
            p.Output.globalTexture = AssetDatabase.LoadAssetAtPath<CustomRenderTexture>(Textures + "asoyon Global.asset");
            p.Output.rawTexture = AssetDatabase.LoadAssetAtPath<CustomRenderTexture>(Textures + "asoyon Raw.asset");
            p.Output.stateTextures = new Texture[6];
            p.Output.publishGlobals = true;

            p.Player.queueStore = queue;
            p.Player.historyStore = history;
            p.Player.scheduler = p.Scheduler;
            p.Player.backends = new AsoBackend[] { p.Backend };
            p.Player.audioOut = p.Audio;
            p.Player.output = p.Output;
            p.Player.listeners = new AsoListener[] { p.Spy };
            p.Player.cfgI = SimBag.DefaultCfgI();
            p.Player.cfgD = SimBag.DefaultCfgD();
            // A first visitor waits five seconds for a state that somebody else may hold; there is nobody here.
            p.Player.cfgD[AsoK.CD_SETTLE_FALLBACK] = 0.5;
            p.Player.cfgD[AsoK.CD_TICK_IDLE] = 0.5;
            p.Player.defaultUrl = VRCUrl.Empty;
            p.Player.defaultUrlMobile = VRCUrl.Empty;
            if (change != null) change(p);
            foreach (UdonSharpBehaviour behaviour in p.Root.GetComponentsInChildren<UdonSharpBehaviour>(true)) UdonSharpEditorUtility.CopyProxyToUdon(behaviour);
        }

        public object[] Bag { get { return (object[])Player.GetProgramVariable("_bag"); } }
        public int Local { get { return I(AsoK.I_LOCAL); } }
        public bool Acts { get { return Bag != null && I(AsoK.I_ROLE) == AsoK.R_AUTHORITY && I(AsoK.I_CONFIRMED) != 0; } }
        public string Url { get { return ((VRCUrl[])Bag[AsoK.BAG_U])[AsoK.U_MAIN].Get(); } }
        public string Title { get { return ((string[])Bag[AsoK.BAG_S])[AsoK.S_TITLE]; } }
        public int[] QueueIds { get { return (int[])Bag[AsoK.BAG_Q_ID]; } }
        public int Loads { get { return (int)Backend.GetProgramVariable("loadCount"); } }
        public float Position { get { return (float)Backend.GetProgramVariable("position"); } }
        public bool BackendPlays { get { return (bool)Backend.GetProgramVariable("playing"); } }

        public int I(int index)
        {
            return ((int[])Bag[AsoK.BAG_I])[index];
        }

        public object Call(string method, params object[] args)
        {
            caller.SetProgramVariable("method", method);
            caller.SetProgramVariable("args", args);
            caller.SendCustomEvent("_Call");
            Assert.AreEqual(true, caller.GetProgramVariable("known"), method);
            return caller.GetProgramVariable("result");
        }

        public int Request(string method, params object[] args)
        {
            return (int)Call(method, args);
        }

        // A request the kernel answers at once: the caller is the acting authority.
        public int Ask(string method, params object[] args)
        {
            int request = Request(method, args);
            if (request < 0) return I(AsoK.I_LAST_REFUSAL);
            return ResultOf(request);
        }

        // An edit of the queue is answered once the queue shows it, which takes until the next tick.
        public IEnumerator Asks(int expected, string method, params object[] args)
        {
            int request = Request(method, args);
            if (request < 0)
            {
                Assert.AreEqual(expected, I(AsoK.I_LAST_REFUSAL), method);
                yield break;
            }
            yield return Until(() => ResultOf(request) >= 0, 15, method + " is answered");
            Assert.AreEqual(expected, ResultOf(request), method);
        }

        // -1 while the request has no result yet.
        public int ResultOf(int request)
        {
            string start = "RequestResult " + request + ",";
            foreach (string entry in Entries(Spy))
            {
                if (entry.StartsWith(start, StringComparison.Ordinal)) return int.Parse(entry.Substring(start.Length));
            }
            return -1;
        }

        public static List<string> Entries(UdonBehaviour spy)
        {
            string[] entries = (string[])spy.GetProgramVariable("entries");
            int count = Math.Min((int)spy.GetProgramVariable("count"), entries.Length);
            return new List<string>(entries).GetRange(0, count);
        }

        public static void Forget(UdonBehaviour spy)
        {
            spy.SetProgramVariable("count", 0);
        }

        public int Count(string entry)
        {
            return Entries(Spy).FindAll(e => e == entry || e.StartsWith(entry + " ", StringComparison.Ordinal)).Count;
        }

        // The entries must appear in this order, with anything between them.
        public static void AssertOrder(UdonBehaviour spy, params string[] expected)
        {
            List<string> entries = Entries(spy);
            int at = 0;
            foreach (string entry in entries)
            {
                if (at < expected.Length && entry == expected[at]) at++;
            }
            if (at < expected.Length) Assert.Fail("no \"" + expected[at] + "\" in its place among: " + string.Join(" | ", entries));
        }

        public static IEnumerator Until(Func<bool> done, double seconds, string what)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartupAsDouble > limit) Assert.Fail("within " + seconds + " s: " + what);
                yield return null;
            }
        }

        public static IEnumerator Wait(double seconds)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }

        public IEnumerator Acting()
        {
            return Until(() => Acts, 15, Root.name + " becomes the acting authority");
        }

        // From a running player to the given address on the screen.
        public IEnumerator Play(string url = MAIN)
        {
            yield return Acting();
            Assert.AreEqual(AsoK.RES_OK, Ask("PlayUrl", new VRCUrl(url), VRCUrl.Empty));
            yield return Until(() => Local == AsoK.L_PLAYING && Url == url && BackendPlays, 20, url + " plays");
        }

        // Every synced number, text, URL and array of the three objects, to show that nothing changed.
        public string Shared()
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            foreach (KeyValuePair<UdonBehaviour, Type> each in Synced())
            {
                foreach (string field in SyncedFields(each.Value))
                {
                    object value = each.Key.GetProgramVariable(field);
                    text.Append(field).Append('=');
                    if (value is Array array) foreach (object item in array) text.Append(item is VRCUrl url ? url.Get() : item).Append(',');
                    else text.Append(value is VRCUrl single ? single.Get() : value);
                    text.Append(';');
                }
            }
            return text.ToString();
        }

        public Dictionary<UdonBehaviour, Type> Synced()
        {
            return new Dictionary<UdonBehaviour, Type>
            {
                { Player, typeof(AsoPlayer) }, { Queue, typeof(AsoQueueStore) }, { History, typeof(AsoHistoryStore) }
            };
        }

        public static string[] SyncedFields(Type type)
        {
            List<string> names = new List<string>();
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.IsDefined(typeof(UdonSyncedAttribute), true)) names.Add(field.Name);
            }
            return names.ToArray();
        }
    }
}
