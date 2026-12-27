using System;
using System.Collections.Generic;
using Populous.Audio.Director;
using Populous.Core.Identity;
using Populous.Data.Audio;
using Populous.Data.Definitions;
using Populous.Simulation;
using Populous.Simulation.Entities;
using Populous.Simulation.Events;
using Populous.Simulation.Spells;

namespace Populous.Audio.Routing
{
    /// <summary>
    /// Simulation events → sounds by the rules of <c>Content/Audio/routes.json</c> (plan F14.5, D3): the player's selection and
    /// order voices, the shaman's spell voice, the charge yells and plain "event → sound at its entity" rules. Sounds of the
    /// simulation's own cues go through the cue recipes instead. No allocation per event once bound.
    /// </summary>
    public sealed class SoundEventRouter : ISimEventListener
    {
        /// <summary>Selection voices.</summary>
        public const string SelectionVoicesRule = "selection-voices";

        /// <summary>Order voices.</summary>
        public const string OrderVoicesRule = "order-voices";

        /// <summary>The shaman's spell voice, <c>sounds</c> keyed by spell id.</summary>
        public const string SpellVoiceRule = "spell-voice";

        /// <summary>Charge yells (per turn, no event).</summary>
        public const string ChargeYellsRule = "charge-yells";

        /// <summary>Every rule this router knows.</summary>
        public static readonly string[] Rules = { SoundRoute.PlayRule, SelectionVoicesRule, OrderVoicesRule, SpellVoiceRule, ChargeYellsRule };

        private static readonly string[] CountKeys = { "1", "2", "3", "4" };

        private readonly ISoundRequests _output;
        private readonly Compiled[] _routes;
        private readonly HashSet<EntityId> _selected = new HashSet<EntityId>();
        private readonly Action<EntityId, int> _yell;
        private IWorldView _world;
        private long _turn = -1;
        private int _yellRoute = -1;
        private bool _selectionDirty;

        /// <summary>A router playing <paramref name="routes"/> through <paramref name="output"/>; unknown sounds or rules go to <paramref name="warn"/>.</summary>
        public SoundEventRouter(SoundRouteSet routes, SoundCatalog catalog, ISoundRequests output, Action<string> warn = null)
        {
            if (routes == null)
            {
                throw new ArgumentNullException(nameof(routes));
            }

            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            _output = output ?? throw new ArgumentNullException(nameof(output));
            // Every named kind (they are all below 1000 today; NameOf is the only registry of names).
            var kinds = new Dictionary<string, int>(StringComparer.Ordinal);
            for (ushort k = 0; k < 4000; k++)
            {
                string name = SimEventKinds.NameOf(new SimEventKind(k));
                if (!name.StartsWith("event.", StringComparison.Ordinal) && !kinds.ContainsKey(name))
                {
                    kinds.Add(name, k);
                }
            }

            var compiled = new List<Compiled>(routes.Routes.Count);
            foreach (SoundRoute route in routes.Routes)
            {
                if (Array.IndexOf(Rules, route.Rule) < 0)
                {
                    warn?.Invoke("routes.json: unknown rule \"" + route.Rule + "\"");
                    continue;
                }

                int kind = -1;
                if (route.Event != null && !kinds.TryGetValue(route.Event, out kind))
                {
                    warn?.Invoke("routes.json: unknown event \"" + route.Event + "\"");
                    continue;
                }

                var c = new Compiled
                {
                    Route = route,
                    Kind = kind,
                    Field = route.At == "none" ? -1 : route.At[0] - 'a',
                    Sound = Find(catalog, route.Sound, warn),
                    Sounds = new Dictionary<string, SoundId>(StringComparer.Ordinal),
                };
                foreach (KeyValuePair<string, string> pair in route.Sounds)
                {
                    SoundId id = Find(catalog, pair.Value, warn);
                    if (id.Value >= 0)
                    {
                        c.Sounds[pair.Key] = id;
                    }
                }

                if (route.Rule == ChargeYellsRule)
                {
                    c.Yells = new ChargeYells(route.NumberOf("near", 0x600), route.NumberOf("far", 0xa00), route.NumberOf("groups", 8),
                        route.NumberOf("everyTurns", 4), route.NumberOf("cooldownTurns", 16));
                    _yellRoute = compiled.Count;
                }

                compiled.Add(c);
            }

            _routes = compiled.ToArray();
            _yell = Yell;
        }

        /// <summary>The local viewer's tribe: only its own commands speak.</summary>
        public TribeId Viewer { get; set; }

        /// <summary>Rules in use (for tests and the console).</summary>
        public int Count => _routes.Length;

