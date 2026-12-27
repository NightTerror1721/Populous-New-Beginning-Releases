namespace Populous.Presentation.WorldView
{
    /// <summary>How the World View comes and goes (the option <i>Planet transition</i>).</summary>
    public enum WorldViewStyle
    {
        /// <summary>The camera rises, the map becomes the globe, and back: the original's.</summary>
        Full,

        /// <summary>A crossfade between the two still pictures: nothing moves.</summary>
        Soft,

        /// <summary>At once.</summary>
        None,
    }
}
