// asoyon by y0f (jonathan)
namespace Asoyon.Core
{
    // The log codes of the shell. AsoK.Kernel, AsoK.Sync and AsoK.Authority hold those the kernel sends.
    public static partial class AsoK
    {
        public const int LC_LOAD_GRANT = 128;
        public const int LC_LOAD_READY = 129;
        public const int LC_LOAD_FAIL = 130;
        public const int LC_LOAD_STOP = 131;
        public const int LC_LOAD_DROP = 132;
        public const int LC_AUTH_CLAIM = 136;
        public const int LC_AUTH_BECOME = 137;
        public const int LC_AUTH_RESUME = 138;
        public const int LC_AUTH_PASSIVE = 139;
        public const int LC_AUTH_TAKEOVER = 140;
        public const int LC_REQ_SEND = 144;
        public const int LC_REQ_RESEND = 145;
        public const int LC_REQ_RESULT = 146;
        public const int LC_REQ_REFUSE = 147;
        public const int LC_NET_SERIALIZE = 152;
        public const int LC_NET_REPAIR = 153;
        public const int LC_MEDIA_START = 160;
        public const int LC_MEDIA_END = 161;
        public const int LC_QUEUE_STATE = 164;
        public const int LC_SUB_LOAD = 168;
        public const int LC_SUB_ERROR = 169;
        public const int LC_TITLE_LOAD = 172;
        public const int LC_TITLE_SET = 173;
        public const int LC_TITLE_ERROR = 174;
        public const int LC_ROLL_CALL = 180;
        public const int LC_ROLL_REPLY = 181;
    }
}
