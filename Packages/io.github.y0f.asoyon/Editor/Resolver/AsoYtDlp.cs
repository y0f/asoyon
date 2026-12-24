// asoyon by y0f (jonathan)
using System;
using System.IO;
using Asoyon.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Components.Video;

namespace Asoyon.Editor
{
    public static class AsoYtDlp
    {
        public const int PLAN_DIRECT = 0;
        public const int PLAN_RESOLVE = 1;
        public const int PLAN_REJECT = 2;

        private const string PathKey = "Asoyon.YtDlpPath";

        private static readonly string[] FileExtensions = { ".mp4", ".webm", ".mov", ".m4v", ".ogv" };

        public static string CustomPath
        {
            get { return EditorPrefs.GetString(PathKey, ""); }
            set
            {
                if (string.IsNullOrEmpty(value)) EditorPrefs.DeleteKey(PathKey);
                else EditorPrefs.SetString(PathKey, value);
            }
        }

        // The copy the VRChat client keeps next to its own data; the editor never downloads one.
        public static string ClientPath
        {
            get
            {
                DirectoryInfo product = new DirectoryInfo(Application.persistentDataPath);
                DirectoryInfo localLow = product.Parent != null ? product.Parent.Parent : null;
                return localLow == null ? "" : Path.Combine(localLow.FullName, "VRChat", "VRChat", "Tools", "yt-dlp.exe");
            }
        }

        // "" when there is no binary to run.
        public static string Find()
        {
            string custom = CustomPath;
            if (custom.Length > 0) return File.Exists(custom) ? custom : "";
            string client = ClientPath;
            return client.Length > 0 && File.Exists(client) ? client : "";
        }

        public static int Plan(string url)
        {
            string scheme = AsoUrl.Scheme(url);
            if (scheme != "http" && scheme != "https") return PLAN_DIRECT;
            foreach (string extension in FileExtensions)
            {
                if (AsoUrl.PathEndsWith(url, extension)) return PLAN_DIRECT;
            }
            return Safe(url) ? PLAN_RESOLVE : PLAN_REJECT;
        }

        // The URL is passed inside double quotes after "--"; anything that could end the quotes or the argument is refused.
        private static bool Safe(string url)
        {
            foreach (char c in url.Trim())
            {
                if (c <= ' ' || c == '"' || c == '\\' || c == 0x7F) return false;
            }
            return true;
        }

        public static string ResolveArguments(string url, int maxHeight)
        {
            if (Plan(url) != PLAN_RESOLVE) throw new ArgumentException("Not a page URL that can be resolved.", nameof(url));
            if (maxHeight < 144) maxHeight = 144;
            // Only options that the reduced build in the VRChat client accepts; it has no --no-playlist and no --no-warnings.
            return "--ignore-config --no-cache-dir"
                + " -f \"(mp4/best)[height<=?" + maxHeight + "][height>=?64][protocol^=http]\""
                + " --get-url -- \"" + url.Trim() + "\"";
        }

        // Without a format: a check asks whether the video exists, not which file the editor would play.
        public static string CheckArguments(string url)
        {
            if (Plan(url) != PLAN_RESOLVE) throw new ArgumentException("Not a page URL that can be resolved.", nameof(url));
            return "--ignore-config --no-cache-dir --get-url -- \"" + url.Trim() + "\"";
        }

        // Only a full yt-dlp knows these options. The title comes as JSON, whose escapes survive any code page.
        public static string TitleArguments(string url)
        {
            if (Plan(url) != PLAN_RESOLVE) throw new ArgumentException("Not a page URL that can be resolved.", nameof(url));
            return "--ignore-config --no-cache-dir --no-playlist --skip-download --print \"%(title)j\" -- \"" + url.Trim() + "\"";
        }

        // "" when the output holds no link.
        public static string FirstUrl(string output)
        {
            if (output == null) return "";
            foreach (string line in output.Split('\n'))
            {
                string text = line.Trim();
                string scheme = AsoUrl.Scheme(text);
                if (scheme == "http" || scheme == "https") return text;
            }
            return "";
        }

        public static VideoError ErrorFor(string errorOutput)
        {
            if (errorOutput == null) return VideoError.InvalidURL;
            if (errorOutput.Contains("HTTP Error 429")) return VideoError.RateLimited;
            if (errorOutput.Contains("HTTP Error 401") || errorOutput.Contains("HTTP Error 403")) return VideoError.AccessDenied;
            return VideoError.InvalidURL;
        }

        // The last line yt-dlp wrote that starts with "ERROR:", or "".
        public static string ErrorLine(string errorOutput)
        {
            if (errorOutput == null) return "";
            string found = "";
            foreach (string line in errorOutput.Split('\n'))
            {
                string text = line.Trim();
                if (text.StartsWith("ERROR:", StringComparison.Ordinal)) found = text;
            }
            return found;
        }
    }
}
