namespace OopsAllMonkeys.Adaptive
{
    public enum ReserveMode { Standby, AisleLight, DistressBeacon }

    public sealed class ReserveRule
    {
        private double changedAt;
        public double ReleaseAt(float hold) => changedAt + hold;
        public ReserveMode Mode { get; private set; }
        public bool Evaluate(FaultStage fault, float wear, bool recentDraw, double now,
            float enterWear, float exitWear, float hold)
        {
            bool stressed = wear >= (Mode == ReserveMode.DistressBeacon ? exitWear : enterWear);
            var desired = fault == FaultStage.Healthy ? ReserveMode.Standby :
                recentDraw && stressed ? ReserveMode.DistressBeacon :
                fault >= FaultStage.Overheated ? ReserveMode.AisleLight : ReserveMode.Standby;
            if (desired == Mode) return false;
            if (fault != FaultStage.Healthy && desired < Mode && now - changedAt < hold) return false;
            Mode = desired;
            changedAt = now;
            return true;
        }
    }
}
