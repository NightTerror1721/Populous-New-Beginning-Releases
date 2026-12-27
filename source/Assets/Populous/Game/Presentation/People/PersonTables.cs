using System;
using System.Collections.Generic;
using Populous.Core.Identity;
using Populous.Data.Appearance;
using Populous.Data.Definitions;
using Populous.Simulation.Definitions;
using Populous.Simulation.Entities;
using Unity.Collections;
using UnityEngine;

namespace Populous.Presentation.People
{
    /// <summary>
    /// The people's looks flattened into native arrays (plan F18.1 P6): what <see cref="PersonFrame"/> reads to pick a person's cell
    /// without managed objects, so a Burst job can run it. Built from the catalog, the match's unit and death definitions and the
    /// batch's texture groups when the match binds; every lookup by name happens here, once.
    /// </summary>
    public sealed class PersonTables : IDisposable
    {
        /// <summary>Owners per look: neutral and the tribes.</summary>
        public const int Owners = TribeId.MaxTribes + 1;

        private Sprite[] _sprites = Array.Empty<Sprite>();

        /// <summary>The tables, for <see cref="PersonFrame"/> and its job.</summary>
        public Data Tables;

        /// <summary>True once built.</summary>
        public bool IsBuilt => Tables.Clips.IsCreated;

        /// <summary>The sprite of a cell (tools and tests; null for a missing cell).</summary>
        public Sprite SpriteOf(int cell) => (uint)cell < (uint)_sprites.Length ? _sprites[cell] : null;

        /// <summary>
        /// Builds the tables for <paramref name="definitions"/>' units and deaths with <paramref name="context"/>'s looks (its
        /// <see cref="PersonViewContext.LookOf"/>, disguise look and pose table); the cells' groups come from its batch.
        /// </summary>
        public void Build(PersonViewContext context, MatchDefinitions definitions)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            Dispose();
            int poseCount = PoseClipDefinition.PoseNames.Length;
            var lookIndex = new Dictionary<PersonLook, int>();
            var looks = new List<PersonLook>();
            int unitCount = definitions?.UnitCount ?? 0;
            var lookOfDefinition = new NativeArray<int>(unitCount, Allocator.Persistent);
            for (int i = 0; i < unitCount; i++)
            {
                lookOfDefinition[i] = IndexOf(context.LookOf(DefinitionIndex.FromInt(i)), lookIndex, looks);
            }

            int placeholder = IndexOf(context.Catalog.Placeholder, lookIndex, looks);
            int disguise = context.DisguiseLook != null ? IndexOf(context.DisguiseLook, lookIndex, looks) : -1;

            IReadOnlyList<DeathDefinition> deathList = definitions != null ? definitions.Source.Deaths : (IReadOnlyList<DeathDefinition>)Array.Empty<DeathDefinition>();
            var clipIndex = new Dictionary<PersonClip, int>();
            var clips = new List<PersonClip>();
            PoseClipTable poseTable = context.Catalog.PoseClips;
            var clipOf = new NativeArray<int>(looks.Count * Owners * poseCount * 2, Allocator.Persistent);
            var deathClip = new NativeArray<int>(looks.Count * Owners * Math.Max(1, deathList.Count), Allocator.Persistent);
            var deathFallbackClip = new NativeArray<int>(deathClip.Length, Allocator.Persistent);
            for (int look = 0; look < looks.Count; look++)
            {
                for (int owner = 0; owner < Owners; owner++)
                {
                    TribeId tribe = TribeId.FromRaw(owner);
                    for (int pose = 0; pose < poseCount; pose++)
                    {
                        for (int wood = 0; wood < 2; wood++)
                        {
                            PersonClip clip = poseTable.Resolve(looks[look], tribe, (UnitPose)pose, wood == 1);
                            clipOf[ClipSlot(look, owner, pose, wood == 1, poseCount)] = IndexOf(clip, clipIndex, clips);
                        }
                    }

                    for (int d = 0; d < deathList.Count; d++)
                    {
                        int at = (((look * Owners) + owner) * deathList.Count) + d;
                        DeathDefinition death = deathList[d];
                        deathClip[at] = death.Pose != null && looks[look].TryGetClip(tribe, death.Pose, out PersonClip own) ? IndexOf(own, clipIndex, clips) : -1;
                        deathFallbackClip[at] = death.Fallback != null && looks[look].TryGetClip(tribe, death.Fallback, out PersonClip fallback)
                            ? IndexOf(fallback, clipIndex, clips) : -1;
                    }
                }
            }

