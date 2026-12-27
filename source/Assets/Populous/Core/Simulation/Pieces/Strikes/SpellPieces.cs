
namespace Populous.Simulation.Pieces.Strikes
{
    /// <summary>The pieces of the first spells (plan F10.12–F10.14): push, building damage, fire, unit spawning, teleport, shot rain.</summary>
    internal static class SpellPieces
    {
        public static void Register(PieceRegistry registry)
        {
            registry.Add(new PushPiece());
            registry.Add(new HitTargetPiece());
            registry.Add(new BuildingDamagePiece());
            registry.Add(new IgnitePiece());
            registry.Add(new SmokeTrailPiece());
            registry.Add(new PlaceFirePiece());
            registry.Add(new BurnObstaclesPiece());
            registry.Add(new SpawnUnitsPiece());
            registry.Add(new TeleportCasterPiece());
            registry.Add(new LaunchProjectilePiece());
            registry.Add(new LobShotsPiece());
            registry.Add(new SpawnHunterPiece());
        }
    }
}
