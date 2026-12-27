namespace Populous.Data.Appearance
{
    /// <summary>One state's rule of a worship site's look (<see cref="SiteLookDefinition"/>): its animation and the binding's choice it shows.</summary>
    public readonly struct SiteFrameRule
    {
        /// <summary>Highest frame a rule may name.</summary>
        public const int MaxFrame = 4095;

        /// <summary>Highest choice a rule may name.</summary>
        public const int MaxChoice = 63;

        /// <summary>A rule.</summary>
        /// <exception cref="System.ArgumentException">A frame or a choice out of range, or an unknown animation.</exception>
        public SiteFrameRule(SiteAnimation animation, int frame, int choice)
        {
            if (animation > SiteAnimation.Loop || frame < 0 || frame > MaxFrame || choice < 0 || choice > MaxChoice)
            {
                throw new System.ArgumentException("site look: frame 0 … " + MaxFrame + ", choice 0 … " + MaxChoice);
            }

            Animation = animation;
            Frame = frame;
            Choice = choice;
            IsSet = true;
        }

        /// <summary>False for a state the look does not name (it takes the state below's rule).</summary>
        public bool IsSet { get; }

        /// <summary>What it does with the keyframes.</summary>
        public SiteAnimation Animation { get; }

        /// <summary>The frame it holds or plays to (0 for a loop).</summary>
        public int Frame { get; }

        /// <summary>The binding's choice it shows (the permanent head: 0 the model 147, 1 the model 146).</summary>
        public int Choice { get; }
    }
}
