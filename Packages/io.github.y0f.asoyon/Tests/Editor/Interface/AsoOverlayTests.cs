using System.Collections.Generic;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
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
            keys._Press(keys.resyncKey);
            CollectionAssert.Contains(twin.calls, "_Resync()");
            keys._Press(KeyCode.None);
        }
    }
}
