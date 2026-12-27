using UnityEngine;

namespace Populous.Presentation.Planet
{
    /// <summary>
    /// The shader side of <see cref="DistanceShadeStyle"/>: globals read by <c>DistanceShade.hlsl</c> (terrain and models),
    /// and the same rules on the CPU.
    /// </summary>
    public static class DistanceShade
    {
        /// <summary>The neutral light level of the original's light values.</summary>
        public const float NeutralLevel = 32f;

        // The 1.5 renderer's light ramp (DistanceShade.hlsl LightColour): below neutral × DarkStep·L/256, above + BrightStep
        // per level over neutral, out of 256.
        private const float DarkStep = 8f;
        private const float BrightStep = 5f;
        private const float ColourRange = 256f;

        /// <summary>The brightest light level (6 bits).</summary>
        public const float MaxLevel = 63f;

        private static readonly int ShadeId = Shader.PropertyToID("_DistanceShade");
        private static readonly int TerrainId = Shader.PropertyToID("_DistanceShadeTerrain");
        private static readonly int FaceLightId = Shader.PropertyToID("_FaceLight");
        private static readonly int SunId = Shader.PropertyToID("_FaceSun");
        private static readonly int SeaId = Shader.PropertyToID("_SeaHighlight");

        /// <summary>Publishes <paramref name="style"/> to every shader (null: neutral faces, no darkening, no highlights).</summary>
        public static void Apply(DistanceShadeStyle style)
        {
            if (style == null)
            {
                Shader.SetGlobalVector(ShadeId, Vector4.zero);
                Shader.SetGlobalVector(TerrainId, Vector4.zero);
                Shader.SetGlobalVector(FaceLightId, new Vector4(NeutralLevel, 0f, 0f, 0f));
                Shader.SetGlobalVector(SeaId, Vector4.zero);
                return;
            }

            Shader.SetGlobalVector(ShadeId, new Vector4(style.StartCells, style.CellsPerLevel, style.MinLevel, 0f));
            Shader.SetGlobalVector(TerrainId, new Vector4(style.Terrain ? 1f : 0f, style.TerrainStartCells, 0f, 0f));
            Shader.SetGlobalVector(FaceLightId, new Vector4(style.FaceAmbient, style.FaceSunIntensity, 0f, 0f));
            Vector3 sun = SunOf(style);
            Shader.SetGlobalVector(SunId, new Vector4(sun.x, sun.y, sun.z, 0f));
            Shader.SetGlobalVector(SeaId, new Vector4(style.SeaStartCells, style.SeaGain, 0f, 0f));
        }

        /// <summary>Light levels lost at <paramref name="depth"/> cells past <paramref name="start"/> (whole levels, 0 when off).</summary>
        public static float LevelsLost(DistanceShadeStyle style, float depth, float start) =>
            style == null || style.CellsPerLevel <= 0f ? 0f : Mathf.Max(0f, Mathf.Floor((depth - start) / style.CellsPerLevel));

        /// <summary>Light level <paramref name="level"/> of a model face at <paramref name="depth"/> cells.</summary>
        public static float Shade(DistanceShadeStyle style, float level, float depth) =>
            style == null ? level : Lose(style, level, LevelsLost(style, depth, style.StartCells));

        /// <summary>Light level <paramref name="level"/> of the land at <paramref name="depth"/> cells.</summary>
        public static float ShadeTerrain(DistanceShadeStyle style, float level, float depth) =>
            style == null || !style.Terrain ? level : Lose(style, level, LevelsLost(style, depth, style.TerrainStartCells));

        /// <summary>
        /// The light level of a model face with unit normal <paramref name="normal"/> (the original's object light table:
        /// ambient + intensity · max(0, n · sun)).
        /// </summary>
        public static float FaceLight(DistanceShadeStyle style, Vector3 normal) =>
            style.FaceAmbient + (style.FaceSunIntensity * Mathf.Max(0f, Vector3.Dot(normal, SunOf(style))));

        /// <summary>
        /// The colour of light level <paramref name="level"/> (the 1.5's renderer): below neutral the texture times 8·L/256;
        /// from neutral up the texture plus white min((L − 32)·5, 256)/256.
        /// </summary>
        public static Color Light(Color texel, float level)
        {
            if (level < NeutralLevel)
            {
                float k = DarkStep * level / ColourRange;
                return new Color(texel.r * k, texel.g * k, texel.b * k, texel.a);
            }

            float add = Mathf.Min((level - NeutralLevel) * BrightStep, ColourRange) / ColourRange;
            return new Color(Mathf.Min(1f, texel.r + add), Mathf.Min(1f, texel.g + add), Mathf.Min(1f, texel.b + add), texel.a);
        }

        /// <summary>
        /// A sea crest's light level at <paramref name="depth"/> cells: the brightening above neutral scaled by gain · d²
        /// past the start; troughs and nearer points keep theirs.
        /// </summary>
        public static float SeaCrest(DistanceShadeStyle style, float level, float depth)
        {
            float d = style == null ? 0f : depth - style.SeaStartCells;
            if (style == null || style.SeaGain <= 0f || level <= NeutralLevel || d <= 0f)
            {
                return level;
            }

            return Mathf.Clamp(((level - NeutralLevel) * d * d * style.SeaGain) + NeutralLevel, 0f, MaxLevel);
        }

        private static Vector3 SunOf(DistanceShadeStyle style) =>
            style.SunDirection.sqrMagnitude > 0f ? style.SunDirection.normalized : Vector3.up;

        private static float Lose(DistanceShadeStyle style, float level, float lost) =>
            lost <= 0f ? level : Mathf.Max(style.MinLevel, level - lost);
    }
}
