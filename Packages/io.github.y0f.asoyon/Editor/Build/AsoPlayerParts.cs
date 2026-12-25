// asoyon by y0f (jonathan)
using System.Collections.Generic;
using UdonSharp;
using UnityEngine;

namespace Asoyon.Editor
{
    // The behaviours of one player, found by the object names of the prefab.
    public sealed class AsoPlayerParts
    {
        public readonly AsoConfig Config;
        public readonly AsoPlayer Player;
        public readonly AsoQueueStore QueueStore;
        public readonly AsoHistoryStore HistoryStore;
        public readonly AsoBackendUnity Unity;
        public readonly AsoBackendAVPro AVPro;
        public readonly AsoOutput Output;
        public readonly AsoAudio Audio;
        public readonly AsoContent Content;
        public readonly AsoTitles Titles;
        public readonly AsoSubtitles Subtitles;
        public readonly AsoPrefs Prefs;
        public readonly AsoStrings Strings;
        public readonly AsoDiagnostics Diagnostics;
        public readonly UdonSharpBehaviour[] Own;
        public readonly List<string> Missing = new List<string>();

        public AsoPlayerParts(AsoConfig config)
        {
            Config = config;
            Player = Find<AsoPlayer>("Sync");
            QueueStore = Find<AsoQueueStore>("Sync");
            HistoryStore = Find<AsoHistoryStore>("Sync");
            Unity = Find<AsoBackendUnity>("Backends/Unity");
            AVPro = Find<AsoBackendAVPro>("Backends/AVPro");
            Output = Find<AsoOutput>("Output");
            Audio = Find<AsoAudio>("Audio");
            Content = Find<AsoContent>("Content");
            Titles = Find<AsoTitles>("Content");
            Subtitles = Find<AsoSubtitles>("Subtitles");
            Prefs = Find<AsoPrefs>("Prefs");
            Strings = Find<AsoStrings>("Strings");
            Diagnostics = Find<AsoDiagnostics>("Diagnostics");
            Own = new UdonSharpBehaviour[] { Player, QueueStore, HistoryStore, Unity, AVPro, Output, Audio, Content, Titles, Subtitles, Prefs, Strings, Diagnostics };
        }

        public static string PathOf(Component component)
        {
            Transform at = component.transform;
            string path = at.name;
            while (at.parent != null)
            {
                at = at.parent;
                path = at.name + "/" + path;
            }
            return path;
        }

        private T Find<T>(string path) where T : UdonSharpBehaviour
        {
            Transform child = Config.transform.Find(path);
            T found = child != null ? child.GetComponent<T>() : null;
            if (found == null) Missing.Add(path + " (" + typeof(T).Name + ")");
            return found;
        }
    }
}
