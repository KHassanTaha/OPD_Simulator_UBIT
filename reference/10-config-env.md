# Section 11 — Configuration and Environment

There are three kinds of configuration in this repository: the SDK/build
configuration, runtime paths that are derived from the environment, and the
per-run parameters the user supplies. A JSON template exists but is **not
read by any code path**; this section documents that explicitly because the
file's presence invites the opposite assumption.

## 11.1 SDK and build configuration

`global.json` pins the SDK (`global.json:2-5`):

```json
{ "sdk": { "version": "8.0.100", "rollForward": "latestFeature" } }
```

The comment in `SeededRandomSource` explains why the pin matters: .NET 8's
`System.Random` is deterministic per runtime version, so the seed-42
regression depends on running the same runtime (`src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:6-10`).

All projects target `net8.0`, enable nullable reference types and implicit
usings. There is no `Directory.Build.props`, no `Directory.Build.targets` and
no `.props`/`.targets` file tracked in the repository (`git ls-files`).

| Project | Notable properties | Citation |
|---|---|---|
| Core | library; `net8.0`; nullable | `src/OpdSimulator.Core/OpdSimulator.Core.csproj` |
| Data | library; references Core | `src/OpdSimulator.Data/OpdSimulator.Data.csproj` |
| CLI | `OutputType=Exe`; references Core + Data | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj` |
| App | `OutputType=WinExe`; compiled bindings on; `InternalsVisibleTo` tests | `src/OpdSimulator.App/OpdSimulator.App.csproj` |

Two App-specific build inputs are configuration in the meaningful sense:

- `AvaloniaUseCompiledBindingsByDefault=true` (`src/OpdSimulator.App/OpdSimulator.App.csproj:9`) — every
  `{Binding}` is compile-checked; a typo is a build error.
- The user manual is embedded from `docs/USER_MANUAL.md` with a fixed logical
  name (`src/OpdSimulator.App/OpdSimulator.App.csproj:37-39`). This is the only build-time dependency on a
  markdown file. No code reads the resource yet (§5.1).

## 11.2 The unused JSON template

`appsettings.template.json` contains a Serilog section and a Simulation
section (`appsettings.template.json:2-32`):

| Key | Value |
|---|---|
| `Serilog.MinimumLevel.Default` | `Information` |
| `Serilog.WriteTo` | Console + rolling file `logs/app-.log`, 7 retained |
| `Simulation.RandomSeed` | 42 |
| `Simulation.DefaultServers` | Reception 1, Screening 2, Doctor 3 |

**No code reads this file.** A repository-wide search for `appsettings` in
`*.cs` returns nothing; the logger is built in code
(`src/OpdSimulator.App/Program.cs:47-67`,
`src/OpdSimulator.Cli/Program.cs:199-220`). The template's `MinimumLevel` is
`Information`, while the App's code sets `Debug`
(`src/OpdSimulator.App/Program.cs:53`), and the template has no error-only sink while both
programs add one. The template is therefore not a description of runtime
configuration; it is a stale artefact.

The seed and server defaults it names do exist in code, but from different
sources:

- seed 42: `SeededRandomSource.DefaultSeed`
  (`src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:15`);
- server counts: the config panel's stage defaults, not a config file (see
  §11.5).

## 11.3 Runtime paths

Every path is derived, never hardcoded with a separator:

| Purpose | Path | Derived from | Citation |
|---|---|---|---|
| App log | `logs/app-.log` | `Environment.CurrentDirectory` | `src/OpdSimulator.App/Program.cs:49-59` |
| App error log | `logs/errors-.log` | same | `src/OpdSimulator.App/Program.cs:60-65` |
| Crash log | `logs/crash-YYYYMMDD.log` | same | `src/OpdSimulator.App/Services/CrashReporter.cs:86-89` |
| CLI log | `logs/app-.log`, `logs/errors-.log` | `Environment.CurrentDirectory` | `src/OpdSimulator.Cli/Program.cs:199-220` |
| UI preferences | `<ApplicationData>/OpdSimulator/ui.json` | `Environment.GetFolderPath(ApplicationData)` | `src/OpdSimulator.App/Services/WidgetPreferences.cs:34-38` |
| Fit report (CLI) | `logs/fit-*.json` | `Environment.CurrentDirectory` | `src/OpdSimulator.Cli/Commands/FitCommand.cs:23-32` |
| Validation report | `validation_report.txt` (default) | caller's CWD unless `--out` | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:77` |

The log location being the **current directory** means launching the app from
a different directory produces a different `logs/` folder. That is visible in
the code (`Environment.CurrentDirectory`), and it is why the crash dialog
prints the absolute path it wrote (`src/OpdSimulator.App/Services/CrashReporter.cs:126`).

`WidgetPreferences` is the exception that uses a per-user location, and its
comment explains the choice: configuration, data and results are not
persisted, only widget visibility and collapsed sections
(`src/OpdSimulator.App/Services/WidgetPreferences.cs:1-10`, `:40-46`).

## 11.4 Environment variables

No environment variable is read anywhere in `src/` or `scripts/`
(`grep -rn 'GetEnvironmentVariable'` returns nothing). Consequently:

- there is no way to override the log directory without changing the working
  directory;
- there is no way to select a configuration file at runtime;
- there is no secret or credential to manage.

This is consistent with a desktop teaching application, and it means a
"configuration precedence" table would have only one row: compiled defaults.

