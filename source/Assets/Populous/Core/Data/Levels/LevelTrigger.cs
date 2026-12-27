using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Core.Spatial;
using Populous.Data.Pieces;
using Populous.Data.Scripts;

namespace Populous.Data.Levels
{
    /// <summary>
    /// A level trigger (plan F10.6, D22): a place (cell and radius), conditions made of condition pieces combined by
    /// <see cref="Mode"/>, gates, and actions made of action pieces (<c>spawn-linked</c>, <c>activate-trigger</c>,
    /// <c>give-rewards</c>, any other action). Progress is kept per tribe; the first tribe to meet the conditions fires it.
    /// <see cref="Links"/> are the level elements its link actions use (effect templates, other triggers).
    /// </summary>
    public sealed class LevelTrigger : IEquatable<LevelTrigger>
    {
        private readonly PieceUse[] _conditions;
        private readonly PieceUse[] _actions;
        private readonly LevelElementRef[] _links;

        /// <summary>A trigger.</summary>
        /// <exception cref="ArgumentException">A negative radius or a null entry.</exception>
        public LevelTrigger(WorldCoord position, TribeId owner, int cellRadius, ConditionMode mode, IReadOnlyList<PieceUse> conditions,
            TriggerGates gates, IReadOnlyList<PieceUse> actions, IReadOnlyList<LevelElementRef> links, LinkOwner linkOwner = LinkOwner.Template,
            ScriptRef script = default, int site = -1)
        {
            if (site < -1)
            {
                throw new ArgumentException("a trigger's site is a placement index or −1", nameof(site));
            }

            Site = site;
            if (cellRadius < 0 || cellRadius > 255)
            {
                throw new ArgumentException("a trigger's cell radius is 0 … 255", nameof(cellRadius));
            }

            Position = position;
            Owner = owner;
            CellRadius = cellRadius;
            Mode = mode;
            Gates = gates;
            LinkOwner = linkOwner;
            Script = script;
            _conditions = Copy(conditions, "condition");
            _actions = Copy(actions, "action");
            _links = new LevelElementRef[links?.Count ?? 0];
            for (int i = 0; i < _links.Length; i++)
            {
                _links[i] = links[i];
            }
        }

        /// <summary>Where it watches.</summary>
        public WorldCoord Position { get; }

        /// <summary>Owner (the tribe of its templates).</summary>
        public TribeId Owner { get; }

        /// <summary>Cells around its cell that count ((2r + 1)² cells).</summary>
        public int CellRadius { get; }

        /// <summary>How the conditions combine.</summary>
        public ConditionMode Mode { get; }

        /// <summary>Condition pieces.</summary>
        public IReadOnlyList<PieceUse> Conditions => _conditions;

        /// <summary>Gates.</summary>
        public TriggerGates Gates { get; }

        /// <summary>Action pieces, run in order when it fires.</summary>
        public IReadOnlyList<PieceUse> Actions => _actions;

        /// <summary>Level elements its link actions use.</summary>
        public IReadOnlyList<LevelElementRef> Links => _links;

        /// <summary>Owner of what it spawns from templates.</summary>
        public LinkOwner LinkOwner { get; }

        /// <summary>
        /// The placement of its worship site (plan F12.5, D1: the site and its trigger are one element), or −1 (then the site
        /// on its cell or nearest in its area, if any).
        /// </summary>
        public int Site { get; }

        /// <summary>Script run when it fires, or none.</summary>
        public ScriptRef Script { get; }

        /// <inheritdoc />
        public bool Equals(LevelTrigger other)
        {
            if (other == null || Position != other.Position || Owner != other.Owner || CellRadius != other.CellRadius || Mode != other.Mode
                || !Gates.Equals(other.Gates) || LinkOwner != other.LinkOwner || Script != other.Script || Site != other.Site
                || _conditions.Length != other._conditions.Length || _actions.Length != other._actions.Length || _links.Length != other._links.Length)
            {
                return false;
            }

            for (int i = 0; i < _conditions.Length; i++)
            {
                if (!_conditions[i].Equals(other._conditions[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < _actions.Length; i++)
            {
                if (!_actions[i].Equals(other._actions[i]))
                {
                    return false;
                }
            }

            for (int i = 0; i < _links.Length; i++)
            {
                if (!_links[i].Equals(other._links[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => Equals(obj as LevelTrigger);

        /// <inheritdoc />
        public override int GetHashCode() => Position.GetHashCode() ^ _conditions.Length;

        private static PieceUse[] Copy(IReadOnlyList<PieceUse> uses, string what)
        {
            var copy = new PieceUse[uses?.Count ?? 0];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = uses[i] ?? throw new ArgumentException("trigger " + what + " " + i + " is null");
            }

            return copy;
        }
    }
}
