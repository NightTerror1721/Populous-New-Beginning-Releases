using UnityEngine;

namespace Populous.Presentation.WorldView
{
    /// <summary>The stage of the World View (<see cref="WorldViewTransition"/>).</summary>
    public enum WorldViewPhase
    {
        /// <summary>Not shown: the 3D view.</summary>
        Off = 0,

        /// <summary>The 3D camera pulls out to the top-down, north-up view.</summary>
        PullOut,

        /// <summary>The flat globe fades in over the top-down 3D view (same picture).</summary>
        SwapIn,

        /// <summary>The flat map bends into the sphere.</summary>
        Bend,

        /// <summary>Atmosphere, stars and markers fade in.</summary>
        FadeIn,

        /// <summary>The globe: input on.</summary>
        Globe,

        /// <summary>A right click: the globe turns the short way to the cell; the bend relaxes over the second half.</summary>
        TurnTo,

        /// <summary>Return: the bend relaxes where the globe is.</summary>
        Unbend,

        /// <summary>The flat globe fades out over the top-down 3D view.</summary>
        SwapOut,

        /// <summary>The 3D camera dives back to the saved view.</summary>
        Dive,
    }
}
