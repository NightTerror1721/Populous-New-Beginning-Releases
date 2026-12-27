using System;

namespace Populous.Data.Definitions
{
    /// <summary>
    /// Unit behaviour numbers (plan F8): <c>behaviour</c> in the definitions. Orders and the search budget (F8.3), waiting,
    /// worship, wander and wild people (F8.4); wood (F8.5). Any part left out keeps the original's numbers.
    /// </summary>
    public sealed class BehaviourRules : IEquatable<BehaviourRules>
    {
        /// <summary>The rules (a null part = the original's).</summary>
        /// <exception cref="ArgumentException">A negative search budget.</exception>
        public BehaviourRules(OrderRules orders, int searchesPerTick, WaitRules wait = null, WorshipRules worship = null,
            WanderRules wander = null, WildRules wild = null, WoodRules wood = null, bool sleepingUnits = true, FleeRules flee = null,
            BurningRules burning = null, HunterRules hunter = null, LaunchRules launch = null, DrownRules drown = null, CombatRules combat = null,
            PreachRules preach = null, SpyRules spy = null, ScatterRules scatter = null, VictoryRules victory = null,
            PrisonRules prison = null, HomecomingRules homecoming = null, NavFailedRules navFailed = null, AutoBuildRules autoBuild = null)
        {
            Orders = orders ?? OrderRules.Original;
            SearchesPerTick = DefinitionId.NotNegative(searchesPerTick, "behaviour", "searchesPerTick");
            Wait = wait ?? WaitRules.Original;
            Worship = worship ?? WorshipRules.Original;
            Wander = wander ?? WanderRules.Original;
            Wild = wild ?? WildRules.Original;
            Wood = wood ?? WoodRules.Original;
            SleepingUnits = sleepingUnits;
            Flee = flee ?? FleeRules.Original;
            Burning = burning ?? BurningRules.Original;
            Hunter = hunter ?? HunterRules.Original;
            Launch = launch ?? LaunchRules.Default;
            Drown = drown ?? DrownRules.Original;
            Combat = combat ?? CombatRules.Original;
            Preach = preach ?? PreachRules.Original;
            Spy = spy ?? SpyRules.Original;
            Scatter = scatter ?? ScatterRules.Original;
            Victory = victory ?? VictoryRules.Original;
            Prison = prison ?? PrisonRules.Original;
            Homecoming = homecoming ?? HomecomingRules.Original;
            NavFailed = navFailed ?? NavFailedRules.Original;
            AutoBuild = autoBuild ?? AutoBuildRules.Original;
        }

        /// <summary>The original's numbers and a budget of 64 searches per tick (D20).</summary>
        public static BehaviourRules Original { get; } = new BehaviourRules(OrderRules.Original, 64);

        /// <summary>Order queues.</summary>
        public OrderRules Orders { get; }

        /// <summary>Expensive searches allowed per tick (D20).</summary>
        public int SearchesPerTick { get; }

        /// <summary>Waiting people and their idle actions (D30).</summary>
        public WaitRules Wait { get; }

        /// <summary>Worshippers around the shaman (D11).</summary>
        public WorshipRules Worship { get; }

        /// <summary>The generic wander (D13).</summary>
        public WanderRules Wander { get; }

        /// <summary>Wild people (D12).</summary>
        public WildRules Wild { get; }

        /// <summary>Wood (F8.5).</summary>
        public WoodRules Wood { get; }

        /// <summary>People running away in a panic.</summary>
        public FleeRules Flee { get; }

        /// <summary>People on fire.</summary>
        public BurningRules Burning { get; }

        /// <summary>Flying hunters (the Angel of Death) and the people they carry off.</summary>
        public HunterRules Hunter { get; }

        /// <summary>People knocked off their feet: their flight, landing and control back.</summary>
        public LaunchRules Launch { get; }

        /// <summary>People in the sea: their drift, sinking and death.</summary>
        public DrownRules Drown { get; }

        /// <summary>How fights run (plan F11.2, <c>behaviour.combat</c>).</summary>
        public CombatRules Combat { get; }

        /// <summary>How preachers preach and convert (plan F11.9, <c>behaviour.preach</c>).</summary>
        public PreachRules Preach { get; }

        /// <summary>How spies disguise, burn and sabotage (plan F11.10, <c>behaviour.spy</c>).</summary>
        public SpyRules Spy { get; }

        /// <summary>The scatter order (plan F11.11, <c>behaviour.scatter</c>).</summary>
        public ScatterRules Scatter { get; }

        /// <summary>The victory dance (plan F11.11, <c>behaviour.victory</c>).</summary>
        public VictoryRules Victory { get; }

        /// <summary>A shaman held in a prison (plan F11.12, <c>behaviour.prison</c>).</summary>
        public PrisonRules Prison { get; }

        /// <summary>Converted people walking to their tribe's tower or site (<c>behaviour.homecoming</c>).</summary>
        public HomecomingRules Homecoming { get; }

        /// <summary>People ordered where they cannot walk (<c>behaviour.navFailed</c>).</summary>
        public NavFailedRules NavFailed { get; }

        /// <summary>Idle braves going to build by themselves (<c>behaviour.autoBuild</c>).</summary>
        public AutoBuildRules AutoBuild { get; }

        /// <summary>Waiting people skip the turns they have nothing to do (D32; same results either way).</summary>
        public bool SleepingUnits { get; }

        /// <inheritdoc />
        public bool Equals(BehaviourRules other) =>
            other != null && Orders.Equals(other.Orders) && SearchesPerTick == other.SearchesPerTick && Wait.Equals(other.Wait)
            && Worship.Equals(other.Worship) && Wander.Equals(other.Wander) && Wild.Equals(other.Wild) && Wood.Equals(other.Wood)
            && SleepingUnits == other.SleepingUnits && Flee.Equals(other.Flee) && Burning.Equals(other.Burning)
            && Hunter.Equals(other.Hunter) && Launch.Equals(other.Launch) && Drown.Equals(other.Drown) && Combat.Equals(other.Combat)
            && Preach.Equals(other.Preach) && Spy.Equals(other.Spy) && Scatter.Equals(other.Scatter) && Victory.Equals(other.Victory)
            && Prison.Equals(other.Prison) && Homecoming.Equals(other.Homecoming) && NavFailed.Equals(other.NavFailed)
            && AutoBuild.Equals(other.AutoBuild);

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as BehaviourRules);

        /// <inheritdoc />
        public override int GetHashCode() => Orders.GetHashCode() * 31 + SearchesPerTick;
    }
}
