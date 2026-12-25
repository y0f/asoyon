// asoyon by y0f (jonathan)
namespace Asoyon.Editor
{
    public sealed class AsoLinkAnswer
    {
        public AsoLinkState State;
        public string Title = "";
        public string Message = "";
        // The site is rate limiting, so the job must stop.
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
