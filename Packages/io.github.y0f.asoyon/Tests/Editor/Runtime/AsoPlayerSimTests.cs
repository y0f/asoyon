using System.Reflection;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoPlayerSimTests
    {
        [TestCase("get_MediaId")]
        [TestCase("get_UrlMain")]
        [TestCase("get_UrlAlt")]
        [TestCase("get_Title")]
        [TestCase("get_AddedBy")]
        [TestCase("get_EntryId")]
        [TestCase("get_Phase")]
        [TestCase("get_Queue")]
        [TestCase("get_IsAuthority")]
        [TestCase("get_LastRefusal")]
        [TestCase("get_Bag")]
        [TestCase("get_Subtitles")]
        [TestCase("get_PeekVideoTexture")]
        [TestCase("get_NeedsUntrustedUrls")]
        [TestCase("get_LastStepMs")]
        [TestCase("get_LastTickMs")]
        [TestCase("get_InboxPeak")]
        [TestCase("get_CoreByteCount")]
        [TestCase("get_QueueByteCount")]
        [TestCase("get_HistoryByteCount")]
        [TestCase("CanDo")]
        [TestCase("SetTitle")]
        [TestCase("SetQueueTitle")]
        [TestCase("_OnAsoLocalTitle")]
        [TestCase("RollCall")]
        [TestCase("RollReply")]
        public void TheStandInHasTheExportsOfThePlayer(string method)
        {
            int count = typeof(AsoPlayerSim).GetMethod(method).GetParameters().Length;
            AsoUdonCall.Layout(typeof(AsoPlayer), method, count, out string export, out string[] parameters, out string result);
            AsoUdonCall.Layout(typeof(AsoPlayerSim), method, count, out string simExport, out _, out string simResult);
            Assert.AreEqual(export, simExport);
            foreach (string parameter in parameters)
            {
                Assert.GreaterOrEqual(AsoUdonCall.Declared(typeof(AsoPlayerSim), parameter), AsoUdonCall.Declared(typeof(AsoPlayer), parameter),
                    "AsoPlayerSim has to declare '" + parameter + "' as often as AsoPlayer: the caller may use any of the numbers");
            }
            Assert.AreEqual(result, simResult);
        }

        [Test]
        public void TheOtherMembersExist()
        {
            Assert.IsNotNull(typeof(AsoSubtitles).GetProperty("DownloadPending"));
            FieldInfo field = typeof(AsoPlayer).GetField("diagnostics");
            Assert.AreEqual(typeof(AsoDiagnostics), field.FieldType);
        }
    }
}
