using Populous.Core.Identity;
using Populous.Simulation.Events;

namespace Populous.Simulation.Combat
{
    /// <summary>Combat events (plan F11, 700–739).</summary>
    public static class CombatEvents
    {
        /// <summary>700 fight.started: A fight serial, B attacker raw, C target raw.</summary>
        public static readonly SimEventKind FightStarted = new SimEventKind(700);

        /// <summary>701 fight.joined: A fight serial, B unit raw, C the fighter it replaced (raw; 0 none).</summary>
        public static readonly SimEventKind FightJoined = new SimEventKind(701);

        /// <summary>702 fight.ended: A fight serial, B the tribe left standing (raw; 0 none), C fighters left.</summary>
        public static readonly SimEventKind FightEnded = new SimEventKind(702);

        /// <summary>703 fight.alert: A tribe raw (its first fight engaged), B fight serial, C/D the centre (raw x, z). F13 jumps the camera.</summary>
        public static readonly SimEventKind FightAlert = new SimEventKind(703);

        /// <summary>704 fight.strike: A striker raw, B victim raw, C move (2 light, 3 heavy, 4 special).</summary>
        public static readonly SimEventKind FightStrike = new SimEventKind(704);

        /// <summary>705 fight.knockback: A unit raw, B speed.</summary>
        public static readonly SimEventKind FightKnockback = new SimEventKind(705);

        /// <summary>706 fight.killed: A the tribe of the person killed by a blow (stat row 1), B the tribe that killed
        /// it.</summary>
        public static readonly SimEventKind FightKilled = new SimEventKind(706);

        /// <summary>710 unit.trained: A the new unit raw, B building raw, C the occupant it came from (raw; 0 a leftover brave).</summary>
        public static readonly SimEventKind UnitTrained = new SimEventKind(710);

        /// <summary>711 training.started: A building raw, B tribe raw, C mana needed.</summary>
        public static readonly SimEventKind TrainingStarted = new SimEventKind(711);

        /// <summary>712 training.done: A building raw, B tribe raw, C people of the produced type out, D leftover braves.</summary>
        public static readonly SimEventKind TrainingDone = new SimEventKind(712);

        /// <summary>715 unit.converted: A = the new unit, B = the listener it replaces, C = the preacher (plan F11.9).</summary>
        public static readonly SimEventKind UnitConverted = new SimEventKind(715);

        /// <summary>716 preach.listening: A = the listener, B = the preacher (the capture's event).</summary>
        public static readonly SimEventKind PreachListening = new SimEventKind(716);

        /// <summary>717 spy.disguised: A = the spy, B = the tribe it imitates (plan F11.10).</summary>
        public static readonly SimEventKind SpyDisguised = new SimEventKind(717);

        /// <summary>718 spy.unmasked: A = the spy (it shows its own tribe again).</summary>
        public static readonly SimEventKind SpyUnmasked = new SimEventKind(718);

        /// <summary>
        /// 719 shot.hit: A = the shooter, B = the thing its shot was aimed at (person, building or vehicle).
        /// </summary>
        public static readonly SimEventKind ShotHit = new SimEventKind(719);

        /// <summary>
        /// 720 tribe.defeated: A = the tribe (its last person is gone); B, C = its reincarnation site's centre in units as it
        /// was (the end camera goes there), D = 1 when it had one.
        /// </summary>
        public static readonly SimEventKind TribeDefeated = new SimEventKind(720);

        /// <summary>721 shaman.imprisoned: A = the shaman, B = the prison (state 42).</summary>
        public static readonly SimEventKind ShamanImprisoned = new SimEventKind(721);

        /// <summary>722 shaman.freed: A = the shaman (her prison is gone).</summary>
        public static readonly SimEventKind ShamanFreed = new SimEventKind(722);

        /// <summary>723 tribe.won: A = the tribe (no enemy left; its people dance).</summary>
        public static readonly SimEventKind TribeWon = new SimEventKind(723);

        /// <summary>700 fight.started.</summary>
        public static SimEvent Started(long tick, int serial, EntityId attacker, EntityId target) =>
            new SimEvent(tick, FightStarted, serial, (long)attacker.Raw, (long)target.Raw, 0);

        /// <summary>701 fight.joined.</summary>
        public static SimEvent Joined(long tick, int serial, EntityId unit, EntityId replaced) =>
            new SimEvent(tick, FightJoined, serial, (long)unit.Raw, (long)replaced.Raw, 0);

        /// <summary>702 fight.ended.</summary>
        public static SimEvent Ended(long tick, int serial, TribeId standing, int left) => new SimEvent(tick, FightEnded, serial, standing.Raw, left, 0);

        /// <summary>703 fight.alert.</summary>
        public static SimEvent Alert(long tick, TribeId tribe, int serial, Core.Spatial.WorldCoord at) =>
            new SimEvent(tick, FightAlert, tribe.Raw, serial, at.RawX, at.RawZ);

