namespace Populous.Core.Inspection
{
    /// <summary>
    /// What an inspector view shows and how it reacts (the AI inspector, later the level editor): four sheets the view asks
    /// for a few times a second (toolbar, tabs, header, body), a search text, and the actions its items carry. The view
    /// knows nothing of what is inspected; the source knows nothing of how it is drawn.
    /// </summary>
    public interface IInspectionSource
    {
        /// <summary>True when there is something to show.</summary>
        bool IsAvailable { get; }

        /// <summary>True when the open tab has a search box.</summary>
        bool Searchable { get; }

        /// <summary>The search text of the open tab.</summary>
        string Search { get; set; }

        /// <summary>Fills the toolbar: subjects to pick and switches (choices and buttons).</summary>
        void BuildBar(InspectionSheet sheet);

        /// <summary>Fills the tabs (choices with badges).</summary>
        void BuildTabs(InspectionSheet sheet);

        /// <summary>Fills the header of the inspected subject.</summary>
        void BuildHeader(InspectionSheet sheet);

        /// <summary>Fills the open tab.</summary>
        void BuildBody(InspectionSheet sheet);

        /// <summary>An item or link was used (its action and argument).</summary>
        void Activate(int action, int arg);

        /// <summary>An edit box was submitted with <paramref name="text"/>.</summary>
        void Submit(int action, int arg, string text);
    }
}
