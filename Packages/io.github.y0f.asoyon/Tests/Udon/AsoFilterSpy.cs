using UdonSharp;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoFilterSpy : AsoUrlFilter
    {
        public string refuse = "";
        public int calls;
        public int lastCaller;

        public override bool _AsoAllowUrl(AsoPlayer player, VRCPlayerApi caller, VRCUrl main, VRCUrl alt)
        {
            calls++;
            lastCaller = Utilities.IsValid(caller) ? caller.playerId : -1;
            return refuse.Length == 0 || !main.Get().Contains(refuse);
        }
    }
}
