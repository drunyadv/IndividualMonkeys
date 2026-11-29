namespace OopsAllMonkeys.Adaptive
{
    // Components with ongoing work (e.g. holding a crate) can suspend only player input.
    public interface IPanelInputLock
    {
        bool InputLocked { get; set; }
    }
}
