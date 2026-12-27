using System;
using Populous.Core.Identity;
using Populous.Presentation.Looks;
using Populous.Simulation.Visibility;
using UnityEngine;

namespace Populous.Presentation.Fog
{
    /// <summary>
    /// The fog of war on screen (plan F13.12 PR B): the viewer's <see cref="FogMask"/> as a texture of one RG8 texel a cell
    /// (bilinear, repeating) and the globals every world shader reads through <c>FogOfWar.hlsl</c>: the terrain darkens unexplored
    /// ground and every world surface adds the fog in front of it (a ray march), the objects there are not drawn, the scanner and the globe cover
    /// them. The grey fog (PR C) drains and dims what is out of sight and hides what moves there (<c>_FogGrey</c>). Viewer neutral
    /// (a spectator), no layer or the rules off: <c>_FogOn</c> and <c>_FogGrey.x</c> = 0 and nothing is uploaded.
    /// Call <see cref="Refresh"/> once a frame before the world is drawn.
    /// </summary>
    public sealed class FogOfWarView : IDisposable, IFogLift
    {
        private static readonly int FogTexId = Shader.PropertyToID("_FogTex");
        private static readonly int FogOnId = Shader.PropertyToID("_FogOn");
        private static readonly int FogGreyId = Shader.PropertyToID("_FogGrey");
        private static readonly int FogMapSideId = Shader.PropertyToID("_FogMapSide");
        private static readonly int FogDeckId = Shader.PropertyToID("_FogDeck");
        private static readonly int FogVolumeId = Shader.PropertyToID("_FogVolume");
        private static readonly int FogVolume2Id = Shader.PropertyToID("_FogVolume2");
        private static readonly int FogEdgeId = Shader.PropertyToID("_FogEdge");
        private static readonly int FogCloudDarkId = Shader.PropertyToID("_FogCloudDark");
        private static readonly int FogCloudLightId = Shader.PropertyToID("_FogCloudLight");
        private static readonly int FogDriftId = Shader.PropertyToID("_FogDrift");
        private static readonly int FogGroundId = Shader.PropertyToID("_FogGround");

        // One RGFloat texel a grid point: R = the drawn land under the fog (Unity units; the fog's floor follows it), G = the
        // point's lift (the terrain's deck reads it, so land and fog always move together). Rebuilt in the frame the mask
        // changes; the land's own heights are read again every GroundSeconds (it moves under spells).
        private const float GroundSeconds = 1f;

        private readonly FogMask _mask = new FogMask();
        private FogVolumePass _pass;
        private Texture2D _texture;
        private Texture2D _ground;
        private float[] _explored = Array.Empty<float>();
        private float[] _lift = Array.Empty<float>();
        private float[] _land = Array.Empty<float>();
        private float[] _pixels = Array.Empty<float>();
        private float _landAge = float.MaxValue;
        private bool[] _dirtyBlocks = Array.Empty<bool>();
        private IFogGround _landFrom;
        private float _maxRise;

        /// <summary>The viewer's fog (tests, tools).</summary>
        public FogMask Mask => _mask;

        /// <summary>The camera the fog's volume is drawn for (the match's); null = none.</summary>
        public Camera Camera { get; set; }

        /// <summary>
        /// The fog's body is drawn (the player's option); false = only the flat, black land under it, in the 3D view and on the
        /// globe alike, with no march at all.
        /// </summary>
        public bool Volumetric { get; set; } = true;

        /// <summary>Height of the fog's floor, Unity units (unexplored points sink there; the picker's twin).</summary>
        public float DeckUnits { get; private set; }

        /// <summary>The drawn land's height without the deck (the fog's floor follows it over the edge's slope); null = flat floor.</summary>
        public IFogGround Ground { get; set; }

        /// <inheritdoc />
        public bool BlackOn => _mask.BlackOn;

        /// <summary>
        /// <see cref="FogMask.PointLift"/> as drawn this frame (the ground texture's G, kept on the CPU), so the picker reads it
        /// instead of computing it again; the mask's own while the ground is not built.
        /// </summary>
        public float PointLift(int x, int z)
        {
            int side = _mask.Side;
            if (!_mask.BlackOn || _lift.Length != side * side || side == 0)
            {
                return _mask.PointLift(x, z);
            }

            int m = side - 1;
            return _lift[((z & m) * side) + (x & m)];
        }

