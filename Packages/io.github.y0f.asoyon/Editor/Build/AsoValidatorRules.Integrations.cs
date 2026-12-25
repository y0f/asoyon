// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Video.Components.Base;

namespace Asoyon.Editor
{
    public static partial class AsoValidatorRules
    {
        private static void AudioLink(AsoValidatorScene scene)
        {
            Connected(scene, "ASO0040", AsoIntegrationSetup.AudioLink, () =>
            {
                Component link = AsoIntegrationSetup.AudioLink.InSceneOf(scene.First);
                if (link == null) return;
                AsoConfig[] claiming = scene.Players.Select(parts => parts.Config).Where(AsoAudioLinkSetup.Claims).ToArray();
                if (claiming.Length > 1)
                {
                    foreach (AsoConfig chosen in claiming)
                    {
                        scene.Warn("ASO0046", AsoConfigTab.Integrations, chosen, chosen, claiming.Length + " players are connected to the same AudioLink. It can hear one of them. Pick '" + chosen.name + "'?", "Pick this one", Connect(AsoIntegrationSetup.AudioLink, chosen));
                    }
                    return;
                }
                AsoConfig open = (claiming.Length > 0 ? claiming : scene.Players.Select(parts => parts.Config)).FirstOrDefault(config => AsoIntegrationSetup.AudioLink.Missing(config).Count > 0);
                if (open == null) return;
                scene.Warn("ASO0040", AsoConfigTab.Integrations, open, link, claiming.Length > 0 ? "AudioLink is not fully connected to '" + open.name + "'. " + AsoIntegrationSetup.AudioLink.Missing(open)[0]
                    : "The scene has AudioLink, but it does not hear '" + open.name + "', so nothing reacts to the video.", "Connect", Connect(AsoIntegrationSetup.AudioLink, open));
            });
        }

        private static void Ltcgi(AsoValidatorScene scene)
        {
            Connected(scene, "ASO0041", AsoIntegrationSetup.Ltcgi, () =>
            {
                Component controller = AsoIntegrationSetup.Ltcgi.InSceneOf(scene.First);
                if (controller == null) return;
                AsoConfig shown = scene.Players.Select(parts => parts.Config).FirstOrDefault(AsoIntegrationSetup.Ltcgi.Uses);
                if (shown == null)
                {
                    scene.Warn("ASO0041", AsoConfigTab.Integrations, scene.First, controller, "LTCGI does not use the video of '" + scene.First.name + "', so reflections do not show it.", "Connect", Connect(AsoIntegrationSetup.Ltcgi, scene.First));
                    return;
                }
                if (AsoPlayerTextures.Output(shown).useMipMap || !AsoLtcgiSetup.NeedsMipmaps(controller, scene.Mobile)) return;
                scene.Report("ASO0042", scene.Mobile ? MessageType.Error : MessageType.Warning, AsoConfigTab.Integrations, shown, controller, "LTCGI blurs its reflections with the mipmaps of the video texture, and that texture has none. Reflections will be sharp and flicker.",
                    "Turn on mipmaps", () => AsoValidatorFixes.UseMipmaps(shown));
            });
        }

        private static void LightVolumes(AsoValidatorScene scene)
        {
            Connected(scene, "ASO0043", AsoIntegrationSetup.LightVolumes, () =>
            {
                foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
                {
                    foreach (Component light in AsoIntegrationSetup.LightVolumes.Frozen(config))
                    {
                        scene.Error("ASO0043", AsoConfigTab.Integrations, config, light, "The light '" + light.name + "' takes its colours from the video, but it is not set to follow it. It would keep the first picture.", "Follow the video", Connect(AsoIntegrationSetup.LightVolumes, config));
                    }
                }
            });
        }

        private static void Vrsl(AsoValidatorScene scene)
        {
            Connected(scene, "ASO0044", AsoIntegrationSetup.Vrsl, () =>
            {
                foreach (Component panel in AsoIntegrationSetup.Vrsl.Panels(scene.First).Where(panel => AsoForeign.Is(panel, "videoSampleTargetTexture", null)))
                {
                    scene.Warn("ASO0044", AsoConfigTab.Integrations, scene.First, panel, "VRSL has no video texture, so its lights cannot take colours from the video.", "Connect", Connect(AsoIntegrationSetup.Vrsl, scene.First));
                }
            });
            // The DMX screen may exist without the control panel.
            if (scene.Players.Count == 0) return;
            HashSet<Texture> raw = new HashSet<Texture>(scene.Players.Select(parts => AsoPlayerTextures.Raw(parts.Config)));
            foreach (Renderer screen in AsoSceneProcessor.InScene<Renderer>(scene.Scene).Where(screen => AsoVrslSetup.IsReader(screen.sharedMaterial) && !raw.Contains(AsoVrslSetup.Shown(screen))))
            {
                scene.Error("ASO0045", AsoConfigTab.Integrations, scene.First, screen, "The DMX screen '" + screen.name + "' shows no raw video of a player, so VRSL reads nothing from it.", "Connect", () => AsoVrslSetup.Show(screen, scene.First));
            }
        }

        // An unsupported version of a package becomes a finding and does not stop the check.
        private static void Connected(AsoValidatorScene scene, string code, AsoIntegration package, Action rule)
        {
            if (scene.Players.Count == 0 || !package.Installed) return;
            try
            {
                rule();
            }
            catch (AsoForeign.Unsupported failure)
            {
                scene.Warn(code, AsoConfigTab.Integrations, scene.First, null, package.Name + ": " + failure.Message);
            }
        }

        private static Action Connect(AsoIntegration package, AsoConfig config)
        {
            return () => AsoIntegrationSetup.Setup(package, config);
        }

        // Every other player needs a video component of the SDK.
        private static void OtherPlayers(AsoValidatorScene scene)
        {
            if (scene.Players.Count == 0) return;
            BaseVRCVideoPlayer[] found = scene.Behaviours.OfType<BaseVRCVideoPlayer>().Where(video => video.isActiveAndEnabled && video.GetComponentInParent<AsoConfig>(true) == null).ToArray();
            if (found.Length == 0) return;
            scene.Warn("ASO0062", AsoConfigTab.Advanced, null, found[0], "'" + found[0].name + "'" + (found.Length > 1 ? " and " + (found.Length - 1) + " more play" : " plays") + " videos next to asoyon. VRChat allows one video load every five seconds for everything together, so they can make each other fail.");
        }
    }
}
