using NUnit.Framework;
namespace OopsAllMonkeys.Adaptive.Tests
{
    public class ReserveTests
    {
        [Test] public void PriorityHysteresisDwellAndRepair()
        {
            var r = new ReserveRule();
            r.Evaluate(FaultStage.Overheated,1,false,0,.6f,.4f,5);
            Assert.AreEqual(ReserveMode.AisleLight,r.Mode);
            r.Evaluate(FaultStage.Overheated,.6f,true,1,.6f,.4f,5);
            Assert.AreEqual(ReserveMode.DistressBeacon,r.Mode);
            Assert.False(r.Evaluate(FaultStage.Overheated,.5f,true,7,.6f,.4f,5));
            r.Evaluate(FaultStage.Overheated,.39f,true,8,.6f,.4f,5);
            Assert.AreEqual(ReserveMode.AisleLight,r.Mode);
            r.Evaluate(FaultStage.Overheated,.9f,true,9,.6f,.4f,5);
            Assert.False(r.Evaluate(FaultStage.Overheated,.9f,false,10,.6f,.4f,5));
            r.Evaluate(FaultStage.Healthy,.9f,true,10,.6f,.4f,5);
            Assert.AreEqual(ReserveMode.Standby,r.Mode);
        }
    }
}
