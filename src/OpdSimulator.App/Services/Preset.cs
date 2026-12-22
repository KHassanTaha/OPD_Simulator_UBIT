namespace OpdSimulator.App.Services;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// The on-disk JSON document for a saved configuration preset (FR-UI-19).
/// Field structure follows AGENTS §17.2: mandatory <see cref="SchemaVersion"/>
/// (checked on load), a typed <c>config</c> object (unknown fields ignored,
/// forward-compatible), the data-file reference and the pure-UI
/// <c>view</c> preferences.
/// </summary>
public sealed class Preset
{
    /// <summary>Current schema version; loads of any other version are refused.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Mandated schema version — must equal <see cref="CurrentSchemaVersion"/>.</summary>
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Presentable preset name (the sanitised file base name).</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Creation time, UTC ISO-8601.</summary>
    [JsonPropertyName("createdUtc")]
    public string? CreatedUtc { get; set; }

    /// <summary>Last modification time, UTC ISO-8601.</summary>
    [JsonPropertyName("modifiedUtc")]
    public string? ModifiedUtc { get; set; }

    /// <summary>The typed configuration fields (round-trips the config panel).</summary>
    [JsonPropertyName("config")]
    public PresetConfig? Config { get; set; }

    /// <summary>Optional data-file path referenced by the preset.</summary>
    [JsonPropertyName("dataFile")]
    public string? DataFile { get; set; }

    /// <summary>Optional pure-UI preferences (widget visibility, collapsed sections).</summary>
    [JsonPropertyName("view")]
    public PresetView? View { get; set; }

    /// <summary>
    /// Stores any unknown/extra JSON fields so a newer schema version's fields
    /// survive a save round-trip instead of being silently dropped.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtraData { get; set; }
}

/// <summary>
/// Typed <c>config</c> section of a <see cref="Preset"/>. Every value is the
/// config panel's raw text or enum name, so a save/load round-trip is lossless
/// and no conversion is duplicated in the store. Unknown fields are kept via
/// <see cref="Extra"/> so newer schema fields survive a round-trip.
/// </summary>
public sealed class PresetConfig
{
    /// <summary>Data-source mode: "FitFromData" or "EnterManually".</summary>
    [JsonPropertyName("sourceMode")]
    public string? SourceMode { get; set; }

    /// <summary>Parameter interpretation: "RateWise" or "MeanWise".</summary>
    [JsonPropertyName("parameterMode")]
    public string? ParameterMode { get; set; }

    /// <summary>Input time unit enum name (Minutes, Hours, …).</summary>
    [JsonPropertyName("timeUnit")]
    public string? TimeUnit { get; set; }

    /// <summary>Fitting family for inter-arrival times, e.g. "Exponential".</summary>
    [JsonPropertyName("interArrivalDistribution")]
    public string? InterArrivalDistribution { get; set; }

    /// <summary>Raw arrival-spread text (shape/σ/width, depending on the family).</summary>
    [JsonPropertyName("arrivalSpread")]
    public string? ArrivalSpread { get; set; }

    /// <summary>Service family stamped onto newly created stage rows.</summary>
    [JsonPropertyName("defaultStageServiceFamily")]
    public string? DefaultStageServiceFamily { get; set; }

    /// <summary>Arrival family stamped onto newly created stage rows.</summary>
    [JsonPropertyName("defaultStageArrivalFamily")]
    public string? DefaultStageArrivalFamily { get; set; }

    /// <summary>Raw manual λ text.</summary>
    [JsonPropertyName("manualLambda")]
    public string? ManualLambda { get; set; }

    /// <summary>Raw comma-list μ fallback text (fit mode).</summary>
    [JsonPropertyName("manualMuPerStage")]
    public string? ManualMuPerStage { get; set; }

    /// <summary>Raw p_exit text, or null to derive it.</summary>
    [JsonPropertyName("pExit")]
    public string? PExit { get; set; }

    /// <summary>Raw p_bypass text, or null to derive it.</summary>
    [JsonPropertyName("pBypass")]
    public string? PBypass { get; set; }

    /// <summary>Raw significance-level text.</summary>
    [JsonPropertyName("significanceLevel")]
    public string? SignificanceLevel { get; set; }

