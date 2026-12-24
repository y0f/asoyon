// asoyon by y0f (jonathan)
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

    // Links start as objects of their own: Unity reads a saved link into the object that is there, and VRCUrl.Empty is shared.
    [Serializable]
    public class AsoPlaylistVariant
    {
        public VRCUrl url = new VRCUrl("");
        public AsoPlatforms platforms = AsoPlatforms.Any;
        public AsoBackendChoice backend = AsoBackendChoice.Auto;
        // 0 puts no condition on the client.
        public int maxResolution;
        public bool lowLatency;
    }

    [Serializable]
    public class AsoPlaylistSubtitle
    {
        public string lang = "";
        public string label = "";
        // The UTF-8 copy the importer makes of source.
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
