// asoyon by y0f (jonathan)
namespace Asoyon.Editor
{
    // What a lookup found out about one link.
    public sealed class AsoLinkAnswer
    {
        public AsoLinkState State;
        public string Title = "";
        public string Message = "";
        // The site refuses more questions for now, so the rest of the job would only make it worse.
        public bool SlowDown;

        public static AsoLinkAnswer Works(string message = "This link works.")
        {
            return new AsoLinkAnswer { State = AsoLinkState.Works, Message = message };
        }

        public static AsoLinkAnswer Broken(string message)
        {
            return new AsoLinkAnswer { State = AsoLinkState.Broken, Message = message };
        }

        public static AsoLinkAnswer Unknown(string message, bool slowDown = false)
        {
            return new AsoLinkAnswer { Message = message, SlowDown = slowDown };
        }
    }
}
