using System;
using System.Collections.Generic;
using BinJson2;
using Populous.Data.Content;
using Populous.Data.Pieces;

namespace Populous.Data.Definitions
{
    // Version 7 (F10): the spell record of plan F10.1 and the sections effects, statuses, projectiles and deaths, whose piece
    // arguments are kept as raw trees (PieceArgs) for the simulation's piece compiler.
    public static partial class DefinitionsSerializer
    {
        private static readonly string[] SpellKeysV6 = { "id", "manaCost", "range", "maxCharges", "rechargeSeconds" };
        private static readonly string[] SpellKeys =
        {
            "id", "manaCost", "range", "maxCharges", "optimalChargeSeconds", "slot", "enabled", "targeting", "needsLandTarget", "bothEndsInRange",
            "casterShot", "skyShot", "impact", "tags", "announce", "announceTurns", "followTarget", "showRangeRing", "icon", "cursor",
            "noSignX", "noSignY", "ai",
        };

        private static readonly string[] TargetingNames = { "point", "point-on-land", "unit", "building" };
        private static readonly string[] EffectKeys = { "id", "lifetimeTurns", "persistent", "anchor", "mover", "end", "tags", "ownerRemoval", "params", "phases" };
        private static readonly string[] RemovalKeys = { "rangeCells", "cue" };
        private static readonly string[] EffectParamKeys = { "name", "type", "default", "required", "roll", "countdown" };
        private static readonly string[] PhaseKeys = { "wait", "waitEveryTurns", "steps" };
        private static readonly string[] StepKeys = { "at", "every", "until", "maxHits", "endsPhase", "piece", "args" };
        private static readonly string[] PieceUseKeys = { "piece", "args" };
        private static readonly string[] StatusKeys = { "id", "turns", "stacking", "cue", "modifiers", "endActions" };
        private static readonly string[] ModifierKeys = { "kind", "percent", "tags" };
        private static readonly string[] StackingNames = { "refresh", "ignore", "replace" };
        private static readonly string[] ProjectileKeys = { "id", "speed", "startHeight", "aimHeight", "arc", "cue", "aimPullBack", "flight", "homing", "impact", "escort",
            "escortSpread" };
        private static readonly string[] DeathKeys = { "id", "turns", "pose", "cue", "leavesBody", "then", "thrown", "afloat", "soul", "hold", "rise", "fade", "fallback", "fallbackSpin", "hidden", "waterEffect", "dropWood", "reborn", "poseDelay", "ground", "framesPerSecond" };

        /// <summary>The raw argument tree as a DOM value.</summary>
        public static BJValue ArgsToDom(PieceArgs args)
        {
            switch (args.Kind)
            {
                case PieceArgsKind.Null:
                    return BJValue.Null;
                case PieceArgsKind.Int:
                    return args.Number;
                case PieceArgsKind.Bool:
                    return args.Number != 0;
                case PieceArgsKind.Text:
                    return args.Text;
                case PieceArgsKind.List:
                    var list = new BJArray(args.Count);
                    foreach (PieceArgs item in args.Items)
                    {
                        list.Add(ArgsToDom(item));
                    }

                    return BJValue.FromArray(list);
                default:
                    var obj = new BJObject(args.Count);
                    for (int i = 0; i < args.Count; i++)
                    {
                        obj.Add(args.Keys[i], ArgsToDom(args.Items[i]));
                    }

                    return BJValue.FromObject(obj);
            }
        }

