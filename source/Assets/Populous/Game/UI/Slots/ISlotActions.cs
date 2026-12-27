namespace Populous.UI.Slots
{
    /// <summary>
    /// Where slot presses go (the app's spell and build modes, selection; plan F13.3): the HUD never acts on the world itself.
    /// <paramref name="item"/> is the source's own item (spell or building definition index, person type …).
    /// </summary>
    public interface ISlotActions
    {
        /// <summary>A press of <paramref name="action"/> on <paramref name="item"/> of the source <paramref name="source"/>.</summary>
        void Press(string source, int item, SlotAction action);
    }
}
