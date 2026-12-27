using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Simulation.Entities;

namespace Populous.Simulation.Events
{
    /// <summary>
    /// Events of effects, statuses and unit harm (plan F10 §3.4): <c>effect.started</c> (A effect, B definition, C x, D z),
    /// <c>effect.cue</c> (A effect, B cue | height &lt;&lt; 16 | param &lt;&lt; 32, C x, D z), <c>effect.ended</c> (A effect, B definition),
    /// <c>unit.damaged</c> (A unit, B amount, C tribe), <c>unit.died</c> (A unit, B death, C killer tribe, D definition),
    /// <c>unit.converted</c> (A unit, B from, C to), <c>status.applied</c> / <c>status.expired</c> (A unit, B status, C tribe).
    /// </summary>
    public static class EffectEvents
    {
        /// <summary>An effect started.</summary>
        public static readonly SimEventKind Started = new SimEventKind(600);

        /// <summary>A cue for presentation.</summary>
        public static readonly SimEventKind Cue = new SimEventKind(601);

        /// <summary>An effect ended.</summary>
        public static readonly SimEventKind Ended = new SimEventKind(602);

        /// <summary>A unit lost health: A unit, B health taken, C source tribe, D where (raw x &lt;&lt; 32 | raw z, as uint).</summary>
        public static readonly SimEventKind UnitDamaged = new SimEventKind(660);

        /// <summary>
        /// A unit died (it lies dying for its death's turns): A unit, B death, C source tribe, D its definition (low 32 bits)
        /// and its owner's raw id (<see cref="DiedOwner"/>; an instant death is gone before the listeners read it).
        /// </summary>
        public static readonly SimEventKind UnitDied = new SimEventKind(661);

        /// <summary>D of <see cref="UnitDied"/>: the unit's definition and owner.</summary>
        public static long DiedDetail(int definition, Populous.Core.Identity.TribeId owner) => (uint)definition | ((long)owner.Raw << 32);

        /// <summary>The dead unit's definition from <see cref="UnitDied"/>.</summary>
        public static int DiedDefinition(in SimEvent e) => (int)(uint)e.D;

        /// <summary>The dead unit's owner (raw id) from <see cref="UnitDied"/>.</summary>
        public static int DiedOwner(in SimEvent e) => (int)(e.D >> 32);

        /// <summary>A unit changed tribe.</summary>
        public static readonly SimEventKind UnitConverted = new SimEventKind(662);

        /// <summary>A status started on a unit.</summary>
        public static readonly SimEventKind StatusApplied = new SimEventKind(670);

        /// <summary>A status ended on a unit.</summary>
        public static readonly SimEventKind StatusExpired = new SimEventKind(671);

        /// <summary>A unit became weak (health at or below a quarter, <see cref="Entities.UnitData.Weak"/>).</summary>
        public static readonly SimEventKind UnitWeak = new SimEventKind(672);

        /// <summary>A weak unit healed above a quarter of its health.</summary>
        public static readonly SimEventKind UnitRecovered = new SimEventKind(673);

        /// <summary>The name of one of these kinds, or null.</summary>
        public static string NameOf(SimEventKind kind)
        {
            switch (kind.Value)
            {
                case 600:
                    return "effect.started";
                case 601:
                    return "effect.cue";
                case 602:
                    return "effect.ended";
                case 660:
                    return "unit.damaged";
                case 661:
                    return "unit.died";
                case 662:
                    return "unit.converted";
                case 670:
                    return "status.applied";
                case 671:
                    return "status.expired";
                case 672:
                    return "unit.weak";
                case 673:
                    return "unit.recovered";
                case 620:
                    return "spell.charged";
                case 622:
                    return "spell.cast";
                case 623:
                    return "spell.refused";
                case 624:
                    return "spell.wasted";
                case 626:
                    return "spell.voice";
                case 631:
                    return "trigger.fired";
                case 632:
                    return "trigger.spent";
                case 633:
                    return "site.state";
                case 634:
                    return "site.worship-started";
                case 635:
                    return "site.rumble";
                case 636:
                    return "site.door";
                case 637:
                    return "site.worship-progress";
                case 640:
                    return "reward.given";
                default:
                    return null;
            }
        }

        /// <summary>An <c>effect.cue</c> event.</summary>
        public static SimEvent CueEvent(long tick, EntityId effect, int cue, int height, int param, WorldCoord at) =>
            new SimEvent(tick, Cue, (long)effect.Raw, (long)(ushort)cue | ((long)(ushort)height << 16) | ((long)param << 32), at.RawX, at.RawZ);

        /// <summary>The cue index of an <c>effect.cue</c> event.</summary>
        public static int ReadCue(in SimEvent e) => (int)(e.B & 0xFFFF);

        /// <summary>The height offset of an <c>effect.cue</c> event.</summary>
        public static int ReadHeight(in SimEvent e) => (short)((e.B >> 16) & 0xFFFF);

        /// <summary>The free parameter of an <c>effect.cue</c> event.</summary>
        public static int ReadParam(in SimEvent e) => (int)(e.B >> 32);

        /// <summary>The effect of an effect event.</summary>
        public static EntityId ReadEffect(in SimEvent e) => EntityId.TryFromRaw((ulong)e.A, out EntityId id) ? id : EntityId.None;

        /// <summary>The point of an <c>effect.cue</c> or <c>effect.started</c> event.</summary>
        public static WorldCoord ReadPoint(in SimEvent e) => WorldCoord.FromRaw((int)e.C, (int)e.D);

        /// <summary>The unit of a unit or status event.</summary>
        public static EntityId ReadUnit(in SimEvent e) => EntityId.TryFromRaw((ulong)e.A, out EntityId id) ? id : EntityId.None;

        /// <summary>A <c>unit.weak</c> or <c>unit.recovered</c> event.</summary>
        public static SimEvent WeakEvent(long tick, EntityId unit, bool weak) =>
            new SimEvent(tick, weak ? UnitWeak : UnitRecovered, (long)unit.Raw, 0, 0, 0);

        /// <summary>An <c>effect.started</c> event.</summary>
        public static SimEvent StartedEvent(long tick, EntityId effect, DefinitionIndex definition, WorldCoord at) =>
            new SimEvent(tick, Started, (long)effect.Raw, definition.Value, at.RawX, at.RawZ);

        /// <summary>An <c>effect.ended</c> event.</summary>
        public static SimEvent EndedEvent(long tick, EntityId effect, DefinitionIndex definition) =>
            new SimEvent(tick, Ended, (long)effect.Raw, definition.Value, 0, 0);
    }
}
