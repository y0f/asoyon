// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using Asoyon.Core;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon
{
    // The values of these enums match the AsoK constants that the scene processor bakes.
    public enum AsoAutoplay
    {
        None = 0,
        DefaultUrl = 1,
        Playlist = 2,
    }

    public enum AsoRepeat
    {
        None = AsoK.REPEAT_NONE,
        One = AsoK.REPEAT_ONE,
        All = AsoK.REPEAT_ALL,
    }

    public enum AsoBackendChoice
    {
        Auto = AsoK.BACKEND_AUTO,
        Unity = AsoK.BACKEND_UNITY,
        [InspectorName("AVPro")] AVPro = AsoK.BACKEND_AVPRO,
    }

    public enum AsoTier
    {
        Granted = AsoK.TIER_GRANTED,
        Master = AsoK.TIER_MASTER,
        InstanceOwner = AsoK.TIER_INSTANCE_OWNER,
        Allowlist = AsoK.TIER_ALLOWLIST,
    }

    public enum AsoActionTier
    {
        Default = -1,
        Everyone = AsoK.TIER_EVERYONE,
        Granted = AsoK.TIER_GRANTED,
        Master = AsoK.TIER_MASTER,
        InstanceOwner = AsoK.TIER_INSTANCE_OWNER,
        Allowlist = AsoK.TIER_ALLOWLIST,
    }

    public enum AsoDomainFilter
    {
        Off = AsoHost.MODE_OFF,
        AllowList = AsoHost.MODE_ALLOW,
        BlockList = AsoHost.MODE_BLOCK,
    }

    public enum AsoFit
    {
        Contain = AsoK.FIT_CONTAIN,
        Cover = AsoK.FIT_COVER,
        Stretch = AsoK.FIT_STRETCH,
    }

    public enum AsoOutputAspect
    {
        Auto,
        [InspectorName("16:9")] Wide,
        Custom,
    }

    public enum AsoMipmaps
    {
        Auto,
        On,
        Off,
    }

    public enum AsoCornerStyle
    {
        Soft,
        Square,
        Round,
    }

    public enum AsoTransferRule
    {
        Open = AsoK.TRANSFER_OPEN,
        Strict = AsoK.TRANSFER_STRICT,
    }

    // Bit n is language n of AsoLocFiles.Languages.
    [Flags]
    public enum AsoLanguages
    {
        English = 1 << 0,
        Japanese = 1 << 1,
        Korean = 1 << 2,
        ChineseSimplified = 1 << 3,
        ChineseTraditional = 1 << 4,
        Spanish = 1 << 5,
        French = 1 << 6,
        German = 1 << 7,
        Italian = 1 << 8,
        Portuguese = 1 << 9,
        PortugueseBrazil = 1 << 10,
        Russian = 1 << 11,
        Polish = 1 << 12,
        Dutch = 1 << 13,
        Ukrainian = 1 << 14,
        Turkish = 1 << 15,
        Thai = 1 << 16,
        Indonesian = 1 << 17,
        Vietnamese = 1 << 18,
        All = (1 << 19) - 1,
    }

    [Serializable]
    public class AsoTheme
    {
        public Color accent = new Color32(0xf2, 0xf2, 0xf2, 0xff);
        public Color background = new Color32(0x1a, 0x1a, 0x1a, 0xff);
        public Color text = new Color32(0xf2, 0xf2, 0xf2, 0xff);
        public AsoCornerStyle cornerStyle = AsoCornerStyle.Soft;
    }

    [Serializable]
    public class AsoTiming
    {
        public double tickActive = AsoK.DEF_TICK_ACTIVE;
        public double tickIdle = AsoK.DEF_TICK_IDLE;
        public double discLead = AsoK.DEF_DISC_LEAD;
        public double startMaxWait = AsoK.DEF_START_MAX_WAIT;
        public double readyGrace = AsoK.DEF_READY_GRACE;
        public double minResolve = AsoK.DEF_MIN_RESOLVE;
        public double failQuiet = AsoK.DEF_FAIL_QUIET;
        public double failSkipCap = AsoK.DEF_FAIL_SKIP_CAP;
        public double tallyRebuild = AsoK.DEF_TALLY_REBUILD;
        public double reportRepeat = AsoK.DEF_REPORT_REPEAT;
        public double failRepeat = AsoK.DEF_FAIL_REPEAT;
        public double reportRefresh = AsoK.DEF_REPORT_REFRESH;
        public double reportJitter = AsoK.DEF_REPORT_JITTER;
        public double durationOwnerWait = AsoK.DEF_DURATION_OWNER_WAIT;
        public double durationStable = AsoK.DEF_DURATION_STABLE;
        public double liveEdge = AsoK.DEF_LIVE_EDGE;
        public double endGrace = AsoK.DEF_END_GRACE;
        public double endWait = AsoK.DEF_END_WAIT;
        public double endSticky = AsoK.DEF_END_STICKY;
        public double applyEps = AsoK.DEF_APPLY_EPS;
        public double seekSettle = AsoK.DEF_SEEK_SETTLE;
        public double tolUnity = AsoK.DEF_TOL_UNITY;
        public double tolAvpro = AsoK.DEF_TOL_AVPRO;
        public double tolMax = AsoK.DEF_TOL_MAX;
        public int outTicks = AsoK.DEF_OUT_TICKS;
        public double seekCooldown = AsoK.DEF_SEEK_COOLDOWN;
        public int missLimit = AsoK.DEF_MISS_LIMIT;
        public int driftSeekMax = AsoK.DEF_DRIFT_SEEK_MAX;
        public double driftSeekWindow = AsoK.DEF_DRIFT_SEEK_WINDOW;
        public double timerLate = AsoK.DEF_TIMER_LATE;
        public double slotWatchdog = AsoK.DEF_SLOT_WATCHDOG;
        public double seekLeadMax = AsoK.DEF_SEEK_LEAD_MAX;
        public double endSkipWindow = AsoK.DEF_END_SKIP_WINDOW;
        public double endEps = AsoK.DEF_END_EPS;
        public double stallReload = AsoK.DEF_STALL_RELOAD;
        public double loadTimeout = AsoK.DEF_LOAD_TIMEOUT;
        public double healthyReset = AsoK.DEF_HEALTHY_RESET;
        public double loadDebounce = AsoK.DEF_LOAD_DEBOUNCE;
        public double audioOnlyWait = AsoK.DEF_AUDIO_ONLY_WAIT;
        public double wrapMin = AsoK.DEF_WRAP_MIN;
        public double shortLoop = AsoK.DEF_SHORT_LOOP;
        public double abMin = AsoK.DEF_AB_MIN;
        public double reanchorAfter = AsoK.DEF_REANCHOR_AFTER;
        public double beatInterval = AsoK.DEF_BEAT_INTERVAL;
        public double ownerSilent = AsoK.DEF_OWNER_SILENT;
        public double ownerMissingHold = AsoK.DEF_OWNER_MISSING_HOLD;
        public double suspendDebounce = AsoK.DEF_SUSPEND_DEBOUNCE;
        public double rankStagger = AsoK.DEF_RANK_STAGGER;
        public double rankSpread = AsoK.DEF_RANK_SPREAD;
        public double eligibleAge = AsoK.DEF_ELIGIBLE_AGE;
        public double claimConfirm = AsoK.DEF_CLAIM_CONFIRM;
        public double localGap = AsoK.DEF_LOCAL_GAP;
        public double wakeHold = AsoK.DEF_WAKE_HOLD;
        public double settleFallback = AsoK.DEF_SETTLE_FALLBACK;
        public double partialFallback = AsoK.DEF_PARTIAL_FALLBACK;
        public double hollowDelay = AsoK.DEF_HOLLOW_DELAY;
        public double confirmTimeout = AsoK.DEF_CONFIRM_TIMEOUT;
        public double ackTimeout = AsoK.DEF_ACK_TIMEOUT;
        public int reqRetries = AsoK.DEF_REQ_RETRIES;
        public double reqExpiry = AsoK.DEF_REQ_EXPIRY;
        public double confirmWait = AsoK.DEF_CONFIRM_WAIT;
        public double syncPleaseMin = AsoK.DEF_SYNC_PLEASE_MIN;
        public double syncCheckDelay = AsoK.DEF_SYNC_CHECK_DELAY;
        public double queueSerMin = AsoK.DEF_QUEUE_SER_MIN;
    }

    public class AsoConfig : MonoBehaviour, IEditorOnly
    {
        public VRCUrl defaultUrl = new VRCUrl("");
        public VRCUrl defaultUrlMobile = new VRCUrl("");
        public AsoAutoplay autoplay = AsoAutoplay.None;
        public AsoPlaylist autoplayPlaylist;
        public AsoRepeat defaultRepeat = AsoRepeat.None;
        public bool defaultShuffle;
        public AsoBackendChoice defaultBackend = AsoBackendChoice.Auto;
        public bool preferUnityForFiles = true;
        [Range(0f, 30f)] public float viewerWait = (float)AsoK.DEF_VIEWER_WAIT;

        public bool defaultLocked;
        public AsoTier lockTier = AsoTier.Master;
        public bool masterCounts = true;
        public bool instanceOwnerCounts = true;
        public string[] allowlistNames = new string[0];
        public AsoTier grantTier = AsoTier.Master;
        // Indexed by AsoK.ACT_*. Default or a missing entry means the tier from AsoPerm.DefaultTier.
        public AsoActionTier[] actionTiersUnlocked = DefaultTiers();
        public AsoActionTier[] actionTiersLocked = DefaultTiers();
        public AsoDomainFilter domainFilterMode = AsoDomainFilter.Off;
        public string[] domainList = new string[0];
        public bool lockedAllowsEnqueue;
        public bool queueRemoveOnLeave;
        public AsoTransferRule transferRule = AsoTransferRule.Open;
        public AsoTier rollCallTier = AsoTier.Master;

        [Range(64, 1024)] public int maxUrlLength = 512;
        [Range(64, 256)] public int maxSubtitleUrlLength = 256;
        [Range(1, 64)] public int queueCap = 24;
        [Range(0, 32)] public int historyCap = 8;
        [Range(2000, 10000)] public int queueByteBudget = 6000;
        [Range(500, 4000)] public int historyByteBudget = 2000;
        [Min(0)] public int queuePerPlayerLimit;
        [Range(0.25f, 2f)] public float speedMin = 0.25f;
        [Range(0.25f, 2f)] public float speedMax = 2f;

        public int defaultMaxResolution = 1080;
        public int defaultMaxResolutionMobile = 720;
        public bool defaultLowLatency;

        [Range(0f, 1f)] public float defaultVolume = 0.5f;
        public bool defaultSpatialAudio = true;
        public AudioSource[] bgmSources = new AudioSource[0];
        [Min(0f)] public float bgmFadeSeconds = 1.5f;
        [Min(0f)] public float bgmResumeDelay = 3f;
        public bool muteAudioLinkDuringSilence = true;

        public bool publishGlobals = true;
        public bool publishGlobalsMobile;
        public bool outputAlwaysLive;
        public CustomRenderTexture outputTexture;
        public CustomRenderTexture globalTexture;
        public CustomRenderTexture rawTexture;
        public AsoOutputAspect outputAspect = AsoOutputAspect.Auto;
        public float outputAspectCustom = 16f / 9f;
        public AsoMipmaps outputMipmaps = AsoMipmaps.Auto;
        // Indexed by AsoK.TEX_*.
        public Texture[] stateTextures = new Texture[6];
        public AsoFit defaultFit = AsoFit.Contain;
        public bool matchVideoResolution;
        [Min(0f)] public float giInterval = 0.2f;

        public AsoTheme theme = new AsoTheme();
        public bool subtitlesDefaultOn;
        public bool automaticTitles = true;
        public bool showLink = true;
        public string persistenceScope = "";
        public AsoLanguages languages = AsoLanguages.All;

        public AsoListener[] listeners = new AsoListener[0];
        public AsoHook[] hooks = new AsoHook[0];
        public AsoUrlFilter[] urlFilters = new AsoUrlFilter[0];

        public bool debugPanel;
        [Min(0f)] public float nearRadius = 15f;
        [Min(0f)] public float shortcutRadius = 10f;
        public AsoTiming timing = new AsoTiming();

        private static AsoActionTier[] DefaultTiers()
        {
            AsoActionTier[] tiers = new AsoActionTier[AsoK.ACT_COUNT];
            for (int i = 0; i < tiers.Length; i++) tiers[i] = AsoActionTier.Default;
            return tiers;
        }
    }
}
