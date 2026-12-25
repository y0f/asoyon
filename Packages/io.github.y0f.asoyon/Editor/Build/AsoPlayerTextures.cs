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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Texture size and mipmaps are asset properties, so they are set in edit mode.
    // Package assets are never written: a player that needs other settings gets copies.
    public static class AsoPlayerTextures
    {
        public const string DataFolder = "Assets/AsoyonData";
        public const int Height = 1080;
        public const int MaxSide = 4096;

        // Arguments: the player, its old texture and the copy that replaced it. References to the old one must follow.
        public static event Action<AsoConfig, Texture, Texture> Replaced;

        public static CustomRenderTexture Output(AsoConfig config)
        {
            return config.outputTexture != null ? config.outputTexture : AsoAssets.Load<CustomRenderTexture>(AsoAssets.OutputTexture);
        }

        public static CustomRenderTexture Global(AsoConfig config)
        {
            return config.globalTexture != null ? config.globalTexture : AsoAssets.Load<CustomRenderTexture>(AsoAssets.GlobalTexture);
        }

        public static CustomRenderTexture Raw(AsoConfig config)
        {
            return config.rawTexture != null ? config.rawTexture : AsoAssets.Load<CustomRenderTexture>(AsoAssets.RawTexture);
        }

        public static bool Shared(AsoConfig config)
        {
            foreach (AsoConfig other in AsoSceneProcessor.InScene<AsoConfig>(config.gameObject.scene))
            {
                if (other != config && Textures(other).Intersect(Textures(config)).Any()) return true;
            }
            return false;
        }

        public static Vector2Int WantedSize(AsoConfig config)
        {
            float aspect = 16f / 9f;
            if (config.outputAspect == AsoOutputAspect.Custom && config.outputAspectCustom > 0f) aspect = config.outputAspectCustom;
            if (config.outputAspect == AsoOutputAspect.Auto)
            {
                AsoScreen consumer = Screens(config).FirstOrDefault(screen => screen.mode == AsoScreenMode.OutputTexture || HasLtcgi(screen));
                float shape = consumer != null ? AsoScreenShape.Aspect(consumer) : 0f;
                if (shape > 0f) aspect = shape;
            }
            int width = Mathf.RoundToInt(Height * aspect);
            if (width <= MaxSide) return new Vector2Int(Mathf.Max(width, 16), Height);
            return new Vector2Int(MaxSide, Mathf.Max(Mathf.RoundToInt(MaxSide / aspect), 16));
        }

        public static bool WantedMipmaps(AsoConfig config)
        {
            if (config.outputMipmaps != AsoMipmaps.Auto) return config.outputMipmaps == AsoMipmaps.On;
            return SampledByLighting(config);
        }

        public static bool Matches(AsoConfig config)
        {
            CustomRenderTexture output = Output(config);
            Vector2Int size = WantedSize(config);
            return output.width == size.x && output.height == size.y && output.useMipMap == WantedMipmaps(config);
        }

        // Applies the player's settings to the output texture, on copies if the texture is packaged or shared.
        public static void Apply(AsoConfig config)
        {
            if (Matches(config)) return;
            // Read before MakeOwn: the lighting packages may still refer to the old texture afterwards.
            Vector2Int size = WantedSize(config);
            bool mipmaps = WantedMipmaps(config);
            if (IsPackaged(Output(config)) || Shared(config)) MakeOwn(config);
            CustomRenderTexture output = Output(config);
            Undo.RecordObject(output, "Change output texture");
            output.Release();
            output.width = size.x;
            output.height = size.y;
            output.useMipMap = mipmaps;
            output.autoGenerateMips = mipmaps;
            EditorUtility.SetDirty(output);
            AssetDatabase.SaveAssetIfDirty(output);
        }

        // Also copies the materials that draw into the textures: two textures with one material show the same video.
        public static void MakeOwn(AsoConfig config)
        {
            string folder = SceneFolder(config.gameObject.scene);
            // A shared texture stays with the other player, and so do the references to it.
            bool alone = !Shared(config);
            Texture[] before = { Output(config), Global(config), Raw(config) };
            Undo.RecordObject(config, "Give the player its own textures");
            config.outputTexture = Copy(Output(config), folder, config.name + " Output");
            config.globalTexture = Copy(Global(config), folder, config.name + " Global");
            config.rawTexture = Copy(Raw(config), folder, config.name + " Raw");
            EditorUtility.SetDirty(config);
            PrefabUtility.RecordPrefabInstancePropertyModifications(config);
            if (!alone) return;
            Texture[] after = { config.outputTexture, config.globalTexture, config.rawTexture };
            for (int i = 0; i < before.Length; i++)
            {
                Replaced?.Invoke(config, before[i], after[i]);
                Follow(config.gameObject.scene, before[i], after[i]);
            }
        }

        // Points the scene's scripts and the creator's materials to the new texture; nothing draws into the old one.
        private static void Follow(Scene scene, Texture from, Texture to)
        {
            AsoValidatorFixes.Repoint(scene, from, to);
            IEnumerable<Material> materials = AsoSceneProcessor.InScene<Renderer>(scene).SelectMany(renderer => renderer.sharedMaterials)
                .Concat(AsoSceneProcessor.InScene<Graphic>(scene).Select(graphic => graphic.material));
            foreach (Material material in materials.Where(material => material != null && !IsPackaged(material)).Distinct().ToList())
            {
                foreach (string name in material.GetTexturePropertyNames().Where(name => material.GetTexture(name) == from))
                {
                    Undo.RecordObject(material, "Give the player its own textures");
                    material.SetTexture(name, to);
                    EditorUtility.SetDirty(material);
                }
            }
        }

        public static string SceneFolder(Scene scene)
        {
            return EnsureFolder(string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name);
        }

        // Returns the folder with this name in DataFolder and makes it if needed.
        public static string EnsureFolder(string name)
        {
            string folder = DataFolder + "/" + name;
            if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets", "AsoyonData");
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(DataFolder, name);
            return folder;
        }

        public static bool IsPackaged(Object asset)
        {
            return AssetDatabase.GetAssetPath(asset).StartsWith(AsoAssets.Pkg + "/", StringComparison.Ordinal);
        }

        private static CustomRenderTexture Copy(CustomRenderTexture source, string folder, string name)
        {
            string safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
            CustomRenderTexture copy = Object.Instantiate(source);
            if (source.material != null)
            {
                Material material = new Material(source.material);
                AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + safe + ".mat"));
                copy.material = material;
            }
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + safe + ".asset"));
            return copy;
        }

        public static IEnumerable<Object> Textures(AsoConfig config)
        {
            foreach (CustomRenderTexture texture in new[] { Output(config), Global(config), Raw(config) })
            {
                yield return texture;
                if (texture.material != null) yield return texture.material;
            }
        }

        private static IEnumerable<AsoScreen> Screens(AsoConfig config)
        {
            return AsoSceneProcessor.InScene<AsoScreen>(config.gameObject.scene)
                .Where(screen => (screen.config != null ? screen.config : screen.GetComponentInParent<AsoConfig>(true)) == config);
        }

        private static bool HasLtcgi(AsoScreen screen)
        {
            return AsoLtcgiSetup.Emitter(screen) != null;
        }

        // LTCGI and Light Volumes need mipmaps to blur the picture. Checks every field, to not depend on their version.
        private static bool SampledByLighting(AsoConfig config)
        {
            CustomRenderTexture output = Output(config);
            Type ltcgi = AsoForeign.Find(AsoIntegrationSetup.Ltcgi.Type);
            foreach (MonoBehaviour behaviour in AsoSceneProcessor.InScene<MonoBehaviour>(config.gameObject.scene))
            {
                if (behaviour == null) continue;
                string type = behaviour.GetType().FullName ?? "";
                if (behaviour.GetType() != ltcgi && type.IndexOf("LightVolume", StringComparison.Ordinal) < 0) continue;
                SerializedProperty property = new SerializedObject(behaviour).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == output) return true;
                }
            }
            return false;
        }
    }
}
