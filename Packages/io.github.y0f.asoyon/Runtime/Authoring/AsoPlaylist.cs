// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using Asoyon.Core;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    [Flags]
    public enum AsoPlatforms
    {
        Any = 0,
        PC = 1 << AsoK.PLATFORM_PC,
        Android = 1 << AsoK.PLATFORM_ANDROID,
        IOS = 1 << AsoK.PLATFORM_IOS,
    }

    public enum AsoTextEncoding
    {
        Auto,
        [InspectorName("UTF-8")] Utf8,
        [InspectorName("Shift-JIS")] ShiftJis,
        [InspectorName("EUC-JP")] EucJp,
        [InspectorName("GBK")] Gbk,
        [InspectorName("Big5")] Big5,
        [InspectorName("EUC-KR")] EucKr,
        [InspectorName("Windows-1250")] Windows1250,
        [InspectorName("Windows-1251")] Windows1251,
        [InspectorName("Windows-1252")] Windows1252,
    }

    // Each link needs its own VRCUrl: Unity deserialises into the existing object, and VRCUrl.Empty is shared.
    [Serializable]
    public class AsoPlaylistVariant
    {
        public VRCUrl url = new VRCUrl("");
        public AsoPlatforms platforms = AsoPlatforms.Any;
        public AsoBackendChoice backend = AsoBackendChoice.Auto;
        // 0 applies to every client.
        public int maxResolution;
        public bool lowLatency;
    }

    [Serializable]
    public class AsoPlaylistSubtitle
    {
        public string lang = "";
        public string label = "";
        // The UTF-8 copy of source, made by the importer.
        public TextAsset file;
        public UnityEngine.Object source;
        public AsoTextEncoding encoding = AsoTextEncoding.Auto;
        public VRCUrl url = new VRCUrl("");
    }

    [Serializable]
    public class AsoPlaylistEntry
    {
        public string title = "";
        public VRCUrl url = new VRCUrl("");
        public VRCUrl urlMobile = new VRCUrl("");
        public bool live;
        public AsoBackendChoice backend = AsoBackendChoice.Auto;
        public AsoPlaylistVariant[] variants = new AsoPlaylistVariant[0];
        public AsoPlaylistSubtitle[] subtitles = new AsoPlaylistSubtitle[0];
    }

    public class AsoPlaylist : MonoBehaviour, IEditorOnly
    {
        public string playlistName = "";
        public AsoPlaylistEntry[] entries = new AsoPlaylistEntry[0];
    }
}
