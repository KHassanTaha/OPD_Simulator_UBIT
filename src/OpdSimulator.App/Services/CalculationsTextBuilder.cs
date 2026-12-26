namespace OpdSimulator.App.Services;

using System.Globalization;
using System.Text;
using OpdSimulator.App.Models;
using OpdSimulator.Core.Distributions;
using OpdSimulator.Core.Engine;

/// <summary>What a <see cref="CalculationRow"/> line represents (Phase 8N, D-165).</summary>
public enum CalculationRowKind
{
    /// <summary>A section heading that spans both columns of the dialog.</summary>
    Section,

    /// <summary>A <c>label : value</c> pair occupying both grid columns.</summary>
    Field,
}

/// <summary>
/// One line of the calculations body, structured for a two-column render
/// (Phase 8N, D-165).
/// </summary>
/// <remarks>
/// <para>
/// A flat string clipped long values because there are no columns to widen and no
/// way to let one value wrap without wrapping its label too. Rows let the renderer
/// lay label and value out independently.
/// </para>
/// <para>
/// These rows are the same content in the same order, split so the renderer can
/// lay each label and value out independently. The words are unchanged —
/// <see cref="CalculationsTextBuilder.Build"/> is now rendered FROM these rows, so
/// the clipboard text and the on-screen text cannot drift apart.
/// </para>
/// </remarks>
/// <param name="kind">Whether this is a section heading or a label/value field.</param>
/// <param name="Label">The heading text, or the field's label. Never carries leading spaces.</param>
/// <param name="Value">The field's value. Empty for <see cref="CalculationRowKind.Section"/>.</param>
/// <param name="IndentLevel">Nesting depth. The flat text conveyed this with leading spaces.</param>
public sealed record CalculationRow(
    CalculationRowKind Kind,
    string Label,
    string Value,
    int IndentLevel);

/// <summary>
/// Builds the plain-text "View calculations" body (Phase 8M, D-164, FR-UI-29).
/// </summary>
/// <remarks>
/// <para>
/// This is deliberately a PURE function taking plain data and returning a string.
/// The rules it writes down — <c>ρ = λ / (c·μ)</c>, <c>utilisation = busy / elapsed</c>,
/// busy time = contribution × operating time — are the same numbers the engine used,
/// so putting them in a view model or a dialog would make them untestable. Here they
/// can be asserted headlessly, and the dialog is a renderer of this text.
/// </para>
/// <para>
/// Every figure comes from the finished <see cref="SimulationResult"/> or the
/// <see cref="SimulationParameters"/> that produced it. Nothing is recomputed from a
/// value the reader cannot see, and nothing is hardcoded per network: a two-stage run
/// prints two service rows, an eleven-bar run prints eleven utilisation rows.
/// </para>
/// </remarks>
public static class CalculationsTextBuilder
{
    /// <summary>Formats only applicable distribution parameters in the simulator's minute axis.</summary>
    public static string DescribeDistribution(OpdSimulator.Core.Distributions.DistributionSpec specification)
    {
        var fields = new List<string> { $"mean {Num(specification.Mean, 4)} min" };
        if (specification.StdDev is double sd) fields.Add($"σ {Num(sd, 4)} min");
        if (specification.Shape is double shape) fields.Add($"shape {Num(shape, 4)}");
        if (specification.Scale is double scale) fields.Add($"scale {Num(scale, 4)}");
        if (specification.Min is double min) fields.Add($"min {Num(min, 4)} min");
        if (specification.Max is double max) fields.Add($"max {Num(max, 4)} min");
        return $"{specification.Family} ({string.Join(", ", fields)})";
    }

    /// <summary>Culture-invariant percent, e.g. 0.4231 → "42.31%".</summary>
    private static string Percent(double value) =>
        (value * 100).ToString("0.00", CultureInfo.InvariantCulture) + "%";

    /// <summary>
    /// The run mode as the user named it on the Horizon radios (D-174).
    /// </summary>
    /// <param name="mode">The recorded mode, or null when no run is recorded.</param>
    /// <returns>A user-facing label, never the enum member name.</returns>
    private static string RunModeLabel(RunMode? mode) =>
        mode switch
        {
            RunMode.ClinicDay => "Single day",
            RunMode.MultiDay => "Multi-day",
            RunMode.DiagnosticTrace => "Diagnostic trace",
            _ => "(not recorded)",
        };

