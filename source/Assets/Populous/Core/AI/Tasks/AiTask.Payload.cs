using Populous.AI.Knowledge;
using Populous.Core.Identity;

namespace Populous.AI.Tasks
{
    /// <summary>
    /// Named views of the two payload slots: every kind reads and writes <see cref="Param0"/> and <see cref="Param1"/> only
    /// through these, so what a slot holds is written once, here, next to the kinds using it.
    /// </summary>
    public partial struct AiTask
    {
        /// <summary>
        /// Param0. Attack, Sabotage, Preach, SendAllTo (enemy) and scouting (base checked; Neutral = a place). A slot that
        /// holds no tribe reads as Neutral.
        /// </summary>
        public TribeId TargetTribe
        {
            readonly get
            {
                if (Param0 < 0 || Param0 > TribeId.MaxTribes)
                {
                    return TribeId.Neutral;
                }

                return TribeId.FromRaw(Param0);
            }

            set => Param0 = value.Raw;
        }

        /// <summary>Param0. Build: the facing quarter of the plan.</summary>
        public int Quarter
        {
            readonly get => Param0;
            set => Param0 = value;
        }

        /// <summary>Param1. Build and Repair: the last progress seen (-1 = none yet).</summary>
        public int LastProgress
        {
            readonly get => Param1;
            set => Param1 = value;
        }

        /// <summary>Param0. Return, Retreat, FollowArmy, Vehicle: cells from the target that count as arrived.</summary>
        public int ArriveCells
        {
            readonly get => Param0;
            set => Param0 = value;
        }

        /// <summary>Param0. WoodTrip: trips still owed.</summary>
        public int TripsOwed
        {
            readonly get => Param0;
            set => Param0 = value;
        }

        /// <summary>Param0. Worship: index of the chosen site (-1 = none).</summary>
        public int SiteIndex
        {
            readonly get => Param0;
            set => Param0 = value;
        }

        /// <summary>Param0. Defend: the kind of threat answered.</summary>
        public ThreatKind ThreatKind
        {
            readonly get => (ThreatKind)Param0;
            set => Param0 = (int)value;
        }

        /// <summary>Param1. Defend: raw id of the threat's source.</summary>
        public int ThreatSource
        {
            readonly get => Param1;
            set => Param1 = value;
        }

        /// <summary>Param0. CastSpell and terrain casts: the shaman's cast count when the cast was ordered.</summary>
        public int CastsSeen
        {
            readonly get => Param0;
            set => Param0 = value;
        }

        /// <summary>Param1. CastSpell and terrain casts: a CastTaskHandler mode (WalkFirst, Reaim, SelfDefence; 0 = none).</summary>
        public int CastMode
        {
            readonly get => Param1;
            set => Param1 = value;
        }

        /// <summary>Param1. SendAllTo: attack round the target point on arrival.</summary>
        public bool EngageAround
        {
            readonly get => Param1 == 1;
            set => Param1 = value ? 1 : 0;
        }

        /// <summary>
        /// Param1. Scout: a tour. Once there (or unable to get there) it waits for the next place the Scouting manager gives it, instead of ending.
        /// </summary>
        public bool Tours
        {
            readonly get => Param1 == 1;
            set => Param1 = value ? 1 : 0;
        }

        /// <summary>Param0. Guard and PopulateTower: orders in a row that went idle at once.</summary>
        public int QuickIdles
        {
            readonly get => Param0;
            set => Param0 = value;
        }

        /// <summary>Param1. Guard and PopulateTower: tick of the last order (fits an int for 500 days).</summary>
        public int LastOrderTick
        {
            readonly get => Param1;
            set => Param1 = value;
        }
    }
}
