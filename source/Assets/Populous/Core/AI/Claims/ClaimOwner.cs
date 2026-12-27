using System;
using Populous.AI.Tasks;

namespace Populous.AI.Claims
{
    /// <summary>
    /// Who owns a unit of the tribe: nobody, a task, a defence post, or a Lua script (AI design, module "allocator"). Raw
    /// value: 0 = none, a task id (its generation is at most <see cref="AiTaskId.MaxGeneration"/>, so bit 31 is clear),
    /// <see cref="ScriptBit"/> | <see cref="PostBit"/> | post id, or <see cref="ScriptBit"/> | script id (below 2^30).
    /// </summary>
    public readonly struct ClaimOwner : IEquatable<ClaimOwner>
    {
        /// <summary>Marks a script owner.</summary>
        public const uint ScriptBit = 0x8000_0000;

        /// <summary>With <see cref="ScriptBit"/>, marks a defence post owner.</summary>
        public const uint PostBit = 0x4000_0000;

        private const uint KindBits = ScriptBit | PostBit;

        private ClaimOwner(uint value) => Value = value;

        /// <summary>Raw value.</summary>
        public uint Value { get; }

        /// <summary>Free.</summary>
        public static ClaimOwner None => default;

        /// <summary>True when free.</summary>
        public bool IsNone => Value == 0;

        /// <summary>True for a script owner.</summary>
        public bool IsScript => (Value & KindBits) == ScriptBit;

        /// <summary>True for a defence post owner.</summary>
        public bool IsPost => (Value & KindBits) == KindBits;

        /// <summary>The post id, when a defence post owns it (0 otherwise).</summary>
        public int Post => IsPost ? (int)(Value & ~KindBits) : 0;

        /// <summary>The task, when a task owns it.</summary>
        public AiTaskId Task => (Value & ScriptBit) != 0 ? AiTaskId.None : new AiTaskId(Value);

        /// <summary>The owner value of a task.</summary>
        public static ClaimOwner ForTask(AiTaskId task) => new ClaimOwner(task.Value);

        /// <summary>The owner value of a script (id 1 … 2^30 − 1).</summary>
        public static ClaimOwner ForScript(int scriptId)
        {
            if (scriptId <= 0 || scriptId >= (int)PostBit)
            {
                throw new ArgumentOutOfRangeException(nameof(scriptId), scriptId, "script ids are 1 … 2^30 - 1");
            }

            return new ClaimOwner(ScriptBit | (uint)scriptId);
        }

        /// <summary>The owner value of a defence post (<see cref="Operations.DefencePost.Id"/>, 1 … 65535).</summary>
        public static ClaimOwner ForPost(int postId)
        {
            if (postId <= 0 || postId > ushort.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(postId), postId, "post ids are 1 … 65535");
            }

            return new ClaimOwner(KindBits | (uint)postId);
        }

        /// <summary>From a raw value (hash, save).</summary>
        public static ClaimOwner FromRaw(uint value) => new ClaimOwner(value);

        /// <inheritdoc />
        public bool Equals(ClaimOwner other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is ClaimOwner other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (int)Value;

        /// <summary>Equality.</summary>
        public static bool operator ==(ClaimOwner a, ClaimOwner b) => a.Value == b.Value;

        /// <summary>Inequality.</summary>
        public static bool operator !=(ClaimOwner a, ClaimOwner b) => a.Value != b.Value;

        /// <inheritdoc />
        public override string ToString() => IsNone ? "free" : IsPost ? "post " + Post : IsScript ? "script " + (Value & ~ScriptBit) : Task.ToString();
    }
}
