using System.Collections.Generic;

namespace Populous.UI.Slots
{
    /// <summary>A slot source placed by the page's default slots (<c>hud.json</c> page <c>slots</c>, <see cref="SlotArrangement"/>).</summary>
    public interface ISlotArrangeable
    {
        /// <summary>The page's default slots (ids per slot in fill order); called once when the page is made.</summary>
        void BindSlots(IReadOnlyList<IReadOnlyList<string>> slots);
    }
}
