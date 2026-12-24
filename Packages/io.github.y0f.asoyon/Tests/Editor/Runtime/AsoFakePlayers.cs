using System;
using System.Reflection;
using UnityEngine;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    // Players for compiled programs in play mode without ClientSim. Player 1 to n join; localId is this client.
    // Leaving play mode reloads the domain and with it the delegates and the list.
    public static class AsoFakePlayers
    {
        // What ClientSim would answer, set before the first behaviour starts; ClientSim replaces it where it runs.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Answer()
        {
            if (VRCPlayerApi._GetCurrentLanguage == null) VRCPlayerApi._GetCurrentLanguage = () => "en";
            PropertyInfo queued = typeof(NetworkCalling).GetProperty("GetAllQueuedEventsProxy", BindingFlags.Static | BindingFlags.NonPublic);
            if (queued.GetValue(null) != null) return;
            queued.SetValue(null, Delegate.CreateDelegate(queued.PropertyType, typeof(AsoFakePlayers), nameof(QueuedEvents)));
        }

        private static int QueuedEvents()
        {
            return 0;
        }

        public static void Join(int localId, params string[] names)
        {
            VRCPlayerApi.AllPlayers.Clear();
            VRCPlayerApi local = null;
            FieldInfo valid = typeof(VRCPlayerApi).GetField("_isValid", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < names.Length; i++)
            {
                VRCPlayerApi player = new VRCPlayerApi { displayName = names[i], isLocal = i + 1 == localId, gameObject = new GameObject(names[i]) };
                valid.SetValue(player, true);
                VRCPlayerApi.AllPlayers.Add(player);
                if (player.isLocal) local = player;
            }
            VRCPlayerApi._GetPlayerId = p => VRCPlayerApi.AllPlayers.IndexOf(p) + 1;
            VRCPlayerApi._GetPlayerById = id => id > 0 && id <= VRCPlayerApi.AllPlayers.Count ? VRCPlayerApi.AllPlayers[id - 1] : null;
            VRCPlayerApi._IsUserInVR = p => false;
            Networking._LocalPlayer = () => local;
        }
    }
}
