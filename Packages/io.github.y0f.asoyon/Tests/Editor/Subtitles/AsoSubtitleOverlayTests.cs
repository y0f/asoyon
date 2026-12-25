using System.Collections.Generic;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Asoyon.Tests
{
    // Needs a graphics device: run without -nographics.
    public class AsoSubtitleOverlayTests
    {
        private const int W = 1920;
        private const int H = 1080;
        private const string Stem = "Il"; // straight stems from the baseline to the top, no overshoot

        private readonly List<Object> made = new List<Object>();
        private AsoTmpSettings settings;
        private TextMeshProUGUI text;
        private Camera camera;

        [SetUp]
        public void SetUp()
        {
            settings = new AsoTmpSettings();
            GameObject part = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AsoSubtitleAssets.PrefabPath));
            made.Add(part);
            text = part.GetComponentInChildren<TextMeshProUGUI>();
            GameObject eye = new GameObject("Eye");
            made.Add(eye);
            eye.transform.position = new Vector3(0f, 0f, -2f);
            camera = eye.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 0.9f;
            camera.aspect = (float)W / H;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.green;
            camera.allowMSAA = false;
        }

        [TearDown]
        public void TearDown()
        {
            Shader.SetGlobalFloat("_VRChatMirrorMode", 0f);
            foreach (Object item in made) Object.DestroyImmediate(item);
            made.Clear();
            settings.Dispose();
        }

        private Color32[] Render(string content, float size)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("No graphics device.");
            text.text = content;
            text.fontSize = 56.16f * size;
            text.fontSizeMax = 56.16f * size;
            text.ForceMeshUpdate(true, true);
            Canvas.ForceUpdateCanvases();
            RenderTexture target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            made.Add(target);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            Texture2D copy = new Texture2D(W, H, TextureFormat.RGBA32, false);
            made.Add(copy);
            copy.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            return copy.GetPixels32();
        }

        private static bool IsFace(Color32 c)
        {
            return c.r > 200 && c.g > 200 && c.b > 200;
        }

        private static bool IsGround(Color32 c)
        {
            return c.g > 250 && c.r < 5 && c.b < 5;
        }

        // Bounding box of the matching pixels as xMin, yMin, xMax, yMax, all inclusive.
        private static RectInt Box(Color32[] pixels, System.Func<Color32, bool> match)
        {
            int left = W, bottom = H, right = -1, top = -1;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (!match(pixels[i])) continue;
                left = Mathf.Min(left, i % W);
                right = Mathf.Max(right, i % W);
                bottom = Mathf.Min(bottom, i / W);
                top = Mathf.Max(top, i / W);
            }
            Assert.GreaterOrEqual(right, 0, "nothing drawn");
            return new RectInt(left, bottom, right - left + 1, top - bottom + 1);
        }

        [Test]
        public void TheOutlineIsATenthOfTheSizeOnEverySide()
        {
            foreach (float size in new[] { 1f, 1.75f })
            {
                Color32[] pixels = Render(Stem, size);
                RectInt face = Box(pixels, IsFace);
                RectInt all = Box(pixels, c => !IsGround(c));
                float outline = 5.616f * size;
                Assert.AreEqual(outline, face.xMin - all.xMin, 1.6f, "left at " + size);
                Assert.AreEqual(outline, all.xMax - face.xMax, 1.6f, "right at " + size);
                Assert.AreEqual(outline, face.yMin - all.yMin, 1.6f, "below at " + size);
                Assert.AreEqual(outline, all.yMax - face.yMax, 1.6f, "above at " + size);
            }
        }

        [Test]
        public void TheTextStandsCentredAboveTheBottomMargin()
        {
            RectInt face = Box(Render(Stem, 1f), IsFace);
            Assert.AreEqual(W / 2f, face.center.x, 3f);
            // The line box ends at the margin; the baseline is a descent of 0.275 em above it.
            Assert.AreEqual(H * 0.055f + 0.275f * 56.16f, face.yMin, 2f);
        }

        // Counts the pixels of the letters that differ, with the second picture turned around if asked.
        private static int Different(Color32[] one, Color32[] two, bool turned)
        {
            int count = 0;
            for (int i = 0; i < one.Length; i++)
            {
                int other = turned ? i - i % W + W - 1 - i % W : i;
                if (IsFace(one[i]) != IsFace(two[other])) count++;
            }
            return count;
        }

        [Test]
        public void AMirrorInFrontGetsTheTextTurnedAroundTheMiddle()
        {
            const string cue = "Left ... r";
            Color32[] plain = Render(cue, 1f);
            int letters = plain.Count(IsFace);
            Shader.SetGlobalFloat("_VRChatMirrorMode", 1f);
            Color32[] mirrored = Render(cue, 1f);
            Assert.Less(Different(plain, mirrored, true), letters / 10);
            Assert.Greater(Different(plain, mirrored, false), letters / 2);

            camera.transform.SetPositionAndRotation(new Vector3(0f, 0f, 2f), Quaternion.Euler(0f, 180f, 0f));
            Assert.Less(Different(plain, Render(cue, 1f), true), letters / 10, "a mirror behind the text sees it from the back");
        }

        [Test]
        public void TheTextStaysAsItIsWhenItsScreenSaysNo()
        {
            Color32[] plain = Render(Stem, 1f);
            Material own = new Material(text.fontSharedMaterial);
            made.Add(own);
            own.SetFloat("_AsoMirrorFlip", 0f);
            text.fontSharedMaterial = own;
            Shader.SetGlobalFloat("_VRChatMirrorMode", 1f);
            Assert.AreEqual(0, Different(plain, Render(Stem, 1f), false));
        }

        [Test]
        public void TheLastLineStaysWhereItIsWhenALineIsAddedAbove()
        {
            RectInt one = Box(Render("xIx", 1f), IsFace);
            Color32[] pixels = Render("xIx\nxIx", 1f);
            RectInt two = Box(pixels, IsFace);
            Assert.AreEqual(one.yMin, two.yMin, 1f);
            Assert.AreEqual(1.3f * 56.16f, two.yMax - one.yMax, 1.5f, "line height");
        }

        [Test]
        public void AFallbackFontKeepsTheOutlineAndTheLine()
        {
            const string kana = "\u3042\u306E";
            Assert.IsFalse(text.font.HasCharacter(kana[0]));
            Assert.IsTrue(text.font.HasCharacter(kana[0], true));
            Color32[] pixels = Render(kana, 1f);
            RectInt face = Box(pixels, IsFace);
            RectInt all = Box(pixels, c => !IsGround(c));
            Assert.AreEqual(5.616f, face.xMin - all.xMin, 2.2f);
            Assert.AreEqual(5.616f, all.yMax - face.yMax, 2.2f);
            text.text = Stem + "\n" + kana + "\n" + Stem;
            text.ForceMeshUpdate(true, true);
            for (int i = 0; i < 3; i++) Assert.AreEqual(1.3f * 56.16f, text.textInfo.lineInfo[i].lineHeight, 0.1f, "line " + i);
        }

        [Test]
        public void ALongCueWrapsWithinNinetyPercentOfTheWidth()
        {
            string cue = "Every winter the same old ferry crossed the bay before sunrise, and nobody on either shore could say who had paid for the crossing.";
            foreach (float size in new[] { 1f, 2f })
            {
                RectInt all = Box(Render(cue, size), c => !IsGround(c));
                Assert.GreaterOrEqual(all.xMin, W * 0.05f - 14f);
                Assert.LessOrEqual(all.xMax, W * 0.95f + 14f);
                Assert.GreaterOrEqual(text.textInfo.lineCount, 2);
                Assert.Less(all.yMax, H, "the text stays on the screen at size " + size);
            }
        }

        [Test]
        public void TwoFullCuesAtTheLargestSizeStayOnTheScreen()
        {
            const string line = "Every winter the same old ferry crossed the bay before sunrise now";
            string cue = line + "\n" + line + "\n" + line;
            RectInt all = Box(Render(cue + "\n" + cue, 2f), c => !IsGround(c));
            Assert.LessOrEqual(all.yMax, H - 1);
            Assert.Less(text.fontSize, 112f);
            Assert.Greater(text.fontSize, 56f, "no smaller than it must be");
            Assert.LessOrEqual(text.textBounds.max.y, text.rectTransform.rect.yMax);
            Render("Short.", 2f);
            Assert.AreEqual(112.32f, text.fontSize, 1e-2f, "back to the size of the viewer");
        }

        [Test]
        public void TheOutlineOfALetterDoesNotCoverTheLetterBefore()
        {
            // No outline may show between touching letters: a row through "mmm" keeps every stem at full width.
            Color32[] pixels = Render("mmmmmm", 2f);
            RectInt face = Box(pixels, IsFace);
            int row = face.yMin + face.height / 3;
            List<int> stems = new List<int>();
            int run = 0;
            for (int x = face.xMin; x <= face.xMax + 1; x++)
            {
                if (x < W && IsFace(pixels[row * W + x])) run++;
                else if (run > 0)
                {
                    stems.Add(run);
                    run = 0;
                }
            }
            Assert.AreEqual(18, stems.Count);
            foreach (int stem in stems) Assert.AreEqual(stems[0], stem, 1.01f);
        }

        [Test]
        public void ThePartTakesNoInputAndKeepsItsLinks()
        {
            GameObject part = AssetDatabase.LoadAssetAtPath<GameObject>(AsoSubtitleAssets.PrefabPath);
            Assert.IsTrue(part.activeSelf);
            Assert.AreEqual("Subtitle Overlay", part.name);
            Canvas canvas = part.GetComponent<Canvas>();
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            Assert.IsNull(part.GetComponentInChildren<UnityEngine.UI.GraphicRaycaster>(true));
            TMP_Text asset = part.GetComponentInChildren<TMP_Text>(true);
            Assert.IsFalse(asset.raycastTarget);
            Assert.AreEqual(56.16f, asset.fontSize, 1e-3f);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Material>(AsoSubtitleAssets.MaterialPath), asset.fontSharedMaterial);
            // TextMeshPro drops a material whose atlas differs from the font's, and the outline with it.
            Assert.AreSame(asset.font.atlasTexture, asset.fontSharedMaterial.GetTexture("_MainTex"));
            Assert.AreEqual(asset.font.material.GetFloat("_GradientScale"), asset.fontSharedMaterial.GetFloat("_GradientScale"));
            Assert.IsTrue(asset.font.HasCharacter('\u00B7', true), "the character that stands for a missing one");
        }
    }
}
