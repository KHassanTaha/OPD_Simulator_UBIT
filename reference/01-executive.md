# Section 1 — Executive Summary

## 1.1 What the system does

The repository contains a discrete-event simulator of an out-patient department
(OPD) queue network, in two front ends over one shared engine. A run is defined by
an external arrival rate `λ₀`, an ordered list of service stages each with a server
count `c` and a service distribution (or rate `μ`), an optional probabilistic exit
after a designated stage, an optional bypass over a designated stage, an optional
admission cap on a designated stage, and either a flat arrival window
(`horizonMinutes`) or a weekly clinic calendar with a daily arrival window.
`Engine.Run` (`src/OpdSimulator.Core/Engine/Engine.cs:175-186`,
`src/OpdSimulator.Core/Engine/Engine.cs:227-242`) validates the topology
(`NetworkTopology.Validate`, `src/OpdSimulator.Core/Stages/NetworkTopology.cs:448-463`),
seeds a wrapped RNG (`src/OpdSimulator.Core/Engine/Engine.cs:263`), materialises fresh
`Stage` objects with FIFO queues and `c` servers
(`src/OpdSimulator.Core/Stages/Stage.cs:40-42`), then repeatedly dequeues the earliest
`Event` from a `PriorityQueue`-backed future-event list
(`src/OpdSimulator.Core/Events/FEL.cs:16`), advances the clock, and handles arrivals,
service starts, service ends, routing, exit and bypass
(`src/OpdSimulator.Core/Engine/Engine.cs:369-457`). The run ends when the FEL drains
or when an optional completed-patient cap is reached
(`src/OpdSimulator.Core/Engine/Engine.cs:455-456`), and produces an immutable
`SimulationResult` carrying whole-run and per-stage metrics, per-server utilisation,
per-session series, chart samples, and the inter-arrival/service values the RNG
actually generated (`src/OpdSimulator.Core/Engine/Engine.cs:594-619`).

Around that engine:

- `OpdSimulator.Data` parses CSV (`CsvHelper`) and XLSX (`ClosedXML`), validates
  rows, derives inter-arrival times, service times per stage and the screening exit
  probability, and fits six distribution families with a chi-square
  goodness-of-fit test.
- `OpdSimulator.Cli` exposes eight verbs over the engine and the data layer and
  writes trace files and exports.
- `OpdSimulator.App` is an Avalonia desktop application (MVVM via
  `CommunityToolkit.Mvvm`, charts via `LiveChartsCore.SkiaSharpView.Avalonia`) with
  three tabs (Simulation, Input, Help) and a results panel.

## 1.2 Entry points

| Entry point | Kind | Location |
|---|---|---|
| `Program.Main(string[])` | GUI process entry | `src/OpdSimulator.App/Program.cs:19` |
| `App.Initialize()` | Avalonia XAML loader | `src/OpdSimulator.App/App.axaml.cs:52` |
| `App.OnFrameworkInitializationCompleted()` | Main window creation | `src/OpdSimulator.App/App.axaml.cs:135` |
| `Program.Main(string[] args)` | CLI process entry | `src/OpdSimulator.Cli/Program.cs:48` |
| CLI verb `simulate-params` | `SimulateParamsCommand` | `src/OpdSimulator.Cli/Program.cs:97` |
| CLI verb `verify` | `VerifyCommand` | `src/OpdSimulator.Cli/Program.cs:98` |
| CLI verb `fit` | `FitCommand` | `src/OpdSimulator.Cli/Program.cs:99` |
| CLI verb `simulate-data` | `SimulateDataCommand` | `src/OpdSimulator.Cli/Program.cs:100` |
| CLI verb `simulate-network` | `SimulateNetworkCommand` | `src/OpdSimulator.Cli/Program.cs:101` |
| CLI verb `trace` | `TraceCommand` | `src/OpdSimulator.Cli/Program.cs:102` |
| CLI verb `export` | `ExportCommand` | `src/OpdSimulator.Cli/Program.cs:103` |
| CLI verb `validate` | `ValidateCommand` | `src/OpdSimulator.Cli/Program.cs:104` |
| Standalone sample generator | `Program.Main(string[])` | `scripts/sample-data-generator/Program.cs:21` (not in the solution; `scripts/sample-data-generator/sample-data-generator.csproj:3-4`) |

