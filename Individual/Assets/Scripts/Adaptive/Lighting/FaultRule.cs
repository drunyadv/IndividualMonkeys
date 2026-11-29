namespace OopsAllMonkeys.Adaptive
{
    public enum FaultStage { Healthy, Open, Overheated, Cutoff }

    public sealed class FaultRule
    {
        private double opened;
        public FaultStage Stage { get; private set; }
        public double Age(double now) => Stage == FaultStage.Healthy ? 0 : System.Math.Max(0, now - opened);

        public void Open(double now)
        {
            if (Stage != FaultStage.Healthy) return;
            opened = now;
            Stage = FaultStage.Open;
        }

        public void Evaluate(double now, float hotAfter, float cutoffAfter)
        {
            if (Stage == FaultStage.Healthy) return;
            double age = Age(now);
            if (age >= cutoffAfter) Stage = FaultStage.Cutoff;
            else if (age >= hotAfter) Stage = FaultStage.Overheated;
        }

        public void Repair() => Stage = FaultStage.Healthy;
    }
}