        /// <summary>The fog texture, or null while no fog applies.</summary>
        public Texture2D Texture => _mask.Active ? _texture : null;

        /// <summary>
        /// Takes <paramref name="view"/>'s fog for <paramref name="viewer"/>, steps the fade by <paramref name="seconds"/>, uploads
        /// what changed and sets the globals from <paramref name="look"/> (null = the Classic values); <paramref name="unitsPerHeight"/> = the terrain's height scale.
        /// </summary>
        public void Refresh(IVisibilityView view, TribeId viewer, FogLook look, float unitsPerHeight, float seconds, double time)
        {
            look ??= Default;
            bool changed = _mask.Sync(view, viewer);
            changed |= _mask.Step(seconds, look.FadeSeconds);
            if (_mask.BlackOn && Volumetric && _pass == null)
            {
                _pass = new FogVolumePass();
            }

            if (_pass != null)
            {
                _pass.Camera = Camera;
                _pass.Active = _mask.BlackOn && Volumetric;
                if (_pass.Active)
                {
                    _pass.PrepareNoise(); // the globe draws the same fog, also with no camera for the pass
                }

                _pass.HalfResolution = look.HalfResolution;
            }

            DeckUnits = look.FloorHeight * unitsPerHeight;
            if (!_mask.Active)
            {
                Clear();
                return;
            }

            int side = _mask.Side;
            if (_texture == null || _texture.width != side)
            {
                DestroyTexture();
                _texture = new Texture2D(side, side, TextureFormat.RG16, false, true)
                {
                    name = "Fog of war",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Repeat,
                };
                changed = true;
            }

            if (changed)
            {
                _texture.SetPixelData(_mask.DrawnBuffer, 0);
                _texture.Apply(false, false);
            }

            float floorUnits = look.FloorHeight * unitsPerHeight;
            _landAge += Math.Max(0f, seconds);
            bool dirty = _mask.TakeDirty(ref _dirtyBlocks, out bool all);
            // The land is read again every GroundSeconds, and at once for a new map, a snap (another match or viewer) or ground.
            bool land = all || _landAge >= GroundSeconds || _land.Length != side * side || !ReferenceEquals(Ground, _landFrom);
            _landFrom = Ground;
            if (_mask.BlackOn && (dirty || land || _ground == null || _ground.width != side))
            {
                RebuildGround(side, land, all, floorUnits, look.TopHeight * unitsPerHeight, look.SlopeLayer * unitsPerHeight);
            }

            Shader.SetGlobalTexture(FogTexId, _texture);
            Shader.SetGlobalFloat(FogOnId, _mask.BlackOn ? 1f : 0f);
            Shader.SetGlobalVector(FogGreyId, new Vector4(_mask.GreyOn ? 1f : 0f, look.GreyDesaturate, look.GreyLight, 0f));
            Shader.SetGlobalFloat(FogMapSideId, side);
            Shader.SetGlobalVector(FogDeckId, new Vector4(look.FloorHeight * unitsPerHeight, look.FloorHeight, look.CloudScale, look.CloudSpeed));
            Shader.SetGlobalVector(FogVolumeId, new Vector4(look.TopHeight * unitsPerHeight, look.Density, look.MaxRayCells, look.Steps));
            float volume = Volumetric ? 1f : 0f; // a local: IL2CPP truncates ?: after a computed operand
            Shader.SetGlobalVector(FogVolume2Id, new Vector4(look.GroundLeft, _maxRise, look.SlopeLayer * unitsPerHeight, volume));
            if (_ground != null)
            {
                Shader.SetGlobalTexture(FogGroundId, _ground);
            }

            Shader.SetGlobalVector(FogEdgeId, new Vector4(look.EdgeNoise, look.EdgeSoftness, 0f, 0f));
            Shader.SetGlobalColor(FogCloudDarkId, look.CloudDark);
            Shader.SetGlobalColor(FogCloudLightId, look.CloudLight);
            // The drift wrapped to the map in double, so the clouds never jump (the noise repeats with the map).
            double drift = time * look.CloudSpeed;
            Shader.SetGlobalVector(FogDriftId, new Vector4((float)(drift % side), (float)((drift * 0.6) % side),
                (float)((time * 0.05) % 1024.0), 0f));
        }

