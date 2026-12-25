// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asoyon.Editor
{
    // VRSL finds some of its assets by name, so do not rename or change them.
    public sealed class AsoVrslSetup : AsoIntegration
    {
        public const string DmxQuad = "DMX-Screen";
        public const string DmxMaterial = AsoAssets.Pkg + "/Runtime/Materials/asoyon DMX.mat";

        public override string Name => "VRSL";
        public override string Type => "VRSL.VRSL_LocalUIControlPanel";
        public override string Purpose => "Stage lights follow the video.";

        public override List<string> Missing(AsoConfig config)
        {
            List<string> open = new List<string>();
            foreach (Component panel in Panels(config).Where(panel => !AsoForeign.Is(panel, "videoSampleTargetTexture", AsoPlayerTextures.Output(config))))
            {
                AsoConfig other = AsoIntegrationSetup.OwnerOf(config, AsoForeign.Get(panel, "videoSampleTargetTexture").objectReferenceValue);
                open.Add(other != null ? "The stage lights take their colours from '" + other.name + "'." : "The stage lights do not take their colours from this player.");
            }
            foreach (Renderer quad in Quads(SceneOf(config)).Where(quad => Shown(quad) != AsoPlayerTextures.Raw(config))) open.Add("The DMX reader '" + quad.transform.parent.name + "' does not read the video of this player.");
            return open;
        }

        public override List<string> Notes(AsoConfig config)
        {
            List<string> notes = new List<string>();
            if (Panels(config).Count == 0) notes.Add("This scene has no VRSL control panel. Add the prefab VRSL-LocalUIControlPanel first.");
            if (Quads(SceneOf(config)).Length == 0) notes.Add("To control lights with DMX data inside a video, add one of the VRSL-DMXTextureReader prefabs.");
            return notes;
        }

        public override void Setup(AsoConfig config)
        {
            Renderer[] quads = Quads(SceneOf(config));
            if (quads.Length == 0 && Panels(config).Count == 0) return;
            Texture output = OwnOutput(config);
            foreach (Component panel in Panels(config)) AsoForeign.Set(panel, "videoSampleTargetTexture", output);
            if (quads.Length == 0) return;
            if (config.rawTexture == null)
            {
                Record(config, "Turn on DMX");
                config.rawTexture = AsoAssets.Load<CustomRenderTexture>(AsoAssets.RawTexture);
                Changed(config);
            }
            foreach (Renderer quad in quads) Show(quad, config);
        }

        public override bool Uses(AsoConfig config)
        {
            return Panels(config).Any(panel => AsoForeign.Is(panel, "videoSampleTargetTexture", AsoPlayerTextures.Output(config))) || Quads(SceneOf(config)).Any(quad => Shown(quad) == AsoPlayerTextures.Raw(config));
        }

        // Matches the packaged material and the copies MaterialOf makes for players with their own textures.
        public static bool IsReader(Material material)
        {
            return material != null && material.name.EndsWith(" DMX", StringComparison.Ordinal) && material.shader == AsoAssets.Load<Material>(DmxMaterial).shader;
        }

        public static void Show(Renderer quad, AsoConfig config)
        {
            if (Shown(quad) == AsoPlayerTextures.Raw(config)) return;
            Record(quad, "Read DMX from the video");
            Material[] materials = quad.sharedMaterials;
            if (materials.Length == 0) materials = new Material[1];
            materials[0] = MaterialOf(config);
            quad.sharedMaterials = materials;
            Changed(quad);
        }

        // The packaged material shows the packaged raw texture, so a player with its own textures needs its own material.
        public static Material MaterialOf(AsoConfig config)
        {
            CustomRenderTexture raw = AsoPlayerTextures.Raw(config);
            Material packaged = AsoAssets.Load<Material>(DmxMaterial);
            if (packaged.mainTexture == raw) return packaged;
            string path = Path.ChangeExtension(AssetDatabase.GetAssetPath(raw), null) + " DMX.mat";
            Material own = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (own == null)
            {
                own = new Material(packaged);
                AssetDatabase.CreateAsset(own, path);
            }
            if (own.mainTexture != raw)
            {
                own.mainTexture = raw;
                EditorUtility.SetDirty(own);
            }
            AssetDatabase.SaveAssetIfDirty(own);
            return own;
        }

        public override void Follow(AsoConfig config, Texture from, Texture to)
        {
            foreach (Component panel in Panels(config)) AsoForeign.Repoint(panel, from, to);
            if (to != AsoPlayerTextures.Raw(config)) return;
            foreach (Renderer quad in Quads(SceneOf(config)).Where(quad => Shown(quad) == from)) Show(quad, config);
        }

        public List<Component> Panels(AsoConfig config)
        {
            return AsoForeign.InScene(SceneOf(config), Type);
        }

        // The quad in front of the camera of VRSL's DMX reader.
        private static Renderer[] Quads(Scene scene)
        {
            return AsoSceneProcessor.InScene<Renderer>(scene).Where(renderer => renderer.name == DmxQuad && renderer.transform.parent != null && renderer.transform.parent.GetComponentInChildren<Camera>(true) != null).ToArray();
        }

        public static Texture Shown(Renderer quad)
        {
            Material material = quad.sharedMaterial;
            return material != null && material.HasProperty("_MainTex") ? material.mainTexture : null;
        }
    }
}
