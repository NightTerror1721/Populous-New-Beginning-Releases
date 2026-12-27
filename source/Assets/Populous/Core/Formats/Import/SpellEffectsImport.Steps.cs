using System;
using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;
using Populous.Formats.Constants;

namespace Populous.Formats.Import
{
    // The builders of effects, steps, pieces and selectors (part of SpellEffectsImport).
    internal static partial class SpellEffectsImport
    {
        // On the last turn the friends (own but not the shaman, allied, neutral, wild) are pushed, the 5 nearest, never hurt;
        // angels and the shielded are never touched; enemy buildings are damaged on the first turn; every vehicle in the rings
        // is pushed and spins, damaged when not the caster's. Flags: flee (in the original: every pushed person runs off
        // smoking 24 turns) and trail (in the original: the centre cell's damaged enemies smoke 16 … 31 turns). The
        // electrocuted (state 44, health 0) are pushed like anyone, never hurt.
        private static EffectDefinition Blast(string id, int[] sizes, int range, int damage, int building, int friends, bool flee, bool trail)
        {
            string[] angel = { "angel-of-death" };
            string[] shaman = { "shaman" };
            // No sprite of its own: the simple blast only plays its sound (in the original: 0xa1, cue blast-sound); the spell's
            // impact list adds explosion-1.
            var steps = new List<EffectStepDefinition> { Step(0, Cue("blast-sound")) };
            // The ring walk visits the centre cell twice an update (then ring 0); the much simpler blast takes its one cell
            // once.
            bool twice = sizes.Length > 1;
            for (int turn = 0; turn < sizes.Length; turn++)
            {
                steps.Add(Step(turn, Push(Sel("round", sizes[turn], "enemy", notRoles: angel, notStatus: "shield", thrownDying: true), range, damage, flee, twice)));
                steps.Add(Step(turn, Push(Sel("round", sizes[turn], "any", kinds: "vehicles"), range, damage, false, twice))); // every vehicle is pushed; the owner's takes no damage
            }

            if (sizes.Length > 1)
            {
                // The rings' buildings and trees jolt away from the blast.
                for (int turn = 0; turn < sizes.Length; turn++)
                {
                    steps.Add(Step(turn, Use("cue", ("cue", T("blast-jolt")), ("at", T("target")), ("param", I(sizes[turn])))));
                }
            }

            int last = sizes.Length - 1;
            steps.Add(Step(last, Push(Sel("round", sizes[last], "own,ally,neutral,wild", notRoles: angel, notOwnRoles: shaman, notStatus: "shield",
                pick: "nearest", count: friends, thrownDying: true), range, 0, flee, twice, twice ? friends : 0)));
            if (building > 0)
            {
                // Every cell of a building the rings meet hurts it, and its own cell once more (in the original: the cell's
                // list, then its +4).
                steps.Add(Step(0, Use("building-damage", ("targets", Sel("round", sizes[0], "enemy", kinds: "buildings", footprint: true, perCell: true)),
                    ("amount", I(building)), ("centreTwice", B(twice)))));
            }

            if (trail)
            {
                for (int turn = 0; turn < sizes.Length; turn++)
                {
                    steps.Add(Step(turn, Use("smoke-trail", ("targets", Sel("cell", 0, "enemy", notRoles: angel, notStatus: "shield", thrownDying: true)),
                        ("turns", I(16)), ("turnsMax", I(31)), ("replace", B(true)))));
                }
            }

            return new EffectDefinition(id, sizes.Length, new[] { new EffectPhaseDefinition(steps) });
        }

        private static PieceUse Push(PieceArgs targets, int range, int damage, bool flee, bool centreTwice = false, int maxPushes = 0)
        {
            var args = new List<(string, PieceArgs)> { ("targets", targets), ("range", I(range)) };
            if (damage > 0)
            {
                args.Add(("damage", I(damage)));
            }

            if (flee)
            {
                args.Add(("flee", B(true)));
            }

            if (centreTwice)
            {
                args.Add(("centreTwice", B(true)));
            }

            if (maxPushes > 0)
            {
                args.Add(("maxPushes", I(maxPushes)));
            }

            return Use("push", args.ToArray());
        }