There is no DI container and no `ServiceCollection` registration anywhere in the
repository. The GUI's only composition root is the XAML data context:
`<Window.DataContext><viewModels:MainViewModel/></Window.DataContext>`
(`src/OpdSimulator.App/Views/MainWindow.axaml:17-19`), instantiated by Avalonia when
`App` creates `new MainWindow()` (`src/OpdSimulator.App/App.axaml.cs:139`). The CLI
constructs a command object per verb in its dispatch switch
(`src/OpdSimulator.Cli/Program.cs:95-106`). This is stated as a decision with
evidence in §13.

## 1.3 Layers, derived from `ProjectReference` only

| Layer | Project | References | What the reference direction implies |
|---|---|---|---|
| Domain/engine | `src/OpdSimulator.Core/OpdSimulator.Core.csproj` | none (`:9-12` has packages only) | Leaf. Cannot see UI, data files, or the CLI. |
| Data | `src/OpdSimulator.Data/OpdSimulator.Data.csproj` | Core (`:16`) | Parsing and fitting may use engine types (`DistributionSpec`, `NetworkTopology`) but never UI. |
| CLI | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj` | Core (`:17`), Data (`:18`) | Text front end over both libraries. |
| GUI | `src/OpdSimulator.App/OpdSimulator.App.csproj` | Core (`:13`), Data (`:14`) | Desktop front end over both libraries. |
| App tests | `tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj` | App (`:13`) | Headless Avalonia tests reach into the App assembly, which grants them `InternalsVisibleTo` (`src/OpdSimulator.App/OpdSimulator.App.csproj:33`). |
| CLI tests | `tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj` | CLI (`:26`) | Exercises verbs in-process. |
| Core tests | `tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj` | Core (`:26`) | — |
| Data tests | `tests/OpdSimulator.Data.Tests/OpdSimulator.Data.Tests.csproj` | Data (`:13`) | — |

Two consequences follow directly from those edges and are visible in code:

1. `OpdSimulator.Cli` and `OpdSimulator.App` cannot reference each other. Any shared
   presentation-agnostic logic must live in Core or Data, and the CLI therefore
   re-implements its own formatting; for example
   `src/OpdSimulator.Cli/Commands/CliShared.cs` exists only in the CLI project.
2. `OpdSimulator.Core` has a Serilog package reference
   (`src/OpdSimulator.Core/OpdSimulator.Core.csproj:11`) and takes `ILogger` in its
   constructor (`src/OpdSimulator.Core/Engine/Engine.cs:105`), so logging is part of
   the engine's contract, not an App concern.

## 1.4 Layer dependency graph

```mermaid
graph TD
    Core["OpdSimulator.Core<br/>library, net8.0<br/>src/OpdSimulator.Core/OpdSimulator.Core.csproj:4"]
    Data["OpdSimulator.Data<br/>library, net8.0<br/>src/OpdSimulator.Data/OpdSimulator.Data.csproj:4"]
    Cli["OpdSimulator.Cli<br/>Exe, net8.0<br/>src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:4-5"]
    App["OpdSimulator.App<br/>WinExe, net8.0<br/>src/OpdSimulator.App/OpdSimulator.App.csproj:4-5"]
    CoreTests["OpdSimulator.Core.Tests<br/>test<br/>tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:4"]
    DataTests["OpdSimulator.Data.Tests<br/>test<br/>tests/OpdSimulator.Data.Tests/OpdSimulator.Data.Tests.csproj:4"]
    CliTests["OpdSimulator.Cli.Tests<br/>test<br/>tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:4"]
    AppTests["OpdSimulator.App.Tests<br/>test<br/>tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj:4"]

    Data -->|"ProjectReference<br/>src/OpdSimulator.Data/OpdSimulator.Data.csproj:16"| Core
    Cli -->|"src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:17"| Core
    Cli -->|"src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:18"| Data
    App -->|"src/OpdSimulator.App/OpdSimulator.App.csproj:13"| Core
    App -->|"src/OpdSimulator.App/OpdSimulator.App.csproj:14"| Data
    CoreTests -->|"tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:26"| Core
    DataTests -->|"tests/OpdSimulator.Data.Tests/OpdSimulator.Data.Tests.csproj:13"| Data
    CliTests -->|"tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:26"| Cli
    AppTests -->|"tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj:13"| App
