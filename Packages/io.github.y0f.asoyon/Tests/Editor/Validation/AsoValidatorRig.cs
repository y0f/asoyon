using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace Asoyon.Tests
{
    // A scene with one sound player, in a project where nothing is wrong.
    public sealed class AsoValidatorRig : IDisposable
    {
        public readonly AsoPlayerScene Scene = new AsoPlayerScene();
        public readonly AsoConfig Config;

        private AsoStandIns packages = new AsoStandIns();

        public BuildTarget Target = BuildTarget.StandaloneWindows64;
        public Action<AsoValidatorScene> Project = scene => { };

        public AsoValidatorRig(string prefab = AsoMenuSetup.PrefabPath)
        {
            Config = Scene.Add(prefab);
        }

        public void LightVolumesTwo()
        {
            packages.Dispose();
            packages = new AsoStandIns(true);
        }

        public AsoPlayerParts Parts => new AsoPlayerParts(Config);

        public List<AsoFinding> Check()
        {
            return Check(Scene.Scene);
        }

        // What a creator finds after closing and opening the scene.
        public List<AsoFinding> CheckSaved()
        {
            string path = Folder() + "/Saved.unity";
            EditorSceneManager.SaveScene(Scene.Scene, path);
            bool fail = LogAssert.ignoreFailingMessages;
            // UdonSharp reports a script that a case left without its behaviour.
            LogAssert.ignoreFailingMessages = true;
            try
            {
                return Check(EditorSceneManager.OpenScene(path, OpenSceneMode.Single));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = fail;
            }
        }

        private List<AsoFinding> Check(UnityEngine.SceneManagement.Scene scene)
        {
            AsoValidatorScene facts = new AsoValidatorScene(scene, Target) { AVProStub = true, Sdk = "3.10.7", TextSettings = null };
            Project(facts);
            return AsoValidatorRules.Check(facts);
        }

        public AsoFinding[] Of(string code)
        {
            return Check().Where(finding => finding.Code == code).ToArray();
        }

        public T Add<T>(string name = "Added") where T : Component
        {
            return new GameObject(name).AddComponent<T>();
        }

        public AsoAudioLinkStandIn AudioLink()
        {
            return new GameObject("AudioLink").AddUdonSharpComponent<AsoAudioLinkStandIn>();
        }

        public AsoPlaylist List(params AsoPlaylistEntry[] entries)
        {
            AsoPlaylist list = AsoConfigEditor.AddPlaylist(Config);
            list.entries = entries;
            return list;
        }

        public static AsoPlaylistEntry Entry(string url, string mobile = "")
        {
            return new AsoPlaylistEntry { title = "A video", url = new VRC.SDKBase.VRCUrl(url), urlMobile = new VRC.SDKBase.VRCUrl(mobile) };
        }

        public static AsoPlaylistEntry Subtitled(TextAsset file)
        {
            AsoPlaylistEntry entry = Entry("https://vimeo.com/1");
            entry.subtitles = new[] { new AsoPlaylistSubtitle { lang = "en", file = file } };
            return entry;
        }

        // In the folder the scene cleans up.
        public static string Folder()
        {
            if (!AssetDatabase.IsValidFolder(AsoPlayerTextures.DataFolder)) AssetDatabase.CreateFolder("Assets", "AsoyonData");
            return AsoPlayerTextures.DataFolder;
        }

        public static T Import<T>(string name, byte[] bytes) where T : UnityEngine.Object
        {
            string path = Folder() + "/" + name;
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path);
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        public static TextAsset Text(string name, string text)
        {
            return Import<TextAsset>(name, new System.Text.UTF8Encoding(false).GetBytes(text));
        }

        public void Dispose()
        {
            packages.Dispose();
            Scene.Dispose();
        }
    }
}
