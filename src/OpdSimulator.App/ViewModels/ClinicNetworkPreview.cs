namespace OpdSimulator.App.ViewModels;

/// <summary>A configured node in the welcome screen's serial flow.</summary>
/// <param name="Name">Actual configured stage or boundary name.</param>
/// <param name="Detail">Server count or boundary description.</param>
/// <param name="HasNext">Whether an arrow continues to the next node.</param>
public sealed record ClinicNetworkNode(string Name, string Detail, bool HasNext);

/// <summary>Immutable snapshot of the form's network and resolved routing.</summary>
/// <param name="Nodes">Ordered flow nodes.</param>
/// <param name="Routing">Resolved probabilistic routes or reason they are pending.</param>
public sealed record ClinicNetworkPreview(IReadOnlyList<ClinicNetworkNode> Nodes, string Routing);