```

Note the absence of an edge `Cli → App` and `App → Cli`; the graph is a DAG with
`Core` as the single sink.

## 1.5 What "one run" means, numerically

The arithmetic that everything else reports is fixed in
`src/OpdSimulator.Core/Engine/Engine.cs`:

- `ρᵢ = λᵢ / (cᵢ·μᵢ)` per stage, where `λᵢ` is the routing-derived inflow
  (`src/OpdSimulator.Core/Stages/Stage.cs:58`,
  `src/OpdSimulator.Core/Stages/NetworkTopology.cs:309-310`).
- A run is refused before any draw when any `ρᵢ ≥ 1`
  (`src/OpdSimulator.Core/Engine/Engine.cs:257`,
  `src/OpdSimulator.Core/Stages/NetworkTopology.cs:454-462`).
- Operating time is the clock at FEL drain for a horizon run
  (`src/OpdSimulator.Core/Engine/Engine.cs:464`) and the sum of per-session
  first-arrival-to-last-service-end intervals for a calendar run
  (`src/OpdSimulator.Core/Engine/Engine.cs:1290-1298`).
- Utilisation is `BusyTimeMinutes / operatingTime`, asserted into `[0,1]`
  (`src/OpdSimulator.Core/Servers/Server.cs:73-83`).
- Average wait is `Σ stageWaitMinutes / completed`
  (`src/OpdSimulator.Core/Engine/Engine.cs:597`); average queue length is the
  time-integrated area under each queue divided by operating time
  (`src/OpdSimulator.Core/Engine/Engine.cs:526`).

# Section 2 — Solution and Project Map

There are eight projects in `OpdSimulator.sln` plus one standalone project outside
it. The solution declares two solution folders, `src` and `tests`
(`OpdSimulator.sln:6`, `OpdSimulator.sln:16`), and nests the projects accordingly
(`OpdSimulator.sln:68-77`). No project declares `<AssemblyName>` or
`<RootNamespace>`, so MSBuild's defaults apply: assembly name and root namespace both
equal the project file's base name.

```mermaid
graph LR
    subgraph sln["OpdSimulator.sln"]
        subgraph srcFolder["src (solution folder OpdSimulator.sln:6)"]
            Core["OpdSimulator.Core<br/>OpdSimulator.sln:8"]
            Data["OpdSimulator.Data<br/>OpdSimulator.sln:10"]
            App["OpdSimulator.App<br/>OpdSimulator.sln:12"]
            Cli["OpdSimulator.Cli<br/>OpdSimulator.sln:14"]
        end
        subgraph testFolder["tests (solution folder OpdSimulator.sln:16)"]
            CoreT["OpdSimulator.Core.Tests<br/>OpdSimulator.sln:18"]
            DataT["OpdSimulator.Data.Tests<br/>OpdSimulator.sln:20"]
            CliT["OpdSimulator.Cli.Tests<br/>OpdSimulator.sln:22"]
            AppT["OpdSimulator.App.Tests<br/>OpdSimulator.sln:24"]
        end
    end
    Outside["sample-data-generator<br/>scripts/sample-data-generator/sample-data-generator.csproj:1<br/>(not in solution, csproj:3-4)"]
