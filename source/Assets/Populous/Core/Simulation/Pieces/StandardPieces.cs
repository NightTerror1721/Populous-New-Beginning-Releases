using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Entities;
using Populous.Simulation.Units;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// The built-in pieces (plan F10.1 step 5). Each task of the phase adds its pieces here; their schemas form the catalogue
    /// (generated).
    /// </summary>
    public sealed class StandardPieces : IPieceProvider
    {
        /// <inheritdoc />
        public void Register(PieceRegistry registry)
        {
            registry.Add(new Standard.CuePiece());
            registry.Add(new Standard.SpawnEffectPiece());
            registry.Add(new Standard.RunActionsPiece());
            registry.Add(new Standard.EndEffectPiece());
            registry.Add(new Standard.ClearCellPiece());
            registry.Add(new Standard.StartModePiece());
            registry.Add(new Standard.ApplyStatusPiece());
            registry.Add(new Standard.RemoveStatusPiece());
            registry.Add(new Standard.DamagePiece());
            registry.Add(new Standard.KillPiece());
            registry.Add(new Standard.ConvertPiece());
            registry.Add(new Standard.TimerCondition());
            registry.Add(new Standard.OnGroundCondition());
            registry.Add(new Standard.FallMover());
            Triggers.TriggerPieces.Register(registry);
            Strikes.SpellPieces.Register(registry);
            Hazards.HazardPieces.Register(registry);
            Landscape.TerrainPieces.Register(registry);
            ScriptPieces.Register(registry);
            Triggers.RewardPieces.Register(registry);
            registry.Add(new Standard.RevealFogPiece()); // last: registration order is kept stable for older content
        }

        /// <summary>Choice names of the "which point" arguments.</summary>
        internal static readonly string[] Points = { "self", "target", "origin" };

        /// <summary>Choice names of the "which tribe" arguments.</summary>
        internal static readonly string[] Tribes = { "owner", "beneficiary" };

        /// <summary>The point chosen by a "which point" argument.</summary>
        internal static WorldCoord Point(ref PieceContext c, int choice) =>
            choice == 1 ? c.Target : choice == 2 ? c.Origin : c.Position;

        /// <summary>The tribe chosen by a "which tribe" argument.</summary>
        internal static TribeId Tribe(ref PieceContext c, int choice) => choice == 1 ? c.Beneficiary : c.Owner;
    }
}