        /// <summary>Reads <paramref name="world"/> from now on (a new match; null = none).</summary>
        public void Bind(IWorldView world)
        {
            _world = world;
            _turn = -1;
            _selected.Clear();
            _selectionDirty = false;
            for (int i = 0; i < _routes.Length; i++)
            {
                ref Compiled c = ref _routes[i];
                c.Yells?.Reset();
                c.BuildingMask = null;
                c.BySpell = null;
                if (world == null)
                {
                    continue;
                }

                if (c.Route.Buildings != null)
                {
                    c.BuildingMask = new bool[world.Definitions.BuildingCount];
                    foreach (string id in c.Route.Buildings)
                    {
                        if (world.Definitions.TryFindBuilding(id, out DefinitionIndex index))
                        {
                            c.BuildingMask[index.Value] = true;
                        }
                    }
                }

                if (c.Route.Rule == SpellVoiceRule)
                {
                    IReadOnlyList<string> spells = world.Definitions.Content.SpellIds;
                    c.BySpell = new SoundId[spells.Count];
                    for (int s = 0; s < spells.Count; s++)
                    {
                        c.BySpell[s] = c.Sounds.TryGetValue(spells[s], out SoundId id) ? id : SoundId.None;
                    }
                }
            }
        }

        /// <inheritdoc />
        public void OnEvents(ReadOnlySpan<SimEvent> events)
        {
            if (_world == null)
            {
                return;
            }

            foreach (SimEvent e in events)
            {
                for (int i = 0; i < _routes.Length; i++)
                {
                    if (_routes[i].Kind == e.Kind.Value)
                    {
                        Route(ref _routes[i], in e);
                    }
                }
            }

            if (_selectionDirty)
            {
                _selectionDirty = false;
                SelectionVoices();
            }

            long turn = _world.Tick / Math.Max(1, _world.Definitions.Converter.TicksPerUnit);
            if (turn != _turn)
            {
                _turn = turn;
                if (_yellRoute >= 0)
                {
                    _routes[_yellRoute].Yells.Turn(_world, turn, _yell);
                }
            }
        }

        private void Route(ref Compiled c, in SimEvent e)
        {
            if (c.Route.ViewerOnly && TribeId.FromRaw((int)e.A) != Viewer)
            {
                return;
            }

            switch (c.Route.Rule)
            {
                case SoundRoute.PlayRule:
                    Play(ref c, in e);
                    return;
                case SelectionVoicesRule:
                    _selectionDirty = true; // once a frame, after every change
                    return;
                case OrderVoicesRule:
                    OrderVoices(ref c);
                    return;
                case SpellVoiceRule:
                    SpellVoice(ref c, in e);
                    return;
            }
        }

        private void Play(ref Compiled c, in SimEvent e)
        {
            if (c.Sound.Value < 0)
            {
                return;
            }

            if (c.Field < 0)
            {
                _output.Play(SoundRequest.FixedSound(c.Sound));
                return;
            }

            long raw = c.Field == 0 ? e.A : c.Field == 1 ? e.B : c.Field == 2 ? e.C : e.D;
            if (!EntityId.TryFromRaw((ulong)raw, out EntityId source) || !TryOwner(source, out TribeId owner, out int building))
            {
                return;
            }

            if (c.BuildingMask != null && ((uint)building >= (uint)c.BuildingMask.Length || !c.BuildingMask[building]))
            {
                return;
            }

            _output.Play(new SoundRequest(c.Sound, source, sourceTribe: owner));
        }

        // more → one voice per kind present over the whole selection (spies, preachers by 1 / 2 / 3 / 4+, the shaman, the
        // others), at the first newcomer.
        private void SelectionVoices()
        {
            int route = -1;
            for (int i = 0; i < _routes.Length && route < 0; i++)
            {
                route = _routes[i].Route.Rule == SelectionVoicesRule ? i : -1;
            }

            if (route < 0)
            {
                return;
            }

            var buckets = new VoiceBuckets();
            int joined = 0;
            EntityId first = EntityId.None;
            UnitRole firstRole = UnitRole.Brave;
            foreach (EntityId unit in _world.Selection.Selected(Viewer))
            {
                UnitRole role = RoleOf(unit);
                buckets.Add(role);
                if (!_selected.Contains(unit))
                {
                    joined++;
                    if (first == EntityId.None)
                    {
                        first = unit;
                        firstRole = role;
                    }
                }
            }

            _selected.Clear();
            foreach (EntityId unit in _world.Selection.Selected(Viewer))
            {
                _selected.Add(unit);
            }

            if (joined == 0)
            {
                return;
            }

            ref Compiled c = ref _routes[route];
            if (joined == 1)
            {
                Say(ref c, VoiceBuckets.SingleKey(firstRole), first);
                return;
            }

            Say(ref c, Keyed("spy", buckets.Spies), first);
            Say(ref c, Keyed("preacher", buckets.Preachers), first);
            if (buckets.Shaman)
            {
                Say(ref c, "shaman", first);
            }

            Say(ref c, Keyed("other", buckets.Others), first);
        }