            var clipData = new NativeArray<Clip>(clips.Count, Allocator.Persistent);
            var sprites = new List<Sprite>();
            for (int c = 0; c < clips.Count; c++)
            {
                PersonClip clip = clips[c];
                clipData[c] = new Clip
                {
                    FramesPerDirection = clip.FramesPerDirection,
                    TicksPerFrame = clip.TicksPerFrame,
                    Loops = clip.Loops,
                    FirstCell = sprites.Count,
                };
                for (int direction = 0; direction < PersonClip.Directions; direction++)
                {
                    for (int frame = 0; frame < clip.FramesPerDirection; frame++)
                    {
                        sprites.Add(clip.Get(direction, frame));
                    }
                }
            }

            _sprites = sprites.ToArray();
            var cells = new NativeArray<Cell>(_sprites.Length, Allocator.Persistent);
            for (int i = 0; i < _sprites.Length; i++)
            {
                cells[i] = CellOf(_sprites[i], context);
            }

            var poses = new NativeArray<PoseRule>(poseCount, Allocator.Persistent);
            for (int pose = 0; pose < poseCount; pose++)
            {
                poseTable.HoldOf((UnitPose)pose, out int holdTicks, out int holdRandomTurns);
                poses[pose] = new PoseRule
                {
                    HoldTicks = holdTicks,
                    HoldRandomTurns = holdRandomTurns,
                    Still = poseTable.StillOf((UnitPose)pose),
                    Once = poseTable.OnceOf((UnitPose)pose),
                };
            }

            var deaths = new NativeArray<DeathRule>(deathList.Count, Allocator.Persistent);
            for (int d = 0; d < deathList.Count; d++)
            {
                DeathDefinition death = deathList[d];
                deaths[d] = new DeathRule
                {
                    Hidden = death.Hidden,
                    Rise = death.Rise,
                    Soul = death.Soul,
                    Fade = death.Fade,
                    Hold = death.Hold,
                    FallbackSpin = death.FallbackSpin,
                    HasPose = death.Pose != null,
                    // Game ticks per clip frame on the death's own clock (the soul's 30 a second), 0 = the clip's pace.
                    ClockTicksPerFrame = death.FramesPerSecond > 0
                        ? Math.Max(1, poseTable.TicksPerTurn) * (float)TimeBase.Original.UnitsPerSecond / death.FramesPerSecond
                        : 0f,
                };
            }

            Tables = new Data
            {
                LookOfDefinition = lookOfDefinition,
                PlaceholderLook = placeholder,
                DisguiseLook = disguise,
                ClipOf = clipOf,
                DeathCount = deathList.Count,
                DeathClip = deathClip,
                DeathFallbackClip = deathFallbackClip,
                Clips = clipData,
                Cells = cells,
                PoseRules = poses,
                Deaths = deaths,
                TicksPerTurn = Math.Max(1, poseTable.TicksPerTurn),
            };
        }

        /// <summary>Slot of (look, owner, pose, wood) in <see cref="Data.ClipOf"/> with <paramref name="poseCount"/> poses.</summary>
        public static int ClipSlot(int look, int owner, int pose, bool wood, int poseCount)
        {
            int woodBit = wood ? 1 : 0;
            return (((((look * Owners) + owner) * poseCount) + pose) * 2) + woodBit;
        }

        /// <summary>Frees the native arrays.</summary>
        public void Dispose()
        {
            Tables.Dispose();
            Tables = default;
            _sprites = Array.Empty<Sprite>();
        }

        // A cell as PersonView.Apply sets it up: the batch group of its texture, its uv rectangle and its quad around the foot.
        private static Cell CellOf(Sprite sprite, PersonViewContext context)
        {
            if (sprite == null)
            {
                return new Cell { Group = -1 };
            }

            Texture texture = sprite.texture;
            Rect rect = sprite.textureRect;
            float width = texture.width;
            float height = texture.height;
            float unitsPerPixel = context.UnitsPerPixel;
            Vector2 pivot = sprite.pivot;
            return new Cell
            {
                Group = context.Batch.GroupOf(texture, context.Catalog.MaskOf(texture)),
                UvRect = new Vector4(rect.x / width, rect.y / height, rect.width / width, rect.height / height),
                Quad = new Vector4(-pivot.x * unitsPerPixel, -pivot.y * unitsPerPixel, rect.width * unitsPerPixel, rect.height * unitsPerPixel),
            };
        }

        private static int IndexOf<T>(T item, Dictionary<T, int> index, List<T> items) where T : class
        {
            if (!index.TryGetValue(item, out int at))
            {
                at = items.Count;
                items.Add(item);
                index[item] = at;
            }

            return at;
        }

        /// <summary>A clip: its frames per direction, pace, loop and its first cell (direction-major: cell = first + row × frames + frame).</summary>
        public struct Clip
        {
            /// <summary>Frames in each direction.</summary>
            public int FramesPerDirection;