        // The cell's burnable scenery to fire sceneries, each with its light.
        private static PieceUse BurnObstacles(string orElse)
        {
            var args = new List<(string, PieceArgs)>
            {
                ("targets", Sel("cell", 0, "any", kinds: "scenery")), ("fire", T("fire")), ("turns", I(BurntFireTurns)), ("look", T("burnt-fire-light")), ("size", I(0x20)),
            };
            if (orElse != null)
            {
                args.Add(("orElse", T(orElse)));
            }

            return Use("burn-obstacles", args.ToArray());
        }

        /// <summary>Turns a burnt tree, plant or pile's fire burns.</summary>
        public const int BurntFireTurns = 0x4c;

        private static EffectDefinition GroundFire(string id, int turns, int size) =>
            Steps(id, 1, Step(0, Use("place-fire", ("scenery", T("fire")), ("turns", I(turns)), ("size", I(size)))),
                Step(0, Cue("scenery-fire-" + turns.ToString(System.Globalization.CultureInfo.InvariantCulture))));

        // An effect that runs its steps and then stays until something ends it (the original's state 11 things).
        private static EffectDefinition Persistent(string id, params EffectStepDefinition[] steps) =>
            new EffectDefinition(id, 0, new[] { new EffectPhaseDefinition(steps) }, persistent: true);

        private static EffectDefinition Visual(string id, int lifetime, int repeat = 0, string cue = null) =>
            new EffectDefinition(id, lifetime, new[] { new EffectPhaseDefinition(new[] { Step(0, Cue(cue ?? id), every: repeat) }) });

        private static EffectDefinition Steps(string id, int lifetime, params EffectStepDefinition[] steps) =>
            new EffectDefinition(id, lifetime, new[] { new EffectPhaseDefinition(steps) });

        private static EffectStepDefinition Step(int at, PieceUse use, int every = 0, int until = -1) =>
            new EffectStepDefinition(PieceArgs.Of(at), every, until, 0, use);

        // A step whose first turn is an instance parameter ("$name").
        private static EffectStepDefinition Step(string at, PieceUse use, int every = 0, int until = -1) =>
            new EffectStepDefinition(PieceArgs.Of(at), every, until, 0, use);

        private static EffectStepDefinition Teleport(int at, int minAltitude) =>
            Step(at, Use("teleport-caster", ("leaveCue", T("smoke")), ("leaveCount", I(81)), ("minAltitude", I(minAltitude))));

        private static PieceUse Cue(string cue, int height = 0, string at = "target") => height == 0
            ? Use("cue", ("cue", T(cue)), ("at", T(at)))
            : Use("cue", ("cue", T(cue)), ("at", T(at)), ("height", I(height)));

        private static PieceUse Use(string piece, params (string, PieceArgs)[] args) => new PieceUse(piece, PieceArgs.ObjectOf(args));

        /// <summary>
        /// Armageddon's effect (model 86): one turn that starts the mode at the target, and the same with the armies drawn at
        /// random (the skirmish option). Listed after every other effect (saves keep effects by id order).
        /// </summary>
        public static IEnumerable<EffectDefinition> ArmageddonEffects()
        {
            yield return Steps("armageddon", 1, Step(0, Use("start-mode", ("mode", T("armageddon")))));
            yield return Steps("armageddon-random-armies", 1, Step(0, Use("start-mode", ("mode", T("armageddon")), ("randomArmies", B(true)))));
        }

