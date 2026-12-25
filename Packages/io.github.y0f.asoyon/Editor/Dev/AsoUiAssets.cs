// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Asoyon.Editor
{
    public static class AsoUiAssets
    {
        public const string SheetPath = AsoAssets.Pkg + "/Runtime/Textures/asoyon UI.png";
        public const string MaterialPath = AsoAssets.Pkg + "/Runtime/Materials/asoyon UI.mat";
        public const string FontFolder = AsoAssets.Pkg + "/Runtime/Fonts";
        public const string InputFontPath = FontFolder + "/asoyon Sans Input.ttf";
        public const string FontSourceVariable = "ASO_FONT_SOURCE";

        private const string DesignIcons = "Tools/ui/icons";
        private const string SpriteShader = "asoyon/UI";
        public const string TextShader = "asoyon/UI Text";
        private const int SheetSize = 1024;
        private const int Gutter = 8;
        private const float UnitsPerEm = 1000f;

        // Ascent, descent and line height of IBM Plex Sans in em, used for every script so that a fallback glyph never moves a line.
        // Centring on the cap line gives the baseline of the browser.
        private const float Ascent = 1.025f;
        private const float Descent = -0.275f;
        private const float LineHeight = 1.3f;
        private const float CapLine = 0.75f;

        public static readonly string[] Scripts = { "Sans", "JP", "KR", "SC", "TC", "TH" };
        public static readonly string[] Weights = { "Medium", "SemiBold" };

        private static readonly Vector2Int[] AtlasSizes =
        {
            new Vector2Int(256, 256), new Vector2Int(512, 256), new Vector2Int(512, 512), new Vector2Int(1024, 512),
            new Vector2Int(1024, 1024), new Vector2Int(2048, 1024), new Vector2Int(2048, 2048), new Vector2Int(4096, 2048),
        };

        public static string FontAssetPath(string script, string weight)
        {
            string name = script == "Sans" ? "asoyon Sans " + weight : "asoyon Sans " + script + " " + weight;
            return FontFolder + "/" + name + ".asset";
        }

        public static TMP_FontAsset LoadFont(string script, string weight)
        {
            return Load<TMP_FontAsset>(FontAssetPath(script, weight));
        }

        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Missing " + path);
            return asset;
        }

        [MenuItem("Tools/asoyon/Dev/Rebuild interface sprites")]
        public static void BuildSprites()
        {
            Texture2D sheet = Blank(SheetSize, SheetSize);
            List<SpriteMetaData> sprites = new List<SpriteMetaData>();
            int x = Gutter;
            int y = Gutter;
            int row = 0;
            foreach (string folder in new[] { "png", "sprites" })
            {
                string[] files = Directory.GetFiles(DesignIcons + "/" + folder, "*.png");
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files)
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    Texture2D source = Read(file);
                    if (x + source.width + Gutter > SheetSize)
                    {
                        x = Gutter;
                        y += row + 2 * Gutter;
                        row = 0;
                    }
                    if (y + source.height + Gutter > SheetSize) throw new InvalidOperationException("The sprite sheet is full");
                    Stamp(sheet, source, x, y);
                    sprites.Add(new SpriteMetaData
                    {
                        name = name,
                        rect = new Rect(x, y, source.width, source.height),
                        alignment = (int)SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        border = Border(name),
                    });
                    x += source.width + 2 * Gutter;
                    row = Mathf.Max(row, source.height);
                    UnityEngine.Object.DestroyImmediate(source);
                }
            }
            File.WriteAllBytes(SheetPath, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);

            AssetDatabase.ImportAsset(SheetPath);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            Common(importer);
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
#pragma warning disable 618 // The replacement lives in the 2D Sprite package, which a world project does not have.
            importer.spritesheet = sprites.ToArray();
