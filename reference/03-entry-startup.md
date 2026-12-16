# Section 4 — Entry Points and Startup

The repository has three `Main` methods: the Avalonia desktop application, the
headless CLI, and a standalone sample-data generator that is not part of the
solution. There is no `IHost`/`HostBuilder` anywhere; every process is a plain
`static Main` that constructs what it needs.

## 4.1 Process entry points

| Process | Method | File |
|---|---|---|
| Desktop GUI | `Program.Main(string[])` | `src/OpdSimulator.App/Program.cs:19` |
| Headless CLI | `Program.Main(string[])` | `src/OpdSimulator.Cli/Program.cs:48` |
| Sample generator | `Program.Main(string[])` | `scripts/sample-data-generator/Program.cs:21` |

`Program` in the App is `internal` (`src/OpdSimulator.App/Program.cs:12`); the CLI's
is `public` (`src/OpdSimulator.Cli/Program.cs:27`) specifically so tests can call
`Program.Run` in-process (the XML remark says so at
`src/OpdSimulator.Cli/Program.cs:23-24`).

## 4.2 GUI startup sequence

```mermaid
sequenceDiagram
    autonumber
    participant OS
    participant P as Program<br/>src/OpdSimulator.App/Program.cs:19
    participant L as Serilog
    participant AB as AppBuilder<br/>src/OpdSimulator.App/Program.cs:36
    participant A as App<br/>src/OpdSimulator.App/App.axaml.cs:21
    participant W as MainWindow<br/>src/OpdSimulator.App/Views/MainWindow.axaml.cs:15
    participant VM as MainViewModel<br/>src/OpdSimulator.App/ViewModels/MainViewModel.cs:95

    OS->>P: Main(args)
    P->>L: ConfigureLogging()<br/>src/OpdSimulator.App/Program.cs:47-66
    P->>AB: BuildAvaloniaApp()<br/>src/OpdSimulator.App/Program.cs:36-39
    AB->>A: Configure<App>().UsePlatformDetect()
    P->>AB: StartWithClassicDesktopLifetime(args)<br/>src/OpdSimulator.App/Program.cs:24
    AB->>A: static App() installs AppDomain +<br/>TaskScheduler handlers<br/>src/OpdSimulator.App/App.axaml.cs:23-49
    AB->>A: Initialize()<br/>src/OpdSimulator.App/App.axaml.cs:52
    A->>A: AvaloniaXamlLoader.Load(this)<br/>src/OpdSimulator.App/App.axaml.cs:54
    A->>A: PinSystemAccentToBrand()<br/>src/OpdSimulator.App/App.axaml.cs:56
    A->>A: Dispatcher.UnhandledException += ...<br/>src/OpdSimulator.App/App.axaml.cs:58-65
    AB->>A: OnFrameworkInitializationCompleted()<br/>src/OpdSimulator.App/App.axaml.cs:135
    A->>W: desktop.MainWindow = new MainWindow()<br/>src/OpdSimulator.App/App.axaml.cs:139
    W->>VM: XAML creates MainViewModel<br/>src/OpdSimulator.App/Views/MainWindow.axaml:17-19
    W->>VM: wire TabSelectionChanged and<br/>PickDataFileAsync<br/>src/OpdSimulator.App/Views/MainWindow.axaml.cs:21-25
    A-->>OS: desktop.Exit += log "Application exiting."<br/>src/OpdSimulator.App/App.axaml.cs:140
```

Two details in that sequence are easy to miss:

1. **The exception handlers are installed in a static constructor**
   (`src/OpdSimulator.App/App.axaml.cs:23`), so they exist before any instance
   method runs. The `Dispatcher` handler is installed separately in `Initialize`
   (`:58-65`) because `Dispatcher.UIThread` does not exist until Avalonia has
   initialised.
2. **Logging is configured before Avalonia starts**, and the log directory is
   `Path.Combine(Environment.CurrentDirectory, "logs")`
   (`src/OpdSimulator.App/Program.cs:49`). That makes the log location a function
   of the working directory, not of the executable's location.

### AppBuilder configuration

`BuildAvaloniaApp` is three calls (`src/OpdSimulator.App/Program.cs:36-39`):

```csharp
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .LogToTrace();
```

`UsePlatformDetect` is what pulls in the platform backends supplied by
`Avalonia.Desktop` (X11 on Linux, Win32 on Windows, native on macOS). The App
project itself names only `Avalonia`, `Avalonia.Desktop` and
`Avalonia.Themes.Fluent` (`src/OpdSimulator.App/OpdSimulator.App.csproj:18-20`);
the backends arrive transitively (see §3.6).

### Shutdown

The process flushes Serilog in a `finally` block around the whole desktop
lifetime (`src/OpdSimulator.App/Program.cs:26-29`), so an exception thrown out of
the UI loop still flushes buffered file records. `desktop.Exit` additionally logs
`"Application exiting."` (`src/OpdSimulator.App/App.axaml.cs:140`).

