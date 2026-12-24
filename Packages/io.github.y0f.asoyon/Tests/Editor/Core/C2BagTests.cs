using NUnit.Framework;

namespace Asoyon.Tests
{
    public class C2BagTests
    {
        [Test]
        public void EveryOtherModuleAnswersAsTheseTestsAssume()
        {
            Assert.IsNull(C2Bag.Mismatch());
        }
    }
}