```

## 2.1 `OpdSimulator.Core` — library

| Property | Value | Evidence |
|---|---|---|
| Kind | class library | no `OutputType`; SDK default `Library` (`src/OpdSimulator.Core/OpdSimulator.Core.csproj:1`) |
| Target framework | `net8.0` | `src/OpdSimulator.Core/OpdSimulator.Core.csproj:4` |
| Assembly name | `OpdSimulator.Core` | default; no `<AssemblyName>` |
| Root namespace | `OpdSimulator.Core` | default; declarations use it, e.g. `src/OpdSimulator.Core/Engine/Engine.cs:1` |
| Output type | library (`.dll`) | implied by no `OutputType` |
| Implicit usings / nullable | enabled / enabled | `src/OpdSimulator.Core/OpdSimulator.Core.csproj:5-6` |
| Artifacts | managed `.dll` only; no native assets in the package references | direct packages have no `build/` targets (see §3.6) |

Direct `PackageReference`:

| Id@Version | Line |
|---|---|
| `MathNet.Numerics@5.0.0` | `src/OpdSimulator.Core/OpdSimulator.Core.csproj:10` |
| `Serilog@4.4.0` | `src/OpdSimulator.Core/OpdSimulator.Core.csproj:11` |

Direct `ProjectReference`: none.

Note that `MathNet.Numerics` here is used only by the samplers
(`src/OpdSimulator.Core/Distributions/GammaSampler.cs:20`,
`src/OpdSimulator.Core/Distributions/NormalSampler.cs:6`,
`src/OpdSimulator.Core/Distributions/LognormalSampler.cs:23`,
`src/OpdSimulator.Core/Distributions/UniformSampler.cs:6`) and the `Random` adapter
(`src/OpdSimulator.Core/Distributions/MathNetRandomAdapter.cs:32`). The engine itself
uses no MathNet API.

## 2.2 `OpdSimulator.Data` — library

| Property | Value | Evidence |
|---|---|---|
| Kind | class library | no `OutputType` (`src/OpdSimulator.Data/OpdSimulator.Data.csproj:1`) |
| Target framework | `net8.0` | `src/OpdSimulator.Data/OpdSimulator.Data.csproj:4` |
| Assembly name | `OpdSimulator.Data` | default |
| Root namespace | `OpdSimulator.Data` | default; e.g. `src/OpdSimulator.Data/Loaders/CsvLoader.cs` namespace declaration |
| Output type | library (`.dll`) | implied |
| Implicit usings / nullable | enabled / enabled | `src/OpdSimulator.Data/OpdSimulator.Data.csproj:5-6` |

Direct `PackageReference`:

| Id@Version | Line |
|---|---|
| `ClosedXML@0.105.1` | `src/OpdSimulator.Data/OpdSimulator.Data.csproj:10` |
| `CsvHelper@33.1.0` | `src/OpdSimulator.Data/OpdSimulator.Data.csproj:11` |
| `MathNet.Numerics@5.0.0` | `src/OpdSimulator.Data/OpdSimulator.Data.csproj:12` |

Direct `ProjectReference`:

| Target | Line |
|---|---|
| `OpdSimulator.Core` | `src/OpdSimulator.Data/OpdSimulator.Data.csproj:16` |

## 2.3 `OpdSimulator.Cli` — executable

| Property | Value | Evidence |
|---|---|---|
| Kind | console executable | `<OutputType>Exe</OutputType>` (`src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:4`) |
| Target framework | `net8.0` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:5` |
| Assembly name | `OpdSimulator.Cli` | default |
| Root namespace | `OpdSimulator.Cli` | default |
| Output type | `Exe` → platform apphost plus `.dll` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:4` |
| Implicit usings / nullable | enabled / enabled | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:6-7` |