            /// <summary>Ticks per frame.</summary>
            public int TicksPerFrame;

            /// <summary>True when the clip loops.</summary>
            public bool Loops;

            /// <summary>Index of its first cell in <see cref="Data.Cells"/>.</summary>
            public int FirstCell;
        }

        /// <summary>A sheet cell as drawn: batch group (−1: no sprite), uv rectangle and quad (as <c>PersonBatch.Instance</c>).</summary>
        public struct Cell
        {
            /// <summary>The batch group of its texture, or −1 when the cell has no sprite.</summary>
            public int Group;

            /// <summary>Lower-left uv and size.</summary>
            public Vector4 UvRect;

            /// <summary>Offset of the lower-left corner from the foot and size, world units.</summary>
            public Vector4 Quad;
        }

        /// <summary>A pose's clip rules (<see cref="PoseClipTable"/>).</summary>
        public struct PoseRule
        {
            /// <summary>Ticks the first frame is held after each loop.</summary>
            public int HoldTicks;

            /// <summary>Random extra turns of hold.</summary>
            public int HoldRandomTurns;

            /// <summary>True when the pose shows its first frame only.</summary>
            public bool Still;

            /// <summary>True when the clip plays once.</summary>
            public bool Once;
        }

        /// <summary>What the view needs of a death (<see cref="DeathDefinition"/>).</summary>
        public struct DeathRule
        {
            /// <summary>Not drawn (the soul's last turns).</summary>
            public bool Hidden;

            /// <summary>Height units the soul rises a turn.</summary>
            public int Rise;

            /// <summary>The death leaves a soul (not seen under the sea).</summary>
            public bool Soul;

            /// <summary>Fade, 0–255.</summary>
            public int Fade;

            /// <summary>Its clip's last frame is held.</summary>
            public bool Hold;

            /// <summary>Heading steps a turn of the fallback clip.</summary>
            public int FallbackSpin;

            /// <summary>The death names a clip of its own.</summary>
            public bool HasPose;

            /// <summary>
            /// Game ticks per frame of its clips when the death runs them on its own clock (<see cref="DeathDefinition.FramesPerSecond"/>),
            /// 0 = the clip's own pace.
            /// </summary>
            public float ClockTicksPerFrame;
        }

        /// <summary>The native tables (a value the job copies).</summary>
        public struct Data : IDisposable
        {
            /// <summary>Look index per unit definition.</summary>
            [ReadOnly] public NativeArray<int> LookOfDefinition;

            /// <summary>The placeholder look (a definition past the table).</summary>
            public int PlaceholderLook;

            /// <summary>The look another tribe sees on a disguised spy (−1: none).</summary>
            public int DisguiseLook;

            /// <summary>Clip per (look, owner, pose, wood): <see cref="ClipSlot"/>.</summary>
            [ReadOnly] public NativeArray<int> ClipOf;

            /// <summary>Deaths in the match.</summary>
            public int DeathCount;

            /// <summary>The death's own clip per (look, owner, death), −1 when the look has none.</summary>
            [ReadOnly] public NativeArray<int> DeathClip;

            /// <summary>The death's fallback clip per (look, owner, death), −1 when none.</summary>
            [ReadOnly] public NativeArray<int> DeathFallbackClip;

            /// <summary>The clips.</summary>
            [ReadOnly] public NativeArray<Clip> Clips;

            /// <summary>The cells.</summary>
            [ReadOnly] public NativeArray<Cell> Cells;

            /// <summary>Clip rules per pose.</summary>
            [ReadOnly] public NativeArray<PoseRule> PoseRules;

            /// <summary>Death rules per death (index = death + 1 − 1).</summary>
            [ReadOnly] public NativeArray<DeathRule> Deaths;

            /// <summary>Ticks a turn of the pose table.</summary>
            public int TicksPerTurn;

            /// <inheritdoc />
            public void Dispose()
            {
                if (LookOfDefinition.IsCreated)
                {
                    LookOfDefinition.Dispose();
                }

                if (ClipOf.IsCreated)
                {
                    ClipOf.Dispose();
                }

                if (DeathClip.IsCreated)
                {
                    DeathClip.Dispose();
                }

                if (DeathFallbackClip.IsCreated)
                {
                    DeathFallbackClip.Dispose();
                }

                if (Clips.IsCreated)
                {
                    Clips.Dispose();
                }

                if (Cells.IsCreated)
                {
                    Cells.Dispose();
                }

                if (PoseRules.IsCreated)
                {
                    PoseRules.Dispose();
                }

                if (Deaths.IsCreated)
                {
                    Deaths.Dispose();
                }
            }
        }
    }
}
