using UdonSharp;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoHookSpy : AsoHook
    {
        public int vetoAction = -1;
        // Asks for a seek from inside the hook, once per call while positive.
        public int seekLeft;
        public int seekRequest;
        public int calls;
        public int lastAction;
        public int lastCaller;
        public string lastMain;
        public float lastValue;
        public int lastId;

        public override void _AsoBefore(AsoPlayer player, int action, VRCPlayerApi caller, VRCUrl main, VRCUrl alt, float value, int id)
        {
            calls++;
            lastAction = action;
            lastCaller = Utilities.IsValid(caller) ? caller.playerId : -1;
            lastMain = main.Get();
            lastValue = value;
            lastId = id;
            if (seekLeft > 0)
            {
                seekLeft--;
                seekRequest = player.Seek(20f);
            }
            if (action == vetoAction) cancel = true;
        }
    }
}