        /// <summary>Turns the fog off for every shader (a scene without a match).</summary>
        public static void Clear()
        {
            Shader.SetGlobalFloat(FogOnId, 0f);
            Shader.SetGlobalVector(FogGreyId, Vector4.zero);
        }

        /// <summary>Destroys the texture and turns the fog off.</summary>
        public void Dispose()
        {
            _pass?.Dispose();
            _pass = null;
            Clear();
            DestroyTexture();
            Destroy(_ground);
            _ground = null;
        }

        // The ground texture: R = lerp(floor, land, lift), G = lift, per grid point, and the highest the fog's top rises over its
        // base where the land is not fully explored (the volume's march starts that much higher). The land's heights are read
        // again when readLand; otherwise only the blocks of cells that changed (FogMask.TakeDirty) and three points around them
        // are computed again, so explorers far apart cost no more than each alone. 0 B once sized.
        private void RebuildGround(int side, bool readLand, bool all, float floorUnits, float topUnits, float layerUnits)
        {
            int count = side * side;
            if (_land.Length != count)
            {
                all = true;
                _explored = new float[count];
                _lift = new float[count];
                _land = new float[count];
                _pixels = new float[count * 2];
                readLand = true;
            }

            if (readLand)
            {
                for (int z = 0, i = 0; z < side; z++)
                {
                    for (int x = 0; x < side; x++, i++)
                    {
                        _land[i] = Ground != null ? Ground.GroundUnits(x, z) : floorUnits;
                    }
                }

                _landAge = 0f;
            }

            if (_ground == null || _ground.width != side)
            {
                Destroy(_ground);
                _ground = new Texture2D(side, side, TextureFormat.RGFloat, false, true)
                {
                    name = "Fog ground",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Repeat,
                };
            }

            int b = FogMask.DirtyBlock;
            if (all || readLand)
            {
                _maxRise = 0f;
                if (all)
                {
                    _mask.FillLift(_explored, _lift);
                }
                else
                {
                    FillDirtyLift(side, b);
                }

                FillPixels(side, 0, 0, side - 1, side - 1, floorUnits, topUnits, layerUnits);
            }
            else
            {
                FillDirtyLift(side, b);
                int per = side / b;
                for (int i = 0; i < _dirtyBlocks.Length; i++)
                {
                    if (_dirtyBlocks[i])
                    {
                        int x = (i % per) * b, z = (i / per) * b;
                        FillPixels(side, x - 3, z - 3, x + b + 3, z + b + 3, floorUnits, topUnits, layerUnits);
                    }
                }
            }

            _ground.SetPixelData(_pixels, 0);
            _ground.Apply(false, false);
        }

        private void FillDirtyLift(int side, int b)
        {
            int per = side / b;
            for (int i = 0; i < _dirtyBlocks.Length; i++)
            {
                if (_dirtyBlocks[i])
                {
                    int x = (i % per) * b, z = (i / per) * b;
                    _mask.FillLift(_explored, _lift, false, x, z, x + b - 1, z + b - 1);
                }
            }
        }

        // The texels of points x0 … x1, z0 … z1 (unwrapped, inclusive; at most the map) from the lift and the land.
        private void FillPixels(int side, int x0, int z0, int x1, int z1, float floorUnits, float topUnits, float layerUnits)
        {
            int mask = side - 1;
            x1 = Math.Min(x1, x0 + side - 1);
            z1 = Math.Min(z1, z0 + side - 1);
            float maxRise = _maxRise;
            for (int z = z0; z <= z1; z++)
            {
                int row = (z & mask) * side;
                for (int x = x0; x <= x1; x++)
                {
                    int i = row + (x & mask);
                    float lift = _lift[i];
                    float height = floorUnits + ((_land[i] - floorUnits) * lift);
                    if (lift > 0f && lift < 1f)
                    {
                        maxRise = Math.Max(maxRise, height + layerUnits - topUnits);
                    }

                    _pixels[i * 2] = height;
                    _pixels[(i * 2) + 1] = lift;
                }
            }

            _maxRise = maxRise;
        }

        private static void Destroy(UnityEngine.Object o)
        {
            if (o == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(o);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(o);
            }
        }

        private static readonly FogLook Default = new FogLook();

        private void DestroyTexture()
        {
            if (_texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(_texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(_texture);
            }

            _texture = null;
        }
    }
}
