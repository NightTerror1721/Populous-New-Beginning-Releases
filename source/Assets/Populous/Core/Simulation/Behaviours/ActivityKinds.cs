namespace Populous.Simulation.Behaviours
{
    /// <summary>The engine's activity kinds (plan F8.2) and their data names ("wait", "wild-roam", "none").</summary>
    public static class ActivityKinds
    {
        /// <summary>No activity.</summary>
        public static readonly ActivityKind None = new ActivityKind(0);

        /// <summary>Waits where it stands or in its waiting space (F7's idle; worshippers in F8.4).</summary>
        public static readonly ActivityKind Wait = new ActivityKind(1);

        /// <summary>Walks random legs, optionally around an anchor (F8.4).</summary>
        public static readonly ActivityKind Wander = new ActivityKind(2);

        /// <summary>Wild people's roam (F8.4).</summary>
        public static readonly ActivityKind WildRoam = new ActivityKind(3);

        /// <summary>A wild person stares at a neighbour (F8.4).</summary>
        public static readonly ActivityKind WildStare = new ActivityKind(4);

        /// <summary>A wild person eats (F8.4).</summary>
        public static readonly ActivityKind WildEat = new ActivityKind(5);

        /// <summary>A wild person drinks (F8.4).</summary>
        public static readonly ActivityKind WildDrink = new ActivityKind(6);

        /// <summary>Carries out a move order (F8.3).</summary>
        public static readonly ActivityKind MoveOrder = new ActivityKind(10);

        /// <summary>Carries out a gather-wood order (F8.5).</summary>
        public static readonly ActivityKind GatherWood = new ActivityKind(11);

        /// <summary>Carries out a drop-wood order (F8.5).</summary>
        public static readonly ActivityKind DropWood = new ActivityKind(12);

        /// <summary>Fetches wood for a consumer (the original's building fetch, F8.5, D23).</summary>
        public static readonly ActivityKind FetchWood = new ActivityKind(13);

        /// <summary>Builds a plan or building (plan F9.7, D8).</summary>
        public static readonly ActivityKind Build = new ActivityKind(14);

        /// <summary>Walks to an own building's door and goes in (plan F9.9; order <c>EnterBuilding</c>).</summary>
        public static readonly ActivityKind EnterBuilding = new ActivityKind(15);

        /// <summary>Inside a building (plan F9.9, D13): nothing to do until an order or the building puts it out.</summary>
        public static readonly ActivityKind Inside = new ActivityKind(16);

        /// <summary>Takes an own building in dismantle mode apart, a load at a time (order <c>Dismantle</c>).</summary>
        public static readonly ActivityKind Dismantle = new ActivityKind(17);

        /// <summary>Guards a post: walks its slot on the post's ring (plan F9.14; order <c>Guard</c>).</summary>
        public static readonly ActivityKind Guard = new ActivityKind(18);

        /// <summary>Patrols: walks to the post, then the queue moves on and cycles (plan F9.14; order <c>Patrol</c>).</summary>
        public static readonly ActivityKind Patrol = new ActivityKind(19);

        /// <summary>Worships at a site: walks to a spot in front of it, then prays (plan F10.7; order <c>Worship</c>).</summary>
        public static readonly ActivityKind Worship = new ActivityKind(20);

        /// <summary>The shaman casts: into range, trance, shot, wait (plan F10.10; order <c>Cast</c>).</summary>
        public static readonly ActivityKind Cast = new ActivityKind(21);

        /// <summary>Running away in a panic (blasts, fire, the insect plague).</summary>
        public static readonly ActivityKind Flee = new ActivityKind(22);

        /// <summary>On fire: running about until it burns out or dies (the volcano, lava).</summary>
        public static readonly ActivityKind Burning = new ActivityKind(23);

        /// <summary>A flying hunter's life: appear, roam, hunt, carry off, fade (the Angel of Death, the original person state
        /// 28).</summary>
        public static readonly ActivityKind FlyingHunter = new ActivityKind(24);

        /// <summary>Held and carried by a flying hunter, then thrown (the original person state 40).</summary>
        public static readonly ActivityKind Held = new ActivityKind(25);

        /// <summary>Drowning in the sea: drifting and going under until rescued by land or dead (the original person state 2,
        /// DROWNING).</summary>
        public static readonly ActivityKind Drowning = new ActivityKind(26);

        /// <summary>In a fight: held while the fight moves it and strikes (the original person states 25 / 29).</summary>
        public static readonly ActivityKind Fight = new ActivityKind(27);

        /// <summary>Carrying out an attack order: find a target, fight it or damage its building (the original commands 19 / 21
        /// / 28).</summary>
        public static readonly ActivityKind Attack = new ActivityKind(28);

        /// <summary>A preacher carrying out a preach order: seat, open the book, preach and convert (the original commands 17 /
        /// 31 / 32).</summary>
        public static readonly ActivityKind Preach = new ActivityKind(29);

        /// <summary>Listening to an enemy preacher until converted or let go (the original state 23 BEING_PREACHED).</summary>
        public static readonly ActivityKind Listen = new ActivityKind(30);

        /// <summary>A ranged unit shoots back once at whoever shot it, when it lands (the original state 0x24).</summary>
        public static readonly ActivityKind ReturnFire = new ActivityKind(31);

        /// <summary>A spy carrying out a burn order.</summary>
        public static readonly ActivityKind SetFire = new ActivityKind(32);

        /// <summary>A spy carrying out a sabotage order.</summary>
        public static readonly ActivityKind Sabotage = new ActivityKind(33);

        /// <summary>Walking away on a scatter order, its orders kept.</summary>
        public static readonly ActivityKind Scatter = new ActivityKind(34);

        /// <summary>The winners' dance. Ends only with the match.</summary>
        public static readonly ActivityKind VictoryDance = new ActivityKind(35);

        /// <summary>A shaman held in a prison.</summary>
        public static readonly ActivityKind Imprisoned = new ActivityKind(36);

        /// <summary>The shaman moves the site: walk, levitate, wave, swap, shots to the pillars.</summary>
        public static readonly ActivityKind MoveSite = new ActivityKind(37);

        /// <summary>Board a vehicle: walk to it and get on.</summary>
        public static readonly ActivityKind Board = new ActivityKind(38);

        /// <summary>
        /// Ride a vehicle (the original state 30 <c>WAIT_IN_VEHICLE</c>): the idle activity of a rider, and the one that
        /// carries out a rider's order aboard (the vehicle takes him there, or he jumps out and walks).
        /// </summary>
        public static readonly ActivityKind Riding = new ActivityKind(39);

        /// <summary>
        /// Work for a vehicle hut: a worker walks to the hut's work point and about it, working a while at each spot.
        /// </summary>
        public static readonly ActivityKind VehicleWork = new ActivityKind(40);

        /// <summary>
        /// Guard the shaman (order <c>GuardShaman</c>): walk to her and stay near her, following her when she moves away.
        /// </summary>
        public static readonly ActivityKind GuardShaman = new ActivityKind(41);

        /// <summary>
        /// Armageddon's line-up (the original / 1.5 person state 39 <c>S_PERSON_ARMAGEDDON_ATTACK_READY</c>): mustered and
        /// waiting unseen at the site, then at its rank in the arena, cheering, until the charge. Ends only by an order.
        /// </summary>
        public static readonly ActivityKind ArmageddonReady = new ActivityKind(42);

        /// <summary>The kind of an idle-activity data name ("none", "wait", "wander", "wild-roam", "flying-hunter"); false for any other name.</summary>
        public static bool TryParse(string name, out ActivityKind kind)
        {
            switch (name)
            {
                case "none":
                    kind = None;
                    return true;
                case "wait":
                    kind = Wait;
                    return true;
                case "wander":
                    kind = Wander;
                    return true;
                case "wild-roam":
                    kind = WildRoam;
                    return true;
                case "flying-hunter":
                    kind = FlyingHunter;
                    return true;
                default:
                    kind = None;
                    return false;
            }
        }

        /// <summary>A stable name for the console and logs (literals, no allocation for known kinds).</summary>
        public static string NameOf(ActivityKind kind)
        {
            switch (kind.Value)
            {
                case 0:
                    return "none";
                case 1:
                    return "wait";
                case 2:
                    return "wander";
                case 3:
                    return "wild-roam";
                case 4:
                    return "wild-stare";
                case 5:
                    return "wild-eat";
                case 6:
                    return "wild-drink";
                case 10:
                    return "move-order";
                case 11:
                    return "gather-wood";
                case 12:
                    return "drop-wood";
                case 13:
                    return "fetch-wood";
                case 14:
                    return "build";
                case 15:
                    return "enter-building";
                case 16:
                    return "inside";
                case 17:
                    return "dismantle";
                case 18:
                    return "guard";
                case 19:
                    return "patrol";
                case 20:
                    return "worship";
                case 21:
                    return "cast";
                case 22:
                    return "flee";
                case 23:
                    return "burning";
                case 24:
                    return "flying-hunter";
                case 25:
                    return "held";
                case 26:
                    return "drowning";
                case 27:
                    return "fight";
                case 28:
                    return "attack";
                case 29:
                    return "preach";
                case 30:
                    return "listen";
                case 31:
                    return "return-fire";
                case 32:
                    return "set-fire";
                case 33:
                    return "sabotage";
                case 34:
                    return "scatter";
                case 35:
                    return "victory-dance";
                case 36:
                    return "imprisoned";
                case 37:
                    return "move-site";
                case 38:
                    return "board";
                case 39:
                    return "riding";
                case 40:
                    return "vehicle-work";
                case 41:
                    return "guard-shaman";
                case 42:
                    return "armageddon-ready";
                default:
                    return "activity." + kind.Value;
            }
        }
    }
}
