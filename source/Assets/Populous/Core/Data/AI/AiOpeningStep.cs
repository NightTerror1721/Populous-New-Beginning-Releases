using System;
using System.Collections.Generic;

namespace Populous.Data.AI
{
    /// <summary>
    /// One step of an opening (plan F15.6b): its <see cref="Settings"/> hold until every milestone in <c>until</c> is met
    /// (finished huts, finished training buildings, soldiers, people; 0 = no condition), then the next step runs.
    /// </summary>
    public sealed class AiOpeningStep
    {
        /// <summary>A step.</summary>
        public AiOpeningStep(int huts, int trainingBuildings, int soldiers, int people, IReadOnlyList<AiOpeningSetting> settings)
        {
            Huts = Math.Max(0, huts);
            TrainingBuildings = Math.Max(0, trainingBuildings);
            Soldiers = Math.Max(0, soldiers);
            People = Math.Max(0, people);
            Settings = settings ?? Array.Empty<AiOpeningSetting>();
        }

        /// <summary>Finished huts needed.</summary>
        public int Huts { get; }

        /// <summary>Finished training buildings needed.</summary>
        public int TrainingBuildings { get; }

        /// <summary>Soldiers (people who are not braves or the shaman) needed.</summary>
        public int Soldiers { get; }

        /// <summary>People needed.</summary>
        public int People { get; }

        /// <summary>Parameters set while the step runs.</summary>
        public IReadOnlyList<AiOpeningSetting> Settings { get; }
    }
}
