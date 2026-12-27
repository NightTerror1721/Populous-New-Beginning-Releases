using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Simulation.Effects;
using Populous.Simulation.Statuses;

namespace Populous.Simulation.Pieces
{
    /// <summary>
    /// Everything of a match's content that is made of pieces, compiled once (plan F10.1): the registry, the tables, effects,
    /// statuses, spells' references, death and projectile cues. Content that does not compile throws a
    /// <see cref="PieceCompileException"/> with every error and its path.
    /// </summary>
    public sealed class PieceContent
    {
        private readonly Dictionary<string, int> _effectIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _statusIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private int[] _deathThen = Array.Empty<int>();
        private bool[] _deathThrown = Array.Empty<bool>();
        private int[] _deathAfloat = Array.Empty<int>();
        private bool[] _deathSoul = Array.Empty<bool>();
        private bool[] _deathHidden = Array.Empty<bool>();
        private int[] _deathDropWood = Array.Empty<int>();
        private bool[] _deathReborn = Array.Empty<bool>();
        private int[] _deathWaterEffect = Array.Empty<int>();
        private int[] _deathPoseDelay = Array.Empty<int>();
        private bool[] _deathGround = Array.Empty<bool>();
        private readonly Dictionary<string, int> _deathIndex = new Dictionary<string, int>(StringComparer.Ordinal);

        private PieceContent(PieceRegistry registry, PieceTables tables, CompiledEffects effects, CompiledStatus[] statuses, CompiledSpell[] spells,
            int[] deathCues, int[] deathTurns, int[] projectileCues, int trailSmokeCue, int trailFireCue, int burningCue, Hunters.HunterCues hunterCues,
            Fire.FireCues fireCues, Behaviours.Activities.DrowningCues drowningCues, Buildings.BuildingCues buildingCues)
        {
            BuildingCues = buildingCues;
            Registry = registry;
            Tables = tables;
            Effects = effects;
            Statuses = statuses;
            Spells = spells;
            DeathCues = deathCues;
            DeathTurns = deathTurns;
            ProjectileCues = projectileCues;
            TrailSmokeCue = trailSmokeCue;
            TrailFireCue = trailFireCue;
            BurningCue = burningCue;
            HunterCues = hunterCues;
            FireCues = fireCues;
            DrowningCues = drowningCues;
            ScratchStateWords = Math.Max(64, tables.ActionLists.MaxStateWords() + CompiledEffect.ProgressWords);
            Fingerprint = (registry.Fingerprint() * 16777619u) ^ tables.Pool.Fingerprint();
            for (int i = 0; i < effects.Count; i++)
            {
                _effectIndex[effects[i].Id] = i;
            }

            for (int i = 0; i < statuses.Length; i++)
            {
                _statusIndex[statuses[i].Id] = i;
            }
        }

        /// <summary>The index of an effect id.</summary>
        public bool TryFindEffect(string id, out int index) => _effectIndex.TryGetValue(id ?? string.Empty, out index);

        /// <summary>The index of a status id.</summary>
        public bool TryFindStatus(string id, out int index) => _statusIndex.TryGetValue(id ?? string.Empty, out index);

        /// <summary>The index of a death id.</summary>
        public bool TryFindDeath(string id, out int index) => _deathIndex.TryGetValue(id ?? string.Empty, out index);

        /// <summary>
        /// A new registry of the built-in pieces on every read (no shared static instance: ENGINEERING_PRACTICES, no static
        /// state). Read it once per match setup, not in a loop.
        /// </summary>
        public static PieceRegistry StandardRegistry => PieceRegistry.Standard();

        /// <summary>The registry the content was compiled with.</summary>
        public PieceRegistry Registry { get; }

        /// <summary>Arguments, selectors, lists and name tables.</summary>
        public PieceTables Tables { get; }

        /// <summary>Compiled effects (index = content order).</summary>
        public CompiledEffects Effects { get; }

        /// <summary>Compiled statuses (index = content order).</summary>
        public IReadOnlyList<CompiledStatus> Statuses { get; }

        /// <summary>Spell ids in content order (presentation names icons with them).</summary>
        public IReadOnlyList<string> SpellIds { get; private set; } = Array.Empty<string>();

        /// <summary>Building ids in content order (presentation names the discovery icons with them).</summary>
        public IReadOnlyList<string> BuildingIds { get; private set; } = Array.Empty<string>();

        /// <summary>Compiled spell references (index = content order).</summary>
        public IReadOnlyList<CompiledSpell> Spells { get; }

