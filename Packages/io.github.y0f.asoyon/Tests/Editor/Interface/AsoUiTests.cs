using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Asoyon.Core;
using Asoyon.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Asoyon.Tests
{
    public class AsoUiTests : AsoUiRig
    {
        private static readonly int[] Layouts = { AsoUI.LAYOUT_DESKTOP, AsoUI.LAYOUT_VR, AsoUI.LAYOUT_MOBILE };

        // Requests

        [Test]
        public void ARequestIsPendingUntilItsResult()
        {
            ui._UI_Play();
            Assert.AreEqual("SetPaused(True)", LastCall());
            Assert.IsTrue(Pending(AsoUI.K_PLAY));
            ui.OnAsoRequestResult(twin.player, twin.lastRequest + 5, AsoK.RES_OK);
            Assert.IsTrue(Pending(AsoUI.K_PLAY), "the result of somebody else's request");
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_OK);
            Assert.IsFalse(Pending(AsoUI.K_PLAY));
        }

        [Test]
        public void AnAnswerThatComesBeforeTheIdLeavesNothingPending()
        {
            twin["AsoPlayer.Advance"] = new Func<object[], object>(a =>
            {
                ui.OnAsoRequestResult(twin.player, 91, AsoK.RES_STALE);
                return 91;
            });
            ui._UI_Next();
            Assert.IsFalse(Pending(AsoUI.K_NEXT));
            Assert.AreEqual(Said(AsoStr.UI_RES_STALE), Status());
        }

        [Test]
        public void ARefusalIsSaidAndGoesAway()
        {
            twin["AsoPlayer._StopMedia"] = new Func<object[], object>(a => -1);
            twin["AsoPlayer.LastRefusal"] = AsoK.RES_LOCKED;
            ui._UI_Stop();
            Assert.AreEqual(Said(AsoStr.UI_RES_LOCKED), Status());
            ui._RefusalOver();
            Assert.AreEqual(Said(AsoStr.UI_RES_LOCKED), Status(), "a timer of an older refusal");
            Thread.Sleep(Mathf.CeilToInt(AsoUI.REFUSAL_SECONDS * 1000));
            ui._RefusalOver();
            Assert.AreEqual("Added by Tomo_07", Status());
        }

        [Test]
        public void AFailedSwitchOfTheVideoPlayerIsSaid()
        {
            ui.OnAsoBackendSwitchFailed(twin.player, AsoK.BACKEND_UNITY);
            Assert.AreEqual(Said(AsoStr.UI_RES_SWITCHBACK), Status());
        }

        [Test]
        public void EveryResultCodeHasItsOwnSentence()
        {
            twin["AsoPlayer._StopMedia"] = new Func<object[], object>(a => -1);
            HashSet<string> said = new HashSet<string>();
            for (int result = AsoK.RES_OK + 1; result <= AsoK.RES_BUSY; result++)
            {
                twin["AsoPlayer.LastRefusal"] = result;
                ui._UI_Stop();
                Assert.IsTrue(said.Add(Status()), "result " + result + " says " + Status());
            }
        }

        // The event scheduler counts from the start of a frame and the deadline is taken later in it, so an event can come early.
        [Test]
        public void ATimerThatComesEarlyIsSetAgain()
        {
            twin["AsoPlayer._StopMedia"] = new Func<object[], object>(a => -1);
            twin["AsoPlayer.LastRefusal"] = AsoK.RES_LOCKED;
            Queue(11, 12);
            Draw();
            ui._UI_Stop();
            ui._UI_Clear();
            ui._UI_Speed();
            ui._UI_SpeedPlus();
            foreach (string timer in new[] { nameof(AsoUI._RefusalOver), nameof(AsoUI._ClearOver), nameof(AsoUI._SpeedIdle), nameof(AsoUI._SpeedSend), nameof(AsoUI._SpeedHold) })
            {
                AsoUiDouble.Delayed.Clear();
                typeof(AsoUI).GetMethod(timer).Invoke(ui, null);
                Assert.AreEqual(1, AsoUiDouble.Delayed.Count(d => d.Key == timer), timer);
                Assert.Greater(AsoUiDouble.Delayed.First(d => d.Key == timer).Value, 0f, timer);
            }
        }

        [Test]
        public void APanelThatIsSwitchedOffLetsGoOfEverything()
        {
            ui._UI_FocusMain();
            ui._UI_TipReload();
            ui._UI_SeekDown();
            AsoUiExample.Settle(ui);
            Assert.IsTrue(ui.tip.gameObject.activeSelf);
            ui._LetGo();
            Draw();
            AsoUiExample.Settle(ui);
            Assert.IsFalse(ui._Typing(), "the shortcuts would stay asleep");
            Assert.IsFalse(ui.tip.gameObject.activeSelf);
            ui._UI_SeekUp();
            Assert.IsEmpty(twin.calls);
        }

        [Test]
        public void TheHoverLabelFollowsTheKey()
        {
            ui._UI_TipRepeat();
            Assert.AreEqual(Said(AsoStr.UI_REPEAT), Text(AsoUI.T_TIP));
            twin["AsoPlayer.RepeatMode"] = AsoK.REPEAT_ALL;
            ui.OnAsoRepeatChanged(twin.player, AsoK.REPEAT_ALL, false);
            Assert.AreEqual(Said(AsoStr.UI_REPEAT_ALL), Text(AsoUI.T_TIP));
            ui._UI_TipResync();
            twin["AsoPlayer.FollowsShared"] = false;
            Draw();
            Assert.AreEqual(Said(AsoStr.UI_FOLLOW), Text(AsoUI.T_TIP));
            ui._UI_TipOff();
            AsoUiExample.Settle(ui);
            Assert.IsFalse(ui.tip.gameObject.activeSelf);
        }

        // Transport

        [Test]
        public void PlayFollowsTheSharedStateAndTheLocalOneOfAViewerWhoDoesNot()
        {
            twin["AsoPlayer.IsPaused"] = true;
            ui._UI_Play();
            Assert.AreEqual("SetPaused(False)", LastCall());
            twin["AsoPlayer.FollowsShared"] = false;
            ui._UI_Play();
            Assert.AreEqual("LocalSetPaused(True)", LastCall());
        }

        [Test]
        public void NothingPlaysMeansNothingToPress([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            twin["AsoPlayer.MediaId"] = 0;
            Draw();
            foreach (int k in new[] { AsoUI.K_PLAY, AsoUI.K_PREVIOUS, AsoUI.K_NEXT, AsoUI.K_STOP, AsoUI.K_AB, AsoUI.K_SPEED, AsoUI.K_RESYNC, AsoUI.K_RELOAD }) Assert.IsFalse(Usable(k), "key " + k);
            Assert.IsTrue(Usable(AsoUI.K_SHUFFLE));
            Assert.AreEqual(Said(AsoStr.UI_NOTHING), Text(AsoUI.T_TITLE));
            Assert.AreEqual(Said(AsoStr.UI_STATE_IDLE), Status());
        }

        [Test]
        public void ALiveStreamHasNoTimeControls()
        {
            twin["AsoPlayer.IsLive"] = true;
            Draw();
            foreach (int k in new[] { AsoUI.K_AB, AsoUI.K_SPEED, AsoUI.K_REPEAT, AsoUI.K_SUBTITLES, AsoUI.K_RESYNC }) Assert.IsFalse(Usable(k), "key " + k);
            Assert.IsTrue(Usable(AsoUI.K_PLAY));
            Assert.IsTrue(ui.liveBadge[ui.Slot].activeSelf);
            Assert.IsFalse(ui.seekSlider[ui.Slot].interactable);
            Assert.AreEqual("", Text(AsoUI.T_DURATION));
        }

        [TestCase(AsoK.ACT_PAUSE, AsoUI.K_PLAY)]
        [TestCase(AsoK.ACT_ADVANCE, AsoUI.K_NEXT)]
        [TestCase(AsoK.ACT_ADVANCE, AsoUI.K_PREVIOUS)]
        [TestCase(AsoK.ACT_STOP, AsoUI.K_STOP)]
        [TestCase(AsoK.ACT_REPEAT, AsoUI.K_REPEAT)]
        [TestCase(AsoK.ACT_SHUFFLE, AsoUI.K_SHUFFLE)]
        [TestCase(AsoK.ACT_AB, AsoUI.K_AB)]
        [TestCase(AsoK.ACT_SPEED, AsoUI.K_SPEED)]
        [TestCase(AsoK.ACT_LOCK, AsoUI.K_LOCK)]
        public void AKeyIsOffForAViewerWhoMayNot(int action, int k)
        {
            Assert.IsTrue(Usable(k));
            twin.forbidden.Add(action);
            Draw();
            Assert.IsFalse(Usable(k));
        }

        [Test]
        public void RepeatGoesRoundItsThreeModes()
        {
            List<string> asked = new List<string>();
            foreach (int mode in new[] { AsoK.REPEAT_NONE, AsoK.REPEAT_ALL, AsoK.REPEAT_ONE })
            {
                twin["AsoPlayer.RepeatMode"] = mode;
                ui._UI_Repeat();
                asked.Add(LastCall());
            }
            CollectionAssert.AreEqual(new[] { AsoK.REPEAT_ALL, AsoK.REPEAT_ONE, AsoK.REPEAT_NONE }.Select(m => "SetRepeat(" + m + ")"), asked);
        }

        [Test]
        public void ABTakesTwoPressesInEitherOrderAndAThirdClears()
        {
            twin["AsoPlayer.Position"] = 90f;
            ui._UI_AB();
            Assert.IsEmpty(twin.calls);
            Assert.IsTrue(On(AsoUI.K_AB));
            Assert.IsTrue(ui.seekA[ui.Slot].gameObject.activeSelf);
            Assert.IsFalse(ui.seekB[ui.Slot].gameObject.activeSelf);
            twin["AsoPlayer.Position"] = 40f;
            ui._UI_AB();
            Assert.AreEqual("SetAB(40, 90)", LastCall());
            twin["AsoPlayer.ABStart"] = 40f;
            twin["AsoPlayer.ABEnd"] = 90f;
            ui.OnAsoABChanged(twin.player, 40f, 90f);
            Assert.IsTrue(On(AsoUI.K_AB));
            Assert.IsTrue(ui.seekBracket[ui.Slot].gameObject.activeSelf);
            ui._UI_AB();
            Assert.AreEqual("SetAB(0, 0)", LastCall());
        }

        [Test]
        public void ARangeOfNoLengthIsOverWhenItIsAnswered()
        {
            ui._UI_AB();
            ui._UI_AB();
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_OK);
            Assert.IsFalse(On(AsoUI.K_AB));
        }

        [Test]
        public void AnOpenAPointEndsWithTheMedia()
        {
            ui._UI_AB();
            Assert.IsTrue(On(AsoUI.K_AB));
            Draw();
            Assert.IsFalse(On(AsoUI.K_AB));
        }

        [Test]
        public void SpeedPressesBecomeOneRequest()
        {
            ui._UI_Speed();
            for (int i = 0; i < 5; i++) ui._UI_SpeedPlus();
            ui._UI_SpeedRelease();
            Assert.AreEqual("1.25\u00D7", Text(AsoUI.T_SPEED));
            Assert.IsTrue(Pending(AsoUI.K_SPEED));
            ui._SpeedSend();
            Assert.IsEmpty(twin.calls, "the viewer may still be pressing");
            Thread.Sleep(Mathf.CeilToInt(AsoUI.SPEED_SEND_SECONDS * 1000));
            ui._SpeedSend();
            ui._SpeedSend();
            Assert.AreEqual(1, twin.calls.Count(c => c.StartsWith("SetSpeed(")));
            StringAssert.StartsWith("SetSpeed(1.25", LastCall());
            twin["AsoPlayer.Speed"] = 1.25f;
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_OK);
            ui.OnAsoSpeedChanged(twin.player, 1.25f);
            Assert.IsFalse(Pending(AsoUI.K_SPEED));
        }

        [Test]
        public void SpeedStaysInsideTheRangeOfTheBackend()
        {
            twin["AsoPlayer.SpeedMin"] = 0.9f;
            twin["AsoPlayer.SpeedMax"] = 1.1f;
            ui._UI_Speed();
            for (int i = 0; i < 9; i++) ui._UI_SpeedPlus();
            Assert.AreEqual("1.1\u00D7", Text(AsoUI.T_SPEED));
            Assert.IsFalse(Usable(AsoUI.K_SPEED_PLUS));
            Assert.IsTrue(Usable(AsoUI.K_SPEED_MINUS));
        }

        // Time

        [Test]
        public void ADragSendsOneSeekOnRelease()
        {
            ui._UI_SeekDown();
            foreach (float at in new[] { 0.3f, 0.4f, 0.5f })
            {
                ui.seekSlider[ui.Slot].SetValueWithoutNotify(at);
                ui._UI_SeekMove();
            }
            Assert.IsEmpty(twin.calls);
            Assert.AreEqual("1:40", Text(AsoUI.T_ELAPSED));
            ui._UI_SeekUp();
            CollectionAssert.AreEqual(new[] { "Seek(100)" }, twin.calls);
            ui._UI_SeekUp();
            Assert.AreEqual(1, twin.calls.Count);
        }

        [Test]
        public void TheBarWaitsWhereItWasLetGo([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            Draw();
            Assert.IsFalse(ui.seekDot[ui.Slot].activeSelf);
            ui._UI_SeekDown();
            ui.seekSlider[ui.Slot].SetValueWithoutNotify(0.5f);
            ui._UI_SeekUp();
            AsoUiExample.Settle(ui);
            Assert.IsTrue(ui.seekDot[ui.Slot].activeSelf);
            Assert.IsFalse(Pending(AsoUI.K_PLAY));
            Assert.AreEqual(0.5f, ui.seekSlider[ui.Slot].value);
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_LOCKED);
            AsoUiExample.Settle(ui);
            Assert.IsFalse(ui.seekDot[ui.Slot].activeSelf);
            Assert.AreEqual(65f / 200f, ui.seekSlider[ui.Slot].value, 0.0001f);
        }

        [Test]
        public void AViewerWhoMayNotSeekCannotDragButOneWhoDoesNotFollowCan()
        {
            twin.forbidden.Add(AsoK.ACT_SEEK);
            Draw();
            Assert.IsFalse(ui.seekHandle[ui.Slot].activeSelf);
            ui._UI_SeekDown();
            ui._UI_SeekUp();
            Assert.IsEmpty(twin.calls);
            twin["AsoPlayer.FollowsShared"] = false;
            Draw();
            ui._UI_SeekDown();
            ui.seekSlider[ui.Slot].SetValueWithoutNotify(0.25f);
            ui._UI_SeekUp();
            Assert.AreEqual("LocalSeek(50)", LastCall());
        }

        [TestCase(65f, 200f, "1:05", "3:20")]
        [TestCase(65f, 7300f, "0:01:05", "2:01:40")]
        [TestCase(-3f, 200f, "0:00", "3:20")]
        [TestCase(4000f, 0f, "1:06:40", "")]
        [TestCase(5f, 3000000f, "0:00:05", "596:31:23")]
        public void TheTimeHasHoursWhenTheVideoHas(float at, float length, string elapsed, string duration)
        {
            twin["AsoPlayer.Position"] = at;
            twin["AsoPlayer.Duration"] = length;
            Draw();
            Assert.AreEqual(elapsed, Text(AsoUI.T_ELAPSED));
            Assert.AreEqual(duration, Text(AsoUI.T_DURATION));
        }

        [Test]
        public void TheTimeMovesOnlyWhileItPlays()
        {
            twin["AsoPlayer.Position"] = 80f;
            ui._Tick();
            Assert.AreEqual("1:20", ui.texts[AsoUI.T_ELAPSED].text);
            twin["AsoPlayer.LocalState"] = AsoK.L_LOADING;
            twin["AsoPlayer.Position"] = 95f;
            ui._Tick();
            Assert.AreEqual("1:20", ui.texts[AsoUI.T_ELAPSED].text);
        }

        [Test]
        public void BufferingIsSaidWithoutACallback()
        {
            twin["AsoPlayer.IsBuffering"] = true;
            ui._Tick();
            Assert.AreEqual(Said(AsoStr.UI_STATE_BUFFERING), Status());
            twin["AsoPlayer.IsBuffering"] = false;
            ui._Tick();
            Assert.AreEqual("Added by Tomo_07", Status());
        }

        // Status line

        private static IEnumerable<TestCaseData> States()
        {
            TestCaseData Case(string name, string expected, params object[] values) => new TestCaseData(expected, values).SetName("TheStatusSays_" + name);
            yield return Case("Credits", "Added by Tomo_07");
            yield return Case("Loading", "Loading", "LocalState", AsoK.L_LOADING);
            yield return Case("Untrusted", "May need Allow Untrusted URLs", "LocalState", AsoK.L_LOADING, "NeedsUntrustedUrls", true);
            yield return Case("Hold", "Waiting for the others", "LocalState", AsoK.L_HOLD);
            yield return Case("Buffering", "Buffering", "IsBuffering", true);
            yield return Case("Paused", "Paused", "IsPaused", true, "LocalState", AsoK.L_HOLD);
            yield return Case("Alone", "You are not following the others", "FollowsShared", false);
            yield return Case("RateLimited", "Rate limited, retrying in 6 s", "LocalState", AsoK.L_RETRY_WAIT, "LocalFailClass", AsoK.FAIL_RATE_LIMITED, "RetrySeconds", 5.2f);
            yield return Case("RetryWaitsForASlot", "Rate limited, retrying in 5 s", "LocalState", AsoK.L_WAIT_SLOT, "LocalFailClass", AsoK.FAIL_RATE_LIMITED, "RetrySeconds", 4.6f);
            yield return Case("SecondAttempt", "Loading", "LocalState", AsoK.L_LOADING, "LocalFailClass", AsoK.FAIL_TIMEOUT);
            yield return Case("Blocked", "This host needs Allow Untrusted URLs", "LocalState", AsoK.L_STOPPED, "LocalFailClass", AsoK.FAIL_BLOCKED);
            yield return Case("Offline", "Stream offline. Press Reload when it is back.", "LocalState", AsoK.L_STOPPED, "LocalFailClass", AsoK.FAIL_STREAM_OFFLINE);
            yield return Case("FailureBeforeNotFollowing", "This host needs Allow Untrusted URLs", "LocalState", AsoK.L_STOPPED, "LocalFailClass", AsoK.FAIL_BLOCKED, "FollowsShared", false);
        }

        [TestCaseSource(nameof(States))]
        public void TheStatusLine(string expected, object[] values)
        {
            for (int i = 0; i < values.Length; i += 2) twin["AsoPlayer." + values[i]] = values[i + 1];
            Draw();
            Assert.AreEqual(expected, Status());
        }

        [Test]
        public void EveryFailureHasItsOwnSentence()
        {
            twin["AsoPlayer.LocalState"] = AsoK.L_STOPPED;
            HashSet<string> said = new HashSet<string>();
            for (int fail = AsoK.FAIL_NONE + 1; fail < AsoK.FAIL_STREAM_END; fail++)
            {
                if (fail == AsoK.FAIL_RATE_LIMITED) continue;
                twin["AsoPlayer.LocalFailClass"] = fail;
                Draw();
                Assert.IsTrue(said.Add(Status()), "failure " + fail + " says " + Status());
            }
        }

        [Test]
        public void ANameCannotOpenATag()
        {
            AsoUiDouble.Join(9, "<size=900>Big");
            twin["AsoPlayer.AddedBy"] = 9;
            Draw();
            Assert.AreEqual("Added by \uFF1Csize=900>Big", Status());
            foreach (AsoUIRow row in ui.poolRows)
            {
                Assert.IsFalse(row.title.richText, "a title");
                Assert.IsFalse(row.sub.richText, "who added it");
            }
            foreach (int layout in Layouts) Assert.IsFalse(ui.texts[layout * AsoUI.T_COUNT + AsoUI.T_TITLE].richText);
        }

        [Test]
        public void AVideoWithoutATitleShowsItsAddress()
        {
            twin["AsoPlayer.Title"] = "";
            twin["AsoPlayer.UrlMain"] = new VRC.SDKBase.VRCUrl("https://clips.example/ferry.mp4");
            Draw();
            Assert.AreEqual("clips.example/ferry.mp4", Text(AsoUI.T_TITLE));
        }

        // Volume

        [Test]
        public void TheVolumeSliderUnmutes()
        {
            twin.audioOut.Volume = 0.6f;
            ui._UI_Mute();
            Assert.IsTrue(twin.audioOut.Muted);
            Assert.AreEqual("0", Text(AsoUI.T_VOLUME));
            ui.volumeSlider[ui.Slot].SetValueWithoutNotify(0.35f);
            ui._UI_VolumeMove();
            Assert.IsFalse(twin.audioOut.Muted);
            Assert.AreEqual("35", Text(AsoUI.T_VOLUME));
        }

        [Test]
        public void TheVolumeLeavesTheRestOfThePanelAlone()
        {
            AsoUIRow row = ui.poolRows[0];
            Queue(11);
            ui._ShowPage(AsoUI.PG_QUEUE);
            AsoUiExample.Settle(ui);
            row = Rows(AsoUI.POOL_LIST)[0];
            row.title.text = "untouched";
            ui.texts[AsoUI.T_TITLE].text = "untouched";
            ui.volumeSlider[ui.Slot].SetValueWithoutNotify(0.35f);
            ui._UI_VolumeMove();
            ui.OnAsoVolumeChanged(twin.player, 0.35f, false);
            Assert.AreEqual("35", Text(AsoUI.T_VOLUME));
            Assert.AreEqual("untouched", ui.texts[AsoUI.T_TITLE].text);
            Assert.AreEqual("untouched", row.title.text);
        }

        // Queue

        [Test]
        public void ASelectedEntryShowsItsActionsUntilItLeavesTheQueue()
        {
            ui._ShowPage(AsoUI.PG_QUEUE);
            twin["AsoQueueStore.PlayingId"] = 11;
            Queue(11, 12, 13, 14);
            Draw();
            ui._PressRow(AsoUI.ROW_QUEUE, 0);
            Assert.AreEqual(0, ui.SelectedEntry, "what plays has no actions");
            ui._PressRow(AsoUI.ROW_QUEUE, 2);
            Assert.AreEqual(13, ui.SelectedEntry);
            Assert.IsTrue(Usable(AsoUI.K_ROW_PLAY));
            Assert.IsTrue(ui.stripRow[ui.Slot].activeSelf);
            Queue(11, 13);
            ui.OnAsoQueueChanged(twin.player);
            Assert.IsFalse(Usable(AsoUI.K_ROW_UP), "it is first in line");
            Assert.AreEqual(13, ui.SelectedEntry, "it moved, it did not leave");
            Queue(11, 14);
            ui.OnAsoQueueChanged(twin.player);
            AsoUiExample.Settle(ui);
            Assert.AreEqual(0, ui.SelectedEntry);
            Assert.IsTrue(ui.stripRest[ui.Slot].activeSelf);
        }

        [Test]
        public void WhatPlaysStandsAboveTheQueue([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(AsoUI.PG_QUEUE);
            twin["AsoQueueStore.PlayingId"] = 11;
            twin["AsoPlayer.Title"] = "Shared title";
            twin.Tracks(new KeyValuePair<string, int>("Japanese", Other));
            twin["AsoPlayer.SubtitleLangAt"] = AsoUiDouble.Answer<int>(i => "ja");
            Queue(11, 12, 13);
            Draw();
            AsoUIRow[] rows = Rows(AsoUI.POOL_LIST);
            CollectionAssert.AreEqual(new[] { "Shared title", "Entry 12", "Entry 13" }, rows.Select(r => r.title.text));
            CollectionAssert.AreEqual(new[] { "", "1", "2" }, rows.Select(r => r.leadText.text));
            Assert.AreEqual(Said(AsoStr.UI_NOWPLAYING), rows[0].sub.text);
            Assert.AreEqual(ui.palette[AsoUI.PAL_NOWTEXT], rows[0].sub.color);
            Assert.AreEqual(ui.palette[AsoUI.PAL_NOW], rows[0].fill.color);
            Assert.IsTrue(rows[0].bar.enabled);
            Assert.IsTrue(rows[0].leadIcon.gameObject.activeSelf);
            Assert.AreEqual(ui.palette[AsoUI.PAL_ACCENT], rows[0].leadIcon.color);
            Assert.AreEqual("JA", rows[0].tagText.text);
            Assert.AreEqual(ui.palette[AsoUI.PAL_PANEL], rows[0].tagFill.color);
            Assert.IsFalse(rows[1].bar.enabled);
            Assert.AreEqual("3", Text(AsoUI.T_QUEUE_COUNT));
            twin["AsoPlayer.IsLive"] = true;
            ui.OnAsoLiveChanged(twin.player, true);
            Assert.AreEqual(Said(AsoStr.UI_LIVE), Rows(AsoUI.POOL_LIST)[0].tagText.text);
            twin["AsoQueueStore.PlayingId"] = 0;
            Queue(12, 13);
            ui.OnAsoStop(twin.player);
            CollectionAssert.AreEqual(new[] { "Entry 12", "Entry 13" }, Rows(AsoUI.POOL_LIST).Select(r => r.title.text));
            Assert.AreEqual("2", Text(AsoUI.T_QUEUE_COUNT));
        }

        [Test]
        public void RowActionsReachTheirEntryBelowWhatPlays([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(AsoUI.PG_QUEUE);
            twin["AsoQueueStore.PlayingId"] = 11;
            Queue(11, 12, 13, 14);
            Draw();
            ui._PressRow(AsoUI.ROW_QUEUE, 1);
            Assert.IsFalse(Usable(AsoUI.K_ROW_UP));
            ui._UI_RowDown();
            Assert.AreEqual("QueueMove(12, 14)", LastCall());
            ui._PressRow(AsoUI.ROW_QUEUE, 2);
            ui._UI_RowUp();
            Assert.AreEqual("QueueMove(13, 12)", LastCall());
            ui._PressRow(AsoUI.ROW_QUEUE, 3);
            Assert.IsFalse(Usable(AsoUI.K_ROW_DOWN));
            ui._UI_RowRemove();
            Assert.AreEqual("QueueRemove(14)", LastCall());
            ui._UI_RowPlay();
            Assert.AreEqual("PlayEntry(14)", LastCall());
            ui._PressRow(AsoUI.ROW_QUEUE, 0);
            Assert.AreEqual(0, ui.SelectedEntry);
            ui._PressRow(AsoUI.ROW_QUEUE, 2);
            twin["AsoQueueStore.PlayingId"] = 12;
            Queue(12, 13, 14);
            Draw();
            Assert.AreEqual(13, ui.SelectedEntry, "the row moved up, the entry stays selected");
            Assert.IsTrue(Rows(AsoUI.POOL_LIST)[1].leadText.text == "1");
        }

        [Test]
        public void ClearHasNothingToDoWhileOnlyTheCurrentEntryIsThere()
        {
            ui._ShowPage(AsoUI.PG_QUEUE);
            twin["AsoQueueStore.PlayingId"] = 11;
            Queue(11);
            Draw();
            Assert.IsFalse(Usable(AsoUI.K_CLEAR));
            Assert.AreEqual("1", Text(AsoUI.T_QUEUE_COUNT));
        }

        [Test]
        public void MovingNamesTheEntryItGoesBefore()
        {
            ui._ShowPage(AsoUI.PG_QUEUE);
            Queue(11, 12, 13, 14);
            Draw();
            ui._PressRow(AsoUI.ROW_QUEUE, 1);
            ui._UI_RowUp();
            Assert.AreEqual("QueueMove(12, 11)", LastCall());
            ui._UI_RowDown();
            Assert.AreEqual("QueueMove(12, 14)", LastCall());
            ui._PressRow(AsoUI.ROW_QUEUE, 2);
            ui._UI_RowDown();
            Assert.AreEqual("QueueMove(13, 0)", LastCall(), "0 is the end");
            ui._PressRow(AsoUI.ROW_QUEUE, 3);
            Assert.IsFalse(Usable(AsoUI.K_ROW_DOWN));
        }

        [Test]
        public void AViewerMayRemoveOnlyAnOwnEntry()
        {
            twin.forbidden.Add(AsoK.ACT_QUEUE_REMOVE);
            ui._ShowPage(AsoUI.PG_QUEUE);
            Queue(11, 12);
            Draw();
            ui._PressRow(AsoUI.ROW_QUEUE, 1);
            Assert.IsFalse(Usable(AsoUI.K_ROW_REMOVE));
            ui._PressRow(AsoUI.ROW_QUEUE, 0);
            Assert.IsTrue(Usable(AsoUI.K_ROW_REMOVE));
            ui._UI_RowRemove();
            Assert.AreEqual("QueueRemove(11)", LastCall());
        }

        [Test]
        public void ClearAsksOnce([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(AsoUI.PG_QUEUE);
            twin["AsoQueueStore.PlayingId"] = 11;
            Queue(11, 12, 13);
            Draw();
            ui._UI_Clear();
            AsoUiExample.Settle(ui);
            Assert.IsEmpty(twin.calls);
            Assert.AreEqual("Clear 2 entries?", ui.keyLabel[ui.Slot * AsoUI.K_COUNT + AsoUI.K_CLEAR].text);
            ui._UI_Clear();
            Assert.AreEqual("_QueueClear()", LastCall());
            AsoUiExample.Settle(ui);
            Assert.AreEqual("Clear", ui.keyLabel[ui.Slot * AsoUI.K_COUNT + AsoUI.K_CLEAR].text);
            Assert.IsTrue(ui.keyIcon[ui.Slot * AsoUI.K_COUNT + AsoUI.K_CLEAR].gameObject.activeSelf);
        }

        [Test]
        public void OnlyVisibleRowsExistAndScrollingShowsTheRest([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(AsoUI.PG_QUEUE);
            Queue(Enumerable.Range(1, 100).ToArray());
            Draw();
            int pool = layout * 2 + AsoUI.POOL_LIST;
            int visible = ui.poolVisible[pool];
            AsoUIRow[] rows = Rows(AsoUI.POOL_LIST);
            Assert.LessOrEqual(rows.Length, visible + 1);
            Assert.AreEqual("Entry 1", rows[0].title.text);
            Assert.IsTrue(ui.poolThumb[pool].gameObject.activeSelf);
            foreach (int first in new[] { 1, 2, 40, 100 - visible })
            {
                ui.poolScroll[pool].content.anchoredPosition = new Vector2(0, first * ui.poolPitch[pool]);
                ui._UI_ScrollList();
                CollectionAssert.AreEqual(Enumerable.Range(first + 1, visible).Select(i => "Entry " + i), Rows(AsoUI.POOL_LIST).Take(visible).Select(r => r.title.text), "from " + first);
            }
            Queue(1, 2);
            ui.OnAsoQueueChanged(twin.player);
            CollectionAssert.AreEqual(new[] { "Entry 1", "Entry 2" }, Rows(AsoUI.POOL_LIST).Select(r => r.title.text));
            Assert.IsFalse(ui.poolThumb[pool].gameObject.activeSelf);
        }

        [Test]
        public void APlaylistOpensAndPlaysTheChosenTrack()
        {
            twin.Lists(new AsoUiDouble.List { name = "One", count = 3 }, new AsoUiDouble.List { name = "Two", count = 5 });
            ui._ShowPage(AsoUI.PG_PLAYLISTS);
            ui._PressRow(AsoUI.ROW_PLAYLIST, 1);
            Assert.AreEqual(AsoUI.PG_PLAYLIST, ui.Page);
            Assert.AreEqual("Two", Text(AsoUI.T_LIST_NAME));
            Assert.AreEqual("5 tracks", Text(AsoUI.T_LIST_COUNT));
            Assert.IsFalse(Usable(AsoUI.K_TRACK_PLAY));
            ui._PressRow(AsoUI.ROW_TRACK, 3);
            Assert.IsTrue(Usable(AsoUI.K_TRACK_PLAY));
            ui._UI_TrackPlay();
            Assert.AreEqual("PlayTrack(1, 3)", LastCall());
            ui._UI_Back();
            Assert.AreEqual(AsoUI.PG_PLAYLISTS, ui.Page);
        }

        [Test]
        public void TheTrackThatPlaysSaysSo()
        {
            twin.Lists(new AsoUiDouble.List { name = "One", count = 3 });
            twin["AsoPlayer.ListIndex"] = 0;
            twin["AsoPlayer.TrackIndex"] = 1;
            ui._ShowPage(AsoUI.PG_PLAYLISTS);
            ui._PressRow(AsoUI.ROW_PLAYLIST, 0);
            AsoUIRow[] rows = Rows(AsoUI.POOL_LIST);
            CollectionAssert.AreEqual(new[] { false, true, false }, rows.Select(r => r.sub.gameObject.activeSelf && r.sub.text == Said(AsoStr.UI_NOWPLAYING)));
            Assert.AreEqual(ui.palette[AsoUI.PAL_NOWTEXT], rows[1].sub.color);
            Assert.AreEqual(15f, rows[1].sub.fontSize);
        }

        [Test]
        public void HistoryPlaysAnEntryAgain()
        {
            twin.History(new AsoUiDouble.Entry { id = 31, title = "First" }, new AsoUiDouble.Entry { id = 32, title = "Second", flags = AsoK.EF_FAILED });
            ui._ShowPage(AsoUI.PG_HISTORY);
            Assert.IsFalse(Usable(AsoUI.K_HISTORY_PLAY));
            ui._PressRow(AsoUI.ROW_HISTORY, 1);
            Assert.IsTrue(Usable(AsoUI.K_HISTORY_PLAY));
            Assert.AreEqual(Said(AsoStr.UI_FAILED), Rows(AsoUI.POOL_LIST)[1].tagText.text);
            ui._UI_HistoryPlay();
            Assert.AreEqual("PlayEntry(32)", LastCall());
        }

        [Test]
        public void ARowWithoutAnIdIsNotSelectedByItself()
        {
            twin.History(new AsoUiDouble.Entry { id = 0, title = "First" }, new AsoUiDouble.Entry { id = 32, title = "Second" });
            ui._ShowPage(AsoUI.PG_HISTORY);
            Assert.AreEqual(0f, Rows(AsoUI.POOL_LIST)[0].fill.color.a);
        }

        // Links

        [Test]
        public void TheDesktopLinkKeysSleepWithoutALinkOnEveryListPage([Values(AsoUI.PG_QUEUE, AsoUI.PG_PLAYLISTS, AsoUI.PG_HISTORY, AsoUI.PG_PLAYLIST)] int page)
        {
            twin.Lists(new AsoUiDouble.List { name = "One", count = 3 });
            ui._ShowPage(page);
            Assert.IsFalse(Usable(AsoUI.K_LINK_PLAY));
            Assert.IsFalse(Usable(AsoUI.K_LINK_ADD));
            Type(AsoUI.F_MAIN, "https://clips.example/a.mp4");
            Assert.IsTrue(Usable(AsoUI.K_LINK_PLAY));
            Assert.IsTrue(Usable(AsoUI.K_LINK_ADD));
        }

        [Test]
        public void AnAcceptedLinkEmptiesTheFieldsAndARefusedOneStays([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(layout == AsoUI.LAYOUT_DESKTOP ? AsoUI.PG_QUEUE : AsoUI.PG_ADD_LINK);
            Type(AsoUI.F_MAIN, "https://clips.example/a.mp4");
            Type(AsoUI.F_ALTERNATE, "https://clips.example/b.mp4");
            ui._UI_LinkLive();
            ui._UI_LinkAdd();
            Assert.AreEqual("Enqueue(https://clips.example/a.mp4, https://clips.example/b.mp4, , " + AsoK.EF_LIVE + ")", LastCall());
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_FILTER);
            Assert.AreEqual("<font-weight=600>" + Said(AsoStr.UI_RES_FILTER), Text(AsoUI.T_LINK_ERROR));
            Assert.IsFalse(Usable(AsoUI.K_LINK_ADD));
            Type(AsoUI.F_MAIN, "https://clips.example/c.mp4");
            Assert.IsTrue(Usable(AsoUI.K_LINK_ADD));
            ui._UI_LinkPlay();
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_OK);
            Assert.AreEqual("", ui.field[ui.Slot * AsoUI.F_COUNT + AsoUI.F_MAIN].GetUrl().Get());
            Assert.AreEqual("", ui.field[ui.Slot * AsoUI.F_COUNT + AsoUI.F_ALTERNATE].GetUrl().Get());
            Assert.AreEqual(AsoUI.PG_QUEUE, ui.Page);
        }

        [Test]
        public void ALinkIsSentOnceHoweverOftenTheKeyIsPressed()
        {
            ui._ShowPage(AsoUI.PG_QUEUE);
            Type(AsoUI.F_MAIN, "https://clips.example/a.mp4");
            ui._UI_LinkAdd();
            ui._UI_LinkAdd();
            ui._UI_LinkPlay();
            Assert.AreEqual(1, twin.calls.Count);
            Type(AsoUI.F_MAIN, "https://clips.example/b.mp4");
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_OK);
            Assert.AreEqual("https://clips.example/b.mp4", ui.field[ui.Slot * AsoUI.F_COUNT + AsoUI.F_MAIN].GetUrl().Get(), "a link typed since");
            ui._ShowPage(AsoUI.PG_ADD_SUBTITLE);
            Type(AsoUI.F_SUBTITLE, "https://clips.example/a.srt");
            ui._UI_SubAdd();
            ui._UI_SubAdd();
            Assert.AreEqual(2, twin.calls.Count);
        }

        [Test]
        public void ARefusedLinkIsSaidInTheStatusLineWhenItsPageIsGone([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(layout == AsoUI.LAYOUT_DESKTOP ? AsoUI.PG_QUEUE : AsoUI.PG_ADD_LINK);
            Type(AsoUI.F_MAIN, "https://clips.example/a.mp4");
            ui._UI_LinkAdd();
            ui._ShowPage(AsoUI.PG_GENERAL);
            ui.OnAsoRequestResult(twin.player, twin.lastRequest, AsoK.RES_FILTER);
            Assert.AreEqual(Said(AsoStr.UI_RES_FILTER), Status());
        }

        [Test]
        public void TheKeyboardBelongsToALinkField()
        {
            Assert.IsFalse(ui._Typing());
            ui._UI_FocusMain();
            Assert.IsTrue(ui._Typing());
            ui._UI_Blur();
            Assert.IsFalse(ui._Typing());
        }

        // Subtitles

        [Test]
        public void APlayerWithoutSubtitlesHasNothingToSetThere([ValueSource(nameof(Layouts))] int layout)
        {
            twin.player.subtitles = null;
            ui._Activate(layout);
            ui._ShowPage(layout == AsoUI.LAYOUT_VR ? AsoUI.PG_SUBTITLES : AsoUI.PG_GENERAL);
            foreach (int w in new[] { AsoUI.W_SUBTITLES, AsoUI.W_ATTACH, AsoUI.W_HIDE_VIEWER })
            {
                AsoUiExample.Settle(ui);
                UnityEngine.UI.Button button = ui.switchButton[ui.Slot * AsoUI.W_COUNT + w];
                if (button != null) Assert.IsFalse(button.interactable, "switch " + w);
            }
            foreach (int s in new[] { AsoUI.S_SUB_SIZE, AsoUI.S_SUB_OFFSET }) Assert.IsFalse(Usable(AsoUI.K_STEP + 2 * s) || Usable(AsoUI.K_STEP + 2 * s + 1), "stepper " + s);
            Assert.IsFalse(Usable(AsoUI.K_SUB_ROW));
            Assert.DoesNotThrow(() =>
            {
                ui._UI_SubtitleKey();
                ui._UI_Attach();
                ui._UI_HideViewer();
                ui._UI_SubSizePlus();
                ui._UI_SubOffsetPlus();
                ui._ShowPage(AsoUI.PG_TRACKS);
                ui._PressRow(AsoUI.ROW_SUBTITLE, 0);
                AsoUiExample.Settle(ui);
            });
        }

        [Test]
        public void SubtitlesFollowTheViewOnlyInAHeadset([Values] bool vr)
        {
            inVr = vr;
            ui._Activate(AsoUI.LAYOUT_VR);
            ui._ShowPage(AsoUI.PG_SUBTITLES);
            Draw();
            UnityEngine.UI.Button attach = ui.switchButton[ui.Slot * AsoUI.W_COUNT + AsoUI.W_ATTACH];
            Assert.AreEqual(vr, attach.interactable);
            twin.calls.Clear();
            ui._UI_Attach();
            Assert.AreEqual(vr ? 1 : 0, twin.calls.Count);
        }

        [Test]
        public void TheSubtitleKeyOpensTheTracksWhenNoneIsInTheLanguageOfTheViewer([ValueSource(nameof(Layouts))] int layout, [Values(-1, 0)] int track)
        {
            ui._Activate(layout);
            twin.Tracks(new KeyValuePair<string, int>("Fran\u00E7ais", 0));
            twin["AsoSubtitles.Enabled"] = true;
            twin["AsoSubtitles.SelectedTrack"] = track;
            Draw();
            Assert.AreEqual(track >= 0, On(AsoUI.K_SUBTITLES));
            Assert.IsTrue(Usable(AsoUI.K_SUBTITLES));
            ui._UI_SubtitleKey();
            AsoUiExample.Settle(ui);
            Assert.AreEqual(track < 0, ui.Page == AsoUI.PG_TRACKS);
            CollectionAssert.AreEqual(track < 0 ? new string[0] : new[] { "_SetEnabled(False)" }, twin.calls, "what is on stays on");
        }

        [Test]
        public void TheTrackRowTellsNoneInYourLanguageFromOff([ValueSource(nameof(Layouts))] int layout)
        {
            ui._Activate(layout);
            ui._ShowPage(AsoUI.PG_PICTURE);
            twin.Tracks(new KeyValuePair<string, int>("Fran\u00E7ais", 0));
            twin["AsoSubtitles.Enabled"] = true;
            twin["AsoSubtitles.SelectedTrack"] = -1;
            Draw();
            Assert.AreEqual("None in your language", Text(AsoUI.T_TRACK));
            Assert.AreEqual(ui.palette[AsoUI.PAL_SOFT], ui.texts[ui.Slot * AsoUI.T_COUNT + AsoUI.T_TRACK].color);
            ui._ShowPage(AsoUI.PG_TRACKS);
            Assert.IsFalse(Rows(AsoUI.POOL_PICK).Any(r => r.leadIcon.gameObject.activeSelf), "nothing is chosen");
            twin["AsoSubtitles.Enabled"] = false;
            Draw();
            Assert.IsTrue(Rows(AsoUI.POOL_PICK)[0].leadIcon.gameObject.activeSelf);
            ui._ShowPage(AsoUI.PG_PICTURE);
            Assert.AreEqual("Off", Text(AsoUI.T_TRACK));
        }

        [Test]
        public void TheSubtitleSwitchTurnsOffWhatFitsNoTrack()
        {
            twin.Tracks(new KeyValuePair<string, int>("Fran\u00E7ais", 0));
            twin["AsoSubtitles.Enabled"] = true;
            twin["AsoSubtitles.SelectedTrack"] = -1;
            ui._ShowPage(AsoUI.PG_PICTURE);
            ui._UI_Subtitles();
            Assert.AreEqual("_SetEnabled(False)", LastCall());
        }

        [Test]
        public void TheRemoteOpensTheTracksOnItsPanel()
        {
            AsoUI hand = Panel(AsoUiBuilder.RemotePath);
            hand.panel = ui;
            hand._Activate(AsoUI.LAYOUT_VR);
            twin.Tracks(new KeyValuePair<string, int>("Fran\u00E7ais", 0));
            twin["AsoSubtitles.Enabled"] = true;
            twin["AsoSubtitles.SelectedTrack"] = -1;
            hand._UI_SubtitleKey();
            AsoUiExample.Settle(ui);
            Assert.AreEqual(AsoUI.PG_TRACKS, ui.Page);
        }

        [Test]
        public void ATitleThisViewerFetchedIsShownUntilTheSharedOneIsThere()
        {
            twin["AsoPlayer.Title"] = "";
            twin["AsoPlayer.UrlMain"] = new VRC.SDKBase.VRCUrl("https://example.com/film.mp4");
            Draw();
            Assert.AreEqual("example.com/film.mp4", Text(AsoUI.T_TITLE));
            twin["AsoTitles.LocalTitle"] = "Fetched";
            Draw();
            Assert.AreEqual("Fetched", Text(AsoUI.T_TITLE));
            twin["AsoPlayer.Title"] = "Shared";
            Draw();
            Assert.AreEqual("Shared", Text(AsoUI.T_TITLE));
        }

        [Test]
        public void TheSubtitlePageKnowsItsLanguageFromTheFirstLook()
        {
            ui._ShowPage(AsoUI.PG_ADD_SUBTITLE);
            Assert.AreEqual("English", Text(AsoUI.T_STEP + AsoUI.S_SUB_LANGUAGE));
        }

        [Test]
        public void ASubtitleLinkSaysWhoCanLoadIt()
        {
            twin.player.cfgTrustedHosts = new[] { "*.githubusercontent.com" };
            ui._ShowPage(AsoUI.PG_ADD_SUBTITLE);
            Assert.IsFalse(Usable(AsoUI.K_SUB_ADD));
            Type(AsoUI.F_SUBTITLE, "https://gist.githubusercontent.com/a.srt");
            Assert.AreEqual(Said(AsoStr.UI_SUB_TRUSTED), Text(AsoUI.T_SUB_NOTICE));
            Type(AsoUI.F_SUBTITLE, "https://files.example/a.srt");
            Assert.AreEqual(Said(AsoStr.UI_SUB_UNTRUSTED), Text(AsoUI.T_SUB_NOTICE));
            ui._UI_SubAdd();
            Assert.AreEqual("AddSubtitleUrl(https://files.example/a.srt, en)", LastCall());
            twin["AsoPlayer.SubtitleUrlCount"] = AsoK.SUB_URL_MAX;
            ui.OnAsoSubtitleTracksChanged(twin.player);
            Assert.IsFalse(Usable(AsoUI.K_SUB_ADD));
            Assert.AreEqual(Said(AsoStr.UI_SUB_FULL), Text(AsoUI.T_SUB_NOTICE));
        }

        [Test]
        public void ATrackIsChosenAndAnOwnLinkRemoved()
        {
            twin.forbidden.Add(AsoK.ACT_SUBTITLE);
            twin.Tracks(new KeyValuePair<string, int>("Japanese", 0), new KeyValuePair<string, int>("English", Other), new KeyValuePair<string, int>("Korean", Me));
            ui._ShowPage(AsoUI.PG_TRACKS);
            CollectionAssert.AreEqual(new[] { "Off", "Japanese", "English", "Korean" }, Rows(AsoUI.POOL_PICK).Select(r => r.title.text));
            ui._PressRow(AsoUI.ROW_SUBTITLE, 0);
            Assert.AreEqual("_SelectTrack(-1)", LastCall());
            twin["AsoSubtitles.SelectedTrack"] = 1;
            Draw();
            Assert.IsFalse(Usable(AsoUI.K_SUB_REMOVE), "somebody else's link");
            twin["AsoSubtitles.SelectedTrack"] = 2;
            Draw();
            Assert.IsTrue(Usable(AsoUI.K_SUB_REMOVE));
            ui._UI_SubRemove();
            Assert.AreEqual("RemoveSubtitleUrl(1)", LastCall());
        }

        // Settings

        [Test]
        public void TheViewerSettingsAskForOneStep()
        {
            ui._ShowPage(AsoUI.PG_GENERAL);
            twin["AsoPlayer.LocalMaxResolution"] = 1080;
            ui._UI_ResolutionPlus();
            Assert.AreEqual("SetLocalVariant(1440, False)", LastCall());
            ui._UI_ResolutionMinus();
            Assert.AreEqual("SetLocalVariant(720, False)", LastCall());
            ui._UI_Latency();
            Assert.AreEqual("SetLocalVariant(1080, True)", LastCall());
            ui._UI_BackendPlus();
            Assert.AreEqual("SetLocalBackend(1)", LastCall());
            ui._UI_UrlPlus();
            Assert.AreEqual("SetUrlChoice(1)", LastCall());
            ui._UI_OffsetMinus();
            Assert.AreEqual("SetUserOffset(-0.05)", LastCall());
            ui._UI_SubSizePlus();
            Assert.AreEqual("_SetSize(1.25)", LastCall());
            ui._UI_SubOffsetPlus();
            Assert.AreEqual("_SetOffset(0.1)", LastCall());
            ui._UI_Follow();
            Assert.AreEqual("SetFollowShared(False)", LastCall());
        }

        [Test]
        public void ASettingIsOffAtItsLimitAndBrightnessNeverReachesBlack()
        {
            ui._ShowPage(AsoUI.PG_GENERAL);
            Assert.IsFalse(Usable(AsoUI.K_STEP + 2 * AsoUI.S_BRIGHTNESS + 1));
            for (int i = 0; i < 20; i++) ui._UI_BrightnessMinus();
            Assert.AreEqual(0.1f, twin.prefs._GetFloat(AsoPrefs.KEY_BRIGHTNESS, 0f), 0.0001f);
            Assert.AreEqual("10%", Text(AsoUI.T_STEP + AsoUI.S_BRIGHTNESS));
            Assert.IsFalse(Usable(AsoUI.K_STEP + 2 * AsoUI.S_BRIGHTNESS));
        }

        [Test]
        public void AValueThatGrowsKeepsItsPlace()
        {
            ui._ShowPage(AsoUI.PG_HOST);
            AsoUiExample.Settle(ui);
            twin["AsoPlayer.StereoMode"] = AsoK.STEREO_SBS;
            Draw();
            TMPro.TextMeshProUGUI value = ui.texts[ui.Slot * AsoUI.T_COUNT + AsoUI.T_STEP + AsoUI.S_STEREO];
            Assert.AreEqual("Side by side", value.text);
            Assert.GreaterOrEqual(value.rectTransform.rect.width, value.preferredWidth);
            value.ForceMeshUpdate();
            Assert.IsFalse(value.isTextTruncated);
        }

        [Test]
        public void ALanguageChangesEveryTextAtOnce()
        {
            ui._ShowPage(AsoUI.PG_LANGUAGE);
            int german = Array.IndexOf(twin.strings.codes, "de");
            ui._PressRow(AsoUI.ROW_LANGUAGE, german + 1);
            ui._OnAsoLanguageChanged();
            Assert.AreEqual("de", twin.strings.Language);
            Assert.AreEqual(Said(AsoStr.UI_SET_LANGUAGE), Text(AsoUI.T_PAGE_TITLE));
            int at = Array.FindIndex(ui.locKeys, k => k == AsoStr.UI_ONLYYOU);
            Assert.AreEqual(Said(AsoStr.UI_ONLYYOU), ui.locTargets[at].text);
            Assert.AreNotEqual("Only you", ui.locTargets[at].text);
        }

        [TestCase("en", "0.05\u00A0s")]
        [TestCase("de", "0,05\u00A0s")]
        public void NumbersFollowTheLanguage(string code, string expected)
        {
            twin.strings._SetLanguage(code);
            twin["AsoPlayer.UserOffset"] = 0.05f;
            ui._OnAsoLanguageChanged();
            ui._ShowPage(AsoUI.PG_GENERAL);
            StringAssert.EndsWith(expected, Text(AsoUI.T_STEP + AsoUI.S_OFFSET));
        }

        // Host page

        [Test]
        public void TheHostPageClosesWhenTheViewerLosesTheRight()
        {
            ui._ShowPage(AsoUI.PG_HOST);
            AsoUiExample.Settle(ui);
            Assert.AreEqual(AsoUI.PG_HOST, ui.Page);
            foreach (int action in new[] { AsoK.ACT_VIDEO_MODE, AsoK.ACT_GRANT, AsoK.ACT_RELOAD_ALL, AsoK.ACT_ROLL_CALL }) twin.forbidden.Add(action);
            ui.OnAsoLockChanged(twin.player, true);
            AsoUiExample.Settle(ui);
            Assert.AreEqual(AsoUI.PG_GENERAL, ui.Page);
        }

        [Test]
        public void ControlIsGrantedToTheChosenPlayer()
        {
            ui._ShowPage(AsoUI.PG_HOST);
            Assert.IsFalse(Usable(AsoUI.K_GRANT));
            ui._PressRow(AsoUI.ROW_PLAYER, 1);
            Assert.AreEqual(Other, ui.SelectedPlayer);
            Assert.IsTrue(Usable(AsoUI.K_GRANT));
            ui._UI_Grant();
            Assert.AreEqual("Grant(Tomo_07, True)", LastCall());
            twin["AsoPlayer.IsGranted"] = AsoUiDouble.Answer<int>(id => id == Other);
            Draw();
            Assert.AreEqual("Stop Tomo_07 controlling", ui.keyLabel[ui.Slot * AsoUI.K_COUNT + AsoUI.K_GRANT].text);
            VRC.SDKBase.VRCPlayerApi gone = AsoUiDouble.Join(Other, "");
            ui.OnPlayerLeft(gone);
            Assert.AreEqual(0, ui.SelectedPlayer);
            Assert.AreEqual(1, ui.RosterCount);
        }

        [Test]
        public void ARollCallIsPendingUntilEverybodyAnswered()
        {
            twin["AsoDiagnostics.RollAnswered"] = AsoUiDouble.Answer<int>(id => id == Me);
            twin["AsoDiagnostics.RollSummary"] = AsoUiDouble.Answer<int>(id => id == Me ? "PC\nPlaying" : "");
            twin["AsoDiagnostics.RollAnswerCount"] = 1;
            ui._ShowPage(AsoUI.PG_HOST);
            ui._UI_RollCall();
            ui._UI_RollCall();
            Assert.AreEqual(1, twin.calls.Count(c => c == "_StartRollCall()"));
            Assert.IsTrue(Pending(AsoUI.K_ROLL_CALL));
            Assert.AreEqual("1 of 2 answered", Text(AsoUI.T_ANSWERED));
            AsoUIRow[] rows = Rows(AsoUI.POOL_PICK);
            Assert.AreEqual("Playing", rows[0].status.text);
            twin["AsoDiagnostics.RollCallDone"] = true;
            ui._RollTick();
            Assert.IsFalse(Pending(AsoUI.K_ROLL_CALL));
            StringAssert.EndsWith(Said(AsoStr.UI_HOST_NOANSWER), Rows(AsoUI.POOL_PICK)[1].status.text);
            Assert.IsFalse(Usable(AsoUI.K_ROLL_CALL), "one roll call in ten seconds");
            ui._UI_RollCall();
            Assert.AreEqual(1, twin.calls.Count(c => c == "_StartRollCall()"));
        }

        [Test]
        public void NobodyIsLateWhileTheRollCallRuns()
        {
            ui._ShowPage(AsoUI.PG_HOST);
            ui._UI_RollCall();
            AsoUIRow row = Rows(AsoUI.POOL_PICK)[0];
            Assert.AreEqual("", row.status.text);
            Assert.AreSame(ui.icons[AsoUI.IC_WAIT], row.leadIcon.sprite);
            twin["AsoDiagnostics.RollCallDone"] = true;
            ui._RollTick();
            row = Rows(AsoUI.POOL_PICK)[0];
            StringAssert.EndsWith(Said(AsoStr.UI_HOST_NOANSWER), row.status.text);
            Assert.AreSame(ui.icons[AsoUI.IC_WARNING], row.leadIcon.sprite);
        }

        [Test]
        public void APlayerWithoutDiagnosticsHasNoRollCall()
        {
            ui._ShowPage(AsoUI.PG_HOST);
            ui._UI_RollCall();
            twin.player.diagnostics = null;
            twin["AsoPlayer.Diagnostics"] = null;
            Draw();
            Assert.IsFalse(Usable(AsoUI.K_ROLL_CALL));
            Assert.IsFalse(Usable(AsoUI.K_DIAGNOSTICS));
            Assert.AreEqual("2 players", Text(AsoUI.T_ANSWERED));
        }

        // Layouts and the hand-held remote

        [Test]
        public void TheLayoutFollowsTheInput()
        {
            Assert.IsTrue(ui.desktopRoot.activeSelf);
            inVr = true;
            ui.OnInputMethodChanged(VRC.SDKBase.VRCInputMethod.Vive);
            Assert.AreEqual(AsoUI.LAYOUT_VR, ui.Slot);
            Assert.IsFalse(ui.desktopRoot.activeSelf);
            Assert.IsTrue(ui.vrRoot.activeSelf);
            Assert.AreEqual(AsoUI.PG_QUEUE, ui.Page);
        }

        [Test]
        public void TheRemoteAppearsForAHandAndDrawsTheSamePlayer()
        {
            AsoUI remote = Panel(AsoUiBuilder.RemotePath);
            ui.remote = remote;
            remote._Activate(0);
            Assert.IsFalse(remote.vrRoot.activeSelf);
            twin.prefs._SetInt(AsoPrefs.KEY_UI_REMOTE, AsoUI.HAND_LEFT);
            ui._OnAsoPrefsRestored();
            Assert.AreEqual(AsoUI.HAND_OFF, remote.Hand, "a desktop viewer has no hands");
            ui._UI_RemoteMinus();
            Assert.AreEqual(AsoUI.HAND_OFF, remote.Hand);
        }

        [Test]
        public void ThePhoneColumnStandsUnderAnUprightScreen()
        {
            ui._Activate(AsoUI.LAYOUT_MOBILE);
            ui._PlaceColumn(true);
            Assert.AreEqual(ui.columnUnder, ui.mobileRoot.transform.localPosition);
            ui._PlaceColumn(false);
            Assert.AreEqual(ui.columnBeside, ui.mobileRoot.transform.localPosition);
            Assert.AreEqual(ui.columnBesideScale, ui.mobileRoot.transform.localScale.x);
        }
    }
}
