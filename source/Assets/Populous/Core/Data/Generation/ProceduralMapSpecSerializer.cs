using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Core.Spatial;
using Populous.Data.Content;

namespace Populous.Data.Generation
{
    /// <summary>
    /// The DOM of a <see cref="ProceduralMapSpec"/> (plan F19.5.4): written inside a skirmish setup or a replay header.
    /// Every field is written (stable, canonical); the seed as a decimal string (ulong does not fit a JSON number).
    /// </summary>
    public static class ProceduralMapSpecSerializer
    {
        private static readonly string[] Keys =
        {
            "size", "type", "tribes", "seed", "symmetry", "teams", "land", "coast", "relief", "roughness", "mountains", "terraces",
            "slopes", "startRadius", "trees", "clumping", "wild", "heads", "advantage", "inequality", "surprise", "victoryCentre", "world",
        };

        // "charges" = before rev 8 (one value for every head): read and ignored, the heads are Auto (plan F19.6 §9.2).
        private static readonly string[] HeadKeys = { "count", "tiers", "specials", "charges", "uses", "placement", "mode", "custom" };
        private static readonly string[] CustomKeys = { "spell", "charges", "seconds", "people", "uses" };
        private static readonly string[] ModeNames = { "auto", "custom" };
        private static readonly string[] SymmetryNames = { "auto", "translation", "rotation", "free" };
        private static readonly string[] SlopeNames = { "gentle", "normal", "steep" };
        private static readonly string[] TierNames = { "low", "mid", "high" };
        private static readonly string[] PlacementNames = { "contested", "heights", "onePerTribe", "centre" };

        /// <summary>The DOM of <paramref name="spec"/>.</summary>
        public static BJObject ToDom(ProceduralMapSpec spec)
        {
            if (spec == null)
            {
                throw new ArgumentNullException(nameof(spec));
            }

            var dom = new BJObject();
            dom.Add("size", (int)spec.Size);
            dom.Add("type", spec.TypeId);
            dom.Add("tribes", spec.Tribes);
            dom.Add("seed", spec.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            dom.Add("symmetry", SymmetryNames[(int)spec.Symmetry]);
            dom.Add("teams", Ints(spec.Teams));
            dom.Add("land", spec.LandPercent);
            dom.Add("coast", spec.CoastIrregularity);
            dom.Add("relief", spec.Relief);
            dom.Add("roughness", spec.Roughness);
            dom.Add("mountains", spec.Mountains);
            dom.Add("terraces", spec.Terraces);
            if (spec.Slopes.HasValue)
            {
                dom.Add("slopes", SlopeNames[(int)spec.Slopes.Value]);
            }

            dom.Add("startRadius", spec.StartRadius);
            dom.Add("trees", spec.TreesPercent);
            dom.Add("clumping", spec.Clumping);
            dom.Add("wild", spec.WildPercent);
            var heads = new BJObject();
            heads.Add("count", spec.Heads.Count);
            var tiers = new BJArray(spec.Heads.Tiers.Count);
            for (int i = 0; i < spec.Heads.Tiers.Count; i++)
            {
                tiers.Add(TierNames[(int)spec.Heads.Tiers[i]]);
            }

            heads.Add("tiers", tiers);
            var specials = new BJArray(spec.Heads.Specials.Count);
            for (int i = 0; i < spec.Heads.Specials.Count; i++)
            {
                specials.Add(spec.Heads.Specials[i]);
            }

            heads.Add("specials", specials);
            heads.Add("uses", spec.Heads.Uses);
            heads.Add("placement", PlacementNames[(int)spec.Heads.Placement]);
            heads.Add("mode", ModeNames[(int)spec.Heads.Mode]);
            var custom = new BJArray(spec.Heads.Custom.Count);
            for (int i = 0; i < spec.Heads.Custom.Count; i++)
            {
                HeadReward reward = spec.Heads.Custom[i];
                var item = new BJObject(); // {} = this head is Auto
                if (reward.IsSet)
                {
                    item.Add("spell", reward.Spell);
                    item.Add("charges", reward.Charges);
                    item.Add("seconds", reward.WorshipSeconds);
                    item.Add("people", reward.People);
                    item.Add("uses", reward.Uses);
                }

                custom.Add(item);
            }

            heads.Add("custom", custom);
            dom.Add("heads", heads);
            dom.Add("advantage", Ints(spec.SeatAdvantage));
            dom.Add("inequality", spec.RandomInequality);
            dom.Add("surprise", spec.SurpriseInequality);
            if (spec.VictoryCentre)
            {
                dom.Add("victoryCentre", true);
            }

            dom.Add("world", spec.World.Kind == WorldChoiceKind.Fixed ? spec.World.WorldId : spec.World.Kind == WorldChoiceKind.Any ? "any" : "auto");
            return dom;
        }

        /// <summary>The spec of <paramref name="dom"/>.</summary>
        /// <exception cref="ContentFormatException">A missing, unknown or out-of-range field.</exception>
        public static ProceduralMapSpec FromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, Keys);
            string seedText = DomFields.RequiredString(dom, "seed", path);
            if (!ulong.TryParse(seedText, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out ulong seed))
            {
                throw new ContentFormatException(DomFields.Path(path, "seed"), "not a seed: " + seedText);
            }