    /// <summary>Culture-invariant fixed-point, used for rates and times.</summary>
    private static string Num(double value, int decimals = 4) =>
        value.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>Builds the calculations body for a finished run, as flat monospace text.</summary>
    /// <remarks>
    /// Phase 8N (D-165) renders this FROM <see cref="BuildRows"/> rather than walking the
    /// data a second time. One traversal, two shapes, no chance of the clipboard text and
    /// the on-screen text disagreeing about what the run did.
    /// </remarks>
    /// <param name="result">The finished run, or null when nothing has been run yet.</param>
    /// <param name="parameters">The parameters the run was launched with, if still known.</param>
    /// <param name="sourceDescription">
    /// Where the parameters came from, in the user's own terms — e.g. "fitted from
    /// sample_patients.csv" or "entered manually". Shown verbatim so the reader can
    /// tell which of the two configuration paths (AGENTS §19) produced these numbers.
    /// </param>
    public static string Build(
        SimulationResult? result,
        SimulationParameters? parameters,
        string? sourceDescription,
        DataBindingResult? binding = null)
    {
        var rows = BuildRows(result, parameters, sourceDescription, binding);
        return rows.Count == 0 ? NoRunMessage : FlatText(rows);
    }

    /// <summary>
    /// The single-source wording shown when nothing has been simulated yet. Both the
    /// flat text and the dialog read it from here so the two cannot say different things.
    /// </summary>
    public static string NoRunMessage =>
        "No simulation has been run yet, so there are no calculations to show.\n"
        + "Configure a run and press Start Calculation.";

