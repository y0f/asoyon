// asoyon by y0f (jonathan)
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // TextMeshPro does nothing in the editor without its settings asset, and it opens an import window instead. The package
    // needs none of the TextMeshPro resources, so the tools make settings that live as long as the editor.
    public static class AsoUiText
    {
        public static void Ensure()
        {
            FieldInfo instance = typeof(TMP_Settings).GetField("s_Instance", BindingFlags.Static | BindingFlags.NonPublic);
            if ((TMP_Settings)instance.GetValue(null) != null) return;
            TMP_Settings settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<TMP_Settings>();
                settings.hideFlags = HideFlags.HideAndDontSave;
                SerializedObject data = new SerializedObject(settings);
                data.FindProperty("m_defaultFontAsset").objectReferenceValue = AsoUiAssets.LoadFont("Sans", "Medium");
                data.FindProperty("m_leadingCharacters").objectReferenceValue = Rule("([{\u2018\u201C\u3008\u300A\u300C\u300E\u3010\u3014\uFF08\uFF3B\uFF5B");
                data.FindProperty("m_followingCharacters").objectReferenceValue = Rule(")]}!?,.:;%\u2019\u201D\u2026\u3001\u3002\u3009\u300B\u300D\u300F\u3011\u3015\u30FC\uFF01\uFF09\uFF0C\uFF0E\uFF1A\uFF1B\uFF1F\uFF3D\uFF5D");
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            instance.SetValue(null, settings);
        }

        // Characters that may not end a line, and those that may not begin one.
        private static TextAsset Rule(string characters)
        {
            return new TextAsset(characters) { hideFlags = HideFlags.HideAndDontSave };
        }

        // TextMeshPro takes its own shader for the material of a new font, and a world project need not have imported it.
        public static void UseOwnShader()
        {
            typeof(ShaderUtilities).GetField("k_ShaderRef_MobileSDF", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, AsoUiAssets.FindShader(AsoUiAssets.TextShader));
        }
    }
}
