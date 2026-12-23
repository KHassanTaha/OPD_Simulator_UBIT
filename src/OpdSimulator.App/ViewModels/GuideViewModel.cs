namespace OpdSimulator.App.ViewModels;

using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using OpdSimulator.App.Services;

/// <summary>
/// The in-program user guide (AGENTS §17.1): an overlay whose left column lists
/// the sections (searchable) and whose right column renders the selected
/// section. Content comes from the embedded copy of docs/USER_MANUAL.md, so the
/// guide cannot drift from the manual (drift guarded by a test).
/// </summary>
public partial class GuideViewModel : ObservableObject
{
    private const string EmbeddedMarkdown =
        "OpdSimulator.App.Assets.UserManual.md";

    private readonly IReadOnlyList<GuideSection> _allSections;

    /// <summary>
    /// Maps the short anchors carried by config-panel "?" icons onto the manual
    /// section that explains them (AGENTS §17.1). Several controls share one
    /// section on purpose: the manual explains the fields in groups, not one
    /// heading per input. The value is a section-id fragment so a numbered
    /// heading can be renumbered without breaking the deep links.
    /// </summary>
    private static readonly Dictionary<string, string> AnchorSections =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["data-source"] = "loading-real-data",
            ["historical-server-counts"] = "loading-real-data",
            ["inter-arrival-distribution"] = "config-fields-explained",
            ["arrival-spread"] = "config-fields-explained",
            ["default-service-family"] = "config-fields-explained",
            ["stage-service-distribution"] = "config-fields-explained",
            ["stage-model"] = "config-fields-explained",
            ["stage-shape"] = "config-fields-explained",
            ["stage-spread"] = "config-fields-explained",
            ["stage-std-dev"] = "config-fields-explained",
            ["arrival-rate"] = "config-fields-explained",
            ["manual-lambda"] = "config-fields-explained",
            ["manual-mu"] = "config-fields-explained",
            ["stage-mu"] = "config-fields-explained",
            ["servers"] = "config-fields-explained",
            ["p-exit"] = "config-fields-explained",
            ["significance-level"] = "config-fields-explained",
            ["observation-window"] = "config-fields-explained",
            ["stage-count"] = "config-fields-explained",
            ["start-day"] = "config-fields-explained",
            ["days"] = "step-by-step",
            ["daily-cap"] = "config-fields-explained",
            ["duration"] = "config-fields-explained",
            ["horizon-minutes"] = "config-fields-explained",
            ["random-seed"] = "config-fields-explained",
            ["trace-level"] = "config-fields-explained",
            ["analytical-model"] = "reading-the-results",
            ["queue-length-chart"] = "reading-the-results",
            ["waiting-time-histogram"] = "reading-the-results",
            ["collapsible-section"] = "the-main-screen",
            ["presets"] = "presets",
        };

    /// <summary>Creates the guide state from a markdown document.</summary>
    /// <param name="markdown">The manual text to present.</param>
    public GuideViewModel(string markdown)
    {
        // The changelog records repository history, not help content, so the
        // guide omits it from both the section list and search results.
        _allSections = GuideMarkdown.ParseSections(markdown)
            .Where(section => !IsChangelog(section))
            .ToArray();
        foreach (var section in _allSections)
        {
            SectionTitles.Add(section.Title);
        }
        Selected = _allSections.FirstOrDefault();
    }

    /// <summary>Loads the guide from the embedded USER_MANUAL.md resource.</summary>
    public static GuideViewModel FromEmbedded()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(EmbeddedMarkdown);
        if (stream is null)
        {
            return new GuideViewModel("# User Manual\n\nThe embedded manual could not be loaded.");
        }
        using var reader = new StreamReader(stream);
        return new GuideViewModel(reader.ReadToEnd());
    }

    /// <summary>Gets the section titles for the section list column.</summary>
    public ObservableCollection<string> SectionTitles { get; } = new();

    /// <summary>Gets or sets the section currently displayed.</summary>
    [ObservableProperty]
    private GuideSection? _selected;

    /// <summary>Gets or sets the selected section title (what the ListBox binds).</summary>
    [ObservableProperty]
    private string? _selectedTitle;

    /// <summary>Keeps <see cref="Selected"/> aligned with the list selection.</summary>
    partial void OnSelectedTitleChanged(string? value)
    {
        if (value is not null)
        {
            Selected = _allSections.FirstOrDefault(s => s.Title == value);
        }
    }

    /// <summary>Keeps <see cref="SelectedTitle"/> aligned when the section is chosen in code.</summary>
    partial void OnSelectedChanged(GuideSection? value)
    {
        if (value is not null)
        {
            SelectedTitle = value.Title;
        }
    }

    /// <summary>Gets or sets the search query filtering both list and body.</summary>
    [ObservableProperty]
    private string? _searchText;

    /// <summary>Selects the section with the given anchor id, if present.</summary>
    public bool TryOpenAnchor(string? anchor)
    {
        if (string.IsNullOrEmpty(anchor))
        {
            return false;
        }
        var section = _allSections.FirstOrDefault(s => s.Id == anchor);
        if (section is null && AnchorSections.TryGetValue(anchor, out string? fragment))
        {
            section = _allSections.FirstOrDefault(
                s => s.Id.Contains(fragment, StringComparison.OrdinalIgnoreCase));
        }
        if (section is null)
        {
            return false;
        }
        SearchText = string.Empty;
        Selected = section;
        return true;
    }

    private static bool IsChangelog(GuideSection section)
        => section.Title.EndsWith("Changelog", StringComparison.OrdinalIgnoreCase);

    partial void OnSearchTextChanged(string? value)
    {
        // Re-filter the section list; keep the selection unless it fell out.
        var filtered = GuideMarkdown.Search(_allSections, value);
        SectionTitles.Clear();
        foreach (var section in filtered)
        {
            SectionTitles.Add(section.Title);
        }
        if (Selected is not null && filtered.All(s => s.Id != Selected.Id) && filtered.Count > 0)
        {
            Selected = filtered[0];
        }
    }
}