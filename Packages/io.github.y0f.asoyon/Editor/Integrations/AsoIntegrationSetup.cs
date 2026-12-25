// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Connects a player to lighting and sound packages at edit time. This works because its textures and speakers
    // stay the same objects at runtime.
    public static class AsoIntegrationSetup
    {
        public static readonly AsoAudioLinkSetup AudioLink = new AsoAudioLinkSetup();
        public static readonly AsoLtcgiSetup Ltcgi = new AsoLtcgiSetup();
        public static readonly AsoLightVolumesSetup LightVolumes = new AsoLightVolumesSetup();
        public static readonly AsoVrslSetup Vrsl = new AsoVrslSetup();

        public static readonly AsoIntegration[] All = { AudioLink, Ltcgi, LightVolumes, Vrsl };

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            AsoPlayerTextures.Replaced += Follow;
        }

        // One undo step. A failed setup reverts the scene.
        public static bool Setup(AsoIntegration package, AsoConfig config)
        {
            int group = Begin("Set up " + package.Name);
            package.Report(config, null);
            try
            {
                package.Setup(config);
                Undo.CollapseUndoOperations(group);
                return true;
            }
            catch (Exception failure)
            {
                Undo.RevertAllDownToGroup(group);
                package.Report(config, failure.Message);
                if (failure is AsoForeign.Unsupported) Debug.LogError("[asoyon] " + package.Name + ": " + failure.Message, config);
                else Debug.LogException(failure, config);
                return false;
            }
        }

        public static void SetupAll(AsoConfig config)
        {
            int group = Begin("Set up integrations");
            foreach (AsoIntegration package in All.Where(package => package.Installed)) Setup(package, config);
            Undo.SetCurrentGroupName("Set up integrations");
            Undo.CollapseUndoOperations(group);
        }

        // Starts a new undo group, so earlier changes stay a separate step.
        private static int Begin(string name)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(name);
            return Undo.GetCurrentGroup();
        }

        // Call after the wiring: size and mipmaps depend on who reads the texture.
        public static void FitOutput(AsoConfig config)
        {
            if (!AsoPlayerTextures.Matches(config)) AsoPlayerTextures.Apply(config);
        }

        private static void Follow(AsoConfig config, Texture from, Texture to)
        {
            foreach (AsoIntegration package in All.Where(package => package.Installed)) package.Follow(config, from, to);
        }

        public static AsoConfig OwnerOf(AsoConfig among, Object texture)
        {
            List<AsoConfig> players = AsoSceneProcessor.InScene<AsoConfig>(among.gameObject.scene);
            return texture == null ? null : players.FirstOrDefault(player => AsoPlayerTextures.Output(player) == texture || AsoPlayerTextures.Raw(player) == texture);
        }
    }
}