## 11.5 Per-run parameters (the real configuration surface)

The runtime configuration the user controls lives in `ConfigPanelViewModel`
and its fields:

| Parameter | Default / source | Citation |
|---|---|---|
| Data source mode | `FitFromData` (Path A selected, no file yet) | `src/OpdSimulator.App/Models/DataSourceMode.cs:8-9`; `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:181-182` |
| λ | typed, or MLE / window from a file | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:436` (`EffectiveLambda`) |
| μ per stage | typed / fitted / comma list | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:2775` (`ResolveMu`) |
| Server count per stage | typed, or seeded from recorded history | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:1627-1670` (`SeedServerCountsFromHistory`) |
| p_exit | typed, or fitted, else 0.4 | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:70`, `:404` |
| p_bypass | typed, or fitted, else off | `src/OpdSimulator.App/Services/SimulationCoordinator.cs:430-441` |
| Run mode | `ClinicDay` | `src/OpdSimulator.App/Models/RunMode.cs:12`; `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:695-698` |
| Start day | Monday | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:818`, options at `:87-89` |
| Generator days / horizon | mode-dependent | `src/OpdSimulator.App/Models/RunMode.cs:9-21` |
| Daily cap | `85` per session; blank = unlimited (null) | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:808`, `:814`; `src/OpdSimulator.App/Models/SimulationParameters.cs:40` |
| Seed | 42 | `src/OpdSimulator.Core/Distributions/SeededRandomSource.cs:15` |
| Trace level | `Detailed` | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:879` |
| Display unit | minutes | `src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs:476`; enum at `src/OpdSimulator.App/Models/TimeUnit.cs:16` |
| α | 0.05 | `FitsService.DefaultAlpha` (`src/OpdSimulator.App/Services/FitsService.cs:16`) |

The defaults are field initialisers and constants, not a config file. A
change to a default is a source change and a rebuild.

## 11.6 Precedence

There is exactly one precedence chain for μ, and it lives in
`ConfigPanelViewModel.ResolveMu` (`:2775-2807`):

| Mode | Order |
|---|---|
| `EnterManually` | row μ only |
| `FitFromData` | user-set row μ → fitted μ → comma-list μ → typed fallback |

The coordinator then applies its own fallback when the list entry is null:
`ServiceRates[i] → ManualServiceRates[i] → FittedRateFor(name)`
(`src/OpdSimulator.App/Services/SimulationCoordinator.cs:313-318`). In
practice the config panel has already folded the chain into the list, so the
coordinator's fallback is a second line of defence, not a second policy.

For λ the order is: manual typed → selected window estimate → MLE
(`src/OpdSimulator.App/Services/SimulationCoordinator.cs:130-140`).

For p_exit and p_bypass: override → fitted → default/off
(`:404-439`).

## 11.7 CLI configuration

The CLI has no config file; its configuration is its arguments. Each command
parses a fixed option set, and the usage string is the contract:

| Command | Options (from its usage string) | Citation |
|---|---|---|
| `simulate-params` | `--lambda --mu --servers --horizon --seed` | `src/OpdSimulator.Cli/Commands/SimulateParamsCommand.cs:14-20` |
| `verify` | `--file` | `src/OpdSimulator.Cli/Commands/VerifyCommand.cs:15-18` |
| `fit` | `--file --distribution --stage --alpha --mode --fit-unit` | `src/OpdSimulator.Cli/Commands/FitCommand.cs:23-32` |
| `simulate-data` | `--file --servers --distribution --horizon --seed --fit-unit` | `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs:43-52` |
| `simulate-network` | `--lambda --c --mu --stages --p-exit --days --start-day --cap --horizon --seed --verbose` | `src/OpdSimulator.Cli/Commands/SimulateNetworkCommand.cs:35-48` |
| `trace` | `--lambda --mu --servers --stages --p-exit --patients --seed --level --output --real-start` | `src/OpdSimulator.Cli/Commands/TraceCommand.cs:34-45` |
| `export` | `--file --output` | `src/OpdSimulator.Cli/Commands/ExportCommand.cs:14-17` |
| `validate` | `--lambda --mu --servers --horizon --seed --ca2 --cs2 --model --out` | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:42-53` |

`SimulateDataCommand` accepts only `--distribution exponential` in this
milestone and returns exit 2 for anything else rather than ignoring it
(`:70-75`).

## 11.8 Secrets and data

There is no secret in the repository. The only data files the code expects
are user-selected patient files and the generated samples; the sample
generator writes into `samples/` and the test fixtures directory
(`scripts/sample-data-generator/Program.cs:30-42`). The `.gitignore` is the
mechanism that keeps `bin/`, `obj/` and logs out of version control; no
credential is read at runtime.

## 11.9 Verified environment facts

| Fact | Value | Evidence |
|---|---|---|
| SDK requested | 8.0.100, roll-forward latest feature | `global.json:3-4` |
| Target framework | `net8.0` in every project | all four `.csproj` files |
| Platform-specific APIs | Avalonia/`Environment` only; no P/Invoke | no `DllImport` in `src/` |
| Path construction | `Path.Combine` throughout | e.g. `src/OpdSimulator.App/Program.cs:49`, `src/OpdSimulator.App/Services/WidgetPreferences.cs:35-37` |
| CI | No workflow file tracked | `git ls-files '.github/**'` returns nothing |
