# Section 6c — Module Reference: `OpdSimulator.Cli` and `scripts/`

`OpdSimulator.Cli` has **10 tracked `.cs` files** and 1,967 lines (9 commands in
`Commands/` plus `Program.cs`). It is a thin
headless shell over Core and Data: no command contains simulation arithmetic
of its own. `scripts/sample-data-generator/Program.cs` is a separate,
non-solution program that generates fixtures.

---

## 6c.1 `src/OpdSimulator.Cli/Program.cs` (220 lines)

`Program` (`:27`) is deliberately `public` so tests can call `Program.Run`
in-process without spawning a process (the type's own XML remark at
`:20-25`). The entry method is `Main` (`:48`) and the testable body is
`Run(string[] args, TextWriter stdout, TextWriter stderr, ILogger logger)`
(`:80`).

Responsibilities, in order:

1. **Logger construction.** `CreateMainLogger` (`:199-209`) and
   `CreateFileOnlyLogger` (`:211-220`) are separate on purpose; §4.5 explains
   why (clean stderr, stack traces only in the file).
2. **Dispatch.** A `switch` over `args[0]` with eight arms (`:95-106`).
3. **Usage errors.** No arguments prints `GlobalUsage` to stderr and returns
   2 (`:82-86`); an unknown verb prints the same and returns 2 (`:109-114`).
4. **Fatal conversion.** An exception escaping a command is logged Fatal and
   becomes exit code 3 (`:60-64`).

`GlobalUsage` (`:29-41`) lists seven verbs; the switch handles eight
(`validate` is missing from the text). This is a documentation drift **inside
the source**, observed directly at those lines, not inferred from external
docs.

---

## 6c.2 `src/OpdSimulator.Cli/Commands/CliShared.cs` (72 lines)

`CliShared` (`:10`) holds the helpers every data command needs:

| Member | Line | Behaviour |
|---|---|---|
| `TryLoadValidated` | `:19` | Load via `DataLoaderFactory`, validate, return a one-line error |
| `TryParseDouble` | `:46` | Invariant-culture parse |
| `TryParsePositive` | `:57` | Parse + positivity check + named error |

`TryLoadValidated` is the single path by which `verify`, `fit`,
`simulate-data` and `export` turn a path into a validated `DataSet`. A change
to load-failure wording therefore happens in one place.

---

## 6c.3 The eight commands

### `src/OpdSimulator.Cli/Commands/SimulateParamsCommand.cs` (109 lines)

The renamed Milestone-1 command (`:12`). `Run` (`:22`) parses λ, μ, servers,
horizon and seed through `TryParseArgs` (`:54`) and builds an `EngineConfig`,
then runs the single-stage engine and prints the metrics.

Its usage string still documents the bare legacy flags as appearing after the
subcommand (`:14-20`). `Fail` (`:103`) is the uniform usage-error helper.

### `src/OpdSimulator.Cli/Commands/VerifyCommand.cs` (78 lines)

`Run` (`:20`) loads and validates, then prints **every** issue with its row
and column and returns 0 when clean or 1 when any issue exists. The type
summary states the no-summary rule explicitly (`:9-11`). `GetOption` (`:71`)
is local because `verify` takes only `--file`.

### `src/OpdSimulator.Cli/Commands/FitCommand.cs` (283 lines)

`Run` (`:34`). The largest data command. It:

- validates family, stage, α, mode and unit **before** touching the file, so
  a usage error never produces a half-written report (`:50-84`);
- computes inter-arrival gaps and the selected service-stage samples;
- calls `ChiSquareTest.Run` for inter-arrival (`:102`) and service (`:120`);
- writes a JSON report under `logs/fit-*.json`.

The usage string (`:23-32`) is the authoritative list of options.

### `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs` (268 lines)

`Run` (`:54`). Path A on the command line: load + validate, estimate λ from
observed arrivals, fit per-stage μ, estimate p_exit, then run. It accepts only
`--distribution exponential` in this milestone and says so rather than
silently ignoring another value (`:70-75`). `--servers` is required and parsed
by `ParseServerCounts` (`:255`). The two engine calls are the single-stage
overload (`:198`) and the network overload (`:227`).

### `src/OpdSimulator.Cli/Commands/SimulateNetworkCommand.cs` (276 lines)

`Run` (`:50`). Path B on the command line: every parameter is explicit.
It refuses list-length mismatches (`:83`), p_exit with fewer than three stages
(`:96`), and `--days` combined with `--horizon` (`:120`). The calendar branch
calls `engine.Run(topology, calendar, generatorDays, seed, dailyCap)` (`:187`);
the plain branch calls `engine.Run(topology, seed, horizon)` (`:188`).

### `src/OpdSimulator.Cli/Commands/TraceCommand.cs` (245 lines)

`Run` (`:47`). Reruns a network configuration with a `TextWriterTraceSink` and
writes one line per state change to stdout or `--output`. The engine call at
`:176` passes a long fixed horizon (10,000 minutes) and the sink; the trace is
the deliverable, not the metrics.

### `src/OpdSimulator.Cli/Commands/ExportCommand.cs` (66 lines)

`Run` (`:19`). Loads, validates, and calls `DataExporter.ExportToCsv`. Default
output is derived from the input name when `--output` is absent (`:35`).

### `src/OpdSimulator.Cli/Commands/ValidateCommand.cs` (359 lines)

`Run` (`:61`). The analytical-comparison command and the producer of
`validation_report.txt` (type summary `:36`). It parses λ, μ, servers, horizon,
seed, `--ca2`, `--cs2`, `--model` and `--out` (`:79-122`), rejects an unknown
model by name (`:107-112`), and runs the engine at `:173` before writing the
report.

---

## 6c.4 Command-line contract

All eight commands follow the same contract, and the pattern is visible in
each `Run`:

| Aspect | Rule | Example |
|---|---|---|
| `--help` | Print usage, exit 0 | `src/OpdSimulator.Cli/Commands/FitCommand.cs:36-40` |
| Missing required option | stderr message + usage, exit 2 | `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs:62-68` |
| Invalid option value | stderr message, exit 2 | `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs:92-96` |
| File invalid | stderr one-line reason, exit 1 | `src/OpdSimulator.Cli/Commands/CliShared.cs:19-44` |
| Success | stdout report, exit 0 | `src/OpdSimulator.Cli/Commands/VerifyCommand.cs:46` |

No command writes progress to stdout; diagnostics go through Serilog. That
is what keeps `trace` output parseable.

---

## 6c.5 `scripts/sample-data-generator/Program.cs` (60+ lines)

A standalone generator, **not in `OpdSimulator.sln`** (the project file says so
at `scripts/sample-data-generator/sample-data-generator.csproj:3-4`). It takes
the repository root as its only argument (`:23-25`) and writes three fixtures:
the Excel sample, the CSV twin, and the dirty Excel fixture the validator must
reject (`:30-42`).

Its documented generating distributions are fixed in the type remarks
(`:9-17`):

- inter-arrival Exp(λ = 0.5/min)
- service Exp(μ = 0.666…/min)
- `System.Random(42)`
- arrivals from 08:15
- every row exits at Screening, so `p_exit = 1.0`

Because the generator is not in the solution, `dotnet build OpdSimulator.sln`
does not build it; §4.6 records the standalone invocation.

---

## 6c.6 File coverage

All 9 CLI files are covered above (Program + 8 commands, including
`src/OpdSimulator.Cli/Commands/CliShared.cs`), plus the one standalone script file.

- `src/OpdSimulator.Cli/` — 9
- `scripts/sample-data-generator/Program.cs` — 1
