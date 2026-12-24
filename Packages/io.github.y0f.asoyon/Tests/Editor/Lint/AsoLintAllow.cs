namespace Asoyon.Tests
{
    // The allowlists of L1, L2 and L3. An entry is added here, with its reason, by the owner of the lint.
    public sealed class AsoLintAllow
    {
        public readonly string File;
        // Null: any method of the file.
        public readonly string Method;
        public readonly string Target;
        public readonly bool Bounded;
        public readonly string Reason;

        public AsoLintAllow(string file, string method, string target, bool bounded, string reason)
        {
            File = file;
            Method = method;
            Target = target;
            Bounded = bounded;
            Reason = reason;
        }

        public static readonly AsoLintAllow[] FrameLoops =
        {
            new AsoLintAllow("AsoShortcuts.cs", "Update", null, false, "Keyboard shortcuts poll Input; the only Update of the package."),
            new AsoLintAllow("AsoOverlay.cs", "PostLateUpdate", null, false, "The fullscreen overlay is placed in front of the screen camera each frame, and only while fullscreen."),
        };

        public static readonly AsoLintAllow[] DelayedFrames =
        {
            new AsoLintAllow("AsoPlayer.Shell.cs", "_Pump", "_T_Pump", true,
                "Pump continuation: after PUMP_MAX events the rest of the inbox is taken in the next frame; it ends when the inbox is empty."),
            new AsoLintAllow("AsoSubtitles.cs", null, "_ParseSlice", true,
                "Subtitle parsing slices: 200 lines per frame; it ends when AsoSubParse.Step returns true."),
        };

        public static readonly AsoLintAllow[] SharedMaterialReads =
        {
            new AsoLintAllow("AsoBackendAVPro.cs", null, null, false, "The AVPro capture material is read to get the frame texture."),
        };

        public static AsoLintAllow Find(AsoLintAllow[] list, string file, string method, string target)
        {
            foreach (AsoLintAllow entry in list)
            {
                if (entry.File != file) continue;
                if (entry.Method != null && entry.Method != method) continue;
                if (entry.Target != null && entry.Target != target) continue;
                return entry;
            }
            return null;
        }
    }
}
