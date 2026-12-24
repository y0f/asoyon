// asoyon by y0f (jonathan)
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // Turns a subtitle file in any of the listed encodings into the UTF-8 text the player reads.
    public static class AsoSubtitleImport
    {
        public const string Folder = AsoPlayerTextures.DataFolder + "/Subtitles";

        private static readonly Regex LanguageSuffix = new Regex(@"[._-]([A-Za-z]{2,3}(-[A-Za-z]{2,4})?)$");

        public static bool Accepts(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".srt" || extension == ".vtt";
        }

        // Auto means a byte-order mark, then valid UTF-8. The legacy code pages cannot be told apart from their bytes, so the creator picks one.
        public static bool TryDetect(byte[] bytes, out Encoding encoding)
        {
            encoding = Mark(bytes);
            if (encoding != null) return true;
            try
            {
                encoding = new UTF8Encoding(false, true);
                encoding.GetCharCount(bytes);
                return true;
            }
            catch (DecoderFallbackException)
            {
                encoding = null;
                return false;
            }
        }

        public static string Decode(byte[] bytes, AsoTextEncoding choice, out bool sure)
        {
            Encoding encoding;
            if (choice == AsoTextEncoding.Auto)
            {
                sure = TryDetect(bytes, out encoding);
                if (!sure) encoding = Encoding.GetEncoding(1252);
            }
            else
            {
                encoding = Mark(bytes) ?? Encoding.GetEncoding(CodePage(choice));
                sure = true;
            }
            string text = encoding.GetString(bytes);
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }

        public static int CodePage(AsoTextEncoding encoding)
        {
            switch (encoding)
            {
                case AsoTextEncoding.ShiftJis: return 932;
                case AsoTextEncoding.EucJp: return 51932;
                case AsoTextEncoding.Gbk: return 936;
                case AsoTextEncoding.Big5: return 950;
                case AsoTextEncoding.EucKr: return 949;
                case AsoTextEncoding.Windows1250: return 1250;
                case AsoTextEncoding.Windows1251: return 1251;
                case AsoTextEncoding.Windows1252: return 1252;
                default: return 65001;
            }
        }

        // "movie.ja.srt" is Japanese.
        public static string LanguageOf(string path)
        {
            Match match = LanguageSuffix.Match(Path.GetFileNameWithoutExtension(path));
            if (!match.Success) return "";
            foreach (string code in AsoLocFiles.Languages)
            {
                if (string.Equals(code, match.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) return code;
            }
            return "";
        }

        // The spoken lines, without numbers and times, for the preview.
        public static string Preview(string text, int lines)
        {
            StringBuilder preview = new StringBuilder();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.Contains("-->") || line.StartsWith("WEBVTT", StringComparison.Ordinal) || Regex.IsMatch(line, @"^\d+$")) continue;
                if (preview.Length > 0) preview.Append('\n');
                preview.Append(line.Length > 80 ? line.Substring(0, 80) + "..." : line);
                if (--lines == 0) break;
            }
            return preview.ToString();
        }

        // Adds a dropped file to a track. A file from outside the project is copied in, so its encoding can be changed later.
        public static void Import(AsoPlaylistSubtitle track, string path)
        {
            string asset = path.Replace('\\', '/');
            if (!asset.StartsWith("Assets/", StringComparison.Ordinal) && !asset.StartsWith("Packages/", StringComparison.Ordinal))
            {
                EnsureFolder();
                string copy = AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + Path.GetFileName(asset));
                File.Copy(path, copy);
                AssetDatabase.ImportAsset(copy);
                asset = copy;
            }
            track.source = AssetDatabase.LoadMainAssetAtPath(asset);
            if (string.IsNullOrEmpty(track.lang)) track.lang = LanguageOf(asset);
            track.encoding = AsoTextEncoding.Auto;
            Convert(track);
        }

        public static void Convert(AsoPlaylistSubtitle track)
        {
            string source = AssetDatabase.GetAssetPath(track.source);
            string text = Decode(File.ReadAllBytes(source), track.encoding, out _);
            string output = track.file != null ? AssetDatabase.GetAssetPath(track.file) : "";
            if (!output.StartsWith(Folder + "/", StringComparison.Ordinal))
            {
                EnsureFolder();
                output = AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + Path.GetFileNameWithoutExtension(source) + ".txt");
            }
            File.WriteAllText(output, text, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(output);
            track.file = AssetDatabase.LoadAssetAtPath<TextAsset>(output);
        }

        private static Encoding Mark(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return new UTF8Encoding(true);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode;
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return Encoding.BigEndianUnicode;
            return null;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(AsoPlayerTextures.DataFolder)) AssetDatabase.CreateFolder("Assets", "AsoyonData");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(AsoPlayerTextures.DataFolder, "Subtitles");
        }
    }
}
