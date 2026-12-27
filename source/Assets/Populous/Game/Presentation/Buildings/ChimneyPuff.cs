using System;

namespace Populous.Presentation.Buildings
{
    /// <summary>
    /// One chimney's smoke over time (the original effect 7, subtypes 74 / 75): a full building's steady loop with a rare extra
    /// puff; a partly full one's puff shown for 16 turns, then hidden until a 3-in-16 roll per turn starts it again. Pure value
    /// type: lives and rolls step once per turn (<see cref="Step"/>), the sprite frames on the animation clock
    /// (<see cref="Animate"/>).
    /// </summary>
    public struct ChimneyPuff
    {
        /// <summary>True: the full building's steady smoke; false: the partly full building's puffs.</summary>
        public bool Full;

        /// <summary>The main sprite shows now.</summary>
        public bool Shown;

        /// <summary>Frame of the main sprite (0 … frames − 1).</summary>
        public int Frame;

        /// <summary>Turns left before a puff hides (partly full only).</summary>
        public int Life;

        /// <summary>Turns left of the full building's extra puff (0 = none).</summary>
        public int ExtraLife;

        /// <summary>Frame of the extra puff.</summary>
        public int ExtraFrame;

        /// <summary>A new smoke for a building <paramref name="full"/> or partly full, shown from its first frame.</summary>
        public static ChimneyPuff Start(bool full, ChimneySmokeRules rules) =>
            new ChimneyPuff { Full = full, Shown = true, Frame = 0, Life = full ? 0 : rules.PuffTurns };

        /// <summary>
        /// Advances the shown sprites by <paramref name="steps"/> frames of the animation clock (the 1.5's effect animation,
        /// draw type 40 = 16 frames).
        /// </summary>
        public void Animate(int steps, ChimneySmokeRules rules)
        {
            int frames = Math.Max(1, rules.Frames);
            if (steps <= 0)
            {
                return;
            }

            if (Shown)
            {
                Frame = (Frame + steps) % frames;
            }

            if (ExtraLife > 0)
            {
                ExtraFrame = (ExtraFrame + steps) % frames;
            }
        }

        /// <summary>One turn (<paramref name="turn"/>) with the view's random numbers <paramref name="random"/>.</summary>
        public void Step(long turn, ChimneySmokeRules rules, Random random)
        {
            if (Full)
            {
                if (ExtraLife > 0)
                {
                    ExtraLife--;
                }
                else if (turn % Math.Max(1, rules.ExtraPuffEveryTurns) == 0
                    && random.Next(Math.Max(1, rules.ExtraChanceOutOf)) < rules.ExtraPuffChance)
                {
                    ExtraLife = rules.PuffTurns;
                    ExtraFrame = 0;
                }

                return;
            }

            if (Shown)
            {
                if (--Life <= 0)
                {
                    Shown = false;
                }

                return;
            }

            if (random.Next(Math.Max(1, rules.ChanceOutOf)) < rules.PuffRestartChance)
            {
                Shown = true;
                Life = rules.PuffTurns;
                Frame = 0;
            }
        }
    }
}
