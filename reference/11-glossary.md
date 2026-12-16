# Section 12 — Glossary

Terms as this codebase uses them. A term whose definition here differs from
general queueing literature is marked.

| Term | Meaning in this code | First citation |
|---|---|---|
| **α (alpha)** | Significance level for every chi-square verdict; default 0.05 | `src/OpdSimulator.App/Services/FitsService.cs:16` |
| **Admitted** | An arrival that passed the calendar window and the daily cap; results report it per session | `src/OpdSimulator.Core/Engine/SimulationResult.cs:84` |
| **AIC** | Akaike information criterion; the selector among chi-square-acceptable fits | `src/OpdSimulator.Data/Fitting/GeneralDistributionFitter.cs:93` |
| **Amber** | Stability band for 0.9 ≤ ρ < 1.0 | `src/OpdSimulator.Core/Engine/StabilityVerdict.cs:12` |
| **Backlog** | Queue + in-service patients at the close of a session's arrivals | `src/OpdSimulator.Core/Engine/SimulationResult.cs:116` |
| **Bypass (p_bypass)** | Share of patients routed past the skipped stage straight to the terminal stage | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:42` |
| **c** | Number of parallel servers at a stage | `src/OpdSimulator.Core/Stages/StageSpec.cs:89` |
| **Calendar run** | A run over open days and the arrival window, as opposed to a plain minute horizon | `src/OpdSimulator.Core/Engine/Engine.cs:227` |
| **Cap (daily cap)** | Maximum Screening-bound admissions per operating session | `src/OpdSimulator.Core/Engine/Engine.cs:1199-1204` |
| **Chi-square test** | Pearson goodness-of-fit with equal-probability bins | `src/OpdSimulator.Data/Fitting/ChiSquareTest.cs:33` |
| **Clinic day** | One operating session; the default run mode | `src/OpdSimulator.App/Models/RunMode.cs:11` |
| **Drain** | Minutes from a session's close of arrivals to its last service end, clamped at 0 | `src/OpdSimulator.Core/Engine/SimulationResult.cs:123` |
| **FEL** | Future Event List; the ordered pending-event set | `src/OpdSimulator.Core/Events/FEL.cs:14` |
| **Fit mode (Path A)** | Configuration where λ, μ and routing are fitted from an uploaded file | `src/OpdSimulator.App/Models/DataSourceMode.cs:8` |
| **Green** | Stability band for ρ < 0.9 | `src/OpdSimulator.Core/Engine/StabilityVerdict.cs:10` |
| **Horizon** | Arrival-generation window in minutes for a non-calendar run | `src/OpdSimulator.Core/Engine/EngineConfig.cs:55` |
| **λ (lambda)** | External arrival rate, patients per minute | `src/OpdSimulator.Core/Engine/EngineConfig.cs:46` |
| **μ (mu)** | Service rate per server, patients per minute | `src/OpdSimulator.Core/Engine/EngineConfig.cs:49` |
| **Manual mode (Path B)** | Configuration where λ, μ and routing are typed | `src/OpdSimulator.App/Models/DataSourceMode.cs:8` |
| **MLE** | Maximum-likelihood estimate; λ = 1/mean(within-session gap), and the fitting method for most families | `src/OpdSimulator.App/Services/DataAnalyzer.cs:82-83` |
| **Operating time** | First admitted arrival to last service end, summed per session | `src/OpdSimulator.Core/Engine/Engine.cs:460-464` |
| **ρ (rho)** | Traffic intensity λᵢ / (cᵢ μᵢ) | `src/OpdSimulator.Core/Stages/NetworkTopology.cs:422` |
| **Red** | Stability band for ρ ≥ 1.0 | `src/OpdSimulator.Core/Engine/StabilityVerdict.cs:15` |
| **Session** | One open day's arrival window | `src/OpdSimulator.Core/Calendar/ClinicSession.cs:31` |
| **Stage** | One service point in the serial chain | `src/OpdSimulator.Core/Stages/StageSpec.cs:23` |
| **Trace** | Human-readable event rows, filtered by level at render time | `src/OpdSimulator.Core/Trace/TraceLevel.cs:16` |
| **Utilisation** | Busy time ÷ operating time, per server and per stage | `src/OpdSimulator.Core/Servers/Server.cs:71` |
| **Window estimate** | λ = arrivals ÷ operating minutes, alternative to MLE | `src/OpdSimulator.App/Services/DataAnalyzer.cs:106-108` |
| **Within-session gap** | Inter-arrival gap that does not cross a session boundary | `src/OpdSimulator.App/Services/DataAnalyzer.cs:186-200` |

## 12.1 Terms that are *not* in the code

The following appear in queueing textbooks and in project planning, but no
type or field implements them. Including them in a description of this
program would overstate it:

- **Priority queue / triage class** — every queue is FIFO
  (`src/OpdSimulator.Core/Queues/Queue.cs:14`).
- **Reneging / abandonment** — a patient leaves only by service completion
  or routing exit (`src/OpdSimulator.Core/Engine/Engine.cs:761`).
- **Appointment schedule** — arrivals are a stochastic stream
  (`src/OpdSimulator.Core/Engine/Engine.cs:361`).
- **Token** — no type; the tab is gone
  (`src/OpdSimulator.App/Views/MainWindow.axaml:27-31`).
- **Shift** — one window per open day
  (`src/OpdSimulator.Core/Calendar/ClinicCalendar.cs:35-38`).
- **Cost / revenue** — no monetary field anywhere.

## 12.2 Notation used in this reference

| Notation | Meaning |
|---|---|
| `path:line` | A single line in a tracked file |
| `path:line-line` | An inclusive line range |
| `UNDERIVED` | A fact the allowed sources do not establish (§15) |
| Path A / Path B | Fit-from-data / enter-manually, from `DataSourceMode` |
