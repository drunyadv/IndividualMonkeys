using NUnit.Framework;
namespace OopsAllMonkeys.Adaptive.Tests
{
    public class AssistanceTests
    {
        [Test] public void IdleRequiresActivityAndConfirmationExpires()
        {
            var a = new AssistanceRule();
            a.Observe(PuzzleAction.Open,0,0,0,2);
            Assert.AreEqual(HelpKind.None,a.Choose(99,8,4,2));
            a.Observe(PuzzleAction.Turn,1,0,100,2);
            Assert.AreEqual(HelpKind.Confirm,a.Choose(101,8,4,2));
            Assert.AreEqual(HelpKind.None,a.Choose(102,8,4,2));
            Assert.AreEqual(HelpKind.Hint,a.Choose(108,8,4,2));
        }
        [Test] public void PointProgressSuccessAndClose()
        {
            var a = new AssistanceRule();
            a.Observe(PuzzleAction.Open,0,0,0,2);
            a.Observe(PuzzleAction.Reject,1,4,1,2);
            Assert.AreEqual(HelpKind.Point,a.Choose(1,8,4,2));
            a.Observe(PuzzleAction.Turn,2,4,2,2);
            Assert.AreEqual(HelpKind.Confirm,a.Choose(2,8,4,2));
            a.Observe(PuzzleAction.Accept,4,0,3,2);
            Assert.AreEqual(HelpKind.None,a.Choose(11,8,4,2));
            a.Observe(PuzzleAction.Close,4,0,12,2);
            Assert.AreEqual(HelpKind.None,a.Choose(30,8,4,2));
        }
    }
}