        /// <summary>A DOM value as a raw argument tree (numbers must be whole).</summary>
        /// <exception cref="ContentFormatException">A fractional number or an unsupported value.</exception>
        public static PieceArgs ArgsFromDom(in BJValue value, string path)
        {
            if (value.IsNull)
            {
                return PieceArgs.Null;
            }

            if (value.IsBool)
            {
                return PieceArgs.Of(value.AsBool());
            }

            if (value.IsNumber)
            {
                return PieceArgs.Of(DomFields.AsLong(value, path));
            }

            if (value.IsString)
            {
                return PieceArgs.Of(value.AsString());
            }

            if (value.IsArray)
            {
                BJArray array = value.AsArray();
                var items = new PieceArgs[array.Count];
                for (int i = 0; i < items.Length; i++)
                {
                    items[i] = ArgsFromDom(array[i], DomFields.Index(path, i));
                }

                return PieceArgs.ListOf(items);
            }

            if (value.IsObject)
            {
                BJObject obj = value.AsObject();
                var entries = new List<KeyValuePair<string, PieceArgs>>(obj.Count);
                for (int i = 0; i < obj.Count; i++)
                {
                    entries.Add(new KeyValuePair<string, PieceArgs>(obj.KeyAt(i), ArgsFromDom(obj.ValueAt(i), DomFields.Path(path, obj.KeyAt(i)))));
                }

                return PieceArgs.ObjectOf(entries);
            }

            throw new ContentFormatException(path, "expected a number, bool, text, list or object");
        }

        /// <summary>A piece use as <c>{ "piece": …, "args": { … } }</c>.</summary>
        public static BJObject PieceUseToDom(PieceUse use)
        {
            var dom = new BJObject(2);
            AddPieceUse(dom, use);
            return dom;
        }

        /// <summary>Reads a piece use object.</summary>
        public static PieceUse PieceUseFromDom(BJObject dom, string path, ContentTrust trust, string[] keys = null)
        {
            DomFields.CheckKeys(dom, path, trust, keys ?? PieceUseKeys);
            string piece = DomFields.RequiredString(dom, "piece", path);
            PieceArgs args = dom.TryGetValue("args", out BJValue raw) ? ArgsFromDom(raw, DomFields.Path(path, "args")) : PieceArgs.Empty;
            if (args.Kind != PieceArgsKind.Object)
            {
                throw new ContentFormatException(DomFields.Path(path, "args"), "expected an object");
            }

            return new PieceUse(piece, args);
        }

        /// <summary>A list of piece uses.</summary>
        public static BJArray PieceUsesToDom(IReadOnlyList<PieceUse> uses)
        {
            var array = new BJArray(uses.Count);
            foreach (PieceUse use in uses)
            {
                array.Add(BJValue.FromObject(PieceUseToDom(use)));
            }

            return array;
        }

        /// <summary>Reads an optional list of piece uses (empty when absent).</summary>
        public static PieceUse[] PieceUsesFromDom(BJObject owner, string key, string path, ContentTrust trust)
        {
            BJArray array = DomFields.OptionalArray(owner, key, path);
            var uses = new PieceUse[array?.Count ?? 0];
            for (int i = 0; i < uses.Length; i++)
            {
                string itemPath = DomFields.Index(DomFields.Path(path, key), i);
                uses[i] = PieceUseFromDom(DomFields.AsObject(array[i], itemPath), itemPath, trust);
            }

            return uses;
        }

        private static void AddPieceUse(BJObject dom, PieceUse use)
        {
            dom.Add("piece", use.Piece);
            if (use.Args.Count > 0)
            {
                dom.Add("args", ArgsToDom(use.Args));
            }
        }

        private static BJObject SpellToDom(SpellDefinition spell)
        {
            var dom = new BJObject();
            dom.Add("id", spell.Id);
            dom.Add("manaCost", spell.ManaCost);
            dom.Add("range", spell.Range);
            dom.Add("maxCharges", spell.MaxCharges);
            dom.Add("optimalChargeSeconds", spell.OptimalChargeSeconds);
            dom.Add("slot", spell.Slot);
            if (!spell.Enabled)
            {
                dom.Add("enabled", false);
            }

            dom.Add("targeting", TargetingNames[(int)spell.Targeting]);
            AddIf(dom, "needsLandTarget", spell.NeedsLandTarget);
            AddIf(dom, "bothEndsInRange", spell.BothEndsInRange);
            AddText(dom, "casterShot", spell.CasterShot);
            AddText(dom, "skyShot", spell.SkyShot);
            dom.Add("impact", BJValue.FromArray(Names(ToArray(spell.ImpactEffects))));
            if (spell.Tags.Count > 0)
            {
                dom.Add("tags", BJValue.FromArray(Names(ToArray(spell.Tags))));
            }

            AddIf(dom, "announce", spell.Announce);
            if (spell.AnnounceTurns > 0)
            {
                dom.Add("announceTurns", spell.AnnounceTurns);
            }

            AddIf(dom, "followTarget", spell.FollowTarget);
            if (!spell.ShowRangeRing)
            {
                dom.Add("showRangeRing", false);
            }

            AddText(dom, "icon", spell.Icon);
            AddText(dom, "cursor", spell.Cursor);
            if (spell.NoSignX != 0 || spell.NoSignY != 0)
            {
                dom.Add("noSignX", spell.NoSignX);
                dom.Add("noSignY", spell.NoSignY);
            }

            return dom;
        }