        /// <summary>Cue of each death (−1 none).</summary>
        public IReadOnlyList<int> DeathCues { get; }

        /// <summary>Dying turns of each death.</summary>
        public IReadOnlyList<int> DeathTurns { get; }

        /// <summary>The death that follows each death (<see cref="Data.Definitions.DeathDefinition.Then"/>), or −1.</summary>
        public IReadOnlyList<int> DeathThen => _deathThen;

        /// <summary>Whether each death's body is still knocked about (<see cref="Data.Definitions.DeathDefinition.Thrown"/>).</summary>
        public IReadOnlyList<bool> DeathThrown => _deathThrown;

        /// <summary>The death begun instead of each death on a body in the water or a wild person (<see cref="Data.Definitions.DeathDefinition.Afloat"/>), or −1.</summary>
        public IReadOnlyList<int> DeathAfloat => _deathAfloat;

        /// <summary>Per death: not drawn (<see cref="DeathDefinition.Hidden"/>).</summary>
        public IReadOnlyList<bool> DeathHidden => _deathHidden;

        /// <summary>Per death: the height above the ground its carried wood falls at, 0 = never (<see cref="DeathDefinition.DropWood"/>).</summary>
        public IReadOnlyList<int> DeathDropWood => _deathDropWood;

        /// <summary>Per death: a wild soul is born again at its end (<see cref="DeathDefinition.Reborn"/>).</summary>
        public IReadOnlyList<bool> DeathReborn => _deathReborn;

        /// <summary>Per death: turns before its clip starts (<see cref="DeathDefinition.PoseDelay"/>).</summary>
        public IReadOnlyList<int> DeathPoseDelay => _deathPoseDelay;

        /// <summary>Per death: the body kept on the ground (<see cref="DeathDefinition.Ground"/>).</summary>
        public IReadOnlyList<bool> DeathGround => _deathGround;

        /// <summary>Per death: the effect started each turn off land, or −1 (<see cref="DeathDefinition.WaterEffect"/>).</summary>
        public IReadOnlyList<int> DeathWaterEffect => _deathWaterEffect;

        /// <summary>
        /// True when <paramref name="unit"/> is in a death not drawn (<see cref="DeathHidden"/>): the soul's last turns,
        /// waiting where it died to be born again.
        /// </summary>
        public bool IsHiddenDeath(in Entities.UnitData unit)
        {
            int death = unit.DeathPlusOne - 1;
            return unit.Life == Populous.Simulation.Units.UnitLife.Dying && death >= 0 && death < _deathHidden.Length && _deathHidden[death];
        }

        /// <summary>True when <paramref name="unit"/> is dying a soul death (<see cref="Data.Definitions.DeathDefinition.Soul"/>): no longer one of its tribe's people.</summary>
        public bool IsSoul(in Entities.UnitData unit)
        {
            int death = unit.DeathPlusOne - 1;
            return unit.Life == Populous.Simulation.Units.UnitLife.Dying && death >= 0 && death < _deathSoul.Length && _deathSoul[death];
        }

        /// <summary>True when <paramref name="unit"/> is dying a thrown death (blasts still push its body).</summary>
        public bool IsThrownDying(in Entities.UnitData unit)
        {
            int death = unit.DeathPlusOne - 1;
            return unit.Life == Populous.Simulation.Units.UnitLife.Dying && death >= 0 && death < _deathThrown.Length && _deathThrown[death];
        }

        /// <summary>Flight cue of each projectile (−1 none).</summary>
        public IReadOnlyList<int> ProjectileCues { get; }

        /// <summary>Per projectile, the effect a person's shot of it spawns where it lands (−1: none; plan F11.7).</summary>
        public IReadOnlyList<int> ProjectileImpacts { get; private set; } = Array.Empty<int>();

        /// <summary>Cue of a preacher's voice while it has listeners (<see cref="Combat.Preaching.VoiceCue"/>; plan F11.9).</summary>
        public int PreachVoiceCue { get; private set; } = -1;

        /// <summary>Sound-only cues of people (deaths, blows, wood, wild men; plan F14.5).</summary>
        public Units.PersonSoundCues PersonSounds { get; private set; }

        /// <summary>
        /// The ride cue of each vehicle definition ("&lt;id&gt;-ride").
        /// </summary>
        public int[] VehicleRideCues { get; private set; } = System.Array.Empty<int>();

        /// <summary>Per projectile, the projectile shot alongside it (−1: none).</summary>
        public IReadOnlyList<int> ProjectileEscorts { get; private set; } = Array.Empty<int>();

