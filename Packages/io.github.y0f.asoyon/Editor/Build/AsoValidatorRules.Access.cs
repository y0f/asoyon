// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Asoyon.Core;
using UnityEngine;

namespace Asoyon.Editor
{
    public static partial class AsoValidatorRules
    {
        // Bytes of the scalars and array headers in the core state.
        private const int CoreBase = 120;

        private static void Names(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                string[] names = config.allowlistNames ?? new string[0];
                string[] clean = names.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()).Distinct().ToArray();
                if (clean.Length == names.Length) continue;
                scene.Warn("ASO0030", AsoConfigTab.Permissions, config, config, "The allowlist has a line that is empty or twice in it. A name may be missing.", "Clean up", () => AsoValidatorFixes.Change(config, () => config.allowlistNames = clean));
            }
        }

        // Checks who can use the lock while the player is locked.
        private static void Locks(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                int tier = AsoBakePlayer.Tiers(config, AsoBakePlayer.Ints(config))[AsoK.ACT_COUNT + AsoK.ACT_LOCK];
                bool named = config.allowlistNames != null && config.allowlistNames.Any(name => !string.IsNullOrWhiteSpace(name));
                if (named || tier == AsoK.TIER_EVERYONE) continue;
                bool owner = config.instanceOwnerCounts && tier <= AsoK.TIER_INSTANCE_OWNER;
                bool master = config.masterCounts && tier <= AsoK.TIER_MASTER;
                Action open = () => AsoValidatorFixes.Open(config, AsoConfigTab.Permissions);
                if (config.defaultLocked && !owner && !master)
                {
                    scene.Warn("ASO0033", AsoConfigTab.Permissions, config, config, "'" + config.name + "' starts locked and nobody can unlock it. Add your VRChat name to the allowlist.", "Open Permissions", open);
                }
                else if (tier == AsoK.TIER_INSTANCE_OWNER || owner && !master)
                {
                    scene.Warn("ASO0031", AsoConfigTab.Permissions, config, config, "Only the owner of the instance can unlock '" + config.name + "'. Public and group instances have no owner. Add your VRChat name to the allowlist or let the instance master unlock it.", "Open Permissions", open);
                }
            }
        }

        private static void Limits(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                List<string> wrong = typeof(AsoConfig).GetFields().Where(field => Limited(field, config) != null).Select(field => UnityEditor.ObjectNames.NicifyVariableName(field.Name)).ToList();
                if (config.speedMin > config.speedMax) wrong.Add("Speed Min and Speed Max are the wrong way round");
                if (CoreBytes(config) > AsoK.CORE_BUDGET) wrong.Add("the longest links together take " + CoreBytes(config) + " of " + AsoK.CORE_BUDGET + " bytes");
                if (wrong.Count == 0) continue;
                scene.Error("ASO0032", AsoConfigTab.Advanced, config, config, "Settings of '" + config.name + "' outside their limits: " + string.Join(", ", wrong) + ".", "Bring within limits", () => AsoValidatorFixes.Change(config, () => Clamp(config)));
            }
        }

        private static void Clamp(AsoConfig config)
        {
            foreach (FieldInfo field in typeof(AsoConfig).GetFields())
            {
                object value = Limited(field, config);
                if (value != null) field.SetValue(config, value);
            }
            if (config.speedMin <= config.speedMax) return;
            float slowest = config.speedMax;
            config.speedMax = config.speedMin;
            config.speedMin = slowest;
        }

        // The nearest value the inspector allows, or null when the field is within its limits.
        private static object Limited(FieldInfo field, AsoConfig config)
        {
            RangeAttribute range = field.GetCustomAttribute<RangeAttribute>();
            MinAttribute least = field.GetCustomAttribute<MinAttribute>();
            if (range == null && least == null) return null;
            float value = Convert.ToSingle(field.GetValue(config));
            float allowed = range != null ? Mathf.Clamp(value, range.min, range.max) : Mathf.Max(value, least.min);
            // NaN never equals itself, so it does not return here.
            if (value == allowed) return null;
            if (float.IsNaN(allowed)) allowed = range != null ? range.min : least.min;
            return Convert.ChangeType(allowed, field.FieldType);
        }

        // The largest core state in bytes that the settings allow.
        public static int CoreBytes(AsoConfig config)
        {
            return CoreBase + 2 * Longest(config.maxUrlLength) + Longest(AsoK.TITLE_MAX) + AsoK.SUB_URL_MAX * (Longest(config.maxSubtitleUrlLength) + Longest(AsoK.LANG_MAX) + sizeof(int)) + AsoK.GRANT_MAX * sizeof(int);
        }

        private static int Longest(int characters)
        {
            return AsoQueue.SyncBytes(new string('x', Mathf.Clamp(characters, 0, 1 << 20)));
        }

        private static void Sites(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config).Where(config => config.domainFilterMode != AsoDomainFilter.Off && config.domainList != null))
            {
                for (int i = 0; i < config.domainList.Length; i++)
                {
                    string rule = config.domainList[i];
                    if (string.IsNullOrWhiteSpace(rule) || AsoDomainRule.IsValid(rule)) continue;
                    int index = i;
                    string suggestion = AsoDomainRule.Suggest(rule);
                    string message = "'" + rule + "' in the link filter matches nothing. A site is only its name, such as youtube.com.";
                    if (AsoDomainRule.IsValid(suggestion)) scene.Error("ASO0034", AsoConfigTab.Permissions, config, config, message, "Use " + suggestion, () => AsoValidatorFixes.Change(config, () => config.domainList[index] = suggestion));
                    else scene.Error("ASO0034", AsoConfigTab.Permissions, config, config, message, "Remove it", () => AsoValidatorFixes.Change(config, () => config.domainList = config.domainList.Where((item, k) => k != index).ToArray()));
                }
            }
        }
    }
}
