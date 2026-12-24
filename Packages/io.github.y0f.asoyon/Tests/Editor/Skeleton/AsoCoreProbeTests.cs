using System.IO;
using Asoyon.Editor;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoCoreProbeTests
    {
        [Test]
        public void TheProbeIsUpToDate()
        {
            string onDisk = File.ReadAllText(AsoCoreProbeGenerator.ProbePath).Replace("\r\n", "\n");
            Assert.AreEqual(AsoCoreProbeGenerator.Build(), onDisk, "Run Asoyon.Editor.AsoCoreProbeGenerator.Generate.");
        }

        [Test]
        public void TheProbeCallsEveryCoreClass()
        {
            string probe = AsoCoreProbeGenerator.Build();
            foreach (string name in new[] { "AsoNum.ToIntSat(", "AsoKernel.Step(", "AsoQueue.Enqueue(", "AsoSubParse.Begin(", "AsoSchedCore.Pump(" })
            {
                StringAssert.Contains(name, probe);
            }
        }
    }
}
