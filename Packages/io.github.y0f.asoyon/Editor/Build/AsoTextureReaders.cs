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
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // A shared texture costs a full-screen pass every frame, so it is drawn only when something in the scene reads it.
    public static class AsoTextureReaders
    {
        private static readonly string[] ShaderFiles = { ".shader", ".cginc", ".hlsl", ".glslinc", ".shadergraph" };

        // True when a component outside the package refers to one of the wanted objects, also through materials and assets.
        public static bool Any(Scene scene, params Object[] wanted)
        {
            HashSet<Object> targets = new HashSet<Object>(wanted.Where(item => item != null));
            HashSet<Object> seen = new HashSet<Object>();
            return Reaches(RenderSettings.skybox, targets, seen) || AsoSceneProcessor.InScene<Component>(scene).Any(item => Holds(item, targets, seen));
        }

        // The listeners of the package leave the texture alone or ask the player for it.
        public static bool HearsTexture(AsoListener listener)
        {
            return listener.GetType().GetMethod(nameof(AsoListener.OnAsoTextureChanged)).DeclaringType.Assembly != typeof(AsoListener).Assembly;
        }

        // Finds a global texture by the source of the shaders, because a material does not list globals.
        public static bool InShaders(Scene scene, string property)
        {
            IEnumerable<Material> materials = AsoSceneProcessor.InScene<Renderer>(scene).SelectMany(renderer => renderer.sharedMaterials)
                .Concat(AsoSceneProcessor.InScene<Graphic>(scene).Select(graphic => graphic.material))
                .Append(RenderSettings.skybox);
            return materials.Where(material => material != null).Select(material => AssetDatabase.GetAssetPath(material.shader)).Where(path => path != "").Distinct()
                .SelectMany(path => AssetDatabase.GetDependencies(path)).Distinct()
                .Where(path => ShaderFiles.Contains(Path.GetExtension(path))).Select(FileUtil.GetPhysicalPath)
                .Any(path => File.Exists(path) && File.ReadAllText(path).Contains(property));
        }

        private static bool Holds(Component item, HashSet<Object> targets, HashSet<Object> seen)
        {
            if (item == null || item is Transform || item is Collider || item is ParticleSystem) return false;
            if (item is Renderer renderer) return renderer.sharedMaterials.Any(material => Reaches(material, targets, seen));
            if ((item.GetType().Namespace ?? "").StartsWith("Asoyon", StringComparison.Ordinal)) return false;
            if (item is UdonBehaviour udon && AsoPlayerTextures.IsPackaged(udon.programSource)) return false;
            SerializedProperty property = new SerializedObject(item).GetIterator();
            while (property.Next(property.propertyType == SerializedPropertyType.Generic))
            {
                // The prefab that an object was made from may hold a whole player.
                if (property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_CorrespondingSourceObject") continue;
                if (Reaches(property.objectReferenceValue, targets, seen)) return true;
            }
            return false;
        }

        private static bool Reaches(Object item, HashSet<Object> targets, HashSet<Object> seen)
        {
            if (item == null || !seen.Add(item)) return false;
            if (targets.Contains(item)) return true;
            if (item is CustomRenderTexture texture) return Reaches(texture.material, targets, seen) || Reaches(texture.initializationMaterial, targets, seen);
            if (item is Material material) return material.GetTexturePropertyNames().Any(name => Reaches(material.GetTexture(name), targets, seen));
            return (item is GameObject || item is Component || item is ScriptableObject || item is RuntimeAnimatorController) && DependsOn(item, targets);
        }

        private static bool DependsOn(Object item, HashSet<Object> targets)
        {
            string path = AssetDatabase.GetAssetPath(item);
            return path != "" && AssetDatabase.GetDependencies(path).Intersect(targets.Select(AssetDatabase.GetAssetPath)).Any();
        }
    }
}
