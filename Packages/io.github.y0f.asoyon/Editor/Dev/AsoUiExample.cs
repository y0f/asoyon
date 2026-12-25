// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using Asoyon.Core;
using TMPro;
using UnityEngine;

namespace Asoyon.Editor
{
    // Made-up media, people and lists for the label audit and the tests.
    public static class AsoUiExample
    {
        private const string Title = "Night ferry across the Seto Inland Sea";

        private const int Mirelle = 1;
        private const int Tomo = 2;
        private const int Sakura = 3;
        private const int Fuchs = 4;
        private const int Haneul = 5;
        private const int Glass = 6;
        private const int Nyxelle = 7;
        private const int Paloma = 8;
        private const int Acheng = 9;
        private const int Jorrit = 10;

        private static readonly string[] Names = { "Mirelle", "Tomo_07", "さくらもち", "Kleinerfuchs", "하늘이", "glasswurm", "nyxelle", "Paloma", "阿澄", "Jorrit", "Odile", "Ravn", "Mika", "Teo" };

        private static readonly string[] Answers =
        {
            "PC, VR · AVPro · 1920×1080\nPlaying", "PC · AVPro · 1920×1080\nPlaying", "Android, VR · AVPro · 1280×720\nPlaying", "PC · Untrusted URLs off\n!Blocked",
            "Android · AVPro · attempt 2\n~Loading", "iOS · AVPro · 1280×720\nPlaying", "PC, VR · 1.8 s behind\nPlaying", "Android · suspended\n!No answer",
            "PC · AVPro · 1920×1080\nPlaying", "PC · Unity · 1280×720\nPlaying",
        };

        // In a world the scene processor bakes these fields.
        public static void Connect(AsoUI ui, AsoUiDouble twin)
        {
            ui.player = twin.player;
            ui.strings = twin.strings;
            AsoLocalizedText[] texts = ui.GetComponentsInChildren<AsoLocalizedText>(true);
            ui.locTargets = texts.Select(t => t.GetComponent<TMP_Text>()).ToArray();
            ui.locKeys = texts.Select(t => Array.IndexOf(AsoStr.Keys, t.key)).ToArray();
            ui.locArgs = texts.Select(t => t.formatArgument).ToArray();
        }

