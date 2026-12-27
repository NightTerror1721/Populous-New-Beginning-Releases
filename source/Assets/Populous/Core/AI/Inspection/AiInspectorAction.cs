namespace Populous.AI.Inspection
{
    /// <summary>What an item of the AI inspector does when used (the item's argument says on what).</summary>
    public enum AiInspectorAction
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Observe another tribe (arg: raw tribe id).</summary>
        Observe = 1,

        /// <summary>Switch the observed tribe's AI on or off.</summary>
        ToggleAi = 2,

        /// <summary>Switch trace recording on or off.</summary>
        ToggleTrace = 3,

        /// <summary>Map overlay mode (arg: 0 off, 1 influence, 2 tasks, 3 plan).</summary>
        Overlay = 4,

        /// <summary>Influence layer of the overlay (arg: layer, −1 = control).</summary>
        OverlayLayer = 5,

        /// <summary>Open a tab (arg: <see cref="AiInspectorSection"/>).</summary>
        Section = 6,

        /// <summary>Pick a parameter (arg: catalog index; the picked one again closes it) and open the parameters tab.</summary>
        SelectParameter = 7,

        /// <summary>Show only the parameters set above their default.</summary>
        ChangedOnly = 8,

        /// <summary>Set a parameter on the Script layer (arg: index; the typed text is the value).</summary>
        SetParameter = 9,

        /// <summary>Clear a parameter's Script layer (arg: index).</summary>
        ResetParameter = 10,

        /// <summary>Copy a parameter as level JSON (arg: index).</summary>
        CopyJson = 11,

        /// <summary>Copy a parameter as Lua (arg: index).</summary>
        CopyLua = 12,

        /// <summary>Copy every Script-layer parameter as level JSON.</summary>
        CopyAllJson = 13,

        /// <summary>Copy every Script-layer parameter as Lua.</summary>
        CopyAllLua = 14,

        /// <summary>Filter the tasks tab (arg: <see cref="AiTaskFilter"/>).</summary>
        TaskFilter = 15,

        /// <summary>Filter the log (arg: <see cref="AiLogFilter"/>).</summary>
        LogFilter = 16,

        /// <summary>Switch a module on or off (arg: module id).</summary>
        ToggleModule = 17,
    }
}
