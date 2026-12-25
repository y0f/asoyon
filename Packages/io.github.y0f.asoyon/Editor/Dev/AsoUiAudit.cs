// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using Asoyon.Core;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // Puts the panel in every state that changes a word and finds labels that are cut off.
    // Titles, names and links are skipped: they come from people and end in an ellipsis on purpose.
    public sealed class AsoUiAudit : IDisposable
    {
        private static readonly string[] LayoutNames = { "desktop", "vr", "phone" };

        public readonly List<string> problems = new List<string>();
        public int labels;

        private readonly HashSet<string> seen = new HashSet<string>();
        private readonly AsoUiDouble twin;
        private readonly GameObject controls;
        private readonly AsoUI ui;
        private readonly HashSet<TMP_Text> free = new HashSet<TMP_Text>();
        private readonly string language;

        private AsoUiAudit(string language)
        {
            this.language = language;
            twin = new AsoUiDouble(language);
            AsoUiExample.Example(twin, language);
            controls = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AsoUiBuilder.ControlsPath));
            ui = controls.GetComponent<AsoUI>();
            AsoUiExample.Connect(ui, twin);
        }

        [MenuItem("Tools/asoyon/Dev/Audit interface labels")]
        public static void Run()
        {
            string[] codes = Languages();
            int cut = 0;
            foreach (string code in codes)
            {
                using (AsoUiAudit audit = Of(code))
                {
                    cut += audit.problems.Count;
                    Debug.Log("[asoyon] " + code + ": " + audit.labels + " labels, " + audit.problems.Count + " cut\n" + string.Join("\n", audit.problems));
                }
            }
            if (cut > 0) throw new InvalidOperationException(cut + " labels are cut");
        }

        public static string[] Languages()
        {
            AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out string[] codes, out _, out _);
            return codes;
        }

        public static AsoUiAudit Of(string language)
        {
            AsoUiText.Ensure();
            for (int i = 1; i <= 3; i++) AsoUiDouble.Join(i, "Name " + i);
            AsoUiAudit audit = new AsoUiAudit(language);
            for (int layout = 0; layout < AsoUI.LAYOUT_COUNT; layout++) audit.Layout(layout);
            return audit;
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(controls);
            twin.Dispose();
            AsoUiDouble.Everyone();
        }

        private void Layout(int layout)
        {
            ui._Activate(layout);
            free.Clear();
            int texts = layout * AsoUI.T_COUNT;
            foreach (int id in new[] { AsoUI.T_TITLE, AsoUI.T_LIST_NAME, AsoUI.T_THEN_LIST }) free.Add(ui.texts[texts + id]);
            foreach (AsoUIRow row in ui.poolRows)
            {
                free.Add(row.title);
                free.Add(row.sub);
                free.Add(row.status);
            }

            int first = layout == AsoUI.LAYOUT_DESKTOP ? AsoUI.PG_NONE : AsoUI.PG_QUEUE;
            for (int page = first; page <= AsoUI.PG_ADD_LINK; page++)
            {
                ui._ShowPage(page);
                Look();
            }
            Lists();
            Transport();
            Messages();
            Pages();
        }

        private void With(string member, object value)
        {
            object before = twin[member];
            twin[member] = value;
            Redraw();
            Look();
            twin[member] = before;
            Redraw();
        }

        private void Redraw()
        {
            ui.OnAsoMediaChanged(twin.player);
            AsoUiExample.Settle(ui);
        }

        private void Lists()
        {
            ui._ShowPage(AsoUI.PG_QUEUE);
            ui._PressRow(AsoUI.ROW_QUEUE, 2);
            Look();
            ui._PressRow(AsoUI.ROW_QUEUE, 2);
            ui._UI_Clear();
            Look();
            ui._ClearOver();
            ui._ShowPage(AsoUI.PG_HISTORY);
            Look();
            ui._ShowPage(AsoUI.PG_PLAYLIST);
            AsoUiExample.Settle(ui);
            ui.searchField[ui.Slot].SetTextWithoutNotify("-");
            ui._UI_SearchChanged();
            Look();
            ui.searchField[ui.Slot].SetTextWithoutNotify("");
            ui._UI_SearchChanged();
        }

        private void Transport()
        {
            ui._ShowPage(AsoUI.PG_QUEUE);
            foreach (int mode in new[] { AsoK.REPEAT_NONE, AsoK.REPEAT_ALL, AsoK.REPEAT_ONE }) With("AsoPlayer.RepeatMode", mode);
            With("AsoPlayer.IsLocked", true);
            With("AsoPlayer.FollowsShared", false);
            With("AsoPlayer.IsLive", true);
            With("AsoPlayer.MediaId", 0);
            // The hint to paste a link shows only when nothing waits either.
            twin.Queue();
            twin.History();
            twin["AsoPlayer.ListIndex"] = -1;
            With("AsoPlayer.MediaId", 0);
            AsoUiExample.Example(twin, language);
        }

        // The status line has two lines and may not lose its end.
        private void Messages()
        {
            for (int fail = AsoK.FAIL_NONE + 1; fail <= AsoK.FAIL_STREAM_END; fail++)
            {
                twin["AsoPlayer.LocalFailClass"] = fail;
                With("AsoPlayer.LocalState", AsoK.L_STOPPED);
                twin["AsoPlayer.RetrySeconds"] = 28f;
                With("AsoPlayer.LocalState", AsoK.L_RETRY_WAIT);
                twin["AsoPlayer.LocalGaveUp"] = true;
                With("AsoPlayer.LocalState", AsoK.L_RETRY_WAIT);
                twin["AsoPlayer.LocalGaveUp"] = false;
            }
            twin["AsoPlayer.LocalFailClass"] = AsoK.FAIL_NONE;
            foreach (int state in new[] { AsoK.L_WAIT_SLOT, AsoK.L_LOADING, AsoK.L_HOLD })
            {
                With("AsoPlayer.LocalState", state);
                twin["AsoPlayer.NeedsUntrustedUrls"] = true;
                With("AsoPlayer.LocalState", state);
                twin["AsoPlayer.NeedsUntrustedUrls"] = false;
            }
            With("AsoPlayer.IsBuffering", true);
            With("AsoPlayer.IsPaused", true);
            foreach (int id in new[]
            {
                AsoStr.SUBTITLES_NOTICE_ENCODING, AsoStr.SUBTITLES_NOTICE_DIRECTION, AsoStr.SUBTITLES_NOTICE_CUT, AsoStr.SUBTITLES_NOTICE_GLYPHS, AsoStr.SUBTITLES_NOTICE_DOWNLOAD,
                AsoStr.SUBTITLES_NOTICE_BLOCKED, AsoStr.SUBTITLES_NOTICE_MISSING, AsoStr.SUBTITLES_NOTICE_SERVER, AsoStr.SUBTITLES_NOTICE_EMPTY,
            }) With("AsoSubtitles.NoticeText", twin.strings._Get(id));
            twin.forbidden.Add(AsoK.ACT_PAUSE);
            With("AsoPlayer.IsLocked", true);
            twin.forbidden.Clear();

            twin["AsoPlayer._StopMedia"] = new Func<object[], object>(a => -1);
            for (int result = AsoK.RES_OK + 1; result <= AsoK.RES_BUSY; result++)
            {
                twin["AsoPlayer.LastRefusal"] = result;
                ui._UI_Stop();
                Look();
                if (ui.Slot != AsoUI.LAYOUT_MOBILE) continue;
                foreach (int page in new[] { AsoUI.PG_TRACKS, AsoUI.PG_HOST, AsoUI.PG_QUEUE })
                {
                    ui._ShowPage(page);
                    Look();
                }
            }
            twin["AsoPlayer.LastRefusal"] = AsoK.RES_OK;
            twin["AsoPlayer._StopMedia"] = null;
        }

        private void Pages()
        {
            int linkPage = ui.Slot == AsoUI.LAYOUT_DESKTOP ? AsoUI.PG_QUEUE : AsoUI.PG_ADD_LINK;
            List<int> texts = new List<int> { AsoStr.UI_RES_FILTER, AsoStr.UI_RES_INVALID, AsoStr.UI_RES_QUEUEBYTES, AsoStr.UI_LINK_SCHEME };
            if (ui.Slot == AsoUI.LAYOUT_MOBILE)
            {
                texts.AddRange(new[]
                {
                    AsoStr.UI_RES_PERMISSION, AsoStr.UI_RES_LOCKED, AsoStr.UI_RES_STALE, AsoStr.UI_RES_HOOK, AsoStr.UI_RES_QUEUEFULL, AsoStr.UI_RES_DUPLICATE,
                    AsoStr.UI_RES_NOTOWNER, AsoStr.UI_RES_RATELIMITED, AsoStr.UI_RES_UNSUPPORTED, AsoStr.UI_RES_TIMEOUT, AsoStr.UI_RES_BUSY,
                });
            }
            foreach (int text in texts)
            {
                ui._ShowPage(linkPage);
                ui._ShowLinkError(ui.strings._Get(text), true);
                Look();
            }
            ui._UI_LinkChanged();

            ui._ShowPage(AsoUI.PG_ADD_SUBTITLE);
            VRC.SDK3.Components.VRCUrlInputField field = ui.field[ui.Slot * AsoUI.F_COUNT + AsoUI.F_SUBTITLE];
            foreach (string link in new[] { "files.example/a.srt", "https://files.example/a.srt", "https://gist.githubusercontent.com/a.srt" })
            {
                field.SetUrl(new VRC.SDKBase.VRCUrl(link));
                Redraw();
                Look();
            }
            With("AsoPlayer.SubtitleUrlCount", AsoK.SUB_URL_MAX);
            With("AsoPlayer.IsLive", true);

            ui._ShowPage(ui.Slot == AsoUI.LAYOUT_VR ? AsoUI.PG_PICTURE : AsoUI.PG_GENERAL);
            foreach (int choice in new[] { AsoK.URL_AUTO, AsoK.URL_MAIN, AsoK.URL_ALT }) With("AsoPlayer.UrlChoice", choice);
            With("AsoPlayer.LocalMaxResolution", 0);
            ui._ShowPage(ui.Slot == AsoUI.LAYOUT_VR ? AsoUI.PG_SUBTITLES : AsoUI.PG_GENERAL);
            object track = twin["AsoSubtitles.SelectedTrack"];
            twin["AsoSubtitles.Enabled"] = true;
            With("AsoSubtitles.SelectedTrack", -1);
            twin["AsoSubtitles.SelectedTrack"] = track;
            ui._ShowPage(AsoUI.PG_GENERAL);
            foreach (int hand in new[] { AsoUI.HAND_OFF, AsoUI.HAND_LEFT, AsoUI.HAND_RIGHT })
            {
                twin.prefs._SetInt(AsoPrefs.KEY_UI_REMOTE, hand);
                Redraw();
                Look();
            }
            for (int i = 0; i < ui.strings.LanguageCount; i++)
            {
                ui._ShowPage(AsoUI.PG_ADD_SUBTITLE);
                ui._UI_SubLanguagePlus();
                Look();
            }

            ui._ShowPage(AsoUI.PG_HOST);
            foreach (int stereo in new[] { AsoK.STEREO_NONE, AsoK.STEREO_SBS, AsoK.STEREO_OU }) With("AsoPlayer.StereoMode", stereo);
            ui._PressRow(AsoUI.ROW_PLAYER, 1);
            Look();
            With("AsoPlayer.IsGranted", AsoUiDouble.Answer<int>(id => true));
            ui._PressRow(AsoUI.ROW_PLAYER, 1);
        }

        private void Look()
        {
            AsoUiExample.Settle(ui);
            GameObject root = ui.Slot == AsoUI.LAYOUT_DESKTOP ? ui.desktopRoot : ui.Slot == AsoUI.LAYOUT_VR ? ui.vrRoot : ui.mobileRoot;
            foreach (TextMeshProUGUI label in root.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (free.Contains(label) || string.IsNullOrEmpty(label.text)) continue;
                Rect box = label.rectTransform.rect;
                if (!seen.Add(label.GetInstanceID() + "|" + label.text + "|" + label.fontSize + "|" + box.width)) continue;
                labels++;
                label.ForceMeshUpdate();
                // The preferred width of a label with automatic size is the one at its largest size.
                bool cut = label.isTextTruncated || label.isTextOverflowing || !label.enableAutoSizing && !label.enableWordWrapping && label.preferredWidth > box.width + 0.5f;
                if (cut) problems.Add(language + " " + LayoutNames[ui.Slot] + " page " + ui.Page + " " + Where(label.transform, root.transform) + ": \"" + label.text + "\" at " + label.fontSize + " needs "
                    + Mathf.Ceil(label.preferredWidth) + " of " + Mathf.Floor(box.width));
            }
        }

        private static string Where(Transform at, Transform root)
        {
            string path = at.name;
            for (Transform up = at.parent; up != null && up != root; up = up.parent) path = up.name + "/" + path;
            return path;
        }
    }
}