        public static void Example(AsoUiDouble twin, string language)
        {
            twin["AsoPlayer.MediaId"] = 412;
            twin["AsoPlayer.Title"] = Title;
            twin["AsoPlayer.AddedBy"] = Tomo;
            twin["AsoPlayer.Authority"] = AsoUiDouble.Join(Mirelle, Names[0]);
            twin["AsoPlayer.IsLive"] = false;
            twin["AsoPlayer.Phase"] = AsoK.PHASE_PLAYING;
            twin["AsoPlayer.LocalState"] = AsoK.L_PLAYING;
            twin["AsoPlayer.Position"] = 767.5f;
            twin["AsoPlayer.Duration"] = 2480f;
            twin["AsoPlayer.RepeatMode"] = AsoK.REPEAT_ALL;
            twin["AsoPlayer.ABStart"] = 0.19f * 2480;
            twin["AsoPlayer.ABEnd"] = 0.56f * 2480;
            twin["AsoPlayer.IsLocked"] = false;
            twin["AsoPlayer.FollowsShared"] = true;
            twin["AsoPlayer.ListIndex"] = 0;
            twin["AsoPlayer.TrackIndex"] = 10;
            twin["AsoPlayer.LocalMaxResolution"] = 1080;
            twin["AsoPlayer.StereoMode"] = AsoK.STEREO_NONE;
            twin["AsoPlayer.StereoFull"] = false;
            twin["AsoPlayer.LastRefusal"] = AsoK.RES_OK;
            twin["AsoPlayer.IsGranted"] = AsoUiDouble.Answer<int>(id => id == Sakura);

            twin.audioOut.Volume = 0.64f;
            twin.audioOut.Spatial = true;
            twin.prefs._SetFloat(AsoPrefs.KEY_BRIGHTNESS, 0.8f);
            twin.prefs._SetInt(AsoPrefs.KEY_UI_REMOTE, AsoUI.HAND_RIGHT);
            twin["AsoSubtitles.Enabled"] = true;
            twin["AsoSubtitles.Offset"] = 0.4f;
            twin["AsoSubtitles.SelectedTrack"] = 0;
            KeyValuePair<string, int> Track(string label, int by) => new KeyValuePair<string, int>(label, by);
            string japanese = language == "de" ? "Japanisch" : "Japanese";
            twin.Tracks(new[] { Track(japanese, 0), Track("English", Mirelle), Track("Korean", Haneul), Track("Thai", Haneul), Track("Dutch", Jorrit) }.Take(3).ToArray());
            twin.player.cfgTrustedHosts = new[] { "*.githubusercontent.com" };
            twin["AsoDiagnostics.RollCallDone"] = true;
            twin["AsoDiagnostics.RollAnswerCount"] = 12;
            twin["AsoDiagnostics.RollAnswered"] = AsoUiDouble.Answer<int>(id => id != Paloma);
            twin["AsoDiagnostics.RollSummary"] = AsoUiDouble.Answer<int>(id => id <= Answers.Length ? Answers[id - 1] : "");

            twin["AsoPlayer.SubtitleLangAt"] = AsoUiDouble.Answer<int>(i => "ja");
            twin["AsoQueueStore.PlayingId"] = 101;
            twin.Queue(
                E(101, Title, Tomo, "ja"), E(102, "宇宙から見る日本の夜景 4K", Sakura), E(103, "Deep house set, rooftop in Rotterdam", Jorrit), E(104, "고양이 카페의 하루", Haneul, "ko"),
                E(105, "Rain on a tin roof, three hours", Mirelle), E(106, "How neon signs are bent by hand", Glass, "en"), E(107, "深夜电台：老上海爵士", Acheng),
                E(108, "Donaudampfschifffahrt: Von Passau bis Wien in Echtzeit", Fuchs, "de"), E(109, "Friday club night, main stage", Mirelle, "", AsoK.EF_LIVE),
                E(110, "Lo-fi piano for late worlds", Nyxelle), E(111, "Cuánto tarda en crecer un cactus", Paloma, "es"), E(112, "Restoring a 1978 cassette deck", Tomo), E(113, "Sunrise over the breakwater", Jorrit));
            twin.History(
                E(201, "Paper planes that fly for a minute", Glass), E(202, "雨の京都を歩く", Sakura), E(203, "Warehouse session, last hour", Jorrit, "", AsoK.EF_FAILED),
                E(204, "Slow Friday: Amber Room", 0, "", AsoK.EF_PLAYLIST), E(205, "Slow Friday: Second Kettle", 0, "", AsoK.EF_PLAYLIST), E(206, "겨울 바다 산책", Haneul),
                E(207, "Tiny bakery made of cardboard", Paloma), E(208, "Tape loops for a quiet room", Nyxelle));
            string[] tracks = { "Amber Room", "Second Kettle", "Window Seat", "Corner Shop at Two", "Laundry Weather", "Long Corridor", "Soft Traffic", "Old Elevator", "Paper Lamp", "Half a Cigarette", "Harbour Radio", "Last Tram Home" };
            twin.Lists(
                L("Slow Friday", 24, tracks, new[] { "ja", "", "", "", "en", "ja" }), L("夜间放映：纪录片", 18), L("ゲーム音楽コンサート", 45), L("Rotterdam rooftop sets", 32),
                L("Rain and other weather", 9), L("재즈와 심야", 61), L("Films under ten minutes", 27));
        }

        private static AsoUiDouble.Entry E(int id, string title, int by, string language = "", int flags = 0)
        {
            return new AsoUiDouble.Entry { id = id, title = title, addedBy = by, language = language, flags = flags };
        }

        private static AsoUiDouble.List L(string name, int count, string[] titles = null, string[] languages = null)
        {
            return new AsoUiDouble.List { name = name, count = count, titles = titles, languages = languages };
        }

        // The panel redraws in the next frame, and a pressed page may ask for one more.
        public static void Settle(AsoUI ui)
        {
            Canvas.ForceUpdateCanvases();
            ui._Flush();
            ui._Flush();
            Canvas.ForceUpdateCanvases();
        }
    }
}
