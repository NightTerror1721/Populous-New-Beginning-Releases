namespace Populous.App.Diagnostics
{
    /// <summary>The per-frame metrics of <see cref="FrameSamples"/> (plan F18.1 P0); a missing counter records −1.</summary>
    public enum FrameMetric
    {
        /// <summary>Whole frame, microseconds.</summary>
        FrameMicroseconds = 0,

        /// <summary>Main thread, nanoseconds.</summary>
        MainNanoseconds = 1,

        /// <summary>Render thread, nanoseconds.</summary>
        RenderNanoseconds = 2,

        /// <summary>Draw calls.</summary>
        DrawCalls = 3,

        /// <summary>SetPass calls.</summary>
        SetPassCalls = 4,

        /// <summary>Managed bytes allocated in the frame.</summary>
        GcBytes = 5,

        /// <summary>Effect views (marker <c>Populous.Views.Effects</c>: shapes, sprites, shots and the batch), nanoseconds (plan F18.1 P4).</summary>
        EffectsNanoseconds = 6,

        /// <summary>Insect swarms' dots (marker <c>Populous.Views.Effects.Swarms</c>), nanoseconds.</summary>
        SwarmsNanoseconds = 7,

        /// <summary>The effect batch's sort and mesh fill (marker <c>Populous.Views.Effects.Batch</c>), nanoseconds.</summary>
        EffectBatchNanoseconds = 8,

        /// <summary>People views (marker <c>Populous.Views.People</c>), nanoseconds.</summary>
        PeopleNanoseconds = 9,

        /// <summary>Scenery, building and vehicle views (marker <c>Populous.Views.Models</c>), nanoseconds (plan F18.1 P5).</summary>
        ModelsNanoseconds = 10,

        /// <summary>Culling (marker <c>CullScriptable</c>), nanoseconds.</summary>
        CullingNanoseconds = 11,

        /// <summary>The people batch's grouping and upload (marker <c>Populous.Views.People.Batch</c>), nanoseconds (plan F18.1 P6).</summary>
        PeopleBatchNanoseconds = 12,

        /// <summary>People drawn (added to the people batch) in the frame.</summary>
        PeopleDrawn = 13,
    }
}
