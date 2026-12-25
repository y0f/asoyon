using System.Collections;
using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Asoyon.Tests
{
    // Renders the shaders and reads pixels back. Needs a graphics device: run without -nographics.
    public class AsoOutputShaderTests
    {
        private const int Layer = 31;
        private const int Tolerance = 3;

        private static readonly Color32 Red = new Color32(255, 0, 0, 255);
        private static readonly Color32 Green = new Color32(0, 255, 0, 255);
        private static readonly Color32 Blue = new Color32(0, 0, 255, 255);
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 Black = new Color32(0, 0, 0, 255);
        private static readonly Color32 Pink = new Color32(200, 50, 100, 255);

        private AsoOutputRig rig;
        private AsoOutput output;
        private Camera camera;
        private RenderTexture target;
        private Texture2D readback;

        [SetUp]
        public void SetUp()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) Assert.Ignore("No graphics device.");
            rig = new AsoOutputRig();
            output = rig.Output;
            Quadrants(rig.Source);
            for (int i = 0; i < rig.StateTextures.Length; i++) Fill((Texture2D)rig.StateTextures[i], Pink);

            GameObject go = new GameObject("AsoOutput test camera");
            camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.5f, 0f, 0.5f, 1f);
            camera.cullingMask = 1 << Layer;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 10f;
            camera.allowHDR = false;
            camera.allowMSAA = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (rig == null) return;
            Shader.SetGlobalTexture("_Udon_VideoTex", null);
            Shader.SetGlobalFloat("_VRChatMirrorMode", 0f);
            RenderTexture.active = null;
            if (camera != null) Object.DestroyImmediate(camera.gameObject);
            if (target != null) Object.DestroyImmediate(target);
            if (readback != null) Object.DestroyImmediate(readback);
            rig.Dispose();
            rig = null;
        }

        // Top left red, top right green, bottom left blue, bottom right white.
        private static void Quadrants(Texture2D texture)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            for (int y = 0; y < texture.height; y++)
            {
                for (int x = 0; x < texture.width; x++)
                {
                    bool right = x >= texture.width / 2;
                    bool top = y >= texture.height / 2;
                    pixels[y * texture.width + x] = top ? (right ? Green : Red) : (right ? White : Blue);
                }
            }
            texture.SetPixels32(pixels);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply();
        }

        private static void Fill(Texture2D texture, Color32 colour)
        {
            Color32[] pixels = new Color32[texture.width * texture.height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour;
            texture.SetPixels32(pixels);
            texture.Apply();
        }

        private Texture2D Solid(byte value, bool linear)
        {
            Texture2D texture = new Texture2D(8, 8, TextureFormat.RGBA32, false, linear);
            Fill(texture, new Color32(value, value, value, 255));
            return texture;
        }

        // Lines of one texel, alternating between two values.
        private Texture2D Lines(int size, byte even, byte odd, bool rows, bool linear, FilterMode filter)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, linear);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (rows ? i / size : i % size) % 2 == 0 ? even : odd;
                pixels[i] = new Color32(value, value, value, 255);
            }
            texture.SetPixels32(pixels);
            texture.filterMode = filter;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply();
            return texture;
        }

        private void Frame(int width, int height, bool linear)
        {
            if (target != null) Object.DestroyImmediate(target);
            if (readback != null) Object.DestroyImmediate(readback);
            target = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            readback = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
        }

        private void Read(RenderTexture texture)
        {
            RenderTexture.active = texture;
            readback.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            readback.Apply();
            RenderTexture.active = null;
        }

        // Draws the Direct screen of the rig head-on, so that the picture fills the target. The shift moves the camera right and up, in pixels.
        private void RenderScreen(int width, int height, float shift = 0f, int samples = 1)
        {
            Frame(width, height, false);
            target.antiAliasing = samples;
            camera.allowMSAA = samples > 1;
            Transform quad = rig.Direct.transform;
            quad.gameObject.layer = Layer;
            quad.position = Vector3.zero;
            quad.rotation = Quaternion.identity;
            quad.localScale = new Vector3(width / (float)height, 1f, 1f);
            camera.orthographic = true;
            camera.orthographicSize = 0.5f;
            camera.transform.SetPositionAndRotation(new Vector3(shift / height, shift / height, -1f), Quaternion.identity);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            Read(target);
        }

        // u and v from the bottom left, as fractions of the target.
        private Color32 At(float u, float v)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(u * readback.width), 0, readback.width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(v * readback.height), 0, readback.height - 1);
            return readback.GetPixel(x, y);
        }

        private void AssertColour(Color32 expected, float u, float v, string what)
        {
            Color32 actual = At(u, v);
            bool same = Mathf.Abs(expected.r - actual.r) <= Tolerance && Mathf.Abs(expected.g - actual.g) <= Tolerance
                && Mathf.Abs(expected.b - actual.b) <= Tolerance;
            Assert.IsTrue(same, what + " at (" + u + ", " + v + "): expected " + expected + " but was " + actual);
        }

        private void Play(int fit, float screenAspect, bool flip)
        {
            output.screenFit[0] = fit;
            output.screenAspect[0] = screenAspect;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, flip, false, rig.Source.width, rig.Source.height);
        }

        [Test]
        public void ScreenStretchShowsTheWholeFrameUpright()
        {
            Play(AsoK.FIT_STRETCH, 16f / 9f, false);
            RenderScreen(160, 90);
            AssertColour(Red, 0.25f, 0.75f, "top left");
            AssertColour(Green, 0.75f, 0.75f, "top right");
            AssertColour(Blue, 0.25f, 0.25f, "bottom left");
            AssertColour(White, 0.75f, 0.25f, "bottom right");
        }

        [TestCase(1f)]
        [TestCase(2f)]
        public void AMirrorGetsThePictureTurnedAroundUnlessTheScreenSaysNo(float mirror)
        {
            Shader.SetGlobalFloat("_VRChatMirrorMode", mirror);
            Play(AsoK.FIT_CONTAIN, 4f, false);
            RenderScreen(200, 50);
            AssertColour(Black, 0.1f, 0.5f, "left bar");
            AssertColour(Green, 0.3f, 0.9f, "top left of the picture");
            AssertColour(Blue, 0.7f, 0.1f, "bottom right of the picture");

            rig.Direct.sharedMaterial.SetFloat("_AsoMirrorFlip", 0f);
            RenderScreen(200, 50);
            AssertColour(Red, 0.3f, 0.9f, "top left of the picture");
        }

        [Test]
        public void ScreenFlipYTurnsAnUpsideDownSourceUpright()
        {
            Play(AsoK.FIT_STRETCH, 16f / 9f, true);
            RenderScreen(160, 90);
            AssertColour(Blue, 0.25f, 0.75f, "top left");
            AssertColour(Red, 0.25f, 0.25f, "bottom left");
        }

        [Test]
        public void ScreenContainLetterboxesAWideFrameOnASquareScreen()
        {
            Play(AsoK.FIT_CONTAIN, 1f, false);
            RenderScreen(100, 100);
            AssertColour(Black, 0.25f, 0.9f, "top bar");
            AssertColour(Black, 0.75f, 0.1f, "bottom bar");
            AssertColour(Red, 0.05f, 0.7f, "top left of the picture");
            AssertColour(Green, 0.95f, 0.7f, "top right of the picture");
            AssertColour(Blue, 0.05f, 0.3f, "bottom left of the picture");
            AssertColour(White, 0.95f, 0.3f, "bottom right of the picture");
        }

        [Test]
        public void ScreenContainPillarboxesAWideFrameOnAWiderScreen()
        {
            Play(AsoK.FIT_CONTAIN, 4f, false);
            RenderScreen(200, 50);
            AssertColour(Black, 0.1f, 0.5f, "left bar");
            AssertColour(Black, 0.9f, 0.5f, "right bar");
            AssertColour(Red, 0.3f, 0.9f, "top left of the picture");
            AssertColour(White, 0.7f, 0.1f, "bottom right of the picture");
        }

        [Test]
        public void ScreenCoverFillsASquareScreenAndCropsTheSides()
        {
            Play(AsoK.FIT_COVER, 1f, false);
            RenderScreen(100, 100);
            AssertColour(Red, 0.05f, 0.95f, "top left corner");
            AssertColour(Green, 0.95f, 0.95f, "top right corner");
            AssertColour(Blue, 0.05f, 0.05f, "bottom left corner");
            AssertColour(White, 0.95f, 0.05f, "bottom right corner");
        }

        [TestCase(AsoK.STEREO_SBS, 255, 0, 0, 255, 0, 0, 0, 0, 255)]
        [TestCase(AsoK.STEREO_SBS_SWAPPED, 0, 255, 0, 0, 255, 0, 255, 255, 255)]
        [TestCase(AsoK.STEREO_OU, 255, 0, 0, 0, 255, 0, 255, 0, 0)]
        [TestCase(AsoK.STEREO_OU_SWAPPED, 0, 0, 255, 255, 255, 255, 0, 0, 255)]
        public void ScreenShowsTheLeftEyeOutsideVr(int mode, int tlr, int tlg, int tlb, int trr, int trg, int trb, int blr, int blg, int blb)
        {
            output._SetVideoMode(mode, false, AsoK.PROJECTION_FLAT);
            Play(AsoK.FIT_STRETCH, 16f / 9f, false);
            RenderScreen(160, 90);
            AssertColour(new Color32((byte)tlr, (byte)tlg, (byte)tlb, 255), 0.2f, 0.8f, "top left");
            AssertColour(new Color32((byte)trr, (byte)trg, (byte)trb, 255), 0.8f, 0.8f, "top right");
            AssertColour(new Color32((byte)blr, (byte)blg, (byte)blb, 255), 0.2f, 0.2f, "bottom left");
        }

        [Test]
        public void ScreenShowsTheStateTextureContainedAndBlackWithoutOne()
        {
            output.screenFit[0] = AsoK.FIT_COVER;
            output.screenAspect[0] = 1f;
            output._SetSource(rig.Source, false, false, 64, 32);
            output._SetState(AsoK.OUT_ERROR);
            RenderScreen(100, 100);
            AssertColour(Pink, 0.5f, 0.5f, "state texture");
            AssertColour(Pink, 0.02f, 0.5f, "state texture reaches the sides");
            AssertColour(Black, 0.5f, 0.9f, "bar above a 16:9 state texture");

            rig.StateTextures[AsoK.TEX_ERROR] = null;
            output._SetState(AsoK.OUT_ERROR);
            RenderScreen(100, 100);
            AssertColour(Black, 0.5f, 0.5f, "no state texture");
        }

        [TestCase(true, true, 128)]
        [TestCase(true, false, 188)]
        [TestCase(false, false, 128)]
        public void ScreenGammaDecodesASourceThatWasNotDecodedOnSampling(bool linearSource, bool gamma, int expected)
        {
            Texture2D grey = Solid(128, linearSource);
            output.screenFit[0] = AsoK.FIT_STRETCH;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(grey, false, gamma, 8, 8);
            RenderScreen(32, 32);
            byte e = (byte)expected;
            AssertColour(new Color32(e, e, e, 255), 0.5f, 0.5f, "grey");
            Object.DestroyImmediate(grey);
        }

        [Test]
        public void ScreenBrightnessAndEmissionScaleLinearLight()
        {
            Texture2D white = Solid(255, false);
            output.screenFit[0] = AsoK.FIT_STRETCH;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(white, false, false, 8, 8);
            output._SetBrightness(0.5f);
            RenderScreen(32, 32);
            AssertColour(new Color32(188, 188, 188, 255), 0.5f, 0.5f, "half brightness");

            rig.Direct.sharedMaterial.SetFloat("_AsoEmission", 0.5f);
            RenderScreen(32, 32);
            AssertColour(new Color32(137, 137, 137, 255), 0.5f, 0.5f, "half brightness and half emission");
            Object.DestroyImmediate(white);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void AMinifiedFinePatternIsAveragedInLinearLight(bool rows, bool gamma)
        {
            Texture2D lines = Lines(256, 0, 255, rows, gamma, FilterMode.Point);
            output.screenFit[0] = AsoK.FIT_STRETCH;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(lines, false, gamma, 256, 256);
            RenderScreen(100, 100);
            // One to three of the four samples are white: 137, 188 or 225.
            foreach (Color32 seen in readback.GetPixels32()) Assert.That(seen.r, Is.InRange(130, 230));
            Object.DestroyImmediate(lines);
        }

        [TestCase(1)]
        [TestCase(12)]
        public void APictureAtItsOwnSizeOrLargerIsPlainBilinear(int scale)
        {
            Texture2D lines = Lines(8, 100, 200, false, true, FilterMode.Bilinear);
            output.screenFit[0] = AsoK.FIT_STRETCH;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(lines, false, false, 8, 8);
            RenderScreen(8 * scale, 8 * scale);
            for (int x = 0; x < readback.width; x++)
            {
                float texel = Mathf.Clamp((x + 0.5f) / scale - 0.5f, 0f, 7f);
                float value = Mathf.Lerp(100f, 200f, Mathf.PingPong(texel, 1f)) / 255f;
                float expected = Mathf.LinearToGammaSpace(value) * 255f;
                Assert.AreEqual(expected, ((Color32)readback.GetPixel(x, readback.height / 2)).r, Tolerance, "column " + x);
            }
            Object.DestroyImmediate(lines);
        }

        [Test]
        public void AMinifiedEyeDoesNotReachTheOtherEye()
        {
            Texture2D eyes = new Texture2D(256, 128, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[256 * 128];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i % 256 < 128 ? White : Red;
            eyes.SetPixels32(pixels);
            eyes.Apply();
            output._SetVideoMode(AsoK.STEREO_SBS, false, AsoK.PROJECTION_FLAT);
            output.screenFit[0] = AsoK.FIT_STRETCH;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(eyes, false, false, 256, 128);
            // The last column is a tenth of a pixel from the edge, so some of its samples lie past it.
            RenderScreen(40, 40, 0.4f);
            AssertColour(White, 0.99f, 0.5f, "right edge of the left eye");
            Object.DestroyImmediate(eyes);
        }

        // The picture ends a quarter of a pixel past or before the middle of the checked pixel.
        [TestCase(1f, 101, 101, 50, 25, 225)]
        [TestCase(1f, 101, 101, 50, 75, 225)]
        [TestCase(4f, 203, 50, 50, 25, 137)]
        [TestCase(4f, 203, 50, 152, 25, 137)]
        public void TheEdgeBetweenThePictureAndABarIsSoft(float screenAspect, int width, int height, int x, int y, int expected)
        {
            Texture2D white = Solid(255, false);
            output.screenFit[0] = AsoK.FIT_CONTAIN;
            output.screenAspect[0] = screenAspect;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(white, false, false, 64, 32);
            RenderScreen(width, height);
            Assert.AreEqual(expected, ((Color32)readback.GetPixel(x, y)).r, Tolerance);
            Object.DestroyImmediate(white);
        }

        [Test]
        public void TheEdgeOfTheStateTextureIsSoft()
        {
            output.screenAspect[0] = 1f;
            output._SetState(AsoK.OUT_ERROR);
            RenderScreen(98, 98);
            Assert.That(((Color32)readback.GetPixel(49, 21)).r, Is.InRange(140, 165));
            Assert.AreEqual(0, ((Color32)readback.GetPixel(49, 20)).r);
        }

        // An aspect that was measured from a mesh is never exact.
        [TestCase(1f)]
        [TestCase(1.0001f)]
        [TestCase(0.9999f)]
        public void APictureWithoutBarsIsFullyBrightAtTheEdgeOfTheScreen(float rounding)
        {
            Texture2D white = Solid(255, false);
            output.screenFit[0] = AsoK.FIT_CONTAIN;
            output.screenAspect[0] = 16f / 9f * rounding;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(white, false, false, 1920, 1080);
            // Both edges are a tenth of a pixel from the middle of a pixel.
            RenderScreen(160, 90, 0.4f);
            AssertColour(White, 0.999f, 0.5f, "right edge");
            AssertColour(White, 0.5f, 0.999f, "top edge");
            RenderScreen(160, 90, -0.4f);
            AssertColour(White, 0f, 0.5f, "left edge");
            AssertColour(White, 0.5f, 0f, "bottom edge");
            Object.DestroyImmediate(white);
        }

        // With MSAA the edge of the mesh also draws pixels whose middle lies just outside it, so outside the picture.
        [TestCase(AsoK.OUT_PLAYING)]
        [TestCase(AsoK.OUT_ERROR)]
        public void APictureWithoutBarsHasNoDarkLineWithMsaa(int state)
        {
            Texture2D white = Solid(255, false);
            Fill((Texture2D)rig.StateTextures[AsoK.TEX_ERROR], White);
            camera.backgroundColor = Color.white;
            output.screenFit[0] = AsoK.FIT_CONTAIN;
            output.screenAspect[0] = 16f / 9f;
            output._SetState(state);
            output._SetSource(white, false, false, 1920, 1080);
            RenderScreen(160, 90, 0.6f, 4);
            AssertColour(White, 0.999f, 0.5f, "right edge");
            AssertColour(White, 0.5f, 0.999f, "top edge");
            RenderScreen(160, 90, -0.6f, 4);
            AssertColour(White, 0f, 0.5f, "left edge");
            AssertColour(White, 0.5f, 0f, "bottom edge");
            Object.DestroyImmediate(white);
        }

        private IEnumerator UpdateAndRead(CustomRenderTexture crt, bool linear)
        {
            crt.Initialize();
            crt.Update();
            // The update runs with the next rendered frame.
            for (int i = 0; i < 3; i++) yield return null;
            Frame(crt.width, crt.height, linear);
            Read(crt);
        }

        // Does not update the texture, so it reads what AsoOutput itself drew.
        private IEnumerator ReadLater(CustomRenderTexture crt, bool linear)
        {
            for (int i = 0; i < 3; i++) yield return null;
            Frame(crt.width, crt.height, linear);
            Read(crt);
        }

        [UnityTest]
        public IEnumerator APausedFrameAndAStateTextureReachEveryTextureOnTheirOwn()
        {
            output._SetState(AsoK.OUT_PAUSED);
            output._SetSource(rig.Source, false, false, 64, 32);
            output._SetAnimating(false);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.OutputCrt.updateMode);
            yield return ReadLater(rig.OutputCrt, false);
            AssertColour(Red, 0.25f, 0.7f, "output, paused frame");
            AssertColour(White, 0.75f, 0.3f, "output, paused frame");
            yield return ReadLater(rig.GlobalCrt, false);
            AssertColour(Red, 0.25f, 0.75f, "global, paused frame");
            yield return ReadLater(rig.RawCrt, true);
            AssertColour(Red, 0.25f, 0.75f, "raw, paused frame");

            output._SetState(AsoK.OUT_ERROR);
            yield return ReadLater(rig.OutputCrt, false);
            AssertColour(Pink, 0.5f, 0.5f, "output, state texture");
            yield return ReadLater(rig.GlobalCrt, false);
            AssertColour(Black, 0.25f, 0.75f, "global, no frame");
            yield return ReadLater(rig.RawCrt, true);
            AssertColour(Black, 0.25f, 0.75f, "raw, no frame");
        }

        [UnityTest]
        public IEnumerator TheSettleUpdateShowsAFrameThatArrivedAfterTheLastCall()
        {
            output._SetState(AsoK.OUT_PAUSED);
            output._SetSource(rig.Source, false, false, 64, 32);
            yield return ReadLater(rig.OutputCrt, false);
            AssertColour(Red, 0.25f, 0.7f, "the frame before the seek");

            Fill(rig.Source, Green);
            output._T_Settle();
            yield return ReadLater(rig.OutputCrt, false);
            AssertColour(Red, 0.25f, 0.7f, "the timer of an earlier call is too early for the seek frame");

            output._T_Settle();
            yield return ReadLater(rig.OutputCrt, false);
            AssertColour(Green, 0.25f, 0.7f, "the timer of the last call");
            yield return ReadLater(rig.RawCrt, true);
            AssertColour(Green, 0.25f, 0.7f, "raw");
        }

        [Test]
        public void AStaticallyBatchedSphereAwayFromTheOriginKeepsItsPanorama()
        {
            Texture2D panorama = Panorama();
            Material material = SphereMaterial(panorama, AsoK.PROJECTION_360);
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            GameObject other = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.layer = Layer;
            other.layer = Layer;
            sphere.transform.SetPositionAndRotation(new Vector3(3f, 1f, 2f), Quaternion.Euler(0f, 90f, 0f));
            other.transform.position = new Vector3(-3f, 0f, 0f);
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            other.GetComponent<Renderer>().sharedMaterial = material;
            GameObject root = new GameObject("Batch root");
            StaticBatchingUtility.Combine(new[] { sphere, other }, root);

            Frame(16, 16, false);
            camera.orthographic = false;
            camera.fieldOfView = 5f;
            camera.transform.SetPositionAndRotation(sphere.transform.position, Quaternion.identity);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            Read(target);
            // After the quarter turn, world +Z is the sphere's -X, a quarter of the way into the frame.
            Assert.AreEqual(64, At(0.5f, 0.5f).r, 4f);

            Object.DestroyImmediate(root);
            Object.DestroyImmediate(sphere);
            Object.DestroyImmediate(other);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(panorama);
        }

        [UnityTest]
        public IEnumerator OutputTextureLetterboxesUprightWithOpaqueAlpha()
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetVideoMode(AsoK.STEREO_SBS, false, AsoK.PROJECTION_FLAT);
            output._SetSource(rig.Source, true, false, 64, 64);
            yield return UpdateAndRead(rig.OutputCrt, false);

            AssertColour(Black, 0.1f, 0.5f, "left bar of a square picture in a 16:9 texture");
            AssertColour(Black, 0.9f, 0.5f, "right bar");
            AssertColour(Blue, 0.4f, 0.75f, "left eye, flipped: top");
            AssertColour(Blue, 0.6f, 0.75f, "left eye, flipped: top");
            AssertColour(Red, 0.5f, 0.25f, "left eye, flipped: bottom");
            Assert.AreEqual(255, At(0.5f, 0.5f).a, "alpha in the picture");
            Assert.AreEqual(255, At(0.05f, 0.5f).a, "alpha in a bar");
        }

        [UnityTest]
        public IEnumerator OutputTextureShowsTheStateTexture()
        {
            output._SetState(AsoK.OUT_STANDBY);
            yield return UpdateAndRead(rig.OutputCrt, false);
            AssertColour(Pink, 0.5f, 0.5f, "state texture");
            AssertColour(Pink, 0.02f, 0.02f, "a 16:9 state texture fills a 16:9 output");
            Assert.AreEqual(255, At(0.5f, 0.5f).a);
        }

        [UnityTest]
        public IEnumerator GlobalTextureIsTheWholeFrameWithoutBarsOrStateTexture()
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetVideoMode(AsoK.STEREO_SBS, false, AsoK.PROJECTION_FLAT);
            output._SetSource(rig.Source, false, false, 64, 32);
            Assert.AreEqual(64, rig.GlobalCrt.width);
            Assert.AreEqual(32, rig.GlobalCrt.height);
            yield return UpdateAndRead(rig.GlobalCrt, false);
            AssertColour(Red, 0.02f, 0.98f, "top left corner");
            AssertColour(Green, 0.98f, 0.98f, "top right corner");
            AssertColour(Blue, 0.02f, 0.02f, "bottom left corner");
            AssertColour(White, 0.98f, 0.02f, "bottom right corner");

            output._SetState(AsoK.OUT_ERROR);
            yield return UpdateAndRead(rig.GlobalCrt, false);
            AssertColour(Black, 0.5f, 0.5f, "no state texture in the global texture");
        }

        [UnityTest]
        public IEnumerator RawTextureKeepsTheEncodedBytesOfBothKindsOfSource()
        {
            Texture2D decoded = Solid(128, false);
            Texture2D undecoded = Solid(128, true);
            output._SetState(AsoK.OUT_PLAYING);

            output._SetSource(decoded, false, false, 8, 8);
            yield return UpdateAndRead(rig.RawCrt, true);
            AssertColour(new Color32(128, 128, 128, 255), 0.5f, 0.5f, "a source that is decoded on sampling");
            AssertColour(new Color32(128, 128, 128, 255), 0.01f, 0.01f, "no bars");

            output._SetSource(undecoded, false, true, 8, 8);
            yield return UpdateAndRead(rig.RawCrt, true);
            AssertColour(new Color32(128, 128, 128, 255), 0.5f, 0.5f, "a source that is not decoded on sampling");

            output._SetState(AsoK.OUT_STANDBY);
            yield return UpdateAndRead(rig.RawCrt, true);
            AssertColour(Black, 0.5f, 0.5f, "black when idle");

            Object.DestroyImmediate(decoded);
            Object.DestroyImmediate(undecoded);
        }

        [UnityTest]
        public IEnumerator RawTextureFlipsButDoesNotCropOrFit()
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetVideoMode(AsoK.STEREO_OU, true, AsoK.PROJECTION_FLAT);
            output._SetSource(rig.Source, true, false, 64, 32);
            yield return UpdateAndRead(rig.RawCrt, true);
            AssertColour(Blue, 0.02f, 0.98f, "top left corner");
            AssertColour(White, 0.98f, 0.98f, "top right corner");
            AssertColour(Red, 0.02f, 0.02f, "bottom left corner");
            AssertColour(Green, 0.98f, 0.02f, "bottom right corner");
        }

        // Red rises with u, green is 0 in the bottom half and 255 in the top half.
        private Texture2D Panorama(bool mips = false)
        {
            Texture2D texture = new Texture2D(256, 2, TextureFormat.RGBA32, mips);
            Color32[] pixels = new Color32[512];
            for (int x = 0; x < 256; x++)
            {
                pixels[x] = new Color32((byte)x, 0, 255, 255);
                pixels[256 + x] = new Color32((byte)x, 255, 255, 255);
            }
            texture.SetPixels32(pixels);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply();
            return texture;
        }

        private Color32 LookFromInside(Material material, float yaw, float pitch)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.layer = Layer;
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            Frame(16, 16, false);
            camera.orthographic = false;
            camera.fieldOfView = 5f;
            camera.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-pitch, yaw, 0f));
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            Read(target);
            Object.DestroyImmediate(sphere);
            return At(0.5f, 0.5f);
        }

        private Material SphereMaterial(Texture texture, int projection)
        {
            Material material = new Material(Shader.Find("asoyon/Screen360"));
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_AsoState", AsoOutput.SHOW_VIDEO);
            material.SetFloat("_AsoProjection", projection);
            material.SetFloat("_AsoCull", 0f);
            return material;
        }

        [TestCase(0f, 128)]
        [TestCase(90f, 191)]
        [TestCase(-90f, 64)]
        [TestCase(170f, 249)]
        [TestCase(-170f, 7)]
        public void Sphere360MapsTheWholeTurnOntoTheFrame(float yaw, int expectedRed)
        {
            Texture2D panorama = Panorama();
            Material material = SphereMaterial(panorama, AsoK.PROJECTION_360);
            Color32 seen = LookFromInside(material, yaw, 0f);
            Assert.AreEqual(expectedRed, seen.r, 4f, "yaw " + yaw);
            Assert.AreEqual(255, seen.b);
            Assert.Greater(LookFromInside(material, yaw, 60f).g, 250, "looking up shows the top of the frame");
            Assert.Less(LookFromInside(material, yaw, -60f).g, 5, "looking down shows the bottom of the frame");
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(panorama);
        }

        [Test]
        public void Sphere360HasNoSeamBehindTheViewer()
        {
            Texture2D panorama = Panorama(true);
            Material material = SphereMaterial(panorama, AsoK.PROJECTION_360);
            // A third of a degree off, so the seam runs through a pixel quad and its derivatives.
            LookFromInside(material, 180.3f, 0f);
            foreach (Color32 seen in readback.GetPixels32())
            {
                Assert.IsTrue(seen.r < 16 || seen.r > 239, "each pixel shows one side of the seam, not the smallest mip: " + seen);
            }
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(panorama);
        }

        [TestCase(0f, 128, 255)]
        [TestCase(45f, 191, 255)]
        [TestCase(-45f, 64, 255)]
        [TestCase(135f, 0, 0)]
        [TestCase(180f, 0, 0)]
        public void Sphere180MapsTheFrontHalfAndLeavesTheBackBlack(float yaw, int expectedRed, int expectedBlue)
        {
            Texture2D panorama = Panorama();
            Material material = SphereMaterial(panorama, AsoK.PROJECTION_180);
            Color32 seen = LookFromInside(material, yaw, 0f);
            Assert.AreEqual(expectedRed, seen.r, 4f, "yaw " + yaw);
            Assert.AreEqual(expectedBlue, seen.b);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(panorama);
        }

        [Test]
        public void SphereShowsTheStateTextureInFrontAndTheRightEyeRectIsIgnoredOutsideVr()
        {
            Texture2D panorama = Panorama();
            Material material = SphereMaterial(panorama, AsoK.PROJECTION_360);
            material.SetVector("_AsoST", new Vector4(0.5f, 1f, 0f, 0f));
            material.SetVector("_AsoStereo", new Vector4(0.5f, 1f, 0.5f, 0f));
            Assert.AreEqual(64, LookFromInside(material, 0f, 0f).r, 4f, "the left eye is the left half of the frame");

            material.SetTexture("_AsoStateTex", rig.StateTextures[0]);
            material.SetFloat("_AsoState", AsoOutput.SHOW_STATE);
            Color32 front = LookFromInside(material, 0f, 0f);
            Assert.AreEqual(Pink.r, front.r, 3f);
            Assert.AreEqual(Pink.g, front.g, 3f);
            Assert.AreEqual(0, LookFromInside(material, 180f, 0f).r, "nothing behind the viewer");
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(panorama);
        }
    }
}
