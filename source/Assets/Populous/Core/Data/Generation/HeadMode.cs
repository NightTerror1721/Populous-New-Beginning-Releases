namespace Populous.Data.Generation
{
    /// <summary>How the stone heads of a generated map get their rewards (plan F19.6 §9.2).</summary>
    public enum HeadMode : byte
    {
        /// <summary>Spell drawn by seed; charges, worship time and people from the spell's power (<see cref="HeadAuto"/>).</summary>
        Auto = 0,

        /// <summary>Per head values set by the player (<see cref="StoneHeadSpec.Custom"/>); unset heads use the Auto values.</summary>
        Custom = 1,
    }
}
