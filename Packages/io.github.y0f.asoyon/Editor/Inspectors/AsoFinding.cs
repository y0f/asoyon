// asoyon by y0f (jonathan)
using System;
using UnityEditor;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // One result of the validator, as the inspector shows it.
    public sealed class AsoFinding
    {
        public string Code;
        public MessageType Severity;
        public string Message;
        public AsoConfigTab Tab;
        // Null when it concerns the whole scene.
        public AsoConfig Player;
        public Object Target;
        public string FixLabel;
        public Action Fix;
    }
}
