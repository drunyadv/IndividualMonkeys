using NUnit.Framework;
namespace OopsAllMonkeys.Adaptive.Tests
{
    public class PuzzleTests
    {
        [Test] public void HintBoundariesAndSuccess()
        {
            var p = new RotationPuzzle();
            p.Reset(new[]{1,0,0,0});
            p.Rotate(-1);
            for (int i=1;i<=4;i++)
            {
                Assert.IsFalse(p.Submit());
                Assert.AreEqual(i>=4 ? 2 : i>=2 ? 1 : 0, p.HintLevel(2,4));
            }
            for(int i=0;i<3;i++) p.Rotate(0);
            Assert.IsTrue(p.Submit());
            Assert.Zero(p.Errors);
            p.Rotate(1);
            Assert.AreEqual(4,p.Correct);
        }
    }
}