        /// <summary>704 fight.strike.</summary>
        public static SimEvent Strike(long tick, EntityId striker, EntityId victim, FighterStep move) =>
            new SimEvent(tick, FightStrike, (long)striker.Raw, (long)victim.Raw, (int)move, 0);

        /// <summary>705 fight.knockback.</summary>
        public static SimEvent Knockback(long tick, EntityId unit, int speed) => new SimEvent(tick, FightKnockback, (long)unit.Raw, speed, 0, 0);

        /// <summary>710 unit.trained.</summary>
        public static SimEvent Trained(long tick, EntityId unit, EntityId building, EntityId from) =>
            new SimEvent(tick, UnitTrained, (long)unit.Raw, (long)building.Raw, (long)from.Raw, 0);

        /// <summary>711 training.started.</summary>
        public static SimEvent TrainingBegan(long tick, EntityId building, TribeId tribe, int needed) =>
            new SimEvent(tick, TrainingStarted, (long)building.Raw, tribe.Raw, needed, 0);

        /// <summary>712 training.done.</summary>
        public static SimEvent TrainingFinished(long tick, EntityId building, TribeId tribe, int trained, int braves) =>
            new SimEvent(tick, TrainingDone, (long)building.Raw, tribe.Raw, trained, braves);

        /// <summary>715 unit.converted.</summary>
        public static SimEvent Converted(long tick, EntityId unit, EntityId from, EntityId preacher) =>
            new SimEvent(tick, UnitConverted, (long)unit.Raw, (long)from.Raw, (long)preacher.Raw, 0);

        /// <summary>716 preach.listening.</summary>
        public static SimEvent Listening(long tick, EntityId listener, EntityId preacher) =>
            new SimEvent(tick, PreachListening, (long)listener.Raw, (long)preacher.Raw, 0, 0);

        /// <summary>717 spy.disguised.</summary>
        public static SimEvent Disguised(long tick, EntityId spy, TribeId tribe) => new SimEvent(tick, SpyDisguised, (long)spy.Raw, tribe.Raw, 0, 0);

        /// <summary>718 spy.unmasked.</summary>
        public static SimEvent Unmasked(long tick, EntityId spy) => new SimEvent(tick, SpyUnmasked, (long)spy.Raw, 0, 0, 0);

        /// <summary>719 shot.hit.</summary>
        public static SimEvent Hit(long tick, EntityId shooter, EntityId target) =>
            new SimEvent(tick, ShotHit, (long)shooter.Raw, (long)target.Raw, 0, 0);

        /// <summary>720 tribe.defeated.</summary>
        public static SimEvent Defeated(long tick, TribeId tribe) => new SimEvent(tick, TribeDefeated, tribe.Raw, 0, 0, 0);

        /// <summary>720 tribe.defeated with the centre of the site it had (<paramref name="site"/>, in units).</summary>
        public static SimEvent Defeated(long tick, TribeId tribe, Populous.Core.Spatial.WorldCoord site) =>
            new SimEvent(tick, TribeDefeated, tribe.Raw, site.UnitsX, site.UnitsZ, 1);

        /// <summary>721 shaman.imprisoned.</summary>
        public static SimEvent Imprisoned(long tick, EntityId shaman, EntityId prison) =>
            new SimEvent(tick, ShamanImprisoned, (long)shaman.Raw, (long)prison.Raw, 0, 0);

        /// <summary>722 shaman.freed.</summary>
        public static SimEvent Freed(long tick, EntityId shaman) => new SimEvent(tick, ShamanFreed, (long)shaman.Raw, 0, 0, 0);

        /// <summary>723 tribe.won.</summary>
        public static SimEvent Won(long tick, TribeId tribe) => new SimEvent(tick, TribeWon, tribe.Raw, 0, 0, 0);

        /// <summary>The event's name, or null when it is not a combat event.</summary>
        public static string NameOf(SimEventKind kind)
        {
            switch (kind.Value)
            {
                case 700:
                    return "fight.started";
                case 701:
                    return "fight.joined";
                case 702:
                    return "fight.ended";
                case 703:
                    return "fight.alert";
                case 704:
                    return "fight.strike";
                case 705:
                    return "fight.knockback";
                case 710:
                    return "unit.trained";
                case 711:
                    return "training.started";
                case 712:
                    return "training.done";
                case 715:
                    return "unit.converted";
                case 716:
                    return "preach.listening";
                case 717:
                    return "spy.disguised";
                case 718:
                    return "spy.unmasked";
                case 719:
                    return "shot.hit";
                case 720:
                    return "tribe.defeated";
                case 721:
                    return "shaman.imprisoned";
                case 722:
                    return "shaman.freed";
                case 723:
                    return "tribe.won";
                default:
                    return null;
            }
        }
    }
}
