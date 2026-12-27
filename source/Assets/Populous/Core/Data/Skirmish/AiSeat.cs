using Populous.Core.Identity;

namespace Populous.Data.Skirmish
{
    /// <summary>A computer seat of a built skirmish: the tribe, its AI character (null = drawn) and skill preset (P2).</summary>
    public readonly struct AiSeat
    {
        /// <summary>Tribe.</summary>
        public readonly TribeId Tribe;

        /// <summary>Character id; null = drawn from the match seed.</summary>
        public readonly string Character;

        /// <summary>Skill preset id.</summary>
        public readonly string Skill;

        /// <summary>A seat.</summary>
        public AiSeat(TribeId tribe, string character, string skill)
        {
            Tribe = tribe;
            Character = character;
            Skill = skill;
        }
    }
}
