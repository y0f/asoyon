// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Makes a static TextMeshPro font with the letters that the subtitles need and the player's font lacks.
    public static class AsoValidatorFont
    {
        public const string Folder = AsoPlayerTextures.DataFolder + "/Fonts";
        public const string LettersName = "Subtitle Letters";

        private const string ShaderName = "asoyon/Subtitle";
        private const int Point = 48;
        private const int Padding = 7;

        // Line metrics of asoyon Sans in em, so letters of a fallback font do not shift the line.
        private const float Ascent = 1.025f;
        private const float Descent = -0.275f;
        private const float LineHeight = 1.3f;

        private static readonly int[] Sizes = { 256, 512, 1024, 2048, 4096 };

        public sealed class Result
        {
            public TMP_FontAsset Font;
            public int[] Left;
            public int Size;
            public int Atlases;
        }

        public static Result Make(TMP_Text[] texts, int[] letters, Font source)
        {
            AsoPlayerTextures.EnsureFolder("Fonts");
            TMP_FontAsset[] fonts = texts.Where(text => text.font != null).Select(text => text.font).Distinct().ToArray();

            // Rebuild an earlier letter font with the new letters, unless this source cannot draw the old ones.
            TMP_FontAsset earlier = fonts.SelectMany(font => font.fallbackFontAssetTable ?? new List<TMP_FontAsset>()).FirstOrDefault(font => font != null && font.name.StartsWith(LettersName, StringComparison.Ordinal));
            int[] old = earlier == null ? new int[0] : earlier.characterTable.Select(character => (int)character.unicode).ToArray();
            if (Drawn(source, old).Length < old.Length) earlier = null;
            int[] wanted = earlier == null ? letters : letters.Union(old).ToArray();
            int[] drawn = Drawn(source, wanted);
            Result result = new Result { Left = letters.Except(drawn).ToArray() };
            if (drawn.Length == 0 || result.Left.Length == letters.Length) return result;

            TMP_FontAsset built = Build(source, string.Concat(drawn.Select(char.ConvertFromUtf32)));
            result.Size = built.atlasWidth;
            result.Atlases = built.atlasTextures.Length;
            string path = earlier != null ? AssetDatabase.GetAssetPath(earlier) : AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + LettersName + ".asset");
            if (earlier != null) AssetDatabase.DeleteAsset(path);
            result.Font = Save(built, path);

            foreach (TMP_FontAsset font in fonts)
            {
                TMP_FontAsset own = Own(font);
                own.fallbackFontAssetTable = (own.fallbackFontAssetTable ?? new List<TMP_FontAsset>()).Where(item => item != null).Append(result.Font).ToList();
                EditorUtility.SetDirty(own);
                AssetDatabase.SaveAssetIfDirty(own);
                if (own == font) continue;
                // Do not set TMP_Text.font: it also replaces the material that draws the outline.
                foreach (TMP_Text text in texts.Where(text => text.font == font)) AsoValidatorFixes.Set(text, "m_fontAsset", own);
            }
            return result;
        }

        // Fonts of the package are copied, because a package update would undo changes.
        private static TMP_FontAsset Own(TMP_FontAsset font)
        {
            if (!AsoPlayerTextures.IsPackaged(font)) return font;
            string path = Folder + "/" + font.name + ".asset";
            TMP_FontAsset own = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (own != null) return own;
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(font), path)) throw new InvalidOperationException("[asoyon] Could not copy " + font.name + " to " + path + ".");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }

        private static int[] Drawn(Font source, int[] letters)
        {
            FontEngine.InitializeFontEngine();
            if (FontEngine.LoadFontFace(source, Point) != FontEngineError.Success) return new int[0];
            return letters.Where(letter => FontEngine.TryGetGlyphIndex((uint)letter, out uint glyph) && glyph != 0).ToArray();
        }

        private static TMP_FontAsset Build(Font source, string letters)
        {
            // TextMeshPro uses a shader from its own resources, which a world project may not have imported.
            FieldInfo field = typeof(ShaderUtilities).GetField("k_ShaderRef_MobileSDF", BindingFlags.Static | BindingFlags.NonPublic);
            object before = field.GetValue(null);
            field.SetValue(null, Shader.Find(ShaderName));
            try
            {
                foreach (int size in Sizes)
                {
                    bool last = size == Sizes[Sizes.Length - 1];
                    TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, Point, Padding, GlyphRenderMode.SDFAA, size, size, AtlasPopulationMode.Dynamic, last);
                    if (font.TryAddCharacters(letters, out string missing) || last) return font;
                    foreach (Texture2D atlas in font.atlasTextures) Object.DestroyImmediate(atlas);
                    Object.DestroyImmediate(font.material);
                    Object.DestroyImmediate(font);
                }
                throw new InvalidOperationException();
            }
            finally
            {
                field.SetValue(null, before);
            }
        }

        private static TMP_FontAsset Save(TMP_FontAsset font, string path)
        {
            SerializedObject data = new SerializedObject(font);
            data.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
            // A reference would include the whole font file in the world.
            data.FindProperty("m_SourceFontFile").objectReferenceValue = null;
            SerializedProperty face = data.FindProperty("m_FaceInfo");
            face.FindPropertyRelative("m_AscentLine").floatValue = Ascent * Point;
            face.FindPropertyRelative("m_DescentLine").floatValue = Descent * Point;
            face.FindPropertyRelative("m_LineHeight").floatValue = LineHeight * Point;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(font, path);
            font.material.name = font.name + " Material";
            AssetDatabase.AddObjectToAsset(font.material, font);
            for (int i = 0; i < font.atlasTextures.Length; i++)
            {
                Texture2D atlas = font.atlasTextures[i];
                atlas.name = font.name + " Atlas " + (i + 1);
                AssetDatabase.AddObjectToAsset(atlas, font);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }
    }

    public sealed class AsoValidatorFontWindow : EditorWindow
    {
        private AsoConfig player;
        private TMP_Text[] texts;
        private int[] letters;
        private Font source;
        private string outcome;
        private MessageType level;

        public static void Open(AsoConfig player, TMP_Text[] texts, int[] letters)
        {
            AsoValidatorFontWindow window = GetWindow<AsoValidatorFontWindow>(true, "Make a subtitle font");
            window.minSize = new Vector2(420f, 230f);
            window.player = player;
            window.texts = texts;
            window.letters = letters;
            window.outcome = null;
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
            AsoGui.Title("Subtitle font", "Your subtitles use letters that the font of the player does not have. Pick a font that has them, and asoyon makes a small one with just these letters.");
            if (player == null || letters == null)
            {
                AsoGui.Help("Open this from the validator.");
                EditorGUILayout.EndVertical();
                return;
            }
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Letters needed", letters.Length.ToString());
            source = (Font)EditorGUILayout.ObjectField(new GUIContent("Font", "A .ttf or .otf file in this project"), source, typeof(Font), false);
            AsoGui.Help("Drop a .ttf or .otf file into the project first. Noto Sans CJK is free and has Japanese, Chinese and Korean. Check that the licence of your font allows this use.");
            using (new EditorGUI.DisabledScope(source == null))
            {
                if (GUILayout.Button("Make the font", GUILayout.Width(140), GUILayout.Height(24))) Make();
            }
            if (outcome != null) AsoGui.Note(outcome, level);
            AsoGui.Credit();
            EditorGUILayout.EndVertical();
        }

        private void Make()
        {
            AsoValidatorFont.Result result = AsoValidatorFont.Make(texts, letters, source);
            level = result.Left.Length == 0 ? MessageType.Info : MessageType.Warning;
            if (result.Font == null)
            {
                outcome = "This font has none of the letters. Pick another one.";
                return;
            }
            outcome = "Made a font with a picture of " + result.Size + " x " + result.Size + (result.Atlases > 1 ? ", " + result.Atlases + " times" : "") + ".";
            if (result.Left.Length == 0) return;
            outcome += " It still lacks " + result.Left.Length + ": " + string.Join(" ", result.Left.Take(20).Select(char.ConvertFromUtf32)) + ". Pick a second font for these.";
            letters = result.Left;
        }
    }
}
