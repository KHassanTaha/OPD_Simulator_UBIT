using System.IO;
using OpdSimulator.App.Services;
using OpdSimulator.App.ViewModels;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Data.Parameters;
using Xunit;

namespace OpdSimulator.App.Tests;

/// <summary>
/// Minimum preset-system tests mandated by AGENTS §17.3: round-trip,
/// schema mismatch, missing data file, sanitisation, collisions, path
/// resolution under ApplicationData, import/export, and the config-panel
/// mapping that makes a preset actually restore a configuration.
/// </summary>
public sealed class PresetStoreTests
{
    private static Preset Sample(string name = "Demo-3stage") => new()
    {
        Name = name,
        Config = new PresetConfig
        {
            SourceMode = "EnterManually",
            ParameterMode = "RateWise",
            TimeUnit = "Minutes",
            InterArrivalDistribution = "Exponential",
            ManualLambda = "0.3",
            ManualMuPerStage = "0.5,0.5,0.5",
            PExit = "0.4",
            SignificanceLevel = "0.05",
            StageCount = "3",
            Stages = new[]
            {
                new PresetStage { Name = "Reception", Servers = "1", Mu = "0.5", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
                new PresetStage { Name = "Screening", Servers = "2", Mu = "0.5", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
                new PresetStage { Name = "Doctor", Servers = "3", Mu = "0.5", ServiceFamily = "Exponential", ArrivalFamily = "Exponential" },
            },
            RunMode = "MultiDay",
            Days = "3",
            StartDay = "Monday",
            RandomSeed = "42",
            TraceLevel = "Detailed",
        },
        DataFile = "samples/sample_patients.xlsx",
        View = new PresetView { VisibleWidgets = new[] { "metrics", "chiSquare", "trace" } },
    };

    private static string TempDir()
        => Path.Combine(Path.GetTempPath(), "OpdSimulatorPresetTests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void SaveAndLoad_RoundTripsEveryField()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample());

            var loaded = store.Load("Demo-3stage");

            Assert.Equal("Demo-3stage", loaded.Name);
            Assert.Equal(Preset.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal("EnterManually", loaded.Config!.SourceMode);
            Assert.Equal("0.3", loaded.Config.ManualLambda);
            Assert.Equal(3, loaded.Config.Stages!.Count);
            Assert.Equal("Screening", loaded.Config.Stages[1].Name);
            Assert.Equal("2", loaded.Config.Stages[1].Servers);
            Assert.Equal("0.4", loaded.Config.PExit);
            Assert.Equal("samples/sample_patients.xlsx", loaded.DataFile);
            Assert.Equal(new[] { "metrics", "chiSquare", "trace" }, loaded.View!.VisibleWidgets);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_SchemaMismatch_ThrowsClearError()
    {
        string dir = TempDir();
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "OldSchema.json"),
                """{"schemaVersion": 99, "name": "OldSchema", "config": {"parameterMode": "rate"}}""");

            var store = new PresetStore(dir);

            var ex = Assert.Throws<PresetException>(() => store.Load("OldSchema"));

            Assert.Contains("99", ex.Message);
            Assert.Contains(Preset.CurrentSchemaVersion.ToString(), ex.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Save_SchemaMismatch_ThrowsClearError()
    {
        var store = new PresetStore(TempDir());

        var ex = Assert.Throws<PresetException>(() => store.Save(new Preset { Name = "Broken", SchemaVersion = 2 }));

        Assert.Contains("schema 2", ex.Message);
        Assert.Contains("schema 1", ex.Message);
    }

    [Fact]
    public void MissingDataFile_DoesNotStopPresetFromLoading()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            var preset = Sample("MissingFile");
            preset.DataFile = "C:/does/not/exist.xlsx";
            store.Save(preset);

            var loaded = store.Load("MissingFile");

            Assert.Equal("C:/does/not/exist.xlsx", loaded.DataFile);
            Assert.Equal("0.3", loaded.Config!.ManualLambda);
            Assert.NotNull(loaded.Config.Stages);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Rename_Collision_ThrowsDeterministicError()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Target"));
            store.Save(Sample("Clash"));

            var ex = Assert.Throws<PresetException>(() => store.Rename("Target", "Clash"));

            Assert.Contains("already exists", ex.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Duplicate_Collision_ThrowsDeterministicError()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Same"));
            store.Save(Sample("Other"));

            var ex = Assert.Throws<PresetException>(() => store.Duplicate("Same", "Other"));

            Assert.Contains("already exists", ex.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void PathResolution_IsUnderApplicationData_NotCurrentDirectory()
    {
        string root = PresetStore.DefaultDirectory;

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        Assert.Equal(Path.Combine(appData, "OpdSimulator", "presets"), root);
        Assert.StartsWith(appData, root, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_ThenImportFromFreshStore_RoundTripsCleanly()
    {
        string dir1 = TempDir();
        string dir2 = TempDir();
        try
        {
            var first = new PresetStore(dir1);
            first.Save(Sample("Shipped"));
            string exportPath = Path.Combine(Path.GetTempPath(), "OpdSimulatorPresetTests", Guid.NewGuid().ToString("N"), "shipped.json");

            first.Export("Shipped", exportPath);

            var second = new PresetStore(dir2);
            string importedName = second.Import(exportPath);

            var reimported = second.Load(importedName);
            Assert.Equal("Shipped", reimported.Name);
            Assert.Equal("0.3", reimported.Config!.ManualLambda);
            Assert.Equal("2", reimported.Config.Stages![1].Servers);
        }
        finally
        {
            Directory.Delete(dir1, recursive: true);
            if (Directory.Exists(dir2)) Directory.Delete(dir2, recursive: true);
        }
    }

    [Fact]
    public void Export_ThenImport_MatchesTheSourceFields()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Cycle"));
            string exportPath = Path.Combine(dir, "..", Guid.NewGuid().ToString("N"), "cycle.json");
            store.Export("Cycle", exportPath);

            // Import into a fresh store and compare every field we care about.
            string otherDir = TempDir();
            try
            {
                var other = new PresetStore(otherDir);
                string name = other.Import(Path.GetFullPath(exportPath));
                var loaded = other.Load(name);
                Assert.Equal("EnterManually", loaded.Config!.SourceMode);
                Assert.Equal("0.3", loaded.Config.ManualLambda);
                Assert.Equal("3", loaded.Config.Stages![2].Servers);
            }
            finally
            {
                Directory.Delete(otherDir, recursive: true);
            }
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoad_CaseInsensitiveNames_BehaveIdentically()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Casey"));

            Assert.True(store.Exists("CASEY"));
            var loaded = store.Load("casey");

            Assert.Equal("Casey", loaded.Name);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Save_CaseVariantOverwritesTheExistingFile_WithoutDuplicatingIt()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Casey"));
            var changed = Sample("casey");
            changed.Config!.ManualLambda = "0.9";

            store.Save(changed);

            Assert.Single(Directory.GetFiles(dir, "*.json"));
            Assert.True(File.Exists(Path.Combine(dir, "Casey.json")));
            var loaded = store.Load("CASEY");
            Assert.Equal("Casey", loaded.Name);
            Assert.Equal("0.9", loaded.Config!.ManualLambda);
            Assert.Equal(new[] { "Casey" }, store.List());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Rename_UpdatesTheStoredNameAndMovesTheFile()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("OldName"));

            store.Rename("OldName", "NewName");

            Assert.False(File.Exists(Path.Combine(dir, "OldName.json")));
            Assert.True(File.Exists(Path.Combine(dir, "NewName.json")));
            Assert.Equal("NewName", store.Load("NewName").Name);
            Assert.Equal(new[] { "NewName" }, store.List());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Rename_CaseVariantCollision_ThrowsDeterministicError()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Triage"));
            store.Save(Sample("Clinic"));

            var ex = Assert.Throws<PresetException>(() => store.Rename("Triage", "clinic"));

            Assert.Contains("already exists", ex.Message);
            Assert.True(File.Exists(Path.Combine(dir, "Triage.json")));
            Assert.True(File.Exists(Path.Combine(dir, "Clinic.json")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Duplicate_CaseVariantCollision_ThrowsDeterministicError()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("Triage"));
            store.Save(Sample("Clinic"));

            var ex = Assert.Throws<PresetException>(() => store.Duplicate("Triage", "CLINIC"));

            Assert.Contains("already exists", ex.Message);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Save_WhenTheStoreDirectoryIsABlockedFile_WrapsTheIoFailure()
    {
        string blocked = Path.Combine(Path.GetTempPath(), "OpdSimulatorPresetTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.GetDirectoryName(blocked)!);
        File.WriteAllText(blocked, "not a directory");
        try
        {
            var store = new PresetStore(blocked);

            var ex = Assert.Throws<PresetException>(() => store.Save(Sample("Blocked")));

            Assert.Contains("could not be saved", ex.Message);
        }
        finally
        {
            File.Delete(blocked);
        }
    }

    [Fact]
    public void Import_MissingFile_ThrowsClearError()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            string missing = Path.Combine(dir, "missing.json");

            var ex = Assert.Throws<PresetException>(() => store.Import(missing));

            Assert.Contains("not found", ex.Message);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void List_IsSortedCaseInsensitively()
    {
        string dir = TempDir();
        try
        {
            var store = new PresetStore(dir);
            store.Save(Sample("beta"));
            store.Save(Sample("Alpha"));
            store.Save(Sample("gamma"));

            var names = store.List();

            Assert.Equal(new[] { "Alpha", "beta", "gamma" }, names);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Sanitize_StripsReservedAndControlCharacters()
    {
        Assert.Equal("Demo-3stage-UnstableDoctor", PresetNaming.Sanitize("Demo/\\:*?\"<>|-3stage\t-UnstableDoctor"));
        Assert.Equal("plain", PresetNaming.Sanitize("  plain  "));
        Assert.Equal(string.Empty, PresetNaming.Sanitize(null));
        Assert.Equal(string.Empty, PresetNaming.Sanitize(" /\\:*?\"<>| "));
    }

    [Fact]
    public void Save_EmptyNameAfterSanitise_Throws()
    {
        var store = new PresetStore(TempDir());

        var ex = Assert.Throws<PresetException>(() => store.Save(Sample(" /\\:*?\"<>| ")));

        Assert.Contains("empty", ex.Message);
    }

    [Fact]
    public void Mapping_CaptureThenApply_RestoresEveryInputOnAFreshPanel()
    {
        var original = new ConfigPanelViewModel();
        original.SourceModeSelection = ConfigPanelViewModel.EnterManuallyLabel;
        original.ParameterMode = ParameterMode.MeanWise;
        original.TimeUnit = OpdSimulator.App.Models.TimeUnit.Hours;
        original.InterArrivalDistribution = "Lognormal";
        original.ArrivalSpread.Value = "0.4";
        original.DefaultStageServiceFamily = DistributionFamily.Gamma;
        original.DefaultStageArrivalFamily = DistributionFamily.Gamma;
        original.ManualLambda.Value = "2.5";
        original.ManualMuPerStage.Value = "3,4";
        original.PExit.Value = "0.25";
        original.PBypass.Value = "0.1";
        original.SignificanceLevel.Value = "0.01";
        original.StageCount.Value = "2";
        original.StageRows[0].StageName = "Triage";
        original.StageRows[0].Servers.Value = "2";
        original.StageRows[0].MuValue = "6";
        original.StageRows[0].ServiceFamily = DistributionFamily.Normal;
        original.StageRows[1].StageName = "Consult";
        original.StageRows[1].Servers.Value = "3";
        original.StageRows[1].MuValue = "8";
        original.StageRows[1].ServiceFamily = DistributionFamily.Gamma;
        original.IsMultiDay = true;
        original.Days.Value = "4";
        original.DailyCap.Value = "60";
        original.StartDay = "Saturday";
        original.Seed.Value = "7";
        original.TraceLevel = "Standard";
        original.ParametersIsOptionalEnabled = true;
        original.AdvancedIsOptionalEnabled = true;

        var saved = PresetMapping.Capture(original);

        var restored = new ConfigPanelViewModel();
        PresetMapping.Apply(saved, restored);
        var recaptured = PresetMapping.Capture(restored);

        // Compare the serialised shapes: every captured field must survive.
        string a = System.Text.Json.JsonSerializer.Serialize(saved);
        string b = System.Text.Json.JsonSerializer.Serialize(recaptured);
        Assert.Equal(a, b);
        Assert.Equal(2, restored.StageRows.Count);
        Assert.Equal("Triage", restored.StageRows[0].StageName);
        Assert.Equal(DistributionFamily.Normal, restored.StageRows[0].ServiceFamily);
        Assert.True(restored.IsMultiDay);
        Assert.Equal(OpdSimulator.App.Models.TimeUnit.Hours, restored.TimeUnit);
        Assert.Equal(ParameterMode.MeanWise, restored.ParameterMode);
    }

    [Fact]
    public void Mapping_Apply_ADiagnosticTracePresetRestoresThatRunMode()
    {
        var saved = new PresetConfig
        {
            RunMode = "DiagnosticTrace",
            Duration = "FifteenMinutes",
            CustomMinutes = "10000",
            StageCount = "1",
            Stages = new[] { new PresetStage { Name = "Doctor", Servers = "1", Mu = "0.5" } },
        };

        var panel = new ConfigPanelViewModel();
        PresetMapping.Apply(saved, panel);

        Assert.True(panel.IsDiagnosticTrace);
        Assert.False(panel.IsSingleDay);
        Assert.False(panel.IsMultiDay);
        Assert.Single(panel.StageRows);
        Assert.Equal("Doctor", panel.StageRows[0].StageName);
    }
}