        // The ordered people are the selection.
        private void OrderVoices(ref Compiled c)
        {
            var buckets = new VoiceBuckets();
            EntityId first = EntityId.None;
            EntityId shaman = EntityId.None;
            foreach (EntityId unit in _world.Selection.Selected(Viewer))
            {
                UnitRole role = RoleOf(unit);
                buckets.Add(role);
                if (role == UnitRole.Shaman)
                {
                    shaman = unit;
                }
                else if (first == EntityId.None)
                {
                    first = unit;
                }
            }

            if (shaman != EntityId.None && c.Sounds.TryGetValue("affirm", out SoundId affirm))
            {
                _output.Play(new SoundRequest(affirm, shaman, flags: SoundRequestFlags.OwnShaman, sourceTribe: Viewer));
            }

            Say(ref c, Keyed("other", buckets.Others), first);
            Say(ref c, Keyed("spy", buckets.Spies), first);
            Say(ref c, Keyed("preacher", buckets.Preachers), first);
        }

        // 0x74 + spell from the tribe's shaman (the sound's other clips for another tribe's), fixed with no shaman.
        private void SpellVoice(ref Compiled c, in SimEvent e)
        {
            int spell = (int)e.B;
            if (c.BySpell == null || (uint)spell >= (uint)c.BySpell.Length || c.BySpell[spell].Value < 0)
            {
                return;
            }

            TribeId tribe = TribeId.FromRaw((int)e.A);
            if (EntityId.TryFromRaw((ulong)e.C, out EntityId shaman) && _world.Entities.Units.TryRead(shaman, out _))
            {
                SoundRequestFlags flags = tribe == Viewer ? SoundRequestFlags.OwnShaman : SoundRequestFlags.None;
                _output.Play(new SoundRequest(c.BySpell[spell], shaman, flags: flags, sourceTribe: tribe));
                return;
            }

            _output.Play(new SoundRequest(c.BySpell[spell], flags: SoundRequestFlags.Fixed, sourceTribe: tribe));
        }

        private void Yell(EntityId first, int size)
        {
            ref Compiled c = ref _routes[_yellRoute];
            TryOwner(first, out TribeId owner, out _);
            if (c.Sounds.TryGetValue(CountKeys[Math.Min(size, 4) - 1], out SoundId id))
            {
                _output.Play(new SoundRequest(id, first, sourceTribe: owner));
            }
        }

        private void Say(ref Compiled c, string key, EntityId at)
        {
            if (key != null && at != EntityId.None && c.Sounds.TryGetValue(key, out SoundId id))
            {
                _output.Play(new SoundRequest(id, at, sourceTribe: Viewer));
            }
        }

        // "spy" + 1 … 4 (4 = four or more), without allocating: the keys are interned once.
        private static string Keyed(string kind, int count)
        {
            string n = VoiceBuckets.CountKey(count);
            if (n == null)
            {
                return null;
            }

            switch (kind)
            {
                case "spy":
                    return n == "1" ? "spy1" : n == "2" ? "spy2" : n == "3" ? "spy3" : "spy4";
                case "preacher":
                    return n == "1" ? "preacher1" : n == "2" ? "preacher2" : n == "3" ? "preacher3" : "preacher4";
                default:
                    return n == "1" ? "other1" : n == "2" ? "other2" : n == "3" ? "other3" : "other4";
            }
        }

        private UnitRole RoleOf(EntityId unit) =>
            _world.Entities.Units.TryRead(unit, out int slot) ? _world.Definitions.Unit(_world.Entities.Units.Read(slot).Definition).Role : UnitRole.Brave;

        private bool TryOwner(EntityId id, out TribeId owner, out int building)
        {
            IEntityView entities = _world.Entities;
            building = -1;
            if (entities.Units.TryRead(id, out int slot))
            {
                owner = entities.Units.Read(slot).Owner;
                return true;
            }

            if (entities.Buildings.TryRead(id, out slot))
            {
                owner = entities.Buildings.Read(slot).Owner;
                building = entities.Buildings.Read(slot).Definition.Value;
                return true;
            }

            if (entities.Vehicles.TryRead(id, out slot))
            {
                owner = entities.Vehicles.Read(slot).Owner;
                return true;
            }

            owner = TribeId.Neutral;
            return entities.IsAlive(id);
        }

        private static SoundId Find(SoundCatalog catalog, string name, Action<string> warn)
        {
            if (name == null)
            {
                return SoundId.None;
            }

            if (catalog.TryGet(name, out SoundId id))
            {
                return id;
            }

            warn?.Invoke("routes.json: unknown sound \"" + name + "\"");
            return SoundId.None;
        }

        private struct Compiled
        {
            public SoundRoute Route;
            public int Kind;
            public int Field;
            public SoundId Sound;
            public Dictionary<string, SoundId> Sounds;
            public bool[] BuildingMask;
            public SoundId[] BySpell;
            public ChargeYells Yells;
        }
    }
}
