# Full User Manual — OPD Clinic Queue Simulator

**Version:** 1.1 · **Date:** 2026-11-18 · **Phase 9P + 9Q**
**Audience:** anyone using the simulator — students, clinic staff, evaluators.

> This is the complete step-by-step guide: every workflow, every control, and
> what each control does. The compact reference is
> [`docs/USER_MANUAL.md`](USER_MANUAL.md); the theory is in
> `docs/CONTEXT.md`; build/launch instructions are in `docs/DEV_LAUNCH.md`.

---

## 1. What the simulator does

It is a **discrete-event simulation** of a hospital outpatient (OPD) clinic
queue. Patients arrive over time, wait in queues, are served at up to five
sequential stages, and leave. The simulator replays that process thousands of
times faster than real time and reports the measures a clinic manager cares
about: average waiting time, queue lengths, server utilisation, and how long
the day runs.

Two ways to configure it — **both are first-class**:

| Path | What you provide | What the simulator does |
|------|------------------|-------------------------|
| **A · Fit from data** | A CSV or XLSX file of real patient records | Fits distributions to your data (λ, per-stage μ, p_exit), tests each fit with chi-square, then simulates |
| **B · Enter manually** | Nothing but numbers you type | Simulates directly from the λ, μ, families and server counts you enter |

You can mix them: load a file and then override individual numbers in the
Parameters section. The engine always runs in **minutes**; a separate dropdown
changes only the **unit the fits are reported in**.

---

## 2. Starting and stopping

### Graphical app

```bash
dotnet run --project src/OpdSimulator.App -c Release
```

Wait a few seconds; the window opens maximised. Close it with the window's ✕,
or `Alt+F4`. Logs are written to `logs/` next to the repository.

### Command line (no GUI)

```bash
dotnet run --project src/OpdSimulator.Cli -- <command>
```

Every CLI workflow — verify a file, fit distributions, simulate from data or
parameters, print a line-by-line trace, validate against M/M/c theory — is
documented with exact commands in `docs/DEV_LAUNCH.md` §7 and
`docs/USER_MANUAL.md` §3.

---

## 3. The window at a glance

```
+--------------------------------------------------------------+
| 🏥  OPD Clinic Queue Simulator — Simulation & Modelling      |
+--------------------------------------------------------------+
| [ Simulation ] [ Input ] [ Theory ] [ Help ]                 |
+------------------+-------------------------------------------+
|  Configuration   |  Results                                   |
|  (left, ~380px)  |  (right, fills the window)                 |
|                  |                                           |
|  Data source     |  Run header                                |
|  2 Model         |  Performance Measures                      |
|  3 Parameters    |  Per-stage metrics                         |
|  4 Stages        |  Charts (utilisation, queue, waits)        |
|  5 Horizon       |  Chi-square · verification · validation    |
|  6 Advanced      |  Event trace table                        |
|  [Start ▶]       |                                           |
+------------------+-------------------------------------------+
|  ← drag the splitter to widen either side                    |
+--------------------------------------------------------------+
```

