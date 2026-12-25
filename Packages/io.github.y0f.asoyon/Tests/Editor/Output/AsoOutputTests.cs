using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Asoyon.Tests
{
    public class AsoOutputTests
    {
        private const string VideoTexGlobal = "_Udon_VideoTex";

        private AsoOutputRig rig;
        private AsoOutput output;
        private Material skyboxBefore;

        [SetUp]
        public void SetUp()
        {
            skyboxBefore = RenderSettings.skybox;
            rig = new AsoOutputRig();
            output = rig.Output;
        }

        [TearDown]
        public void TearDown()
        {
            RenderSettings.skybox = skyboxBefore;
            Shader.SetGlobalTexture(VideoTexGlobal, null);
            Shader.SetGlobalMatrix("_Udon_VideoData", Matrix4x4.zero);
            Shader.SetGlobalVector("_Udon_VideoTex_ST", Vector4.zero);
            rig.Dispose();
        }

        [Test]
        public void TextureAccessorsFollowTheBakedAssets()
        {
            Assert.AreSame(rig.OutputCrt, output.OutputTexture);
            Assert.AreSame(rig.RawCrt, output.RawTexture);
            Assert.AreSame(rig.GlobalCrt, output.GlobalTexture);
            output.publishGlobals = false;
            Assert.IsNull(output.GlobalTexture);
        }

        [TestCase(AsoK.OUT_STANDBY, AsoK.TEX_STANDBY)]
        [TestCase(AsoK.OUT_LOADING, AsoK.TEX_LOADING)]
        [TestCase(AsoK.OUT_ERROR, AsoK.TEX_ERROR)]
        [TestCase(AsoK.OUT_BLOCKED, AsoK.TEX_BLOCKED)]
        [TestCase(AsoK.OUT_RATE_LIMITED, AsoK.TEX_RATE_LIMITED)]
        [TestCase(AsoK.OUT_AUDIO_ONLY, AsoK.TEX_AUDIO_ONLY)]
        public void AStateWithoutPictureShowsItsStateTextureEvenWhenAFrameExists(int state, int texture)
        {
            output._SetSource(rig.Source, false, false, 640, 360);
            output._SetState(state);

            Assert.AreEqual(AsoOutput.SHOW_STATE, rig.OutputMaterial.GetFloat("_AsoState"));
            Assert.AreSame(rig.StateTextures[texture], rig.OutputMaterial.GetTexture("_AsoStateTex"));
            Assert.IsNull(rig.OutputMaterial.GetTexture("_MainTex"));

            MaterialPropertyBlock block = rig.Block(rig.Direct);
            Assert.AreEqual(AsoOutput.SHOW_STATE, block.GetFloat("_AsoState"));
            Assert.AreSame(rig.StateTextures[texture], block.GetTexture("_AsoStateTex"));
            Assert.IsFalse(block.HasTexture("_MainTex"));

            Assert.AreEqual(AsoOutput.SHOW_BLACK, rig.GlobalMaterial.GetFloat("_AsoState"));
            Assert.AreEqual(AsoOutput.SHOW_BLACK, rig.RawMaterial.GetFloat("_AsoState"));
        }

        [TestCase(AsoK.OUT_PLAYING)]
        [TestCase(AsoK.OUT_PAUSED)]
        public void PlayingAndPausedShowTheFrame(int state)
        {
            output._SetState(state);
            AssertLoadingIsShown("no frame yet");

            output._SetSource(rig.Source, true, true, 640, 360);
            foreach (Material material in new[] { rig.OutputMaterial, rig.GlobalMaterial, rig.RawMaterial })
            {
                Assert.AreEqual(AsoOutput.SHOW_VIDEO, material.GetFloat("_AsoState"), material.name);
                Assert.AreSame(rig.Source, material.GetTexture("_MainTex"), material.name);
                Assert.AreEqual(1f, material.GetFloat("_AsoFlipY"), material.name);
                Assert.AreEqual(1f, material.GetFloat("_AsoGamma"), material.name);
            }
            MaterialPropertyBlock block = rig.Block(rig.Direct);
            Assert.AreEqual(AsoOutput.SHOW_VIDEO, block.GetFloat("_AsoState"));
            Assert.AreSame(rig.Source, block.GetTexture("_MainTex"));
            Assert.AreEqual(1f, block.GetFloat("_AsoFlipY"));
            Assert.AreEqual(1f, block.GetFloat("_AsoGamma"));

            output._ClearSource();
            AssertLoadingIsShown("the frame is gone");
            Assert.IsNull(rig.OutputMaterial.GetTexture("_MainTex"));
            Assert.IsFalse(rig.Block(rig.Direct).HasTexture("_MainTex"));
        }

        private void AssertLoadingIsShown(string what)
        {
            Texture loading = rig.StateTextures[AsoK.TEX_LOADING];
            Assert.AreEqual(AsoOutput.SHOW_STATE, rig.OutputMaterial.GetFloat("_AsoState"), what);
            Assert.AreSame(loading, rig.OutputMaterial.GetTexture("_AsoStateTex"), what);
            MaterialPropertyBlock block = rig.Block(rig.Direct);
            Assert.AreEqual(AsoOutput.SHOW_STATE, block.GetFloat("_AsoState"), what);
            Assert.AreSame(loading, block.GetTexture("_AsoStateTex"), what);
            Assert.AreEqual(AsoOutput.SHOW_BLACK, rig.GlobalMaterial.GetFloat("_AsoState"), what);
            Assert.AreEqual(AsoOutput.SHOW_BLACK, rig.RawMaterial.GetFloat("_AsoState"), what);
        }

        [TestCase(AsoK.OUT_ERROR, AsoK.TEX_ERROR)]
        [TestCase(AsoK.OUT_PLAYING, AsoK.TEX_LOADING)]
        public void AMissingStateTextureGivesBlack(int state, int texture)
        {
            rig.StateTextures[texture] = null;
            output._SetState(state);
            Assert.AreEqual(AsoOutput.SHOW_BLACK, rig.OutputMaterial.GetFloat("_AsoState"));
            Assert.AreEqual(AsoOutput.SHOW_BLACK, rig.Block(rig.Direct).GetFloat("_AsoState"));
        }

        // mode, full frames, expected left rect, right rect, picture aspect for a 1920x1080 frame
        [TestCase(AsoK.STEREO_NONE, false, 1f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 16f / 9f)]
        [TestCase(AsoK.STEREO_SBS, false, 0.5f, 1f, 0f, 0f, 0.5f, 1f, 0.5f, 0f, 16f / 9f)]
        [TestCase(AsoK.STEREO_SBS, true, 0.5f, 1f, 0f, 0f, 0.5f, 1f, 0.5f, 0f, 8f / 9f)]
        [TestCase(AsoK.STEREO_SBS_SWAPPED, false, 0.5f, 1f, 0.5f, 0f, 0.5f, 1f, 0f, 0f, 16f / 9f)]
        [TestCase(AsoK.STEREO_OU, false, 1f, 0.5f, 0f, 0.5f, 1f, 0.5f, 0f, 0f, 16f / 9f)]
        [TestCase(AsoK.STEREO_OU, true, 1f, 0.5f, 0f, 0.5f, 1f, 0.5f, 0f, 0f, 32f / 9f)]
        [TestCase(AsoK.STEREO_OU_SWAPPED, false, 1f, 0.5f, 0f, 0f, 1f, 0.5f, 0f, 0.5f, 16f / 9f)]
        [TestCase(99, false, 1f, 1f, 0f, 0f, 1f, 1f, 0f, 0f, 16f / 9f)]
        public void StereoModesSelectTheEyeRects(int mode, bool full, float lx, float ly, float lz, float lw,
            float rx, float ry, float rz, float rw, float aspect)
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 1920, 1080);
            output._SetVideoMode(mode, full, AsoK.PROJECTION_FLAT);

            Vector4 left = new Vector4(lx, ly, lz, lw);
            Vector4 right = new Vector4(rx, ry, rz, rw);
            MaterialPropertyBlock block = rig.Block(rig.Direct);
            Assert.AreEqual(left, block.GetVector("_AsoST"));
            Assert.AreEqual(right, block.GetVector("_AsoStereo"));
            Assert.AreEqual(aspect, block.GetFloat("_AsoVideoAspect"), 1e-4f);

            Assert.AreEqual(left, rig.OutputMaterial.GetVector("_AsoST"), "the output texture shows the left eye");
            Assert.AreEqual(aspect, rig.OutputMaterial.GetFloat("_AsoVideoAspect"), 1e-4f);
            Assert.AreEqual(new Vector4(1f, 1f, 0f, 0f), rig.GlobalMaterial.GetVector("_AsoST"), "the global texture is the whole frame");
            Assert.AreEqual(new Vector4(1f, 1f, 0f, 0f), rig.RawMaterial.GetVector("_AsoST"), "the raw texture is the whole frame");
        }

        [Test]
        public void TheSizeFallsBackToTheTextureAndThenToSixteenByNine()
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 0, 0);
            Assert.AreEqual(rig.Source.width / (float)rig.Source.height, rig.OutputMaterial.GetFloat("_AsoVideoAspect"), 1e-4f);
            output._ClearSource();
            Assert.AreEqual(16f / 9f, rig.OutputMaterial.GetFloat("_AsoVideoAspect"), 1e-4f);
        }

        [Test]
        public void ProjectionReachesDirectScreensAndIsSanitised()
        {
            output._SetVideoMode(AsoK.STEREO_NONE, false, AsoK.PROJECTION_180);
            Assert.AreEqual(2f, rig.Block(rig.Direct).GetFloat("_AsoProjection"));
            output._SetVideoMode(AsoK.STEREO_NONE, false, 7);
            Assert.AreEqual(0f, rig.Block(rig.Direct).GetFloat("_AsoProjection"));
        }

        [Test]
        public void ADirectScreenGetsItsFitAspectAndTextureProperty()
        {
            Renderer custom = rig.NewRenderer();
            output.defaultFit = AsoK.FIT_COVER;
            output._AddScreen(custom, 0, "_EmissionMap", AsoK.SCREEN_DIRECT);
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);

            MaterialPropertyBlock added = rig.Block(custom);
            Assert.AreSame(rig.Source, added.GetTexture("_EmissionMap"));
            Assert.IsFalse(added.HasTexture("_MainTex"));
            Assert.AreEqual(AsoK.FIT_COVER, added.GetFloat("_AsoFit"), "a screen without its own fit uses the default");
            Assert.IsFalse(added.HasFloat("_AsoScreenAspect"), "no aspect baked: the material keeps its own");

            MaterialPropertyBlock baked = rig.Block(rig.Direct);
            Assert.AreEqual(AsoK.FIT_STRETCH, baked.GetFloat("_AsoFit"));
            Assert.AreEqual(2.5f, baked.GetFloat("_AsoScreenAspect"));
        }

        [Test]
        public void ABakedOutputTextureScreenIsNeverWritten()
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            output._SetBrightness(0.5f);
            Assert.IsTrue(rig.Block(rig.ViaOutput).isEmpty);
        }

        [Test]
        public void AScreenAddedInOutputTextureModeGetsTheOutputTextureOnce()
        {
            Renderer added = rig.NewRenderer();
            output._AddScreen(added, 0, null, AsoK.SCREEN_OUTPUT_TEXTURE);
            Assert.AreSame(rig.OutputCrt, rig.Block(added).GetTexture("_MainTex"));

            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            MaterialPropertyBlock block = rig.Block(added);
            Assert.AreSame(rig.OutputCrt, block.GetTexture("_MainTex"));
            Assert.IsFalse(block.HasFloat("_AsoState"));
        }

        [Test]
        public void AddingTwiceKeepsOneEntryAndRemovingKeepsTheArraysParallel()
        {
            Renderer added = rig.NewRenderer();
            output._AddScreen(added, 0, "_MainTex", AsoK.SCREEN_DIRECT);
            output._AddScreen(added, 0, "_MainTex", AsoK.SCREEN_DIRECT);
            output._AddScreen(null, 0, "_MainTex", AsoK.SCREEN_DIRECT);
            Assert.AreEqual(3, output.screenRenderers.Length);
            Assert.AreEqual(AsoK.FIT_DEFAULT, output.screenFit[2]);

            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            output._RemoveScreen(rig.Direct);

            Assert.IsTrue(rig.Block(rig.Direct).isEmpty, "a removed screen gets its material back");
            Assert.AreEqual(new Renderer[] { rig.ViaOutput, added }, output.screenRenderers);
            Assert.AreEqual(new[] { AsoK.SCREEN_OUTPUT_TEXTURE, AsoK.SCREEN_DIRECT }, output.screenMode);
            Assert.AreEqual(new[] { true, false }, output.screenSubtitles);
            foreach (System.Array array in new System.Array[] { output.screenMaterialIndex, output.screenTextureProperty,
                         output.screenFit, output.screenKind, output.screenAspect, output.screenGI })
            {
                Assert.AreEqual(2, array.Length);
            }

            output._SetBrightness(0.25f);
            Assert.IsTrue(rig.Block(rig.Direct).isEmpty);
            Assert.AreEqual(0.25f, rig.Block(added).GetFloat("_AsoBrightness"));
        }

        [TestCase(1280, 720, 1280, 720)]
        [TestCase(720, 1280, 720, 1280)]
        [TestCase(8192, 4096, 4096, 2048)]
        [TestCase(2000, 8000, 1024, 4096)]
        public void TheGlobalTextureTakesTheSizeOfTheVideoCappedAtTheLongSide(int w, int h, int expectW, int expectH)
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, w, h);
            Assert.AreEqual(expectW, rig.GlobalCrt.width);
            Assert.AreEqual(expectH, rig.GlobalCrt.height);
            Assert.AreEqual(256, rig.OutputCrt.width, "the output texture keeps its size");
            Assert.AreEqual(256, rig.RawCrt.width, "the raw texture keeps its size");
        }

        [Test]
        public void TheGlobalTextureIsLeftAloneWithoutGlobals()
        {
            output.publishGlobals = false;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 1280, 720);
            Assert.AreEqual(64, rig.GlobalCrt.width);
        }

        [TestCase(AsoK.STEREO_NONE, false, 1280, 720)]
        [TestCase(AsoK.STEREO_SBS, false, 1280, 720)]
        [TestCase(AsoK.STEREO_SBS, true, 640, 720)]
        [TestCase(AsoK.STEREO_OU_SWAPPED, true, 1280, 360)]
        public void MatchVideoResolutionSizesTheOutputTextureToOneEye(int mode, bool full, int expectW, int expectH)
        {
            output.matchVideoResolution = true;
            output._SetVideoMode(mode, full, AsoK.PROJECTION_FLAT);
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 1280, 720);
            Assert.AreEqual(expectW, rig.OutputCrt.width);
            Assert.AreEqual(expectH, rig.OutputCrt.height);
        }

        [Test]
        public void TexturesRefreshEveryFrameOnlyWhileAFrameIsAnimating()
        {
            output._SetAnimating(true);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.OutputCrt.updateMode, "a state texture does not animate");

            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            foreach (CustomRenderTexture crt in new[] { rig.OutputCrt, rig.GlobalCrt, rig.RawCrt })
            {
                Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, crt.updateMode, crt.name);
            }

            output._SetAnimating(false);
            foreach (CustomRenderTexture crt in new[] { rig.OutputCrt, rig.GlobalCrt, rig.RawCrt })
            {
                Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, crt.updateMode, crt.name);
            }

            output._SetAnimating(true);
            output._SetState(AsoK.OUT_ERROR);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.OutputCrt.updateMode);
        }

        private void ShowUnread()
        {
            output.outputUnread = true;
            output._SetAnimating(true);
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.OutputCrt.updateMode, "nothing reads it");
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, rig.GlobalCrt.updateMode);
        }

        [Test]
        public void AnUnreadOutputTextureStartsWhenAScriptAsksForIt()
        {
            ShowUnread();
            Assert.AreSame(rig.OutputCrt, output.OutputTexture);
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, rig.OutputCrt.updateMode);
            output._SetAnimating(false);
            output._SetAnimating(true);
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, rig.OutputCrt.updateMode, "the script may still show it");
        }

        [Test]
        public void AnUnreadOutputTextureStartsWithTheFirstScreenThatShowsIt()
        {
            ShowUnread();
            output._AddScreen(rig.NewRenderer(), 0, null, AsoK.SCREEN_DIRECT);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.OutputCrt.updateMode);
            output._AddScreen(rig.NewRenderer(), 0, null, AsoK.SCREEN_OUTPUT_TEXTURE);
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, rig.OutputCrt.updateMode);
        }

        [Test]
        public void AnUnreadOutputTextureIsDrawnWhileAViewIsOpen()
        {
            ShowUnread();
            output._ViewOutput(true);
            output._ViewOutput(true);
            output._ViewOutput(false);
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, rig.OutputCrt.updateMode, "one of the two is still open");
            output._ViewOutput(false);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.OutputCrt.updateMode);
        }

        [TestCase(0f, 0.5f)]
        [TestCase(0.25f, 0.25f)]
        public void TheGlobalTextureTakesTheBakedInterval(float baked, float expected)
        {
            rig.GlobalCrt.updatePeriod = 0.5f;
            output.globalInterval = baked;
            output._SetState(AsoK.OUT_PLAYING);
            Assert.AreEqual(expected, rig.GlobalCrt.updatePeriod);
        }

        [Test]
        public void TheGlobalTextureDoesNotAnimateWithoutGlobals()
        {
            output.publishGlobals = false;
            output._SetAnimating(true);
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, rig.OutputCrt.updateMode);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, rig.GlobalCrt.updateMode);
        }

        [Test]
        public void GlobalsCarryTheTextureOnlyWhileAFrameIsShown()
        {
            output._SetState(AsoK.OUT_LOADING);
            output._SetSource(rig.Source, false, false, 640, 360);
            Assert.IsNull(Shader.GetGlobalTexture(VideoTexGlobal));
            Assert.AreEqual(new Vector4(1f, 1f, 0f, 0f), Shader.GetGlobalVector("_Udon_VideoTex_ST"));

            output._SetState(AsoK.OUT_PLAYING);
            Assert.AreSame(rig.GlobalCrt, Shader.GetGlobalTexture(VideoTexGlobal));

            output._ClearSource();
            Assert.IsNull(Shader.GetGlobalTexture(VideoTexGlobal));
        }

        [Test]
        public void NothingIsPublishedWithoutGlobals()
        {
            output.publishGlobals = false;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            output._SetVideoData(true, true, false, 1f, 0.5f, 1f);
            Assert.IsNull(Shader.GetGlobalTexture(VideoTexGlobal));
            Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_Udon_VideoTex_ST"));
            Assert.AreEqual(Matrix4x4.zero, Shader.GetGlobalMatrix("_Udon_VideoData"));
        }

        // state, expected play state, error state, ready, loading flag
        [TestCase(AsoK.OUT_STANDBY, 1, 0, 0, 0)]
        [TestCase(AsoK.OUT_LOADING, 0, 0, 0, 8)]
        [TestCase(AsoK.OUT_PLAYING, 2, 0, 1, 0)]
        [TestCase(AsoK.OUT_PAUSED, 3, 0, 1, 0)]
        [TestCase(AsoK.OUT_ERROR, 1, 3, 0, 0)]
        [TestCase(AsoK.OUT_BLOCKED, 1, 2, 0, 0)]
        [TestCase(AsoK.OUT_RATE_LIMITED, 1, 1, 0, 0)]
        [TestCase(AsoK.OUT_AUDIO_ONLY, 2, 0, 1, 0)]
        public void VideoDataDescribesTheState(int state, int playState, int errorState, int isReady, int loading)
        {
            output._SetVideoMode(AsoK.STEREO_OU, true, AsoK.PROJECTION_FLAT);
            output._SetVideoData(true, false, false, 0.4f, 0.25f, 1.5f);
            output._SetState(state);

            Matrix4x4 data = Shader.GetGlobalMatrix("_Udon_VideoData");
            Assert.AreEqual(1 + loading, data.m00, "flags");
            Assert.AreEqual(playState, data.m01, "play state");
            Assert.AreEqual(errorState, data.m02, "error state");
            Assert.AreEqual(isReady, data.m03, "ready");
            Assert.AreEqual(0.4f, data.m10, "volume");
            Assert.AreEqual(0.25f, data.m11, "progress");
            Assert.AreEqual(1.5f, data.m12, "speed");
            Assert.AreEqual(-3f, data.m30, "3D mode, negative for full frames");

            Matrix4x4 rest = data;
            rest.m00 = rest.m01 = rest.m02 = rest.m03 = rest.m10 = rest.m11 = rest.m12 = rest.m30 = 0f;
            Assert.AreEqual(Matrix4x4.zero, rest, "every other element is 0");
        }

        [Test]
        public void VideoDataFlagsAndLiveProgress()
        {
            output._SetVideoMode(AsoK.STEREO_SBS, false, AsoK.PROJECTION_FLAT);
            output._SetVideoData(false, true, true, 3f, 0.75f, 1f);
            Matrix4x4 data = Shader.GetGlobalMatrix("_Udon_VideoData");
            Assert.AreEqual(2 + 4, data.m00, "muted and live");
            Assert.AreEqual(1f, data.m10, "volume is clamped");
            Assert.AreEqual(0f, data.m11, "a live stream has no progress");
            Assert.AreEqual(1f, data.m30);
        }

        [Test]
        public void ImmersiveSwapsTheSkyboxAndRestoresIt()
        {
            Material world = new Material(Shader.Find("asoyon/Screen360"));
            RenderSettings.skybox = world;
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, true, false, 640, 360);
            output._SetVideoMode(AsoK.STEREO_SBS, false, AsoK.PROJECTION_360);
            Assert.IsNull(rig.Skybox.GetTexture("_MainTex"), "the skybox material is not touched outside immersive mode");

            output._SetImmersive(true);
            output._SetImmersive(true);
            Assert.AreSame(rig.Skybox, RenderSettings.skybox);
            Assert.AreSame(rig.Source, rig.Skybox.GetTexture("_MainTex"));
            Assert.AreEqual(1f, rig.Skybox.GetFloat("_AsoFlipY"));
            Assert.AreEqual(1f, rig.Skybox.GetFloat("_AsoProjection"));
            Assert.AreEqual(new Vector4(0.5f, 1f, 0.5f, 0f), rig.Skybox.GetVector("_AsoStereo"), "the skybox has both eyes");

            output._SetImmersive(false);
            Assert.AreSame(world, RenderSettings.skybox);
            Object.DestroyImmediate(world);
        }

        [Test]
        public void ImmersiveDoesNotRestoreASkyboxThatSomeoneElseReplaced()
        {
            Material other = new Material(Shader.Find("asoyon/Screen360"));
            output._SetImmersive(true);
            RenderSettings.skybox = other;
            output._SetImmersive(false);
            Assert.AreSame(other, RenderSettings.skybox);
            Object.DestroyImmediate(other);
        }

        [Test]
        public void ImmersiveNeedsASkyboxMaterial()
        {
            output.skyboxMaterial = null;
            output._SetImmersive(true);
            Assert.AreSame(skyboxBefore, RenderSettings.skybox);
        }

        [TestCase(0.5f, 0.5f)]
        [TestCase(-1f, 0f)]
        [TestCase(4f, 1f)]
        public void BrightnessIsClampedAndReachesEveryPicture(float value, float expected)
        {
            output._SetBrightness(value);
            Assert.AreEqual(expected, rig.OutputMaterial.GetFloat("_AsoBrightness"));
            Assert.AreEqual(expected, rig.Block(rig.Direct).GetFloat("_AsoBrightness"));
        }

        [Test]
        public void TheGITimerRunsOnlyWhileAFrameAnimatesOnAGIScreen()
        {
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(rig.Source, false, false, 640, 360);
            output._SetAnimating(true);
            Assert.IsFalse(rig.Private<bool>("giPending"), "no screen has realtime GI");

            output.screenGI[0] = true;
            output._SetAnimating(true);
            Assert.IsTrue(rig.Private<bool>("giPending"), "animating");
            output._SetBrightness(0.5f);
            output._T_GI();
            Assert.IsTrue(rig.Private<bool>("giPending"), "the timer schedules its successor");

            output._SetAnimating(false);
            output._T_GI();
            Assert.IsFalse(rig.Private<bool>("giPending"), "the timer ends when animation stops");
            output._SetBrightness(1f);
            Assert.IsFalse(rig.Private<bool>("giPending"), "a refresh while paused starts no timer");

            output._SetAnimating(true);
            output._SetState(AsoK.OUT_AUDIO_ONLY);
            output._T_GI();
            Assert.IsFalse(rig.Private<bool>("giPending"), "a state texture does not animate");
        }

        [Test]
        public void OnlyTheLastSettleTimerOfABurstCounts()
        {
            Assert.AreEqual(0, rig.Private<int>("settleTimers"));
            output._SetState(AsoK.OUT_PAUSED);
            output._SetSource(rig.Source, false, false, 640, 360);
            output._SetAnimating(false);
            Assert.AreEqual(3, rig.Private<int>("settleTimers"), "one timer per refresh while nothing animates");

            output._T_Settle();
            output._T_Settle();
            Assert.AreEqual(1, rig.Private<int>("settleTimers"), "the timer of the latest refresh is still due");
            output._T_Settle();
            Assert.AreEqual(0, rig.Private<int>("settleTimers"));

            output._SetAnimating(true);
            output._SetBrightness(0.5f);
            Assert.AreEqual(0, rig.Private<int>("settleTimers"), "a live texture needs no settle update");
        }

        [Test]
        public void AnUnbakedOutputSurvivesEveryCall()
        {
            GameObject go = new GameObject("Unbaked");
            try
            {
                AsoOutput bare = go.AddComponent<AsoOutput>();
                Renderer renderer = rig.NewRenderer();
                bare._SetState(AsoK.OUT_PLAYING);
                bare._SetSource(rig.Source, true, true, 640, 360);
                bare._SetVideoMode(AsoK.STEREO_SBS, true, AsoK.PROJECTION_360);
                bare._SetAnimating(true);
                bare._SetBrightness(0.5f);
                bare._SetVideoData(true, true, true, 1f, 1f, 1f);
                bare._SetImmersive(true);
                bare._AddScreen(renderer, 0, null, AsoK.SCREEN_DIRECT);
                bare._T_GI();
                bare._T_Settle();
                bare._RemoveScreen(renderer);
                bare._ClearSource();
                bare._SetAnimating(false);
                Assert.IsNull(bare.OutputTexture);
                Assert.AreEqual(0, bare.screenRenderers.Length);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
