using System;
using System.Collections.Generic;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Asoyon.Tests
{
    // A player with stand-ins for the other packages, or with the real packages when they are installed.
    public sealed class AsoIntegrationScene : IDisposable
    {
        public readonly AsoPlayerScene Players = new AsoPlayerScene();

        private readonly Func<string, Type> before = AsoForeign.Find;

        public AsoIntegrationScene(params (string name, Type type)[] standIns)
        {
            Dictionary<string, Type> types = standIns.ToDictionary(pair => pair.name, pair => pair.type);
            AsoForeign.Find = name => types.TryGetValue(name, out Type type) ? type : null;
        }

        // Uses the real package, or ignores the test when it is not installed.
        public static AsoIntegrationScene Real(AsoIntegration package)
        {
            if (AsoForeign.FindLoaded(package.Type) == null) Assert.Ignore(package.Name + " is not installed.");
            AsoIntegrationScene scene = new AsoIntegrationScene();
            AsoForeign.Find = AsoForeign.FindLoaded;
            return scene;
        }

        public void Dispose()
        {
            AsoForeign.Find = before;
            Players.Dispose();
        }

        public Component Add(string type, string name = null)
        {
            return AsoForeign.Add(new GameObject(name ?? type.Split('.').Last()), type);
        }

        public static AsoScreen Main(AsoConfig config)
        {
            return config.transform.Find("Screen").GetComponent<AsoScreen>();
        }

        public static AsoScreen Screen(AsoConfig config, string name, PrimitiveType shape, Vector3 scale)
        {
            GameObject item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.localScale = scale;
            AsoScreen screen = item.AddComponent<AsoScreen>();
            screen.config = config;
            return screen;
        }

        // Checks that the setup is complete and that a second run writes nothing.
        public void Settled(AsoIntegration package, AsoConfig config)
        {
            Assert.IsEmpty(package.Missing(config), string.Join("\n", package.Missing(config)));
            Dictionary<Component, string> state = State();
            AsoIntegrationSetup.Setup(package, config);
            Dictionary<Component, string> after = State();
            CollectionAssert.AreEquivalent(state.Keys, after.Keys);
            foreach (KeyValuePair<Component, string> pair in state) Assert.AreEqual(pair.Value, after[pair.Key], pair.Key.name + " " + pair.Key.GetType().Name);
        }

        // Checks that one undo takes back all of the setup and nothing else.
        public void Undone(AsoIntegration package, AsoConfig config)
        {
            Dictionary<Component, string> before = Values();
            AsoIntegrationSetup.Setup(package, config);
            Assert.IsNotEmpty(before.Where(pair => pair.Value != EditorJsonUtility.ToJson(pair.Key)), "the setup changed nothing");
            // With the real LTCGI, Unity sometimes logs an assertion of its own during the undo. Only the state afterwards matters.
            LogAssert.ignoreFailingMessages = AsoForeign.Find == AsoForeign.FindLoaded && package == AsoIntegrationSetup.Ltcgi;
            Undo.PerformUndo();
            LogAssert.ignoreFailingMessages = false;
            Dictionary<Component, string> after = Values();
            CollectionAssert.AreEquivalent(before.Keys, after.Keys);
            foreach (KeyValuePair<Component, string> pair in before) Assert.AreEqual(pair.Value, after[pair.Key], pair.Key.name + " " + pair.Key.GetType().Name);
        }

        private Dictionary<Component, string> Values()
        {
            return AsoSceneProcessor.InScene<Component>(Players.Scene).Where(item => item != null && !(item is CanvasRenderer)).ToDictionary(item => item, item => EditorJsonUtility.ToJson(item));
        }

        private Dictionary<Component, string> State()
        {
            // The canvas marks its renderers dirty by itself, and prefabs of other packages have missing scripts.
            return AsoSceneProcessor.InScene<Component>(Players.Scene).Where(item => item != null && !(item is CanvasRenderer)).ToDictionary(item => item, item => EditorUtility.GetDirtyCount(item) + EditorJsonUtility.ToJson(item));
        }
    }
}
