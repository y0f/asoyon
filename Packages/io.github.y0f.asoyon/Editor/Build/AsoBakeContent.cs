// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using Asoyon.Core;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // Writes the playlists of a player into the flat arrays of AsoContent.
    public static class AsoBakeContent
    {
        // Heights of the AsoRemap resolution tiers, tier 1 first.
        public static readonly int[] Tiers = { 144, 240, 360, 480, 720, 1080, 1440, 2160, 4320 };

        public const string OffLabel = "switched off, not in the world";

        // Every playlist the creator made, for the editor.
        public static AsoPlaylist[] Playlists(AsoConfig config)
        {
            Transform content = config.transform.Find("Content");
            return content != null ? content.GetComponentsInChildren<AsoPlaylist>(true) : new AsoPlaylist[0];
        }

        public static AsoPlaylist[] InWorld(AsoConfig config)
        {
            return Playlists(config).Where(list => !SwitchedOff(list)).ToArray();
        }

        // Looks no higher than Content, so a player that is switched off keeps its playlists.
        public static bool SwitchedOff(AsoPlaylist list)
        {
            AsoContent content = list.GetComponentInParent<AsoContent>(true);
            if (content == null) return false;
            for (Transform at = list.transform; at != content.transform; at = at.parent)
            {
                if (!at.gameObject.activeSelf) return true;
            }
            return false;
        }

        public static void Bake(AsoPlayerParts parts)
        {
            AsoContent content = parts.Content;
            AsoPlaylist[] lists = InWorld(parts.Config);
            AsoPlaylistEntry[] tracks = lists.SelectMany(Entries).ToArray();
            AsoPlaylistVariant[] variants = tracks.SelectMany(Variants).ToArray();
            AsoPlaylistSubtitle[] subtitles = tracks.SelectMany(Subtitles).ToArray();

            content.listName = lists.Select(NameOf).ToArray();
            content.listStart = Starts(lists.Select(list => Entries(list).Length));
            content.trackMain = tracks.Select(track => AsoBakePlayer.Url(track.url)).ToArray();
            content.trackAlt = tracks.Select(track => AsoBakePlayer.Url(track.urlMobile)).ToArray();
            content.trackTitle = tracks.Select(track => AsoText.CleanTitle(track.title ?? "")).ToArray();
            content.trackFlags = tracks.Select(Flags).ToArray();
            content.variantStart = Starts(tracks.Select(track => Variants(track).Length));
            content.variantUrl = variants.Select(variant => AsoBakePlayer.Url(variant.url)).ToArray();
            content.variantRule = variants.Select(Rule).ToArray();
            content.subStart = Starts(tracks.Select(track => Subtitles(track).Length));
            content.subLang = subtitles.Select(subtitle => (subtitle.lang ?? "").Trim()).ToArray();
            content.subLabel = subtitles.Select(Label).ToArray();
            content.subAsset = subtitles.Select(subtitle => subtitle.file).ToArray();
            content.subUrl = subtitles.Select(subtitle => AsoBakePlayer.Url(subtitle.url)).ToArray();
        }

        public static string NameOf(AsoPlaylist list)
        {
            return string.IsNullOrWhiteSpace(list.playlistName) ? list.name : list.playlistName.Trim();
        }

        // A rule matches viewers whose maximum is at least this, so a height between two tiers takes the higher one.
        public static int Tier(int height)
        {
            if (height <= 0) return 0;
            for (int i = 0; i < Tiers.Length; i++)
            {
                if (height <= Tiers[i]) return i + 1;
            }
            return Tiers.Length;
        }

        public static int Rule(AsoPlaylistVariant variant)
        {
            int rule = (int)variant.platforms & AsoRemap.VR_PLATFORM_MASK;
            rule |= ((int)variant.backend << AsoRemap.VR_BACKEND_SHIFT) & AsoRemap.VR_BACKEND_MASK;
            rule |= Tier(variant.maxResolution) << AsoRemap.VR_RES_SHIFT;
            return variant.lowLatency ? rule | AsoRemap.VR_LOW_LATENCY : rule;
        }

        private static byte Flags(AsoPlaylistEntry track)
        {
            int flags = AsoK.EF_PLAYLIST | ((int)track.backend << AsoK.EF_BACKEND_SHIFT);
            if (track.live) flags |= AsoK.EF_LIVE;
            if (Subtitles(track).Length > 0) flags |= AsoK.EF_BAKED_SUBS;
            return (byte)flags;
        }

        private static string Label(AsoPlaylistSubtitle subtitle)
        {
            return string.IsNullOrWhiteSpace(subtitle.label) ? (subtitle.lang ?? "").Trim() : subtitle.label.Trim();
        }

        private static AsoPlaylistEntry[] Entries(AsoPlaylist list)
        {
            return list.entries ?? new AsoPlaylistEntry[0];
        }

        private static AsoPlaylistVariant[] Variants(AsoPlaylistEntry track)
        {
            return track.variants ?? new AsoPlaylistVariant[0];
        }

        // Skips rows with neither a file nor a link.
        private static AsoPlaylistSubtitle[] Subtitles(AsoPlaylistEntry track)
        {
            if (track.subtitles == null) return new AsoPlaylistSubtitle[0];
            return track.subtitles.Where(subtitle => subtitle.file != null || AsoBakePlayer.Url(subtitle.url).Get().Length > 0).ToArray();
        }

        private static int[] Starts(IEnumerable<int> lengths)
        {
            List<int> starts = new List<int> { 0 };
            foreach (int length in lengths) starts.Add(starts[starts.Count - 1] + length);
            return starts.ToArray();
        }
    }
}