- **Tabs** — switch with a click, or `Ctrl+Tab`-style tab navigation (Tab
  reaches the tab headers first, then the active tab's content).
- **Splitter** — drag the bar between Configuration and Results.
- **First launch** shows the **welcome card** in the results panel and every
  field at its default. Nothing from a previous session is restored.

---

## 4. Complete walkthroughs

### Workflow A — your first simulation in ten steps (no data file)

1. Launch the app (§2). The **Simulation** tab is already selected.
2. At the top, set **Data source** → **Enter parameters manually**.
3. In **2 · Model**, leave **Inter-arrival distribution** = `Exponential`.
4. In **3 · Parameters**, type **Manual λ (per minute)**, e.g. `0.5`
   (one patient every two minutes on average).
5. In **4 · Stages**, each row shows **Service rate μ**: type a positive
   number per stage, e.g. `0.8`, `0.6`, `0.4`.
6. If you have two or more stages, type **p_exit override**, e.g. `0.4`
   (the share of patients who leave after Screening).
7. Check the **Utilisation ρ per stage** line: every ρ must be **below 1**.
   If it reads 1.0 or more, raise μ or add servers — the simulator refuses
   unstable queues on purpose.
8. In **5 · Horizon**, leave **Single day** (one 165-minute clinic session).
9. Optional, **6 · Advanced**: type a **Random seed** (e.g. `42`) so the same
   configuration always reproduces the same run.
10. Click **Start Calculation**. The run executes on a background thread — the
    window never freezes — and the results panel fills in.

### Workflow B — simulate from your own data file

1. Click the **Input** tab.
2. Click **Upload Data** and choose your `.csv` or `.xlsx` (format in §7.1 of
   the compact manual; a sample lives at `samples/sample_3stage_clinic.csv`).
3. Read the **data preview**: every row the file loaded, with invalid rows
   outlined in red and the reason in a tooltip. A red banner names the
   problems; hover it for details.
4. Read the **Arrival rate (λ)** card. It shows **two estimates** —
   **MLE** (1 ÷ mean gap while patients were arriving) and **Window**
   (arrivals ÷ the whole operating window). Pick one under **Use for this
   run**. If they differ a lot, the note explains which is higher and why.
5. Below, the **Distribution fit** cards show a histogram and the fitted
   curve for the inter-arrival times and each stage's service times, each with
   its chi-square verdict (χ², df, p, Reject / Fail to reject).
6. Return to the **Simulation** tab. Set **Data source** → **Fit from an
   uploaded data file** (it is the default). The status strip names the file.
7. Check **4 · Stages** matches your file's stages (the strip warns you if the
   counts differ, with a link back to the Input tab).
8. Optional: override any fitted number in **3 · Parameters** — a blank field
   falls back to the fitted value; a typed value wins.
9. Click **Start Calculation**. Read the results (§6 below).

### Workflow C — simulate several clinic days

1. Configure either path (A or B) as above.
2. In **5 · Horizon**, choose **Multi-day**.
3. Type **Operating days**, e.g. `5`. Closed days (Friday and Sunday by
   default) are skipped and do not count.
4. Optionally pick **Start day** (Monday…Saturday) — it decides which days
   the clinic week covers.
5. Optionally set **Maximum patients admitted per session** (default 85) to
   cap how many patients enter screening per session.
6. **Start Calculation**. The results header names every session the run
   covered, and the queue-length chart can show one session at a time.

### Workflow D — line-by-line diagnostic trace

1. Configure a run as usual.
2. In **5 · Horizon**, choose **Diagnostic trace**.
3. Pick a **Duration** (default 1 hour) or **Custom duration (minutes)**.
4. In **6 · Advanced**, set **Trace level** — `Minimal`, `Standard`,
   `Detailed` (every event and calculation) or `Debug`.
5. **Start Calculation**. The event trace table in the results panel lists
   every simulation event: arrival, service start/end, exit — with clock time,
   patient, stage, server, queue length and detail. This is the mode to use
   when you want to prove the engine does what a DES should.

### Workflow E — read a fit in another unit

1. Load a data file (Workflow B, steps 1–2).
2. On the **Simulation** tab, in **3 · Parameters**, set **Time unit** →
   `Hours` (or `Seconds`, `Days`, `Sessions`).
3. Switch to the **Input** tab: the histogram bins, fitted parameters, card
   titles and λ readout all move to the chosen unit; the chi-square verdict
   stays identical (a unit is a rescale, not a different sample). The same
   selector also governs λ and every μ you type.
4. The engine's outputs — waits, queues, backlog, the trace clock — remain in
   minutes regardless. The choice is never saved into a preset or a session.

### Workflow F — compare server counts (analytical check)

1. Run a simulation (any workflow).
2. In the results panel, find **Analytical validation (M/M/c, M/G/c, G/G/c)**.
3. Read the verdict: it names which model's assumptions your configuration
   satisfies and prints the theoretical figures beside the simulated ones.
4. Click **Run steady-state validation (100,000 min)** for a long-run
   comparison without replacing the clinic-day results on screen.
5. Click **View Calculations** in the run header to open the receipt: every
   number the run used and where it came from (fitted, manual or default).

### Workflow G — run without the GUI

