using UnityEngine;

namespace Populous.Presentation.Terrain
{
    /// <summary>
    /// How the hardware renderer turns a vertex light value L into colour: the texture is multiplied by a diffuse grey and a
    /// specular grey is added. CPU twin of the terrain shader's <c>DiffuseSpecular</c> and <c>WorldColour</c>, for tests and
    /// tools. D3D9 does this on gamma-encoded 8-bit values (no sRGB reads or writes), so in our linear project the shader
    /// converts the texel to sRGB, lights it and converts it back (<see cref="ApplyLinear"/>).
    /// </summary>
    public static class HardwareLight
    {
        /// <summary>
        /// Diffuse (x) and specular (y) greys, 0 … 1, for <paramref name="light"/>: below 32 a diffuse of 8·L / 255 and
        /// no specular (the colour darkens to about L / 32); from 32 a white diffuse and min((L − 32)·5, 256) / 256 of
        /// white added.
        /// </summary>
        public static Vector2 DiffuseSpecular(float light) =>
            light < 32f ? new Vector2(8f * Mathf.Max(0f, light) / 255f, 0f) : new Vector2(1f, Mathf.Min((light - 32f) * 5f, 256f) / 256f);

        /// <summary>A gamma-encoded <paramref name="texel"/> lit by <paramref name="light"/>: texel · diffuse + specular, clamped (the 1.5).</summary>
        public static Color ApplyGamma(Color texel, float light)
        {
            Vector2 ds = DiffuseSpecular(light);
            return new Color(Mathf.Clamp01((texel.r * ds.x) + ds.y), Mathf.Clamp01((texel.g * ds.x) + ds.y), Mathf.Clamp01((texel.b * ds.x) + ds.y), texel.a);
        }

        /// <summary>
        /// A linear <paramref name="texel"/> lit by <paramref name="light"/> as the terrain shader does in a linear project:
        /// to sRGB, <see cref="ApplyGamma"/>, back to linear.
        /// </summary>
        public static Color ApplyLinear(Color texel, float light) => ApplyGamma(texel.gamma, light).linear;
    }
}
