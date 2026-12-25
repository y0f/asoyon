// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using Asoyon.Core;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoContent : UdonSharpBehaviour
    {
        public string[] listName;
        public int[] listStart;
        public VRCUrl[] trackMain;
        public VRCUrl[] trackAlt;
        public string[] trackTitle;
        public byte[] trackFlags;
        public int[] variantStart;
        public VRCUrl[] variantUrl;
        public int[] variantRule;
        public int[] subStart;
        public string[] subLang;
        public string[] subLabel;
        public TextAsset[] subAsset;
        public VRCUrl[] subUrl;

        public int ListCount
        {
            get { return listStart == null || listStart.Length < 2 ? 0 : listStart.Length - 1; }
        }

        public string ListName(int list)
        {
            return list < ListCount ? TextAt(listName, list) : "";
        }

        public int TrackCount(int list)
        {
            if (list < 0 || list >= ListCount || trackMain == null) return 0;
            int from = listStart[list];
            int to = listStart[list + 1];
            if (to > trackMain.Length) to = trackMain.Length;
            return from >= 0 && to > from ? to - from : 0;
        }

        public string TrackTitle(int list, int track)
        {
            return TextAt(trackTitle, Track(list, track));
        }

        public int TrackFlags(int list, int track)
        {
            int at = Track(list, track);
            return at >= 0 && trackFlags != null && at < trackFlags.Length ? trackFlags[at] : 0;
        }

        public VRCUrl TrackMain(int list, int track)
        {
            return UrlAt(trackMain, Track(list, track));
        }

        public VRCUrl TrackAlt(int list, int track)
        {
            return UrlAt(trackAlt, Track(list, track));
        }

        public int TrackVariantCount(int list, int track)
        {
            return variantRule == null ? 0 : RangeCount(variantStart, Track(list, track), variantRule.Length);
        }

        public VRCUrl PickVariant(int list, int track, int platform, int backend, int maxResolution, bool lowLatency)
        {
            int at = Track(list, track);
            if (TrackVariantCount(list, track) > 0)
            {
                VRCUrl variant = UrlAt(variantUrl, AsoRemap.PickVariant(variantRule, variantStart[at], variantStart[at + 1], platform, backend, maxResolution, lowLatency));
                if (HasUrl(variant)) return variant;
            }
            VRCUrl alt = UrlAt(trackAlt, at);
            return AsoRemap.PickUrl(AsoK.URL_AUTO, platform, HasUrl(alt)) == 0 ? UrlAt(trackMain, at) : alt;
        }

        public int SubtitleTrackCount(int list, int track)
        {
            return subLang == null ? 0 : RangeCount(subStart, Track(list, track), subLang.Length);
        }

        public string SubtitleLang(int list, int track, int sub)
        {
            return TextAt(subLang, Sub(list, track, sub));
        }

        public string SubtitleLabel(int list, int track, int sub)
        {
            return TextAt(subLabel, Sub(list, track, sub));
        }

        public TextAsset SubtitleAsset(int list, int track, int sub)
        {
            int at = Sub(list, track, sub);
            return at >= 0 && subAsset != null && at < subAsset.Length ? subAsset[at] : null;
        }

        public VRCUrl SubtitleUrl(int list, int track, int sub)
        {
            return UrlAt(subUrl, Sub(list, track, sub));
        }

        private int Track(int list, int track)
        {
            return track >= 0 && track < TrackCount(list) ? listStart[list] + track : -1;
        }

        private int Sub(int list, int track, int sub)
        {
            return sub >= 0 && sub < SubtitleTrackCount(list, track) ? subStart[Track(list, track)] + sub : -1;
        }

        private int RangeCount(int[] start, int track, int length)
        {
            if (track < 0 || start == null || track + 1 >= start.Length) return 0;
            int from = start[track];
            int to = start[track + 1] < length ? start[track + 1] : length;
            return from >= 0 && to > from ? to - from : 0;
        }

        private string TextAt(string[] texts, int at)
        {
            return at >= 0 && texts != null && at < texts.Length && texts[at] != null ? texts[at] : "";
        }

        private VRCUrl UrlAt(VRCUrl[] urls, int at)
        {
            return at >= 0 && urls != null && at < urls.Length && urls[at] != null ? urls[at] : VRCUrl.Empty;
        }

        private bool HasUrl(VRCUrl url)
        {
            return !string.IsNullOrEmpty(url.Get());
        }
    }
}
