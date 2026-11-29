using NUnit.Framework;

namespace OopsAllMonkeys.Adaptive.Tests
{
    public class FaultTests
    {
        [Test] public void HealthyCircuitDoesNotAge()
        {
            var fault = new FaultRule();
            fault.Evaluate(100, 6, 14);
            Assert.AreEqual(FaultStage.Healthy, fault.Stage);
        }

        [Test] public void ReopeningDoesNotPostponeEitherThreshold()
        {
            var fault = new FaultRule();
            fault.Open(10);
            fault.Open(15);
            fault.Evaluate(15.99, 6, 14);
            Assert.AreEqual(FaultStage.Open, fault.Stage);
            fault.Evaluate(16, 6, 14);
            Assert.AreEqual(FaultStage.Overheated, fault.Stage);
            fault.Evaluate(24, 6, 14);
            Assert.AreEqual(FaultStage.Cutoff, fault.Stage);
            fault.Repair();
            fault.Open(25);
            Assert.AreEqual(0, fault.Age(25));
        }
    }
}
