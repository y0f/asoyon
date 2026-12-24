using System;
using Asoyon.Core;
using Asoyon.Tests.Sim;
using VRC.SDKBase;
using VRC.Udon.ClientBindings;
using VRC.Udon.ClientBindings.Interfaces;
using VRC.Udon.Common.Interfaces;

namespace Asoyon.Tests
{
    public sealed class AsoKernelMismatch : Exception
    {
        public AsoKernelMismatch(string message) : base(message) { }
    }

    // The Udon-compiled kernel of AsoKernelHost on a virtual machine of its own, without a scene: one per thread runs beside the others.
    public sealed class AsoUdonKernel
    {
        private static readonly object[] None = { null };

        private readonly IUdonVM vm;
        private readonly IUdonProgram program;
        private readonly uint entry;

        public AsoUdonKernel(IUdonProgram loaded)
        {
            program = loaded;
            IUdonClientInterface client = new UdonClientInterface(null, null, null);
            vm = client.ConstructUdonVM();
            if (!vm.LoadProgram(program)) throw new InvalidOperationException("the program of AsoKernelHost does not load");
            entry = program.EntryPoints.GetAddressFromSymbol("_Run");
        }

        public void Set(string name, object value)
        {
            program.Heap.SetHeapVariable(program.SymbolTable.GetAddressFromSymbol(name), value, value == null ? typeof(object) : value.GetType());
        }

        public object Get(string name)
        {
            return program.Heap.GetHeapVariable(program.SymbolTable.GetAddressFromSymbol(name));
        }

        public void Run(int op)
        {
            Set("op", op);
            vm.SetProgramCounter(entry);
            uint left = vm.Interpret();
            if (left != 0) throw new AsoKernelMismatch("the Udon program halted, code " + left);
        }

        public void Arguments(object[] bag, int number, int[] argI, double[] argD, object[] argO)
        {
            Set("bag", bag);
            Set("number", number);
            Set("argI", argI);
            Set("argD", argD);
            Set("argO", argO);
        }
    }

    // Runs every call on the C# kernel and on the Udon kernel, each with a bag of its own, and compares everything they leave behind.
    public sealed class AsoTwinKernel : ISimKernel
    {
        private readonly AsoUdonKernel udon;
        private readonly CoreKernel core = new CoreKernel();
        private readonly object[] twin = new object[AsoK.BAG_COUNT];
        private readonly int[] argI = new int[AsoK.ARG_I];
        private readonly double[] argD = new double[AsoK.ARG_D];
        private readonly object[] argO = new object[AsoK.ARG_O];
        private readonly int[] cmdI = new int[AsoK.CMD_CAP * AsoK.COMMAND_STRIDE];
        private readonly double[] cmdD = new double[AsoK.CMD_CAP];
        private readonly object[] cmdO = new object[AsoK.CMD_CAP];
        private string call = "";

        public int Steps { get; private set; }

        public AsoTwinKernel(AsoUdonKernel udon)
        {
            this.udon = udon;
        }

        public void Init(object[] bag, int localPlayerId, int seed)
        {
            Follow(bag);
            core.Init(bag, localPlayerId, seed);
            udon.Set("bag", twin);
            udon.Set("number", localPlayerId);
            udon.Set("seed", seed);
            call = "Init";
            udon.Run(AsoKernelHost.OP_INIT);
            Compare(bag);
        }

        public bool Post(object[] bag, int ev, int[] i, double[] d, object[] o)
        {
            Begin(bag, "Post", ev, i, d, o);
            bool expected = core.Post(bag, ev, i, d, o);
            udon.Run(AsoKernelHost.OP_POST);
            End(bag, expected ? 1 : 0, i, d, o);
            return expected;
        }

        public bool PostFront(object[] bag, int ev, int[] i, double[] d, object[] o)
        {
            Begin(bag, "PostFront", ev, i, d, o);
            bool expected = core.PostFront(bag, ev, i, d, o);
            udon.Run(AsoKernelHost.OP_POST_FRONT);
            End(bag, expected ? 1 : 0, i, d, o);
            return expected;
        }

        public int PostRequest(object[] bag, int kind, int[] i, double[] d, object[] o)
        {
            Begin(bag, "PostRequest", kind, i, d, o);
            int expected = core.PostRequest(bag, kind, i, d, o);
            udon.Run(AsoKernelHost.OP_POST_REQUEST);
            End(bag, expected, i, d, o);
            return expected;
        }

        public int Pending(object[] bag)
        {
            return core.Pending(bag);
        }

        public float TickInterval(object[] bag)
        {
            Follow(bag);
            float expected = core.TickInterval(bag);
            udon.Set("bag", twin);
            udon.Run(AsoKernelHost.OP_TICK_INTERVAL);
            float actual = (float)udon.Get("interval");
            if (!expected.Equals(actual)) throw new AsoKernelMismatch("TickInterval gives " + actual + " in Udon and " + expected + " in C#");
            return expected;
        }

        public void Peek(object[] bag, int[] cause)
        {
            core.Peek(bag, cause);
        }

