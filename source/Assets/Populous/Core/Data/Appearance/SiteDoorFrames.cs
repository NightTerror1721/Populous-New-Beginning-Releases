namespace Populous.Data.Appearance
{
    /// <summary>
    /// The door of a vault's look (presentation only): the keyframe of its model shown shut, open and closed for good, and the
    /// frames a change takes (the original morphs between two models over 40 frames, at 30 a second of game time: Krampus's 1.5
    /// captures).
    /// </summary>
    public readonly struct SiteDoorFrames
    {
        /// <summary>Highest keyframe a door may name.</summary>
        public const int MaxKeyframe = 63;

        /// <summary>Most frames a change may take.</summary>
        public const int MaxFrames = 4095;

        /// <summary>A door; <paramref name="fps"/> frames a second of game time, 0 for one a game turn.</summary>
        /// <exception cref="System.ArgumentException">A keyframe, a frame count or a rate out of range.</exception>
        public SiteDoorFrames(int shut, int open, int closed, int frames, int fps = 0)
        {
            if (shut < 0 || open < 0 || closed < 0 || shut > MaxKeyframe || open > MaxKeyframe || closed > MaxKeyframe || frames < 1 || frames > MaxFrames
                || fps < 0 || fps > SiteLookDefinition.MaxFps)
            {
                throw new System.ArgumentException("site door: keyframes 0 … " + MaxKeyframe + ", frames 1 … " + MaxFrames + ", fps 0 … " + SiteLookDefinition.MaxFps);
            }

            Fps = fps;

            Shut = shut;
            Open = open;
            Closed = closed;
            Frames = frames;
        }

        /// <summary>False when the look has no door.</summary>
        public bool IsSet => Frames > 0;

        /// <summary>Keyframe shown shut (the vault: 1, model 154).</summary>
        public int Shut { get; }

        /// <summary>Keyframe shown open (0, model 153).</summary>
        public int Open { get; }

        /// <summary>Keyframe shown closed for good (2, model 155).</summary>
        public int Closed { get; }

        /// <summary>Frames a change takes (40).</summary>
        public int Frames { get; }

        /// <summary>Frames a second of game time the change runs at (the vault: 30); 0 = one a game turn.</summary>
        public int Fps { get; }
    }
}
