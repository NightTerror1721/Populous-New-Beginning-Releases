namespace Populous.UI.Slots
{
    /// <summary>How far the local tribe has an item of a shared slot (a struct, so <see cref="SlotArrangement"/> calls it without allocating).</summary>
    public interface ISlotMemberLevel
    {
        /// <summary>2 = active (owned, charges or available), 1 = seen ("?": a discovery can give it), 0 = none.</summary>
        int LevelOf(int candidate);
    }
}
