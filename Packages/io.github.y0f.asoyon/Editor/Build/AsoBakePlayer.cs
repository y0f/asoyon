// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Asoyon.Core;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    public static class AsoBakePlayer
    {
        public static void Bake(AsoPlayerParts parts, AsoSceneLinks.Links links, AsoLoadScheduler scheduler)
        {
            AsoConfig config = parts.Config;
            AsoPlayer player = parts.Player;

            Connect(parts, links);
            player.backends = new AsoBackend[] { parts.Unity, parts.AVPro };
            player.scheduler = scheduler;
            player.listeners = links.Listeners.ToArray();
            player.hooks = Present(config.hooks);
            player.urlFilters = Present(config.urlFilters);
            player.defaultUrl = Url(config.defaultUrl);
            player.defaultUrlMobile = Url(config.defaultUrlMobile);
            player.cfgI = Ints(config);
            player.cfgD = Doubles(config);
            player.cfgTiers = Tiers(config, player.cfgI);
            player.cfgAllowNames = Lines(config.allowlistNames);
            player.cfgDomains = Lines(config.domainList);
            player.cfgTrustedHosts = AsoTrustedHosts.Load();
            player.screenAnchors = Anchors(parts, links);

            parts.Diagnostics.panelEnabled = config.debugPanel;
            parts.Diagnostics.version = AsoAssets.Version;
        }

        // Sets every public field whose type is one of the player's own behaviours. Each type occurs once per player.
        private static void Connect(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            foreach (UdonSharpBehaviour behaviour in parts.Own.Concat(links.Receivers()))
            {
                foreach (FieldInfo field in behaviour.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
                {
                    UdonSharpBehaviour neighbour = Array.Find(parts.Own, own => own.GetType() == field.FieldType);
                    if (neighbour != null) field.SetValue(behaviour, neighbour);
                }
            }
        }

        public static int[] Ints(AsoConfig config)
        {
            int[] values = new int[AsoK.CI_COUNT];
            values[AsoK.CI_AUTOPLAY] = (int)config.autoplay;
            values[AsoK.CI_AUTOPLAY_LIST] = Array.IndexOf(AsoBakeContent.InWorld(config), config.autoplayPlaylist);
            values[AsoK.CI_DEFAULT_REPEAT] = (int)config.defaultRepeat;
            values[AsoK.CI_DEFAULT_SHUFFLE] = Flag(config.defaultShuffle);
            values[AsoK.CI_DEFAULT_BACKEND] = (int)config.defaultBackend;
            values[AsoK.CI_PREFER_UNITY_FILES] = Flag(config.preferUnityForFiles);
            values[AsoK.CI_DEFAULT_LOCKED] = Flag(config.defaultLocked);
            values[AsoK.CI_LOCK_TIER] = (int)config.lockTier;
            values[AsoK.CI_MASTER_COUNTS] = Flag(config.masterCounts);
            values[AsoK.CI_INSTANCE_OWNER_COUNTS] = Flag(config.instanceOwnerCounts);
            values[AsoK.CI_GRANT_TIER] = (int)config.grantTier;
            values[AsoK.CI_DOMAIN_MODE] = (int)config.domainFilterMode;
            values[AsoK.CI_MAX_URL] = config.maxUrlLength;
            values[AsoK.CI_MAX_SUB_URL] = config.maxSubtitleUrlLength;
            values[AsoK.CI_QUEUE_CAP] = config.queueCap;
            values[AsoK.CI_HISTORY_CAP] = config.historyCap;
            values[AsoK.CI_QUEUE_BYTES] = config.queueByteBudget;
            values[AsoK.CI_HISTORY_BYTES] = config.historyByteBudget;
            values[AsoK.CI_QUEUE_PER_PLAYER] = config.queuePerPlayerLimit;
            values[AsoK.CI_ROLL_CALL_TIER] = (int)config.rollCallTier;
            values[AsoK.CI_LOCKED_ALLOWS_ENQUEUE] = Flag(config.lockedAllowsEnqueue);
            values[AsoK.CI_QUEUE_REMOVE_ON_LEAVE] = Flag(config.queueRemoveOnLeave);
            values[AsoK.CI_TRANSFER_RULE] = (int)config.transferRule;
            values[AsoK.CI_OUT_TICKS] = config.timing.outTicks;
            values[AsoK.CI_MISS_LIMIT] = config.timing.missLimit;
            values[AsoK.CI_REQ_RETRIES] = config.timing.reqRetries;
            values[AsoK.CI_DRIFT_SEEK_MAX] = config.timing.driftSeekMax;
            return values;
        }

        public static double[] Doubles(AsoConfig config)
        {
            AsoTiming t = config.timing;
            double[] values = new double[AsoK.CD_COUNT];
            values[AsoK.CD_TICK_ACTIVE] = t.tickActive;
            values[AsoK.CD_TICK_IDLE] = t.tickIdle;
            values[AsoK.CD_DISC_LEAD] = t.discLead;
            values[AsoK.CD_START_MAX_WAIT] = t.startMaxWait;
            values[AsoK.CD_READY_GRACE] = t.readyGrace;
            values[AsoK.CD_MIN_RESOLVE] = t.minResolve;
            values[AsoK.CD_FAIL_QUIET] = t.failQuiet;
            values[AsoK.CD_FAIL_SKIP_CAP] = t.failSkipCap;
            values[AsoK.CD_TALLY_REBUILD] = t.tallyRebuild;
            values[AsoK.CD_REPORT_REPEAT] = t.reportRepeat;
            values[AsoK.CD_FAIL_REPEAT] = t.failRepeat;
            values[AsoK.CD_REPORT_REFRESH] = t.reportRefresh;
            values[AsoK.CD_REPORT_JITTER] = t.reportJitter;
            values[AsoK.CD_DURATION_OWNER_WAIT] = t.durationOwnerWait;
            values[AsoK.CD_DURATION_STABLE] = t.durationStable;
            values[AsoK.CD_LIVE_EDGE] = t.liveEdge;
            values[AsoK.CD_END_GRACE] = t.endGrace;
            values[AsoK.CD_END_WAIT] = t.endWait;
            values[AsoK.CD_END_STICKY] = t.endSticky;
            values[AsoK.CD_APPLY_EPS] = t.applyEps;
            values[AsoK.CD_SEEK_SETTLE] = t.seekSettle;
            values[AsoK.CD_TOL_UNITY] = t.tolUnity;
            values[AsoK.CD_TOL_AVPRO] = t.tolAvpro;
            values[AsoK.CD_TOL_MAX] = t.tolMax;
            values[AsoK.CD_SEEK_COOLDOWN] = t.seekCooldown;
            values[AsoK.CD_DRIFT_SEEK_WINDOW] = t.driftSeekWindow;
            values[AsoK.CD_TIMER_LATE] = t.timerLate;
            values[AsoK.CD_SLOT_WATCHDOG] = t.slotWatchdog;
            values[AsoK.CD_SEEK_LEAD_MAX] = t.seekLeadMax;
            values[AsoK.CD_END_SKIP_WINDOW] = t.endSkipWindow;
            values[AsoK.CD_END_EPS] = t.endEps;
            values[AsoK.CD_STALL_RELOAD] = t.stallReload;
            values[AsoK.CD_LOAD_TIMEOUT] = t.loadTimeout;
            values[AsoK.CD_HEALTHY_RESET] = t.healthyReset;
            values[AsoK.CD_LOAD_DEBOUNCE] = t.loadDebounce;
            values[AsoK.CD_AUDIO_ONLY_WAIT] = t.audioOnlyWait;
            values[AsoK.CD_WRAP_MIN] = t.wrapMin;
            values[AsoK.CD_SHORT_LOOP] = t.shortLoop;
            values[AsoK.CD_AB_MIN] = t.abMin;
            values[AsoK.CD_REANCHOR_AFTER] = t.reanchorAfter;
            values[AsoK.CD_BEAT_INTERVAL] = t.beatInterval;
            values[AsoK.CD_OWNER_SILENT] = t.ownerSilent;
            values[AsoK.CD_OWNER_MISSING_HOLD] = t.ownerMissingHold;
            values[AsoK.CD_SUSPEND_DEBOUNCE] = t.suspendDebounce;
            values[AsoK.CD_RANK_STAGGER] = t.rankStagger;
            values[AsoK.CD_RANK_SPREAD] = t.rankSpread;
            values[AsoK.CD_ELIGIBLE_AGE] = t.eligibleAge;
            values[AsoK.CD_CLAIM_CONFIRM] = t.claimConfirm;
            values[AsoK.CD_LOCAL_GAP] = t.localGap;
            values[AsoK.CD_WAKE_HOLD] = t.wakeHold;
            values[AsoK.CD_SETTLE_FALLBACK] = t.settleFallback;
            values[AsoK.CD_PARTIAL_FALLBACK] = t.partialFallback;
            values[AsoK.CD_HOLLOW_DELAY] = t.hollowDelay;
            values[AsoK.CD_CONFIRM_TIMEOUT] = t.confirmTimeout;
            values[AsoK.CD_ACK_TIMEOUT] = t.ackTimeout;
            values[AsoK.CD_REQ_EXPIRY] = t.reqExpiry;
            values[AsoK.CD_CONFIRM_WAIT] = t.confirmWait;
            values[AsoK.CD_SYNC_PLEASE_MIN] = t.syncPleaseMin;
            values[AsoK.CD_SYNC_CHECK_DELAY] = t.syncCheckDelay;
            values[AsoK.CD_QUEUE_SER_MIN] = t.queueSerMin;
            // Cast through decimal: 0.3f cast directly to double is 0.30000001192.
            values[AsoK.CD_VIEWER_WAIT] = (double)(decimal)config.viewerWait;
            values[AsoK.CD_SPEED_MIN] = (double)(decimal)config.speedMin;
            values[AsoK.CD_SPEED_MAX] = (double)(decimal)config.speedMax;
            values[AsoK.CD_NEAR_RADIUS] = (double)(decimal)config.nearRadius;
            return values;
        }

        // Unlocked tiers first, then locked tiers.
        public static int[] Tiers(AsoConfig config, int[] cfgI)
        {
            int grantUnlocked = Tier(config.actionTiersUnlocked, cfgI, AsoK.ACT_GRANT, false);
            int grantLocked = Tier(config.actionTiersLocked, cfgI, AsoK.ACT_GRANT, true);
            // A grant given while unlocked still counts after locking, so the lowest of the two levels decides.
            int[] rules = (int[])cfgI.Clone();
            rules[AsoK.CI_GRANT_TIER] = Math.Min(grantUnlocked, grantLocked);

            int[] tiers = new int[2 * AsoK.ACT_COUNT];
            for (int action = 0; action < AsoK.ACT_COUNT; action++)
            {
                tiers[action] = Tier(config.actionTiersUnlocked, rules, action, false);
                tiers[AsoK.ACT_COUNT + action] = Tier(config.actionTiersLocked, rules, action, true);
            }
            tiers[AsoK.ACT_GRANT] = grantUnlocked;
            tiers[AsoK.ACT_COUNT + AsoK.ACT_GRANT] = grantLocked;
            return tiers;
        }

        private static int Tier(AsoActionTier[] row, int[] cfgI, int action, bool locked)
        {
            if (row != null && action < row.Length && row[action] != AsoActionTier.Default) return (int)row[action];
            int[] state = new int[AsoK.I_FLAGS + 1];
            if (locked) state[AsoK.I_FLAGS] = AsoK.F_LOCKED;
            object[] bag = new object[AsoK.BAG_COUNT];
            bag[AsoK.BAG_I] = state;
            bag[AsoK.BAG_CFG_I] = cfgI;
            int tier = AsoK.TIER_EVERYONE;
            while (tier < AsoK.TIER_ALLOWLIST && AsoPerm.Check(bag, action, tier, false) != AsoK.RES_OK) tier++;
            return tier;
        }

        private static Transform[] Anchors(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            // An audio-only player has no screen, so distance is measured to the player itself.
            if (links.Screens.Count == 0) return new[] { parts.Config.transform };
            return links.Screens.Select(screen => screen.transform).ToArray();
        }

        public static T[] Present<T>(T[] items) where T : UnityEngine.Object
        {
            return items == null ? new T[0] : items.Where(item => item != null).Distinct().ToArray();
        }

        public static VRCUrl Url(VRCUrl url)
        {
            return url ?? new VRCUrl("");
        }

        private static string[] Lines(string[] lines)
        {
            return lines == null ? new string[0] : lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).Distinct().ToArray();
        }

        private static int Flag(bool value)
        {
            return value ? 1 : 0;
        }
    }
}
