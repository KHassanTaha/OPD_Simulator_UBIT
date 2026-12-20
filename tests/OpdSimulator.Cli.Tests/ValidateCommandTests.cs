namespace OpdSimulator.Cli.Tests;

using Serilog;

/// <summary>
/// Verifies the <c>validate</c> command writes the report it promises, at the path
/// it was given, with the model the caller selected (FR-VAL-6, D-210), and that a
/// non-unit Ca²/Cs² is actually sampled rather than labelled a sensitivity
/// analysis (D-213).
/// </summary>
/// <remarks>
/// The assertion reads the file from disk rather than trusting the exit code or the
/// stdout line (D-186): a command that returned 0 and wrote nothing would satisfy a
/// return-code check, and one that wrote to the wrong path would satisfy a "value in
/// memory" check.
/// </remarks>
public class ValidateCommandTests
{
    [Fact]
    public void Validate_WritesReportAtTheGivenPath_WithTheSelectedModel()
    {
        string path = Path.Combine(Path.GetTempPath(), $"opd-validation-{Guid.NewGuid():N}.txt");

        try
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();

            int exitCode = Program.Run(
                new[]
                {
                    "validate", "--lambda", "0.5", "--mu", "0.8", "--seed", "42",
                    "--model", "M/G/c", "--cs2", "2", "--out", path
                },
                stdout,
                stderr,
                Log.Logger);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(path), $"expected the report at {path}");

            string report = File.ReadAllText(path);
            Assert.Contains("VALIDATION REPORT", report);
            Assert.Contains("M/G/c", report);
            Assert.Contains("Pollaczek", report);
            Assert.Contains("0.5", report);
            Assert.Contains("validation — the run sampled the distributions", report);
            Assert.Contains("Gamma", report);
            Assert.DoesNotContain("sensitivity analysis", report);
            Assert.Contains("result                :", report);
            Assert.DoesNotContain("Replication study", report);
            Assert.Contains("tolerance             : 5% on both Wq and Lq", report);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Validate_RefusesAnUnknownModel_WithoutWritingAFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"opd-validation-{Guid.NewGuid():N}.txt");

        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        int exitCode = Program.Run(
            new[] { "validate", "--lambda", "0.5", "--mu", "0.8", "--model", "M/X/c", "--out", path },
            stdout,
            stderr,
            Log.Logger);

        Assert.Equal(2, exitCode);
        Assert.Contains("Unknown model", stderr.ToString());
        Assert.False(File.Exists(path), "a refused invocation must not leave a report behind");
    }

    [Fact]
    public void Validate_RefusesMgcWithGeneralArrivals_WithoutWritingAFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"opd-validation-{Guid.NewGuid():N}.txt");

        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        int exitCode = Program.Run(
            new[]
            {
                "validate", "--lambda", "0.5", "--mu", "0.8",
                "--ca2", "0.25", "--model", "M/G/c", "--out", path
            },
            stdout,
            stderr,
            Log.Logger);

        Assert.Equal(2, exitCode);
        Assert.Contains("M/G/c requires exponential arrivals", stderr.ToString());
        Assert.False(File.Exists(path), "a refused invocation must not leave a report behind");
    }

    [Fact]
    public void Validate_GgcWithGeneralArrivalsAndService_IsARealValidation()
    {
        string path = Path.Combine(Path.GetTempPath(), $"opd-validation-{Guid.NewGuid():N}.txt");

        try
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();

            int exitCode = Program.Run(
                new[]
                {
                    "validate", "--lambda", "0.5", "--mu", "0.8", "--horizon", "100000",
                    "--seed", "42", "--replications", "1",
                    "--ca2", "0.25", "--cs2", "2", "--model", "G/G/c",
                    "--out", path
                },
                stdout,
                stderr,
                Log.Logger);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(path), $"expected the report at {path}: {stderr}");

            string report = File.ReadAllText(path);
            Assert.Contains("G/G/c", report);
            Assert.Contains("Ca² = 0.25", report);
            Assert.Contains("Cs² = 2", report);
            Assert.Contains("validation — the run sampled the distributions", report);
            Assert.DoesNotContain("sensitivity analysis", report);
            Assert.DoesNotContain("Replication study", report);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Validate_WithReplications_RunsEachSeedAndReportsTheConfidenceInterval()
    {
        string path = Path.Combine(Path.GetTempPath(), $"opd-validation-reps-{Guid.NewGuid():N}.txt");

        try
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();

            int exitCode = Program.Run(
                new[]
                {
                    "validate", "--lambda", "0.5", "--mu", "0.8", "--horizon", "100000",
                    "--seed", "42", "--replications", "3", "--out", path
                },
                stdout,
                stderr,
                Log.Logger);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(path), $"expected the report at {path}: {stderr}");

            string report = File.ReadAllText(path);

            // The report must show that three distinct seeds actually ran, not
            // repeat one run three times, and the reproduce line must carry the
            // flag back (FR-VAL-5).
            Assert.Contains("Replication study", report);
            Assert.Contains("3 independent runs, seeds 42..44", report);
            Assert.Matches(@"\n\s+1\s+42\s+", report);
            Assert.Matches(@"\n\s+2\s+43\s+", report);
            Assert.Matches(@"\n\s+3\s+44\s+", report);
            Assert.DoesNotContain("  4    45 ", report);

            // A two-sided Student-t interval with df = n − 1 is reported for
            // both Wq and Lq, and the gate is applied to the replication mean.
            Assert.Contains("95% CI [", report);
            Assert.Contains("df = 2", report);
            Assert.Contains("mean Wq", report);
            Assert.Contains("mean Lq", report);
            Assert.Contains("--replications 3", report);
            Assert.Contains("5% on mean Wq and Lq across the replications", report);
            Assert.Contains("simulated values are the mean of 3 replications", report);
            Assert.Contains("two-sided Student-t CI", report);
            Assert.Contains("result                :", report);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-2")]
    [InlineData("2.5")]
    [InlineData("banana")]
    public void Validate_RejectsAnInvalidReplicationCount_WithoutWritingAFile(string invalid)
    {
        string path = Path.Combine(Path.GetTempPath(), $"opd-validation-badreps-{Guid.NewGuid():N}.txt");

        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        int exitCode = Program.Run(
            new[]
            {
                "validate", "--lambda", "0.5", "--mu", "0.8",
                "--replications", invalid, "--out", path
            },
            stdout,
            stderr,
            Log.Logger);

        Assert.Equal(2, exitCode);
        Assert.Contains("--replications must be a whole number of 1 or more", stderr.ToString());
        Assert.Contains(invalid, stderr.ToString());
        Assert.False(File.Exists(path), "a refused invocation must not leave a report behind");
    }

    [Fact]
    public void Validate_Help_ListsReplicationsAndTheConfidenceInterval()
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        int exitCode = Program.Run(new[] { "validate", "--help" }, stdout, stderr, Log.Logger);

        Assert.Equal(0, exitCode);
        Assert.Contains("--replications", stdout.ToString());
        Assert.Contains("confidence interval", stdout.ToString());
    }
}
