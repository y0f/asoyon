// asoyon by y0f (jonathan)
#if COMPILER_UDONSHARP
using VRC.SDKBase;
#endif

namespace Asoyon.Core
{
    public static class AsoTime
    {
        private const double HALF_WRAP = 2147483.648;
        private const double WRAP = 4294967.296;

        public static double Delta(double now, double then)
        {
#if COMPILER_UDONSHARP
            return Networking.CalculateServerDeltaTime(now, then);
#else
            return ModelDelta(now, then);
#endif
        }

        public static double ModelDelta(double now, double then)
        {
            double d = now - then;
            if (d > HALF_WRAP) d -= WRAP;
            else if (d < -HALF_WRAP) d += WRAP;
            return d;
        }
    }
}
