using System;
using System.Globalization;
using System.Text;
using Populous.Simulation.Diagnostics;

namespace Populous.App.Diagnostics
{
    /// <summary>
    /// The drawn half of a rendered benchmark (plan F18.1 P0): one CSV row per phase with fps, frame, main and render
    /// thread times, draw and SetPass calls, managed allocations and the effect/people view times per frame (P4) and the model and culling times (P5), the people batch's time and people drawn (P6; empty when
    /// the markers were not recorded). Invariant culture, one header line.
    /// </summary>
    public static class FrameReport
    {
        /// <summary>The header line.</summary>
        public const string Header =
            "level,size,units,tribes,backend,build,width,height,phase,frames,fps_median,frame_median_ms,frame_p95_ms,frame_p99_ms," +
            "frame_max_ms,main_median_ms,render_median_ms,draws_median,draws_max,setpass_median,setpass_max,gc_median_b,gc_max_b," +
            "gc_frames,effects_median_ms,swarms_median_ms,effect_batch_median_ms,people_median_ms," +
            "models_median_ms,culling_median_ms,people_batch_median_ms,people_drawn_median";

        /// <summary>The CSV of <paramref name="samples"/> for <paramref name="scenario"/>, drawn at <paramref name="width"/> × <paramref name="height"/>.</summary>
        public static string ToCsv(StressScenario scenario, FrameSamples samples, string backend, string build, int width, int height)
        {
            if (scenario == null)
            {
                throw new ArgumentNullException(nameof(scenario));
            }

            if (samples == null)
            {
                throw new ArgumentNullException(nameof(samples));
            }

            StressSpec spec = scenario.Spec;
            var csv = new StringBuilder(Header.Length * (StressTimeline.PhaseCount + 1));
            csv.Append(Header).Append('\n');
            for (int p = 0; p < StressTimeline.PhaseCount; p++)
            {
                var phase = (StressPhase)p;
                TimingSummary frame = samples.Summarise(phase, FrameMetric.FrameMicroseconds, out long frameP99);
                TimingSummary main = samples.Summarise(phase, FrameMetric.MainNanoseconds, out _);
                TimingSummary render = samples.Summarise(phase, FrameMetric.RenderNanoseconds, out _);
                TimingSummary draws = samples.Summarise(phase, FrameMetric.DrawCalls, out _);
                TimingSummary setPass = samples.Summarise(phase, FrameMetric.SetPassCalls, out _);
                TimingSummary gc = samples.Summarise(phase, FrameMetric.GcBytes, out _);
                TimingSummary effects = samples.Summarise(phase, FrameMetric.EffectsNanoseconds, out _);
                TimingSummary swarms = samples.Summarise(phase, FrameMetric.SwarmsNanoseconds, out _);
                TimingSummary batch = samples.Summarise(phase, FrameMetric.EffectBatchNanoseconds, out _);
                TimingSummary people = samples.Summarise(phase, FrameMetric.PeopleNanoseconds, out _);
                TimingSummary models = samples.Summarise(phase, FrameMetric.ModelsNanoseconds, out _);
                TimingSummary culling = samples.Summarise(phase, FrameMetric.CullingNanoseconds, out _);
                TimingSummary peopleBatch = samples.Summarise(phase, FrameMetric.PeopleBatchNanoseconds, out _);
                TimingSummary peopleDrawn = samples.Summarise(phase, FrameMetric.PeopleDrawn, out _);
                csv.Append(scenario.Level.Id).Append(',').Append((int)spec.Size).Append(',').Append(spec.Units).Append(',')
                    .Append(spec.Tribes).Append(',').Append(backend).Append(',').Append(build).Append(',').Append(width).Append(',')
                    .Append(height).Append(',').Append(BenchmarkReport.Phase(phase)).Append(',').Append(samples.FramesIn(phase)).Append(',');
                Number(csv, frame.Median == 0 ? 0 : 1_000_000.0 / frame.Median, "0.0").Append(',');
                Number(csv, frame.Median / 1000.0, "0.000").Append(',');
                Number(csv, frame.P95 / 1000.0, "0.000").Append(',');
                Number(csv, frameP99 / 1000.0, "0.000").Append(',');
                Number(csv, frame.Max / 1000.0, "0.000").Append(',');
                Number(csv, main.Median / 1_000_000.0, "0.000").Append(',');
                Number(csv, render.Median / 1_000_000.0, "0.000").Append(',');
                csv.Append(draws.Median).Append(',').Append(draws.Max).Append(',').Append(setPass.Median).Append(',').Append(setPass.Max)
                    .Append(',').Append(gc.Median).Append(',').Append(gc.Max).Append(',').Append(NonZero(samples, phase)).Append(',');
                Optional(csv, effects).Append(',');
                Optional(csv, swarms).Append(',');
                Optional(csv, batch).Append(',');
                Optional(csv, people).Append(',');
                Optional(csv, models).Append(',');
                Optional(csv, culling).Append(',');
                Optional(csv, peopleBatch).Append(',');
                (peopleDrawn.Samples == 0 ? csv : csv.Append(peopleDrawn.Median)).Append('\n');
            }

            return csv.ToString();
        }

        // Frames of the phase that allocated managed memory.
        private static int NonZero(FrameSamples samples, StressPhase phase) => samples.CountAbove(phase, FrameMetric.GcBytes, 0);

        // Milliseconds of a marker timing; empty when the marker was not recorded (release players).
        private static StringBuilder Optional(StringBuilder csv, in TimingSummary summary) =>
            summary.Samples == 0 ? csv : Number(csv, summary.Median / 1_000_000.0, "0.000");

        private static StringBuilder Number(StringBuilder csv, double value, string format) =>
            csv.Append(value.ToString(format, CultureInfo.InvariantCulture));
    }
}
