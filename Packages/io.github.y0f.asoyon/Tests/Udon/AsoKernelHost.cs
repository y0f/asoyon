using Asoyon.Core;
using UdonSharp;

namespace Asoyon.Tests
{
    // The Udon-compiled kernel behind variables: the caller sets the arguments, runs _Run and reads the result and the arrays it passed.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoKernelHost : UdonSharpBehaviour
    {
        public const int OP_INIT = 0;
        public const int OP_POST = 1;
        public const int OP_POST_FRONT = 2;
        public const int OP_POST_REQUEST = 3;
        public const int OP_STEP = 4;
        public const int OP_TICK_INTERVAL = 5;

        public int op;
        public object[] bag;
        public int number;
        public int seed;
        public int[] argI;
        public double[] argD;
        public object[] argO;
        public double nowServer;
        public double nowLocal;
        public double samplePos;
        public double sampleDur;
        public int sampleFlags;
        public int[] cmdI;
        public double[] cmdD;
        public object[] cmdO;
        public int result;
        public float interval;

        public void _Run()
        {
            switch (op)
            {
                case OP_INIT: AsoKernel.Init(bag, number, seed); break;
                case OP_POST: result = AsoKernel.Post(bag, number, argI, argD, argO) ? 1 : 0; break;
                case OP_POST_FRONT: result = AsoKernel.PostFront(bag, number, argI, argD, argO) ? 1 : 0; break;
                case OP_POST_REQUEST: result = AsoKernel.PostRequest(bag, number, argI, argD, argO); break;
                case OP_STEP:
                    result = AsoKernel.Step(bag, nowServer, nowLocal, number, samplePos, sampleDur, sampleFlags, cmdI, cmdD, cmdO);
                    break;
                case OP_TICK_INTERVAL: interval = AsoKernel.TickInterval(bag); break;
            }
        }
    }
}