## 4.3 Window and theme construction

`MainWindow` is declared with a 1200×760 default, a 1100×700 minimum, centred,
and `WindowState="Maximized"` (`src/OpdSimulator.App/Views/MainWindow.axaml:8-15`).
The window sets its own `DataContext` to a new `MainViewModel`
(`src/OpdSimulator.App/Views/MainWindow.axaml:17-19`), so the view model is
constructed by XAML, not by `App`.

The shell is a two-row grid: a header border and a `TabControl`
(`src/OpdSimulator.App/Views/MainWindow.axaml:32-101`). The tab set in code is
**Simulation, Input, Help** (`:61`, `:86`, `:93`) — three tabs, with the Help tab
currently a `PlaceholderContent` card (`:96-97`). The Simulation tab is a
`380,6,*` grid with a `GridSplitter`, config on the left and results on the right
(`:62-82`).

Application-wide resources are three merged dictionaries — `src/OpdSimulator.App/Assets/Theme.axaml`,
`src/OpdSimulator.App/Assets/Motion.axaml`, `src/OpdSimulator.App/Assets/ChartTheme.axaml` — plus a `FluentTheme` and a single
`StyleInclude` (`src/OpdSimulator.App/App.axaml:5-28`). `RequestedThemeVariant`
is pinned to `Light` (`src/OpdSimulator.App/App.axaml:4`), and the global tooltip
delay is set to 500 ms (`src/OpdSimulator.App/App.axaml:11-13`).

`App.Initialize` then rewrites the Fluent accent palette so the UI does not
inherit the machine's accent colour: it resolves `ColorBrandGreen` from the
merged theme resources (`src/OpdSimulator.App/App.axaml.cs:101`) and assigns it
to both the Light and Dark `ColorPaletteResources.Accent`
(`src/OpdSimulator.App/App.axaml.cs:119-129`). If either lookup fails it logs a
warning and continues (`:103-112`), so a missing theme key degrades the palette
rather than crashing startup.

## 4.4 Global exception handling at startup

| Hook | Installed at | What it does |
|---|---|---|
| `AppDomain.CurrentDomain.UnhandledException` | `src/OpdSimulator.App/App.axaml.cs:27` | `CrashReporter.Report(..., "AppDomain")` |
| `TaskScheduler.UnobservedTaskException` | `src/OpdSimulator.App/App.axaml.cs:33` | If `CrashReporter.IsIgnorableWaylandQuirk`, logs Information and sets observed; otherwise reports and sets observed (`:39-47`) |
| `Dispatcher.UIThread.UnhandledException` | `src/OpdSimulator.App/App.axaml.cs:60` | Reports and sets `e.Handled = true` (`:62-63`) |

The Wayland branch is a deliberate exception to "always report": the comment
names the `com.canonical.AppMenu.Registrar` DBus error as benign
(`src/OpdSimulator.App/App.axaml.cs:35-38`). §10 covers the reporter itself.

## 4.5 CLI startup and dispatch

```mermaid
flowchart TD
    A["Main(args)<br/>src/OpdSimulator.Cli/Program.cs:48"] --> B["Log.Logger = CreateMainLogger()<br/>:50, :199-209"]
    B --> C["fileLogger = CreateFileOnlyLogger()<br/>:54, :211-220"]
    C --> D{"args.Length == 0?"}
    D -- yes --> E["stderr: GlobalUsage<br/>exit 2<br/>:82-86"]
    D -- no --> F["command = args[0]<br/>rest = args[1..]<br/>:88-89"]
    F --> G{"command switch<br/>:95-106"}
    G -->|simulate-params| H1["SimulateParamsCommand.Run"]
    G -->|verify| H2["VerifyCommand.Run"]
    G -->|fit| H3["FitCommand.Run"]
    G -->|simulate-data| H4["SimulateDataCommand.Run"]
    G -->|simulate-network| H5["SimulateNetworkCommand.Run"]
    G -->|trace| H6["TraceCommand.Run"]
    G -->|export| H7["ExportCommand.Run"]
    G -->|validate| H8["ValidateCommand.Run"]
    G -->|other| I["UnknownCommand<br/>stderr + usage<br/>exit 2<br/>:109-114"]
    H1 --> Z["return exit code<br/>:58"]
    H2 --> Z
    H3 --> Z
    H4 --> Z
    H5 --> Z
    H6 --> Z
    H7 --> Z
    H8 --> Z
    Z --> Y["finally: Log.CloseAndFlush()<br/>:65-68"]
```

Facts fixed by the entry method:

- Exit codes are `0` success, `1` refused/validation failed, `2` usage error
  (`src/OpdSimulator.Cli/Program.cs:19-20`; the individual returns are at `:85`,
  `:113`, and in each command).
- An unexpected exception escaping `Run` is logged Fatal and turned into exit
  code `3` (`src/OpdSimulator.Cli/Program.cs:60-64`). That code is not in the
  documented three-code contract; it exists for a defect.
