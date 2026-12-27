using System;
using Populous.AI.Claims;
using Populous.AI.Emit;
using Populous.AI.Influence;
using Populous.AI.Knowledge;
using Populous.AI.MapAnalysis;
using Populous.AI.Operations;
using Populous.AI.Parameters;
using Populous.AI.Tasks;
using Populous.AI.Trace;
using Populous.Core.Identity;
using Populous.Core.Randomness;
using Populous.Simulation;

namespace Populous.AI
{
    /// <summary>What a module or task handler gets for one call: the tribe's AI, the read-only world and the tick.</summary>
    public readonly struct AiContext
    {
        /// <summary>Creates a context.</summary>
        public AiContext(TribeAi ai, IWorldView view, long tick)
        {
            Ai = ai ?? throw new ArgumentNullException(nameof(ai));
            View = view ?? throw new ArgumentNullException(nameof(view));
            Tick = tick;
        }

        /// <summary>The tribe's AI.</summary>
        public TribeAi Ai { get; }

        /// <summary>The world, read only.</summary>
        public IWorldView View { get; }

        /// <summary>Simulation tick.</summary>
        public long Tick { get; }

        /// <summary>The tribe.</summary>
        public TribeId Tribe => Ai.Tribe;

        /// <summary>AI turns this tribe has had.</summary>
        public long Turn => Ai.Turn;

        /// <summary>Parameter values.</summary>
        public AiParameters Parameters => Ai.Parameters;

        /// <summary>Indices of the frame's parameters.</summary>
        public AiFrameParameters Frame => Ai.Frame;

        /// <summary>The tribe's tasks.</summary>
        public AiTaskStore Tasks => Ai.Tasks;

        /// <summary>Who owns which unit.</summary>
        public UnitClaims Claims => Ai.Claims;

        /// <summary>The only way to give orders (task handlers only).</summary>
        public AiOrders Orders => Ai.Orders;

        /// <summary>The tribe's own random stream (from the match seed and the tribe id).</summary>
        public SimRandom Rng => Ai.Rng;

        /// <summary>Decision trace.</summary>
        public AiTrace Trace => Ai.Trace;

        /// <summary>What the tribe knows.</summary>
        public TribeKnowledge Knowledge => Ai.Knowledge;

        /// <summary>What the tribe can do.</summary>
        public CapabilitySet Capabilities => Ai.Capabilities;

        /// <summary>What everything is worth to the tribe.</summary>
        public Valuation Valuation => Ai.Valuation;

        /// <summary>Current threats.</summary>
        public ThreatList Threats => Ai.Threats;

        /// <summary>What the map analysis knows (shared by every AI).</summary>
        public MapFacts Map => Ai.Shared.Map;

        /// <summary>The tribe's approaches and build spots.</summary>
        public TribeMapFacts TribeMap => Ai.MapFacts;

        /// <summary>The shape of the base.</summary>
        public BaseLayout Base => Ai.Base;

        /// <summary>The tribe's own units at this tick (<see cref="TribeAi.Units"/>).</summary>
        public Roster.OwnUnits Units => Ai.Units;

        /// <summary>The wood account.</summary>
        public WoodBudget Wood => Ai.Wood;

        /// <summary>Who is strong where.</summary>
        public InfluenceMap Influence => Ai.Influence;

        /// <summary>Converts AI durations (authored at 48 ticks per second) to the match rate.</summary>
        public AiClock Clock => Ai.Shared.Clock;

        /// <summary>The match's content as the AI reads it.</summary>
        public AiContentIndex Content => Ai.Shared.Content;
    }
}
