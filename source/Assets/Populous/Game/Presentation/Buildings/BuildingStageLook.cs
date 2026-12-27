namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// Which faces of a building model show at a construction stage, the rule <c>EntityModel.shader</c>'s <c>StageVisible</c>
    /// applies per vertex, as the original draws a building being built or rebuilt: at stage s (0–3) a face shows only with bit
    /// s, so a mask of 0 does not, drawn with the wooden mesh when bit s + 4 is set too. A finished building (4) goes through
    /// the plain object draw: every face whole.
    /// </summary>
    public static class BuildingStageLook
    {
        /// <summary>The stage of a finished building.</summary>
        public const int Finished = Populous.Simulation.Buildings.BuildingStages.Complete;

        /// <summary>True when a face with <paramref name="mask"/> shows at <paramref name="stage"/> (0–4).</summary>
        public static bool Shows(int mask, int stage) => stage >= Finished || (stage >= 0 && ((mask >> stage) & 1) != 0);

        /// <summary>
        /// True when a face shown at <paramref name="stage"/> is drawn as its wooden frame (whole, with the wooden mesh, tile
        /// 0xfa of the atlas): bit stage + 4 set while the building is not finished.
        /// </summary>
        public static bool IsFrame(int mask, int stage) => stage < Finished && Shows(mask, stage) && ((mask >> (stage + 4)) & 1) != 0;
    }
}