Direct `PackageReference`:

| Id@Version | Line |
|---|---|
| `Serilog@4.4.0` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:11` |
| `Serilog.Sinks.Console@6.1.1` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:12` |
| `Serilog.Sinks.File@7.0.0` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:13` |

Direct `ProjectReference`:

| Target | Line |
|---|---|
| `OpdSimulator.Core` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:17` |
| `OpdSimulator.Data` | `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:18` |

## 2.4 `OpdSimulator.App` — GUI executable

| Property | Value | Evidence |
|---|---|---|
| Kind | desktop GUI executable | `<OutputType>WinExe</OutputType>` (`src/OpdSimulator.App/OpdSimulator.App.csproj:4`) |
| Target framework | `net8.0` | `src/OpdSimulator.App/OpdSimulator.App.csproj:5` |
| Assembly name | `OpdSimulator.App` | default |
| Root namespace | `OpdSimulator.App` | default |
| COM interop | enabled (`BuiltInComInteropSupport`) | `src/OpdSimulator.App/OpdSimulator.App.csproj:8` |
| Compiled bindings | on by default | `src/OpdSimulator.App/OpdSimulator.App.csproj:9` |
| Implicit usings / nullable | enabled / enabled | `src/OpdSimulator.App/OpdSimulator.App.csproj:6-7` |

`WinExe` on Linux still produces a runnable apphost; the output is a native
launcher plus managed `.dll` and the Avalonia/Skia native libraries that the
package graph supplies (see §3).

Direct `PackageReference`:

| Id@Version | Line |
|---|---|
| `Avalonia@11.3.3` | `src/OpdSimulator.App/OpdSimulator.App.csproj:18` |
| `Avalonia.Desktop@11.3.3` | `src/OpdSimulator.App/OpdSimulator.App.csproj:19` |
| `Avalonia.Themes.Fluent@11.3.3` | `src/OpdSimulator.App/OpdSimulator.App.csproj:20` |
| `CommunityToolkit.Mvvm@8.4.2` | `src/OpdSimulator.App/OpdSimulator.App.csproj:21` |
| `LiveChartsCore.SkiaSharpView.Avalonia@2.0.5` | `src/OpdSimulator.App/OpdSimulator.App.csproj:22` |
| `Serilog@4.4.0` | `src/OpdSimulator.App/OpdSimulator.App.csproj:23` |
| `Serilog.Sinks.Console@6.1.1` | `src/OpdSimulator.App/OpdSimulator.App.csproj:24` |
| `Serilog.Sinks.File@7.0.0` | `src/OpdSimulator.App/OpdSimulator.App.csproj:25` |

Direct `ProjectReference`:

| Target | Line |
|---|---|
| `OpdSimulator.Core` | `src/OpdSimulator.App/OpdSimulator.App.csproj:13` |
| `OpdSimulator.Data` | `src/OpdSimulator.App/OpdSimulator.App.csproj:14` |

Artifact-producing items beyond compilation:

| Item | What it does | Line |
|---|---|---|
| `<AvaloniaResource Include="Assets\**" />` | embeds every file under `Assets/` as an Avalonia resource (theme dictionaries, logos) | `src/OpdSimulator.App/OpdSimulator.App.csproj:29` |
| `<InternalsVisibleTo Include="OpdSimulator.App.Tests" />` | grants the test assembly access to `internal` members | `src/OpdSimulator.App/OpdSimulator.App.csproj:33` |
| `<EmbeddedResource Include="..\..\docs\USER_MANUAL.md" LogicalName="OpdSimulator.App.Assets.UserManual.md" Link="Assets\UserManual.md" />` | embeds the user manual at a fixed logical name so the in-app guide can read it | `src/OpdSimulator.App/OpdSimulator.App.csproj:37-39` |

The `EmbeddedResource` is a build-time dependency on a Markdown file outside the
project. It is cited here only as a build input; its contents were not read.

