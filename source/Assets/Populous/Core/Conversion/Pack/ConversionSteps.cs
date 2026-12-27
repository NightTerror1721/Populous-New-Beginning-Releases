using System.Collections.Generic;
using Populous.Conversion.Pack.Steps;
using Populous.Conversion.Video;

namespace Populous.Conversion.Pack
{
    /// <summary>The steps of a whole pack.</summary>
    public static class ConversionSteps
    {
        /// <summary>One step per family, in the order they run.</summary>
        public static IReadOnlyList<IConversionStep> All() => new IConversionStep[]
        {
            new PeopleStep(), new ModelsStep(), new WorldsStep(), new EffectsStep(), new InterfaceStep(), new FontsStep(), new AudioStep(),
            new LevelsStep(), new TextsStep(), new DroneStep(0), new DroneStep(1), new DroneStep(2), new DroneStep(3), new DroneStep(4),
            new VideoStep(VideoConverter.Logo, 1), new VideoStep(VideoConverter.Intro, 3),
        };
    }
}