            var b = new ProceduralMapSpec.Builder
            {
                Size = (MapSize)DomFields.RequiredInt(dom, "size", path, (int)MapSize.Small, (int)MapSize.Huge),
                TypeId = DomFields.RequiredString(dom, "type", path),
                Tribes = DomFields.RequiredInt(dom, "tribes", path, ProceduralMapSpec.MinTribes, ProceduralMapSpec.MaxTribes),
                Seed = seed,
                Symmetry = (MapSymmetry)Name(dom, "symmetry", path, SymmetryNames, 0),
                Teams = ReadInts(dom, "teams", path),
                LandPercent = DomFields.OptionalInt(dom, "land", path, 0),
                CoastIrregularity = DomFields.OptionalInt(dom, "coast", path, 55),
                Relief = DomFields.OptionalInt(dom, "relief", path, 45),
                Roughness = DomFields.OptionalInt(dom, "roughness", path, 45),
                Mountains = DomFields.OptionalInt(dom, "mountains", path, 30),
                Terraces = DomFields.OptionalInt(dom, "terraces", path, 0),
                Slopes = dom.TryGetValue("slopes", out _) ? (SlopeProfile)Name(dom, "slopes", path, SlopeNames, 1) : (SlopeProfile?)null,
                StartRadius = DomFields.OptionalInt(dom, "startRadius", path, 7),
                TreesPercent = DomFields.OptionalInt(dom, "trees", path, 100),
                Clumping = DomFields.OptionalInt(dom, "clumping", path, 60),
                WildPercent = DomFields.OptionalInt(dom, "wild", path, 100),
                SeatAdvantage = ReadInts(dom, "advantage", path),
                RandomInequality = DomFields.OptionalInt(dom, "inequality", path, 0),
                SurpriseInequality = DomFields.OptionalBool(dom, "surprise", path, false),
                VictoryCentre = DomFields.OptionalBool(dom, "victoryCentre", path, false),
                World = ReadWorld(DomFields.OptionalString(dom, "world", path, "auto")),
            };
            BJObject heads = DomFields.OptionalObject(dom, "heads", path);
            if (heads != null)
            {
                b.Heads = HeadsFromDom(heads, DomFields.Path(path, "heads"), trust);
            }

            try
            {
                return b.Build();
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message);
            }
        }

        /// <summary>True when both specs write the same DOM.</summary>
        public static bool SameSpec(ProceduralMapSpec a, ProceduralMapSpec b) =>
            string.Equals(ContentJson.Write(Root(a)), ContentJson.Write(Root(b)), StringComparison.Ordinal);

        private static BJObject Root(ProceduralMapSpec spec)
        {
            var root = new BJObject();
            root.Add("spec", ToDom(spec));
            return root;
        }

        private static StoneHeadSpec HeadsFromDom(BJObject dom, string path, ContentTrust trust)
        {
            DomFields.CheckKeys(dom, path, trust, HeadKeys);
            var tiers = new List<SpellTier>();
            BJArray tiersDom = DomFields.OptionalArray(dom, "tiers", path);
            for (int i = 0; tiersDom != null && i < tiersDom.Count; i++)
            {
                string itemPath = DomFields.Index(DomFields.Path(path, "tiers"), i);
                tiers.Add((SpellTier)IndexOf(TierNames, DomFields.AsString(tiersDom[i], itemPath), itemPath));
            }

            var specials = new List<string>();
            BJArray specialsDom = DomFields.OptionalArray(dom, "specials", path);
            for (int i = 0; specialsDom != null && i < specialsDom.Count; i++)
            {
                specials.Add(DomFields.AsString(specialsDom[i], DomFields.Index(DomFields.Path(path, "specials"), i)));
            }

            var custom = new List<HeadReward>();
            BJArray customDom = DomFields.OptionalArray(dom, "custom", path);
            for (int i = 0; customDom != null && i < customDom.Count; i++)
            {
                string itemPath = DomFields.Index(DomFields.Path(path, "custom"), i);
                BJObject item = DomFields.AsObject(customDom[i], itemPath);
                DomFields.CheckKeys(item, itemPath, trust, CustomKeys);
                string spell = DomFields.OptionalString(item, "spell", itemPath, null);
                try
                {
                    custom.Add(spell == null ? default : new HeadReward(spell, DomFields.RequiredInt(item, "charges", itemPath),
                        DomFields.RequiredInt(item, "seconds", itemPath), DomFields.RequiredInt(item, "people", itemPath),
                        DomFields.RequiredInt(item, "uses", itemPath)));
                }
                catch (ArgumentException e)
                {
                    throw new ContentFormatException(itemPath, e.Message);
                }
            }

            try
            {
                return new StoneHeadSpec(DomFields.RequiredInt(dom, "count", path), tiers, specials, DomFields.OptionalInt(dom, "uses", path, 2),
                    (HeadPlacement)Name(dom, "placement", path, PlacementNames, 0), (HeadMode)Name(dom, "mode", path, ModeNames, 0), custom);
            }
            catch (ArgumentException e)
            {
                throw new ContentFormatException(path, e.Message);
            }
        }

        private static WorldChoice ReadWorld(string text) =>
            text == "auto" ? WorldChoice.Auto : text == "any" ? WorldChoice.Any : WorldChoice.Fixed(text);

        private static BJArray Ints(IReadOnlyList<int> values)
        {
            var array = new BJArray(values.Count);
            for (int i = 0; i < values.Count; i++)
            {
                array.Add(values[i]);
            }

            return array;
        }

        private static int[] ReadInts(BJObject dom, string key, string path)
        {
            BJArray array = DomFields.OptionalArray(dom, key, path);
            var values = new int[array?.Count ?? 0];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = DomFields.AsInt(array[i], DomFields.Index(DomFields.Path(path, key), i));
            }

            return values;
        }

        private static int Name(BJObject dom, string key, string path, string[] names, int fallback)
        {
            string text = DomFields.OptionalString(dom, key, path, null);
            return text == null ? fallback : IndexOf(names, text, DomFields.Path(path, key));
        }

        private static int IndexOf(string[] names, string text, string path)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], text, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            throw new ContentFormatException(path, "unknown value " + text + " (expected " + string.Join(", ", names) + ")");
        }
    }
}
