// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // Rebuild when the atlas of the font changes: the material holds the atlas and its scale.
    public static class AsoSubtitleAssets
    {
        public const string FontPath = AsoAssets.Pkg + "/Runtime/Fonts/asoyon Sans SemiBold.asset";
        public const string MaterialPath = AsoAssets.Pkg + "/Runtime/Materials/asoyon Subtitle.mat";
        public const string PrefabPath = AsoAssets.Pkg + "/Runtime/Prefabs/Parts/Subtitle Overlay.prefab";
        public const string ShaderName = "asoyon/Subtitle";

        public const float Width = 1920f;
        public const float Height = 1080f;
        public const float FontHeight = 0.052f;
        public const float OutlineEm = 0.1f;
        public const float BottomMargin = 0.055f;
        public const float TextWidth = 0.9f;
        // The height in metres of Parts/Screen, which the part is made for.
        private const float ScreenMetres = 1.8f;

        public static readonly Color32 Face = new Color32(0xFF, 0xF4, 0xFB, 0xFF);
        private static readonly Color32 Outline = new Color32(0x12, 0x0B, 0x17, 0xFF);

        [MenuItem("Tools/asoyon/Dev/Rebuild subtitle overlay")]
        public static void Build()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null) throw new InvalidOperationException("Missing " + FontPath);
            BuildPrefab(font, BuildMaterial(font));
            AssetDatabase.SaveAssets();
            Debug.Log("[asoyon] Built " + PrefabPath + ".");
        }

        private static Material BuildMaterial(TMP_FontAsset font)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("Missing shader " + ShaderName);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                AsoDevSkeleton.CreateInPackage(new Material(shader), MaterialPath);
                material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            }
            material.shader = shader;
            material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            foreach (string name in new[] { "_TextureWidth", "_TextureHeight", "_GradientScale", "_WeightNormal", "_WeightBold" })
            {
                material.SetFloat(name, font.material.GetFloat(name));
            }
            material.SetColor("_OutlineColor", Outline);
            material.SetFloat("_OutlineWidth", OutlineEm * font.faceInfo.pointSize / font.material.GetFloat("_GradientScale"));
            ShaderUtilities.UpdateShaderRatios(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildPrefab(TMP_FontAsset font, Material material)
        {
            // TextMeshPro starts only in an active object, and then needs project settings that a world project may lack.
            GameObject root = new GameObject("Subtitle Overlay", typeof(RectTransform));
            root.SetActive(false);
            try
            {
                RectTransform area = (RectTransform)root.transform;
                area.sizeDelta = new Vector2(Width, Height);
                area.localScale = Vector3.one * (ScreenMetres / Height);
                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1;

                GameObject line = new GameObject("Text", typeof(RectTransform));
                line.transform.SetParent(area, false);
                RectTransform rect = (RectTransform)line.transform;
                rect.anchorMin = new Vector2((1f - TextWidth) / 2f, BottomMargin);
                rect.anchorMax = new Vector2((1f + TextWidth) / 2f, 1f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                TextMeshProUGUI text = line.AddComponent<TextMeshProUGUI>();
                SerializedObject data = new SerializedObject(text);
                Find(data, "m_fontAsset").objectReferenceValue = font;
                Find(data, "m_sharedMaterial").objectReferenceValue = material;
                Find(data, "m_text").stringValue = "";
                Find(data, "m_fontColor").colorValue = Face;
                Find(data, "m_fontColor32").colorValue = Face;
                Find(data, "m_fontSize").floatValue = FontHeight * Height;
                // Shrinks only a cue that would leave the screen. The search starts at the base, so above every maximum it ends at once.
                Find(data, "m_enableAutoSizing").boolValue = true;
                Find(data, "m_fontSizeMin").floatValue = FontHeight * Height / 2f;
                Find(data, "m_fontSizeMax").floatValue = FontHeight * Height;
                Find(data, "m_fontSizeBase").floatValue = FontHeight * Height * AsoSubtitles.SIZE_MAX;
                Find(data, "m_HorizontalAlignment").intValue = (int)HorizontalAlignmentOptions.Center;
                Find(data, "m_VerticalAlignment").intValue = (int)VerticalAlignmentOptions.Bottom;
                Find(data, "m_enableWordWrapping").boolValue = true;
                Find(data, "m_overflowMode").intValue = (int)TextOverflowModes.Overflow;
                Find(data, "m_isRichText").boolValue = true;
                Find(data, "m_enableKerning").boolValue = true;
                Find(data, "m_enableExtraPadding").boolValue = true;
                Find(data, "m_RaycastTarget").boolValue = false;
                data.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            SerializedObject state = new SerializedObject(saved);
            Find(state, "m_IsActive").boolValue = true;
            state.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SavePrefabAsset(saved);
        }

        private static SerializedProperty Find(SerializedObject data, string name)
        {
            SerializedProperty property = data.FindProperty(name);
            if (property == null) throw new InvalidOperationException("No field " + name + " on " + data.targetObject.GetType().Name);
            return property;
        }
    }
}
