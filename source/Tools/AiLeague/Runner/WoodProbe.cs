// WoodProbe: read-only tree accounting per tribe. A tree is "felled" when a carrier takes its last unit (WoodTaken then
// SceneryRemoved Depleted in the same tick); credited to the carrier's tribe and activity (fetch-wood = builders,
// gather-wood = ordered trips, build = clearing a plan's footprint). Writes wood.json at the end: per tribe units taken,
// takes, trees felled by activity; every 5 min the trees and their wood in the world.
// Never changes the match.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Populous.Core.Identity;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Behaviours;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Matches;
using Populous.Simulation.Resources;

sealed class WoodProbe
{
    const int Every = 5 * 60 * Populous.Data.Timing.TickRate.DefaultTicksPerSecond;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    readonly Match _match;
    readonly string _dir;
    readonly long[] _taken = new long[TribeId.MaxTribes + 1];
    readonly long[] _takes = new long[TribeId.MaxTribes + 1];
    readonly Dictionary<string, long>[] _felled = new Dictionary<string, long>[TribeId.MaxTribes + 1];
    readonly Dictionary<ulong, (int Tribe, string Act)> _takenNow = new Dictionary<ulong, (int, string)>();
    readonly List<string> _world = new List<string>();

    public WoodProbe(Match match, string dir)
    {
        _match = match;
        _dir = dir;
        for (int t = 0; t <= TribeId.MaxTribes; t++) _felled[t] = new Dictionary<string, long>();
    }

    public void OnTick()
    {
        World w = _match.World;
        var span = _match.Events.Events;
        _takenNow.Clear();
        for (int i = 0; i < span.Length; i++)
        {
            ref readonly SimEvent e = ref span[i];
            if (e.Kind == SimEventKinds.WoodTaken)
            {
                EntityId carrier = WoodEvents.ReadA(in e);
                int tribe = 0;
                string act = "other";
                if (carrier.Kind == EntityKind.Unit && w.Entities.Units.IsAlive(carrier))
                {
                    ref UnitData u = ref w.Entities.Units.Get(carrier);
                    tribe = u.Owner.Raw;
                    act = ActivityKinds.NameOf(u.Activity.Kind);
                    if (u.Activity.Kind == ActivityKinds.Build) act = u.Activity.Step < 16 ? "build-fetch" : "build-clear"; // BuildActivity: steps < 16 = its fetch-wood loop
                }

                _taken[tribe] += WoodEvents.ReadUnits(in e);
                _takes[tribe]++;
                _takenNow[(ulong)e.B] = (tribe, act);
            }
            else if (e.Kind == SimEventKinds.SceneryRemoved && WoodEvents.ReadReason(in e) == SceneryRemoval.Depleted
                && _takenNow.TryGetValue((ulong)e.A, out var by) && IsTree(w, (int)e.C))
            {
                _felled[by.Tribe].TryGetValue(by.Act, out long n);
                _felled[by.Tribe][by.Act] = n + 1;
            }
        }

        if (w.Tick % Every == 0) SampleWorld(w);
    }

    static bool IsTree(World w, int definition)
    {
        return definition >= 0 && (w.Definitions.Scenery(DefinitionIndex.FromInt(definition)).Roles & SceneryRoles.Tree) != 0;
    }

    void SampleWorld(World w)
    {
        var scenery = w.Entities.Scenery;
        int trees = 0;
        long wood = 0;
        for (int slot = 0; slot < scenery.HighWater; slot++)
        {
            if (!scenery.IsAliveSlot(slot)) continue;
            ref SceneryData item = ref scenery.AtSlot(slot);
            if ((w.Definitions.Scenery(item.Definition).Roles & SceneryRoles.Tree) == 0) continue;
            trees++;
            wood += item.Wood;
        }

        _world.Add(string.Format(Inv, "{{\"tick\":{0},\"trees\":{1},\"wood\":{2}}}", w.Tick, trees, wood));
    }

    public void Finish()
    {
        SampleWorld(_match.World);
        var sb = new StringBuilder();
        sb.Append("{\"tribes\":{");
        bool first = true;
        for (int t = 0; t <= TribeId.MaxTribes; t++)
        {
            if (_taken[t] == 0 && _felled[t].Count == 0) continue;
            if (!first) sb.Append(',');
            first = false;
            sb.AppendFormat(Inv, "\"{0}\":{{\"taken\":{1},\"takes\":{2},\"felled\":{{", t, _taken[t], _takes[t]);
            bool f = true;
            foreach (var kv in _felled[t])
            {
                if (!f) sb.Append(',');
                f = false;
                sb.AppendFormat(Inv, "\"{0}\":{1}", kv.Key, kv.Value);
            }

            sb.Append("}}");
        }

        sb.Append("},\"world\":[").Append(string.Join(",", _world)).Append("]}");
        File.WriteAllText(Path.Combine(_dir, "wood.json"), sb.ToString());
    }
}
