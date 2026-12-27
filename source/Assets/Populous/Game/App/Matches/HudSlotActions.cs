using Populous.Data.Audio;
using Populous.Simulation.Commands;
using Populous.Simulation.Commands.Selection;
using Populous.Simulation.Entities;
using Populous.Simulation.Selection;
using Populous.Simulation.Tribes;
using Populous.UI.Hud;
using Populous.UI.Hud.Panel;
using Populous.UI.Slots;
using Populous.UI.Slots.Sources;

namespace Populous.App.Matches
{
    /// <summary>
    /// Turns the side panel's presses into game actions (plan F13.4): the followers page and the per-type counts become
    /// <c>selection.query</c> commands that add to the selection (left one more each press, Ctrl five more, Shift all; local
    /// mode = near the view point; the totals cell and a row header: any type) or a camera
    /// zoom (right, <see cref="Populous.UI.Hud.Ports.ISelectionPort.ZoomToNextOfType"/>); the selected row deselects
    /// (<see cref="Populous.UI.Hud.Ports.ISelectionPort.DeselectOfType"/>). The shaman portrait selects or zooms to her
    /// (<see cref="Populous.UI.Hud.Ports.ISelectionPort.SelectShaman"/>, inside a building too). Spells and buildings go to the
    /// match's own handler (<see cref="Game"/>: spell mode, build mode, camera).
    /// </summary>
    public sealed class HudSlotActions : ISlotActions
    {
        private readonly FollowerSlotSource _followers;

        /// <summary>Actions over <paramref name="followers"/> (the followers page source the panel uses).</summary>
        public HudSlotActions(FollowerSlotSource followers) => _followers = followers;

        /// <summary>The bound HUD (commands, ports, world); null between matches.</summary>
        public HudContext Context { get; set; }

        /// <summary>The origin of the local player's commands.</summary>
        public CommandOrigin Origin { get; set; }

        /// <summary>Spells and buildings (the match's input), or null.</summary>
        public ISlotActions Game { get; set; }

        /// <inheritdoc/>
        public void Press(string source, int item, SlotAction action)
        {
            HudContext context = Context;
            if (context != null && (action & (SlotAction.Primary | SlotAction.Secondary)) != 0)
            {
                // A building button 0x60, a spell button 0x73, any other 0x6a.
                context.Sounds.Play(source == BuildingSlotSource.SourceKind ? UiSound.BuildingButton
                    : source == SpellSlotSource.SourceKind ? UiSound.SpellButton : UiSound.Click);
            }

            switch (source)
            {
                case FollowerSlotSource.SourceKind:
                    if (context != null && _followers != null && _followers.ItemOf(context, item, out int type, out int bucket))
                    {
                        Followers(context, type, bucket, action);
                    }

                    return;
                case SidePanelPresenter.TypeSource:
                    if (context != null)
                    {
                        Followers(context, item, SelectByQueryCommand.AnyBucket, action);
                    }

                    return;
                case SidePanelPresenter.TotalSource:
                    if (context != null)
                    {
                        Followers(context, SelectByQueryCommand.AnyType, SelectByQueryCommand.AnyBucket, action);
                    }

                    return;
                case SidePanelPresenter.ShamanSource:
                    if ((action & SlotAction.Secondary) != 0)
                    {
                        context?.Selection?.ZoomToShaman(Origin.Tribe);
                    }
                    else if ((action & SlotAction.Primary) != 0)
                    {
                        context?.Selection?.SelectShaman(Origin.Tribe);
                    }

                    return;
                default:
                    Game?.Press(source, item, action);
                    return;
            }
        }

        // type = unit definition index or SelectByQueryCommand.AnyType (no zoom, no deselect).
        private void Followers(HudContext context, int type, int bucket, SlotAction action)
        {
            bool any = type == SelectByQueryCommand.AnyType;
            if ((action & SlotAction.Secondary) != 0)
            {
                if (!any)
                {
                    context.Selection?.ZoomToNextOfType(Origin.Tribe, DefinitionIndex.FromInt(type));
                }

                return;
            }

            if ((action & SlotAction.Primary) == 0)
            {
                return;
            }

            bool all = (action & SlotAction.Shift) != 0;
            if (bucket == (int)FollowerBucket.Selected)
            {
                if (!any)
                {
                    context.Selection?.DeselectOfType(Origin.Tribe, DefinitionIndex.FromInt(type), all ? 0 : 1);
                }

                return;
            }

            bool five = (action & SlotAction.Ctrl) != 0;
            FollowerRadius local = context.World?.LocalArea as FollowerRadius;
            var command = new SelectByQueryCommand(type, bucket, all ? 0 : five ? 5 : 1, SelectionMode.Add,
                local != null, local != null ? local.Centre : default);
            context.Commands?.Submit(command, Origin);
        }
    }
}
