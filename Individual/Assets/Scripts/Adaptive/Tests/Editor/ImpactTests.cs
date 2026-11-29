using NUnit.Framework;
namespace OopsAllMonkeys.Adaptive.Tests
{
    public class ImpactTests
    {
        [Test] public void ThresholdDuplicateClampAndRepair()
        {
            var r = new ImpactRule();
            Assert.IsFalse(r.Strike(2,2,.1f,0,.2f));
            Assert.IsTrue(r.Strike(4,2,.1f,0,.2f));
            Assert.AreEqual(.2f,r.Damage,.0001f);
            Assert.IsFalse(r.Strike(99,2,.1f,.1,.2f));
            r.Strike(99,2,.1f,1,.2f);
            Assert.AreEqual(1,r.Damage);
            r.Repair();
            Assert.Zero(r.Damage);
        }
    }
}
