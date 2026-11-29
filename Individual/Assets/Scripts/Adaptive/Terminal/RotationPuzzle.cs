using System;
namespace OopsAllMonkeys.Adaptive
{
    public sealed class RotationPuzzle
    {
        public const int Sectors = 4;
        private readonly int[] turns = new int[Sectors];
        public int Errors { get; private set; }
        public bool Solved { get; private set; }
        public int Correct { get; private set; }
        public int FirstWrong { get { for (int i = 0; i < Sectors; i++) if (turns[i] != 0) return i; return -1; } }
        public int Turns(int i) => turns[i];

        public void Reset(int[] start)
        {
            if (start == null || start.Length != Sectors) throw new ArgumentException("Four rotations required.");
            Correct = Errors = 0;
            Solved = false;
            for (int i = 0; i < Sectors; i++)
            {
                turns[i] = (start[i] % Sectors + Sectors) % Sectors;
                if (turns[i] == 0) Correct++;
            }
        }
        public void Rotate(int i)
        {
            if (Solved || i < 0 || i >= Sectors) return;
            if (turns[i] == 0) Correct--;
            turns[i] = (turns[i] + 1) % Sectors;
            if (turns[i] == 0) Correct++;
        }
        public bool Submit()
        {
            Solved = Correct == Sectors;
            Errors = Solved ? 0 : Errors + 1;
            return Solved;
        }
        public int HintLevel(int first, int precise) => Errors >= precise ? 2 : Errors >= first ? 1 : 0;
    }
}
