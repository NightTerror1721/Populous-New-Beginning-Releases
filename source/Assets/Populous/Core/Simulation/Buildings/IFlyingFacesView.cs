namespace Populous.Simulation.Buildings
{
    /// <summary>The faces broken off buildings, flying, read only (what presentation sees of <see cref="FlyingFaces"/>).</summary>
    public interface IFlyingFacesView
    {
        /// <summary>Faces flying.</summary>
        int Count { get; }

        /// <summary>Face <paramref name="index"/> (0 … <see cref="Count"/> − 1).</summary>
        ref readonly FlyingFace this[int index] { get; }
    }
}
