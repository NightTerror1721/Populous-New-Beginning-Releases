using System;
using System.Collections.Generic;
using Populous.Core.Spatial;
using Populous.Simulation.Terrain;

namespace Populous.Presentation.Effects
{
    /// <summary>A terrain light of an effect: where it is, its strength and its flicker.</summary>
    public readonly struct EffectLight
    {
        /// <summary>A light.</summary>
        public EffectLight(WorldCoord at, int altitude, int strength, int flicker)
        {
            At = at;
            Altitude = altitude;
            Strength = strength;
            Flicker = flicker;
        }

        /// <summary>Position.</summary>
        public WorldCoord At { get; }

        /// <summary>Altitude (absolute).</summary>
        public int Altitude { get; }

        /// <summary>Strength (the effects: 4).</summary>
        public int Strength { get; }

        /// <summary>Flicker range (the effects: 4): each turn the boost moves by roll % flicker − flicker / 2.</summary>
        public int Flicker { get; }
    }
}
