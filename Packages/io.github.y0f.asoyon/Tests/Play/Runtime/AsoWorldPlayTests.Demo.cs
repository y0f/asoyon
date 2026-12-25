using System;
using System.Collections;
using System.IO;
using System.Linq;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Tests
{
    // The demo scene as shipped in the package.
    public partial class AsoWorldPlayTests
    {
        private const string DemoRoot = "asoyon";

        private static void OpenTheDemo()
        {
            AsoShellRig.NewScene();
            EditorSceneManager.OpenScene(AsoDemoBuilder.ScenePath);
            AsoConfig config = Object.FindObjectOfType<AsoConfig>();
            config.timing.settleFallback = 0.5;
            config.persistenceScope = Guid.NewGuid().ToString("N").Substring(0, 8);
            // The demo videos are on YouTube, which goes to AVPro.
            foreach (int kind in new[] { AsoK.BACKEND_UNITY, AsoK.BACKEND_AVPRO })
            {
                AsoBackendSim sim = StandInFor(config, kind);
                sim.duration = 634f;
            }
            SessionState.SetBool(InPlay, true);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheDemoScenePlaysItsFirstFilm()
        {
            OpenTheDemo();
            yield return new EnterPlayMode();
            yield return TheDemoScenePlaysItsFirstFilmInPlay();
        }

        private static IEnumerator TheDemoScenePlaysItsFirstFilmInPlay()
        {
            Running a = new Running(DemoRoot);
            yield return Until(() => a.Plays && a.Title == "Big Buck Bunny", 20, "the first film");
            Scene scene = SceneManager.GetActiveScene();
            yield return Until(() => AsoSceneProcessor.InScene<TMP_Text>(scene).Any(line => line.isActiveAndEnabled && line.text.StartsWith("These lines come from a subtitle file")), 10, "subtitles on the screen");
            yield return AsoShellRig.Wait(0.5);
            CustomRenderTexture output = (CustomRenderTexture)a.Get<AsoOutput>("outputTexture");
            Assert.IsTrue(output.useMipMap);
            Material room = scene.GetRootGameObjects().Single(o => o.name == "Room").transform.Find("Floor").GetComponent<Renderer>().sharedMaterial;
            Assert.AreEqual(output, room.GetTexture("_Screen"), "the floor mirrors the texture the player draws into");
            Assert.IsNotNull(Shader.GetGlobalTexture("_Udon_VideoTex"), "avatars have a picture");

            UdonBehaviour lamp = Item(scene, "Light Switch"), sign = Item(scene, "Link");
            // Both are 0 under black light, so a room looks the same before its script runs.
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_Udon_AsoDemoLit"), "a room starts dark");
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_Udon_AsoDemoPlain"), "and under black light");
            Assert.AreEqual("Lights on", lamp.InteractionText);
            lamp.Interact();
            yield return Until(() => Shader.GetGlobalFloat("_Udon_AsoDemoLit") == 1f, 5, "the light");
            Assert.AreEqual("Lights off", lamp.InteractionText);
            Assert.AreEqual(1f, Shader.GetGlobalFloat("_Udon_AsoDemoPlain"), "a lit room has no black light");
            lamp.Interact();
            yield return Until(() => Shader.GetGlobalFloat("_Udon_AsoDemoLit") == 0f, 5, "the dark");
            Assert.AreEqual(1f, Shader.GetGlobalFloat("_Udon_AsoDemoPlain"), "a dark room for a film has no black light");
            Assert.AreEqual("Black light", lamp.InteractionText);
            lamp.Interact();
            yield return AsoShellRig.Wait(0.3);
            lamp.Interact();
            yield return Until(() => Shader.GetGlobalFloat("_Udon_AsoDemoLit") == 1f && Shader.GetGlobalFloat("_Udon_AsoDemoPlain") == 1f, 5, "the light, when the next press comes during the fade");
            lamp.Interact();
            lamp.Interact();
            yield return Until(() => Shader.GetGlobalFloat("_Udon_AsoDemoLit") == 0f && Shader.GetGlobalFloat("_Udon_AsoDemoPlain") == 0f, 5, "the black light");

            GameObject panel = sign.transform.Find("Panel").gameObject;
            sign.Interact();
            Assert.IsTrue(panel.activeSelf);
            Assert.IsFalse(sign.GetComponent<Collider>().enabled, "the panel takes the laser");
            panel.GetComponentInChildren<Button>().onClick.Invoke();
            Assert.IsFalse(panel.activeSelf);
            Assert.IsTrue(sign.GetComponent<Collider>().enabled);
        }

        private static UdonBehaviour Item(Scene scene, string name)
        {
            return scene.GetRootGameObjects().Single(o => o.name == "Room").transform.Find(name).GetComponent<UdonBehaviour>();
        }
    }
}
