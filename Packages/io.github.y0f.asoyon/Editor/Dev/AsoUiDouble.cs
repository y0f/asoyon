// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // Stands in for the player when the interface is rendered or tested. The components are real, but their methods are patched:
    // the read API returns what the scene sets, and every request is recorded.
    public sealed class AsoUiDouble : IDisposable
    {
        private const string PatchId = "io.github.y0f.asoyon.interface";
        private static readonly Type[] Types = { typeof(AsoPlayer), typeof(AsoQueueStore), typeof(AsoHistoryStore), typeof(AsoContent), typeof(AsoSubtitles), typeof(AsoTitles), typeof(AsoDiagnostics) };
        private static readonly Dictionary<object, AsoUiDouble> Owners = new Dictionary<object, AsoUiDouble>();
        private static readonly Dictionary<int, VRCPlayerApi> Players = new Dictionary<int, VRCPlayerApi>();
        private static readonly Dictionary<VRCPlayerApi, string> Names = new Dictionary<VRCPlayerApi, string>();
        private static Harmony harmony;
        private static int users;
        private static string clientLanguage = "en";

        public readonly GameObject host;
        public readonly AsoPlayer player;
        public readonly AsoStrings strings;
        public readonly AsoPrefs prefs;
        public readonly AsoAudio audioOut;
        public readonly AsoSubtitles subtitles;
        public readonly AsoDiagnostics diagnostics;

        // Requests and other calls, as "Name(argument, ...)".
        public readonly List<string> calls = new List<string>();
        public readonly HashSet<int> forbidden = new HashSet<int>();
        public int lastRequest;
        // Every delayed event, with its delay.
        public static readonly List<KeyValuePair<string, float>> Delayed = new List<KeyValuePair<string, float>>();

        private readonly Dictionary<string, object> values = new Dictionary<string, object>();

        public AsoUiDouble(string language = "en")
        {
            Install();
            users++;
            Delayed.Clear();
            host = new GameObject("Player double");
            player = host.AddComponent<AsoPlayer>();
            player.queueStore = host.AddComponent<AsoQueueStore>();
            player.historyStore = host.AddComponent<AsoHistoryStore>();
            player.content = host.AddComponent<AsoContent>();
            player.titles = host.AddComponent<AsoTitles>();
            subtitles = player.subtitles = host.AddComponent<AsoSubtitles>();
            diagnostics = player.diagnostics = host.AddComponent<AsoDiagnostics>();
            audioOut = player.audioOut = host.AddComponent<AsoAudio>();
            prefs = player.prefs = host.AddComponent<AsoPrefs>();
            player.cfgTrustedHosts = new string[0];
            audioOut.speakers = new AudioSource[0];
            audioOut.speakerBackends = new int[0];
            audioOut.speakerAudioLinkRole = new int[0];
            audioOut.speakerSides = new int[0];
            audioOut.bgmSources = new AudioSource[0];
            strings = host.AddComponent<AsoStrings>();
            strings.table = AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out strings.codes, out strings.names, out strings.draft);
            clientLanguage = language;
            // A draft language is never chosen automatically.
            if (strings.Language != language && !strings._SetLanguage(language)) throw new ArgumentException("No language " + language);
            foreach (object part in new object[] { player, player.queueStore, player.historyStore, player.content, player.titles, subtitles, diagnostics }) Owners[part] = this;

            this["AsoPlayer.CanDo"] = Answer<int>(action => !forbidden.Contains(action));
            this["AsoPlayer.FollowsShared"] = true;
            this["AsoPlayer.Speed"] = 1f;
            this["AsoPlayer.SpeedMin"] = 0.25f;
            this["AsoPlayer.SpeedMax"] = 2f;
            this["AsoPlayer.ListIndex"] = -1;
            this["AsoPlayer.TrackIndex"] = -1;
            this["AsoPlayer.UrlMain"] = VRCUrl.Empty;
            this["AsoPlayer.Title"] = "";
            this["AsoSubtitles.SelectedTrack"] = -1;
            this["AsoSubtitles.Size"] = 1f;
            Queue();
            History();
            Lists();
            Tracks();
        }

        public static AsoUiDouble Of(AsoPlayer player)
        {
            return Owners[player];
        }

        // "Type.Member": a value, or a function made by Answer for a method with arguments.
        public object this[string member]
        {
            get { return values.TryGetValue(member, out object value) ? value : null; }
            set { values[member] = value; }
        }

        public static Func<object[], object> Answer<T>(Func<T, object> of)
        {
            return a => of((T)a[0]);
        }

        public struct Entry
        {
            public int id, addedBy, flags;
            public string title, language, url;
        }

        // Like the real store, this counts and lists only the entries that are not playing.
        public void Queue(params Entry[] entries)
        {
            Entry[] Waiting() => entries.Where(e => !e.id.Equals(this["AsoQueueStore.PlayingId"])).ToArray();
            Store("AsoQueueStore", Waiting);
            this["AsoQueueStore.IndexOf"] = Answer<int>(id => Array.FindIndex(Waiting(), e => e.id == id));
        }

        public void History(params Entry[] entries)
        {
            Store("AsoHistoryStore", () => entries);
        }

        private void Store(string type, Func<Entry[]> kept)
        {
            Entry At(int i) => i >= 0 && i < kept().Length ? kept()[i] : new Entry { title = "", language = "", url = "" };
            this[type + ".Count"] = new Func<object[], object>(_ => kept().Length);
            this[type + ".IdAt"] = Answer<int>(i => At(i).id);
            this[type + ".TitleAt"] = Answer<int>(i => At(i).title ?? "");
            this[type + ".AddedByAt"] = Answer<int>(i => At(i).addedBy);
            this[type + ".FlagsAt"] = Answer<int>(i => At(i).flags);
            this[type + ".SubtitleLangAt"] = Answer<int>(i => At(i).language ?? "");
            this[type + ".MainAt"] = Answer<int>(i => new VRCUrl(At(i).url ?? ""));
        }

        public struct List
        {
            public string name;
            public int count;
            public string[] titles, languages;
        }

        public void Lists(params List[] lists)
        {
            // The search reads the arrays.
            player.content.listStart = Enumerable.Range(0, lists.Length + 1).Select(i => lists.Take(i).Sum(l => l.count)).ToArray();
            player.content.trackTitle = lists.SelectMany(l => Enumerable.Range(0, l.count).Select(i => Get(l.titles, i, "Track " + (i + 1)))).ToArray();
            this["AsoContent.ListCount"] = lists.Length;
            this["AsoContent.ListName"] = Answer<int>(i => lists[i].name);
            this["AsoContent.TrackCount"] = Answer<int>(i => i >= 0 && i < lists.Length ? lists[i].count : 0);
            this["AsoContent.TrackMain"] = new Func<object[], object>(a => VRCUrl.Empty);
            this["AsoContent.TrackTitle"] = new Func<object[], object>(a => Get(lists[(int)a[0]].titles, (int)a[1], "Track " + ((int)a[1] + 1)));
            this["AsoContent.SubtitleTrackCount"] = new Func<object[], object>(a => Get(lists[(int)a[0]].languages, (int)a[1], "") != "" ? 1 : 0);
            this["AsoContent.SubtitleLang"] = new Func<object[], object>(a => Get(lists[(int)a[0]].languages, (int)a[1], ""));
        }

        private static string Get(string[] from, int i, string missing)
        {
            return from != null && i < from.Length ? from[i] : missing;
        }

        // The value of a track is who added it, 0 for a track of the playlist.
        public void Tracks(params KeyValuePair<string, int>[] tracks)
        {
            this["AsoSubtitles.TrackCount"] = tracks.Length;
            this["AsoSubtitles.TrackLabel"] = Answer<int>(i => i >= 0 && i < tracks.Length ? tracks[i].Key : "");
            this["AsoSubtitles.TrackName"] = this["AsoSubtitles.TrackLabel"];
            this["AsoSubtitles.TrackUrlIndex"] = Answer<int>(i => i >= 0 && i < tracks.Length && tracks[i].Value > 0 ? tracks.Take(i).Count(t => t.Value > 0) : -1);
            int[] viewers = tracks.Where(t => t.Value > 0).Select(t => t.Value).ToArray();
            this["AsoPlayer.SubtitleUrlCount"] = viewers.Length;
            this["AsoPlayer.SubtitleAddedByAt"] = Answer<int>(i => i >= 0 && i < viewers.Length ? viewers[i] : -1);
        }

        public static VRCPlayerApi Join(int id, string name)
        {
            Install();
            if (Players.TryGetValue(id, out VRCPlayerApi known)) return known;
            VRCPlayerApi api = new VRCPlayerApi();
            typeof(VRCPlayerApi).GetField("mPlayerId", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(api, id);
            api.gameObject = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            api.displayName = name;
            Players[id] = api;
            Names[api] = name;
            return api;
        }

        public static void Leave(int id)
        {
            if (!Players.TryGetValue(id, out VRCPlayerApi api)) return;
            UnityEngine.Object.DestroyImmediate(api.gameObject);
            Players.Remove(id);
            Names.Remove(api);
        }

        public static void Everyone()
        {
            foreach (int id in Players.Keys.ToArray()) Leave(id);
        }

        public void Dispose()
        {
            foreach (object part in Owners.Where(o => o.Value == this).Select(o => o.Key).ToArray()) Owners.Remove(part);
            UnityEngine.Object.DestroyImmediate(host);
            if (--users > 0) return;
            harmony.UnpatchAll(PatchId);
            harmony = null;
        }

        private static void PutOff(string eventName, float delaySeconds)
        {
            Delayed.Add(new KeyValuePair<string, float>(eventName, delaySeconds));
        }

        private static void Install()
        {
            if (harmony != null) return;
            harmony = new Harmony(PatchId);
            foreach (Type type in Types)
            {
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.IsVirtual || method.Name.StartsWith("get_", StringComparison.Ordinal) && Returned(method)) continue;
                    Patch(method);
                }
            }
            MethodInfo find = typeof(VRCPlayerApi).GetMethod("GetPlayerById", BindingFlags.Public | BindingFlags.Static);
            harmony.Patch(find, new HarmonyMethod(typeof(AsoUiDouble), nameof(FindPlayer)));
            harmony.Patch(typeof(VRCPlayerApi).GetMethod("IsValid", BindingFlags.Public | BindingFlags.Instance), new HarmonyMethod(typeof(AsoUiDouble), nameof(PlayerIsHere)));
            harmony.Patch(typeof(VRCPlayerApi).GetMethod("GetCurrentLanguage", BindingFlags.Public | BindingFlags.Static), new HarmonyMethod(typeof(AsoUiDouble), nameof(ClientLanguage)));
            harmony.Patch(typeof(VRCPlayerApi).GetMethod("GetPlayerCount", BindingFlags.Public | BindingFlags.Static), new HarmonyMethod(typeof(AsoUiDouble), nameof(CountPlayers)));
            harmony.Patch(typeof(UdonSharpBehaviour).GetMethod(nameof(UdonSharpBehaviour.SendCustomEventDelayedSeconds)), new HarmonyMethod(typeof(AsoUiDouble), nameof(PutOff)));
            harmony.Patch(typeof(VRCPlayerApi).GetMethod("GetPlayers", new[] { typeof(VRCPlayerApi[]) }), new HarmonyMethod(typeof(AsoUiDouble), nameof(AllPlayers)));
        }

        // The getters of the parts return the components above.
        private static bool Returned(MethodInfo getter)
        {
            return typeof(MonoBehaviour).IsAssignableFrom(getter.ReturnType);
        }

        private static void Patch(MethodInfo method)
        {
            Type[] given = method.GetParameters().Select(p => p.ParameterType).ToArray();
            bool returns = method.ReturnType != typeof(void);
            string name = (returns ? "Read" : "Call") + given.Length;
            MethodInfo prefix = typeof(AsoUiDouble).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            if (prefix == null) return;
            Type[] all = returns ? given.Concat(new[] { method.ReturnType }).ToArray() : given;
            if (all.Length > 0) prefix = prefix.MakeGenericMethod(all);
            harmony.Patch(method, new HarmonyMethod(prefix));
        }

        private static bool Call0(object __instance, MethodBase __originalMethod) { return Note(__instance, __originalMethod); }
        private static bool Call1<A>(object __instance, MethodBase __originalMethod, A __0) { return Note(__instance, __originalMethod, __0); }
        private static bool Call2<A, B>(object __instance, MethodBase __originalMethod, A __0, B __1) { return Note(__instance, __originalMethod, __0, __1); }
        private static bool Read0<T>(object __instance, MethodBase __originalMethod, ref T __result) { return Give(__instance, __originalMethod, ref __result); }
        private static bool Read1<A, T>(object __instance, MethodBase __originalMethod, A __0, ref T __result) { return Give(__instance, __originalMethod, ref __result, __0); }
        private static bool Read2<A, B, T>(object __instance, MethodBase __originalMethod, A __0, B __1, ref T __result) { return Give(__instance, __originalMethod, ref __result, __0, __1); }
        private static bool Read3<A, B, C, T>(object __instance, MethodBase __originalMethod, A __0, B __1, C __2, ref T __result) { return Give(__instance, __originalMethod, ref __result, __0, __1, __2); }
        private static bool Read4<A, B, C, D, T>(object __instance, MethodBase __originalMethod, A __0, B __1, C __2, D __3, ref T __result) { return Give(__instance, __originalMethod, ref __result, __0, __1, __2, __3); }
        private static bool Read6<A, B, C, D, E, F, T>(object __instance, MethodBase __originalMethod, A __0, B __1, C __2, D __3, E __4, F __5, ref T __result) { return Give(__instance, __originalMethod, ref __result, __0, __1, __2, __3, __4, __5); }

        private static bool FindPlayer(int __0, ref VRCPlayerApi __result)
        {
            Players.TryGetValue(__0, out __result);
            return false;
        }

        private static bool PlayerIsHere(VRCPlayerApi __instance, ref bool __result)
        {
            __result = Names.ContainsKey(__instance);
            return false;
        }

        private static bool ClientLanguage(ref string __result)
        {
            __result = clientLanguage;
            return false;
        }

        private static bool CountPlayers(ref int __result)
        {
            __result = Players.Count;
            return false;
        }

        private static bool AllPlayers(VRCPlayerApi[] __0, ref VRCPlayerApi[] __result)
        {
            Players.OrderBy(p => p.Key).Select(p => p.Value).ToArray().CopyTo(__0, 0);
            __result = __0;
            return false;
        }

        private static string Member(MethodBase method)
        {
            string name = method.IsSpecialName && method.Name.StartsWith("get_", StringComparison.Ordinal) ? method.Name.Substring(4) : method.Name;
            return method.DeclaringType.Name + "." + name;
        }

        private static string Written(object value)
        {
            if (value is VRCUrl url) return url.Get();
            if (value is VRCPlayerApi api) return Names.TryGetValue(api, out string name) ? name : "?";
            return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static bool Note(object instance, MethodBase method, params object[] given)
        {
            if (!Owners.TryGetValue(instance, out AsoUiDouble owner)) return true;
            owner.calls.Add(method.Name + "(" + string.Join(", ", given.Select(Written)) + ")");
            if (owner.values.TryGetValue(Member(method), out object value)) ((Func<object[], object>)value)(given);
            return false;
        }

        private static bool Give<T>(object instance, MethodBase method, ref T result, params object[] given)
        {
            if (!Owners.TryGetValue(instance, out AsoUiDouble owner)) return true;
            if (owner.values.TryGetValue(Member(method), out object value))
            {
                object answer = value is Func<object[], object> of ? of(given) : value;
                result = answer == null ? default : (T)answer;
                if (method.DeclaringType != typeof(AsoPlayer) || typeof(T) != typeof(int) || method.IsSpecialName || !IsRequest(method)) return false;
                owner.calls.Add(method.Name + "(" + string.Join(", ", given.Select(Written)) + ")");
                return false;
            }
            if (IsRequest(method))
            {
                owner.calls.Add(method.Name + "(" + string.Join(", ", given.Select(Written)) + ")");
                result = (T)(object)++owner.lastRequest;
                return false;
            }
            result = typeof(T) == typeof(string) ? (T)(object)"" : typeof(T) == typeof(VRCUrl) ? (T)(object)VRCUrl.Empty : default;
            return false;
        }

        // Every other method of the player that returns an int returns a request id.
        private static bool IsRequest(MethodBase method)
        {
            return method.DeclaringType == typeof(AsoPlayer) && !method.IsSpecialName && ((MethodInfo)method).ReturnType == typeof(int)
                && method.Name != nameof(AsoPlayer.TierOf) && method.Name != nameof(AsoPlayer.SubtitleAddedByAt);
        }
    }
}