## 2.5 `OpdSimulator.Core.Tests` — test project

| Property | Value | Evidence |
|---|---|---|
| Kind | test library | `<IsTestProject>true</IsTestProject>` (`tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:9`) |
| Target framework | `net8.0` | `tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:4` |
| Packable | false | `tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:8` |
| Assembly name / root namespace | `OpdSimulator.Core.Tests` | default |

Packages: `Microsoft.NET.Test.Sdk@17.6.0` (`:13`), `xunit@2.4.2` (`:14`),
`xunit.runner.visualstudio@2.4.5` (`:15`, private assets `:17`),
`coverlet.collector@6.0.0` (`:19`, private assets `:21`).

Project reference: `OpdSimulator.Core` (`tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:26`).

Artifacts: `<None Include="Fixtures/**/*" CopyToOutputDirectory="PreserveNewest" />`
copies the trace golden file to output (`tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:30`).

## 2.6 `OpdSimulator.Data.Tests` — test project

Packages: `Microsoft.NET.Test.Sdk@17.6.0` (`tests/OpdSimulator.Data.Tests/OpdSimulator.Data.Tests.csproj:17`),
`xunit@2.4.2` (`:18`), `xunit.runner.visualstudio@2.4.5` (`:19`),
`coverlet.collector@6.0.0` (`:23`).
Project reference: `OpdSimulator.Data` (`:13`). No fixture-copy item, so the
`tests/OpdSimulator.Data.Tests/Fixtures/dirty_missing.xlsx` file must be located by path relative to the test
source rather than the output directory (see §14).

## 2.7 `OpdSimulator.Cli.Tests` — test project

Packages: `Microsoft.NET.Test.Sdk@17.6.0` (`tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:13`),
`xunit@2.4.2` (`:14`), `xunit.runner.visualstudio@2.4.5` (`:15`),
`coverlet.collector@6.0.0` (`:19`).
Project reference: `OpdSimulator.Cli` (`:26`).
Artifacts: copies the Core trace fixture into the CLI test output under
`Fixtures/` (`tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:30-32`).

## 2.8 `OpdSimulator.App.Tests` — test project

Packages: `Avalonia@11.3.3` (`tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj:17`),
`Avalonia.Headless@11.3.3` (`:18`), `Avalonia.Headless.XUnit@11.3.3` (`:19`),
`Microsoft.NET.Test.Sdk@17.6.0` (`:20`), `xunit@2.4.2` (`:21`),
`xunit.runner.visualstudio@2.4.5` (`:22`), `coverlet.collector@6.0.0` (`:26`).
Project reference: `OpdSimulator.App` (`:13`).

This is the only test project that references a UI toolkit, and the only one whose
packages bring native assets into the test output (`SkiaSharp.NativeAssets.Linux`,
`HarfBuzzSharp.NativeAssets.Linux`; see §3).

## 2.9 `sample-data-generator` — standalone tool (not in solution)

| Property | Value | Evidence |
|---|---|---|
| Kind | console executable | `<OutputType>Exe</OutputType>` (`scripts/sample-data-generator/sample-data-generator.csproj:6`) |
| Target framework | `net8.0` | `:7` |
| Package | `ClosedXML@0.105.1` | `scripts/sample-data-generator/sample-data-generator.csproj:13` |
| Solution membership | none; the file states it in a comment | `scripts/sample-data-generator/sample-data-generator.csproj:3-4` |

Because it is not in the solution, `dotnet build OpdSimulator.sln` does not build it.

## 2.10 Project → project reference graph (edge-labelled)