    /// <summary>
    /// Renders rows back into the flat, monospace, clipboard-friendly form. This is
    /// the layout <see cref="Build"/> produced before Phase 8N and is unchanged:
    /// two leading spaces, the label padded to 42, a colon, the value, a newline.
    /// The only thing not reproduced is the nesting, which is re-created as the
    /// leading spaces the flat format used.
    /// </summary>
    private static string FlatText(IReadOnlyList<CalculationRow> rows)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
        {
            if (row.Kind == CalculationRowKind.Section)
            {
                if (text.Length > 0)
                {
                    text.Append('\n');
                }

                text.Append(row.Label).Append('\n');
                text.Append(new string('-', row.Label.Length)).Append('\n');
                continue;
            }

            var label = row.IndentLevel == 0
                ? row.Label
                : new string(' ', row.IndentLevel * 2) + row.Label;
            text.Append("  ").Append(label.PadRight(42)).Append(": ").Append(row.Value).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// The same content as <see cref="Build"/>, structured for a two-column render
    /// (Phase 8N, D-165). Every word is identical to the flat form; only the shape
    /// differs, so the dialog can widen the label column and wrap the value column
    /// independently.
    /// </summary>
    /// <param name="result">The finished run, or null when nothing has been run yet.</param>
    /// <param name="parameters">The parameters the run was launched with, if still known.</param>
    /// <param name="sourceDescription">Where the parameters came from, in the user's terms.</param>
    /// <returns>Rows in document order; empty when no run exists yet.</returns>
    public static IReadOnlyList<CalculationRow> BuildRows(
        SimulationResult? result,
        SimulationParameters? parameters,
        string? sourceDescription,
        DataBindingResult? binding = null)
    {
        if (result is null)
        {
            return Array.Empty<CalculationRow>();
        }

        var text = new List<CalculationRow>();

        Section(text, "RUN CONFIGURATION");
        Field(text, "Parameter source", string.IsNullOrWhiteSpace(sourceDescription)
            ? "(not recorded)"
            : sourceDescription!);
        Field(text, "Random seed", parameters?.Seed.ToString(CultureInfo.InvariantCulture) ?? "(not recorded)");

        // D-174: the enum member name is an implementation detail ("ClinicDay"
        // is what the class is called). The user picked from three radios, so the
        // label says what they picked.
        Field(text, "Run mode", RunModeLabel(parameters?.RunMode));
        Field(text, "Arrival generation method", result.ArrivalMethod == ArrivalGenerationMethod.CpPatientLimit
            ? "CP-Based Patient Limit with Stochastic Timings"
            : "Exponential (Poisson process)");
        if (parameters is not null)
        {
            Field(text, "Start day", parameters.StartDay.ToString());
            Field(text, "Operating sessions", parameters.GeneratorDays.ToString(CultureInfo.InvariantCulture));
            if (parameters.RunMode == RunMode.DiagnosticTrace)
            {
                // Named "Duration" to match the dropdown the user set it in.
                Field(text, "Duration (arrival window)", $"{Num(parameters.HorizonMinutes, 2)} min");
            }

        }

        Section(text, "ARRIVAL PROCESS");
        if (result.Topology is { } runTopology)
        {
            Field(text, "Distribution parameters (external gap in minutes)", DescribeDistribution(runTopology.EffectiveArrivalDistribution));
            Field(text, "Configured routing", $"Exit p = {runTopology.ExitProbability:0.####}");
            Field(text, "Waiting queue capacity", "Unlimited at every stage.");
        }
        var lambda = parameters?.ManualArrivalRate;
        Field(text, "Arrival rate λ", lambda is null
            ? "fitted from the loaded data file"
            : $"{Num(lambda.Value, 5)} patients/min");
        if (lambda is double l and > 0)
        {
            Field(text, "Mean inter-arrival 1/λ", $"{Num(1 / l, 3)} min");
            Field(text, "Rule", "i.i.d. inter-arrival times; sample the gap, then schedule the arrival");
        }

        // D-173: both estimates exist for a loaded file, and the run used one of
        // them. The three λ lines are the point of this block — a reader who sees
        // only the value that was used cannot tell that a second, materially
        // different estimate was available, and would assume the choice was
        // arbitrary.
        //
        // The window line reports the estimate the RUN used, which is the
        // override when the user picked a window other than the file's own. The
        // file's auto-detected figures are printed as well, under
        // "from the file", so the receipt states both the observed window and
        // the selected one instead of silently reporting the run's λ beside the
        // file's divisor. Printing the override against the file's window would
        // be worse than the defect it replaces: the reader could divide the
        // printed arrivals by the printed minutes and fail to reproduce the λ
        // printed above it.
        if (parameters is not null && binding is not null)
        {
            Field(text, "λ source", parameters.LambdaSource == LambdaSource.Window
                ? "window (arrivals ÷ operating minutes)"
                : "MLE (1 ÷ mean within-session inter-arrival gap)");

            if (binding.FittedArrivalRate is double mle and > 0)
            {
                Field(text, "λ — MLE", $"{Num(mle, 5)} patients/min");
                Field(text, "  MLE rule", "λ = 1 ÷ mean gap. Cross-session gaps are excluded: "
                    + "an inter-arrival distribution is a within-session property, so an "
                    + "overnight closure is not an inter-arrival time.");
            }

            // The run's window λ: the selected-window figure when one was carried,
            // else the binding's own. Null for the CLI, which has no Input tab.
            double? appliedWindow = parameters.WindowLambdaOverride ?? binding.WindowLambda;
            ObservationWindow? appliedFrom = parameters.SelectedWindow ?? binding.ObservedWindow;
            bool selectedDiffersFromFile = parameters.WindowLambdaOverride is double sel
                && binding.WindowLambda is double auto
                && Math.Abs(sel - auto) > 1e-12;

            if (appliedWindow is double win and > 0)
            {
                Field(text, selectedDiffersFromFile ? "λ — window (used)" : "λ — window",
                    $"{Num(win, 5)} patients/min");
                // The division is printed, not just the rule, whenever both halves
                // of it are known — a rule the reader cannot run is not a receipt.
                int arrivals = binding.DataSet?.RowCount ?? 0;
                if (appliedFrom is { } win2 && arrivals > 0)
                {
                    Field(text, "  window rule",
                        $"λ = {arrivals} arrivals ÷ {Num(win2.OperatingMinutes, 0)} operating "
                        + $"minutes across {ObservationWindowService.Describe(win2)}.");
                }
                else
                {
                    Field(text, "  window rule",
                        "λ = total arrivals ÷ operating minutes in the observation window.");
                }
            }

            if (binding.ObservedWindow is { } window)
            {
                Field(text, "Observation window",
                    $"{window.OperatingDays} operating " +
                    $"{(window.OperatingDays == 1 ? "day" : "days")} " +
                    $"({Num(window.OperatingMinutes, 0)} operating minutes)");
            }

            if (selectedDiffersFromFile && appliedFrom is { } chosen)
            {
                Field(text, "Selected window (used)",
                    $"{ObservationWindowService.Describe(chosen)} — the run used this divisor, "
                    + $"not the file's own window above");
            }

            // Divergence is about the two ESTIMATES, so it compares the run's
            // window λ against the MLE beside it — not the file's auto-detected
            // figure, which is no longer the one under discussion.
            if (binding.FittedArrivalRate is double a and > 0
                && appliedWindow is double b and > 0
                && Math.Abs(a - b) > 1e-9)
            {
                Field(text, "Estimate divergence",
                    $"{(b > a ? "Window" : "MLE")} is " +
                    $"{Math.Abs(b - a) / a * 100:F1}% " +
                    $"{(b > a ? "lower" : "higher")} than the other; the run used " +
                    $"{(parameters.LambdaSource == LambdaSource.Window ? "window" : "MLE")}.");
            }
        }

        if (result.CpTable is { } cp)
        {
            Section(text, "CP-BASED PATIENT LIMIT (POISSON CUMULATIVE PROBABILITY)");
            Field(text, "Formula", PoissonCumulativeTable.Formula);
            Field(text, "Rule", "CP(x) rounded to 9 decimals; the first x rounding to 1.000000000 fixes the finite batch.");
            Field(text, "Arrival rate λ", $"{Num(cp.Lambda, 5)} patients/min");
            Field(text, "CP cutoff x", cp.CutoffX.ToString(CultureInfo.InvariantCulture));
            Field(text, "Patient limit (last patient index)", $"P{cp.PatientLimit} (N − 1)");
            Field(text, "Generated patient count", $"{cp.GeneratedPatientCount} patients: P0–P{cp.PatientLimit}");
            Field(text, "Total duration", $"{Num(result.OperatingTimeMinutes, 3)} min (last departure; FEL empty)");
            foreach (var row in cp.Rows)
            {
                Field(text, $"CP(x = {row.X})",
                    $"P(X = {row.X}) = {row.Probability9}  →  CP({row.X}) = {row.CumulativeProbability9}");
            }

            Section(text, "CP STOCHASTIC TIMINGS AND RNG DRAWS");
            Field(text, "Generated inter-arrival gaps", result.GeneratedInterArrivalSamples.Count.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < result.GeneratedInterArrivalSamples.Count; i++)
            {
                Field(text, $"  gap {i + 1} → P{i + 1}",
                    $"{Num(result.GeneratedInterArrivalSamples[i], 3)} min");
            }
            for (int i = 0; i < result.GeneratedServiceSamplesByStage.Count; i++)
            {
                string stageName = i < result.StageMetrics.Count ? result.StageMetrics[i].StageName : $"Stage {i + 1}";
                var samples = result.GeneratedServiceSamplesByStage[i];
                Field(text, $"  {stageName} generated service samples",
                    samples.Count == 0
                        ? "(none)"
                        : string.Join(", ", samples.Select(sample => $"{Num(sample, 3)} min")));
            }
            for (int i = 0; i < result.Patients.Count; i++)
            {
                var patient = result.Patients[i];
                Field(text, $"  P{patient.PatientId} timings",
                    $"arrival {Num(patient.Arrival, 3)} min; exit {(patient.Exit is double exit ? Num(exit, 3) + " min" : "—")}; wait {Num(patient.Wait, 3)} min");
            }
            for (int i = 0; i < result.RngDraws.Count; i++)
            {
                var draw = result.RngDraws[i];
                Field(text, $"  RNG draw #{i + 1} (t = {Num(draw.Time, 3)} min)", draw.Details ?? string.Empty);
            }
            Field(text, "FEL operations recorded", result.FelHistory.Count.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < result.FelHistory.Count; i++)
            {
                var entry = result.FelHistory[i];
                Field(text, $"  FEL #{i + 1} (t = {Num(entry.Time, 3)} min)",
                    $"{entry.Action} {entry.EventType} P{entry.PatientId}; pending {entry.PendingCount}");
            }
        }

        Section(text, "SERVICE PROCESSES");
        var stageMetrics = result.StageMetrics;
        foreach (var stage in stageMetrics)
        {
            var index = stageMetrics.ToList().IndexOf(stage);
            var mu = StageServiceRate(parameters, index);
            Field(text, $"{stage.StageName} — servers c", stage.ServerCount.ToString(CultureInfo.InvariantCulture));
            Field(text, $"{stage.StageName} — rate μ per server", mu is null
                ? "fitted from the loaded data file"
                : $"{Num(mu.Value, 5)} patients/min");
            if (mu is double m and > 0)
            {
                Field(text, $"{stage.StageName} — capacity c·μ", $"{Num(stage.ServerCount * m, 5)} patients/min");
                Field(text, $"{stage.StageName} — mean service 1/μ", $"{Num(1 / m, 3)} min");
            }

            Field(text, $"{stage.StageName} — family", ServiceFamilyOf(parameters, index) ?? "(engine default: Exponential)");
            if (result.Topology is { } actual && index < actual.StageSpecs.Count)
                Field(text, "  Actual service parameters (minutes)", DescribeDistribution(actual.StageSpecs[index].EffectiveServiceDistribution));
        }

        Section(text, "UTILISATION");
        Field(text, "Rule", "utilisation = busy time ÷ operating time, measured over the whole run");
        Field(text, "Operating time T", $"{Num(result.OperatingTimeMinutes, 2)} min");

        // D-171: two different numbers get called "utilisation", and the
        // distinction is the whole point of the per-server block.
        //   server utilisation = busy_i / T              how busy THAT server was
        //   contribution       = busy_i / (c × T)        that server's share of the
        //                                                  stage's capacity
        // Per-server utilisations do NOT sum; contributions DO, and their sum is
        // the stage utilisation. The arithmetic is printed rather than asserted
        // because a reader in the viva who cannot reproduce the sum will not
        // believe it.
        Field(text, "Two values per server", "server utilisation = busy ÷ T; "
            + "contribution = busy ÷ (c × T). Utilisations do not sum; contributions "
            + "sum to the stage utilisation.");
        foreach (var stage in stageMetrics)
        {
            Field(text, $"{stage.StageName} — observed utilisation", Percent(stage.StageUtilisation));

            // The busy-time figure is a display derivation, not a stored metric:
            // the engine records per-server utilisation, and T is the only way back
            // to minutes. It is labelled as derived so nobody reads it as raw output.
            var perServer = stage.PerServerUtilisation;
            var serverCount = perServer.Count > 0 ? perServer.Count : stage.ServerCount;
            for (int i = 0; i < perServer.Count; i++)
            {
                Field(
                    text,
                    $"  {stage.StageName} S{i + 1} — busy (derived)",
                    $"{Num(perServer[i] * result.OperatingTimeMinutes, 2)} min"
                    + $"  (utilisation {Percent(perServer[i])})");
                Field(
                    text,
                    $"  {stage.StageName} S{i + 1} — contribution",
                    serverCount > 0
                        ? $"{Percent(perServer[i] / serverCount)} of stage capacity"
                            + $"  ({Num(perServer[i] * result.OperatingTimeMinutes, 2)} ÷ "
                            + $"({serverCount} × {Num(result.OperatingTimeMinutes, 2)}))"
                        : "(server count unknown — contribution not computable)");
            }

            if (serverCount > 0 && perServer.Count > 0)
            {
                var sum = perServer.Sum(u => u / serverCount);
                Field(
                    text,
                    $"{stage.StageName} — contributions sum",
                    string.Join(" + ", perServer.Select(u => Percent(u / serverCount)))
                    + $" = {Percent(sum)}  (matches the stage utilisation above)");
            }
        }

        Section(text, "FLOW BALANCE");
        Field(text, "Patients served", result.TotalPatientsServed.ToString(CultureInfo.InvariantCulture));
        Field(text, "Throughput", $"{Num(result.ThroughputPerMinute, 5)} patients/min");
        Field(text, "Mean queue length (time-weighted)", Num(result.AverageQueueLength, 4));
        Field(text, "Mean wait", $"{Num(result.AverageWaitMinutes, 3)} min");
        if (result.Topology is { } actualTopology)
        {
            Field(text, "Exit probability p_exit", Percent(actualTopology.ExitProbability));
            Field(text, "External λ₀", $"{Num(actualTopology.ArrivalRate)} patients/min");
            for (int index = 0; index < actualTopology.StageSpecs.Count; index++)
            {
                var spec = actualTopology.StageSpecs[index];
                double inflow = actualTopology.EffectiveArrivalRate(index);
                Field(text, $"{spec.Name} — expected λᵢ", $"{Num(inflow)} patients/min");
                Field(text, "  ρ = λᵢ / (c × μ)", $"{Num(inflow)} ÷ ({spec.ServerCount} × {Num(spec.ServiceRate)}) = {Num(actualTopology.RhoFor(index))}");
            }
        }
        else if (parameters?.PExitOverride is double pexit)
        {
            Field(text, "Exit probability p_exit", Percent(pexit));
            Field(text, "  expected share leaving", Percent(pexit));
            Field(text, "  expected share continuing", Percent(1 - pexit));
        }

        Section(text, "PER-STAGE RESULT");
        Field(text, "Observed flow", "Observed inflow = actual stage admissions ÷ operating minutes; expected λ is derived from routing probabilities.");
        Field(text, "System generated / completed / blocked",
            $"{result.Patients.Count} / {result.TotalPatientsServed} / {result.NotAdmittedArrivals}");
        Field(text, "Mean system wait (simulation)", $"{Num(result.AverageWaitMinutes, 3)} min");
        Field(text, "Mean system time (simulation)", $"{Num(result.AverageSystemTimeMinutes, 3)} min");
        Field(text, "Throughput (simulation)", $"{result.TotalPatientsServed} ÷ {Num(result.OperatingTimeMinutes, 3)} = {Num(result.ThroughputPerMinute, 3)} patients/min");

        foreach (var stage in stageMetrics)
        {
            Field(text, $"{stage.StageName} — expected / observed λ", $"{Num(stage.ArrivalRate)} / {Num(stage.ObservedArrivalRate)} patients/min ({stage.ObservedArrivals} arrivals)");
            Field(text, $"{stage.StageName} — mean service / stage time", $"{Num(stage.AverageServiceMinutes, 3)} / {Num(stage.AverageStageTimeMinutes, 3)} min");
            Field(text, $"{stage.StageName} — served", stage.PatientsServed.ToString(CultureInfo.InvariantCulture));
            Field(text, $"{stage.StageName} — mean wait", $"{Num(stage.AverageWaitMinutes, 3)} min");
            if (stage.PatientsServed > 0)
                Field(text, "  Wq = accumulated wait / served",
                    $"{Num(stage.AverageWaitMinutes * stage.PatientsServed, 3)} patient-min ÷ {stage.PatientsServed} = {Num(stage.AverageWaitMinutes, 3)} min (numerator reconstructed from recorded mean)");
            Field(text, "  Lq = integrated queue area / T",
                $"{Num(stage.AverageQueueLength * result.OperatingTimeMinutes, 3)} patient-min ÷ {Num(result.OperatingTimeMinutes, 3)} min = {Num(stage.AverageQueueLength, 3)} patients (area reconstructed from recorded mean)");
            Field(text, $"{stage.StageName} — mean queue", Num(stage.AverageQueueLength, 4));

            // The scalar is the FINAL session's state. On a multi-day run the mean
            // over sessions is a different and equally interesting number, so both
            // are shown and both are named — a reader must never have to guess which
            // one "backlog" refers to (D-193). One session: the scalar alone.
            var backlogSeries = stage.BacklogAtCloseBySession;
            if (backlogSeries.Count > 1)
            {
                Field(text, $"{stage.StageName} — final session",
                    $"{stage.BacklogAtClose} patients");
                Field(text, $"{stage.StageName} — mean across {backlogSeries.Count} sessions",
                    $"{backlogSeries.Average():0.#} patients (range {backlogSeries.Min()}-{backlogSeries.Max()})");
            }

            var drainSeries = stage.DrainMinutesBySession;
            if (drainSeries.Count > 1)
            {
                Field(text, $"{stage.StageName} — final session",
                    $"{Num(stage.DrainMinutes, 2)} min");
                Field(text, $"{stage.StageName} — mean across {drainSeries.Count} sessions",
                    $"{Num(drainSeries.Average(), 2)} min (range {Num(drainSeries.Min(), 2)}-{Num(drainSeries.Max(), 2)})");
            }
        }

        if (result.PriorityStatistics.Count > 0)
        {
            Section(text, "PRIORITY ANALYSIS — OBSERVED");
            Field(text, "Definitions", "Priority 1 highest. Wq = total queue time including interruptions ÷ completed patients. W = total time from external arrival to exit ÷ completed patients.");
            foreach (var priority in result.PriorityStatistics)
            {
                Field(text, $"Priority {priority.Priority}", $"Arrivals {priority.Arrivals}; completed {priority.Completed}; blocked {priority.Blocked}; interruptions {priority.Interruptions}");
                if (priority.Completed > 0)
                {
                    var completedPriority = result.Patients.Where(patient => patient.Priority == priority.Priority && patient.Exit.HasValue).ToArray();
                    Field(text, "  Wq = Σ wait / completed", $"{Num(completedPriority.Sum(patient => patient.Wait), 3)} ÷ {priority.Completed} = {Num(priority.AverageWait, 3)} min");
                    Field(text, "  W = Σ(exit − arrival) / completed", $"{Num(completedPriority.Sum(patient => patient.Exit!.Value - patient.Arrival), 3)} ÷ {priority.Completed} = {Num(priority.AverageSystemTime, 3)} min");
                }
                Field(text, "  Mean wait / system / maximum wait", $"{Num(priority.AverageWait, 3)} / {Num(priority.AverageSystemTime, 3)} / {Num(priority.MaximumWait, 3)} min");
            }
        }
        return text;
    }

    /// <summary>μ actually configured for a stage, preferring the per-stage rate list.</summary>
    private static double? StageServiceRate(SimulationParameters? parameters, int index)
    {
        if (parameters is null)
        {
            return null;
        }

        if (index < parameters.ServiceRates.Count && parameters.ServiceRates[index] is double configured)
        {
            return configured;
        }

        return index < parameters.ManualServiceRates.Count ? parameters.ManualServiceRates[index] : null;
    }

    /// <summary>The service distribution family configured for a stage, if any.</summary>
    private static string? ServiceFamilyOf(SimulationParameters? parameters, int index)
    {
        if (parameters is null || index >= parameters.ServiceFamilies.Count)
        {
            return null;
        }

        var family = parameters.ServiceFamilies[index]?.Family;
        return family is null ? null : family.ToString();
    }

    /// <summary>Adds a section heading row. The blank line the flat text used is
    /// implied by section boundaries in the grid render (D-165).</summary>
    private static void Section(List<CalculationRow> rows, string title) =>
        rows.Add(new CalculationRow(CalculationRowKind.Section, title, string.Empty, 0));

    /// <summary>Adds one <c>label : value</c> row.</summary>
    /// <remarks>
    /// Call sites bake the nesting into the label as leading spaces, which is how the
    /// flat monospace text indented it. Those spaces are read back here as an indent
    /// level and stripped from the label, so the dialog can indent the row with layout
    /// instead of with invisible characters that a proportional font renders wrongly.
    /// The flat renderer re-adds them, so <see cref="Build"/> is byte-identical.
    /// </remarks>
    private static void Field(List<CalculationRow> rows, string label, string value)
    {
        var trimmed = label.TrimStart();
        var indent = (label.Length - trimmed.Length) / 2;
        rows.Add(new CalculationRow(CalculationRowKind.Field, trimmed, value, indent));
    }
}
