# OPD Clinic Queue Simulator

A discrete-event simulation of patient flow through an Outpatient Department
(Reception → Screening → Doctor), with data-driven distribution fitting,
chi-square goodness-of-fit, and an Avalonia desktop UI. Configure one to three connected stages, FIFO or priority-based scheduling, inspect actual run calculations, and export an A4 PDF report.

## Quick Start

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Full
Linux/Windows setup, sample-data walkthroughs and troubleshooting live in
[`docs/DEV_LAUNCH.md`](docs/DEV_LAUNCH.md).

```bash
git clone https://github.com/KHassanTaha/OPD_Simulator_UBIT.git opd-simulator
cd opd-simulator
dotnet restore OpdSimulator.sln
dotnet run --project src/OpdSimulator.App
```

No git? On GitHub use **Code → Download ZIP** or the
[Releases](https://github.com/KHassanTaha/OPD_Simulator_UBIT/releases) page,
unpack the archive, and run the same `dotnet restore` and `dotnet run` commands
from the folder.

- Sample data to load in the app: `samples/sample_priority_clinic.csv` (or
  `samples/sample_patients.csv`).
- Run the test suite: `dotnet test OpdSimulator.sln`

## Running a simulation

Open **Simulation** and choose manual entry or load a sample file in **Input**.
The Poisson cumulative probability cutoff sets the patient count. The simulation
ends after the final departure. Each run displays its seed. Select **Use a fixed
seed** to repeat a run with the same settings.

For a worked example and help with Theory and PDF export, see the
[user guide](docs/USER_MANUAL.md) or press F1 in the app.

## Standalone desktop builds

From the repository root, use the .NET 8 SDK to publish either x64 target.

~~~sh
dotnet publish src/OpdSimulator.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o Publish/win-x64
dotnet publish src/OpdSimulator.App -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o Publish/linux-x64
~~~

On Windows open **OpdSimulator.App.exe**. On a Linux desktop, open the
linux-x64 folder in a terminal and run:

~~~sh
chmod +x OpdSimulator.App
./OpdSimulator.App
~~~

## Tech Stack

- C# on .NET 8 (LTS)
- Avalonia UI (MVVM)
- MathNet.Numerics
- ClosedXML + CsvHelper