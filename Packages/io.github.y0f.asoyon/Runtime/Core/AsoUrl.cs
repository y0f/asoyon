// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;

namespace Asoyon.Core
{
    public static class AsoUrl
    {
        // Lower case; "" when the text has no valid scheme before "://". Leading white space is skipped.
        public static string Scheme(string text)
        {
            if (text == null) return "";
            int at = text.IndexOf("://", StringComparison.Ordinal);
            if (at <= 0) return "";
            char[] chars = text.Substring(0, at).ToCharArray();
            int from = -1;
            for (int i = 0; i < at; i++)
            {
                int c = chars[i];
                if (from < 0)
                {
                    if (c <= ' ') continue;
                    if (!IsLetter(c)) return "";
                    from = i;
                }
                else if (!IsLetter(c) && (c < '0' || c > '9') && c != '+' && c != '-' && c != '.') return "";
            }
            if (from < 0) return "";
            return text.Substring(from, at - from).ToLowerInvariant();
        }

        public static bool IsLiveScheme(string text)
        {
            return IsLive(Scheme(text));
        }

        // A Twitch channel or a VRCDN stream. Recordings and clips on Twitch have a longer path than a channel.
        public static bool IsKnownLive(string text)
        {
            string host = AsoHost.Host(text);
            if (host == "stream.vrcdn.live") return true;
            if (host != "twitch.tv" && host != "www.twitch.tv" && host != "m.twitch.tv") return false;
            string path = Path(text);
            if (path.Length < 2) return false;
            int slash = path.IndexOf('/', 1);
            return slash < 0 || slash == path.Length - 1;
        }

        // Ignores case, query and fragment.
        public static bool PathEndsWith(string text, string extension)
        {
            return extension != null && extension.Length > 0 && EndsWith(Path(text), extension.ToLowerInvariant());
        }

        public static double StartSeconds(string text)
        {
            if (text == null) return -1.0;
            int hash = text.IndexOf('#');
            int end = hash < 0 ? text.Length : hash;
            int query = text.IndexOf('?');
            int ms = -1;
            if (query >= 0 && query < end) ms = ParamMs(text, query + 1, end);
            if (ms < 0 && hash >= 0) ms = ParamMs(text, hash + 1, text.Length);
            return ms < 0 ? -1.0 : ms / 1000.0;
        }

        public static int PickBackend(string text, int entryFlags, int syncedHint, int viewerOverride, int defaultBackend, bool preferUnityForFiles, bool inEditor)
        {
            if (inEditor) return AsoK.BACKEND_UNITY;
            string scheme = Scheme(text);
            if (IsLive(scheme)) return AsoK.BACKEND_AVPRO;
            string path = Path(text);
            if ((entryFlags & AsoK.EF_LIVE) != 0 || EndsWith(path, ".m3u8") || EndsWith(path, ".mpd")) return AsoK.BACKEND_AVPRO;
            // Both backends play the web schemes; the override must not apply to any other scheme.
            if (IsBackend(viewerOverride) && (scheme == "http" || scheme == "https")) return viewerOverride;
            int entryHint = (entryFlags & AsoK.EF_BACKEND_MASK) >> AsoK.EF_BACKEND_SHIFT;
            if (IsBackend(entryHint)) return entryHint;
            if (IsBackend(syncedHint)) return syncedHint;
            if (preferUnityForFiles && (EndsWith(path, ".mp4") || EndsWith(path, ".webm") || EndsWith(path, ".mov") || EndsWith(path, ".m4v") || EndsWith(path, ".ogv"))) return AsoK.BACKEND_UNITY;
            return defaultBackend == AsoK.BACKEND_UNITY ? AsoK.BACKEND_UNITY : AsoK.BACKEND_AVPRO;
        }

        public static int LocalBlock(string text, int platform, bool anyBackendCanPlay, bool knownDead, bool viewerInitiated)
        {
            if ((platform == AsoK.PLATFORM_ANDROID || platform == AsoK.PLATFORM_IOS) && Scheme(text) == "http") return AsoK.FAIL_INSECURE;
            if (!anyBackendCanPlay) return AsoK.FAIL_UNSUPPORTED;
            if (knownDead && !viewerInitiated) return AsoK.FAIL_KNOWN_DEAD;
            return AsoK.FAIL_NONE;
        }

        public static int Hash(string text)
        {
            if (text == null) return AsoNum.FNV_OFFSET;
            char[] chars = text.ToCharArray();
            return AsoNum.Fnv1a(chars, chars.Length);
        }

        public static bool IsLive(string scheme)
        {
            return scheme == "rtsp" || scheme == "rtmp" || scheme == "rtspt" || scheme == "rtspu" || scheme == "rtmps" || scheme == "rtsps";
        }

        static bool IsBackend(int backend)
        {
            return backend == AsoK.BACKEND_UNITY || backend == AsoK.BACKEND_AVPRO;
        }

        static bool IsLetter(int c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        // Lower case, without the host: "https://a.com" must not end in ".com".
        static string Path(string text)
        {
            if (text == null) return "";
            int end = text.Length;
            int query = text.IndexOf('?');
            if (query >= 0) end = query;
            int hash = text.IndexOf('#');
            if (hash >= 0 && hash < end) end = hash;
            int start = 0;
            int at = text.IndexOf("://", StringComparison.Ordinal);
            if (at > 0 && at < end)
            {
                start = text.IndexOf('/', at + 3);
                if (start < 0 || start > end) return "";
            }
            return text.Substring(start, end - start).Trim().ToLowerInvariant();
        }

        static bool EndsWith(string path, string extension)
        {
            int cut = path.Length - extension.Length;
            return cut >= 0 && path.Substring(cut) == extension;
        }

        // First "t" or "start" parameter of text[from, to) that parses, in milliseconds, else -1.
        static int ParamMs(string text, int from, int to)
        {
            while (from < to)
            {
                int amp = text.IndexOf('&', from, to - from);
                int end = amp < 0 ? to : amp;
                int eq = text.IndexOf('=', from, end - from);
                if (eq > from)
                {
                    string key = text.Substring(from, eq - from);
                    if (key == "t" || key == "start")
                    {
                        char[] value = text.Substring(eq + 1, end - eq - 1).ToCharArray();
                        int ms = AsoText.ParseTimeMs(value, 0, value.Length);
                        if (ms >= 0) return ms;
                    }
                }
                from = end + 1;
            }
            return -1;
        }
    }
}
