namespace OpdSimulator.App.Services;

using OpdSimulator.App.Models;
using OpdSimulator.App.ViewModels;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;
using OpdSimulator.Data.Parameters;

/// <summary>
/// Translates between a live <see cref="ConfigPanelViewModel"/> and the
/// serialisable <see cref="PresetConfig"/> (FR-UI-19). Keeping the translation
/// here, not in the store, means the store stays a pure file layer and the
/// mapping is unit-testable without touching the disk.
/// </summary>
public static class PresetMapping
{
    /// <summary>Reads the current panel state into a preset config.</summary>
    /// <param name="config">The configuration panel to read.</param>
    /// <returns>A lossless snapshot of the panel's inputs.</returns>
    public static PresetConfig Capture(ConfigPanelViewModel config)
    {
        ArgumentNullException.ThrowIfNull(config);

        return new PresetConfig
        {
            SourceMode = config.SourceMode.ToString(),
            ParameterMode = config.ParameterMode.ToString(),
            TimeUnit = config.TimeUnit.ToString(),
            InterArrivalDistribution = config.InterArrivalDistribution,
            ArrivalSpread = config.ArrivalSpread.Value,
            ArrivalGenerationMethod = config.ArrivalGenerationMethod.ToString(),
            DefaultStageServiceFamily = config.DefaultStageServiceFamily.ToString(),
            DefaultStageArrivalFamily = config.DefaultStageArrivalFamily.ToString(),
            ManualLambda = config.ManualLambda.Value,
            ManualMuPerStage = config.ManualMuPerStage.Value,
            PExit = config.PExit.Value,
            PriorityEnabled = config.PriorityEnabled,
            PriorityWeights = config.PriorityWeights,
            ImportPriorityWeights = config.ImportPriorityWeights,
            StageCount = config.StageRows.Count.ToString(),
            Stages = config.StageRows.Select(row => new PresetStage
            {
                Discipline = row.Discipline.ToString(),
                Name = row.StageName,
                Servers = row.Servers.Value,
                Mu = row.MuValue,
                ManualRate = row.MuProvenance == MuProvenance.UserSet,
                ServiceStdDev = row.ServiceStdDev,
                ServiceShape = row.ServiceShape,
                ServiceSpread = row.ServiceSpread,
                ServiceFamily = row.ServiceFamily.ToString(),
                ArrivalFamily = row.ArrivalFamily.ToString(),
            }).ToArray(),
            RunMode = config.IsSingleDay ? "ClinicDay"
                : config.IsMultiDay ? "MultiDay"
                : "DiagnosticTrace",
            Days = config.Days.Value,
            StartDay = config.StartDay,
            Duration = config.Duration.ToString(),
            CustomMinutes = config.CustomMinutes.Value,
            RandomSeed = config.Seed.Value,
            TraceLevel = config.TraceLevel,
            ParametersOptional = config.ParametersIsOptionalEnabled,
            AdvancedOptional = config.AdvancedIsOptionalEnabled,
        };
    }

    /// <summary>Writes a preset config back onto the panel.</summary>
    /// <param name="saved">The preset config to apply.</param>
    /// <param name="config">The configuration panel to update.</param>
    public static void Apply(PresetConfig saved, ConfigPanelViewModel config)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(config);

        if (saved.Stages is { Count: > 3 } || (int.TryParse(saved.StageCount, out int count) && count > 3))
            throw new PresetException("This preset contains more than three stages. Its saved data has been preserved; edit or export it before loading.");

        // Source mode first: it changes which fields are live, and the rest of
        // the values are written into those fields afterwards.
        config.SourceModeSelection = string.Equals(saved.SourceMode, "EnterManually", StringComparison.OrdinalIgnoreCase)
            ? ConfigPanelViewModel.EnterManuallyLabel
            : ConfigPanelViewModel.FitFromDataLabel;

        if (Enum.TryParse<ParameterMode>(saved.ParameterMode, ignoreCase: true, out var mode))
        {
            config.ParameterMode = mode;
        }

        if (Enum.TryParse<TimeUnit>(saved.TimeUnit, ignoreCase: true, out var unit))
        {
            config.TimeUnit = unit;
        }

