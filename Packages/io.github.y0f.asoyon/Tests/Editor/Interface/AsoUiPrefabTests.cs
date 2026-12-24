using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.Udon;

namespace Asoyon.Tests
{
    // The generated prefabs, fonts and texts.
    public class AsoUiPrefabTests
    {
        private static readonly string[] Prefabs = { AsoUiBuilder.ControlsPath, AsoUiBuilder.RemotePath };

        private static readonly string[] Surfaces = { AsoUiBuilder.ControlsPath, AsoUiBuilder.RemotePath, AsoDebugPanelBuilder.PartPath };

        private static string[] Languages()
        {
            return AsoUiAudit.Languages();
        }

        private static GameObject Load(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, path);
            return prefab;
        }

        private static IEnumerable<KeyValuePair<Component, UnityEventBase>> Events(GameObject prefab)
        {
            foreach (Component part in prefab.GetComponentsInChildren<Component>(true))
            {
                Button button = part as Button;
                if (button != null) yield return new KeyValuePair<Component, UnityEventBase>(part, button.onClick);
                Slider slider = part as Slider;
                if (slider != null) yield return new KeyValuePair<Component, UnityEventBase>(part, slider.onValueChanged);
                ScrollRect scroll = part as ScrollRect;
                if (scroll != null) yield return new KeyValuePair<Component, UnityEventBase>(part, scroll.onValueChanged);
                InputField field = part as InputField;
                if (field != null) yield return new KeyValuePair<Component, UnityEventBase>(part, field.onValueChanged);
                UnityEngine.EventSystems.EventTrigger trigger = part as UnityEngine.EventSystems.EventTrigger;
                if (trigger == null) continue;
                foreach (UnityEngine.EventSystems.EventTrigger.Entry entry in trigger.triggers) yield return new KeyValuePair<Component, UnityEventBase>(part, entry.callback);
            }
        }

        [Test]
        public void EveryControlCallsAnEntryPointThatExists([ValueSource(nameof(Prefabs))] string path)
        {
            GameObject prefab = Load(path);
            int calls = 0;
            foreach (KeyValuePair<Component, UnityEventBase> found in Events(prefab))
            {
                for (int i = 0; i < found.Value.GetPersistentEventCount(); i++)
                {
                    UdonBehaviour target = found.Value.GetPersistentTarget(i) as UdonBehaviour;
                    Assert.IsNotNull(target, found.Key.name + " calls " + found.Value.GetPersistentTarget(i));
                    Assert.AreEqual("SendCustomEvent", found.Value.GetPersistentMethodName(i));
                    calls++;
                }
            }
            Assert.Greater(calls, 0);

            Type[] types = { typeof(AsoUI), typeof(AsoUIRow) };
            HashSet<string> names = new HashSet<string>(Regex.Matches(File.ReadAllText(path), @"m_StringArgument: (_\w+)").Cast<Match>().Select(m => m.Groups[1].Value));
            Assert.IsNotEmpty(names);
            string[] missing = names.Where(n => !types.Any(t => t.GetMethod(n, BindingFlags.Instance | BindingFlags.Public) != null)).ToArray();
            Assert.IsEmpty(missing, string.Join(", ", missing));
        }

