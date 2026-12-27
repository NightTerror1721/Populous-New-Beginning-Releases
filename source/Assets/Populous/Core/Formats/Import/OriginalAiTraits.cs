using Populous.Data.Definitions;

namespace Populous.Formats.Import
{
    /// <summary>
    /// The <c>ai</c> blocks of the original game's content (plan F15.3): roles, values in mana equivalents, tiers, counters,
    /// spell roles and danger zones from the AI design catalogues <c>values</c>, <c>units</c> and <c>spells</c>. Not in
    /// <c>constant.dat</c>: they are our design, not the original's. Armageddon's block only gives it the Endgame role
    /// (ArmageddonAdvisor decides; plan F11.5 D15).
    /// </summary>
    public static class OriginalAiTraits
    {
        private const AiTargetKinds People = AiTargetKinds.Units;
        private const AiTargetKinds Both = AiTargetKinds.Units | AiTargetKinds.Buildings;
        private const AiTargetKinds Land = AiTargetKinds.Buildings | AiTargetKinds.Terrain;

        /// <summary>A new table with every original block.</summary>
        public static AiTraitsTable Create()
        {
            var table = new AiTraitsTable();
            Unit(table, "brave", new AiTraits(AiRoles.Economy, 10000, targets: Both, tier: 2));
            Unit(table, "warrior", new AiTraits(AiRoles.Military | AiRoles.Defence, 16000, targets: Both, counters: new[] { "firewarrior", "spy", "brave" }, tier: 3));
            Unit(table, "preacher", new AiTraits(AiRoles.Conversion | AiRoles.Defence, 16000, targets: People, counters: new[] { "warrior", "brave" }, tier: 3));
            Unit(table, "spy", new AiTraits(AiRoles.Utility, 17000, targets: AiTargetKinds.Buildings, tier: 2));
            Unit(table, "firewarrior", new AiTraits(AiRoles.Military | AiRoles.Defence, 17000, targets: Both | AiTargetKinds.Shaman,
                counters: new[] { "preacher", "brave", "shaman" }, tier: 3));
            Unit(table, "shaman", new AiTraits(AiRoles.Military | AiRoles.Defence | AiRoles.Conversion | AiRoles.Utility, 60000,
                targets: Both | AiTargetKinds.Shaman | AiTargetKinds.Terrain, tier: 5));
            Unit(table, "angel-of-death", new AiTraits(AiRoles.Military, targets: People, tier: 5));
            Unit(table, "wild", new AiTraits(AiRoles.Economy, 10000, tier: 1));

            Building(table, "hut", new AiTraits(AiRoles.Housing | AiRoles.Economy, 25000, tier: 3));
            Building(table, "hut-2", new AiTraits(AiRoles.Housing | AiRoles.Economy, 45000, tier: 3));
            Building(table, "hut-3", new AiTraits(AiRoles.Housing | AiRoles.Economy, 70000, tier: 4));
            Building(table, "tower", new AiTraits(AiRoles.Defence, 30000, tier: 4));
            Building(table, "temple", new AiTraits(AiRoles.Training | AiRoles.Conversion, 25000, tier: 4));
            Building(table, "spy-training", new AiTraits(AiRoles.Training | AiRoles.Utility, 25000, tier: 4));
            Building(table, "warrior-training", new AiTraits(AiRoles.Training | AiRoles.Military, 25000, tier: 5));
            Building(table, "firewarrior-training", new AiTraits(AiRoles.Training | AiRoles.Military | AiRoles.Defence, 25000, tier: 5));
            Building(table, "boathouse", new AiTraits(AiRoles.Transport, 15000, tier: 3));
            Building(table, "balloon-hut", new AiTraits(AiRoles.Transport, 25000, tier: 3));
            Building(table, "vault-of-knowledge", new AiTraits(AiRoles.Worship, tier: 4));
            Building(table, "prison", new AiTraits(AiRoles.Utility, tier: 2));

            Spell(table, "blast", AiRoles.AreaDamage | AiRoles.Defence, People, 2, AiSpellRole.Support, default,
                new AiSpellEffect(2, 180, 0, 5, 0, 3));
            Spell(table, "lightning", AiRoles.Military | AiRoles.Defence, Both | AiTargetKinds.Shaman, 4, AiSpellRole.Support, new AiDangerZone(0, 0, true, true),
                new AiSpellEffect(0, 0, 1, 25, 0, 1));
            Spell(table, "whirlwind", AiRoles.AreaDamage, Both, 4, AiSpellRole.Opener, new AiDangerZone(10, 200, true, true),
                new AiSpellEffect(4, 290, 0, 5, 0, 4, 0, 50));
            Spell(table, "insect-plague", AiRoles.AreaDamage | AiRoles.Defence, People, 3, AiSpellRole.Support, default,
                new AiSpellEffect(6, 260, 0, 0, 0, 4));
            Spell(table, "invisibility", AiRoles.Utility, AiTargetKinds.None, 3, AiSpellRole.Buff);
            Spell(table, "hypnotism", AiRoles.Conversion | AiRoles.Defence, People, 4, AiSpellRole.Support, default,
                new AiSpellEffect(1, 0, 0, 0, 6, 3));
            Spell(table, "firestorm", AiRoles.AreaDamage, Both, 5, AiSpellRole.Opener, new AiDangerZone(4, 220, true, true),
                new AiSpellEffect(3, 870, 0, 90, 0, 3));
            Spell(table, "ghost-army", AiRoles.Utility, AiTargetKinds.None, 1, AiSpellRole.Release, default,
                new AiSpellEffect(1, 0, 0, 0, 0, 0, 6));
            Spell(table, "erosion", AiRoles.Terrain | AiRoles.AreaDamage, Land, 4, AiSpellRole.Opener, new AiDangerZone(5, 64, true, true),
                new AiSpellEffect(4, 240, 0, 20, 0, 0), AiTerrainUses.Pass | AiTerrainUses.Cut);
            Spell(table, "swamp", AiRoles.Terrain | AiRoles.AreaDamage, People | AiTargetKinds.Terrain, 3, AiSpellRole.Support,
                new AiDangerZone(2, 32000, true, false), new AiSpellEffect(2, 0, 3, 0, 0, 3), AiTerrainUses.Swamp);
            Spell(table, "land-bridge", AiRoles.Terrain | AiRoles.Transport, AiTargetKinds.Terrain, 3, AiSpellRole.Route, default, default,
                AiTerrainUses.Bridge);
            Spell(table, "angel-of-death", AiRoles.Military, People, 5, AiSpellRole.Release, default,
                new AiSpellEffect(13, 0, 40, 0, 0, 10));
            Spell(table, "earthquake", AiRoles.Terrain | AiRoles.AreaDamage, Land, 5, AiSpellRole.Opener, new AiDangerZone(8, 120, true, true),
                new AiSpellEffect(8, 380, 0, 5, 0, 0, 0, 75, 4, 40), AiTerrainUses.Cut);
            Spell(table, "flatten", AiRoles.Terrain, Land, 2, AiSpellRole.Opener, new AiDangerZone(3, 0, false, true), default,
                AiTerrainUses.Flatten);
            Spell(table, "volcano", AiRoles.AreaDamage | AiRoles.Terrain, Both | AiTargetKinds.Terrain, 5, AiSpellRole.Opener, new AiDangerZone(11, 370, true, true),
                new AiSpellEffect(7, 1000, 0, 15, 0, 3, 0, 0, 4, 100), AiTerrainUses.Raise);
            Spell(table, "convert", AiRoles.Conversion | AiRoles.Economy, People, 1, AiSpellRole.Economy);
            Spell(table, "shield", AiRoles.Defence | AiRoles.Utility, AiTargetKinds.None, 3, AiSpellRole.Buff);
            Spell(table, "bloodlust", AiRoles.Military | AiRoles.Utility, AiTargetKinds.None, 3, AiSpellRole.Buff);
            Spell(table, "teleport", AiRoles.Utility, AiTargetKinds.None, 3, AiSpellRole.Release);
            Spell(table, "armageddon", AiRoles.Military, AiTargetKinds.None, 5, AiSpellRole.Endgame); // plan F11.5 D15: ArmageddonAdvisor

            table.Set(AiContentKind.Vehicle, "boat", new AiTraits(AiRoles.Transport, tier: 3));
            table.Set(AiContentKind.Vehicle, "balloon", new AiTraits(AiRoles.Transport | AiRoles.Utility, tier: 3));
            return table;
        }

        private static void Unit(AiTraitsTable table, string id, AiTraits traits) => table.Set(AiContentKind.Unit, id, traits);

        private static void Building(AiTraitsTable table, string id, AiTraits traits) => table.Set(AiContentKind.Building, id, traits);

        private static void Spell(AiTraitsTable table, string id, AiRoles roles, AiTargetKinds targets, int tier, AiSpellRole role,
            AiDangerZone danger = default, AiSpellEffect effect = default, AiTerrainUses terrain = AiTerrainUses.None) =>
            table.Set(AiContentKind.Spell, id, new AiTraits(roles, targets: targets, tier: tier, spellRole: role, danger: danger, effect: effect,
                terrainUses: terrain));
    }
}
