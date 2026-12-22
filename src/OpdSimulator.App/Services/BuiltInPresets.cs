namespace OpdSimulator.App.Services;

/// <summary>
/// Ready-made presets shipped with the application so a first-time user can
/// explore the simulator without building a configuration from scratch.
/// Each one is self-contained (manual parameters, no data file required) and
/// produces a valid, stable run. Seeded once per preset directory by
/// <see cref="PresetStore.EnsureDefaultPresets"/>; a user may edit, rename or
/// delete them afterwards like any other preset.
/// </summary>
public static class BuiltInPresets
{
    /// <summary>Marker file written after the defaults have been seeded once.</summary>
    public const string MarkerFileName = ".defaults-seeded-v1";

    /// <summary>
    /// Creates fresh instances of every built-in preset. Called only by the
    /// seeding pass, which saves each one that does not already exist.
    /// </summary>
    /// <returns>The built-in presets in dropdown order.</returns>
    public static IReadOnlyList<Preset> Create() => new[]
    {
        StandardClinicDay(),
        SingleStageClinic(),
        BusyClinicDay(),
        FiveDayClinicWeek(),
        DiagnosticTrace(),
    };

    private static Preset StandardClinicDay() => new()
    {
        Name = "Standard Clinic Day",
        Config = ThreeStageConfig(lambda: "0.2", pExit: "0.4", pBypass: "0.1"),
    };

    private static Preset SingleStageClinic()
    {
        var config = ThreeStageConfig(lambda: "0.25");
        config.StageCount = "1";
        config.Stages = new[]
        {
            Stage("Clinic", servers: "1", mu: "0.5"),
        };
        config.PExit = null;
        config.PBypass = null;
        config.RunMode = "ClinicDay";

        return new Preset { Name = "Single-Stage Clinic", Config = config };
    }

    private static Preset BusyClinicDay()
    {
        var config = ThreeStageConfig(lambda: "0.45", pExit: "0.3", pBypass: "0.1");
        config.RunMode = "ClinicDay";

        return new Preset { Name = "Busy Clinic Day", Config = config };
    }

    private static Preset FiveDayClinicWeek()
    {
        var config = ThreeStageConfig(lambda: "0.2", pExit: "0.4", pBypass: "0.1");
        config.RunMode = "MultiDay";
        config.Days = "5";
        config.StartDay = "Monday";
        config.DailyCap = "85";

        return new Preset { Name = "Five-Day Clinic Week", Config = config };
    }

    private static Preset DiagnosticTrace()
    {
        var config = ThreeStageConfig(lambda: "0.2", pExit: "0.4", pBypass: "0.1");
        config.RunMode = "DiagnosticTrace";
        config.Duration = "OneHour";
        config.TraceLevel = "Debug";
        config.AdvancedOptional = true;

        return new Preset { Name = "Diagnostic Trace — One Hour", Config = config };
    }

    private static PresetConfig ThreeStageConfig(
        string lambda,
        string? pExit = "0.4",
        string? pBypass = "0.1") => new()
    {
        SourceMode = "EnterManually",
        ParameterMode = "RateWise",
        TimeUnit = "Minutes",
        InterArrivalDistribution = "Exponential",
        DefaultStageServiceFamily = "Exponential",
        DefaultStageArrivalFamily = "Exponential",
        ManualLambda = lambda,
        ManualMuPerStage = "",
        PExit = pExit,
        PBypass = pBypass,
        SignificanceLevel = "0.05",
        StageCount = "3",
        Stages = new[]
        {
            Stage("Reception", servers: "1", mu: "0.5"),
            Stage("Screening", servers: "2", mu: "0.25"),
            Stage("Doctor", servers: "3", mu: "0.2"),
        },
        RunMode = "ClinicDay",
        Days = "5",
        DailyCap = "85",
        StartDay = "Monday",
        Duration = "OneHour",
        CustomMinutes = "10000",
        RandomSeed = "42",
        TraceLevel = "Detailed",
        ParametersOptional = true,
        AdvancedOptional = false,
    };

    private static PresetStage Stage(string name, string servers, string mu) => new()
    {
        Name = name,
        Servers = servers,
        Mu = mu,
        ServiceFamily = "Exponential",
        ArrivalFamily = "Exponential",
    };
}