#pragma warning restore 618
            NumberNewSprites(importer);
            importer.SaveAndReimport();

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) AsoDevSkeleton.CreateInPackage(new Material(FindShader(SpriteShader)), MaterialPath);
            ResetGrounds();
            Debug.Log("[asoyon] Interface sprites: " + sprites.Count + ".");
        }

        // Unity numbers only the sprites of a new sheet. A prefab cannot refer to one without a number.
        private static void NumberNewSprites(TextureImporter importer)
        {
            SerializedObject data = new SerializedObject(importer);
            SerializedProperty names = data.FindProperty("m_SpriteSheet.m_NameFileIdTable");
            Dictionary<string, long> numbers = new Dictionary<string, long>();
            for (int i = 0; i < names.arraySize; i++)
            {
                SerializedProperty entry = names.GetArrayElementAtIndex(i);
                numbers[entry.FindPropertyRelative("first").stringValue] = entry.FindPropertyRelative("second").longValue;
            }
            names.ClearArray();
            SerializedProperty sprites = data.FindProperty("m_SpriteSheet.m_Sprites");
            for (int i = 0; i < sprites.arraySize; i++)
            {
                SerializedProperty sprite = sprites.GetArrayElementAtIndex(i);
                string name = sprite.FindPropertyRelative("m_Name").stringValue;
                if (!numbers.TryGetValue(name, out long number) || number == 0) number = AsoPrefabIds.Number(name);
                sprite.FindPropertyRelative("m_InternalID").longValue = number;
                names.InsertArrayElementAtIndex(i);
                SerializedProperty entry = names.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("first").stringValue = name;
                entry.FindPropertyRelative("second").longValue = number;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // A material keeps the values it was saved with, so a new default of the shader does not reach it by itself.
        private static void ResetGrounds()
        {
            IEnumerable<Material> fonts = Scripts.SelectMany(script => Weights.Select(weight => LoadFont(script, weight).material));
            foreach (Material material in fonts.Append(Load<Material>(MaterialPath)))
            {
                foreach (string ground in new[] { "_AsoGroundDark", "_AsoGroundLight" })
                {
                    material.SetFloat(ground, material.shader.GetPropertyDefaultFloatValue(material.shader.FindPropertyIndex(ground)));
                }
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }

        // The source fonts are not in the repository: ASO_FONT_SOURCE names a folder with the IBM Plex files.
        [MenuItem("Tools/asoyon/Dev/Rebuild interface fonts")]
        public static void BuildFonts()
        {
            string source = Environment.GetEnvironmentVariable(FontSourceVariable);
            if (string.IsNullOrEmpty(source)) throw new InvalidOperationException("Set " + FontSourceVariable + " to the folder with the IBM Plex fonts");
            Directory.CreateDirectory(FontFolder);
            const string temp = "Assets/AsoFontSource";
            Directory.CreateDirectory(temp);
            try
            {
                Dictionary<string, string> sets = CharacterSets();
                foreach (string weight in Weights)
                {
                    foreach (string script in Scripts)
                    {
                        string file = temp + "/" + script + "-" + weight + ".ttf";
                        File.Copy(source + "/" + script + "-" + weight + ".ttf", file, true);
                        AssetDatabase.ImportAsset(file);
                        BuildFont(Load<Font>(file), script, weight, sets[script]);
                    }
                }
                LinkFonts();
                AssetDatabase.SaveAssets();
            }
            finally
            {
                AssetDatabase.DeleteAsset(temp);
            }
        }

        // Whole blocks for the alphabets, and only the characters of the interface for the other scripts.
        // A later font of the fallback order omits the characters of an earlier one.
        public static Dictionary<string, string> CharacterSets()
        {
            SortedSet<char> latin = new SortedSet<char>();
            Range(latin, 0x20, 0x7E);
            Range(latin, 0xA0, 0x17F);
            Range(latin, 0x1A0, 0x1A1);
            Range(latin, 0x1AF, 0x1B0);
            // Romanian and Greek: names and subtitles use them, the interface does not.
            Range(latin, 0x218, 0x21B);
            Range(latin, 0x384, 0x38A);
            latin.Add((char)0x38C);
            Range(latin, 0x38E, 0x3A1);
            Range(latin, 0x3A3, 0x3CE);
            Range(latin, 0x1EA0, 0x1EF9);
            Range(latin, 0x400, 0x45F);
            Range(latin, 0x490, 0x491);
            latin.Add((char)0x200B);
            foreach (char c in "\u2010\u2011\u2013\u2014\u2015\u2018\u2019\u201A\u201C\u201D\u201E\u2020\u2022\u2026\u2030\u2039\u203A\u20AC\u2122\u2190\u2191\u2192\u2193\u2212") latin.Add(c);

            SortedSet<char> kana = new SortedSet<char>();
            Range(kana, 0x3041, 0x3096);
            Range(kana, 0x309B, 0x30FF);
            foreach (char c in "\u3000\u3001\u3002\u3005\u3008\u3009\u300A\u300B\u300C\u300D\u300E\u300F\u3010\u3011\uFF01\uFF08\uFF09\uFF0C\uFF0F\uFF1A\uFF1C\uFF1E\uFF1F\uFF5E\u266A\u266B\u266D\u266F") kana.Add(c);

            SortedSet<char> thai = new SortedSet<char>();
            Range(thai, 0xE01, 0xE3A);
            Range(thai, 0xE3F, 0xE5B);

            SortedSet<char> taken = new SortedSet<char>(latin);
            Dictionary<string, string> sets = new Dictionary<string, string> { { "Sans", Join(latin) } };
            foreach (KeyValuePair<string, string> language in new[]
            {
                new KeyValuePair<string, string>("JP", "ja"), new KeyValuePair<string, string>("KR", "ko"),
                new KeyValuePair<string, string>("SC", "zh-CN"), new KeyValuePair<string, string>("TC", "zh-HK"),
                new KeyValuePair<string, string>("TH", "th"),
            })
            {
                SortedSet<char> own = new SortedSet<char>(TextOf(language.Value));
                if (language.Key == "JP") own.UnionWith(kana);
                if (language.Key == "TH") own.UnionWith(thai);
                own.ExceptWith(taken);
                own.RemoveWhere(char.IsControl);
                taken.UnionWith(own);
                sets.Add(language.Key, Join(own));
            }
            return sets;
        }

        public static string TextOf(string language)
        {
            string folder = AsoLocFiles.LocalizationPath + "/" + language;
            StringBuilder text = new StringBuilder();
            foreach (KeyValuePair<string, string> entry in AsoLocFiles.ReadLanguage(folder)) text.Append(entry.Value);
            foreach (KeyValuePair<string, string> entry in AsoLocFiles.Parse(File.ReadAllText(folder + "/" + AsoLocFiles.MetaFile), folder)) text.Append(entry.Value);
            return text.ToString();
        }

        private static void BuildFont(Font font, string script, string weight, string characters)
        {
            AsoUiText.UseOwnShader();
            int point = script == "Sans" ? 72 : 48;
            int padding = script == "Sans" ? 10 : 7;
            TMP_FontAsset built = null;
            foreach (Vector2Int size in AtlasSizes)
            {
                built = TMP_FontAsset.CreateFontAsset(font, point, padding, GlyphRenderMode.SDFAA, size.x, size.y, AtlasPopulationMode.Dynamic, false);
                if (built.TryAddCharacters(characters, out string missing)) break;
                if (size == AtlasSizes[AtlasSizes.Length - 1]) throw new InvalidOperationException(font.name + " lacks " + missing);
                UnityEngine.Object.DestroyImmediate(built);
            }

            if (script == "Sans") AddKerning(built, font, point);
            if (script == "TH") AddMarks(built, font, point);

            string path = FontAssetPath(script, weight);
            string atlasPath = Path.ChangeExtension(path, ".png");
            WriteAtlas(built.atlasTextures[0], atlasPath);

            string name = Path.GetFileNameWithoutExtension(path);
            Material material = built.material;
            material.name = name + " Material";
            built.name = name;
            SerializedObject data = new SerializedObject(built);
            data.FindProperty("m_AtlasPopulationMode").intValue = (int)AtlasPopulationMode.Static;
            data.FindProperty("m_SourceFontFile").objectReferenceValue = null;
            data.FindProperty("m_SourceFontFile_EditorRef").objectReferenceValue = null;
            data.FindProperty("m_SourceFontFileGUID").stringValue = "";
            data.FindProperty("m_AtlasTextures").GetArrayElementAtIndex(0).objectReferenceValue = Load<Texture2D>(atlasPath);
            SerializedProperty face = data.FindProperty("m_FaceInfo");
            face.FindPropertyRelative("m_FamilyName").stringValue = script == "Sans" ? "asoyon Sans" : "asoyon Sans " + script;
            face.FindPropertyRelative("m_AscentLine").floatValue = Ascent * point;
            face.FindPropertyRelative("m_DescentLine").floatValue = Descent * point;
            face.FindPropertyRelative("m_LineHeight").floatValue = LineHeight * point;
            face.FindPropertyRelative("m_CapLine").floatValue = CapLine * point;
            data.ApplyModifiedPropertiesWithoutUndo();
            material.SetTexture(ShaderUtilities.ID_MainTex, Load<Texture2D>(atlasPath));

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing == null)
            {
                AsoDevSkeleton.CreateInPackage(built, path);
                existing = Load<TMP_FontAsset>(path);
                AssetDatabase.AddObjectToAsset(material, existing);
                existing.material = material;
            }
            else
            {
                Material kept = Load<Material>(path);
                EditorUtility.CopySerialized(material, kept);
                EditorUtility.CopySerialized(built, existing);
                existing.material = kept;
            }
            EditorUtility.SetDirty(existing);
            Debug.Log("[asoyon] " + name + ": " + characters.Length + " characters in " + built.atlasWidth + " x " + built.atlasHeight + ".");
        }

        // TextMeshPro reads only the old kerning table, and these fonts keep their pairs in GPOS.
        // ASCII pairs that move less than a hundredth of the size are left out to keep the package small.
        private static void AddKerning(TMP_FontAsset asset, Font font, int point)
        {
            FontEngine.LoadFontFace(font, point);
            GlyphPairAdjustmentRecord[] all = (GlyphPairAdjustmentRecord[])typeof(FontEngine).GetMethod("GetAllPairAdjustmentRecords", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            HashSet<uint> glyphs = new HashSet<uint>(asset.characterTable.Where(c => c.unicode > 32 && c.unicode < 127).Select(c => c.glyphIndex));
            List<TMP_GlyphPairAdjustmentRecord> pairs = asset.fontFeatureTable.glyphPairAdjustmentRecords;
            foreach (GlyphPairAdjustmentRecord pair in all)
            {
                uint first = pair.firstAdjustmentRecord.glyphIndex;
                uint second = pair.secondAdjustmentRecord.glyphIndex;
                float move = pair.firstAdjustmentRecord.glyphValueRecord.xAdvance * point / UnitsPerEm;
                if (!glyphs.Contains(first) || !glyphs.Contains(second) || Mathf.Abs(move) < point * 0.01f) continue;
                pairs.Add(new TMP_GlyphPairAdjustmentRecord(
                    new TMP_GlyphAdjustmentRecord(first, new TMP_GlyphValueRecord(0, 0, move, 0)), new TMP_GlyphAdjustmentRecord(second, new TMP_GlyphValueRecord(0, 0, 0, 0))));
            }
            if (pairs.Count == 0) throw new InvalidOperationException(font.name + ": no kerning was read");
            Debug.Log("[asoyon] " + font.name + ": " + pairs.Count + " kerning pairs.");
        }

        // Thai stacks a tone on a vowel with anchors that TextMeshPro does not read, so a pair moves the second mark instead.
        // Its sideways place depends on the letter below the vowel, which the pair cannot see: it takes the shift most letters share.
        private static void AddMarks(TMP_FontAsset asset, Font font, int point)
        {
            FontEngine.LoadFontFace(font, point);
            Dictionary<uint, uint> letters = new Dictionary<uint, uint>();
            foreach (TMP_Character c in asset.characterTable) if (c.unicode >= 0xE01 && c.unicode <= 0xE4D) letters[c.glyphIndex] = c.unicode;
            Dictionary<uint, float> widths = asset.glyphTable.ToDictionary(g => g.index, g => g.metrics.horizontalAdvance);
            Dictionary<ulong, Vector2> moves = new Dictionary<ulong, Vector2>();
            List<float> shifts = new List<float>();

            foreach (object record in Anchors("GetAllMarkToBaseAdjustmentRecords"))
            {
                uint letter = Part<uint>(record, "baseGlyphID");
                uint mark = Part<uint>(record, "markGlyphID");
                if (!letters.ContainsKey(letter) || !letters.ContainsKey(mark)) continue;
                Vector2 move = Between(record, "baseGlyphAnchorPoint", "markPositionAdjustment") * point / UnitsPerEm;
                move.x -= widths[letter];
                moves[letter | (ulong)mark << 32] = move;
                if (move.y == 0f) shifts.Add(move.x);
            }
            if (shifts.Count == 0) throw new InvalidOperationException(font.name + ": no mark anchors were read");
            float usual = shifts.GroupBy(x => Mathf.Round(x * 10f)).OrderByDescending(g => g.Count()).First().First();

            foreach (object record in Anchors("GetAllMarkToMarkAdjustmentRecords"))
            {
                uint below = Part<uint>(record, "baseMarkGlyphID");
                uint mark = Part<uint>(record, "combiningMarkGlyphID");
                if (!letters.ContainsKey(below) || !letters.ContainsKey(mark)) continue;
                Vector2 move = Between(record, "baseMarkGlyphAnchorPoint", "combiningMarkPositionAdjustment") * point / UnitsPerEm;
                moves[below | (ulong)mark << 32] = new Vector2(move.x + usual, move.y);
            }

            List<TMP_GlyphPairAdjustmentRecord> pairs = asset.fontFeatureTable.glyphPairAdjustmentRecords;
            foreach (KeyValuePair<ulong, Vector2> move in moves)
            {
                pairs.Add(new TMP_GlyphPairAdjustmentRecord(
                    new TMP_GlyphAdjustmentRecord((uint)move.Key, new TMP_GlyphValueRecord(0, 0, 0, 0)),
                    new TMP_GlyphAdjustmentRecord((uint)(move.Key >> 32), new TMP_GlyphValueRecord(move.Value.x, move.Value.y, 0, 0))));
            }
            // A vowel below the letter leaves the place above it free.
            foreach (uint below in letters.Where(l => l.Value == 0xE38 || l.Value == 0xE39).Select(l => l.Key))
            {
                foreach (uint tone in letters.Where(l => l.Value >= 0xE47 && l.Value <= 0xE4C).Select(l => l.Key))
                {
                    pairs.RemoveAll(p => p.firstAdjustmentRecord.glyphIndex == below && p.secondAdjustmentRecord.glyphIndex == tone);
                    pairs.Add(new TMP_GlyphPairAdjustmentRecord(
                        new TMP_GlyphAdjustmentRecord(below, new TMP_GlyphValueRecord(0, 0, 0, 0)), new TMP_GlyphAdjustmentRecord(tone, new TMP_GlyphValueRecord(usual, 0, 0, 0))));
                }
            }
            // Sara am brings its own ring, and a tone written before it stands on that ring.
            uint ring = letters.First(l => l.Value == 0xE4D).Key;
            uint am = letters.First(l => l.Value == 0xE33).Key;
            foreach (uint tone in letters.Where(l => l.Value >= 0xE48 && l.Value <= 0xE4B).Select(l => l.Key))
            {
                float rise = moves[ring | (ulong)tone << 32].y;
                pairs.Add(new TMP_GlyphPairAdjustmentRecord(
                    new TMP_GlyphAdjustmentRecord(tone, new TMP_GlyphValueRecord(0, rise, 0, 0)), new TMP_GlyphAdjustmentRecord(am, new TMP_GlyphValueRecord(0, 0, 0, 0))));
            }
            Debug.Log("[asoyon] " + font.name + ": " + pairs.Count + " mark pairs, usual shift " + (usual * UnitsPerEm / point) + ".");
        }

        private static Array Anchors(string method)
        {
            MethodInfo read = typeof(FontEngine).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null, Type.EmptyTypes, null);
            return (Array)read.Invoke(null, null);
        }

        private static T Part<T>(object record, string name)
        {
            return (T)record.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(record);
        }

        private static Vector2 Between(object record, string anchor, string adjustment)
        {
            object to = Part<object>(record, anchor);
            object from = Part<object>(record, adjustment);
            return new Vector2(Part<float>(to, "xCoordinate") - Part<float>(from, "xPositionAdjustment"), Part<float>(to, "yCoordinate") - Part<float>(from, "yPositionAdjustment"));
        }

        private static void LinkFonts()
        {
            foreach (string weight in Weights)
            {
                foreach (string script in Scripts)
                {
                    TMP_FontAsset font = LoadFont(script, weight);
                    SerializedObject data = new SerializedObject(font);
                    // 6 is the slot of weight 600, which <font-weight=600> selects.
                    data.FindProperty("m_FontWeightTable").GetArrayElementAtIndex(6).FindPropertyRelative("regularTypeface").objectReferenceValue =
                        weight == "Medium" ? LoadFont(script, "SemiBold") : null;
                    SerializedProperty fallbacks = data.FindProperty("m_FallbackFontAssetTable");
                    fallbacks.arraySize = script == "Sans" ? Scripts.Length - 1 : 0;
                    for (int i = 0; i < fallbacks.arraySize; i++) fallbacks.GetArrayElementAtIndex(i).objectReferenceValue = LoadFont(Scripts[i + 1], weight);
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(font);
                }
            }
        }

        private static void WriteAtlas(Texture2D atlas, string path)
        {
            byte[] field = atlas.GetRawTextureData();
            Texture2D gray = new Texture2D(atlas.width, atlas.height, TextureFormat.R8, false, true);
            gray.LoadRawTextureData(field);
            File.WriteAllBytes(path, gray.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(gray);

            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.SingleChannel;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.singleChannelComponent = TextureImporterSingleChannelComponent.Alpha;
            settings.alphaSource = TextureImporterAlphaSource.FromGrayScale;
            settings.sRGBTexture = false;
            settings.mipmapEnabled = false;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.filterMode = FilterMode.Bilinear;
            settings.npotScale = TextureImporterNPOTScale.None;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }

        public static Shader FindShader(string name)
        {
            Shader shader = Shader.Find(name);
            if (shader == null) throw new InvalidOperationException("Missing shader " + name);
            return shader;
        }

        private static void Common(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        // Left, bottom, right, top.
        private static Vector4 Border(string name)
        {
            if (name == "ab_bracket") return new Vector4(13, 0, 13, 13);
            foreach (string sliced in new[] { "round", "ring", "press", "field_ring", "line" })
            {
                if (name.StartsWith(sliced, StringComparison.Ordinal)) return new Vector4(31, 31, 31, 31);
            }
            return Vector4.zero;
        }

        private static Texture2D Read(string file)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(file));
            return texture;
        }

        private static Texture2D Blank(int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 0);
            texture.SetPixels32(pixels);
            return texture;
        }

        // Repeats the border texels into the gutter, because a mipmap would fade a shape at the edge of its sprite.
        private static void Stamp(Texture2D sheet, Texture2D source, int left, int bottom)
        {
            for (int y = -Gutter; y < source.height + Gutter; y++)
            {
                for (int x = -Gutter; x < source.width + Gutter; x++)
                {
                    Color32 c = source.GetPixel(Mathf.Clamp(x, 0, source.width - 1), Mathf.Clamp(y, 0, source.height - 1));
                    sheet.SetPixel(left + x, bottom + y, c);
                }
            }
        }

        private static void Range(SortedSet<char> set, int first, int last)
        {
            for (int c = first; c <= last; c++) set.Add((char)c);
        }

        private static string Join(SortedSet<char> set)
        {
            StringBuilder text = new StringBuilder();
            foreach (char c in set) text.Append(c);
            return text.ToString();
        }
    }
}
