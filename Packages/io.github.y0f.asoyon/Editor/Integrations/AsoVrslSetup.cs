// asoyon by y0f (jonathan)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // VRSL finds some of its assets by name, so none of them is renamed or changed.
    public sealed class AsoVrslSetup : AsoIntegration
    {
        public const string DmxQuad = "DMX-Screen";
        public const string DmxMaterial = AsoAssets.Pkg + "/Runtime/Materials/asoyon DMX.mat";

        public override string Name => "VRSL";
        public override string Type => "VRSL.VRSL_LocalUIControlPanel";
        public override string Purpose => "Stage lights follow the video.";

        public override List<string> Open(AsoConfig config)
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

        // The packaged material or the one a player with its own textures got.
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

        // The material of the package shows the raw texture of the package. A player with its own textures has its own material too.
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

        // The quad in front of the camera of VRSL's reader.
        private static Renderer[] Quads(Scene scene)
        {
            return AsoSceneProcessor.InScene<Renderer>(scene).Where(renderer => renderer.name == DmxQuad && renderer.transform.parent != null && renderer.transform.parent.GetComponentInChildren<Camera>(true) != null).ToArray();
        }

        public static Texture Shown(Renderer quad)
        {
            Material material = quad.sharedMaterial;
            return material != null && material.HasProperty("_MainTex") ? material.mainTexture : null;
        }

        // The raw texture costs a pass over the whole picture in every frame, so a player draws it only when something in the scene reads it.
        public static bool ReadsRaw(Scene scene, Texture raw)
        {
            HashSet<Object> seen = new HashSet<Object>();
            foreach (Renderer renderer in AsoSceneProcessor.InScene<Renderer>(scene))
            {
                if (renderer.sharedMaterials.Any(material => Reaches(material, raw, seen))) return true;
            }
            foreach (MonoBehaviour behaviour in AsoSceneProcessor.InScene<MonoBehaviour>(scene))
            {
                if (behaviour == null || (behaviour.GetType().Namespace ?? "").StartsWith("Asoyon", StringComparison.Ordinal)) continue;
                SerializedProperty property = new SerializedObject(behaviour).GetIterator();
                while (property.Next(property.propertyType == SerializedPropertyType.Generic))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference && Reaches(property.objectReferenceValue, raw, seen)) return true;
                }
            }
            return false;
        }

        // Directly, through a material, or through the material of another custom render texture.
        private static bool Reaches(Object item, Texture raw, HashSet<Object> seen)
        {
            if (item == null || !seen.Add(item)) return false;
            if (item == raw) return true;
            if (item is CustomRenderTexture texture) return Reaches(texture.material, raw, seen) || Reaches(texture.initializationMaterial, raw, seen);
            return item is Material material && material.GetTexturePropertyNames().Any(name => Reaches(material.GetTexture(name), raw, seen));
        }
    }
}