        /// <summary>Per unit type, the projectile it shoots (−1: none).</summary>
        public IReadOnlyList<int> UnitShots { get; private set; } = Array.Empty<int>();

        /// <summary>Cue of the smoke a smoking person leaves each turn (<see cref="Units.SmokeTrails"/>).</summary>
        public int TrailSmokeCue { get; }

        /// <summary>Cue of the flames a smoking person also leaves while it burns hard.</summary>
        public int TrailFireCue { get; }

        /// <summary>Cue of a burning person's scream each turn (<see cref="Behaviours.Activities.BurningActivity"/>).</summary>
        public int BurningCue { get; }

        /// <summary>Cues of the flying hunters (<see cref="Hunters.HunterCues"/>).</summary>
        public Hunters.HunterCues HunterCues { get; }

        /// <summary>Cues of fires and burning buildings (<see cref="Fire.FireCues"/>).</summary>
        public Fire.FireCues FireCues { get; }

        /// <summary>Cues of buildings (<see cref="Buildings.BuildingCues"/>).</summary>
        public Buildings.BuildingCues BuildingCues { get; }

        /// <summary>Cues of drowning people (<see cref="Behaviours.Activities.DrowningCues"/>).</summary>
        public Behaviours.Activities.DrowningCues DrowningCues { get; }

        /// <summary>Words of scratch state for actions run outside effects (trigger and status actions).</summary>
        public int ScratchStateWords { get; }

        /// <summary>Fingerprint of the registry's schemas and the compiled arguments (added to the world hash).</summary>
        public uint Fingerprint { get; }