        private static SpellDefinition SpellFromDom(BJObject dom, string path, int version)
        {
            string id = DomFields.RequiredString(dom, "id", path);
            int cost = Int(dom, "manaCost", path);
            int range = Int(dom, "range", path);
            int charges = Int(dom, "maxCharges", path);
            if (version < 7)
            {
                return new SpellDefinition(id, cost, range, charges, Int(dom, "rechargeSeconds", path));
            }

            var values = new SpellDefinitionValues
            {
                Slot = DomFields.OptionalInt(dom, "slot", path, 0, 0, 255),
                Disabled = !DomFields.OptionalBool(dom, "enabled", path, true),
                Targeting = (SpellTargeting)Name(TargetingNames, DomFields.OptionalString(dom, "targeting", path, "point"), DomFields.Path(path, "targeting")),
                NeedsLandTarget = DomFields.OptionalBool(dom, "needsLandTarget", path, false),
                BothEndsInRange = DomFields.OptionalBool(dom, "bothEndsInRange", path, false),
                CasterShot = DomFields.OptionalString(dom, "casterShot", path, null),
                SkyShot = DomFields.OptionalString(dom, "skyShot", path, null),
                ImpactEffects = Strings(dom, "impact", path),
                Tags = Strings(dom, "tags", path),
                Announce = DomFields.OptionalBool(dom, "announce", path, false),
                AnnounceTurns = DomFields.OptionalInt(dom, "announceTurns", path, 0, 0, int.MaxValue),
                FollowTarget = DomFields.OptionalBool(dom, "followTarget", path, false),
                HideRangeRing = !DomFields.OptionalBool(dom, "showRangeRing", path, true),
                Icon = DomFields.OptionalString(dom, "icon", path, null),
                Cursor = DomFields.OptionalString(dom, "cursor", path, null),
                NoSignX = DomFields.OptionalInt(dom, "noSignX", path, 0, 0, 255),
                NoSignY = DomFields.OptionalInt(dom, "noSignY", path, 0, 0, 255),
            };
            return new SpellDefinition(id, cost, range, charges, Int(dom, "optimalChargeSeconds", path), values);
        }

