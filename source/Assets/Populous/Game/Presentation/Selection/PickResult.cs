using Populous.Core.Identity;

namespace Populous.Presentation.Selection
{
    /// <summary>The person under the pointer, with his owner and rectangle on screen (plan F6.3).</summary>
    public readonly struct PickResult
    {
        public PickResult(EntityId unit, TribeId owner, ScreenRect rect)
        {
            Unit = unit;
            Owner = owner;
            Rect = rect;
        }

        /// <summary>No person.</summary>
        public static PickResult Nothing => default;

        /// <summary>The person, or <see cref="EntityId.None"/>.</summary>
        public EntityId Unit { get; }

        /// <summary>His owner.</summary>
        public TribeId Owner { get; }

        /// <summary>His sprite's rectangle on screen.</summary>
        public ScreenRect Rect { get; }

        /// <summary>True when a person was found.</summary>
        public bool HasUnit => !Unit.IsNone;
    }
}
