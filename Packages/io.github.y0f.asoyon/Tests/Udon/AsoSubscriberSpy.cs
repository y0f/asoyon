using UdonSharp;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Subscribes to AsoPrefs and AsoStrings the way a UI behaviour does: it counts the events and reads back inside them.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoSubscriberSpy : UdonSharpBehaviour
    {
        public AsoPrefs prefs;
        public AsoStrings strings;
        public int restores;
        public int languageChanges;
        public float volumeAtRestore;
        public string languageAtChange;
        public string textAtChange;
        public bool setOffsetAtStart;
        public float offsetAtStart;
        public bool restoredAtStart;

        private void Start()
        {
            if (!setOffsetAtStart) return;
            restoredAtStart = prefs.Restored;
            prefs._SetFloat(AsoPrefs.KEY_OFFSET, offsetAtStart);
        }

        public void _OnAsoPrefsRestored()
        {
            restores++;
            if (Utilities.IsValid(prefs)) volumeAtRestore = prefs._GetFloat(AsoPrefs.KEY_VOLUME, -1f);
        }

        public void _OnAsoLanguageChanged()
        {
            languageChanges++;
            if (!Utilities.IsValid(strings)) return;
            languageAtChange = strings.Language;
            textAtChange = strings._Get(0);
        }
    }
}
