using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Asoyon.Editor;
using NUnit.Framework;
using UdonSharp;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // Draws the inspectors in a real window. If ASO_SHOTS names a folder, each picture is saved there.
    public class AsoInspectorTests
    {
        private const int Width = 420;

        private sealed class Host : EditorWindow
        {
            public UnityEditor.Editor Shown;
            public Exception Failure;
            public float Bottom;

            private void OnGUI()
            {
                if (Shown == null) return;
                try
                {
                    EditorGUIUtility.wideMode = true;
                    EditorGUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
                    Shown.OnInspectorGUI();
                    EditorGUILayout.EndVertical();
                    if (Event.current.type == EventType.Repaint) Bottom = GUILayoutUtility.GetLastRect().yMax;
                }
                catch (Exception failure) when (!(failure is ExitGUIException))
                {
                    Failure = failure;
                }
            }
        }

        private AsoPlayerScene scene;

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("Needs a graphics device.");
            scene = new AsoPlayerScene();
        }

        [TearDown]
        public void TearDown()
        {
            scene?.Dispose();
        }

        private static void Draw(Object target, string name, int height, Action<UnityEditor.Editor> prepare = null)
        {
            Host window = ScriptableObject.CreateInstance<Host>();
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(target);
            // UdonSharp wraps this inspector in its own editor and shows it with UI Toolkit.
            object inner = editor.GetType().GetField("_userEditor", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(editor);
            try
            {
                prepare?.Invoke(editor);
                window.Shown = inner as UnityEditor.Editor ?? editor;
                window.ShowPopup();
                window.position = new Rect(50, 50, Width, height);
                AsoWindowShot.Draw(window);
                AsoWindowShot.Draw(window, name);
                Assert.IsNull(window.Failure, name + ": " + window.Failure);
                Assert.Greater(window.Bottom, 60f, name + " drew nothing");
            }
            finally
            {
                window.Close();
                Object.DestroyImmediate(editor);
            }
        }

        [Test]
        public void EveryTabDraws([Values] AsoConfigTab tab)
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoConfigTab before = AsoConfigEditor.Tab;
            try
            {
                AsoConfigEditor.Tab = tab;
                Draw(config, (int)tab + " " + tab, 900);
            }
            finally
            {
                AsoConfigEditor.Tab = before;
            }
        }

        [Test]
        public void TheOpenFoldoutsDraw()
        {
            AsoConfig config = scene.Add();
            config.domainFilterMode = AsoDomainFilter.AllowList;
            config.domainList = new[] { "youtube.com", "https://vimeo.com/1" };
            string[] keys = { "Asoyon.Actions", "Asoyon.Timing", "Asoyon.StateTextures", "Asoyon.Textures" };
            AsoConfigTab before = AsoConfigEditor.Tab;
            foreach (string key in keys) SessionState.SetBool(key, true);
            try
            {
                foreach (AsoConfigTab tab in new[] { AsoConfigTab.Permissions, AsoConfigTab.Screens, AsoConfigTab.Advanced })
                {
                    AsoConfigEditor.Tab = tab;
                    Draw(config, "open " + tab, 1050);
                }
            }
            finally
            {
                foreach (string key in keys) SessionState.EraseBool(key);
                AsoConfigEditor.Tab = before;
            }
        }

        [Test]
        public void TheOtherInspectorsDraw()
        {
            AsoConfig config = scene.Add(AsoMenuSetup.Preset("With Playlist"));
            AsoPlaylistEntry entry = config.autoplayPlaylist.entries[0];
            entry.variants = new[] { new AsoPlaylistVariant() };
            entry.subtitles = new[] { new AsoPlaylistSubtitle { lang = "ja" } };
            Draw(config.GetComponentInChildren<AsoScreen>(), "Screen", 500);
            Draw(config.GetComponentInChildren<AsoSpeaker>(), "Speaker", 400);
            Draw(config.autoplayPlaylist, "Playlist", 900, editor => ((AsoPlaylistEditor)editor).Open(0));
            SessionState.SetBool("Asoyon.Baked", true);
            try
            {
                foreach (UdonSharpBehaviour behaviour in config.GetComponentsInChildren<UdonSharpBehaviour>(true)) Draw(behaviour, "Internal " + behaviour.GetType().Name, 900);
            }
            finally
            {
                SessionState.EraseBool("Asoyon.Baked");
            }
        }

        [Test]
        public void EveryInspectorAndWindowShowsTheCredit()
        {
            string[] drawn = Directory.GetFiles(AsoAssets.Pkg + "/Editor", "*.cs", SearchOption.AllDirectories)
                .Where(path => Regex.IsMatch(File.ReadAllText(path), @"void (OnInspectorGUI|OnGUI)\(\)")).ToArray();
            Assert.GreaterOrEqual(drawn.Length, 9);
            foreach (string path in drawn) StringAssert.Contains("AsoGui.Credit();", File.ReadAllText(path), path);
        }

        [Test]
        public void TheCreditNamesTheAuthorOfThePackage()
        {
            UnityEditor.PackageManager.PackageInfo package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AsoAssets.Pkg);
            Assert.AreEqual(package.displayName + " by " + package.author.name, AsoAssets.Credit);
            StringAssert.StartsWith(AsoAssets.Home, package.documentationUrl);
        }

        [Test]
        public void EveryFieldOfTheConfigIsOnATab()
        {
            string source = File.ReadAllText(AsoAssets.Pkg + "/Editor/Inspectors/AsoConfigEditor.cs");
            foreach (FieldInfo field in typeof(AsoConfig).GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                StringAssert.Contains("\"" + field.Name, source, field.Name + " cannot be set in the inspector");
            }
        }
    }
}