See `docs/DEV_LAUNCH.md` §7 for the exact commands (`verify`, `fit`,
`simulate-data`, `simulate-network`, `simulate-params`, `trace`, `validate`).
The CLI takes the same parameters the GUI does, plus `--fit-unit` on `fit` and
`simulate-data`. The headless `validate` command accepts `--replications N`
(default 1) to run N independent seeds (`seed..seed+N-1`) and, for N ≥ 2,
report mean Wq and Lq with a two-sided 95% Student-t confidence interval; see
`docs/USER_MANUAL.md` "The validation report file".

---

## 5. Control-by-control reference — Simulation tab

Everything on the left is grouped in collapsible sections. Click a header to
fold or unfold it; **Expand all** / **Collapse all** (above section 1) do the
whole panel. Every field's **? icon** links to its section of this manual.

### Top — Presets

| Control | What it controls |
|---------|------------------|
| **Preset** dropdown | Loads a saved configuration; starts at **(none)** on every launch (no auto-restore). Saving stores every configuration field, the data-file path, visible results widgets and collapsed sections. |
| **Save preset…** | Prompts for a name and writes `<ApplicationData>/OpdSimulator/presets/<name>.json`; an existing name asks before overwriting. |
| **Manage presets…** | Opens a dialog to **Load**, **Rename**, **Duplicate**, **Delete**, **Export** or **Import** presets. **Ctrl+O** opens it from anywhere. |
| Preset status line | Reports the loaded/saved name, or an inline error. A missing data file clears the file field and shows *"The file referenced by this preset was not found. Please reselect it."* — the rest of the configuration still loads. |

### Top — Data source

| Control | What it controls |
|---------|------------------|
| **Data source** dropdown | Which of the two paths (§1) is active: **Fit from an uploaded data file** (default) or **Enter parameters manually**. The choice decides which fields below are editable and what Start requires. |
| Data status strip | **Shown only on the Fit-from-data path**: names the loaded file with **Manage input →** jumping to the Input tab, and warns when the configured stages differ from the file's. On **Enter manually** it is removed from the visible set — there is no file to manage; the Input tab remains a top-level tab. Field captions and unit badges follow the **Time unit** selector (§3). |

### 2 · Model

| Control | What it controls |
|---------|------------------|
| **Inter-arrival distribution** | The family the engine samples inter-arrival times from. `Exponential`/`Poisson` = the classic Poisson process; `Gamma`, `Lognormal`, `Normal`, `Uniform`, `Deterministic` give a genuine G/G process. Changing it refits the Input-tab cards. |
| **Arrival spread** | The chosen family's spread parameter (σ, k, w). Only appears for families that have one; the arrival **mean is λ**, never typed here. |
| **Significance level (α)** | The cut-off for every chi-square test (default 0.05): p below α rejects the fit. |

### 3 · Parameters (optional overrides)

Blank fields fall back to fitted values; typed values win.

| Control | What it controls |
|---------|------------------|
| **Parameter mode** radios | How λ/μ are typed: **Rate-wise** (events per minute) or **Mean-wise** (minutes per event). |
| **Time unit** | The **one** unit for λ, both μ entries and the service spread: `minutes` (default), `seconds`, `hours`, `days` (1,440 min) or `sessions` (165 min). The Input tab fits and reports in this same unit, and Results-panel rates (throughput, per-stage λ and μ) are displayed and captioned in it; the engine stays per minute. Gamma `k` is unitless and the arrival spread stays in minutes. |
| **Manual λ** | Overrides the fitted arrival rate. Its caption and badge name the selected **Time unit** and rate/mean shape. |
| **Manual μ per stage** | Comma-list fallback for a stage with no fitted rate. Hidden in manual mode (rows own their μ there). An explicit per-stage edit still outranks it. |
| **Utilisation ρ per stage** | Read-only ρ from the **same `NetworkTopology` as the run**, using routed inflow and the same μ resolver; p_exit/p_bypass edits update it immediately. `—` means the form cannot yet produce a number, not zero. |
| **p_exit override** | Probability a patient leaves after Screening (0 ≤ p < 1). Hidden with **p_bypass** below two stages, and unable to block Start while hidden. |
| **p_bypass override** | Probability an arrival skips Screening and goes straight to the Doctor. Shown only when the network has at least two stages — one stage has nowhere to route to. |

### 4 · Stages

