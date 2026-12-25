using UdonSharp;
using VRC.Udon;

namespace Asoyon.Tests
{
    // Copies the synced variables of one behaviour to its twin, because ClientSim does not sync them.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoLoopbackBridge : UdonSharpBehaviour
    {
        public UdonBehaviour source;
        public UdonBehaviour target;
        public string[] variables;

        public void _Carry()
        {
            for (int i = 0; i < variables.Length; i++)
            {
                object value = source.GetProgramVariable(variables[i]);
                // Two clients never share an array instance.
                if (value != null && value.GetType().IsArray) value = ((System.Array)value).Clone();
                target.SetProgramVariable(variables[i], value);
            }
        }
    }
}
