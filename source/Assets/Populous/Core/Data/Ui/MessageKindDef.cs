using System;
using System.Collections.Generic;

namespace Populous.Data.Ui
{
    /// <summary>One message kind of <c>messages.json</c> (an open list: mods add kinds).</summary>
    public sealed class MessageKindDef
    {
        /// <summary>Name (narrative, objective, information, spell, battle, worship, return, preach, shots, …).</summary>
        public string Id = string.Empty;

        /// <summary>What the icon shows.</summary>
        public MessageIconMode IconMode;

        /// <summary>The HUD sprite (<see cref="MessageIconMode.Sprite"/>).</summary>
        public string Sprite;

        /// <summary>The letter (<see cref="MessageIconMode.Letter"/>; also the original's debug letter).</summary>
        public char Letter;

        /// <summary>The original text id of its tooltip (954–960).</summary>
        public int Tooltip;

        /// <summary>The tooltip adds the first line of the message's text and its age (plan F13.11.7b, E6).</summary>
        public bool TooltipPreview;

        /// <summary>World updates it lives (0 = until deleted).</summary>
        public int Lifetime;

        /// <summary>Its lifetime is the spell's (<c>announceTurns</c>).</summary>
        public bool PerSpell;

        /// <summary>Most of this kind at once (0 = no cap); a new one evicts the oldest.</summary>
        public int Cap;

        /// <summary>Icon height, virtual pixels.</summary>
        public int Height = 24;

        /// <summary>Start speed of the fall, /480 of the screen per frame (the original's units).</summary>
        public int Speed = 8;

        /// <summary>Bounce, /256 of the landing speed kept.</summary>
        public int Bounce = 100;

        /// <summary>Fight alert group (1 battle, 2 preach, 3 shots; 0 none).</summary>
        public int FightGroup;

        /// <summary>Behaviour.</summary>
        public MessageFlags Flags;
    }
}
