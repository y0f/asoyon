using System.Collections;
using System.IO;
using System.Text;
using Asoyon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.SDK3.StringLoading;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // The steps are their own iterators because entering play mode reloads the domain and clears the locals of the running one.
    public class AsoSubtitlesPlayTests
    {
        private const string First = "The last boat leaves at nine.\nAfter that, the island is yours.";
        private const string Horn = "<i>[ship horn]";
        private const string Wave = "Someone waves from the pier.";
        private const string Stacked = Horn + "</i></b></u>\n" + Wave;
        private const string FirstJa = "最終便は九時に出ます。\nそのあとは、島はあなたのものです。";
        private const string Link = "https://example.org/a.srt";
        private const string OtherLink = "https://example.org/b.srt";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ABakedTrackIsShownInTime()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return ABakedTrackIsShownInTimeSteps();
        }

        private static IEnumerator ABakedTrackIsShownInTimeSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r => r.Playlist(new[] { "ja|日本語|island.ja.vtt", "en||island.en.srt" }));
            rig.PlayEntry(11, 0);

            Assert.IsFalse(rig.Prop<bool>("Enabled"));
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"));
            Assert.AreEqual(2, rig.Prop<int>("TrackCount"));
            yield return rig.At(1.5f);
            Assert.AreEqual("", rig.Text, "off by default");
            Assert.IsNull(rig.Get<string>("loadedId"), "nothing is parsed for a viewer who has subtitles off");

            rig.Call("_SetEnabled", true);
            Assert.AreEqual(1, rig.Prop<int>("SelectedTrack"), "the language of the viewer is chosen, not the first track");
            yield return rig.Loaded();
            Assert.IsEmpty(rig.Sent, "a baked track needs no download");

            // The start belongs to a cue, the end does not.
            float[] times = { 0.999f, 1f, 2.999f, 3f, 4.499f, 4.5f, 5.999f, 6f, 6.999f, 7f, 8.999f, 9f, 9.999f, 10f, 500f };
            string[] expected = { "", First, First, Horn, Horn, Stacked, Stacked, Wave, Wave, "", "", "5 <\u200B 6 & \"quotes\"", "5 <\u200B 6 & \"quotes\"", "", "" };
            for (int i = 0; i < times.Length; i++)
            {
                yield return rig.At(times[i]);
                Assert.AreEqual(expected[i], rig.Text, "at " + times[i]);
                Assert.AreEqual(expected[i], rig.Shown, "on the screen at " + times[i]);
            }

            // A seek back, a loop that restarts, and a fast pass over several cues.
            yield return rig.At(5f);
            Assert.AreEqual(Stacked, rig.Text);
            yield return rig.At(1f);
            Assert.AreEqual(First, rig.Text);
            yield return rig.At(9.5f);
            yield return rig.At(3.2f);
            Assert.AreEqual(Horn, rig.Text);

            // Later by the offset: what was said at 1.0 appears at 1.5.
            rig.Call("_SetOffset", 0.52f);
            Assert.AreEqual(0.5f, rig.Prop<float>("Offset"), 1e-6f, "steps of 0.1 s");
            yield return rig.At(1.4f);
            Assert.AreEqual("", rig.Text);
            yield return rig.At(1.55f);
            Assert.AreEqual(First, rig.Text);
            rig.Call("_SetOffset", -99f);
            Assert.AreEqual(-10f, rig.Prop<float>("Offset"));
            rig.Call("_SetOffset", float.NaN);
            Assert.AreEqual(-10f, rig.Prop<float>("Offset"));
            rig.Call("_SetOffset", 0f);

            rig.Call("_SetSize", 1.75f);
            Assert.AreEqual(98f, rig.Target.fontSize, 1e-3f);
            rig.Call("_SetSize", 100f);
            Assert.AreEqual(112f, rig.Target.fontSize, 1e-3f);
            rig.Call("_SetSize", 1f);
            Assert.AreEqual(56f, rig.Target.fontSize, 1e-3f);
            Assert.AreEqual(56f, rig.Target.fontSizeMax, 1e-3f, "the limit of a text that shrinks to fit");

            // Attached to the view, the text leaves the screens and stays readable for AsoOverlay. On desktop the setting has no effect.
            yield return rig.At(1f);
            rig.Call("_SetAttachToView", true);
            Assert.IsFalse(rig.Prop<bool>("AttachToView"));
            Assert.AreEqual(First, rig.Shown);
            rig.Call("_SetAttachToView", false);
            rig.Set("inVr", true);
            rig.Call("_SetAttachToView", true);
            Assert.IsTrue(rig.Prop<bool>("AttachToView"));
            Assert.AreEqual("", rig.Shown);
            Assert.AreEqual(First, rig.Text);
            yield return rig.At(3f);
            Assert.AreEqual("", rig.Shown);
            Assert.AreEqual(Horn, rig.Text);
            rig.Call("_SetAttachToView", false);
            Assert.AreEqual(Horn, rig.Shown);

            // Only while the video runs or waits for its start.
            foreach (int state in new[] { AsoK.L_LOADING, AsoK.L_RETRY_WAIT, AsoK.L_ENDED, AsoK.L_STOPPED })
            {
                rig.Set("simState", state);
                yield return rig.At(3f);
                Assert.AreEqual("", rig.Shown, "in state " + state);
                Assert.IsFalse(rig.Get<bool>("polling"), "no timer runs without a picture");
                rig.Set("simState", AsoK.L_HOLD);
                rig.Notify();
                yield return rig.At(3f);
                Assert.AreEqual(Horn, rig.Shown);
            }

            rig.Call("_SelectTrack", 0);
            Assert.AreEqual("", rig.Text, "the old language does not stay while the new one loads");
            yield return rig.Loaded();
            yield return rig.At(1f);
            Assert.AreEqual(FirstJa, rig.Shown);
            Assert.AreEqual("ja", rig.Prop<string>("PreferredLanguage"));

            rig.Set("log", "");
            int events = rig.Get<int>("trackEvents");
            rig.Call("_SelectTrack", -1);
            Assert.AreEqual("", rig.Shown);
            Assert.AreEqual("[]", rig.Get<string>("log"));
            Assert.AreEqual(events + 1, rig.Get<int>("trackEvents"));
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"));
            Assert.IsFalse(rig.Prop<bool>("Enabled"));

            rig.Call("_SetEnabled", true);
            Assert.AreEqual(0, rig.Prop<int>("SelectedTrack"), "switching on again returns to the track of before");
            yield return rig.At(1f);
            Assert.AreEqual(FirstJa, rig.Shown);
            rig.Set("switchOffInEvent", true);
            rig.Call("_SetHideViewerTracks", true);
            Assert.IsFalse(rig.Prop<bool>("Enabled"), "a listener may call back from inside the event");
            Assert.AreEqual("", rig.Shown);
            rig.AssertAlive();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ALateDownloadOfAnEarlierMediaIsDropped()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return ALateDownloadOfAnEarlierMediaIsDroppedSteps();
        }

        private static IEnumerator ALateDownloadOfAnEarlierMediaIsDroppedSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r => r.Playlist(new[] { "en||" + Link }, new[] { "en||" + OtherLink }, new[] { "en||" + Link }, new string[0]));
            rig.Call("_SetEnabled", true);

            rig.PlayEntry(1, 0);
            Assert.IsTrue(rig.Prop<bool>("DownloadPending"));
            yield return rig.Until(() => rig.Sent.Count == 1, "the first download");
            Assert.AreEqual(Link, rig.Sent[0]);

            rig.PlayEntry(2, 1);
            Assert.IsTrue(rig.Prop<bool>("DownloadPending"), "it waits for the slot, and a title must not take that slot");
            rig.Answer(new AsoFakeDownload(Link, AsoSubtitlesRig.Read("island.en.srt")));
            yield return AsoSubtitlesRig.Wait(0.3f);
            Assert.IsNull(rig.Get<string>("loadedId"));
            yield return rig.At(1f);
            Assert.AreEqual("", rig.Text, "text of the media before");
            Assert.AreEqual(1, rig.Sent.Count, "one download per 5 seconds");

            yield return rig.Until(() => rig.Sent.Count == 2, "the second download", 7f);
            Assert.AreEqual(OtherLink, rig.Sent[1]);
            Assert.GreaterOrEqual(rig.SentAt[1] - rig.SentAt[0], 5f);
            rig.Refuse(Link, 404);
            Assert.IsTrue(rig.Prop<bool>("DownloadPending"), "a late error of the media before");
            rig.Answer(new AsoFakeDownload(OtherLink, AsoSubtitlesRig.Read("basic.srt")));
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"));
            yield return rig.Loaded();
            yield return rig.At(1f);
            Assert.AreEqual("Hello, world.", rig.Shown);
            rig.Answer(new AsoFakeDownload(OtherLink, AsoSubtitlesRig.Read("island.en.srt")));
            yield return rig.At(1.1f);
            Assert.AreEqual("Hello, world.", rig.Shown, "an answer nobody waits for");

            // The same entry again, as repeat one starts it: the cues are still there.
            rig.PlayEntry(3, 1);
            yield return rig.At(1f);
            Assert.AreEqual("Hello, world.", rig.Shown);
            Assert.AreEqual(2, rig.Sent.Count);

            // No tracks: the cues are released, and an answer after a stop changes nothing.
            rig.PlayEntry(4, 0);
            rig.PlayEntry(5, 3);
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"));
            Assert.AreEqual(0, rig.Get<int>("count"));
            Assert.IsNull(((string[])rig.Get<object>("texts"))[0]);
            yield return AsoSubtitlesRig.Wait(5.5f);
            Assert.AreEqual(2, rig.Sent.Count, "a download nobody needs is not sent");

            // Off while the slot is awaited, on again.
            rig.PlayEntry(6, 2);
            rig.Call("_SetEnabled", false);
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"));
            yield return AsoSubtitlesRig.Wait(0.3f);
            Assert.AreEqual(2, rig.Sent.Count);
            rig.Call("_SetEnabled", true);
            yield return rig.Until(() => rig.Sent.Count == 3, "the download after switching on");
            rig.AssertAlive();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EveryFailureHasItsMessage()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return EveryFailureHasItsMessageSteps();
        }

        private static IEnumerator EveryFailureHasItsMessageSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r => r.Playlist(new[] { "he||island.he.srt", "en||" + Link, "ja||https://someone.github.io/a.srt" }));
            rig.Call("_SetEnabled", true);
            rig.PlayEntry(1, 0);
            yield return rig.Until(() => rig.Sent.Count == 1, "the download");

            // Code 0 is tried once more after 10 s, and only then is a failure shown.
            float failedAt = Time.realtimeSinceStartup;
            rig.Refuse(Link, 0);
            Assert.AreEqual(AsoSubtitles.NOTICE_NONE, rig.Notice);
            Assert.IsTrue(rig.Prop<bool>("DownloadPending"));
            yield return rig.Until(() => rig.Sent.Count == 2, "the retry", 12f);
            Assert.GreaterOrEqual(rig.SentAt[1] - failedAt, 9.9f);
            rig.Refuse(Link, 0);
            Assert.AreEqual(AsoSubtitles.NOTICE_DOWNLOAD, rig.Notice);
            StringAssert.Contains("Allow Untrusted URLs", rig.Prop<string>("NoticeText"));
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"));
            rig.Notify();
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"), "no third try by itself");

            // A pick by hand tries again. 404 is final at once.
            rig.Call("_SelectTrack", 1);
            Assert.AreEqual(AsoSubtitles.NOTICE_NONE, rig.Notice);
            yield return rig.Until(() => rig.Sent.Count == 3, "the download after a pick", 7f);
            rig.Refuse(Link, 404);
            Assert.AreEqual(AsoSubtitles.NOTICE_DOWNLOAD, rig.Notice);
            Assert.AreEqual("The subtitle link leads to no file", rig.Prop<string>("NoticeText"));

            foreach (string text in new[] { "1\n00:00:01,000 --> 00:00:02,000\nna\uFFFDve\n", "1\0" })
            {
                rig.Set("nextDownloadAt", 0f);
                int before = rig.Sent.Count;
                rig.Call("_SelectTrack", 1);
                yield return rig.Until(() => rig.Sent.Count == before + 1, "the download");
                rig.Answer(new AsoFakeDownload(Link, text));
                Assert.AreEqual(AsoSubtitles.NOTICE_NOT_UTF8, rig.Notice);
                Assert.AreEqual("This file is not UTF-8", rig.Prop<string>("NoticeText"));
            }

            rig.Set("nextDownloadAt", 0f);
            int sent = rig.Sent.Count;
            rig.Call("_SelectTrack", 1);
            yield return rig.Until(() => rig.Sent.Count == sent + 1, "the download");
            rig.Answer(new AsoFakeDownload(Link, "<!DOCTYPE html><p>Sign in</p>"));
            yield return rig.Until(() => rig.Notice != AsoSubtitles.NOTICE_NONE, "the notice");
            Assert.AreEqual(AsoSubtitles.NOTICE_DOWNLOAD, rig.Notice);
            Assert.AreEqual("This file has no subtitles in it", rig.Prop<string>("NoticeText"));

            // A trusted host with a refusal is not a matter of the viewer's settings.
            rig.Set("nextDownloadAt", 0f);
            rig.Call("_SelectTrack", 2);
            yield return rig.Until(() => rig.Sent.Count == sent + 2, "the download");
            rig.Refuse("https://someone.github.io/a.srt", 403);
            Assert.AreEqual("The subtitles did not load", rig.Prop<string>("NoticeText"));

            rig.Call("_SelectTrack", 0);
            yield return rig.Until(() => rig.Notice != AsoSubtitles.NOTICE_NONE, "the notice");
            Assert.AreEqual(AsoSubtitles.NOTICE_RIGHT_TO_LEFT, rig.Notice);
            yield return rig.At(1f);
            Assert.AreEqual("", rig.Shown, "never shown reversed");

            rig.Set("simLive", true);
            rig.Notify();
            Assert.AreEqual(AsoSubtitles.NOTICE_LIVE, rig.Notice);
            Assert.AreEqual(0, rig.Prop<int>("TrackCount"));
            Assert.AreEqual("Live streams have no subtitles", rig.Prop<string>("NoticeText"));
            rig.Call("_SetEnabled", false);
            Assert.AreEqual(AsoSubtitles.NOTICE_NONE, rig.Notice, "a viewer without subtitles sees no message");
            Assert.AreEqual("", rig.Prop<string>("NoticeText"));
            rig.AssertAlive();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator RealFilesComeThroughTheStringLoader()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return RealFilesComeThroughTheStringLoaderSteps();
        }

        private static IEnumerator RealFilesComeThroughTheStringLoaderSteps()
        {
            byte[] utf16 = Join(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes(AsoSubtitlesRig.Read("island.ja.vtt")));
            // The kana "a" in Shift-JIS.
            byte[] legacy = Join(Encoding.ASCII.GetBytes("1\n00:00:01,000 --> 00:00:02,000\n"), new byte[] { 0x82, 0xA0, 0x0A });
            using (AsoTextServer server = new AsoTextServer(File.ReadAllBytes(AsoSubtitlesRig.Path("island.ja.vtt")), utf16, legacy))
            {
                AsoSubtitlesRig rig = new AsoSubtitlesRig();
                yield return rig.Begin();
                VRCStringDownloader.StartDownload = (url, receiver) => new VRCStringDownload(url, receiver).StartDownload();
                rig.Links("ja|7|" + server.Url(0), "ja|7|" + server.Url(1), "ja|7|" + server.Url(2), "ja|7|" + server.Url(3));
                rig.Play(1, 5, "https://example.com/x.mp4");

                rig.Call("_SelectTrack", 0);
                yield return rig.Until(() => rig.Get<string>("loadedId") != null, "the file", 15f);
                yield return rig.At(1f);
                Assert.AreEqual(FirstJa, rig.Shown);
                int[] notices = { AsoSubtitles.NOTICE_NONE, AsoSubtitles.NOTICE_NOT_UTF8, AsoSubtitles.NOTICE_NOT_UTF8, AsoSubtitles.NOTICE_DOWNLOAD };
                for (int track = 1; track < 4; track++)
                {
                    rig.Call("_SelectTrack", track);
                    Assert.AreEqual("", rig.Shown);
                    yield return rig.Until(() => rig.Notice != AsoSubtitles.NOTICE_NONE, "the notice", 15f);
                    Assert.AreEqual(notices[track], rig.Notice, "track " + track);
                }
                Assert.AreEqual("The subtitle link leads to no file", rig.Prop<string>("NoticeText"));
            }
        }

        private static byte[] Join(byte[] a, byte[] b)
        {
            byte[] all = new byte[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TracksOfViewersAreOfferedAndNeverForced()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return TracksOfViewersAreOfferedAndNeverForcedSteps();
        }

        private static IEnumerator TracksOfViewersAreOfferedAndNeverForcedSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig { Language = "de" };
            yield return rig.Begin(r => r.Playlist(
                new[] { "pt-BR|pt-BR|island.en.srt", "en|English (CC)|" + Link },
                new[] { "ja||island.ja.vtt" }));
            rig.Call("_SetEnabled", true);

            // Link 0 is the entry's own, synced by the player; it is listed once.
            rig.Links("en|-1|" + Link, "de|7|" + OtherLink, "xx<i>|8|https://example.org/c.srt");
            rig.Play(1, AsoQueue.PlaylistEntryId(0, 0), "https://example.com/0.mp4");
            Assert.AreEqual(4, rig.Prop<int>("TrackCount"));
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"), "the German track is a viewer's: it loads by hand only");
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"));
            string[] labels = { "Português (Brasil)", "English (CC)", "Deutsch (added by Tomo<\u200Bb>_07)", "xx<\u200Bi> (added by someone who left)", "" };
            int[] links = { -1, -1, 1, 2, -1 };
            string[] codes = { "pt-BR", "en", "de", "xx<\u200Bi>", "" };
            for (int i = 0; i < labels.Length; i++)
            {
                Assert.AreEqual(labels[i], rig.Call("TrackLabel", i));
                Assert.AreEqual(links[i], rig.Call("TrackUrlIndex", i));
                Assert.AreEqual(codes[i], rig.Call("TrackLanguage", i));
            }
            rig.Call("_SelectTrack", 9);
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"));

            rig.Call("_SelectTrack", 3);
            yield return rig.Until(() => rig.Sent.Count == 1, "the download");
            rig.Answer(new AsoFakeDownload("https://example.org/c.srt", AsoSubtitlesRig.Read("basic.vtt")));
            yield return rig.Loaded();
            yield return rig.At(1f);
            Assert.AreEqual("Hello, world.", rig.Shown);

            // The host removes the link before it: the choice follows its track.
            rig.Links("en|-1|" + Link, "xx|8|https://example.org/c.srt");
            rig.Notify();
            Assert.AreEqual(2, rig.Prop<int>("SelectedTrack"));
            yield return rig.At(1.1f);
            Assert.AreEqual("Hello, world.", rig.Shown);
            rig.Call("_SetHideViewerTracks", true);
            Assert.AreEqual(2, rig.Prop<int>("TrackCount"));
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"));
            Assert.AreEqual("", rig.Shown);
            rig.Call("_SetHideViewerTracks", false);
            Assert.AreEqual(3, rig.Prop<int>("TrackCount"));
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"), "a hidden track does not come back by itself");

            // Exact code, then base language. A viewer's language that the interface lacks still counts.
            rig.Call("_SetPreferredLanguage", "pt");
            Assert.AreEqual(0, rig.Prop<int>("SelectedTrack"));
            rig.Call("_SetPreferredLanguage", "");
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"));
            rig.Language = "pt-PT";
            rig.Subtitles.RunEvent("_onLanguageChanged", ("language", "pt-PT"));
            Assert.AreEqual(0, rig.Prop<int>("SelectedTrack"));
            AsoUdonCall.Call(rig.Strings, typeof(AsoStrings), "_SetLanguage", "ja");
            rig.Subtitles.SendCustomEvent("_OnAsoLanguageChanged");
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"), "a language picked by hand counts more than the system's");

            // An entry from the queue has no playlist id: its link finds the tracks. A link that is in no playlist has none.
            rig.Links();
            rig.Play(2, 5, "https://example.com/1.mp4");
            Assert.AreEqual(1, rig.Prop<int>("TrackCount"));
            Assert.AreEqual(0, rig.Prop<int>("SelectedTrack"));
            rig.Play(3, 6, "https://example.com/9.mp4");
            Assert.AreEqual(0, rig.Prop<int>("TrackCount"));
            rig.Play(4, AsoQueue.PlaylistEntryId(3, 0), "https://example.com/1.mp4");
            Assert.AreEqual(0, rig.Prop<int>("TrackCount"), "a playlist that is not there");

            object needs = rig.Call("NeedsUntrustedUrls", "https://someone.github.io/a.srt");
            Assert.AreEqual(false, needs);
            Assert.AreEqual(true, rig.Call("NeedsUntrustedUrls", "https://github.io.example.org/a.srt"));
            rig.AssertAlive();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ALargeFileIsParsedInSlicesAndCut()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return ALargeFileIsParsedInSlicesAndCutSteps();
        }

        private static IEnumerator ALargeFileIsParsedInSlicesAndCutSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r =>
            {
                r.Playlist(new[] { "en||" + Link });
                r.Set("glyphRanges", new[] { 0x20, 0x7E, 0xB7, 0xB7, 0x3041, 0x3096, 0x20000, 0x2A6DF });
            });
            StringBuilder file = new StringBuilder();
            for (int i = 0; i < AsoSubParse.MAX_CUES + 500; i++)
            {
                file.Append(i + 1).Append('\n').Append(Stamp(i * 2)).Append(" --> ").Append(Stamp(i * 2 + 1)).Append("\nCue number ").Append(i).Append("\nand its second line\n\n");
            }
            rig.Call("_SetEnabled", true);
            rig.PlayEntry(1, 0);
            yield return rig.Until(() => rig.Sent.Count == 1, "the download");
            rig.Answer(new AsoFakeDownload(Link, file.ToString()));
            int frames = 0;
            float longest = 0f;
            float start = Time.realtimeSinceStartup;
            while (rig.Get<string>("loadedId") == null)
            {
                rig.AssertAlive();
                Assert.Less(frames, 20000);
                frames++;
                yield return null;
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
            }
            Debug.Log("[asoyon] Parsed 5,000 cues in " + frames + " frames, " + (Time.realtimeSinceStartup - start).ToString("F2") + " s, longest frame " + (longest * 1000f).ToString("F1") + " ms");
            Assert.Greater(frames, 20, "one slice per frame");
            Assert.IsNull(rig.Get<string>("raw"), "the file text is released");
            Assert.AreEqual(AsoSubParse.MAX_CUES, rig.Get<int>("count"));
            Assert.AreEqual(AsoSubtitles.NOTICE_CUT, rig.Notice);
            yield return rig.At(4999 * 2 + 0.5f);
            Assert.AreEqual("Cue number 4999\nand its second line", rig.Shown);

            // Characters outside the font: a middle dot each, one for a surrogate pair, and the notice.
            rig.Call("_SetEnabled", false);
            rig.Set("nextDownloadAt", 0f);
            rig.Play(2, 9, "https://example.com/none.mp4");
            rig.Links("ja|-1|" + OtherLink);
            rig.Notify();
            rig.Call("_SetPreferredLanguage", "ja");
            rig.Call("_SetEnabled", true);
            yield return rig.Until(() => rig.Sent.Count == 2, "the download");
            rig.Answer(new AsoFakeDownload(OtherLink, "1\n00:00:01,000 --> 00:00:02,000\n<i>ab 漢の\U00020BB7\U0001F600\u200D!</i>\n"));
            yield return rig.Loaded();
            Assert.AreEqual(AsoSubtitles.NOTICE_GLYPHS, rig.Notice);
            yield return rig.At(1f);
            Assert.AreEqual("<i>ab \u00B7の\U00020BB7\u00B7\u200D!</i>", rig.Shown);
        }

        private static string Stamp(int seconds)
        {
            return (seconds / 3600).ToString("00") + ":" + (seconds / 60 % 60).ToString("00") + ":" + (seconds % 60).ToString("00") + ",000";
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator SettingsAreStoredAndRestored()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return SettingsAreStoredAndRestoredSteps();
        }

        private static IEnumerator SettingsAreStoredAndRestoredSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r => r.Playlist(new[] { "en||island.en.srt", "ja||island.ja.vtt" }));
            rig.PlayEntry(1, 0);

            // The stored values reach the behaviour with the restore event, after the media has started.
            Pref(rig, "_SetBool", AsoPrefs.KEY_SUB_ON, true);
            Pref(rig, "_SetString", AsoPrefs.KEY_SUB_LANG, "ja");
            Pref(rig, "_SetFloat", AsoPrefs.KEY_SUB_SIZE, 1.5f);
            Pref(rig, "_SetFloat", AsoPrefs.KEY_SUB_OFFSET, -0.5f);
            Pref(rig, "_SetBool", AsoPrefs.KEY_SUB_ATTACH, true);
            Pref(rig, "_SetBool", AsoPrefs.KEY_SUB_HIDE_VIEWER, true);
            rig.Set("inVr", true);
            rig.Subtitles.SendCustomEvent("_OnAsoPrefsRestored");
            Assert.IsTrue(rig.Prop<bool>("Enabled"));
            Assert.AreEqual(1, rig.Prop<int>("SelectedTrack"));
            Assert.AreEqual(1.5f, rig.Prop<float>("Size"));
            Assert.AreEqual(84f, rig.Target.fontSize, 1e-3f);
            Assert.AreEqual(-0.5f, rig.Prop<float>("Offset"));
            Assert.IsTrue(rig.Prop<bool>("AttachToView"));
            Assert.IsTrue(rig.Prop<bool>("HideViewerTracks"));
            yield return rig.Loaded();
            yield return rig.At(0.5f);
            Assert.AreEqual(FirstJa, rig.Text);
            Assert.AreEqual("", rig.Shown);

            rig.Call("_SelectTrack", 0);
            rig.Call("_SetSize", 0.75f);
            rig.Call("_SetOffset", 2.5f);
            rig.Call("_SetAttachToView", false);
            rig.Call("_SetHideViewerTracks", false);
            Assert.AreEqual("en", Pref(rig, "_GetString", AsoPrefs.KEY_SUB_LANG, ""));
            Assert.AreEqual(0.75f, Pref(rig, "_GetFloat", AsoPrefs.KEY_SUB_SIZE, 0f));
            Assert.AreEqual(2.5f, Pref(rig, "_GetFloat", AsoPrefs.KEY_SUB_OFFSET, 0f));
            Assert.AreEqual(false, Pref(rig, "_GetBool", AsoPrefs.KEY_SUB_ATTACH, true));
            Assert.AreEqual(false, Pref(rig, "_GetBool", AsoPrefs.KEY_SUB_HIDE_VIEWER, true));
            rig.Call("_SelectTrack", -1);
            Assert.AreEqual(false, Pref(rig, "_GetBool", AsoPrefs.KEY_SUB_ON, true));
            Assert.AreEqual("en", Pref(rig, "_GetString", AsoPrefs.KEY_SUB_LANG, ""), "off is not a language");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator NothingStopsForGoodWhenAnEventIsLost()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return NothingStopsForGoodWhenAnEventIsLostSteps();
        }

        private static IEnumerator NothingStopsForGoodWhenAnEventIsLostSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r => r.Playlist(new[] { "en||island.en.srt" }, new[] { "en||" + Link }));
            rig.Call("_SetEnabled", true);

            // The player is switched off and on in each stage, and the delayed events of the time between are lost.
            rig.PlayEntry(1, 0);
            Assert.IsNotNull(rig.Get<string>("loadingId"), "parsing");
            yield return rig.OffAndOn();
            yield return rig.Loaded();
            yield return rig.At(1f);
            Assert.AreEqual(First, rig.Shown);
            yield return rig.OffAndOn();
            yield return rig.At(3f);
            Assert.AreEqual(Horn, rig.Shown);
            rig.Set("nextDownloadAt", Time.realtimeSinceStartup + 0.3f);
            rig.PlayEntry(2, 1);
            yield return rig.OffAndOn();
            yield return rig.Until(() => rig.Sent.Count == 1, "the download");

            // An event that comes a little early does not end the polling.
            rig.Answer(new AsoFakeDownload(Link, AsoSubtitlesRig.Read("island.en.srt")));
            yield return rig.Loaded();
            yield return rig.At(1f);
            Assert.AreEqual(First, rig.Shown);
            rig.Set("pollDue", rig.Get<float>("pollDue") + 0.03f);
            yield return rig.At(3f);
            yield return rig.At(3.1f);
            Assert.AreEqual(Horn, rig.Shown);

            // A download without an answer is tried once more and then reported, so that it does not hold back the titles.
            rig.Set("nextDownloadAt", 0f);
            rig.PlayEntry(3, 0);
            rig.PlayEntry(4, 1);
            yield return rig.Until(() => rig.Sent.Count == 2, "the download");
            rig.Subtitles.SendCustomEvent("_T_Download");
            Assert.AreEqual(2, rig.Get<int>("loadStage"), "not before its time");
            rig.Set("dueAt", 0f);
            rig.Subtitles.SendCustomEvent("_T_Download");
            Assert.AreEqual(AsoSubtitles.NOTICE_NONE, rig.Notice);
            Assert.AreEqual(1, rig.Get<int>("loadStage"), "it waits for the retry");
            rig.Set("dueAt", 0f);
            rig.Subtitles.SendCustomEvent("_T_Download");
            Assert.AreEqual(3, rig.Sent.Count);
            rig.Set("dueAt", 0f);
            rig.Subtitles.SendCustomEvent("_T_Download");
            Assert.AreEqual(AsoSubtitles.NOTICE_DOWNLOAD, rig.Notice);
            Assert.AreEqual("The subtitle server does not respond", rig.Prop<string>("NoticeText"));
            Assert.IsFalse(rig.Prop<bool>("DownloadPending"));
            rig.AssertAlive();
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ThePickOutlivesARepeatAndLiveIsAnnounced()
        {
            AsoSubtitlesRig.Build();
            yield return new EnterPlayMode();
            yield return ThePickOutlivesARepeatAndLiveIsAnnouncedSteps();
        }

        private static IEnumerator ThePickOutlivesARepeatAndLiveIsAnnouncedSteps()
        {
            AsoSubtitlesRig rig = new AsoSubtitlesRig();
            yield return rig.Begin(r => r.Playlist(new[] { "en|English|island.en.srt", "en|English (CC)|basic.srt" }, new[] { "en|English|island.en.srt" }));
            rig.PlayEntry(1, 0);
            rig.Call("_SelectTrack", 1);
            yield return rig.Loaded();
            rig.PlayEntry(2, 0);
            Assert.AreEqual(1, rig.Prop<int>("SelectedTrack"), "repeat one plays the entry as new media");
            yield return rig.At(1f);
            Assert.AreEqual("Hello, world.", rig.Shown);
            rig.PlayEntry(3, 1);
            Assert.AreEqual(0, rig.Prop<int>("SelectedTrack"), "another entry is chosen by language");

            // A link of a viewer is picked for one media only, also when the next one brings the same link.
            rig.Links("en|7|" + Link);
            rig.Play(4, 5, "https://example.com/x.mp4");
            rig.Call("_SelectTrack", 0);
            Assert.AreEqual("English", rig.Call("TrackName", 0));
            Assert.AreEqual("", rig.Call("TrackName", 1));
            Assert.AreEqual(0, rig.Prop<int>("SelectedTrack"));
            rig.Play(5, 6, "https://example.com/x.mp4");
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"));
            rig.Call("_SelectTrack", 0);
            rig.Links("en|8|" + Link);
            rig.Notify();
            Assert.AreEqual(-1, rig.Prop<int>("SelectedTrack"), "the same link from someone else is another track");

            // Live is often known only after loading. The track list is empty before and after, but the notice is new.
            rig.Links();
            rig.Play(6, 7, "https://example.com/y.mp4");
            int events = rig.Get<int>("trackEvents");
            rig.Notify();
            Assert.AreEqual(events, rig.Get<int>("trackEvents"), "nothing changed");
            rig.Set("simLive", true);
            rig.Notify();
            Assert.AreEqual(AsoSubtitles.NOTICE_LIVE, rig.Notice);
            Assert.AreEqual(events + 1, rig.Get<int>("trackEvents"));
            rig.AssertAlive();
        }

        private static object Pref(AsoSubtitlesRig rig, string method, params object[] args)
        {
            return AsoUdonCall.Call(rig.Prefs, typeof(AsoPrefs), method, args);
        }
    }
}
