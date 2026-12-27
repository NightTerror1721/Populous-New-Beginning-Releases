namespace Populous.Presentation.Effects.Sprites
{
    /// <summary>How a playing sprite moves each game turn.</summary>
    internal enum EffectSpriteMotion : byte
    {
        /// <summary>Stands on its cue point (or the unit or effect it follows).</summary>
        Still = 0,

        /// <summary>Thrust from the cue point, pulled by gravity when the visual says so (a burst).</summary>
        Thrust = 1,

        /// <summary>Round a falling centre, flying off when it lands (the meteor).</summary>
        Orbit = 2,

        /// <summary>Turning round the cue point, leaving a trail (the firecloud).</summary>
        Ring = 3,
    }
}
