using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Asoyon.Tests
{
    public class AsoOverlayTests : AsoUiRig
    {
        private AsoOverlay overlay;
        private AsoShortcuts keys;

        [SetUp]
        public void Connect()
        {
            overlay = ui.overlay;
            keys = ui.GetComponentInChildren<AsoShortcuts>(true);
            overlay.player = twin.player;
            keys.player = twin.player;
            twin.player.output = twin.host.AddComponent<AsoOutput>();
            twin.player.output.outputTexture = new CustomRenderTexture(1920, 1080);
        }

        [TearDown]
        public void DropTexture()
        {
            Object.DestroyImmediate(twin.player.output.outputTexture);
        }

        [Test]
        public void F8OpensAndClosesTheFullscreenPicture()
        {
            keys._Press(keys.fullscreenKey);
            Assert.IsTrue(overlay.Fullscreen);
            Assert.IsTrue(overlay.enabled);
            Assert.IsTrue(overlay.picture.gameObject.activeSelf);
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            overlay.picture.GetPropertyBlock(block);
            Assert.AreSame(twin.player.output.outputTexture, block.GetTexture("_MainTex"));
            keys._Press(keys.fullscreenKey);
            Assert.IsFalse(overlay.Fullscreen);
            Assert.IsFalse(overlay.enabled, "the event per frame costs nothing when nothing shows");
        }

        [Test]
        public void FullscreenKeepsAnUnreadPictureMovingUntilItCloses()
        {
            AsoOutput output = twin.player.output;
            output.outputUnread = true;
            Texture2D frame = new Texture2D(16, 9);
            output._SetAnimating(true);
            output._SetState(AsoK.OUT_PLAYING);
            output._SetSource(frame, false, false, 16, 9);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, output.outputTexture.updateMode);
            overlay._SetFullscreen(true);
            overlay._Place(Vector3.zero, Quaternion.identity, 0.03f, 60f, 16f / 9f);
            Assert.AreEqual(CustomRenderTextureUpdateMode.Realtime, output.outputTexture.updateMode);
            overlay._SetFullscreen(false);
            Assert.AreEqual(CustomRenderTextureUpdateMode.OnDemand, output.outputTexture.updateMode);
            Object.DestroyImmediate(frame);
        }

        [Test]
        public void F8ClosesThePictureThatAnotherPanelOpened()
        {
            overlay._SetFullscreen(true);
            AsoOverlay own = keys.overlay = new GameObject("Own").AddComponent<AsoOverlay>();
            keys._Press(keys.fullscreenKey);
            Assert.IsFalse(overlay.Fullscreen);
            Assert.IsFalse(own.Fullscreen);
            Object.DestroyImmediate(own.gameObject);
        }

        [TestCase(-1)]
        [TestCase(0)]
        public void F6DoesWhatTheSubtitleButtonDoes(int track)
        {
            twin.Tracks(new KeyValuePair<string, int>("Fran\u00E7ais", 0));
            twin["AsoSubtitles.Enabled"] = true;
            twin["AsoSubtitles.SelectedTrack"] = track;
            twin.calls.Clear();
            keys._Press(keys.subtitlesKey);
            Assert.AreEqual(track < 0, ui.Page == AsoUI.PG_TRACKS);
            CollectionAssert.AreEqual(track < 0 ? new string[0] : new[] { "_SetEnabled(False)" }, twin.calls);
        }

        [Test]
        public void FullscreenNeedsAPictureAndADesktop()
        {
            inVr = true;
            overlay._SetFullscreen(true);
            Assert.IsFalse(overlay.Fullscreen);
            inVr = false;
            CustomRenderTexture picture = twin.player.output.outputTexture;
            twin.player.output.outputTexture = null;
            overlay._SetFullscreen(true);
            Assert.IsFalse(overlay.Fullscreen);
            twin.player.output.outputTexture = picture;
            overlay._SetFullscreen(true);
            Assert.IsTrue(overlay.Fullscreen);
        }

        [TestCase(16f / 9f, 1f)]
        [TestCase(21f / 9f, 1f)]
        [TestCase(4f / 3f, 0.75f)]
        public void ThePictureFillsTheViewAndTheSubtitlesFollowThePicture(float aspect, float part)
        {
            overlay._SetFullscreen(true);
            Quaternion turned = Quaternion.Euler(10, 80, 0);
            Vector3 at = new Vector3(3, 1.7f, -2);
            overlay._Place(at, turned, 0.03f, 60f, aspect);
            Transform quad = overlay.picture.transform;
            float height = 2f * 0.03f * Mathf.Tan(30f * Mathf.Deg2Rad);
            Assert.AreEqual(height, quad.lossyScale.y, 1e-5f);
            Assert.AreEqual(height * aspect, quad.lossyScale.x, 1e-5f);
            Assert.AreEqual(0.03f, Vector3.Distance(at, quad.position), 1e-5f);
            Assert.AreEqual(0f, Quaternion.Angle(turned, quad.rotation), 0.1f);
            Assert.AreEqual(height * part, overlay.subtitles.lossyScale.y, 1e-5f);
        }

        [Test]
        public void TheSubtitlesAreDrawnOverThePicture()
        {
            overlay._SetFullscreen(true);
            overlay._Place(Vector3.zero, Quaternion.identity, 0.03f, 60f, 16f / 9f);
            TMP_Text line = overlay.subtitles.Find("Subtitle Overlay/Text").GetComponent<TMP_Text>();
            line.gameObject.SetActive(true);
            line.text = "Subtitles";
            line.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            Assert.Greater(BrightPixels(), 100);
        }

        // Counts in the lower half, where no message shows.
        private static int BrightPixels()
        {
            Camera eye = new GameObject("Eye").AddComponent<Camera>();
            eye.nearClipPlane = 0.02f;
            eye.fieldOfView = 60f;
            RenderTexture view = eye.targetTexture = RenderTexture.GetTemporary(640, 360, 24);
            RenderTexture before = RenderTexture.active;
            Texture2D shot = new Texture2D(640, 360, TextureFormat.RGB24, false);
            try
            {
                eye.Render();
                RenderTexture.active = view;
                shot.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
                return shot.GetPixels32().Take(640 * 180).Count(pixel => pixel.r > 200 && pixel.g > 200 && pixel.b > 200);
            }
            finally
            {
                RenderTexture.active = before;
                Object.DestroyImmediate(shot);
                Object.DestroyImmediate(eye.gameObject);
                RenderTexture.ReleaseTemporary(view);
            }
        }

        [Test]
        public void SmallControlsLeaveThePictureItsSize()
        {
            ui.transform.localScale = Vector3.one * 0.3f;
            overlay._SetFullscreen(true);
            overlay._Place(Vector3.zero, Quaternion.identity, 0.03f, 60f, 16f / 9f);
            float height = 2f * 0.03f * Mathf.Tan(30f * Mathf.Deg2Rad);
            Assert.AreEqual(height, overlay.picture.transform.lossyScale.y, 1e-5f);
            Assert.AreEqual(height, overlay.subtitles.lossyScale.y, 1e-5f);
            overlay._PlaceView(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(AsoOverlay.VIEW_HEIGHT, overlay.subtitles.lossyScale.x, 1e-4f);
        }

        [Test]
        public void TheKeysWorkNearAScreenAndNotWhileTyping()
        {
            Transform screen = new GameObject("Screen").transform;
            screen.SetParent(twin.host.transform);
            keys.screens = new[] { null, screen };
            Assert.IsTrue(keys._Near(new Vector3(0, 0, keys.radius - 0.1f)));
            Assert.IsFalse(keys._Near(new Vector3(0, 0, keys.radius + 0.1f)));

            twin.audioOut.Volume = 0.5f;
            keys._Press(keys.volumeUpKey);
            Assert.AreEqual(0.55f, twin.audioOut.Volume, 1e-4f);
            ui._UI_FocusMain();
            keys._Press(keys.volumeUpKey);
            Assert.AreEqual(0.55f, twin.audioOut.Volume, 1e-4f);
            ui._UI_Blur();
            keys._SetEnabled(false);
            keys._Press(keys.muteKey);
            Assert.IsFalse(twin.audioOut.Muted);
            keys._SetEnabled(true);
            keys._Press(keys.muteKey);
            Assert.IsTrue(twin.audioOut.Muted);
            keys._Press(keys.volumeUpKey);
            Assert.IsFalse(twin.audioOut.Muted);
            twin.audioOut._SetVolume(0f);
            keys._Press(keys.muteKey);
            Assert.Greater(twin.audioOut.Volume, 0f, "the key brings the sound back");
            keys._Press(keys.resyncKey);
            CollectionAssert.Contains(twin.calls, "_Resync()");
            keys._Press(KeyCode.None);
        }

        [Test]
        public void FullscreenSaysHowToLeaveAndThenShowsOnlyThePicture()
        {
            overlay.exitKeys = "F8 / Esc";
            overlay._SetFullscreen(true);
            AsoUiExample.Settle(ui);
            StringAssert.StartsWith("F8 / Esc", Line());
            StringAssert.EndsWith(Said(AsoStr.UI_FULLSCREEN_EXIT), Line());
            overlay._MessageOver();
            StringAssert.StartsWith("F8 / Esc", Line());
            Over();
            Assert.AreEqual("", Line());
            overlay._SetFullscreen(false);
            overlay._SetFullscreen(true);
            StringAssert.StartsWith("F8 / Esc", Line());
            overlay._SetFullscreen(false);
            Assert.AreEqual("", Line());
        }

        [Test]
        public void FullscreenShowsAChangeOfTheVolume()
        {
            ui.OnAsoVolumeChanged(twin.player, 0.45f, false);
            Assert.AreEqual("", Line());
            overlay._SetFullscreen(true);
            ui.OnAsoVolumeChanged(twin.player, 0.45f, false);
            Assert.AreEqual("Volume 45", Line());
            ui.OnAsoVolumeChanged(twin.player, 0.45f, true);
            Assert.AreEqual("Volume 0", Line());
        }

        [Test]
        public void FullscreenSaysWhyThePictureStandsStill()
        {
            overlay._SetFullscreen(true);
            Over();
            State("AsoPlayer.LocalState", AsoK.L_LOADING);
            Assert.AreEqual(Said(AsoStr.UI_STATE_LOADING), Line());
            State("AsoPlayer.LocalState", AsoK.L_PLAYING);
            Assert.AreEqual("", Line());
            State("AsoPlayer.IsBuffering", true);
            Assert.AreEqual(Said(AsoStr.UI_STATE_BUFFERING), Line());
            State("AsoPlayer.IsBuffering", false);
            State("AsoPlayer.LocalFailClass", AsoK.FAIL_TIMEOUT);
            Assert.AreEqual(Said(AsoStr.UI_FAIL_TIMEOUT), Line());
            State("AsoPlayer.LocalFailClass", AsoK.FAIL_NONE);
            State("AsoPlayer.FollowsShared", false);
            Assert.AreEqual("", Line(), "this can last the whole video");
        }

        private string Line()
        {
            return overlay.line.gameObject.activeInHierarchy ? overlay.line.text : "";
        }

        private void Over()
        {
            Thread.Sleep(Mathf.CeilToInt(AsoOverlay.MESSAGE_SECONDS * 1000));
            overlay._MessageOver();
        }

        private void State(string member, object value)
        {
            twin[member] = value;
            Draw();
        }

        // Another player in the scene, or another panel of this one, this far from the viewer. The own screen is 3 m away.
        private AsoShortcuts Neighbour(float distance, bool samePlayer = false)
        {
            AsoLoadScheduler scheduler = twin.host.AddComponent<AsoLoadScheduler>();
            twin.player.scheduler = scheduler;
            GameObject host = new GameObject("Neighbour");
            host.transform.SetParent(twin.host.transform);
            AsoShortcuts neighbour = host.AddComponent<AsoShortcuts>();
            neighbour.player = samePlayer ? twin.player : host.AddComponent<AsoPlayer>();
            neighbour.radius = keys.radius;
            neighbour.screens = new[] { At(distance) };
            keys.screens = new[] { At(3f) };
            scheduler._JoinKeys(neighbour);
            scheduler._JoinKeys(keys);
            return neighbour;
        }

        private Transform At(float distance)
        {
            Transform screen = new GameObject("Screen").transform;
            screen.SetParent(twin.host.transform);
            screen.position = new Vector3(0, 0, distance);
            return screen;
        }

        private bool Answers()
        {
            twin.audioOut.Volume = 0.5f;
            keys._Press(keys.volumeUpKey);
            return twin.audioOut.Volume > 0.5f;
        }

        [TestCase(1f, false)]
        [TestCase(5f, true)]
        [TestCase(50f, true)]
        public void OnlyTheNearestPlayerAnswersAKey(float distance, bool answers)
        {
            AsoShortcuts neighbour = Neighbour(distance);
            Assert.AreEqual(answers, Answers());
            Assert.AreEqual(!answers, twin.player.scheduler._TakeKey(neighbour, Vector3.zero));
        }

        [Test]
        public void ANearerPlayerThatIsSwitchedOffLeavesTheKeysToTheNext()
        {
            AsoShortcuts neighbour = Neighbour(1f);
            neighbour._SetEnabled(false);
            Assert.IsTrue(Answers());
        }

        [Test]
        public void ANearerPlayerWithoutKeysLeavesThemToTheNext()
        {
            AsoShortcuts neighbour = Neighbour(1f);
            neighbour.fullscreenKey = neighbour.resyncKey = neighbour.subtitlesKey = neighbour.volumeDownKey = neighbour.volumeUpKey = neighbour.muteKey = KeyCode.None;
            Assert.IsTrue(Answers());
        }

        [Test]
        public void AnotherPanelOfTheSamePlayerIsNoRival()
        {
            Neighbour(3f, true);
            Assert.IsTrue(Answers());
        }

        [Test]
        public void ThePlayerInFullscreenAnswersBeforeANearerOne()
        {
            AsoShortcuts neighbour = Neighbour(1f);
            overlay._SetFullscreen(true);
            keys._Press(keys.fullscreenKey);
            Assert.IsFalse(overlay.Fullscreen);
            Assert.IsFalse(twin.player.scheduler._TakeKey(neighbour, Vector3.zero), "the press that closed it opens no other");
        }

        [Test]
        public void TypingInAFieldKeepsTheKeysFromANearerPlayer()
        {
            AsoShortcuts neighbour = Neighbour(1f);
            ui._UI_FocusMain();
            Assert.IsFalse(twin.player.scheduler._TakeKey(neighbour, Vector3.zero));
        }
    }
}