        private static BJObject EffectToDom(EffectDefinition effect)
        {
            var dom = new BJObject();
            dom.Add("id", effect.Id);
            if (effect.LifetimeTurns > 0)
            {
                dom.Add("lifetimeTurns", effect.LifetimeTurns);
            }

            AddIf(dom, "persistent", effect.Persistent);
            if (effect.Anchor != "target")
            {
                dom.Add("anchor", effect.Anchor);
            }

            if (effect.Mover != null)
            {
                dom.Add("mover", BJValue.FromObject(PieceUseToDom(effect.Mover)));
            }

            if (effect.End != null)
            {
                dom.Add("end", BJValue.FromObject(PieceUseToDom(effect.End)));
            }

            if (effect.Tags.Count > 0)
            {
                dom.Add("tags", BJValue.FromArray(Names(ToArray(effect.Tags))));
            }

            if (effect.OwnerRemoval != null)
            {
                var removal = new BJObject();
                removal.Add("rangeCells", effect.OwnerRemoval.RangeCells);
                AddText(removal, "cue", effect.OwnerRemoval.Cue);
                dom.Add("ownerRemoval", BJValue.FromObject(removal));
            }

            if (effect.Params.Count > 0)
            {
                var parameters = new BJArray(effect.Params.Count);
                foreach (EffectParamDefinition parameter in effect.Params)
                {
                    var p = new BJObject();
                    p.Add("name", parameter.Name);
                    p.Add("type", parameter.Type);
                    if (parameter.Default.Kind != PieceArgsKind.Null)
                    {
                        p.Add("default", ArgsToDom(parameter.Default));
                    }

                    AddIf(p, "required", parameter.Required);
                    if (parameter.Roll > 0)
                    {
                        p.Add("roll", parameter.Roll);
                    }

                    AddIf(p, "countdown", parameter.Countdown);

                    parameters.Add(BJValue.FromObject(p));
                }

                dom.Add("params", BJValue.FromArray(parameters));
            }

            var phases = new BJArray(effect.Phases.Count);
            foreach (EffectPhaseDefinition phase in effect.Phases)
            {
                var p = new BJObject();
                if (phase.Wait != null)
                {
                    p.Add("wait", BJValue.FromObject(PieceUseToDom(phase.Wait)));
                    if (phase.WaitEveryTurns != 1)
                    {
                        p.Add("waitEveryTurns", phase.WaitEveryTurns);
                    }
                }

                var steps = new BJArray(phase.Steps.Count);
                foreach (EffectStepDefinition step in phase.Steps)
                {
                    var s = new BJObject();
                    s.Add("at", ArgsToDom(step.At));
                    if (step.Every > 0)
                    {
                        s.Add("every", step.Every);
                    }

                    if (step.Until >= 0)
                    {
                        s.Add("until", step.Until);
                    }

                    if (step.MaxHits > 0)
                    {
                        s.Add("maxHits", step.MaxHits);
                    }

                    if (step.EndsPhase)
                    {
                        s.Add("endsPhase", true);
                    }

                    AddPieceUse(s, step.Use);
                    steps.Add(BJValue.FromObject(s));
                }

                p.Add("steps", BJValue.FromArray(steps));
                phases.Add(BJValue.FromObject(p));
            }

            dom.Add("phases", BJValue.FromArray(phases));
            return dom;
        }

