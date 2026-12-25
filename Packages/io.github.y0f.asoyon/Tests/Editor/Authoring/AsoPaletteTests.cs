using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Asoyon.Tests
{
    public class AsoPaletteTests
    {
        private static readonly string[] Names = { "panel", "key", "sel", "track", "off", "soft", "text", "accent", "lit", "ink", "warn", "live" };

        private static readonly object[] Presets =
        {
            new object[] { AsoPalette.Black, "1a1a1a 2c2c2c 434343 676767 949494 b1b1b1 f2f2f2 f2f2f2 f2f2f2 1d1d1d ffc27a ff5a4d" },
            new object[] { AsoPalette.Light, "ededed dedede cacaca 878787 616161 545454 1c1c1c 1c1c1c 1c1c1c ffffff 7d4600 c62a1f" },
            new object[] { AsoPalette.Pink, "231829 35293b 503e59 795e88 9f8fa9 bdafc5 f5eaf2 ff8fc0 ff8fc0 1f1117 ffc27a ff5a4d" },
            new object[] { AsoPalette.Green, "171a19 292c2b 3e4442 5f6865 8d9492 acb2b0 eef3f0 5fd6a0 5fd6a0 0b1a13 ffc27a ff5a4d" },
        };

        private static Color Hex(string hex)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out Color color));
            return color;
        }

        private static Color[] Theme(string accent, string background, string text)
        {
            return AsoPalette.Derive(new AsoTheme { accent = Hex(accent), background = Hex(background), text = Hex(text) });
        }

        [TestCaseSource(nameof(Presets))]
        public void APresetHasTheTonesOfTheDesign(AsoTheme preset, string expected)
        {
            Color[] palette = AsoPalette.Derive(preset);
            Assert.AreEqual(AsoUI.PAL_COUNT, palette.Length);
            string[] tones = expected.Split(' ');
            for (int i = 0; i < tones.Length; i++) Assert.AreEqual(tones[i], ColorUtility.ToHtmlStringRGB(palette[i]).ToLowerInvariant(), Names[i]);
            Assert.IsEmpty(AsoPalette.Problems(palette));
        }

        [TestCase(AsoUI.PAL_TEXT, AsoUI.PAL_PANEL, 15.55f)]
        [TestCase(AsoUI.PAL_TEXT, AsoUI.PAL_SEL, 8.84f)]
        [TestCase(AsoUI.PAL_SOFT, AsoUI.PAL_SEL, 4.61f)]
        [TestCase(AsoUI.PAL_OFF, AsoUI.PAL_KEY, 4.60f)]
        [TestCase(AsoUI.PAL_TRACK, AsoUI.PAL_PANEL, 3.08f)]
        [TestCase(AsoUI.PAL_INK, AsoUI.PAL_ACCENT, 15.06f)]
        [TestCase(AsoUI.PAL_LIVE, AsoUI.PAL_SEL, 3.21f)]
        public void ContrastIsTheOneOfTheDesign(int front, int back, float expected)
        {
            Color[] palette = AsoPalette.Default();
            Assert.AreEqual(expected, AsoPalette.Contrast(palette[front], palette[back]), 0.01f);
        }

        [TestCase("#7fe0a0", "#14211a", "#ecf7ef")]
        [TestCase("#c2246e", "#f6eef4", "#2a1a26")]
        [TestCase("#4aa8ff", "#10141c", "#e8eef8")]
        public void OtherThemesPassTheLimits(string accent, string background, string text)
        {
            Assert.IsEmpty(AsoPalette.Problems(Theme(accent, background, text)));
        }

        // An accent that is only just visible is mixed with the text colour where it has to be read.
        [Test]
        public void ADarkAccentIsReadableAsText()
        {
            Color[] palette = Theme("#c2409a", "#1a1a1a", "#f2f2f2");
            Assert.Less(AsoPalette.Contrast(palette[AsoUI.PAL_ACCENT], palette[AsoUI.PAL_SEL]), AsoPalette.Readable);
            Assert.GreaterOrEqual(AsoPalette.Contrast(palette[AsoUI.PAL_LIT], palette[AsoUI.PAL_SEL]), AsoPalette.Readable);
        }

        [Test]
        public void AnUnreadableThemeIsReported()
        {
            Assert.IsNotEmpty(AsoPalette.Problems(Theme("#302030", "#231829", "#403040")));
        }

        // Each case breaks one row of the contrast table: the token gets a colour too close to its background.
        [TestCase(AsoUI.PAL_TEXT, AsoUI.PAL_SEL, "Text is")]
        [TestCase(AsoUI.PAL_SOFT, AsoUI.PAL_SEL, "Small text")]
        [TestCase(AsoUI.PAL_OFF, AsoUI.PAL_KEY, "cannot be used")]
        [TestCase(AsoUI.PAL_ACCENT, AsoUI.PAL_PANEL, "The accent")]
        [TestCase(AsoUI.PAL_INK, AsoUI.PAL_ACCENT, "play button")]
        [TestCase(AsoUI.PAL_WARN, AsoUI.PAL_PANEL, "Warnings")]
        [TestCase(AsoUI.PAL_WARN, AsoUI.PAL_PANEL, "Text on a warning")]
        public void EveryRowOfTheContrastTableIsWatched(int token, int copied, string message)
        {
            Color[] palette = AsoPalette.Default();
            Assert.IsEmpty(AsoPalette.Problems(palette));
            palette[token] = palette[copied];
            StringAssert.Contains(message, string.Join("\n", AsoPalette.Problems(palette)));
        }

        [Test]
        public void AViewerChoosesBetweenTheWorldDarkAndLight()
        {
            Color[] world = AsoPalette.Derive(AsoPalette.Pink);
            Color[] choices = AsoPalette.Choices(world);
            CollectionAssert.AreEqual(world, AsoColours.Of(choices, AsoColours.WORLD));
            CollectionAssert.AreEqual(AsoPalette.Derive(AsoPalette.Black), AsoColours.Of(choices, AsoColours.DARK));
            CollectionAssert.AreEqual(AsoPalette.Derive(AsoPalette.Light), AsoColours.Of(choices, AsoColours.LIGHT));
            Assert.IsNull(AsoColours.Of(choices, 3));
            Assert.IsNull(AsoColours.Of(choices, -1));
            Assert.IsNull(AsoColours.Of(null, AsoColours.WORLD));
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
        public void PaintingKeepsTheTransparencyAndSkipsWhatIsGone()
        {
            Color[] green = Theme("#7fe0a0", "#14211a", "#ecf7ef");
            GameObject root = new GameObject("Panel", typeof(RectTransform));
            try
            {
                Image row = Add<Image>(root.transform, new Color(1f, 1f, 1f, 0f));
                TextMeshProUGUI title = Add<TextMeshProUGUI>(root.transform, Color.white);
                AsoColours.Paint(new Graphic[] { row, null, title }, new[] { AsoUI.PAL_SEL, AsoUI.PAL_KEY, AsoUI.PAL_TEXT }, green);
                Assert.IsTrue(AsoPalette.Same(green[AsoUI.PAL_SEL], row.color));
                Assert.AreEqual(0f, row.color.a);
                Assert.AreEqual(green[AsoUI.PAL_TEXT], title.color);
                AsoColours.Paint(null, null, green);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ATagIsTheColourInHex()
        {
            Assert.AreEqual("<color=#0b1a13>", AsoColours.Tag(Hex("#0b1a13")));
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
                AsoBakeInterface.Corners(root.transform, AsoCornerStyle.Square);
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
