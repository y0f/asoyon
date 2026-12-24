using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Asoyon.Editor;
using NUnit.Framework;
using UdonSharp;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // Draws the inspectors in a real window. With ASO_SHOTS set to a folder, each picture is written there.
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
            // UdonSharp puts its own editor around ours and shows it with UI Toolkit.
            object inner = editor.GetType().GetField("_userEditor", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(editor);
            try
            {
                prepare?.Invoke(editor);
                window.Shown = inner as UnityEditor.Editor ?? editor;
                window.ShowPopup();
                window.position = new Rect(50, 50, Width, height);
                object view = typeof(EditorWindow).GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                MethodInfo repaint = view.GetType().GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                repaint.Invoke(view, null);
                repaint.Invoke(view, null);
                Assert.IsNull(window.Failure, name + ": " + window.Failure);
                Assert.Greater(window.Bottom, 60f, name + " drew nothing");
                string folder = Environment.GetEnvironmentVariable("ASO_SHOTS");
                if (!string.IsNullOrEmpty(folder)) Save(view, Path.Combine(folder, name + (EditorGUIUtility.isProSkin ? " dark" : " light") + ".png"), Width, height);
            }
            finally
            {
                window.Close();
                Object.DestroyImmediate(editor);
            }
        }

        internal static void Save(object view, string path, int width, int height)
        {
            RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            view.GetType().GetMethod("GrabPixels", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(view, new object[] { target, new Rect(0, 0, width, height) });
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = previous;
            Color32[] pixels = picture.GetPixels32();
            picture.SetPixels32(Enumerable.Range(0, height).SelectMany(row => pixels.Skip((height - 1 - row) * width).Take(width)).ToArray());
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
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
