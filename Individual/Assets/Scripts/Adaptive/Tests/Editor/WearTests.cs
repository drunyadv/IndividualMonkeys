using NUnit.Framework;
namespace OopsAllMonkeys.Adaptive.Tests
{
    public class WearTests
    {
        [Test] public void PulseInterlockCapacityAndService()
        {
            var w = new WearRule();
            Assert.IsTrue(w.TryPulse(0, 1, 1, 2));
            Assert.IsFalse(w.TryPulse(.99, 1, 1, 2));
            Assert.AreEqual(1, w.Load);
            Assert.IsTrue(w.TryPulse(1, 1, 1, 2));
            w.TryPulse(2, 1, 1, 2);
            Assert.AreEqual(2, w.Load);
            w.Service();
            Assert.IsFalse(w.Lit(2));
            Assert.AreEqual(0, w.Load);
        }
    }
}
