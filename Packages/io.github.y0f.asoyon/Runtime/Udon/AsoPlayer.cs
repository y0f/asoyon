// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public partial class AsoPlayer : UdonSharpBehaviour
    {
        public AsoQueueStore queueStore;
        public AsoHistoryStore historyStore;
        public AsoBackend[] backends;
        public AsoLoadScheduler scheduler;
        public AsoOutput output;
        public AsoAudio audioOut;
        public AsoContent content;
        public AsoTitles titles;
        public AsoSubtitles subtitles;
        public AsoPrefs prefs;
        public AsoDiagnostics diagnostics;
        public AsoListener[] listeners;
        public AsoHook[] hooks;
        public AsoUrlFilter[] urlFilters;
        public int[] cfgI;
        public double[] cfgD;
        public int[] cfgTiers;
        public string[] cfgAllowNames;
        public string[] cfgDomains;
        public string[] cfgTrustedHosts;
        public VRCUrl defaultUrl;
        public VRCUrl defaultUrlMobile;
        public Transform[] screenAnchors;
        public int testOwnerId;
        [UdonSynced] public int mediaId;
        [UdonSynced] public VRCUrl urlMain;
        [UdonSynced] public VRCUrl urlAlt;
        [UdonSynced] public string title;
        [UdonSynced] public int entryId;
        [UdonSynced] public int addedBy;
        [UdonSynced] public byte phase;
        [UdonSynced] public double anchorServer;
        [UdonSynced] public float startDelay;
        [UdonSynced] public double anchorMedia;
        [UdonSynced] public float speed;
        [UdonSynced] public float duration;
        [UdonSynced] public byte durationSrc;
        [UdonSynced] public float abStart;
        [UdonSynced] public float abEnd;
        [UdonSynced] public int discSeq;
        [UdonSynced] public int flags;
        [UdonSynced] public int listIndex;
        [UdonSynced] public int trackIndex;
        [UdonSynced] public int shuffleSeed;
        [UdonSynced] public int reloadSeq;
        [UdonSynced] public int histCursor;
        [UdonSynced] public VRCUrl[] subUrls;
        [UdonSynced] public string[] subLangs;
        [UdonSynced] public int[] subAddedBy;
        [UdonSynced] public int[] grantedIds;
        [UdonSynced] public byte failReason;
        [UdonSynced] public int authId;
        [UdonSynced] public int authSeq;
        [UdonSynced] public int rev;
        [UdonSynced] public int qRevSeen;
    }
}
