// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using VRC.SDKBase;
using VRC.Udon.Serialization.OdinSerializer;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoStrings : UdonSharpBehaviour
    {
        public const string EVENT_CHANGED = "_OnAsoLanguageChanged";

        [OdinSerialize] public string[][] table;
        public string[] codes;
        public string[] names;
        public bool[] draft;
        public AsoPrefs prefs;
        public UdonSharpBehaviour[] subscribers;

        private bool ready;
        private int current;
        private int english;
        private bool manual;
        // The viewer has picked a language or Automatic, now or on an earlier visit.
        private bool chosen;
        private bool fallback;
        private int draftOfSystem = -1;
        private int announcedOffer = -1;

        public string Language
        {
            get
            {
                EnsureInit();
                return LanguageCode(current);
            }
        }

        public int LanguageIndex
        {
            get
            {
                EnsureInit();
                return current;
            }
        }

        public bool LanguageIsManual
        {
            get
            {
                EnsureInit();
                return manual;
            }
        }

        // English stands in, because the language of VRChat has no reviewed translation.
        public bool LanguageIsFallback
        {
            get
            {
                EnsureInit();
                return !manual && fallback;
            }
        }

        // The draft in the language of VRChat, until the viewer has made a choice. Otherwise -1.
        public int OfferedLanguage
        {
            get
            {
                EnsureInit();
                return Offer();
            }
        }

        public int LanguageCount
        {
            get { return codes == null ? 0 : codes.Length; }
        }

        public string LanguageCode(int index)
        {
            return index >= 0 && index < LanguageCount && codes[index] != null ? codes[index] : "";
        }

        public string LanguageName(int index)
        {
            return names != null && index >= 0 && index < names.Length && names[index] != null ? names[index] : LanguageCode(index);
        }

        public bool LanguageIsDraft(int index)
        {
            return draft != null && index >= 0 && index < draft.Length && draft[index];
        }

        public string _Get(int stringId)
        {
            EnsureInit();
            string text = Lookup(current, stringId);
            if (text == null) text = Lookup(english, stringId);
            return text == null ? "" : text;
        }

        public string _Format1(int stringId, string arg)
        {
            return _Get(stringId).Replace("{0}", arg == null ? "" : arg);
        }

        public bool _SetLanguage(string code)
        {
            EnsureInit();
            if (string.IsNullOrEmpty(code))
            {
                manual = false;
                chosen = true;
                Save("");
                Apply(Automatic(VRCPlayerApi.GetCurrentLanguage()));
                return true;
            }
            int index = Find(code);
            if (index < 0) return false;
            manual = true;
            chosen = true;
            Save(codes[index]);
            Apply(index);
            return true;
        }

        public void _OnAsoPrefsRestored()
        {
            EnsureInit();
            Apply(Choose());
        }

        public override void OnLanguageChanged(string language)
        {
            EnsureInit();
            if (!manual) Apply(Automatic(language));
        }

        private void Start()
        {
            EnsureInit();
        }

        // Sends no event: this may run inside a subscriber's first _Get, and an event would re-enter that call.
        private void EnsureInit()
        {
            if (ready) return;
            ready = true;
            english = Find("en");
            if (english < 0) english = 0;
            current = Choose();
            announcedOffer = Offer();
        }

        private int Choose()
        {
            if (Utilities.IsValid(prefs) && prefs.Restored)
            {
                string choice = prefs._GetString(AsoPrefs.KEY_LANG, null);
                chosen = choice != null;
                int saved = Find(choice);
                manual = saved >= 0;
                if (manual) return saved;
            }
            return manual ? current : Automatic(VRCPlayerApi.GetCurrentLanguage());
        }

        // What the viewer chose before is unknown until the settings are restored.
        private int Offer()
        {
            bool known = !Utilities.IsValid(prefs) || prefs.Restored;
            return known && !chosen ? draftOfSystem : -1;
        }

        private void Save(string code)
        {
            if (Utilities.IsValid(prefs)) prefs._SetString(AsoPrefs.KEY_LANG, code);
        }

        private void Apply(int index)
        {
            int offer = Offer();
            if (index == current && offer == announcedOffer) return;
            current = index;
            announcedOffer = offer;
            if (subscribers == null) return;
            for (int i = 0; i < subscribers.Length; i++)
            {
                if (Utilities.IsValid(subscribers[i])) subscribers[i].SendCustomEvent(EVENT_CHANGED);
            }
        }

        // A draft is never chosen automatically, only offered.
        private int Automatic(string system)
        {
            int reviewed = Match(system, false);
            fallback = reviewed < 0;
            draftOfSystem = fallback ? Match(system, true) : -1;
            return fallback ? english : reviewed;
        }

        private int Match(string system, bool drafts)
        {
            if (string.IsNullOrEmpty(system)) return -1;
            string wanted = system.ToLowerInvariant();
            string wantedBase = Base(wanted);
            int sameBase = -1;
            int related = -1;
            for (int i = 0; i < LanguageCount; i++)
            {
                if (codes[i] == null || LanguageIsDraft(i) != drafts) continue;
                string code = codes[i].ToLowerInvariant();
                if (code == wanted) return i;
                if (code == wantedBase) sameBase = i;
                else if (related < 0 && Base(code) == wantedBase) related = i;
            }
            return sameBase >= 0 ? sameBase : related;
        }

        private string Base(string code)
        {
            int dash = code.IndexOf('-');
            return dash < 0 ? code : code.Substring(0, dash);
        }

        private int Find(string code)
        {
            if (string.IsNullOrEmpty(code)) return -1;
            for (int i = 0; i < LanguageCount; i++)
            {
                if (codes[i] == code) return i;
            }
            return -1;
        }

        private string Lookup(int language, int stringId)
        {
            if (table == null || language < 0 || language >= table.Length) return null;
            string[] row = table[language];
            if (row == null || stringId < 0 || stringId >= row.Length) return null;
            return row[stringId];
        }
    }
}
