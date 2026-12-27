namespace Populous.Presentation.Effects
{
    /// <summary>Kind of a visual in a cue recipe.</summary>
    public enum EffectVisualKind : byte
    {
        /// <summary>An imported sprite strip on a camera-facing quad.</summary>
        Sprite = 0,

        /// <summary>Particles (the Enhanced style).</summary>
        Particles = 1,

        /// <summary>A model.</summary>
        Model = 2,

        /// <summary>A decal on the ground.</summary>
        Decal = 3,

        /// <summary>A terrain look on cells.</summary>
        TerrainOverlay = 4,

        /// <summary>A light.</summary>
        Light = 5,

        /// <summary>A camera shake.</summary>
        Shake = 6,

        /// <summary>Sprites orbiting the cue point in rings, flying off when the centre lands (the meteor).</summary>
        Orbit = 7,

        /// <summary>A ring of sprites turning round the cue point, each leaving a trail of moving sprites (the
        /// firecloud).</summary>
        Ring = 8,

        /// <summary>A stacked column of shrinking sprites wobbling every turn (the whirlwind's 16 elements).</summary>
        Column = 9,

        /// <summary>A zigzag bolt of white lines from the height down to the cue point, redrawn every turn
        /// (lightning).</summary>
        Bolt = 10,

        /// <summary>Insects: clusters of small dots around the cue point (insect plague flies; entry 0x11).</summary>
        Swarm = 11,

        /// <summary>
        /// A shot's tail (flight cues only): <see cref="EffectVisual.Count"/> frozen sprites, sprite k on frame k of the strip,
        /// (k + 1) · <see cref="EffectVisual.Spacing"/> units back along the flight (the fireball's four 0x464 … 0x467).
        /// </summary>
        Tail = 12,

        /// <summary>
        /// A shot's smoke (flight cues only): each turn <see cref="EffectVisual.Count"/> puffs of the
        /// <see cref="EffectVisual.Emit"/> cue (i + 1) · <see cref="EffectVisual.Spacing"/> back along the flight,
        /// ±<see cref="EffectVisual.Jitter"/>.
        /// </summary>
        Puffs = 13,

        /// <summary>
        /// A blast's jolt: the buildings and trees (and fires) in the cue's rings (its param, rings 0 … param) bend away from
        /// the cue point's cell centre for three drawn frames; <see cref="EffectVisual.Strength"/> = the push at full height
        /// (20 half units), <see cref="EffectVisual.Radius"/> = its reach (1,024 half units).
        /// </summary>
        Jolt = 14,

        /// <summary>
        /// A look on each valid cell of a square round its effect (the swamp): while the effect lives, every frame the strip
        /// <see cref="EffectVisual.Asset"/> (frame (clock + i) % frames, <see cref="EffectVisual.Height"/> above the ground) on
        /// the centre of each valid cell i of the square of <see cref="EffectVisual.Cells"/> and, with a chance of
        /// <see cref="EffectVisual.DecorChance"/> in <see cref="EffectVisual.DecorOutOf"/> from a draw random seeded with the
        /// cue's param every frame, a decor sprite (<see cref="EffectVisual.Variants"/>[the effect's index % count]) at ground
        /// height there. A cell holds it unless open sea, lava or scorched at <see cref="EffectVisual.ScorchedFrom"/> or more.
        /// </summary>
        CellDecor = 15,
    }
}