        /// <summary>Compiles the content of <paramref name="definitions"/> with <paramref name="registry"/> (null = the built-ins).</summary>
        /// <exception cref="PieceCompileException">Errors, each with its path.</exception>
        public static PieceContent Compile(GameDefinitions definitions, PieceRegistry registry = null)
        {
            if (definitions == null)
            {
                throw new ArgumentNullException(nameof(definitions));
            }

            registry ??= StandardRegistry;
            var tables = new PieceTables();
            var compiler = new PieceCompiler(registry, definitions, tables);
            CompiledEffects effects = CompiledEffects.Compile(compiler, definitions.Effects);
            var statuses = new CompiledStatus[definitions.Statuses.Count];
            for (int i = 0; i < statuses.Length; i++)
            {
                statuses[i] = CompileStatus(compiler, definitions.Statuses[i], "statuses[" + i + "]");
            }

            var spells = new CompiledSpell[definitions.Spells.Count];
            for (int i = 0; i < spells.Length; i++)
            {
                SpellDefinition spell = definitions.Spells[i];
                string path = "spells[" + i + "]";
                var impact = new int[spell.ImpactEffects.Count];
                for (int e = 0; e < impact.Length; e++)
                {
                    impact[e] = Required(compiler, "effects", spell.ImpactEffects[e], path + ".impact[" + e + "]");
                }

                int caster = spell.CasterShot == null ? -1 : Required(compiler, "projectiles", spell.CasterShot, path + ".casterShot");
                int sky = spell.SkyShot == null ? -1 : Required(compiler, "projectiles", spell.SkyShot, path + ".skyShot");
                spells[i] = new CompiledSpell(impact, caster, sky, compiler.TagMask(spell.Tags, path + ".tags"));
            }

            // A mod's reincarnation waves must name effects (the original's are in the base content; test samples may leave them out).
            ReincarnationRules reincarnation = definitions.Economy.Reincarnation;
            if (!string.Equals(reincarnation.MoveWave, ReincarnationRules.OriginalMoveWave, StringComparison.Ordinal))
            {
                Required(compiler, "effects", reincarnation.MoveWave, "economy.reincarnation.waves.move");
            }

            if (!string.Equals(reincarnation.RebirthWave, ReincarnationRules.OriginalRebirthWave, StringComparison.Ordinal))
            {
                Required(compiler, "effects", reincarnation.RebirthWave, "economy.reincarnation.waves.rebirth");
            }

            if (!string.Equals(reincarnation.MoveShot, ReincarnationRules.OriginalMoveShot, StringComparison.Ordinal))
            {
                Required(compiler, "projectiles", reincarnation.MoveShot, "economy.reincarnation.moveShot");
            }

            if (!string.Equals(reincarnation.PillarLanding, ReincarnationRules.OriginalPillarLanding, StringComparison.Ordinal))
            {
                Required(compiler, "effects", reincarnation.PillarLanding, "economy.reincarnation.pillarLanding");
            }

            var deathCues = new int[definitions.Deaths.Count];
            var deathTurns = new int[deathCues.Length];
            for (int i = 0; i < deathCues.Length; i++)
            {
                deathCues[i] = definitions.Deaths[i].Cue == null ? -1 : tables.Cues.Intern(definitions.Deaths[i].Cue);
                deathTurns[i] = definitions.Deaths[i].Turns;
            }

            var projectileCues = new int[definitions.Projectiles.Count];
            for (int i = 0; i < projectileCues.Length; i++)
            {
                ProjectileDefinition projectile = definitions.Projectiles[i];
                projectileCues[i] = projectile.Cue == null ? -1 : tables.Cues.Intern(projectile.Cue);
            }

            // People's shots (plan F11.7): each projectile's impact effect and escort, each unit type's shot.
            var projectileImpacts = new int[definitions.Projectiles.Count];
            var projectileEscorts = new int[projectileImpacts.Length];
            for (int i = 0; i < projectileImpacts.Length; i++)
            {
                ProjectileDefinition projectile = definitions.Projectiles[i];
                string path = "projectiles[" + i + "]";
                projectileImpacts[i] = projectile.Impact == null ? -1 : Required(compiler, "effects", projectile.Impact, path + ".impact");
                projectileEscorts[i] = projectile.Escort == null ? -1 : Required(compiler, "projectiles", projectile.Escort, path + ".escort");
            }

            var unitShots = new int[definitions.Units.Count];
            for (int i = 0; i < unitShots.Length; i++)
            {
                string shot = definitions.Units[i].Combat.Shot;
                unitShots[i] = shot == null ? -1 : Required(compiler, "projectiles", shot, "units[" + i + "].combat.shot");
            }

            tables.Cues.Intern(Buildings.FlyingFaces.LandCue); // the faces broken off buildings (sound 0x13)
            tables.Cues.Intern(Simulation.Hazards.Falls.FlightCue); // people knocked off their feet (in the original: 0xc4, 0x1a, 9, 0x1b)
            tables.Cues.Intern(Simulation.Hazards.Falls.ShamanFlightCue);
            tables.Cues.Intern(Simulation.Hazards.Falls.LandCue);
            tables.Cues.Intern(Simulation.Hazards.Falls.ShamanLandCue);
            tables.Cues.Intern(Tribes.SitePillars.DustCue); // the reincarnation site's pillars (in the original: effect 51, sounds 0x9f / 0xc5)
            tables.Cues.Intern(Tribes.SitePillars.RiseCue);
            tables.Cues.Intern(Tribes.SitePillars.SinkCue);
            var deathThen = new int[definitions.Deaths.Count];
            var deathThrown = new bool[deathThen.Length];
            var deathAfloat = new int[deathThen.Length];
            var deathSoul = new bool[deathThen.Length];
            for (int i = 0; i < deathThen.Length; i++)
            {
                DeathDefinition death = definitions.Deaths[i];
                deathThrown[i] = death.Thrown;
                deathSoul[i] = death.Soul;
                deathAfloat[i] = -1;
                for (int j = 0; death.Afloat != null && j < deathThen.Length; j++)
                {
                    if (definitions.Deaths[j].Id == death.Afloat)
                    {
                        deathAfloat[i] = j;
                    }
                }

                if (death.Afloat != null && deathAfloat[i] < 0)
                {
                    compiler.Error("deaths." + death.Id + ".afloat", "unknown death \"" + death.Afloat + "\"");
                }

                deathThen[i] = -1;
                if (death.Then != null && !definitions.TryGetDeath(death.Then, out _))
                {
                    compiler.Error("deaths." + death.Id + ".then", "unknown death \"" + death.Then + "\"");
                    continue;
                }

                for (int j = 0; death.Then != null && j < deathThen.Length; j++)
                {
                    if (definitions.Deaths[j].Id == death.Then)
                    {
                        deathThen[i] = j;
                    }
                }
            }

            for (int i = 0; i < deathThen.Length; i++)
            {
                // A chain of `then` deaths must end: one that comes back to a death already passed would never free the body.
                int next = deathThen[i];
                for (int steps = 0; next >= 0; steps++)
                {
                    if (next == i || steps >= deathThen.Length)
                    {
                        compiler.Error("deaths." + definitions.Deaths[i].Id + ".then", "the chain of deaths comes back on itself");
                        break;
                    }

                    next = deathThen[next];
                }
            }

            compiler.ThrowIfErrors();
            var content = new PieceContent(registry, tables, effects, statuses, spells, deathCues, deathTurns, projectileCues,
                tables.Cues.Intern(Units.SmokeTrails.SmokeCue), tables.Cues.Intern(Units.SmokeTrails.FireCue),
                tables.Cues.Intern(Behaviours.Activities.BurningActivity.ScreamCue), new Hunters.HunterCues(tables.Cues.Intern),
                new Fire.FireCues(tables.Cues.Intern), new Behaviours.Activities.DrowningCues(tables.Cues.Intern),
                new Buildings.BuildingCues(tables.Cues.Intern));
            content.ProjectileImpacts = projectileImpacts;
            content.PreachVoiceCue = tables.Cues.Intern(Combat.Preaching.VoiceCue);
            content.PersonSounds = new Units.PersonSoundCues(tables.Cues.Intern);
            content.VehicleRideCues = new int[definitions.Vehicles.Count];
            for (int v = 0; v < definitions.Vehicles.Count; v++)
            {
                content.VehicleRideCues[v] = tables.Cues.Intern(definitions.Vehicles[v].Id + Vehicles.VehicleLifeSystem.RideCueSuffix);
            }
            content.ProjectileEscorts = projectileEscorts;
            content.UnitShots = unitShots;
            content._deathThen = deathThen;
            content._deathThrown = deathThrown;
            content._deathAfloat = deathAfloat;
            content._deathSoul = deathSoul;
            content._deathHidden = new bool[deathThen.Length];
            content._deathDropWood = new int[deathThen.Length];
            content._deathReborn = new bool[deathThen.Length];
            content._deathWaterEffect = new int[deathThen.Length];
            content._deathPoseDelay = new int[deathThen.Length];
            content._deathGround = new bool[deathThen.Length];
            for (int i = 0; i < deathThen.Length; i++)
            {
                DeathDefinition death = definitions.Deaths[i];
                content._deathPoseDelay[i] = death.PoseDelay;
                content._deathGround[i] = death.Ground;
                content._deathHidden[i] = death.Hidden;
                content._deathDropWood[i] = death.DropWood;
                content._deathReborn[i] = death.Reborn;
                content._deathWaterEffect[i] = -1;
                if (death.WaterEffect != null && !content.TryFindEffect(death.WaterEffect, out content._deathWaterEffect[i]))
                {
                    compiler.Error("deaths." + death.Id + ".waterEffect", "unknown effect \"" + death.WaterEffect + "\"");
                }
            }

            compiler.ThrowIfErrors();
            for (int i = 0; i < definitions.Deaths.Count; i++)
            {
                content._deathIndex[definitions.Deaths[i].Id] = i;
            }

            var spellIds = new string[definitions.Spells.Count];
            for (int i = 0; i < spellIds.Length; i++)
            {
                spellIds[i] = definitions.Spells[i].Id;
            }

            content.SpellIds = spellIds;
            var buildingIds = new string[definitions.Buildings.Count];
            for (int i = 0; i < buildingIds.Length; i++)
            {
                buildingIds[i] = definitions.Buildings[i].Id;
            }

            content.BuildingIds = buildingIds;

            return content;
        }

