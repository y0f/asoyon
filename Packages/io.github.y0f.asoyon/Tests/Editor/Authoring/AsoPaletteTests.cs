using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Asoyon.Tests
{
    public class AsoPaletteTests
    {
        private static readonly string[] Names = { "panel", "pane", "key", "sel", "now", "well", "track", "text", "soft", "off", "accent", "nowtext", "pale", "ink", "warn", "trail" };

        private static Color Hex(string hex)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out Color color));
            return color;
        }

        private static Color[] Theme(string accent, string background, string text)
        {
            return AsoPalette.Derive(Hex(accent), Hex(background), Hex(text));
        }

        [Test]
        public void TheDefaultThemeIsTheTableOfTheDesign()
        {
            string[] expected =
            {
                "231829", "291d30", "3d2c47", "50395d", "442a40", "160f19", "7a5e89", "f5eaf2",
                "cabad2", "957fa2", "ff8fc0", "ff8fc0", "ffb9d9", "271722", "ffc27a", "ffcee5",
            };
            Color[] palette = Theme("#ff8fc0", "#231829", "#f5eaf2");
            Assert.AreEqual(AsoUI.PAL_COUNT, palette.Length);
            for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], ColorUtility.ToHtmlStringRGB(palette[i]).ToLowerInvariant(), Names[i]);
        }

        [Test]
        public void TheRulesGiveTheDefaultThemeToo()
        {
            Color[] expected = AsoPalette.Default();
            Color[] derived = AsoPalette.Rules(Hex("#ff8fc0"), Hex("#231829"), Hex("#f5eaf2"));
            for (int i = 0; i < expected.Length; i++)
            {
                for (int channel = 0; channel < 3; channel++) Assert.AreEqual(expected[i][channel] * 255f, derived[i][channel] * 255f, 1.01f, Names[i] + " " + ColorUtility.ToHtmlStringRGB(derived[i]));
            }
        }

        [TestCase(AsoUI.PAL_TEXT, AsoUI.PAL_PANEL, 14.53f)]
        [TestCase(AsoUI.PAL_TEXT, AsoUI.PAL_SEL, 8.60f)]
        [TestCase(AsoUI.PAL_SOFT, AsoUI.PAL_NOW, 6.94f)]
        [TestCase(AsoUI.PAL_NOWTEXT, AsoUI.PAL_NOW, 6.02f)]
        [TestCase(AsoUI.PAL_ACCENT, AsoUI.PAL_SEL, 4.77f)]
        [TestCase(AsoUI.PAL_INK, AsoUI.PAL_ACCENT, 8.07f)]
        [TestCase(AsoUI.PAL_KEY, AsoUI.PAL_PANEL, 1.34f)]
        public void ContrastIsTheOneOfTheDesign(int front, int back, float expected)
        {
            Color[] palette = AsoPalette.Default();
            Assert.AreEqual(expected, AsoPalette.Contrast(palette[front], palette[back]), 0.01f);
        }

        [TestCase("#7fe0a0", "#14211a", "#ecf7ef", true)]
        [TestCase("#c2246e", "#f6eef4", "#2a1a26", false)]
        [TestCase("#4aa8ff", "#10141c", "#e8eef8", true)]
        public void OtherThemesPassTheLimits(string accent, string background, string text, bool dark)
        {
            Assert.AreEqual(dark, AsoPalette.IsDark(Hex(background)));
            Assert.IsEmpty(AsoPalette.Problems(Theme(accent, background, text)));
        }

        [Test]
        public void AnUnreadableThemeIsReported()
        {
            Assert.IsNotEmpty(AsoPalette.Problems(Theme("#302030", "#231829", "#403040")));
        }

        // Each row of the contrast table alone, by a token that looks like what lies behind it.
        [TestCase(AsoUI.PAL_TEXT, AsoUI.PAL_SEL, "Text is")]
        [TestCase(AsoUI.PAL_SOFT, AsoUI.PAL_SEL, "Small text")]
        [TestCase(AsoUI.PAL_NOWTEXT, AsoUI.PAL_NOW, "playing")]
        [TestCase(AsoUI.PAL_ACCENT, AsoUI.PAL_SEL, "The accent")]
        [TestCase(AsoUI.PAL_PALE, AsoUI.PAL_INK, "add button")]
        [TestCase(AsoUI.PAL_WARN, AsoUI.PAL_PANEL, "Warnings")]
        public void EveryRowOfTheContrastTableIsWatched(int token, int copied, string message)
        {
            Color[] palette = AsoPalette.Default();
            Assert.IsEmpty(AsoPalette.Problems(palette));
            palette[token] = palette[copied];
            StringAssert.Contains(message, string.Join("\n", AsoPalette.Problems(palette)));
        }

        [Test]
        public void TheLinkFieldTakesTheThemeToo()
        {
            Color[] defaults = AsoPalette.Default();
            Color[] green = Theme("#7fe0a0", "#14211a", "#ecf7ef");
            GameObject root = new GameObject("Panel", typeof(RectTransform));
            try
            {
                InputField field = Add<Image>(root.transform, defaults[AsoUI.PAL_WELL]).gameObject.AddComponent<InputField>();
                field.customCaretColor = true;
                field.caretColor = defaults[AsoUI.PAL_ACCENT];
                field.selectionColor = defaults[AsoUI.PAL_SEL];
                AsoBakeInterface.Paint(root.transform, green, AsoCornerStyle.Soft);
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_ACCENT], field.caretColor));
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_SEL], field.selectionColor));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static T Add<T>(Transform parent, Color color) where T : Graphic
        {
            GameObject go = new GameObject(typeof(T).Name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            T graphic = go.AddComponent<T>();
            graphic.color = color;
            return graphic;
        }

        [Test]
        public void PaintingReplacesDefaultsAndLeavesOtherColoursAlone()
        {
            Color[] defaults = AsoPalette.Default();
            Color[] green = Theme("#7fe0a0", "#14211a", "#ecf7ef");
            // A colour of its own for the token whose default equals the accent.
            green[AsoUI.PAL_NOWTEXT] = new Color32(1, 2, 3, 255);
            GameObject root = new GameObject("Panel", typeof(RectTransform));
            try
            {
                Image row = Add<Image>(root.transform, defaults[AsoUI.PAL_NOW]);
                TextMeshProUGUI second = Add<TextMeshProUGUI>(row.transform, defaults[AsoUI.PAL_NOWTEXT]);
                Image mark = Add<Image>(row.transform, defaults[AsoUI.PAL_ACCENT]);
                TextMeshProUGUI live = Add<TextMeshProUGUI>(root.transform, defaults[AsoUI.PAL_ACCENT]);
                Color faint = defaults[AsoUI.PAL_TEXT];
                faint.a = 0.25f;
                Image ring = Add<Image>(root.transform, faint);
                Image foreign = Add<Image>(root.transform, new Color32(12, 34, 56, 255));
                Button button = row.gameObject.AddComponent<Button>();
                ColorBlock colors = button.colors;
                colors.pressedColor = defaults[AsoUI.PAL_SEL];
                button.colors = colors;

                AsoBakeInterface.Paint(root.transform, green, AsoCornerStyle.Soft);
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_NOW], row.color));
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_NOWTEXT], second.color));
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_ACCENT], mark.color));
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_ACCENT], live.color));
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_TEXT], ring.color));
                Assert.AreEqual(0.25f, ring.color.a, 0.001f);
                Assert.IsTrue(AsoPalette.Same(new Color32(12, 34, 56, 255), foreign.color));
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_SEL], button.colors.pressedColor));
                Assert.AreEqual(Color.white, button.colors.normalColor);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ALightThemeWritesTextOnTheAddButton()
        {
            Color[] defaults = AsoPalette.Default();
            Color[] light = Theme("#c2246e", "#f6eef4", "#2a1a26");
            GameObject root = new GameObject("Panel", typeof(RectTransform));
            try
            {
                Image add = Add<Image>(root.transform, defaults[AsoUI.PAL_PALE]);
                TextMeshProUGUI label = Add<TextMeshProUGUI>(add.transform, defaults[AsoUI.PAL_INK]);
                Image play = Add<Image>(root.transform, defaults[AsoUI.PAL_ACCENT]);
                Image icon = Add<Image>(play.transform, defaults[AsoUI.PAL_INK]);
                AsoBakeInterface.Paint(root.transform, light, AsoCornerStyle.Soft);
                Assert.IsTrue(AsoPalette.Same(light[AsoUI.PAL_TEXT], label.color));
                Assert.IsTrue(AsoPalette.Same(light[AsoUI.PAL_INK], icon.color));
                Assert.GreaterOrEqual(AsoPalette.Contrast(label.color, add.color), 4.5f);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CornersChangeOnButtonsAndNotOnBars()
        {
            GameObject root = new GameObject("Panel", typeof(RectTransform));
            Texture2D texture = new Texture2D(64, 64);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), Vector2.one / 2f, 100f, 0, SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
            try
            {
                Image button = Add<Image>(root.transform, Color.white);
                button.sprite = sprite;
                button.type = Image.Type.Sliced;
                button.rectTransform.sizeDelta = new Vector2(120, 60);
                button.pixelsPerUnitMultiplier = 32f / 12f;
                Image bar = Add<Image>(root.transform, Color.white);
                bar.sprite = sprite;
                bar.type = Image.Type.Sliced;
                bar.rectTransform.sizeDelta = new Vector2(400, 8);
                bar.pixelsPerUnitMultiplier = 32f / 4f;
                AsoBakeInterface.Paint(root.transform, AsoPalette.Default(), AsoCornerStyle.Square);
                Assert.AreEqual(4f * 32f / 12f, button.pixelsPerUnitMultiplier, 0.001f);
                Assert.AreEqual(8f, bar.pixelsPerUnitMultiplier, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