- `Run` is public and takes `TextWriter` arguments plus an `ILogger`
  (`src/OpdSimulator.Cli/Program.cs:80`), which is the seam the CLI tests use.

### Two loggers, deliberately

`CreateMainLogger` writes Debug-and-above to `logs/app-.log`, Information-and-above
to the console, and Warning-and-above to `logs/errors-.log`
(`src/OpdSimulator.Cli/Program.cs:199-209`). `CreateFileOnlyLogger` is identical
minus the console sink (`:211-220`). Commands receive the file-only logger and
write refusal exceptions to it (for example
`src/OpdSimulator.Cli/Commands/SimulateParamsCommand.cs:49`), so a refusal prints
one clean line to stderr while its stack trace lands only in the file — the
comment at `src/OpdSimulator.Cli/Program.cs:52-54` states this as the intent.

The console sink is restricted to `Information` so that the `trace` verb's stdout
contains only trace lines; the CLI logs its own invocation at `Debug`, not
`Information` (`src/OpdSimulator.Cli/Program.cs:91-93`).

### The eight verbs

| Verb | Command class | File | Documented purpose (from its own usage string) |
|---|---|---|---|
| `simulate-params` | `SimulateParamsCommand` | `src/OpdSimulator.Cli/Commands/SimulateParamsCommand.cs:12` | single-stage M/M/c from λ, μ (`:14-20`) |
| `verify` | `VerifyCommand` | `src/OpdSimulator.Cli/Commands/VerifyCommand.cs:13` | load + validate, print every issue (`:15-18`) |
| `fit` | `FitCommand` | `src/OpdSimulator.Cli/Commands/FitCommand.cs:21` | fit + chi-square, writes JSON (`:23-32`) |
| `simulate-data` | `SimulateDataCommand` | `src/OpdSimulator.Cli/Commands/SimulateDataCommand.cs:41` | simulate from fitted rates (`:43-52`) |
| `simulate-network` | `SimulateNetworkCommand` | `src/OpdSimulator.Cli/Commands/SimulateNetworkCommand.cs:33` | parameter-driven multi-stage run (`:35-48`) |
| `trace` | `TraceCommand` | `src/OpdSimulator.Cli/Commands/TraceCommand.cs:32` | deterministic event trace (`:34-45`) |
| `export` | `ExportCommand` | `src/OpdSimulator.Cli/Commands/ExportCommand.cs:12` | clean analysis-ready CSV (`:14-17`) |
| `validate` | `ValidateCommand` | `src/OpdSimulator.Cli/Commands/ValidateCommand.cs:36` | analytical M/M/c validation (`:41-53`) |

The dispatcher also accepts `validate`, which is absent from the `GlobalUsage`
text (`src/OpdSimulator.Cli/Program.cs:29-41`) — the usage string lists seven,
the switch handles eight. That is a documentation drift inside the code, not an
inference.

## 4.6 Standalone sample generator

`scripts/sample-data-generator/Program.cs` is a top-level-statement-free console
program with an explicit `internal static class Program`
(`scripts/sample-data-generator/Program.cs:19`). It requires the repository root
as its only argument and throws if it is missing (`:23-25`). It writes three
files (`:30-42`):

| Output | Purpose in code |
|---|---|
| `samples/sample_patients.xlsx` | Excel times also readable as day fractions (`:29-32`) |
| `samples/sample_patients.csv` | "plain text twin for terminal workflows" (`:34-36`) |
| `tests/OpdSimulator.Data.Tests/Fixtures/dirty_missing.xlsx` | the dirty fixture the validator must reject (`:38-42`) |

Its own remarks fix the generating distributions: Exp(λ = 0.5/min) inter-arrivals,
Exp(μ = 0.666…/min) service, seeded `System.Random(42)`, arrivals from 08:15, and
every row exiting at Screening so `p_exit = 1.0`
(`scripts/sample-data-generator/Program.cs:9-17`). The project is not in
`OpdSimulator.sln` and says so in a comment
(`scripts/sample-data-generator/sample-data-generator.csproj:3-4`).

## 4.7 Startup state

The App's documented contract in code is that a launch is empty. Two concrete
facts support that:

- `ResultsPanelViewModel` starts with a `Welcome` view model and no result
  (`src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs:189`), and the reset
  path returns to it (`:336`).
- The only persisted state is `WidgetPreferences`, which stores widget visibility
  and collapsed sections and nothing else (`src/OpdSimulator.App/Services/WidgetPreferences.cs:5-9`);
  configuration, data files and results are explicitly not persisted (the same doc block, `:8-9`).

`MainViewModel` constructs `Config`, `Results`, `InputAnalysis`, `InputTab` and
the two validation view models in field initialisers and its constructor
(`src/OpdSimulator.App/ViewModels/MainViewModel.cs:24-41`, `:97`). No file is
read at construction except the preferences file that `Results` is handed
(`:27`).