```mermaid
graph LR
    Core["OpdSimulator.Core<br/>src/OpdSimulator.Core/OpdSimulator.Core.csproj"]
    Data["OpdSimulator.Data<br/>src/OpdSimulator.Data/OpdSimulator.Data.csproj"]
    Cli["OpdSimulator.Cli<br/>src/OpdSimulator.Cli/OpdSimulator.Cli.csproj"]
    App["OpdSimulator.App<br/>src/OpdSimulator.App/OpdSimulator.App.csproj"]
    CoreT["OpdSimulator.Core.Tests<br/>tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj"]
    DataT["OpdSimulator.Data.Tests<br/>tests/OpdSimulator.Data.Tests/OpdSimulator.Data.Tests.csproj"]
    CliT["OpdSimulator.Cli.Tests<br/>tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj"]
    AppT["OpdSimulator.App.Tests<br/>tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj"]
    Gen["sample-data-generator<br/>scripts/sample-data-generator/sample-data-generator.csproj"]

    Data -->|"csproj:16"| Core
    Cli -->|"csproj:17"| Core
    Cli -->|"csproj:18"| Data
    App -->|"csproj:13"| Core
    App -->|"csproj:14"| Data
    CoreT -->|"csproj:26"| Core
    DataT -->|"csproj:13"| Data
    CliT -->|"csproj:26"| Cli
    AppT -->|"csproj:13"| App
    Gen -.->|"no reference (csproj:12-14)"| Gen
```

## 2.11 Package → consuming project (direct references only)

```mermaid
graph LR
    MathNet["MathNet.Numerics 5.0.0"]
    Serilog["Serilog 4.4.0"]
    ClosedXml["ClosedXML 0.105.1"]
    CsvHelper["CsvHelper 33.1.0"]
    Avalonia["Avalonia 11.3.3"]
    AvaloniaDesktop["Avalonia.Desktop 11.3.3"]
    Fluent["Avalonia.Themes.Fluent 11.3.3"]
    Mvvm["CommunityToolkit.Mvvm 8.4.2"]
    Lc["LiveChartsCore.SkiaSharpView.Avalonia 2.0.5"]
    SinkConsole["Serilog.Sinks.Console 6.1.1"]
    SinkFile["Serilog.Sinks.File 7.0.0"]
    TestSdk["Microsoft.NET.Test.Sdk 17.6.0"]
    Xunit["xunit 2.4.2"]
    XunitVs["xunit.runner.visualstudio 2.4.5"]
    Coverlet["coverlet.collector 6.0.0"]
    Headless["Avalonia.Headless 11.3.3"]
    HeadlessX["Avalonia.Headless.XUnit 11.3.3"]

    Core["OpdSimulator.Core"]
    Data["OpdSimulator.Data"]
    Cli["OpdSimulator.Cli"]
    App["OpdSimulator.App"]
    CoreT["OpdSimulator.Core.Tests"]
    DataT["OpdSimulator.Data.Tests"]
    CliT["OpdSimulator.Cli.Tests"]
    AppT["OpdSimulator.App.Tests"]
    Gen["sample-data-generator"]

    MathNet --> Core
    MathNet --> Data
    Serilog --> Core
    Serilog --> Cli
    Serilog --> App
    ClosedXml --> Data
    ClosedXml --> Gen
    CsvHelper --> Data
    Avalonia --> App
    Avalonia --> AppT
    AvaloniaDesktop --> App
    Fluent --> App
    Mvvm --> App
    Lc --> App
    SinkConsole --> Cli
    SinkConsole --> App
    SinkFile --> Cli
    SinkFile --> App
    TestSdk --> CoreT
    TestSdk --> DataT
    TestSdk --> CliT
    TestSdk --> AppT
    Xunit --> CoreT
    Xunit --> DataT
    Xunit --> CliT
    Xunit --> AppT
    XunitVs --> CoreT
    XunitVs --> DataT
    XunitVs --> CliT
    XunitVs --> AppT
    Coverlet --> CoreT
    Coverlet --> DataT
    Coverlet --> CliT
    Coverlet --> AppT
    Headless --> AppT
    HeadlessX --> AppT
```

Each of those edges is one line in a `.csproj`; the line numbers are the ones
tabulated in §2.1–§2.8.