        private static int Required(PieceCompiler compiler, string section, string id, string path)
        {
            int index = compiler.IndexIn(section, id);
            if (index < 0)
            {
                compiler.Error(path, "no " + section + " \"" + id + "\"");
            }

            return index;
        }

        private static CompiledStatus CompileStatus(PieceCompiler compiler, StatusDefinition status, string path)
        {
            uint mask = 0;
            uint rebound = 0;
            uint immune = 0;
            var percents = new int[StatusModifierDefinition.KindNames.Length];
            for (int k = 0; k < percents.Length; k++)
            {
                percents[k] = 100;
            }

            for (int m = 0; m < status.Modifiers.Count; m++)
            {
                StatusModifierDefinition modifier = status.Modifiers[m];
                int kind = Array.IndexOf(StatusModifierDefinition.KindNames, modifier.Kind);
                mask |= 1u << kind;
                percents[kind] = modifier.Percent;
                uint tags = compiler.TagMask(modifier.Tags, path + ".modifiers[" + m + "].tags");
                if (kind == (int)StatusModifierKind.ReboundTags)
                {
                    rebound |= tags;
                }
                else if (kind == (int)StatusModifierKind.ImmuneTags)
                {
                    immune |= tags;
                }
            }

            int cue = status.Cue == null ? -1 : compiler.Tables.Cues.Intern(status.Cue);
            int end = status.EndActions.Count == 0 ? -1 : compiler.CompileActions(status.EndActions, path + ".endActions");
            return new CompiledStatus(status.Id, status.Turns, status.Stacking, mask, percents, rebound, immune, cue, end);
        }
    }
}
