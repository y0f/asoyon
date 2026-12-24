using System;
using System.Reflection;
using TMPro;
using UnityEngine;

namespace Asoyon.Tests
{
    // This project has no "TMP Essential Resources", without which TextMeshPro asks for an import and throws while it lays out text.
    // Gives it plain settings for the length of a test.
    public sealed class AsoTmpSettings : IDisposable
    {
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo Current = typeof(TMP_Settings).GetField("s_Instance", Hidden);

        private readonly object before;
        private readonly TMP_Settings settings;

        public AsoTmpSettings()
        {
            before = Current.GetValue(null);
            settings = ScriptableObject.CreateInstance<TMP_Settings>();
            settings.hideFlags = HideFlags.HideAndDontSave;
            typeof(TMP_Settings).GetField("m_leadingCharacters", Hidden).SetValue(settings, new TextAsset("([{"));
            typeof(TMP_Settings).GetField("m_followingCharacters", Hidden).SetValue(settings, new TextAsset(")]},.!?\u3001\u3002"));
            // On in the settings that TextMeshPro ships: a fallback font takes over the outline.
            typeof(TMP_Settings).GetField("m_matchMaterialPreset", Hidden).SetValue(settings, true);
            Current.SetValue(null, settings);
        }

        public void Dispose()
        {
            Current.SetValue(null, before);
            UnityEngine.Object.DestroyImmediate(settings);
        }
    }
}
