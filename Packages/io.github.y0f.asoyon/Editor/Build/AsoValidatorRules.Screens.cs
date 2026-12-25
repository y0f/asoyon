// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    public static partial class AsoValidatorRules
    {
        private const string BlitShader = "asoyon/Blit";

        private static void SharedTextures(AsoValidatorScene scene)
        {
            Dictionary<UnityEngine.Object, AsoConfig> taken = new Dictionary<UnityEngine.Object, AsoConfig>();
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                UnityEngine.Object[] own = AsoPlayerTextures.Textures(config).Distinct().ToArray();
                UnityEngine.Object shared = own.FirstOrDefault(taken.ContainsKey);
                if (shared != null)
                {
                    scene.Error("ASO0006", AsoConfigTab.Screens, config, config, "'" + config.name + "' and '" + taken[shared].name + "' draw into the same texture, so one shows the video of the other.",
                        "Make own copies", () => AsoPlayerTextures.MakeOwn(config));
                }
                foreach (UnityEngine.Object texture in own.Where(texture => !taken.ContainsKey(texture))) taken.Add(texture, config);
            }
        }

        private static void Globals(AsoValidatorScene scene)
        {
            AsoConfig[] publishers = scene.Players.Select(parts => parts.Config).Where(config => config.publishGlobals).ToArray();
            if (publishers.Length < 2) return;
            foreach (AsoConfig config in publishers.Skip(1))
            {
                scene.Error("ASO0007", AsoConfigTab.Screens, config, config, "'" + config.name + "' and '" + publishers[0].name + "' both share their video with avatars. There is room for one.",
                    "Keep the first", () => AsoValidatorFixes.Change(config, () => config.publishGlobals = false));
            }
        }

        private static void BrokenTextures(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                SerializedObject data = new SerializedObject(config);
                BrokenTexture(scene, config, data.FindProperty("outputTexture"), "Output");
                BrokenTexture(scene, config, data.FindProperty("globalTexture"), "Global");
                BrokenTexture(scene, config, data.FindProperty("rawTexture"), "Raw");
            }
        }

        // An empty field means the packaged texture, which is valid. A reference to a deleted asset is not empty.
        private static void BrokenTexture(AsoValidatorScene scene, AsoConfig config, SerializedProperty field, string name)
        {
            if (field.objectReferenceValue == null && field.objectReferenceInstanceIDValue == 0) return;
            CustomRenderTexture texture = field.objectReferenceValue as CustomRenderTexture;
            string problem = null;
            if (texture == null) problem = "is missing or is not a Custom Render Texture";
            else if (texture.material == null || texture.material.shader == null || texture.material.shader.name != BlitShader) problem = "does not use a material with the shader " + BlitShader;
            if (problem == null) return;
            string path = field.propertyPath;
            scene.Error("ASO0008", AsoConfigTab.Screens, config, config, "The render texture '" + name + "' " + problem + ", so it stays black.", "Use the default", () =>
            {
                SerializedObject data = new SerializedObject(config);
                // Writing null does not clear a reference to a deleted asset.
                data.FindProperty(path).objectReferenceInstanceIDValue = 0;
                data.ApplyModifiedProperties();
            });
        }

        private static void DirectMaterials(AsoValidatorScene scene)
        {
            foreach (AsoScreen screen in scene.Screens.Where(screen => screen.mode == AsoScreenMode.Direct))
            {
                Renderer renderer = screen.GetComponent<Renderer>();
                if (renderer == null || screen.materialIndex < 0 || screen.materialIndex >= renderer.sharedMaterials.Length) continue;
                Material material = renderer.sharedMaterials[screen.materialIndex];
                // The build puts the packaged material on an empty slot.
                if (material == null || material.shader.name.StartsWith("asoyon/Screen", StringComparison.Ordinal)) continue;
                scene.Warn("ASO0012", AsoConfigTab.Screens, scene.Owner(screen, screen.config), screen, "The screen '" + screen.name + "' is set to Direct, but its material uses the shader " + material.shader.name + ". It will show no video.",
                    "Use Output Texture", () => AsoValidatorFixes.Change(screen, () => screen.mode = AsoScreenMode.OutputTexture));
            }
        }

        private static void TextureShape(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                CustomRenderTexture output = AsoPlayerTextures.Output(config);
                Vector2Int size = AsoPlayerTextures.WantedSize(config);
                bool resize = output.width != size.x || output.height != size.y;
                bool mipmaps = output.useMipMap != AsoPlayerTextures.WantedMipmaps(config) && !scene.Findings.Any(finding => finding.Code == "ASO0042" && finding.Player == config);
                if (resize || mipmaps)
                {
                    string wanted = resize ? "is " + output.width + " x " + output.height + " and should be " + size.x + " x " + size.y : output.useMipMap ? "has mipmaps that nothing uses" : "should have mipmaps";
                    scene.Warn("ASO0047", AsoConfigTab.Screens, config, output, "The shared video texture " + wanted + ".", "Apply", () => AsoPlayerTextures.Apply(config));
                    continue;
                }
                float shape = size.x / (float)size.y;
                foreach (AsoScreen screen in scene.ScreensOf(config).Where(screen => screen.mode == AsoScreenMode.OutputTexture || AsoLtcgiSetup.Emitter(screen) != null))
                {
                    float own = AsoScreenShape.Aspect(screen);
                    if (own <= 0f || Mathf.Abs(own / shape - 1f) <= 0.02f) continue;
                    scene.Warn("ASO0047", AsoConfigTab.Screens, config, screen, "The screen '" + screen.name + "' has another shape than the shared video texture, so the picture is stretched. Give the screens the same proportions, or set this one to Direct.");
                }
            }
        }
    }
}
