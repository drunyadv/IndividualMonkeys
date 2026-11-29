namespace OopsAllMonkeys.Adaptive
{
    public enum HelpKind { None, Hint, Point, Confirm }

    public sealed class AssistanceRule
    {
        private bool active, attempted, solved;
        private double lastAction, confirmUntil;
        private int previousCorrect, errors;
        public void Observe(PuzzleAction action, int correct, int mistakes, double now, float confirmation)
        {
            errors = mistakes;
            if (action == PuzzleAction.Open || action == PuzzleAction.Restart || action == PuzzleAction.Close)
            {
                active = action != PuzzleAction.Close;
                attempted = solved = false;
                confirmUntil = now;
            }
            else
            {
                attempted = true;
                solved = action == PuzzleAction.Accept;
                bool improved = action == PuzzleAction.Turn && correct > previousCorrect;
                confirmUntil = improved || solved ? now + confirmation : now;
            }
            previousCorrect = correct;
            lastAction = now;
        }
        public HelpKind Choose(double now, float idle, int pointAfter, int hintAfter)
        {
            if (!active || !attempted) return HelpKind.None;
            if (now < confirmUntil) return HelpKind.Confirm;
            if (solved) return HelpKind.None;
            if (errors >= pointAfter && previousCorrect < RotationPuzzle.Sectors) return HelpKind.Point;
            if (errors >= hintAfter || now - lastAction >= idle) return HelpKind.Hint;
            return HelpKind.None;
        }
    }
}