        private static EffectDefinition EffectFromDom(BJObject dom, string path, ContentTrust trust)
        {
            BJObject moverDom = DomFields.OptionalObject(dom, "mover", path);
            BJObject endDom = DomFields.OptionalObject(dom, "end", path);
            BJArray paramsDom = DomFields.OptionalArray(dom, "params", path);
            var parameters = new EffectParamDefinition[paramsDom?.Count ?? 0];
            for (int i = 0; i < parameters.Length; i++)
            {
                string p = DomFields.Index(DomFields.Path(path, "params"), i);
                BJObject pd = DomFields.AsObject(paramsDom[i], p);
                DomFields.CheckKeys(pd, p, trust, EffectParamKeys);
                PieceArgs fallback = pd.TryGetValue("default", out BJValue raw) ? ArgsFromDom(raw, DomFields.Path(p, "default")) : null;
                parameters[i] = Wrap(p, () => new EffectParamDefinition(DomFields.RequiredString(pd, "name", p), DomFields.RequiredString(pd, "type", p),
                    fallback, DomFields.OptionalBool(pd, "required", p, false), DomFields.OptionalInt(pd, "roll", p, 0, 0, int.MaxValue),
                    DomFields.OptionalBool(pd, "countdown", p, false)));
            }

            BJArray phasesDom = DomFields.RequiredArray(dom, "phases", path);
            var phases = new EffectPhaseDefinition[phasesDom.Count];
            for (int i = 0; i < phases.Length; i++)
            {
                string p = DomFields.Index(DomFields.Path(path, "phases"), i);
                BJObject pd = DomFields.AsObject(phasesDom[i], p);
                DomFields.CheckKeys(pd, p, trust, PhaseKeys);
                BJObject waitDom = DomFields.OptionalObject(pd, "wait", p);
                PieceUse wait = waitDom == null ? null : PieceUseFromDom(waitDom, DomFields.Path(p, "wait"), trust);
                BJArray stepsDom = DomFields.OptionalArray(pd, "steps", p);
                var steps = new EffectStepDefinition[stepsDom?.Count ?? 0];
                for (int s = 0; s < steps.Length; s++)
                {
                    string sp = DomFields.Index(DomFields.Path(p, "steps"), s);
                    BJObject sd = DomFields.AsObject(stepsDom[s], sp);
                    DomFields.CheckKeys(sd, sp, trust, StepKeys);
                    PieceArgs at = sd.TryGetValue("at", out BJValue atRaw) ? ArgsFromDom(atRaw, DomFields.Path(sp, "at")) : PieceArgs.Of(0);
                    PieceUse use = PieceUseFromDom(sd, sp, ContentTrust.Official);
                    steps[s] = Wrap(sp, () => new EffectStepDefinition(at, DomFields.OptionalInt(sd, "every", sp, 0, 0, int.MaxValue),
                        DomFields.OptionalInt(sd, "until", sp, -1, -1, int.MaxValue), DomFields.OptionalInt(sd, "maxHits", sp, 0, 0, int.MaxValue), use,
                        DomFields.OptionalBool(sd, "endsPhase", sp, false)));
                }

                phases[i] = Wrap(p, () => new EffectPhaseDefinition(steps, wait, DomFields.OptionalInt(pd, "waitEveryTurns", p, 1, 1, int.MaxValue)));
            }

            BJObject removalDom = DomFields.OptionalObject(dom, "ownerRemoval", path);
            EffectRemovalDefinition removal = null;
            if (removalDom != null)
            {
                string rp = DomFields.Path(path, "ownerRemoval");
                DomFields.CheckKeys(removalDom, rp, trust, RemovalKeys);
                removal = Wrap(rp, () => new EffectRemovalDefinition(DomFields.OptionalInt(removalDom, "rangeCells", rp, 0, 0, int.MaxValue),
                    DomFields.OptionalString(removalDom, "cue", rp, null)));
            }

            return new EffectDefinition(DomFields.RequiredString(dom, "id", path), DomFields.OptionalInt(dom, "lifetimeTurns", path, 0, 0, int.MaxValue),
                phases, parameters, DomFields.OptionalString(dom, "anchor", path, "target"),
                moverDom == null ? null : PieceUseFromDom(moverDom, DomFields.Path(path, "mover"), trust),
                endDom == null ? null : PieceUseFromDom(endDom, DomFields.Path(path, "end"), trust),
                DomFields.OptionalBool(dom, "persistent", path, false), Strings(dom, "tags", path), removal);
        }

        private static BJObject StatusToDom(StatusDefinition status)
        {
            var dom = new BJObject();
            dom.Add("id", status.Id);
            dom.Add("turns", status.Turns);
            if (status.Stacking != StatusStackingRule.Refresh)
            {
                dom.Add("stacking", StackingNames[(int)status.Stacking]);
            }

            AddText(dom, "cue", status.Cue);
            var modifiers = new BJArray(status.Modifiers.Count);
            foreach (StatusModifierDefinition modifier in status.Modifiers)
            {
                var m = new BJObject();
                m.Add("kind", modifier.Kind);
                if (modifier.Percent != 100)
                {
                    m.Add("percent", modifier.Percent);
                }

                if (modifier.Tags.Count > 0)
                {
                    m.Add("tags", BJValue.FromArray(Names(ToArray(modifier.Tags))));
                }

                modifiers.Add(BJValue.FromObject(m));
            }

            dom.Add("modifiers", BJValue.FromArray(modifiers));
            if (status.EndActions.Count > 0)
            {
                dom.Add("endActions", BJValue.FromArray(PieceUsesToDom(status.EndActions)));
            }

            return dom;
        }