| Control | What it controls |
|---------|------------------|
| **Default service family** + **Apply to all stages** | The service family stamped onto **new** rows; the button writes it onto every existing row. Arrivals are engine-wide and fixed by **2 · Model** (D-229). |
| **Number of stages** | 1–5 sequential stages (default 3: Reception → Screening → Doctor). |
| Per-row **Model** | Kendall shortcut, e.g. `M/M/2` sets exponential service with the **Model-section** arrival family (shown as the row's first letter) and 2 servers. `G/G/c` asks the fitter to supply the family from data and stays available on every row. Changing the Model-section arrival family re-bases every row's first letter. |
| Per-row **Inflow λᵢ / ρᵢ** | Read-only line showing that stage's routed inflow and utilisation from the run's own topology — it is **not** λ₀ on every row. |
| Per-row **Advanced** toggle | Reveals the per-stage **Service distribution** dropdown. There is no per-stage arrival dropdown: one arrival process serves the whole run. |
| Per-row spread fields (σ, k, w) | The chosen family's spread; μ stays the only location parameter. |
| Per-row **Servers** | Parallel servers at that stage (≥ 1). |
| Per-row **Service rate μ** | Always visible when enabled. Blank shows the fitted value as placeholder ("use the data"); typing while a fit is visible overrides it. The row label states the source: from data, typed by you, or none. |

### 5 · Horizon

| Control | What it controls |
|---------|------------------|
| Run mode radios | **Single day** (one 165-min session), **Multi-day**, or **Diagnostic trace** (Workflow D). |
| **Operating days** / **Start day** | Multi-day length and the first clinic day. Closed days don't count. |
| **Maximum patients admitted per session** | Daily cap on screening admissions (blank = unlimited). |
| **Duration** / **Custom duration** | The diagnostic trace's arrival window. |

### 6 · Advanced

| Control | What it controls |
|---------|------------------|
| **Random seed** | Fixed seed for reproducible runs; same seed + same configuration = identical run. |
| **Trace level** | How much per-event detail a diagnostic run records. |

### Footer

| Control | What it controls |
|---------|------------------|
| **Start Calculation** | Runs the simulation. It is a **completeness gate**: only visible, in-use fields can block it; hidden or mode-irrelevant fields cannot. An invalid p_bypass is named, and the banner always ends with the section and the fields marked in red (silent until your first click or keystroke in the panel). |
| **Clear All** | Resets every field to the fresh-launch state, after a confirmation dialog. An **Undo** toast then lets you restore the previous configuration, uploaded file and results for the current session (one-shot). |

---

## 6. Control-by-control reference — results panel (right side)

The panel scrolls as **one sequence** from the run header down to the event
trace.

| Widget | What it shows |
|--------|---------------|
| Run header | The configuration that ran and a **View Calculations** button opening the full receipt. |
| **Performance Measures** | System totals (patients served, average wait, average queue length) plus a stability verdict and the bottleneck stage. |
| Per-stage metrics | Per stage: arrivals, served, average wait, average queue length, utilisation ρ, busy time. |
| **Per-server utilisation** | One bar per server; amber when a server deviates from its stage average. |
| **Queue length over time** | The run's queue lengths. With a multi-day run, the **Operating session** dropdown shows one session on a minutes-from-open axis that extends past 165 while its queue drains (dashed `arrivals close` marker at 165); **All sessions** removes closed nights/days and shows one labelled slot per open session — the gaps are display spacing, not elapsed time. |
| **Waiting time distribution** | Histogram of patient waits for a chosen **stage**: one `0` bar for no-wait patients, fixed-width ranges from a round-width ladder, and a `> N` overflow bar when a few waits are extreme. Named axes, patient counts with integer ticks, and a caption that reports the zero count, longest wait and bin width. The optional log Y axis hides empty bins and says so in its name and caption. If a run was stopped early, the caption also reports patients still waiting at the end; a normal run drains fully and shows no such note. See `USER_MANUAL.md` §6.6. |
| Chi-square results | Input-side goodness-of-fit verdicts for the fitted distributions. |
| **Simulation verification** | Output-side chi-square: confirms the engine generates values matching the configured distributions. |
| **Analytical validation** | Workflow F. Compares the run with M/M/c, M/G/c or G/G/c theory. |
| **Event trace** (table) | Every event of a diagnostic-trace run; virtualised, selectable, copyable. |
| **Customise results** | Toggles which result widgets are visible (the event trace is always shown). |

---

## 7. Control-by-control reference — Input tab

| Control | What it controls |
|---------|------------------|
| **Upload Data** | Opens the OS file picker for a CSV/XLSX patient file (Workflow B). |
| **Clear File** | Unloads the file and clears preview and fit cards. |
| Status text | File name, row count, or the load failure summary. |
| **Data preview** | Read-only, sortable table of the loaded rows; invalid rows are outlined red with the reason in a tooltip. First sheet only. |
| **Servers** (per stage, when the file records them) | How many servers worked each stage; **Use for simulation →** copies them into the Stages configuration once. Historical utilisation is shown beside with its division; optional `{stage}_server` columns add per-server busy minutes/util, blank-cell warnings and a >15 pp imbalance warning, while absent columns fall back to stage-level only. |
| **Arrival rate (λ)** card | Both λ estimates; the radio picks which drives the run. |
| **Distribution fit** cards | Histogram + fitted curve + chi-square verdict per series (inter-arrival, each stage's service). Reported in the same unit as the Simulation tab's **Time unit** selector (Workflow E). |

---

## 7a. Control-by-control reference — Theory tab

The **Theory** tab is a single-server textbook answer key. It needs no data
file and shares no state with the run configuration: it answers a question you
type, it does not report a clinic simulation. Layout matches the Simulation
tab — question on the left, answer on the right.

| Control | What it controls |
|---------|------------------|
| **Model** | Exactly three choices: **M/M/1** (exact Erlang-C), **M/G/1** (exact Pollaczek–Khinchine) and **G/G/1** (a two-moment approximation). |
| **Parameter entry** | `Rate-wise` types λ and μ; `Mean-wise` types 1/λ and 1/μ. Switching mode rewrites the displayed numbers so the same physical rate is preserved. The worked solution keeps one set of textbook rate formulas: in mean-wise mode it shows the reciprocal of what you typed before evaluating it (e.g. `ρ = (1 / 2) / (1 / 1.25) = 0.5 / 0.8 = 0.625`), so every number on the right can be traced back to the fields on the left. |
| **Time unit** | One unit for every number on this tab. Switching it also rewrites the numbers, so a rate does not silently change by 60. |
| **Arrival rate λ / Mean inter-arrival time 1/λ** | Rate-wise: mean arrivals per unit, unit `/ time`. Mean-wise: the field is labelled **Mean inter-arrival time 1/λ**, takes the mean gap between arrivals, and shows unit `time`. Required for all three models. |
| **Service rate μ / Mean service time 1/μ** | Rate-wise: mean completions per unit for the one server, unit `/ time`. Mean-wise: the field is labelled **Mean service time 1/μ**, takes the mean service duration, and shows unit `time`. Required for all three models. |
| **Enter spread as** | `CV`, `Variance`, `Second moment`, `Standard deviation (σ)` or `Squared CV (C²)` — five equivalent ways to state a spread; all give the same answer. Use σ for a textbook standard deviation and C² for the squared CV that appears in the formulas. |
| **Inter-arrival spread** | G/G/1 only. M/M/1 and M/G/1 assume Poisson arrivals (Ca² = 1), so the field is hidden. |
| **Service-time spread** | M/G/1 and G/G/1. M/M/1 assumes exponential service (Cs² = 1), so the field is hidden. |
| **Amber spread hint** | Appears when the entered spread is exponential (Cs² = 1, or Ca² = Cs² = 1 for G/G/1) and explains why the models give the same answer. Not an error. |
| **Worked substitutions** | Right-side table: serial, abbreviation, full metric name, formula, your substitution and the value — the answer to copy into coursework. Each arithmetic step is on its own line. The `Wait/h` row is `60 × Lq`, the **aggregate customer wait per hour** across all customers (not one customer's Wq), so it can exceed 60. |
| **Formula sheet — <model>** | Expandable closed form (one formula per line), symbol list and stability condition; starts collapsed. |
| **⚠ Approximation notice** | G/G/1 only: the Allen–Cunneen / Kingman formula is exact when Ca² = 1 and **not exact generally**. P(wait) is omitted there because arrivals are not Poisson. |

A steady-state answer is refused when a field is invalid or ρ ≥ 1; the reason
appears in the right-side error banner. Numeric fields validate on blur, not on
every keystroke: typing never raises a new error mid-edit, but an **existing**
red field clears its border and message immediately once the value is valid
again. All arithmetic is the Core code shared with the Simulation tab's
steady-state widget, so the Theory tab cannot disagree with it.

---

## 8. Help tab

The **Help** tab renders `docs/USER_MANUAL.md` from a copy embedded in the app,
so it works offline. The left column lists the manual's sections; the right
column shows the selected section.

- Type in the **search box** to filter the section list by title or body text.
  Matches in the body are highlighted.
- Press **F1** from any tab to open Help and put the cursor in the search box.
- Press **Escape** to return to the tab you were on before.
- Click the **?** icon beside a configuration field to open the section that
  explains that field.

This full manual (`docs/USER_MANUAL_FULL.md`) is not embedded; it is the
long-form companion for readers working from the repository.

---

## 9. Keyboard map

| Key | Action |
|-----|--------|
| `Tab` / `Shift+Tab` | Move forward/backward through every control, in visual order. |
| `Enter` / `Space` | Activate the focused button; `Enter` also commits a dropdown choice. |
| Arrow keys | Move the highlight inside an open dropdown; move between radio buttons. |
| `Escape` | Close a dropdown, dialog or popup without changing anything; in Help, return to the previous tab. |
| `F1` | Open the Help tab and focus the guide's search box. |
| `Ctrl+O` | Open the Manage presets dialog. |
| `Alt+F4` | Close the app. |

Every field has a visible label, a placeholder showing the expected format, a
hover tooltip, and — on numeric fields — its unit.

---

## 10. Where files are written

| Path | Contents |
|------|----------|
| `logs/app-*.log` | Full application log (every session). |
| `logs/errors-*.log` | Error and fatal events only. |
| `logs/crash-*.log` | Unhandled exceptions, with full stack trace. |
| `logs/fit-*.json` | Machine-readable copy of each distribution fit. |
| `logs/validation-report-*.txt` / `validation_report.txt` | Analytical validation output. |
| `logs/screenshots/` | Frames captured as evidence during testing. |
| `<ApplicationData>/OpdSimulator/presets/*.json` | Saved presets (`~/.config/OpdSimulator/presets` on Linux, `%APPDATA%\OpdSimulator\presets` on Windows). |
| `<ApplicationData>/OpdSimulator/ui.json` | Persisted result-widget visibility preferences. |

---

## 11. Troubleshooting quick table

Full message-by-message table: `docs/USER_MANUAL.md` §9.

| Symptom | First check |
|---------|-------------|
| Start stays disabled | The banner above the footer names the missing input; fill it or switch Data source. |
| Red banner on a row | Hover the field: the message states the cause and the expected value. |
| ρ ≥ 1 refused | Lower λ, raise μ, or add servers (Simulation tab · **3 · Parameters**). |
| File will not load | The banner names the first problem row; check the preview's red rows. |
| Charts show "Fit unavailable" | The series had too few usable values for that family. |

---

## 12. Glossary

- **λ (lambda)** — arrival rate, patients per minute.
- **μ (mu)** — service rate, patients per minute (1/μ = mean service time).
- **ρ (rho)** — utilisation, λ / (c·μ); below 1 means the queue is stable.
- **p_exit** — share of screened patients leaving after Screening.
- **p_bypass** — share of arrivals going straight to the Doctor.
- **M/M/c, G/G/c** — Kendall notation: arrival family / service family / servers.
- **χ² (chi-square)** — goodness-of-fit statistic; p ≥ α means the fit is accepted.
- **Session** — one clinic day of 165 operating minutes (08:15–11:00).

## The run follows your data

A usable upload is fitted once in the background: the winning arrival and
per-stage service families become the run's defaults, and each field says what
the load decided (family, AIC, chi-square p-value). Changing a family, typing a
μ or entering p_exit/p_bypass keeps your value and shows a warning naming the
data winner and the consequence; **Use the data fit** restores the winner. The
effective routing probabilities are disclosed even when the Parameters section
is off. A stage with too few samples keeps its old family. Stage **names** follow
the file in place; the stage **count** still requires an explicit **Sync stages
to data**. The compact manual (embedded in the app's Help tab), §7.8, is the
canonical description of these controls and their units.

