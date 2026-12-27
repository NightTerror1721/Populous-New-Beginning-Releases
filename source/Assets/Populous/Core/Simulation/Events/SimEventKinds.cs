namespace Populous.Simulation.Events
{
    /// <summary>
    /// The engine's event kinds. Number ranges per phase ("Events"): 1–99 engine (F4), 100–199 entities (F5), 200–299 orders
    /// (F6), and so on; mods get their own range when F15 opens events to scripts.
    /// </summary>
    public static class SimEventKinds
    {
        /// <summary>Derived terrain data changed in a region of cells (<see cref="TerrainChangedEvent"/>).</summary>
        public static readonly SimEventKind TerrainChanged = new SimEventKind(1);

        /// <summary>A command was dropped without effect (<see cref="CommandRejectedEvent"/>).</summary>
        public static readonly SimEventKind CommandRejected = new SimEventKind(2);

        /// <summary>An entity was created during a tick (<see cref="EntityCreatedEvent"/>).</summary>
        public static readonly SimEventKind EntityCreated = new SimEventKind(100);

        /// <summary>An entity was released at the end of a tick (<see cref="EntityDestroyedEvent"/>).</summary>
        public static readonly SimEventKind EntityDestroyed = new SimEventKind(101);

        /// <summary>A pool added a page (<see cref="EntityPoolGrownEvent"/>).</summary>
        public static readonly SimEventKind EntityPoolGrown = new SimEventKind(102);

        /// <summary>A creation was refused at the pool's ceiling (<see cref="EntitySpawnRefusedEvent"/>).</summary>
        public static readonly SimEventKind EntitySpawnRefused = new SimEventKind(103);

        /// <summary>A tribe's selection or command groups changed (<see cref="SelectionChangedEvent"/>, plan F6.2).</summary>
        public static readonly SimEventKind SelectionChanged = new SimEventKind(200);

        /// <summary>An order was accepted for a tribe's units (<see cref="OrderIssuedEvent"/>, plan F6.5).</summary>
        public static readonly SimEventKind OrderIssued = new SimEventKind(201);

        /// <summary>A command group was assigned or recalled, so its number shows over the members (<see cref="GroupShownEvent"/>, plan F6.6, D19).</summary>
        public static readonly SimEventKind SelectionGroupShown = new SimEventKind(202);

        /// <summary>A unit finished or gave up its current order (<see cref="OrderCompletedEvent"/>, plan F8, D22).</summary>
        public static readonly SimEventKind OrderCompleted = new SimEventKind(203);

        /// <summary>A unit did not take an order, with the reason (<see cref="OrderRefusedEvent"/>, plan F8, D29).</summary>
        public static readonly SimEventKind OrderRefused = new SimEventKind(206);

        /// <summary>A patroller reached one of its guard posts (<see cref="PatrolPointReachedEvent"/>).</summary>
        public static readonly SimEventKind PatrolPointReached = new SimEventKind(207);

        /// <summary>A carrier took wood from a tree or pile (A = unit, B = source, C = units; plan F8, D22).</summary>
        public static readonly SimEventKind WoodTaken = new SimEventKind(400);

        /// <summary>A carrier delivered wood (A = unit, B = consumer, C = units).</summary>
        public static readonly SimEventKind WoodDelivered = new SimEventKind(401);

        /// <summary>A carrier dropped its wood as piles (A = unit, C = units).</summary>
        public static readonly SimEventKind WoodDropped = new SimEventKind(402);

        /// <summary>Scenery was removed (A = scenery, B = <c>SceneryRemoval</c>, C = definition index).</summary>
        public static readonly SimEventKind SceneryRemoved = new SimEventKind(403);

        /// <summary>A fetcher found no wood for its consumer (A = unit, B = consumer): the consumer's "no wood" flag.</summary>
        public static readonly SimEventKind WoodNotFound = new SimEventKind(405);

        /// <summary>A wild person started staring at something (<see cref="UnitStareEvent"/>, plan F8, D22).</summary>
        public static readonly SimEventKind UnitStare = new SimEventKind(404);

        /// <summary>A mover arrived at its goal (A = id, B = 1 when the goal was the closest reachable point; plan F7, D32).</summary>
        public static readonly SimEventKind MoverArrived = new SimEventKind(300);

        /// <summary>A mover gave up: no route or stuck (A = id, B = plan status).</summary>
        public static readonly SimEventKind MoverFailed = new SimEventKind(301);

        /// <summary>A mover stands where its domain cannot be (A = id; plan F7, D18).</summary>
        public static readonly SimEventKind MediumLost = new SimEventKind(302);

        /// <summary>A pushed mover landed (A = id, B = 1 on water: splash, 0: dust; plan F7, D25).</summary>
        public static readonly SimEventKind MoverLanded = new SimEventKind(303);

        /// <summary>A tribe person stands unable to walk to its new goal (A = tribe, B = id; <see cref="MovementEvents.Unreachable"/>).</summary>
        public static readonly SimEventKind MoverUnreachable = new SimEventKind(304);

        /// <summary>The same for a shaman (her own "can't" voice, the original sound 0xe2).</summary>
        public static readonly SimEventKind ShamanUnreachable = new SimEventKind(305);

        /// <summary>A plan was placed (<see cref="BuildingEvents"/>, plan F9.6).</summary>
        public static readonly SimEventKind BuildingPlaced = new SimEventKind(500);

        /// <summary>A plan or building was removed (cancelled, expired; <see cref="BuildingEvents"/>).</summary>
        public static readonly SimEventKind BuildingRemoved = new SimEventKind(501);

        /// <summary>A plan became a building under construction (<see cref="BuildingEvents"/>, plan F9.7).</summary>
        public static readonly SimEventKind BuildingStarted = new SimEventKind(502);

        /// <summary>A building's construction stage changed (<see cref="BuildingEvents"/>).</summary>
        public static readonly SimEventKind BuildingStage = new SimEventKind(503);

        /// <summary>A building was completed (<see cref="BuildingEvents"/>).</summary>
        public static readonly SimEventKind BuildingCompleted = new SimEventKind(504);

        /// <summary>A plan the placement rules refused (<see cref="BuildingEvents.Refused"/>).</summary>
        public static readonly SimEventKind BuildingRefused = new SimEventKind(505);

        /// <summary>A tribe's reincarnation site appeared (<see cref="ReincarnationSiteEvent"/>, plan F9.15): its pillars rise.</summary>
        public static readonly SimEventKind SiteCreated = new SimEventKind(510);

        /// <summary>Damage took one unit of a building's wood (plan F9.11; <see cref="BuildingEvents"/>).</summary>
        public static readonly SimEventKind BuildingDamaged = new SimEventKind(506);

        /// <summary>A building was destroyed and removed (plan F9.11; <see cref="BuildingDestroyedEvent"/>).</summary>
        public static readonly SimEventKind BuildingDestroyed = new SimEventKind(507);

        /// <summary>
        /// A building creaks (<see cref="BuildingEvents"/>; sound 0x34): its damage meter took a unit of wood and a stage above
        /// 0 is left, or it shakes under attack (in the original: one in four of every fourth turn).
        /// </summary>
        public static readonly SimEventKind BuildingStressed = new SimEventKind(508);

        /// <summary>
        /// A tribe harmed a building of another (its meter, its wood or a fire): A = the building (raw), B = that tribe.
        /// </summary>
        public static readonly SimEventKind BuildingHarmed = new SimEventKind(509);

        /// <summary>A site moved (<see cref="ReincarnationSiteEvent"/>): the old pillars sink, new ones rise.</summary>
        public static readonly SimEventKind SiteMoved = new SimEventKind(511);

        /// <summary>A site was removed (<see cref="ReincarnationSiteEvent"/>): its pillars sink.</summary>
        public static readonly SimEventKind SiteRemoved = new SimEventKind(512);

        /// <summary>
        /// A tribe's reincarnation was switched off or on (<see cref="ReincarnationSiteEvent"/>, plan F9.15b D9): <c>D</c> = 1
        /// on, 0 off.
        /// </summary>
        public static readonly SimEventKind SiteSwitched = new SimEventKind(513);

        /// <summary>A unit went into a building (plan F9.9; <see cref="HutEvents"/>).</summary>
        public static readonly SimEventKind BuildingEntered = new SimEventKind(520);

        /// <summary>A unit came out of a building (plan F9.9; <see cref="HutEvents"/>).</summary>
        public static readonly SimEventKind BuildingLeft = new SimEventKind(521);

        /// <summary>A hut grew a new brave (plan F9.9; <see cref="HutEvents.Born"/>).</summary>
        public static readonly SimEventKind UnitBorn = new SimEventKind(522);

        /// <summary>A hut started rebuilding as its next level (plan F9.9, D14; <see cref="BuildingEvents"/>).</summary>
        public static readonly SimEventKind BuildingUpgraded = new SimEventKind(523);

        /// <summary>
        /// A building's dismantle mode was turned on or off (<see cref="BuildingEvents.Dismantle"/>): on, the owner's view
        /// shows message 0x252.
        /// </summary>
        public static readonly SimEventKind BuildingDismantle = new SimEventKind(524);

        /// <summary>A stable name for logs and the debug panel ("terrain.changed"); literals, no allocation for known kinds.</summary>
        public static string NameOf(SimEventKind kind)
        {
            switch (kind.Value)
            {
                case 300:
                    return "movement.arrived";
                case 301:
                    return "movement.failed";
                case 302:
                    return "movement.medium-lost";
                case 303:
                    return "movement.landed";
                case 304:
                    return "movement.unreachable";
                case 305:
                    return "movement.unreachable-shaman";
                case 1:
                    return "terrain.changed";
                case 2:
                    return "command.rejected";
                case 100:
                    return "entity.created";
                case 101:
                    return "entity.destroyed";
                case 102:
                    return "entity.pool-grown";
                case 103:
                    return "entity.spawn-refused";
                case 200:
                    return "selection.changed";
                case 201:
                    return "order.issued";
                case 202:
                    return "selection.group-shown";
                case 203:
                    return "order.completed";
                case 206:
                    return "order.refused";
                case 207:
                    return "patrol.reached";
                case 400:
                    return "wood.taken";
                case 401:
                    return "wood.delivered";
                case 402:
                    return "wood.dropped";
                case 403:
                    return "scenery.removed";
                case 404:
                    return "unit.stare";
                case 405:
                    return "wood.not-found";
                case 500:
                    return "building.placed";
                case 501:
                    return "building.removed";
                case 502:
                    return "building.started";
                case 503:
                    return "building.stage";
                case 504:
                    return "building.completed";
                case 505:
                    return "building.refused";
                case 506:
                    return "building.damaged";
                case 507:
                    return "building.destroyed";
                case 508:
                    return "building.stressed";
                case 510:
                    return "site.created";
                case 511:
                    return "site.moved";
                case 512:
                    return "site.removed";
                case 513:
                    return "site.switched";
                case 520:
                    return "building.entered";
                case 521:
                    return "building.left";
                case 522:
                    return "unit.born";
                case 523:
                    return "building.upgraded";
                case 524:
                    return "building.dismantle";
                default:
                    return EffectEvents.NameOf(kind) ?? Combat.CombatEvents.NameOf(kind) ?? Vehicles.VehicleEvents.NameOf(kind)
                        ?? Armageddon.ArmageddonEvents.NameOf(kind) ?? "event." + kind.Value;
            }
        }
    }
}