        [Test]
        public void EveryEntryPointHasAControl()
        {
            string text = File.ReadAllText(AsoUiBuilder.ControlsPath) + File.ReadAllText(AsoUiBuilder.RemotePath);
            string[] unused = typeof(AsoUI).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.Name.StartsWith("_UI_", StringComparison.Ordinal) && !Regex.IsMatch(text, "m_StringArgument: " + m.Name + "\\s")).Select(m => m.Name).ToArray();
            Assert.IsEmpty(unused, string.Join(", ", unused));
        }

        [Test]
        public void NoControlTakesTheMovementKeys([ValueSource(nameof(Prefabs))] string path)
        {
            foreach (Selectable control in Load(path).GetComponentsInChildren<Selectable>(true)) Assert.AreEqual(Navigation.Mode.None, control.navigation.mode, control.name);
        }

        [Test]
        public void EverySurfaceHasATriggerOfItsSize([ValueSource(nameof(Surfaces))] string path)
        {
            VRCUiShape[] shapes = Load(path).GetComponentsInChildren<VRCUiShape>(true);
            Assert.IsNotEmpty(shapes);
            foreach (VRCUiShape shape in shapes)
            {
                BoxCollider box = shape.GetComponent<BoxCollider>();
                Assert.IsNotNull(box, shape.name + ": the SDK adds a solid one");
                Assert.IsTrue(box.isTrigger, shape.name);
                Rect rect = ((RectTransform)shape.transform).rect;
                Assert.AreEqual(rect.size, (Vector2)box.size, shape.name);
                Assert.AreEqual(rect.center, (Vector2)box.center, shape.name);
            }
        }

        [Test]
        public void TheGripOfTheRemoteIsNoSurface()
        {
            GameObject prefab = Load(AsoUiBuilder.RemotePath);
            Transform grip = prefab.GetComponentsInChildren<Transform>(true).Single(part => part.name == "Grip");
            Assert.IsNull(grip.GetComponentInParent<VRCUiShape>(true));
            Assert.IsEmpty(grip.GetComponentsInChildren<GraphicRaycaster>(true));
            RectTransform keys = (RectTransform)prefab.GetComponentInChildren<VRCUiShape>(true).transform;
            RectTransform strip = (RectTransform)grip;
            float below = keys.localPosition.y - keys.rect.height * keys.localScale.y;
            Assert.AreEqual(below, strip.localPosition.y, 1e-5f, "it lies right under the keys");
            BoxCollider hold = prefab.GetComponent<BoxCollider>();
            Assert.LessOrEqual(hold.center.y - hold.size.y / 2, below - strip.rect.height * strip.localScale.y + 1e-5f, "and the pickup covers it");
        }

        [Test]
        public void EveryPictureFontAndMaterialIsOurs([ValueSource(nameof(Prefabs))] string path)
        {
            HashSet<string> foreign = new HashSet<string>();
            foreach (string used in AssetDatabase.GetDependencies(path, true))
            {
                if (used.StartsWith(AsoUiAssets.Pkg, StringComparison.Ordinal) || used.EndsWith(".cs") || used.EndsWith(".dll") || used.Contains("/Editor") || used.StartsWith("Assets/SerializedUdonPrograms", StringComparison.Ordinal)) continue;
                foreign.Add(used);
            }
            Assert.IsEmpty(foreign, string.Join("\n", foreign));
            foreach (Graphic graphic in Load(path).GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TextMeshProUGUI text) StringAssert.StartsWith("asoyon Sans", text.font.name, graphic.name);
                else if (!(graphic is Text)) StringAssert.StartsWith("asoyon/UI", graphic.material.shader.name, graphic.name);
            }
        }

        [Test]
        public void TheLaserMeetsOnlyControls()
        {
            foreach (string path in Prefabs)
            {
                foreach (TextMeshProUGUI text in Load(path).GetComponentsInChildren<TextMeshProUGUI>(true)) Assert.IsFalse(text.raycastTarget, path + ": " + text.name);
            }
        }

        [Test]
        public void EveryBehaviourHasItsProgram([ValueSource(nameof(Prefabs))] string path)
        {
            UdonSharpBehaviour[] behaviours = Load(path).GetComponentsInChildren<UdonSharpBehaviour>(true);
            Assert.IsNotEmpty(behaviours);
            foreach (UdonSharpBehaviour behaviour in behaviours)
            {
                UdonBehaviour udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(behaviour);
                Assert.IsNotNull(udon, behaviour.name);
                Assert.AreSame(UdonSharpEditorUtility.GetUdonSharpProgramAsset(behaviour), udon.programSource, behaviour.name);
            }
        }

        [Test]
        public void EveryTextWithAKeyNamesAStringOfItsLanguageFile([ValueSource(nameof(Prefabs))] string path)
        {
            foreach (AsoLocalizedText text in Load(path).GetComponentsInChildren<AsoLocalizedText>(true)) Assert.GreaterOrEqual(Array.IndexOf(AsoStr.Keys, text.key), 0, text.name + ": " + text.key);
        }

        [Test]
        public void BuildingAgainChangesNothing()
        {
            byte[][] files = Prefabs.Select(File.ReadAllBytes).ToArray();
            try
            {
                AsoUiBuilder.Build();
                for (int i = 0; i < Prefabs.Length; i++)
                {
                    Assert.IsTrue(files[i].SequenceEqual(File.ReadAllBytes(Prefabs[i])), Prefabs[i] + ": run Tools > asoyon > Dev > Rebuild interface prefabs. Its object numbers have to stay: a world refers to them.");
                }
            }
            finally
            {
                for (int i = 0; i < Prefabs.Length; i++) File.WriteAllBytes(Prefabs[i], files[i]);
                AssetDatabase.Refresh();
            }
        }

        // Unity reads the numbers and writes the file as the builder left it.
        [Test]
        public void UnityKeepsTheObjectNumbers()
        {
            foreach (string path in Prefabs)
            {
                byte[] before = File.ReadAllBytes(path);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Assert.IsTrue(before.SequenceEqual(File.ReadAllBytes(path)), path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                    File.WriteAllBytes(path, before);
                    AssetDatabase.ImportAsset(path);
                }
            }
        }

        [Test]
        public void AnObjectKeepsItsNumberWhenOthersComeAndGo()
        {
            string[] names = { "Bar", "Label", "Label", "Icon" };
            Dictionary<string, long> first = Numbers(names);
            Dictionary<string, long> second = Numbers(new[] { "New", "Bar", "Label", "Icon", "Label", "Last" });
            foreach (KeyValuePair<string, long> one in first) Assert.AreEqual(one.Value, second[one.Key], one.Key);
            Assert.AreEqual(second.Count, second.Values.Distinct().Count());
        }

        // By place among those of the same name.
        private static Dictionary<string, long> Numbers(string[] names)
        {
            const string path = "Assets/AsoPrefabIds.prefab";
            GameObject root = new GameObject("Root");
            try
            {
                foreach (string name in names) new GameObject(name, typeof(BoxCollider), typeof(BoxCollider)).transform.SetParent(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                AsoPrefabIds.Apply(path);
                Dictionary<string, long> numbers = new Dictionary<string, long>();
                foreach (Transform child in AssetDatabase.LoadAssetAtPath<GameObject>(path).transform)
                {
                    string name = child.name;
                    while (numbers.ContainsKey(name + " 0")) name += "+";
                    UnityEngine.Object[] all = new UnityEngine.Object[] { child.gameObject }.Concat(child.GetComponents<Component>()).ToArray();
                    for (int i = 0; i < all.Length; i++)
                    {
                        Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(all[i], out string _, out long id));
                        numbers.Add(name + " " + i, id);
                    }
                }
                return numbers;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test]
        public void NoLabelIsCut([ValueSource(nameof(Languages))] string language)
        {
            using (AsoUiAudit audit = AsoUiAudit.Of(language))
            {
                Assert.Greater(audit.labels, 300);
                Assert.IsEmpty(audit.problems, string.Join("\n", audit.problems));
            }
        }

        // Texts

        private static string[][] Table(out string[] codes)
        {
            return AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out codes, out _, out _);
        }

        [Test]
        public void AllNineteenLanguagesAreComplete()
        {
            string[][] table = Table(out string[] codes);
            CollectionAssert.AreEquivalent(new[] { "en", "ja", "ko", "zh-CN", "zh-HK", "es", "fr", "de", "it", "pt", "pt-BR", "ru", "pl", "nl", "uk", "tr", "th", "id", "vi" }, codes);
            string[] english = table[Array.IndexOf(codes, "en")];
            List<string> problems = new List<string>();
            for (int l = 0; l < codes.Length; l++)
            {
                for (int k = 0; k < AsoStr.Keys.Length; k++)
                {
                    if (AsoStr.Keys[k] == null || !AsoStr.Keys[k].StartsWith("ui.", StringComparison.Ordinal) || english[k] == null) continue;
                    string text = table[l][k];
                    if (string.IsNullOrWhiteSpace(text)) problems.Add(codes[l] + " lacks " + AsoStr.Keys[k]);
                    else if (Holes(text) != Holes(english[k])) problems.Add(codes[l] + " " + AsoStr.Keys[k] + " has other placeholders: " + text);
                    else if (text != text.Trim() || text.Contains("<")) problems.Add(codes[l] + " " + AsoStr.Keys[k] + " is not clean: " + text);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        private static string Holes(string text)
        {
            return string.Join(",", Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal));
        }

        [Test]
        public void TheFontsHaveEveryCharacterOfTheTexts([Values("Medium", "SemiBold")] string weight)
        {
            HashSet<uint> known = new HashSet<uint>(AsoUiAssets.Scripts.SelectMany(s => AsoUiAssets.LoadFont(s, weight).characterTable).Select(c => c.unicode));
            string[][] table = Table(out string[] codes);
            HashSet<string> missing = new HashSet<string>();
            for (int l = 0; l < codes.Length; l++)
            {
                foreach (string text in table[l].Where(t => t != null))
                {
                    foreach (char c in text) if (c >= ' ' && !known.Contains(c)) missing.Add(codes[l] + " " + c + " U+" + ((int)c).ToString("X4"));
                }
            }
            Assert.IsEmpty(missing, string.Join("\n", missing) + "\nRebuild the fonts.");
        }

        [Test]
        public void TheFontsAreStaticAndNeedNoSourceFile()
        {
            foreach (string script in AsoUiAssets.Scripts)
            {
                foreach (string weight in new[] { "Medium", "SemiBold" })
                {
                    TMP_FontAsset font = AsoUiAssets.LoadFont(script, weight);
                    Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode, font.name);
                    Assert.IsNull(font.sourceFontFile, font.name);
                }
            }
        }

        // The tone of a Thai syllable stands above its vowel, not on it.
        [Test]
        public void ThaiTonesStandAboveTheirVowel([Values("Medium", "SemiBold")] string weight)
        {
            TMP_FontAsset font = AsoUiAssets.LoadFont("TH", weight);
            uint vowel = font.characterLookupTable[0xE34].glyphIndex;
            uint tone = font.characterLookupTable[0xE48].glyphIndex;
            TMP_GlyphPairAdjustmentRecord pair = font.fontFeatureTable.glyphPairAdjustmentRecords.Single(p => p.firstAdjustmentRecord.glyphIndex == vowel && p.secondAdjustmentRecord.glyphIndex == tone);
            float vowelTop = font.glyphLookupTable[vowel].metrics.horizontalBearingY;
            UnityEngine.TextCore.GlyphMetrics mark = font.glyphLookupTable[tone].metrics;
            Assert.Greater(mark.horizontalBearingY - mark.height + pair.secondAdjustmentRecord.glyphValueRecord.yPlacement, vowelTop);
        }

        // Theme

        [TestCase(AsoUI.PAL_PANEL, "231829")]
        [TestCase(AsoUI.PAL_PANE, "291d30")]
        [TestCase(AsoUI.PAL_KEY, "3d2c47")]
        [TestCase(AsoUI.PAL_SEL, "50395d")]
        [TestCase(AsoUI.PAL_NOW, "442a40")]
        [TestCase(AsoUI.PAL_WELL, "160f19")]
        [TestCase(AsoUI.PAL_TRACK, "7a5e89")]
        [TestCase(AsoUI.PAL_TEXT, "f5eaf2")]
        [TestCase(AsoUI.PAL_SOFT, "cabad2")]
        [TestCase(AsoUI.PAL_OFF, "957fa2")]
        [TestCase(AsoUI.PAL_ACCENT, "ff8fc0")]
        [TestCase(AsoUI.PAL_NOWTEXT, "ff8fc0")]
        [TestCase(AsoUI.PAL_PALE, "ffb9d9")]
        [TestCase(AsoUI.PAL_INK, "271722")]
        [TestCase(AsoUI.PAL_WARN, "ffc27a")]
        [TestCase(AsoUI.PAL_TRAIL, "ffcee5")]
        public void TheDefaultThemeIsTheOneOfTheDesign(int token, string hex)
        {
            Assert.AreEqual(hex, ColorUtility.ToHtmlStringRGB(AsoPalette.Default()[token]).ToLowerInvariant());
        }

        [TestCase(0x7fe0c0, 0x12211f, 0xe8f5f0)]
        [TestCase(0xad2468, 0xefe6ea, 0x2b1a30)]
        public void AnotherThemeStaysReadable(int accent, int background, int text)
        {
            Color[] p = AsoPalette.Derive(Rgb(accent), Rgb(background), Rgb(text));
            int[,] pairs =
            {
                { AsoUI.PAL_TEXT, AsoUI.PAL_PANEL }, { AsoUI.PAL_TEXT, AsoUI.PAL_KEY }, { AsoUI.PAL_TEXT, AsoUI.PAL_SEL }, { AsoUI.PAL_SOFT, AsoUI.PAL_PANEL },
                { AsoUI.PAL_SOFT, AsoUI.PAL_WELL }, { AsoUI.PAL_SOFT, AsoUI.PAL_SEL }, { AsoUI.PAL_NOWTEXT, AsoUI.PAL_NOW }, { AsoUI.PAL_INK, AsoUI.PAL_ACCENT }, { AsoUI.PAL_WARN, AsoUI.PAL_PANEL },
            };
            for (int i = 0; i < pairs.GetLength(0); i++) Assert.GreaterOrEqual(AsoPalette.Contrast(p[pairs[i, 0]], p[pairs[i, 1]]), 4.5, pairs[i, 0] + " on " + pairs[i, 1]);
        }

        private static Color32 Rgb(int value)
        {
            byte[] parts = BitConverter.GetBytes(value);
            return new Color32(parts[2], parts[1], parts[0], 255);
        }

        [Test]
        public void AThemeReplacesEveryDefaultColour()
        {
            GameObject controls = UnityEngine.Object.Instantiate(Load(AsoUiBuilder.ControlsPath));
            try
            {
                Color[] palette = AsoPalette.Derive(Rgb(0x7fe0c0), Rgb(0x12211f), Rgb(0xe8f5f0));
                AsoBakeInterface.Paint(controls.transform, palette, AsoCornerStyle.Soft);
                HashSet<string> old = new HashSet<string>(AsoPalette.Default().Where(c => !palette.Contains(c)).Select(ColorUtility.ToHtmlStringRGB));
                old.Remove(ColorUtility.ToHtmlStringRGB(palette[AsoUI.PAL_WARN]));
                foreach (Graphic graphic in controls.GetComponentsInChildren<Graphic>(true)) Assert.IsFalse(old.Contains(ColorUtility.ToHtmlStringRGB(graphic.color)), graphic.name);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controls);
            }
        }
    }
}
