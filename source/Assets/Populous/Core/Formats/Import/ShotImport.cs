using System.Collections.Generic;
using Populous.Data.Definitions;
using Populous.Data.Pieces;

namespace Populous.Formats.Import
{
    /// <summary>
    /// People's shots (plan F11.7): the firewarrior's shot and its escort (a straight homing line, 0x10 above its target, two
    /// shots 0x60 to each side) and the blast where it lands.
    /// </summary>
    public static class ShotImport
    {
        /// <summary>The firewarrior's shot.</summary>
        public const string FirewarriorShot = "firewarrior-fireball";

        /// <summary>The look-only shot that flies beside it.</summary>
        public const string FirewarriorEscort = "firewarrior-fireball-escort";

        /// <summary>The blast where the shot lands.</summary>
        public const string FirewarriorBlast = "firewarrior-blast";

        /// <summary>The shots' projectiles.</summary>
        public static IReadOnlyList<ProjectileDefinition> Projectiles() => new[]
        {
            new ProjectileDefinition(FirewarriorShot, 0x200, 0x10, 0x10, 0, "firewarrior-shot", 0, ProjectileFlight.Straight, true, FirewarriorBlast,
                FirewarriorEscort, 0x60),
            new ProjectileDefinition(FirewarriorEscort, 0x200, 0x10, 0x10, 0, "firewarrior-shot-escort", 0, ProjectileFlight.Straight, true),
        };

        /// <summary>
        /// The blast, its params <c>splash</c>, <c>direct</c> and <c>building</c> handed by the shot: 100 to every enemy person
        /// and vehicle in the cell, the target's share of <c>direct</c>, trees there catch fire, the building standing on the
        /// cell takes <c>building</c>, the enemies there are thrown 64 away from the shooter and 110 up (warriors stand firm);
        /// sound 0xb2.
        /// </summary>
        public static IReadOnlyList<EffectDefinition> Effects()
        {
            PieceArgs Cell(string kind, bool footprint = false, string relation = "enemy")
            {
                var entries = new List<KeyValuePair<string, PieceArgs>>
                {
                    new KeyValuePair<string, PieceArgs>("shape", PieceArgs.Of("cell")),
                    new KeyValuePair<string, PieceArgs>("centre", PieceArgs.Of("target")),
                    new KeyValuePair<string, PieceArgs>("size", PieceArgs.Of(0)),
                    new KeyValuePair<string, PieceArgs>("kinds", PieceArgs.ListOf(PieceArgs.Of(kind))),
                    new KeyValuePair<string, PieceArgs>("relation", PieceArgs.ListOf(PieceArgs.Of(relation))),
                };
                if (footprint)
                {
                    entries.Add(new KeyValuePair<string, PieceArgs>("footprint", PieceArgs.Of(true)));
                }

                return PieceArgs.ObjectOf(entries);
            }

            EffectStepDefinition Step(string piece, params (string Key, PieceArgs Value)[] args) =>
                new EffectStepDefinition(PieceArgs.Of(0), 0, -1, 0, new PieceUse(piece, PieceArgs.ObjectOf(args)));

            return new[]
            {
                new EffectDefinition(FirewarriorBlast, 1, new[]
                {
                    new EffectPhaseDefinition(new[]
                    {
                        Step("cue", ("cue", PieceArgs.Of("firewarrior-blast")), ("at", PieceArgs.Of("target"))),
                        Step("damage", ("targets", Cell("units")), ("amount", PieceArgs.Of("$splash"))),
                        Step("push", ("targets", Cell("vehicles")), ("damage", PieceArgs.Of("$splash")), ("pushVehicles", PieceArgs.Of(false))), // vehicles only take the damage
                        Step("hit-target", ("amount", PieceArgs.Of("$direct"))),
                        Step("burn-obstacles", ("targets", Cell("scenery", relation: "any")), ("fire", PieceArgs.Of("fire")), ("turns", PieceArgs.Of(76)),
                            ("look", PieceArgs.Of("burnt-fire-light")), ("size", PieceArgs.Of(32))),
                        Step("building-damage", ("targets", Cell("buildings", true)), ("amount", PieceArgs.Of("$building"))),
                        Step("push", ("targets", Cell("units")), ("strength", PieceArgs.Of(64)), ("lift", PieceArgs.Of(110)), ("from", PieceArgs.Of("origin")),
                            ("falloff", PieceArgs.Of(false)), ("steelBoots", PieceArgs.Of(true))),
                    }),
                }, new[]
                {
                    new EffectParamDefinition("splash", "int", PieceArgs.Of(100)),
                    new EffectParamDefinition("direct", "int", PieceArgs.Of(100)),
                    new EffectParamDefinition("building", "int", PieceArgs.Of(100)),
                }),
            };
        }
    }
}
