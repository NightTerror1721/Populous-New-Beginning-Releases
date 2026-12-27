using Populous.Core.Identity;

namespace Populous.Simulation.Queries
{
    /// <summary>
    /// What an info popup shows for one thing: the modules present and their numbers. Read-only, from
    /// <see cref="ThingInfoQuery"/>; the view lays it out. A bar with a max of 0 is absent.
    /// </summary>
    public struct ThingInfo
    {
        /// <summary>The popup kind.</summary>
        public ThingInfoKind Kind;

        /// <summary>The thing.</summary>
        public EntityId Target;

        /// <summary>Its owner.</summary>
        public TribeId Owner;

        /// <summary>True when the viewing tribe owns it.</summary>
        public bool Own;

        /// <summary>Person slots (room, max builders); 0 = no slot module.</summary>
        public int Slots;

        /// <summary>Slots filled (occupants, builders); their ids go to the caller's span.</summary>
        public int Filled;

        /// <summary>Wood logs needed (cost in units); 0 = no log module.</summary>
        public int Logs;

        /// <summary>Logs delivered or present.</summary>
        public int LogsFilled;

        /// <summary>The house icon (own buildings and plans): click to dismantle.</summary>
        public bool House;

        /// <summary>The building is in dismantle mode (the house shows hfx 46 / 47 blinking).</summary>
        public bool Dismantling;

        /// <summary>Training bar (horizontal, on top, plan F11.6): mana the training holds.</summary>
        public int Train;

        /// <summary>Training bar max (its cost); 0 = no bar (not a training building, or not working).</summary>
        public int TrainMax;

        /// <summary>Birth bar (green): counter toward the next brave.</summary>
        public int Birth;

        /// <summary>Birth bar max.</summary>
        public int BirthMax;

        /// <summary>Upgrade bar (red).</summary>
        public int Upgrade;

        /// <summary>Upgrade bar max.</summary>
        public int UpgradeMax;

        /// <summary>Health bar (white): a person's health.</summary>
        public int Health;

        /// <summary>Health bar max.</summary>
        public int HealthMax;

        /// <summary>Building health (the 1.5's horizontal bar): damage limit − damage meter.</summary>
        public int BuildingHealth;

        /// <summary>Building health max (the damage limit); 0 = no bar.</summary>
        public int BuildingHealthMax;

        /// <summary>A person's commands shown (see <see cref="ThingInfoQuery.Commands"/>); 0 = no command row.</summary>
        public int Commands;

        /// <summary>Worship bar (red): the worship's progress at a site or the vault, or the rest done while its trigger rests.</summary>
        public int Worship;

        /// <summary>Worship bar max; 0 = no bar.</summary>
        public int WorshipMax;

        /// <summary>A worship site where only shamans worship: the empty slots show a shaman, not a brave.</summary>
        public bool ShamanSlots;

        /// <summary>A worship site whose trigger rests: the empty slots show solid braves instead of see-through ones.</summary>
        public bool Resting;

        /// <summary>A vehicle's popup: it has the leave-all button (the original sprite 60 / 61).</summary>
        public bool LeaveButton;

        /// <summary>The leave-all button can be pressed now: the vehicle's disembark point is valid (else it is greyed).</summary>
        public bool LeaveReady;
    }
}