        config.ArrivalGenerationMethod = Enum.TryParse<ArrivalGenerationMethod>(
            saved.ArrivalGenerationMethod, ignoreCase: true, out var arrivalMethod)
            ? arrivalMethod
            : ArrivalGenerationMethod.Exponential;
        config.InterArrivalDistribution = saved.InterArrivalDistribution;
        config.ArrivalSpread.Value = saved.ArrivalSpread;

        if (Enum.TryParse<DistributionFamily>(saved.DefaultStageServiceFamily, ignoreCase: true, out var defaultService))
        {
            config.DefaultStageServiceFamily = defaultService;
        }

        if (Enum.TryParse<DistributionFamily>(saved.DefaultStageArrivalFamily, ignoreCase: true, out var defaultArrival))
        {
            config.DefaultStageArrivalFamily = defaultArrival;
        }

        config.ManualLambda.Value = saved.ManualLambda;
        config.ManualMuPerStage.Value = saved.ManualMuPerStage;
        config.PExit.Value = saved.PExit;

        config.PriorityEnabled = saved.PriorityEnabled;
        config.PriorityWeights = saved.PriorityWeights ?? "0.2,0.3,0.5";
        config.ImportPriorityWeights = saved.ImportPriorityWeights;
        ApplyStages(saved.Stages, config);
        if (saved.Stages?.Any(stage => stage.ManualRate.HasValue) == true)
            config.RetainPresetFamilies();

        // Run mode: setting the true flag clears the other two (the VM's
        // OnIs*Changed handlers enforce the radio exclusivity).
        switch (saved.RunMode)
        {
            case "MultiDay":
                config.IsMultiDay = true;
                break;
            case "DiagnosticTrace":
                config.IsDiagnosticTrace = true;
                break;
            default:
                config.IsSingleDay = true;
                break;
        }

        config.Days.Value = saved.Days;
        if (!string.IsNullOrEmpty(saved.StartDay))
        {
            config.StartDay = saved.StartDay;
        }

        if (Enum.TryParse<DiagnosticDurationPreset>(saved.Duration, ignoreCase: true, out var duration))
        {
            config.Duration = duration;
        }

        config.CustomMinutes.Value = saved.CustomMinutes;
        config.Seed.Value = saved.RandomSeed;
        config.TraceLevel = saved.TraceLevel;

        if (saved.ParametersOptional.HasValue)
        {
            config.ParametersIsOptionalEnabled = saved.ParametersOptional.Value;
        }
        if (saved.AdvancedOptional.HasValue)
        {
            config.AdvancedIsOptionalEnabled = saved.AdvancedOptional.Value;
        }
    }

    private static void ApplyStages(IReadOnlyList<PresetStage>? stages, ConfigPanelViewModel config)
    {
        if (stages is null || stages.Count == 0)
        {
            return;
        }

        int count = Math.Clamp(stages.Count, 1, 3);
        config.StageCount.Value = count.ToString();

        for (int i = 0; i < count && i < config.StageRows.Count; i++)
        {
            var row = config.StageRows[i];
            var saved = stages[i];
            row.Discipline = Enum.TryParse<OpdSimulator.Core.Queues.QueueDiscipline>(saved.Discipline, out var discipline)
                ? discipline : OpdSimulator.Core.Queues.QueueDiscipline.Fifo;
            if (!string.IsNullOrWhiteSpace(saved.Name))
            {
                row.StageName = saved.Name!;
            }
            if (saved.Servers is not null)
            {
                row.Servers.Value = saved.Servers;
            }
            if (Enum.TryParse<DistributionFamily>(saved.ServiceFamily, ignoreCase: true, out var service))
            {
                row.ServiceFamily = service;
            }
            if (Enum.TryParse<DistributionFamily>(saved.ArrivalFamily, ignoreCase: true, out var arrival))
            {
                row.ArrivalFamily = arrival;
            }
            row.MuValue = saved.Mu ?? string.Empty;
            if (saved.ManualRate is bool manual)
                row.MuProvenance = manual ? MuProvenance.UserSet : MuProvenance.Default;
            row.ServiceStdDev = saved.ServiceStdDev;
            row.ServiceShape = saved.ServiceShape;
            row.ServiceSpread = saved.ServiceSpread;
            row.RefreshShortcut();
        }
    }
}
