namespace Populous.UI.Buildings
{
    /// <summary>A building button's state (as the spell buttons).</summary>
    public enum BuildingButtonState : byte
    {
        /// <summary>Not available and no trigger can give it: not drawn (the 1.5 shows an empty slot); no press.</summary>
        None = 0,

        /// <summary>The tribe may place it: opaque, takes presses.</summary>
        Available = 1,

        /// <summary>A trigger of the level can give it: the "?" over a translucent frame; no press.</summary>
        Discoverable = 4,
    }
}