    /// <summary>Raw stage-count text (kept for display; the list is authoritative).</summary>
    /// <summary>Whether patient priorities are enabled.</summary>
    public bool PriorityEnabled { get; set; }
    /// <summary>Relative priority weights.</summary>
    public string? PriorityWeights { get; set; }
    /// <summary>Whether to use imported frequencies.</summary>
    public bool ImportPriorityWeights { get; set; }

    [JsonPropertyName("stageCount")]
    public string? StageCount { get; set; }

    /// <summary>Per-stage rows in flow order.</summary>
    [JsonPropertyName("stages")]
    public IReadOnlyList<PresetStage>? Stages { get; set; }

    /// <summary>Run mode enum name: "ClinicDay", "MultiDay" or "DiagnosticTrace".</summary>
    [JsonPropertyName("runMode")]
    public string? RunMode { get; set; }

    /// <summary>Raw operating-days text (multi-day mode).</summary>
    [JsonPropertyName("days")]
    public string? Days { get; set; }

    /// <summary>Raw daily-cap text, or null for unlimited.</summary>
    [JsonPropertyName("dailyCap")]
    public string? DailyCap { get; set; }

    /// <summary>Weekday name of day block 0, e.g. "Monday".</summary>
    [JsonPropertyName("startDay")]
    public string? StartDay { get; set; }

    /// <summary>Diagnostic duration preset enum name.</summary>
    [JsonPropertyName("duration")]
    public string? Duration { get; set; }

    /// <summary>Raw custom arrival-window minutes text.</summary>
    [JsonPropertyName("customMinutes")]
    public string? CustomMinutes { get; set; }

    /// <summary>Raw random-seed text.</summary>
    [JsonPropertyName("randomSeed")]
    public string? RandomSeed { get; set; }

    /// <summary>Trace level name.</summary>
    [JsonPropertyName("traceLevel")]
    public string? TraceLevel { get; set; }

    /// <summary>Whether the optional Parameters section is switched on.</summary>
    [JsonPropertyName("parametersOptional")]
    public bool? ParametersOptional { get; set; }

    /// <summary>Whether the optional Advanced section is switched on.</summary>
    [JsonPropertyName("advancedOptional")]
    public bool? AdvancedOptional { get; set; }

    /// <summary>Stores unknown config fields (forward compatibility).</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>One stage row inside a preset (name, servers, μ, families).</summary>
public sealed class PresetStage
{
    /// <summary>Whether a file-backed service rate was manually overridden.</summary>
    [JsonPropertyName("manualRate")]
    public bool? ManualRate { get; set; }

    /// <summary>Service standard deviation in the chosen time unit.</summary>
    [JsonPropertyName("serviceStdDev")]
    public string? ServiceStdDev { get; set; }

    /// <summary>Dimensionless gamma shape.</summary>
    [JsonPropertyName("serviceShape")]
    public string? ServiceShape { get; set; }

    /// <summary>Uniform half-width in the chosen time unit.</summary>
    [JsonPropertyName("serviceSpread")]
    public string? ServiceSpread { get; set; }

    /// <summary>Queue discipline name; absent in legacy presets.</summary>
    public string? Discipline { get; set; }

    /// <summary>Stage name in flow order.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>Raw servers-count text.</summary>
    [JsonPropertyName("servers")]
    public string? Servers { get; set; }

    /// <summary>Raw manual μ text.</summary>
    [JsonPropertyName("mu")]
    public string? Mu { get; set; }

    /// <summary>Service family enum name.</summary>
    [JsonPropertyName("serviceFamily")]
    public string? ServiceFamily { get; set; }

    /// <summary>Arrival family enum name (the row's record of intent).</summary>
    [JsonPropertyName("arrivalFamily")]
    public string? ArrivalFamily { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>Pure-UI preferences stored alongside the config (AGENTS §17.2).</summary>
public sealed class PresetView
{
    /// <summary>Widget keys shown in the results panel.</summary>
    [JsonPropertyName("visibleWidgets")]
    public IReadOnlyList<string>? VisibleWidgets { get; set; }

    /// <summary>Collapsible-section session keys currently collapsed.</summary>
    [JsonPropertyName("collapsedSections")]
    public IReadOnlyList<string>? CollapsedSections { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
