using Populous.AI.Operations;
using Populous.Data.AI;

namespace Populous.AI.Characters
{
    /// <summary>
    /// What a character's traits imply on their own (plan F15.11a-2, design part ModeWeights): route mode weights 0-100 around
    /// 50, before the character's explicit settings. Aggression raises Foot and Bridge, cunning raises Balloon and Pass (the
    /// unexpected side), caution raises Boat (lands away from the defence), magic raises Bridge and Pass. All traits at 50
    /// give 50 everywhere; a weight never drops to 0 (0 = never, only by explicit setting). Caution also raises
    /// <c>transitAvoid</c> (routes keep away from third tribes).
    /// </summary>
    public static class CharacterTraits
    {
        /// <summary>The weight of <paramref name="mode"/> for <paramref name="character"/>, 1-100.</summary>
        public static int ModeWeight(AiCharacter character, AttackMode mode)
        {
            int aggression = character.Trait(AiTrait.Aggression) - AiCharacter.NeutralTrait;
            int cunning = character.Trait(AiTrait.Cunning) - AiCharacter.NeutralTrait;
            int caution = character.Trait(AiTrait.Caution) - AiCharacter.NeutralTrait;
            int magic = character.Trait(AiTrait.Magic) - AiCharacter.NeutralTrait;
            int weight = 50;
            switch (mode)
            {
                case AttackMode.Foot:
                    weight += aggression / 2;
                    break;
                case AttackMode.Bridge:
                    weight += (aggression / 4) + (magic / 4);
                    break;
                case AttackMode.Boat:
                    weight += caution / 2;
                    break;
                case AttackMode.Balloon:
                    weight += cunning / 2;
                    break;
                case AttackMode.Pass:
                    weight += (cunning / 4) + (magic / 4);
                    break;
            }

            return System.Math.Max(1, System.Math.Min(100, weight));
        }

        /// <summary><c>transitAvoid</c> for <paramref name="character"/>: 50 + caution / 2, 0-100.</summary>
        public static int TransitAvoid(AiCharacter character)
        {
            int caution = character.Trait(AiTrait.Caution) - AiCharacter.NeutralTrait;
            return System.Math.Max(0, System.Math.Min(100, 50 + (caution / 2)));
        }
    }
}