        public int Step(object[] bag, double nowServer, double nowLocal, int ownerId, double samplePos, double sampleDur, int sampleFlags,
            int[] ci, double[] cd, object[] co)
        {
            Follow(bag);
            call = "Step " + Steps + " for event " + AsoInbox.PeekEvent(bag) + "/" + AsoInbox.PeekArg(bag, 0);
            Steps++;
            Array.Copy(ci, cmdI, ci.Length);
            Array.Copy(cd, cmdD, cd.Length);
            Array.Copy(co, cmdO, co.Length);
            udon.Set("bag", twin);
            udon.Set("number", ownerId);
            udon.Set("nowServer", nowServer);
            udon.Set("nowLocal", nowLocal);
            udon.Set("samplePos", samplePos);
            udon.Set("sampleDur", sampleDur);
            udon.Set("sampleFlags", sampleFlags);
            udon.Set("cmdI", cmdI);
            udon.Set("cmdD", cmdD);
            udon.Set("cmdO", cmdO);
            udon.Run(AsoKernelHost.OP_STEP);
            int actual = (int)udon.Get("result");
            int count = core.Step(bag, nowServer, nowLocal, ownerId, samplePos, sampleDur, sampleFlags, ci, cd, co);
            if (actual != count) throw Mismatch("commands", count, actual);
            for (int k = 0; k < count; k++)
            {
                for (int n = 0; n < AsoK.COMMAND_STRIDE; n++) Same("command " + k + " number " + n, ci[k * AsoK.COMMAND_STRIDE + n], cmdI[k * AsoK.COMMAND_STRIDE + n]);
                Same("command " + k + " value", cd[k], cmdD[k]);
                Same("command " + k + " object", co[k], cmdO[k]);
            }
            Compare(bag);
            return count;
        }

        private void Begin(object[] bag, string name, int number, int[] i, double[] d, object[] o)
        {
            Follow(bag);
            call = name + " " + number;
            Array.Copy(i, argI, i.Length);
            Array.Copy(d, argD, d.Length);
            Array.Copy(o, argO, o.Length);
            udon.Arguments(twin, number, argI, argD, argO);
        }

        private void End(object[] bag, int expected, int[] i, double[] d, object[] o)
        {
            int actual = (int)udon.Get("result");
            if (actual != expected) throw Mismatch("result", expected, actual);
            Same("argument numbers", i, argI);
            Same("argument values", d, argD);
            Same("argument objects", o, argO);
            Compare(bag);
        }

        // After a call both bags are equal, so what differs before the next one was written by the simulated shell: the network, the config.
        private void Follow(object[] bag)
        {
            for (int slot = 0; slot < bag.Length; slot++)
            {
                if (Difference(bag[slot], twin[slot]) != null) twin[slot] = Clone(bag[slot]);
            }
        }

        private void Compare(object[] bag)
        {
            for (int slot = 0; slot < bag.Length; slot++) Same("bag " + slot, bag[slot], twin[slot]);
        }

        private void Same(string what, object expected, object actual)
        {
            string difference = Difference(expected, actual);
            if (difference != null) throw new AsoKernelMismatch(call + ": " + what + difference);
        }

        private Exception Mismatch(string what, object expected, object actual)
        {
            return new AsoKernelMismatch(call + ": " + what + " " + actual + " in Udon, " + expected + " in C#");
        }

        private static object Clone(object value)
        {
            Array array = value as Array;
            if (array == null) return value;
            array = (Array)array.Clone();
            object[] nested = array as object[];
            if (nested != null)
            {
                for (int i = 0; i < nested.Length; i++) nested[i] = Clone(nested[i]);
            }
            return array;
        }

        public static string Difference(object expected, object actual)
        {
            if (ReferenceEquals(expected, actual)) return null;
            if (expected == null || actual == null) return Tell(expected, actual);
            if (expected.GetType() != actual.GetType()) return " is a " + actual.GetType().Name + " in Udon and a " + expected.GetType().Name + " in C#";
            if (expected is int[] ei)
            {
                int[] ai = (int[])actual;
                if (ei.Length != ai.Length) return Tell(ei.Length, ai.Length);
                for (int i = 0; i < ei.Length; i++) if (ei[i] != ai[i]) return "[" + i + "]" + Tell(ei[i], ai[i]);
                return null;
            }
            if (expected is double[] ed)
            {
                double[] ad = (double[])actual;
                if (ed.Length != ad.Length) return Tell(ed.Length, ad.Length);
                for (int i = 0; i < ed.Length; i++)
                {
                    if (BitConverter.DoubleToInt64Bits(ed[i]) != BitConverter.DoubleToInt64Bits(ad[i]) && !(double.IsNaN(ed[i]) && double.IsNaN(ad[i])))
                    {
                        return "[" + i + "]" + Tell(ed[i].ToString("R"), ad[i].ToString("R"));
                    }
                }
                return null;
            }
            if (expected is VRCUrl url) return url.Get() == ((VRCUrl)actual).Get() ? null : Tell(url.Get(), ((VRCUrl)actual).Get());
            if (expected is Array left)
            {
                Array right = (Array)actual;
                if (left.Length != right.Length) return " length" + Tell(left.Length, right.Length);
                for (int i = 0; i < left.Length; i++)
                {
                    string inner = Difference(left.GetValue(i), right.GetValue(i));
                    if (inner != null) return "[" + i + "]" + inner;
                }
                return null;
            }
            return expected.Equals(actual) ? null : Tell(expected, actual);
        }

        private static string Tell(object expected, object actual)
        {
            return " is " + (actual ?? "null") + " in Udon and " + (expected ?? "null") + " in C#";
        }
    }
}