        private static StatusDefinition StatusFromDom(BJObject dom, string path, ContentTrust trust)
        {
            BJArray modifiersDom = DomFields.OptionalArray(dom, "modifiers", path);
            var modifiers = new StatusModifierDefinition[modifiersDom?.Count ?? 0];
            for (int i = 0; i < modifiers.Length; i++)
            {
                string p = DomFields.Index(DomFields.Path(path, "modifiers"), i);
                BJObject md = DomFields.AsObject(modifiersDom[i], p);
                DomFields.CheckKeys(md, p, trust, ModifierKeys);
                modifiers[i] = Wrap(p, () => new StatusModifierDefinition(DomFields.RequiredString(md, "kind", p),
                    DomFields.OptionalInt(md, "percent", p, 100, 0, int.MaxValue), Strings(md, "tags", p)));
            }

            return new StatusDefinition(DomFields.RequiredString(dom, "id", path), Int(dom, "turns", path), modifiers,
                (StatusStackingRule)Name(StackingNames, DomFields.OptionalString(dom, "stacking", path, "refresh"), DomFields.Path(path, "stacking")),
                DomFields.OptionalString(dom, "cue", path, null), PieceUsesFromDom(dom, "endActions", path, trust));
        }

        private static BJObject ProjectileToDom(ProjectileDefinition projectile)
        {
            var dom = new BJObject();
            dom.Add("id", projectile.Id);
            dom.Add("speed", projectile.Speed);
            dom.Add("startHeight", projectile.StartHeight);
            dom.Add("aimHeight", projectile.AimHeight);
            if (projectile.Arc > 0)
            {
                dom.Add("arc", projectile.Arc);
            }

            AddText(dom, "cue", projectile.Cue);
            if (projectile.AimPullBack > 0)
            {
                dom.Add("aimPullBack", projectile.AimPullBack);
            }

            if (projectile.Flight != ProjectileFlight.Fireball)
            {
                dom.Add("flight", FlightNames[(int)projectile.Flight]);
            }

            if (projectile.Homing)
            {
                dom.Add("homing", true);
            }

            AddText(dom, "impact", projectile.Impact);
            AddText(dom, "escort", projectile.Escort);
            if (projectile.EscortSpread > 0)
            {
                dom.Add("escortSpread", projectile.EscortSpread);
            }

            return dom;
        }

        private static ProjectileDefinition ProjectileFromDom(BJObject dom, string path) =>
            new ProjectileDefinition(DomFields.RequiredString(dom, "id", path), Int(dom, "speed", path), Int(dom, "startHeight", path),
                Int(dom, "aimHeight", path), DomFields.OptionalInt(dom, "arc", path, 0, 0, int.MaxValue), DomFields.OptionalString(dom, "cue", path, null),
                DomFields.OptionalInt(dom, "aimPullBack", path, 0, 0, int.MaxValue), FlightOf(dom, path), DomFields.OptionalBool(dom, "homing", path, false),
                DomFields.OptionalString(dom, "impact", path, null), DomFields.OptionalString(dom, "escort", path, null),
                DomFields.OptionalInt(dom, "escortSpread", path, 0, 0, 65536));

        // Data names of ProjectileFlight, in value order.
        private static readonly string[] FlightNames = { "fireball", "straight" };

        private static ProjectileFlight FlightOf(BJObject dom, string path)
        {
            string name = DomFields.OptionalString(dom, "flight", path, FlightNames[0]);
            int index = Array.IndexOf(FlightNames, name);
            if (index < 0)
            {
                throw new ContentFormatException(path + ".flight", "unknown flight \"" + name + "\" (fireball, straight)");
            }

            return (ProjectileFlight)index;
        }

