using System;

namespace Populous.Simulation.Units
{
    /// <summary>
    /// Indices in the match's cue table.
    /// </summary>
    public sealed class PersonSoundCues
    {
        /// <summary>A person dies: sound 0x10 (v_die).</summary>
        public const string DeathCue = "person-death";

        /// <summary>A shaman dies: 0xf own, 0x88 another tribe's (the sound's other clips).</summary>
        public const string ShamanDeathCue = "shaman-death";

        /// <summary>A ghost is unmade: sound 0x22.</summary>
        public const string GhostDeathCue = "ghost-death";

        /// <summary>A light or special blow lands (end of the move): push 0xd, at the striker.</summary>
        public const string PushCue = "fight-push";

        /// <summary>A heavy blow by a non-warrior: punch 0xe, at the striker.</summary>
        public const string PunchCue = "fight-punch";

        /// <summary>A warrior's heavy blow on a living warrior: sword 0x27, at the striker.</summary>
        public const string SwordCue = "fight-sword";

        /// <summary>A warrior's heavy blow on a living non-warrior: flesh hit 0x2b, at the striker.</summary>
        public const string FleshHitCue = "fight-flesh-hit";

        /// <summary>The same blow: ouch 0x32, at the victim.</summary>
        public const string OuchCue = "fight-ouch";

        /// <summary>A chop starts on a tree or a pile: sound 1.</summary>
        public const string ChopCue = "chop-wood";

        /// <summary>Each turn of taking wood from a pile while the chop lasts: sound 0xa.</summary>
        public const string LiftWoodCue = "lift-wood";

        /// <summary>Each turn a wild man eats: sound 3 or 0xbe.</summary>
        public const string WildEatCue = "wild-eat";

        /// <summary>Each turn a wild man drinks: sound 4 or 0xbf.</summary>
        public const string WildDrinkCue = "wild-drink";

        /// <summary>Each update of a roaming wild man: his "oh" 0x16, one time in 256.</summary>
        public const string WildVoiceCue = "wild-voice";

        /// <summary>A person (not the shaman) praying at a head, each turn (in the original: 0x52 while silent).</summary>
        public const string HeadPrayCue = "head-pray";

        /// <summary>The shaman is reborn (in the original: 0x6b, the local tribe's only; on the shaman so presentation knows
        /// her tribe).</summary>
        public const string ShamanRebornCue = "shaman-reborn";

        /// <summary>The names, in the order the indices are interned.</summary>
        public static readonly string[] Names =
        {
            DeathCue, ShamanDeathCue, GhostDeathCue, PushCue, PunchCue, SwordCue, FleshHitCue, OuchCue, ChopCue, LiftWoodCue, WildEatCue,
            WildDrinkCue, WildVoiceCue, HeadPrayCue, ShamanRebornCue,
        };

        /// <summary>Indices from <paramref name="intern"/> (the match's cue table).</summary>
        public PersonSoundCues(Func<string, int> intern)
        {
            if (intern == null)
            {
                throw new ArgumentNullException(nameof(intern));
            }

            Death = intern(DeathCue);
            ShamanDeath = intern(ShamanDeathCue);
            GhostDeath = intern(GhostDeathCue);
            Push = intern(PushCue);
            Punch = intern(PunchCue);
            Sword = intern(SwordCue);
            FleshHit = intern(FleshHitCue);
            Ouch = intern(OuchCue);
            Chop = intern(ChopCue);
            LiftWood = intern(LiftWoodCue);
            WildEat = intern(WildEatCue);
            WildDrink = intern(WildDrinkCue);
            WildVoice = intern(WildVoiceCue);
            HeadPray = intern(HeadPrayCue);
            ShamanReborn = intern(ShamanRebornCue);
        }

        /// <summary>Index of <see cref="DeathCue"/>.</summary>
        public int Death { get; }

        /// <summary>Index of <see cref="ShamanDeathCue"/>.</summary>
        public int ShamanDeath { get; }

        /// <summary>Index of <see cref="GhostDeathCue"/>.</summary>
        public int GhostDeath { get; }

        /// <summary>Index of <see cref="PushCue"/>.</summary>
        public int Push { get; }

        /// <summary>Index of <see cref="PunchCue"/>.</summary>
        public int Punch { get; }

        /// <summary>Index of <see cref="SwordCue"/>.</summary>
        public int Sword { get; }

        /// <summary>Index of <see cref="FleshHitCue"/>.</summary>
        public int FleshHit { get; }

        /// <summary>Index of <see cref="OuchCue"/>.</summary>
        public int Ouch { get; }

        /// <summary>Index of <see cref="ChopCue"/>.</summary>
        public int Chop { get; }

        /// <summary>Index of <see cref="LiftWoodCue"/>.</summary>
        public int LiftWood { get; }

        /// <summary>Index of <see cref="WildEatCue"/>.</summary>
        public int WildEat { get; }

        /// <summary>Index of <see cref="WildDrinkCue"/>.</summary>
        public int WildDrink { get; }

        /// <summary>Index of <see cref="WildVoiceCue"/>.</summary>
        public int WildVoice { get; }

        /// <summary>Index of <see cref="ShamanRebornCue"/>.</summary>
        public int ShamanReborn { get; }

        /// <summary>Cue of <see cref="HeadPrayCue"/>.</summary>
        public int HeadPray { get; }

        /// <summary>Emits cue <paramref name="cue"/> on <paramref name="unit"/> (nothing without an event sink).</summary>
        public static void Emit(World world, int cue, Core.Identity.EntityId unit)
        {
            if (world.Events == null || cue < 0 || !world.Entities.Units.IsAlive(unit))
            {
                return;
            }

            world.Events.Emit(Events.EffectEvents.CueEvent(world.Tick, unit, cue, 0, 0, world.Entities.Units.Get(unit).Transform.Position));
        }

        /// <summary>
        /// Emits <see cref="GhostDeathCue"/> on the ghost <paramref name="unit"/>, its tribe (0 neutral, 1 … 8) in the cue's
        /// param because the ghost is gone by the time it is drawn (in the original: sound 0x22 and the flash, effect 32 state
        /// 36, 15 turns, anim 0x2c / 0x579, tint variant = the tribe's colour byte − 2).
        /// </summary>
        public static void EmitGhostDeath(World world, Core.Identity.EntityId unit)
        {
            int cue = world.Definitions.Content.PersonSounds.GhostDeath;
            if (world.Events == null || cue < 0 || !world.Entities.Units.IsAlive(unit))
            {
                return;
            }

            ref Entities.UnitData data = ref world.Entities.Units.Get(unit);
            world.Events.Emit(Events.EffectEvents.CueEvent(world.Tick, unit, cue, 0, data.Owner.Raw, data.Transform.Position));
        }
    }
}