        // A piece that lifts things up the effect's spiral, with the whirlwind's spiral and throw (in the original: 0x13
        // points, angle n · 0x143, rise n · 0x4bca >> 8, radius rise · 0xff / 0x5a0, + rand % 0x4bca >> 8 − 0x25; thrown 0xc0
        // along the ground and 0xe6 up; a thrown thing falls 32 a turn [P], at most 512 [P]).
        private static PieceUse Lifting(string piece, params (string, PieceArgs)[] args)
        {
            var all = new List<(string, PieceArgs)>(args)
            {
                ("spiralTurns", I(0x13)), ("spiralAngleStep", I(0x143)), ("spiralRise", I(0x4bca)), ("spiralRadiusScale", I(0xff)),
                ("spiralRadiusDivisor", I(0x5a0)), ("spiralJitter", I(0x4bca)), ("spiralDrop", I(0x25)), ("throwSpeed", I(0xc0)), ("throwUp", I(0xe6)),
                ("gravity", I(32)), ("maxFall", I(512)),
            };
            return Use(piece, all.ToArray());
        }

        // A piece use as an argument (a list of actions).
        private static (string, PieceArgs)[] ShedOneWoodPile() => new[]
        {
            ("targets", Sel("cell", 0, "any", kinds: "buildings", centre: "target-entity")), ("chance", I(1)), ("outOf", I(1)), ("pile", B(true)),
            ("units", I(1)), ("stageCap", I(3)), ("skipNeverSink", B(false)), ("cue", T("bldg-shed-wood")), ("faces", B(true)), ("carried", B(false)),
        };

        private static PieceArgs UseArgs(string piece, params (string, PieceArgs)[] args) =>
            PieceArgs.ObjectOf(("piece", T(piece)), ("args", PieceArgs.ObjectOf(args)));

        private static PieceArgs I(long value) => PieceArgs.Of(value);

        private static PieceArgs Texts(string[] values)
        {
            var items = new PieceArgs[values.Length];
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = T(values[i]);
            }

            return PieceArgs.ListOf(items);
        }

        private static PieceArgs B(bool value) => PieceArgs.Of(value);

        private static PieceArgs T(string value) => PieceArgs.Of(value);

        // A selector; relation, require and forbid may list several values ("own,ally,neutral,wild").
        private static PieceArgs Sel(string shape, int size, string relation, string kinds = "units", string[] notRoles = null, string status = null,
            string notStatus = null, string require = null, string forbid = null, string pick = null, int count = 0, string centre = null,
            string[] notOwnRoles = null, bool seeHidden = false, string[] roles = null, bool thrownDying = false, bool footprint = false,
            bool occupants = false, bool perCell = false)
        {
            var entries = new List<(string, PieceArgs)>
            {
                ("shape", T(shape)),
                ("centre", T(centre ?? "target")),
                (shape == "disc" ? "radius" : "size", I(size)),
                ("kinds", PieceArgs.ListOf(T(kinds))),
                ("relation", Texts(relation.Split(','))),
            };
            if (notRoles != null)
            {
                entries.Add(("notRoles", Texts(notRoles)));
            }

            if (notOwnRoles != null)
            {
                entries.Add(("notOwnRoles", Texts(notOwnRoles)));
            }

            if (roles != null)
            {
                entries.Add(("roles", Texts(roles)));
            }

            if (status != null)
            {
                entries.Add(("status", T(status)));
            }

            if (notStatus != null)
            {
                entries.Add(("notStatus", T(notStatus)));
            }

            if (require != null)
            {
                entries.Add(("require", Texts(require.Split(','))));
            }

            if (forbid != null)
            {
                entries.Add(("forbid", Texts(forbid.Split(','))));
            }

            if (seeHidden)
            {
                entries.Add(("seeHidden", B(true)));
            }

            if (thrownDying)
            {
                entries.Add(("thrownDying", B(true)));
            }

            if (pick != null)
            {
                entries.Add(("pick", T(pick)));
                entries.Add(("count", I(count)));
            }

            if (footprint)
            {
                entries.Add(("footprint", B(true)));
            }

            if (perCell)
            {
                entries.Add(("perCell", B(true)));
            }

            if (occupants)
            {
                entries.Add(("occupants", B(true)));
            }

            return PieceArgs.ObjectOf(entries.ToArray());
        }
    }
}