        private static BJObject DeathToDom(DeathDefinition death)
        {
            var dom = new BJObject();
            dom.Add("id", death.Id);
            dom.Add("turns", death.Turns);
            AddText(dom, "pose", death.Pose);
            AddText(dom, "cue", death.Cue);
            AddIf(dom, "leavesBody", death.LeavesBody);
            AddText(dom, "then", death.Then);
            AddIf(dom, "thrown", death.Thrown);
            AddText(dom, "afloat", death.Afloat);
            AddIf(dom, "soul", death.Soul);
            AddIf(dom, "hold", death.Hold);
            if (death.Rise != 0)
            {
                dom.Add("rise", death.Rise);
            }

            if (death.Fade != 0)
            {
                dom.Add("fade", death.Fade);
            }

            AddText(dom, "fallback", death.Fallback);
            if (death.FallbackSpin != 0)
            {
                dom.Add("fallbackSpin", death.FallbackSpin);
            }

            AddIf(dom, "hidden", death.Hidden);
            AddText(dom, "waterEffect", death.WaterEffect);
            if (death.DropWood != 0)
            {
                dom.Add("dropWood", death.DropWood);
            }

            AddIf(dom, "reborn", death.Reborn);
            if (death.PoseDelay != 0)
            {
                dom.Add("poseDelay", death.PoseDelay);
            }

            AddIf(dom, "ground", death.Ground);
            if (death.FramesPerSecond != 0)
            {
                dom.Add("framesPerSecond", death.FramesPerSecond);
            }

            return dom;
        }

        private static DeathDefinition DeathFromDom(BJObject dom, string path) =>
            new DeathDefinition(DomFields.RequiredString(dom, "id", path), Int(dom, "turns", path), DomFields.OptionalString(dom, "pose", path, null),
                DomFields.OptionalString(dom, "cue", path, null), DomFields.OptionalBool(dom, "leavesBody", path, false),
                DomFields.OptionalString(dom, "then", path, null), DomFields.OptionalBool(dom, "thrown", path, false),
                DomFields.OptionalString(dom, "afloat", path, null), DomFields.OptionalBool(dom, "soul", path, false),
                DomFields.OptionalBool(dom, "hold", path, false), DomFields.OptionalInt(dom, "rise", path, 0, 0, short.MaxValue), DomFields.OptionalInt(dom, "fade", path, 0, 0, 255),
                DomFields.OptionalString(dom, "fallback", path, null), DomFields.OptionalInt(dom, "fallbackSpin", path, 0, -2048, 2048),
                DomFields.OptionalBool(dom, "hidden", path, false), DomFields.OptionalString(dom, "waterEffect", path, null),
                DomFields.OptionalInt(dom, "dropWood", path, 0, 0, short.MaxValue), DomFields.OptionalBool(dom, "reborn", path, false),
                DomFields.OptionalInt(dom, "poseDelay", path, 0, 0, short.MaxValue), DomFields.OptionalBool(dom, "ground", path, false),
                DomFields.OptionalInt(dom, "framesPerSecond", path, 0, 0, short.MaxValue));

        private static void AddPieceSections(BJObject root, GameDefinitions definitions)
        {
            AddSection(root, "effects", definitions.Effects, EffectToDom);
            AddSection(root, "statuses", definitions.Statuses, StatusToDom);
            AddSection(root, "projectiles", definitions.Projectiles, ProjectileToDom);
            AddSection(root, "deaths", definitions.Deaths, DeathToDom);
            root.Add("spellRules", BJValue.FromObject(RuleSetToDom(definitions.SpellRules)));
            root.Add("armageddon", BJValue.FromObject(ArmageddonToDom(definitions.Armageddon)));
        }

        private static void AddSection<T>(BJObject root, string key, IReadOnlyList<T> items, Func<T, BJObject> toDom)
        {
            if (items.Count == 0)
            {
                return;
            }

            var array = new BJArray(items.Count);
            foreach (T item in items)
            {
                array.Add(BJValue.FromObject(toDom(item)));
            }

            root.Add(key, BJValue.FromArray(array));
        }

        private static void AddIf(BJObject dom, string key, bool value)
        {
            if (value)
            {
                dom.Add(key, true);
            }
        }

        private static void AddText(BJObject dom, string key, string value)
        {
            if (value != null)
            {
                dom.Add(key, value);
            }
        }

        private static string[] ToArray(IReadOnlyList<string> list)
        {
            var array = new string[list.Count];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = list[i];
            }

            return array;
        }
    }
}
