# User Manual — OPD Clinic Queue Simulator

**Version:** 1.2
**Audience:** Clinic staff, students and evaluators

> This manual is also available inside the application on the **Help** tab
> (press **F1** anywhere to open it).

---

## Quick start • Run your first simulation

1. Open **Input**. Choose **Download Sample CSV** to see the required columns, or upload your own CSV or Excel file.
2. Read the historical summary. Check highlighted rows and scroll sideways to inspect later columns. Click a heading to sort. Click twice more to restore file order.
3. Open the worked calculations. Choose **MLE** for the rate based on gaps between arrivals, or **Window** for all arrivals over the observed operating time. Check the distribution charts before accepting a fit.
4. Go to **Simulation**. In **Data**, use the uploaded file. Without a file, choose manual entry and supply your own rates.
5. In **Model**, check the time unit and set the server count at each stage. Use FIFO for arrival order. If a stage shows ρ ≥ 1, check the rates and capacity before starting.
6. In **Run**, choose the duration and admission limit. Set a seed in Advanced to repeat the experiment. Select **Start Calculation**.
7. Read the model and queue rule under **Run complete**. Check average wait (Wq), queue length (Lq) and time in the system (W). Open the patient or server Gantt chart to investigate a delay.
8. Use **View Calculations** to explain the results. Choose **Export PDF Report** before changing an input, since edits clear the previous run.

## Quick start • Understand your numbers

- **Input** describes recorded visits. Mean wait and service use complete, chronological visits with a matching departure stage. Blank stages are skipped. The sample count tells you how many visits qualified.
- **Distribution fit** compares data with a model. A small p-value below your significance level rejects the fit. A high p-value does not prove the model.
- **Theory** solves a separate single-server example. Select a model and unit, enter rates or mean times, then leave the field to update the worked answer. General models may also require variability.
- **Analytical Validation** runs a separate long experiment. Read the comparison or the reason it cannot run below its button.

### Try it without a file

For a file-based run, follow Quick start. To practise without a file, try this example.

1. Select manual entry. Choose minutes, rates and exponential arrivals. Set λ to 0.5 patients per minute.
2. Choose three stages with exponential service. Set Reception to one server at 0.8, Screening to two at 0.6 and Doctor to three at 0.4. Rates are per server per minute.
3. Use FIFO. Set Screening exit probability to 0.4 and bypass to zero.
4. Choose a single day. For repeatable results enable Advanced and enter seed 42. For multiple days select the multi-day option and enter the number of days.
5. Start the calculation. Compare the stage waits. Change only the Reception server count and rerun to compare the two staffing plans.

---

## 1. What This Program Does

The simulator predicts how patients move through an OPD clinic:

- **Reception** → patients arrive and are registered.
- **Screening** → two tables screen patients.
- **Doctor consultation** → three doctors see referred patients.

It uses real historical data (from an Excel file) to estimate arrival and
service patterns, then runs many simulated days to show:

- How long patients wait at each stage.
- How busy each server is.
- Whether the system is stable (queues do not grow forever).
- How well the fitted distributions match the data.
- Whether the run agrees with standard queueing-theory formulas.

---

## 2. Before You Start

- You need a computer running Windows or Linux.
- A sample data file is included at `samples/sample_patients.xlsx` (and
  `samples/sample_patients.csv`), plus three-stage examples such as
  `samples/sample_3stage_variable.csv`.
- You do **not** need to install anything else if the app has been packaged
  for you.

---

## 3. Starting the Program

### If you have the packaged app
- Windows: double-click `OpdSimulator.App.exe`.
- Linux: run `./OpdSimulator.App` from the app folder.

### If you are running from source
From the repository root, restore and build the solution, then launch the app with
`dotnet run --project src/OpdSimulator.App`.

### Running from source with the graphical interface

```bash
dotnet run --project src/OpdSimulator.App
```

This launches the desktop app. See §5 for the step-by-step
workflow and press **F1** inside the app for an in-program copy of this guide.

### Running without a GUI (headless)

The command-line tool supports the same experiments for scripting and
validation:

```bash
dotnet run --project src/OpdSimulator.Cli -- simulate-params --lambda 3 --mu 4 --servers 1 --horizon 10000 --seed 42
```

This simulates a single queue with one server where patients arrive at a rate
of 3 per minute (λ) and the server works at 4 per minute (μ). The screen shows:

- **Patients served** — how many patients finished service.
- **Average wait (min)** — how long patients queued on average.
- **Average queue length** — patients waiting at a typical moment.
- **Stage / Server utilisation** — fraction of time each server was busy (0–100%).
- **Throughput** — patients served per minute.
- **ρ = λ/(c·μ)** — traffic intensity; **must be below 1**.

**If ρ is 1 or more** the system cannot cope and the program refuses to run —
for example `--lambda 5 --mu 4` prints a single `Refusing to run: …` line (with
`ρ = 1.25`) and stops. This is an intentional refusal, not an error — no error
dialog or stack trace appears; the full detail is only written to
`logs/errors-YYYYMMDD.log`. Lower the arrival rate, raise the service rate, or
add servers (`--servers 2`).

Every run also writes a full event-by-event trace to `logs/app-YYYYMMDD.log` —
useful if you want to see exactly what happened.

---

## 4. The Main Screen

The window has a header and five tabs — **Simulation | Input | Theory | Help | About**.
Select **About** below Help to see the course, instructor and project team.

Use the three-line button beside the clinic logo to switch between labelled navigation and a narrow icon rail. Hover over an icon for its name. The **Input** button in the header opens file tools. Upload and clear actions stay at the top, with the preview and recording settings on the left and distribution fits on the right. In **Help**, choose a topic to start at the top of its reading pane.

In **Simulation**, use **1 · Data**, **2 · Model**, and **3 · Run** to move between setup steps. As you edit rates or staffing, each stage’s load bar fills toward capacity. If a stage reaches ρ ≥ 1, Start is disabled and the message names the affected stages. Reduce arrivals or increase service rates or staffing until each stage is below 1. Incomplete inputs can hide the preview.

The **Simulation** tab is split into two panels:

```
+----------------------------+--------------------------------+
|  LEFT: Configuration       |  RIGHT: Results                |
|  ------------------------  |  --------------------------    |
|  - Parameter mode          |  - Metrics table               |
|  - Inter-arrival dist.     |  - Utilisation chart (per-server) |
|  - Service family / stage  |  - Queue-length-over-time chart |
|  - Servers per stage       |  - Waiting-time histogram (one stage) |
|  - Manual λ (optional)     |  - Chi-square results          |
|  - Data source status      |  - Event log (scrollable)       |
|  - Time horizon            |                                |
|  - Random seed             |                                |
|  - Daily cap (optional)    |                                |
|  - [Start Calculation]     |                                |
+----------------------------+--------------------------------+
```

The **Input** tab holds everything about the loaded data: the **Upload Data**
button, the **data preview** table, the validation banner, and the
distribution-fit charts. Until a data file is loaded the charts show a hint
instead: *"Load a data file to see fit analysis."*

The **Theory** tab (§8) is a single-server textbook answer key — it does not
need a data file and does not use the simulation configuration. The **Help** tab
shows this manual inside the app.

Once a data file is loaded, the tab shows **two chart cards** per fitted
series, in fit order:

- A **histogram** of the observed values (green columns) with the **fitted
  distribution curve** (teal line) drawn over it. The curve is the fitted
  PDF scaled to the histogram's bin sizes — same bins the chi-square verdict
  used, so the chart and the "Chi-square goodness-of-fit" table in the
  results always agree.
- A **caption** under each chart title restating the fit: which family was
  fitted, its parameters, the chi-square statistic (χ²), degrees of freedom,
  the p-value, and the verdict ("Fail to reject" / "Reject").
- A **chi-square card** ("Chi-square: …") with the same observed bins as
  green columns next to the **expected** frequencies (teal columns) the test
  predicted. The bars sit side by side so you can see each bin's
  observed-vs-expected gap — the gaps that add up to the χ² statistic. Its
  caption repeats the verdict exactly as the results table shows it
  (χ² = …, df = …, p = … — Reject / Fail to reject).

The cards update automatically whenever you load (or clear) a data file,
whenever you change the **Inter-arrival distribution** or the **significance
level** in the **Model** section, and whenever you change any stage's service
family on its row (the **Service distribution** dropdown under the row's
**Advanced** toggle, or the **Default service family for new stages** dropdown
together with **Apply to all stages**). Each stage's card is tested against
*that stage's own* family, so the three service cards can disagree — that is
expected. If a fit could not be computed for a series, its card
shows *"Fit unavailable for this series."* instead of a chart.

---

## Config fields explained

The subsections below are the targets of the "?" help icons on every
configuration field (press **F1** anytime or click a "?" icon to jump here).

### Data source — two ways to configure

At the top of the configuration panel, a **Data source** dropdown chooses how
the simulation gets its parameters:

- **Fit from an uploaded data file** (default) — upload a file on the
  **Input** tab; the app fits λ and each stage's μ from it. The Simulation
  tab's **Data source** strip shows *"Using file: …"* and a **Manage input →**
  link to that tab, and the **Manual μ per stage** comma-list override is shown.
- **Enter parameters manually** — no file needed. The comma-list μ override is
  hidden, the per-stage **Service rate μ** fields become editable, and p_exit
  defaults to **0.4** (you can change it). **The Data source strip is not shown
  on this path** — there is no file to manage. The **Input** tab stays available
  as a top-level tab if you later want to upload one.

Field captions and unit badges always name the unit currently selected in
**Time unit** below.

Both paths are complete configurations. **Start Calculation stays disabled
until the chosen path is complete**, and the banner above the Start button
names exactly what is missing (for example *"Cannot start: upload a usable
data file, Reception has no μ."*). Only fields that are currently visible and
in use can block Start: a field inside a collapsed/optional-off section, or one
that does not apply to the chosen run mode, cannot trap you. An invalid
p_bypass is named just like p_exit, and the banner always ends with the section
and the fields marked in red. Switching the dropdown back and forth does not
lose values you already typed.

### Arrival rate

The arrival rate λ₀ (patients per minute) arriving at **Reception**. In
**Rate-wise** mode enter the rate directly (e.g. 0.5 = one patient every two
minutes). In **Mean-wise** mode enter the mean inter-arrival time in minutes
(e.g. 2), which the app converts via λ = 1/mean.

### Parameter mode

How you write the numbers you type into the manual λ/μ fields:

- **Rate-wise** — λ and μ as events per unit time (the default).
- **Mean-wise** — 1/λ and 1/μ as time per event; the app inverts them
  internally (rate = 1/mean).

The radio now sits at the top of the **Parameters** section, directly above
the **Time unit** selector and the manual λ/μ fields, so the mode and the
units you are typing in are chosen together. Enabling the Parameters toggle
turns both on.

### Time unit

There is exactly **one** time-unit selector, and it governs every value you
type that carries a time dimension: λ, the comma-list μ, each stage's μ, and
the **service spread** (σ for Normal/Lognormal, half-width for Uniform). The
five choices are **Minutes** (default), **Seconds**, **Hours**, **Days**
(1 day = 1,440 minutes) and **Sessions** (1 session = 165 operating minutes).
In rate-wise mode a field shows a rate unit (`per hour`, `per session`, …); in
mean-wise mode the same field shows a duration unit (`hours`, `sessions`, …).

The engine always works in per-minute values, so each typed value is converted
at the parameter boundary; converting to the chosen unit and back returns the
same number. The Input tab's fitted figures are reported in this same unit, so
a fitted μ can be compared with the μ field beside it without mental arithmetic.
Two values do **not** convert: the Gamma shape `k` is unitless,
and the **arrival spread** stays in minutes. There is no second "distribution
fitting unit" dropdown. The choice is never saved.

### Per-stage service rate μ (fit default, manual override)

For a stage the loaded file covers, the **fitted** μ is the default the run
uses. The per-stage μ field stays visible in both source modes; its placeholder
shows the fitted value in the shape the current parameter mode expects, so a
blank field means "use the data". Typing a value **while a fitted rate is
present** makes it an explicit override and the row's label marks it
`(manual override)`. A value typed before any fit exists is treated as a
starting value, not an override. On a new file load, your overrides are kept
and rows you never overrode go back to the fitted default. The ρ summary and
the run read the same resolved μ, so the label and the number that runs cannot
disagree.

### Inter-arrival distribution

The probability distribution fitted to the inter-arrival times of the
uploaded file (or used to generate arrivals when no file is loaded).
**Exponential** was the default in every recorded clinic dataset; the Fitted
histogram tab shows how well it describes your data.

The selection **drives the simulation**, not just the fit: choosing **Gamma**,
**Lognormal**, **Normal**, **Uniform** or **Deterministic** makes the engine
sample that family for the inter-arrival times. `Exponential` and `Poisson`
are the same process and keep the legacy sampler, so a run configured that way
is numerically identical to one from before this field was connected.

The list is the family set the fitter supports, so a family you can fit is a
family you can simulate. Whether the analytical widget can compare the run
depends on the model you choose there — see §6.9.

### Arrival spread

The shape parameter for the selected inter-arrival family. It appears only
when the family needs one, and its label names the parameter:

| Arrival family | Field label | Meaning |
|---|---|---|
| Gamma | arrival shape k (Ca² = 1/k) | Smaller k means more variable arrivals; k = 1 is exponential |
| Lognormal | arrival σ (log scale) | Spread of the log of the inter-arrival time |
| Normal | arrival standard deviation (minutes) | Arrival-time variability around the mean |
| Uniform | arrival half-width (minutes) | The inter-arrival time is uniform on mean ± half-width |
| Deterministic | _(hidden)_ | Every inter-arrival time equals the mean, Ca² = 0 |
| Exponential / Poisson | _(hidden)_ | The mean alone defines the process, Ca² = 1 |

The mean is always the rate you configured (1/λ), so changing the family
changes the **variability** of the arrivals, never the average rate. The field
is validated when you leave it: a Gamma shape must be greater than zero, a
Normal or Uniform spread must be smaller than the mean (otherwise an
inter-arrival time could be zero or negative), and the Start button stays
disabled with a banner naming the field until the value is usable.

### Service distribution

The distribution family fitted to each stage's service times from the
uploaded file. When no data file is loaded this family is used to **generate**
service durations at the service rates you enter.

### Service rate

Service rate μ per server per stage (patients per minute). With **c** servers
in parallel the stage capacity is `c × μ`, so keep ρᵢ = λᵢ/(cᵢ·μᵢ) below 1 —
the app refuses to run an unstable stage.

Where μ comes from depends on the **Data source** you chose. In every case the
stage row shows a read-only label telling you the source:

- **`μ = 0.50 (from data)`** — fitted from the uploaded file's
  `<stage>_start`/`<stage>_end` times.
- **`μ = 0.50 (manual)`** — taken from the **Manual μ per stage** comma list,
  in stage order (rate-wise or mean-wise per the parameter mode).
- **`μ = 0.50 (per-stage)`** — typed into that row's **Service rate μ** field.
- **`μ = — (no source)`** — none available; Start stays disabled and the
  banner names the stage until you supply one.

The per-stage field is always visible when enabled, in both source modes. A
blank field shows the fitted value as its placeholder and means "use the data";
typing a value into that blank while a fitted value is visible overrides the
fit, so a changed μ can be tested without editing the file. A value typed
before any fit exists is kept as the row's starting value. On a new file load an
override is kept and the untouched rows return to the fitted default.

In **Fit from an uploaded data file** mode the precedence is explicit override
→ fitted rate → comma-list μ → blank (Start is blocked and the stage is named).
In **Enter parameters manually** mode the per-stage field is the only source
and the comma list is hidden. The read-only **ρ per stage** summary is computed
from the same network topology as the run, so a change to p_exit, p_bypass, λ
or μ updates it at once; a half-typed form shows `—`, never `0.00`.

### Significance level (α)

The level at which the chi-square goodness-of-fit verdicts are made (default
**0.05**). Must be strictly between 0 and 1. The results panel's chi-square
caption always shows the α used.

### Servers

The number of parallel servers c at each stage. The clinic reference model
uses **Reception 1, Screening 2, Doctor 3**, but you can change them to
experiment (e.g. an M/M/1 baseline single stage). Enter a whole number of at least 1.
The Start button updates while you type, including when you clear and replace a count.

### Per-stage model setup (Kendall notation)

Each stage row has a **Model** dropdown with the standard Kendall shortcuts.
Picking one fills the row in for you — no separate typing:

| Code | Meaning | Sets |
|---|---|---|
| **M** | exponential (Markovian) | the arrival or service family |
| **D** | deterministic | the arrival or service family |
| **G** | general | the arrival or service family |
| **/c** | server count | the row's **Servers** field |

Example: choosing **M/M/2** sets exponential arrivals, exponential service
and **Servers = 2**. The 11 shortcuts are M/M/1–M/M/5, M/D/1–M/D/3, D/M/1,
D/M/2 and G/G/1.

The **first letter is not chosen on the row**: it follows the single
**Inter-arrival distribution** selected in **2 · Model** for the whole run. A
patient reaching a later stage is the same patient the previous stage
released, so a row cannot claim a different arrival process. Changing the
Model-section choice re-bases every row's letter and rebuilds its offered
shortcuts; the G/G/c auto-fit shortcuts stay available because **G** names no
family. In place of a per-stage arrival dropdown each row shows a read-only
**Inflow λᵢ … ρᵢ** line, computed from the run's own routing topology.

**Advanced** (the toggle on the same row) turns the shortcut off and reveals
the **Service distribution** dropdown so you can set the service family
independently. Turn it back off to return to the single Model shortcut.

**Each stage has its own service family.** The three stages really are
sampled differently, so an M/M/1 + M/D/2 + M/G/3 network behaves as three
different models rather than three copies of M/M/1.

One field per family, for **spread** only. The mean service time stays the
**μ** you typed — it is the only location parameter, and the family never
moves it. Each family adds exactly one extra field describing how much the
service times vary:

| Family | Extra field | Meaning |
|---|---|---|
| Exponential (M) | — | memoryless; no extra field needed |
| Deterministic (D) | — | every service takes exactly the same time |
| Normal, Lognormal | **Standard deviation σ** | typical spread around the mean |
| Gamma | **Shape k** | spread as a shape; higher k is more predictable |
| Uniform | **Half-width w** | service times are spread evenly within mean ± w |

Only the one field your family uses is shown — the others are hidden, so a
Gamma row never asks you for a σ. **Uniform additionally refuses w ≥ mean**,
because that would put the lower bound at zero or below and a negative
service time is not a service time; the field explains this itself.

**G/G/c and General** mean "work the family out for me". Load a data file first and select a `G/G/c`
shortcut. The final number sets the server count on a successful fit, and the simulator searches all six families for
the one that best fits that stage's historical service times, then:

- keeps your **G/G/c** on screen and shows a badge naming the family it chose;
- **fills in μ only if you left it blank** — a μ you typed is never overwritten;
- copies across the **spread** the winning family needs, so its field appears
  ready to edit;
- and if it cannot (no data loaded, no family fits, or the file does not cover
  that stage) it **changes nothing** and tells you which of those it was.

For constant observations select **Deterministic** in Model for arrivals or Advanced for stage service. A zero spread is invalid for variable distributions. New presets preserve stage spreads and distinguish manual rates from fitted ones.

**Gamma and Uniform need a service rate before you can start.** Their spread
is measured *from* the mean service time — Gamma's scale is the mean divided
by its shape, and Uniform's bounds are the mean plus or minus its half-width —
so with no μ there is no number to apply the spread to. If you leave μ blank
on a Gamma or Uniform stage and nothing else supplies it (a data file that
covers that stage, or the per-stage μ list), the stage shows a red message
naming the three places you can enter it, and **Start stays disabled**. The
other four families have no such requirement.

One thing to know: arrivals come from one stream, so the whole network uses
the **engine-wide** arrival family chosen in **2 · Model**. Service families, by contrast, are set
per stage.

### Horizon

How long to simulate. The length control depends on the run mode.

**For a calendar run** (Single day or Multi-day), the length comes only from
the **Operating days** field. Multi-day also has a **Start day** (which weekday
the run begins on). The clinic runs 08:15–11:00 on Monday–Thursday and
Saturday, so an "operating day" here is one 165-minute session, not a calendar
day: Friday and Sunday are skipped rather than simulated as empty days, and
**Operating days = 4** starting on Saturday therefore means Saturday, Monday,
Tuesday and Wednesday.

**For a Diagnostic trace**, clinic hours and daily caps do not apply. The arrival window comes only from the
**Duration** dropdown, which appears in that run mode and nowhere else:

- **1 hour** — the default, and the first option in the list.
- **15 minutes** — a short window.
- **Custom minutes…** — reveals a field; type whole minutes (e.g. `45`).

If you mistype the custom value and then switch back to a calendar run mode,
the run is **not** blocked by it: that field belongs to the diagnostic run
only, so a run you are entitled to perform never fails because of a control it
does not show.

### Maximum patients admitted per session

The calendar runs (one session, or a clinic week) have a field called **Maximum
patients admitted per session**. It defaults to **85**, and it can be cleared to mean
"no limit".

- **What it limits.** Only patients who go to **Screening**. A patient sent straight
  to the Doctor does not use a screening place, so a busy bypass stream does not
  consume the cap.
- **How it becomes a rate.** The cap is a number of people per session, so the
  simulator divides it by the session length taken from the clinic calendar
  (165 minutes as configured). Change the session length and the cap rate changes with
  it — nothing is hardcoded.
- **What you see.** If the fitted demand is higher than the cap allows, the figures
  show the capped rate. The **offered** rate stays visible so you can see how much
  demand the cap turned away.
- **If a run is refused for being unstable**, the message now names both numbers: the
  fitted rate before the cap, and the capped rate the refusal was decided on.
- **When it is hidden.** A diagnostic trace has no session, so the field is hidden
  rather than shown as a limit that is not applied.


### Seed

The random-number seed. The same seed + the same inputs reproduce the exact
same run, which is what makes validation against the M/M/c formulas possible.

### P-exit

The probability that a patient exits after **Screening** instead of queueing
for the Doctor stage. Leave it empty to fit it from the `departure_stage`
column of your file; type a number (e.g. 0.4) to override the fitted value.

The fitted value is a fraction of the **screened** patients only — patients who
went to the Doctor without being screened are not counted, because they never
reached the decision this probability describes.

**p_exit and p_bypass both disappear when the network has fewer than two
stages** — with one stage there is nowhere to route to. While they are hidden
they cannot block Start; set the stage count back to two or more to bring them
back.

### P-bypass

The probability that a patient goes **straight from Reception to the Doctor**,
skipping Screening. Some clinics let a patient walk past screening; the file
records those rows as a doctor visit with no screening times. Leave it empty to
fit it from your file (roughly 1 in 6 rows in a real capture); type a number to
override it.

The field appears once your network has **at least two stages** — there has to
be a downstream stage to land on. On a one-stage network the field is hidden
and the value is ignored, so the number in the receipt always matches what the
engine actually did.

### Bypass in a two-stage clinic

A file with only **Screening** and **Doctor** columns is a valid two-stage network.
There is no reception to route through, so the field is described in terms of the
**first stage**:

- The bypass draw happens **at the moment the patient arrives**, and a patient sent
  straight to the Doctor never enters Screening at all.
- Screening's arrival rate therefore falls to `λ × (1 − bypass)`.
- The Doctor's arrival rate is the bypass stream plus the screened patients who
  continue.

In a three-stage network nothing changes: the draw happens on completion of the stage
**before** the skipped one, which is the same place it always happened.


---

## Presets

A **preset** saves the whole configuration — data source, model, parameters,
stages, horizon and advanced options — under a name, so a configuration you
like can be loaded again later. It also remembers the data file path (not its
contents) and your UI preferences: which result widgets are visible and which
configuration sections are collapsed. Presets are stored as JSON files in your
user-profile application-data folder (`~/.config/OpdSimulator/presets` on
Linux, `%APPDATA%\OpdSimulator\presets` on Windows); they are never saved next
to the program.

- **Save preset…** asks for a name and stores the current configuration.
  Saving under an existing name asks before overwriting it.
- The **Preset** dropdown lists the built-in presets and any you save;
  choosing one loads it. It starts at **(none)** on every launch — the app
  never restores the previous preset or the previous configuration
  automatically. Choosing **(none)** clears the selection and its status line
  without changing the configuration on screen.
- **Built-in presets** are ready to run without uploading a file:
  - **Standard Clinic Day** — three stages (Reception, Screening, Doctor) with
    the usual 1 / 2 / 3 server counts.
  - **Single-Stage Clinic** — one stage with one server, for a simple queue.
  - **Busy Clinic Day** — the standard clinic with a higher arrival rate.
  - **Five-Day Clinic Week** — the standard clinic run over five operating
    sessions with an 85-patient daily cap.
  - **Diagnostic Trace — One Hour** — a one-hour diagnostic run at Debug
    trace detail.
  Built-in presets are ordinary files in your preset folder, so you can use,
  edit, rename or delete them like any saved preset.
- **Manage presets…** opens a dialog where you can **Load**, **Rename**,
  **Duplicate**, **Delete**, **Export** to a file, or **Import** a preset file.
  **Ctrl+O** opens the same dialog from anywhere in the app.
- If a preset references a data file that has moved or been deleted, the
  configuration still loads, the file field is cleared, and the inline message
  reads: "The file referenced by this preset was not found. Please reselect
  it." Reselect the file in the Input tab.
- The name is cleaned automatically: characters that are not allowed in file
  names (`/ \ : * ? " < > |`) are removed. Names are compared without regard
  to case, so `Clinic` and `clinic` are the same preset.

---

## 5. Step-by-Step: Run a Simulation

1. **Choose the data source, then the parameter mode.**
   At the top, pick **Fit from an uploaded data file** (default) or **Enter
   parameters manually** (no file needed). Then select **Rate-wise** (λ, μ) or
   **Mean-wise** (1/λ, 1/μ). This must match the data you are about to upload.

2. **Select the inter-arrival distribution.**
   Default: **Exponential** (recommended for arrivals).

3. **Select the service distribution.**
   Default: **Exponential**. Other options: Normal, Lognormal, Gamma, Uniform.

4. **Set the significance level (α).**
   Default **0.05**. Must be strictly between 0 and 1; the chi-square verdicts
   in the results panel use it.

5. **Set number of servers per stage.**
   - Reception: `1`
   - Screening: `2`
   - Doctor: `3`
   Each stage row also shows a read-only **service-rate μ label** — "(from
   data)", "(manual)", "(per-stage)", or "— (no source)" — telling you where
   its rate will come from (see *Service rate* above). In **Enter parameters
   manually** mode each row also shows an editable **Service rate μ** field.

6. **(Optional in Fit mode) Enter a manual λ.**
   If you enter a value, the simulator will still fit the data and show both
   results side by side. The manual value is used in the simulation. In
   **Enter parameters manually** mode λ is **required** — Start stays disabled
   until it is a positive number.

7. **(Optional in Fit mode) Enter manual service rates μ.**
   In **Fit from an uploaded data file** mode this is a single comma-separated
   list in the **Parameters** section, in stage order (rate-wise or
   mean-wise per the mode toggle; a trailing blank uses the fitted value). In
   **Enter parameters manually** mode the comma list is hidden — type each
   stage's μ into its row's **Service rate μ** field instead.

8. **Open the "Input" tab and click "Upload Data"**, then choose your Excel
   or CSV file. The **Input** tab is the data workspace: it holds the upload
   button, the **data preview** table, any validation banner, the
   distribution-fit charts, and (when the file's stages differ from the
   configured list) the stage-mismatch warning. The Simulation tab's
   **Data source** strip shows which file is in use and links back here with
   **Manage input →**.
   The file must contain one row per patient with columns:
   - `arrival_time`
   - `<stage>_start`
   - `<stage>_end`
   - `departure_stage` (`Screening` or `Doctor`)

   If the file has problems (missing values, wrong columns), the app will
   list them and ask you to clean the data.

   If the file's stages differ from the configured list, an amber warning
   appears on the Input tab with two buttons — **Sync stages from data**
   (adopt the file's stage names and count) or **Keep current stages**
   (dismiss the warning; uncovered stages keep "— (no source)" and the run is
   refused until they gain a rate). The Simulation strip shows a one-line
   *"Stages differ from data — see the Input tab."* reminder until you decide.

9. **Choose the run mode, then the length.**
   The **Horizon** section starts with the run-mode picker (three options), and
   the length controls follow it — each mode has exactly one:
   - **Clinic day** — one operating session (Monday–Thursday or Saturday,
     08:15 start, services continue past 11:00 until they finish). *Default.*
     No length field: the length is the session.
   - **Multi-day** — N consecutive operating days (Friday/Sunday are skipped).
     Shows the fields **Operating days**, **Start day**, and **Daily patient
     cap**. The run length comes from **Operating days** and nowhere else, and
     it counts **operating sessions**: from a Saturday start, 4 means Sat, Mon,
     Tue, Wed — the Sunday in between is skipped, not counted.
   - **Diagnostic trace** — a fixed-length run in minutes, used to walk
     DES correctness line by line. Shows the **Duration** dropdown
     (1 hour — the default — / 15 minutes / Custom minutes…, which reveals a
     whole-minutes field) and the **Trace level** dropdown
     (Minimal / Standard / Detailed / Debug).
     Clinic-day and multi-day runs also record an event trace — it appears as
     the last section of the right panel, most detailed in diagnostic mode.
     That section is always shown (§6.3); you do not switch it on.

10. **(Diagnostic trace only) Set the trace level.**
    "Minimal" records nothing; "Standard" records arrivals, service start/end,
    routes and queue changes with core columns; "Detailed" (default) adds the
    serving server and the exit/next-stage destination; "Debug" also prints
    every random-number draw, so you can replay any run by hand. Same seed →
    same bytes.

11. **(Multi-day only) Set the horizon and cap.**
    **Operating days**, start day, and an optional daily patient cap (blank =
    no cap). "Operating days" counts the clinic's open days, so a run of 4 from
    Saturday is Sat/Mon/Tue/Wed; the results panel names the sessions it
    actually ran (§6.0).

12. **Set the random seed** (default `42`, under the **Advanced** section).
    Same seed = same results. Change it to explore variability.

13. **Click "Start Calculation".**
    The right panel fills in a few seconds later.

14. **Reset everything with "Clear All".**
    The footer's **Clear All** button asks for confirmation, then returns the
    app to the fresh-launch state: every field back to default, the uploaded
    file unloaded, the results panel cleared and the welcome card shown
    again. (Which result widgets you chose to show or hide are kept.)

The run is refused — with an explanation banner, never silently — if no
arrival rate is available (you entered no λ in **Parameters** and loaded no
data), if the fitted `p_exit` is 1.0 (every patient exits after Screening, so
no one reaches the Doctor stage — override `p_exit` in **Parameters**), if any
stage has ρ ≥ 1 (unstable: arrivals outpace service), or if a stage has no
service rate (its banner names the stage: upload data covering it or enter a
manual μ in **Parameters**).

---

## 6. Reading the Results

### 6.0 Which sessions a run covered

A multi-day run does not necessarily cover consecutive calendar days — the
clinic is closed on Friday and Sunday. The line under the run heading names the
sessions that actually ran, in order, as `Day n (Weekday)`:

> **4 operating sessions: Day 1 (Sat) · Day 2 (Mon) · Day 3 (Tue) · Day 4 (Wed)**

Read it as the answer to "which days am I looking at?" — it is what every
per-session figure elsewhere in the panel is counted over. Runs longer than
five sessions abbreviate the middle with an ellipsis and still name the last
session. A run that was refused, or one in diagnostic mode, shows no such line.

Before the first run, the right panel shows a **welcome card** (project, course,
members, professor). It is replaced by the results the moment you start a
calculation. If the run was refused, an error banner explains exactly why.

The widget selector (a "Customise results" toggle at the top of the right
panel) shows or hides the seven individual Results widgets below it: the
**Performance Measures** group (§6.1), the **per-server utilisation chart**, the
**queue-length-over-time chart**, the **waiting-time distribution**, the
**chi-square results**, the **simulation verification** (§6.8), and the
**analytical validation** (§6.9). Your choice is
remembered between sessions. (The **data preview** lives on the **Input**
tab, not here. The **event trace** is not in this list — it is always
visible; see §6.3.)

The charts live on two tabs and answer two different questions — see §6.7 for
how to tell them apart and read the data-derived ones.

**Reading any table on this tab.** Every table here is numbered down its first
column, from 1, with no gaps, so you can say "look at row 4" instead of counting
down. Numbers are **right-aligned** and words are **left-aligned**, in the
headings as well as the rows, so a column of figures has its decimal points in a
straight line and you can compare two magnitudes at a glance.

One exception: the **System totals** list at the top is a list
of labels and values rather than a table — each line is its own pair, with no
column headings — so it has no row numbers. Its values are still right-aligned.

### 6.1 Performance Measures

The first group on the results side is headed **Performance Measures**. It holds
two readings of the same run: the figures, and a verdict on them.

**System totals** shows six cards for patients served, average wait, average queue length, average system time, throughput and operating time. Read across each row to compare values. The stage table below uses the same time units.

**Per-stage table** — one row per stage, numbered `#` from 1 in the order the
patient visits them:

| Metric | Meaning |
|--------|---------|
| # | Stage number, in visit order |
| Stage | The stage name (Reception, Screening, Doctor) |
| Served | Number of patients who completed service at this stage |
| Avg wait | Mean time patients spent waiting in this stage's queue (minutes) |
| Avg queue | Mean number of patients waiting |
| Utilisation | Fraction of the stage's server time that was busy (0–100 %) |
| ρ | Arrival pressure = λ ÷ (c × μ). See the verdict table below. |

**Stability** — the same stages again, each with its ρ and a verdict:

| ρ | Verdict | What it means |
|---|---------|---------------|
| below 0.90 | **Stable** | The stage has spare capacity |
| 0.90 up to (not including) 1.00 | **Near capacity** | Arrivals are close to what the servers can absorb; a small change in λ or μ will make this stage the bottleneck |
| 1.00 or more | **Unstable** | Arrivals meet or exceed capacity |

One line under the table names the **bottleneck** — the stage with the **highest
ρ**. If two stages tie, the earlier one is named. The bottleneck is the stage to
fix first: raising its server count or service rate relieves every stage after
it.

The verdict is written as words as well as coloured, so it can be read without
relying on colour.

You will not normally see **Unstable**. A network where some stage reaches
ρ ≥ 1 cannot run to a steady state, so the simulator refuses it and explains
which stage failed. The verdict is still defined so that a figure printed for a
stage measured at the edge shows the truth rather than a blank.

### Backlog and drain

The Performance Measures section has a second table, **Backlog and drain**:

- **Backlog at close** — patients still queued or in service when arrivals stopped
  for the session.
- **Drain** — minutes from that point until the stage finished with its last patient.
  It is how long the clinic needed to clear the room.
- **Basis** — reads `single session` for one session and `average of N sessions` for a
  clinic week, so a multi-day figure is never passed off as a single day's.
- The summary line is the **slowest** stage's drain, not the total, because the system
  is empty once its slowest stage is empty.

#### Two different numbers for one quantity

On a clinic week, each row is **that stage's own average** across the sessions. The
same quantity also has a single end-of-run reading, and both can be on screen at once,
so each one names itself:

| Where | What it says |
|-------|--------------|
| Results table, `average of N sessions` | the typical session for **that** stage |
| Calculations dialog, `final session` | the state when the **last** session closed |
| Calculations dialog, `mean across N sessions` | the average, with the range, e.g. `(range 2-11)` |

The two are not interchangeable. A quiet final session can sit well below the average,
which is exactly what the range is there to show. A one-session run has no range to
show, so it prints the single figure and nothing else.

### 6.2 Chi-Square Results
Shows how well the chosen distribution fits the data:

- **χ² statistic** — lower is better.
- **Degrees of freedom** — depends on bin count and parameters.
- **p-value** — if below 0.05, the fit is rejected.
- **Decision** — "Accept" or "Reject".

### 6.3 Event Log
Chronological trace of every event, from a **Diagnostic trace** run (§5 step 7)
or from any run that recorded a trace. Choose the trace level in the Horizon
section to include queue-state snapshots and (at `Debug`) random-number draws.

The trace is a **table**, one row per event: row number, simulation minutes,
wall clock, event type, patient, stage, server, queue length, and the detail
text. Each cell's text can be selected and copied. Very long traces stay
responsive because only the rows on screen are built — scrolling moves the
whole results panel, not a separate box inside it.

The trace is the **last section of the results panel**, after every widget.
The panel is **one continuous scroll**: the run header and the "Customise
results" toggle are at the top, then the widgets, then the trace. Nothing is
pinned above or below that sequence, so a short window scrolls the whole panel
rather than squeezing one area. The trace **is not** in the "Customise results"
list — there is no switch to turn it off. Before you run anything the section
says *"No trace was recorded for this run."*; it fills in as soon as a run
finishes, in **every** run mode. A run that genuinely recorded no trace says so
rather than leaving it blank.

If the generator produced arrivals that never entered the clinic, one muted
note beside the table reports the total and names both reasons: outside the
opening window, or over the session cap. Those rows are not in the table, so
the note is how the trace reconciles with the arrival rate you configured.

### 6.4 Per-Server Utilisation Chart
Shows what the engine's own servers actually did during a run (one bar per
server, grouped by stage). Until a run finishes it shows
*"Run a simulation to see utilisation."*

**What one bar means.** A bar is **one server's contribution to its stage's
utilisation** — the minutes that server was busy, divided by *(number of
servers in the stage × total operating time)*. It is not the
server's own utilisation, because of this consequence:

> **The bars of one stage always add up to that stage's utilisation** — the
> same number printed in the Performance Measures table (§6.1).

A three-doctor stage at 60% utilisation draws three bars of 20% each, and
20 + 20 + 20 = 60, which is the figure beside it.

**A bar's height is not the server's utilisation.** It is that server's
*share* of its stage. Wherever a per-server utilisation appears in this app —
the bar tooltip, the calculations dialog, and the CLI report — **the server's own utilisation is shown next to it**, so
you never have to guess which of the two you are reading. Divide the
contribution by the stage's server count and you get the server's own
utilisation; on a one-server stage the two are equal.

How to read it:

- A bar's **colour is its stage**, not its value: the same stage is the same
  colour in this chart, in the queue-length chart, in the waiting-time
  histogram, and in the stage legend above the charts. A run with more stages
  than the palette has colours cycles through a hue-shifted variant rather
  than repeating one.
- A bar turns **amber** when that server deviates from its stage's **average
  utilisation** by more than **0.15** (15 percentage points) — e.g. one doctor
  doing far more, or far less, work than the other two. The amber marker sits
  **on top of** the bar, and the text below the chart repeats the same fact,
  so the colour is never the only cue.
- The **dashed line** across each stage marks the **equal-share benchmark**:
  what a server would contribute if the stage's work were split perfectly
  evenly. Bars above the line carried more than their share; bars below it
  carried less. The gap between a bar and its line *is* the imbalance.
- The Y axis is **fixed**, running from 0 to `1 ÷ (fewest servers in the
  run)`. It is not rescaled to fit each run, so two runs of the
  same clinic are directly comparable and no bar is ever cut off at the top.
  The trade-off is that a clinic with many servers at every stage gets a
  flatter-looking chart, because the reference ceiling for a six-server stage is
  one sixth.
- To read a **single** server's numbers, **hover its bar**: the tooltip names the
  stage and server and gives **both** numbers — its own utilisation and the share
  the bar is drawn at.

The utilisation chart is a **Results** widget: it describes a run, so it
lives on the Simulation tab next to the metrics, not on the Input
tab with the data-derived figures.

### 6.5 Queue-Length-over-Time Chart
Shows, minute by minute, how many patients were waiting at **each stage's
queue** during a run (one coloured line per stage). Until a run finishes it
shows *"Run a simulation to see queue length over time."*

How to read it:

- The **Operating session** dropdown offers `All sessions` plus one entry per
  operating session (`Day 1 (Sat)`, `Day 2 (Mon)`, …). Closed days never
  appear. Choosing one plots only that session on an axis starting at
  **minutes from the session opening**. If patients are still queued when
  arrivals stop at 165 minutes, the axis **extends past 165** to show the
  drain; a dashed line at 165 labelled `arrivals close` marks where new
  patients stopped arriving. Everything to its right is existing patients
  being served, not new arrivals. A session that drains by 165 keeps its
  0…165 axis and shows no marker.
- `All sessions` removes the **closed periods**: overnight hours and closed
  Fridays/Sundays are not drawn. Each open session gets its own slot, even if
  its queue never rose above zero; the gaps between slots are **display
  spacing only, not elapsed time**. Tick labels read `Day 1`, `Day 1 +50m`,
  `Day 2`, and a tooltip names the weekday and says "from open". Do not read
  a compressed x value as a minute count of the whole run.
- The selection resets to `All sessions` whenever you start a new run, because
  session numbers belong to the run that produced them.
- Each line is a **step**, not a slope. The engine only changes a queue
  length at an event — a patient arrives or leaves — so the line stays flat
  and jumps. A smooth diagonal between two points would draw a queue length
  the clinic never actually had, which is why the chart does not use one.
- A steady low step means the stage is coping; steps that climb and stay
  high mean queues are building up (a sign the ρ ≥ 1 instability check should
  have caught).
- **Colour is the stage**, and the busiest stage is drawn **behind** the
  quieter ones, so where the lines overlap the smaller curve stays visible on
  top rather than being hidden by the larger one.
- The Y axis stops one patient above the tallest queue the run recorded, so
  the peak does not touch the frame.
- Long runs are **downsampled** to at most 2000 points per stage so the
  chart stays readable. The caption notes *"downsampled from N samples"*
  when that happens. Downsampling keeps the first and last points and the
  tallest queue peaks, so you can still see how bad the worst moment was.
- The legend above the charts lists the stages with their colours, so a line
  can be traced back to its stage without hovering. The X axis is minutes
  since the sim's start time, or minutes from the selected session's opening.

### 6.6 Waiting-Time Distribution
Shows how long patients actually **waited in each stage's queue** during a
run — the spread, the typical wait, and the long tail. Until a run finishes
it shows *"Run a simulation to see the waiting-time distribution."*

How to read it:

- The **Stage** dropdown picks one stage at a time (the stages can differ a
  lot: doctor waits are usually longer and more skewed than reception
  waits). It resets to the first stage whenever you start a new run.
- The first bar, labelled **`0`**, is every patient who did not wait at all.
  A tall `0` bar is a real fact, not a chart error — the caption says
  *"N had no wait"* so you can read the number directly.
- The other bars are **fixed-width one-minute-scale ranges** (for example
  `>0–1`, `1–2`, `2–3`). The width comes from a short list of round values
  chosen so that 95% of waits fit in the regular bars; one very long wait
  therefore cannot squash everyone else into a single stub. Hover a bar to
  see its range, how many patients it holds and what share of all waits
  that is.
- If a few waits are exceptionally long, a final bar labelled **`> N`**
  collects them. Its caption line reads *"last bar > N min"*. No patient
  is left out of the counts.
- Tick **Log-scale Y axis** if the tail is so long that the short-wait bars
  look invisible. The Y axis then becomes logarithmic (its name says so),
  and empty bins are hidden — log 0 is undefined, so the caption adds
  *"log scale hides empty bins"*. The `0` bar normally stays tall because
  zero waits are common; the axis name is what stops you misreading it.
- The caption normally reads *"N waits · Z had no wait · longest T min ·
  W-min bins"*. If a run was **stopped early** (a diagnostic trace with a
  patient limit), it also says how many patients were *still waiting when
  the run ended*: their waits-so-far are counted in the bars but reported
  separately, because they had not finished. A normal clinic run drains
  completely, so this note does not appear.

Both widgets are **Results** widgets: they describe a run, so they live on
the Simulation tab next to the metrics, never on the Input tab
(which shows the data-derived fit charts instead).

### 6.7 Reading the Charts — Data-Derived vs Run-Derived

The charts answer two different questions, and each one appears on
exactly one tab:

| Chart | Tab | Describes | Where the numbers come from |
|-------|-----|-----------|-----------------------------|
| Inter-arrival / per-stage service histogram + fitted PDF | Input | the **loaded data** | MLE fit + chi-square bins (§7.3) |
| Chi-square observed-vs-expected bars | Input | the **loaded data** | the goodness-of-fit test (§6.2) |
| Per-server utilisation bars | Results | a **run** | `logs`/engine last run (§6.4) |
| Queue length over time | Results | a **run** | engine last run (§6.5) |
| Waiting-time distribution | Results | a **run** | engine last run (§6.6) |
| Simulation-verification histogram + chi-square | Results | a **run** | the engine's own generated samples (§6.8) |

So: if a figure describes the file you uploaded, it is on **Input**;
if it describes what the simulator just did, it is on **Results**. The
Results tab's "Customise results" selector never hides Input charts —
that set is fixed by the data and always shown together.

**Histogram + fitted PDF (Input).** The bars are the observed
frequencies in the same bins the chi-square test uses. The smooth curve is the
fitted probability density scaled onto the same axis: the closer the curve
tracks the bar tops, the better the chosen distribution fits. A curve sitting
well above the bars on one side and below on the other warns you *before* you
read the p-value that the fit is poor.

**Chi-square observed-vs-expected bars (Input).** One pair of bars
per bin — observed (O) and expected (E) frequency. Large gaps in a few bins
are what drive the χ² statistic up; a flat, evenly matched profile is a good
fit. The verdict text under the chart repeats the p-value decision from §6.2,
so the picture and the number always agree.

**Blank/placeholder states.** Before a file is loaded the Input tab
says *"Load a data file to see fit analysis."* Before a run the three Results
charts each show their own *"Run a simulation to see …"* message. If a chart
cannot be drawn, the widget falls back to that same text rather than crashing
the run — the numbers in the Performance Measures table (§6.1) are always present.

### 6.8 Simulation Verification (Output-Side Chi-Square)

This widget checks the simulator itself, not the data file. After a run it
takes the inter-arrival and per-stage service times the **engine actually
generated**, fits the distribution you configured, and runs a chi-square
goodness-of-fit test on those generated values. Until a run finishes it shows
*"Run a simulation to verify its output."*

How to read it:

- One card per series: **Inter-arrival time** plus one per stage
  (e.g. *Reception service time*, *Screening service time*, *Doctor service
  time*), each with a histogram of the generated values and the χ² p-value.
- **p > 0.05** means the engine's output is consistent with the distribution
  you configured — verification passes. A collapsing p-value would mean the
  engine is not drawing from the distribution it claims, which is an
  implementation bug, not a data problem.
- **Deterministic** stages are skipped with a note (a constant stream has no
  distribution to fit). **General** is treated as Exponential for verification
  and says so. A stage with too few generated samples shows
  *"Insufficient samples for chi-square."* instead of inventing a verdict.

**Input chi-square vs output chi-square (§6.2 vs §6.8).** The Input tab's
chi-square validates that our MLE fit is a good model of the *historical*
data — that is input modelling. This widget validates that the simulation
*engine* generates values matching the configured distribution — that is the
standard model-verification step. The first checks the assumption; the second
checks the implementation.

This is a **Results** widget: it describes a run, so it lives under
"Customise results" on the Results panel, never on the Input tab.

### 6.9 Analytical Validation (M/M/c, M/G/c, G/G/c)

This widget is the simulator's **analytical check**: it compares the
simulated per-stage wait and queue length against a closed-form model for
the same arrival rate, service rate and server count. Choose the model from the
**Analytical model** dropdown: **M/M/c** (Erlang-C, exact), **M/G/c**
(Allen–Cunneen; for one server this is exactly Pollaczek–Khinchine) or **G/G/c**
(Allen–Cunneen; for one server this is exactly Kingman).

Which model applies depends on the arrival and service distributions you
configured — the widget checks this before it computes anything:

| Model | Requires | Use it when |
|-------|----------|-------------|
| **M/M/c** | exponential (Poisson) arrivals **and** exponential service | the classic case: every part of the run is exponential |
| **M/G/c** | exponential arrivals; any service variability | service is Gamma/Lognormal/Normal/Uniform/Deterministic, arrivals are Poisson |
| **G/G/c** | no distributional requirement | arrivals and/or service are non-exponential |

All three also require every stage to be **stable** (ρ < 1) and a
**steady-state run** of at least **100,000 simulated minutes** (about 70
operating days).

The duration check uses the requested arrival window. The last event can occur earlier or later as the queue drains.

If a condition fails, the table stays empty and the widget prints the reason
that run produced, naming the offending input and a model that would accept
it — for example *"M/M/c requires exponential service times, but stage
'Doctor' uses Gamma (Cs² = 2). Choose M/G/c or G/G/c."* or *"The run lasted
165 simulated minutes, but M/M/c values are steady-state results and need at
least 100000 minutes (~70 operating days)."* A blank table is never left
unexplained.

**You do not have to leave the clinic-day workflow to get a comparable run.**
The widget offers **Run steady-state validation (100,000 min)**: it re-runs
the current configuration for 100,000 simulated minutes and fills the table,
while the Results panel keeps showing the clinic day you actually asked for.
The button is disabled while that run is in flight (a progress line says so),
and it stays visible whenever the table is empty, including after a refusal —
fix the fields, then click it again.

If you prefer to run the long horizon yourself: switch the run mode to
**Diagnostic trace** (§5 step 7), set the horizon to at least `100000`
minutes, and start the calculation.

How to read the table — one row per stage:

| Column | Meaning |
|--------|---------|
| Sim wait | Simulated average wait in queue (minutes) |
| Model wait | Closed-form average wait, Wq (minutes) — the header names the model you chose |
| Sim queue | Simulated average queue length |
| Model queue | Closed-form average queue length, Lq |
| Δ% | \|simulated − analytical\| as a percentage of the analytical value |

A small Δ% (a few percent) means the engine agrees with queueing theory on
that configuration — that is the validation. This widget is a **Results**
widget: it needs a finished run, so it lives under "Customise results", never
on the Input tab.

#### The validation report file

The same comparison is available as a file for your report. One command per
model family:

```bash
dotnet run --project src/OpdSimulator.Cli -- validate --lambda 0.5 --mu 0.8 --seed 42 --model M/M/c
dotnet run --project src/OpdSimulator.Cli -- validate --lambda 0.5 --mu 0.8 --seed 42 --cs2 2 --model M/G/c
dotnet run --project src/OpdSimulator.Cli -- validate --lambda 0.7 --mu 0.8 --seed 42 --ca2 0.25 --cs2 2 --model G/G/c
```

`--ca2` and `--cs2` are the squared coefficients of variation of the arrival
and service processes. The command **samples what you ask for**: C² = 1 keeps
the exponential process, C² = 0 samples a Deterministic distribution, and any
other value samples a Gamma with shape `1/C²` at the requested mean. The
report names the family that was actually run, so a G/G/c row compares the
simulation against the model instead of describing an assumption the
simulation never implemented.

M/M/c refuses a `--ca2` or `--cs2` other than 1, and M/G/c refuses a `--ca2`
other than 1; both name the model that accepts the request. That is
deliberate: a run labelled M/M/c must have sampled exponential arrivals and
service, or the label is false.

It writes `validation_report.txt` containing the inputs (λ, μ, c, Ca², Cs²,
the family each was sampled from, seed, horizon), the model and its formula
name, the simulated and analytical wait and queue length with their Δ%, and a
PASS/FAIL against the 5% tolerance. The header prints the exact command that
reproduces the file from the seed.

### 6.10 View Calculations

The **Overview** row of the results panel has a **View calculations** action.
It opens a dialog listing, in plain text, every derivation behind the run you
just finished. It shows where every number came from, whether you are checking a result for
a report or explaining how the simulator works.

The button is only available **after a run finishes** — before that there are
no calculations to show, and the button is dimmed with a tooltip saying so.

What it lists, in order:

| Section | What it shows |
|---------|---------------|
| Run configuration | Parameter source ("fitted from …" / "entered manually"), random seed, run mode, start day, days generated, and the arrival window or daily cap if you set one |
| Arrival process | The arrival rate λ, the mean inter-arrival 1/λ, and the rule the engine used |
| Service processes | Per stage: the number of servers c, the rate μ per server, the capacity c·μ, the mean service time 1/μ, and the distribution family |
| Utilisation | The rule (`utilisation = busy time ÷ operating time`), the operating time T, **the two per-server quantities defined below**, each stage's observed utilisation, and **each server's busy time in minutes** plus its **contribution** to the stage |
| Flow balance | Patients served, throughput, mean queue length, mean wait, p_exit with its expected split, and the **effective p_bypass** with the share of patients that skipped Screening |
| Per-stage result | Per stage: patients served, mean wait, mean queue length |

Key points:

- **Busy time is marked `(derived)`.** The engine records each server's
  *utilisation*, not its minutes; the minutes shown are that utilisation
  multiplied by the operating time. The label tells you it was reconstructed
  for display, so you never mistake it for a raw engine output.
- **Each server has TWO numbers, and they are not the same number.** The distinction matters:

  | Quantity | What it is | Do these sum? |
  |----------|------------|----------------|
  | **server utilisation** | how busy *that server* was: `busy ÷ T` | **No.** Three doctors at 60% each would mean 180% of one doctor's capacity |
  | **contribution** | that server's *share of its stage's* capacity: `busy ÷ (c × T)` | **Yes.** They add up to the stage utilisation |

  So for a two-server screening stage, a server that is 75.5% busy
  **contributes 37.75%**. The dialog prints both, the contribution line shows
  the division it used (e.g. `6.37 ÷ (2 × 158.19)`), and a per-stage
  "contributions sum" line shows the addition and that it matches the stage
  figure. Nothing about this is a new engine measurement — it is arithmetic on
  the two figures the engine already produced. On a **one-server** stage the
  two quantities are equal, because the stage *is* the server.
- **Every figure is dynamic.** A two-stage run prints two service rows, and a
  stage with six servers prints six utilisation rows. Nothing in the list is
  written for a particular clinic.

Use **Copy** to put the whole thing on your clipboard — useful for pasting into
a report or a plain-text document. The clipboard text is the plain monospace
form, so it pastes cleanly into a plain-text document.

### 6.11 Reading the Calculations Dialog

The dialog opens **800 × 800 pixels** and you can **resize it** by dragging its
edges: between 640 and 1200 pixels wide, and between 400 and 800 pixels tall.
Resize it freely — the **Copy** and **Close** buttons stay at the bottom of the
window at every size, and the body scrolls behind them, so nothing becomes
unreachable. You cannot drag it below 400 pixels tall. Press **Escape** to
close it.

The body is laid out in **two columns**: the label on the left, sized to fit the
longest label, and the value on the right, taking all the remaining width. A
value too long for its column **wraps onto the next line** — it is never
truncated, because a cut-off number is indistinguishable from a real one.

Two details that look like missing content but are not:

- **Section headings have no `----` underline on screen.** The underline is a
  feature of the monospace *clipboard* format, where it makes the heading
  stand out. It would be meaningless in a two-column layout.
- **Indented rows** — the per-server `busy (derived)` lines and the
  `expected share` lines — are indented to show they belong to the row above.
  In the clipboard text that same nesting is a pair of leading spaces.
- **The buttons never move because they are not part of the scrolling area.**
  The window is three horizontal bands: the title at the top, the scrolling
  body in the middle taking whatever room is left, and the button row at the
  bottom. Only the middle band scrolls.

#### The λ rows, and how to check them

For a run driven by a data file, the **ARRIVAL PROCESS** block prints both
arrival-rate estimates and says which one ran:

| Row | What it tells you |
|-----|-------------------|
| `λ source` | Which estimate drove the run — MLE or window |
| `λ — MLE` | `1 ÷ mean within-session inter-arrival gap` |
| `λ — window` | `arrivals ÷ operating minutes` |
| `window rule` | **The division itself**, e.g. `λ = 60 arrivals ÷ 825 operating minutes across 5 operating days (825 operating minutes)` |
| `Observation window` | The window the **file itself** covers |
| `Selected window (used)` | Appears **only** when you chose a window other than the file's own |
| `Estimate divergence` | How far apart the two estimates are, and which one ran |

**You can check the window λ by dividing.** The arrivals and the minutes are
both printed, so `60 ÷ 825` should equal the `λ — window` figure beside them. If
it does not, the dialog is wrong — please report it.

If you picked a window other than the file's own, the two are named apart and
the run's line is marked `(used)`: the file may cover six sessions while you ran
over five, and the receipt has to say which figure the engine sampled at. That is
the whole reason the row is split.

---

## 7. Loading Real Data (from an Excel or CSV file)

The graphical interface can upload a data file on the **Input** tab and fit
it from there. The same operations are available from the terminal — validated,
distribution-fitted, goodness-of-fit checked, and simulated — without opening
the GUI, which is useful for testing and scripting.

### 7.1 Required File Format

One row per patient, with these columns:

| Column | Meaning |
|--------|---------|
| `arrival_time` | When the patient arrived (e.g. `8:17`) |
| `<stage>_start` | When service began at that stage (e.g. `screening_start`) |
| `<stage>_end` | When service ended at that stage (e.g. `screening_end`) |
| `departure_stage` | Exit stage: **`Screening`** or **`Doctor`** (case-insensitive) |

Times can be `8:17`, `08:17`, `8:17:30`, or `8:17 PM` style. Arrivals must not go
backwards, and each stage's `_end` must not be before its `_start`. A ready-made
example is `samples/sample_patients.xlsx` (or `.csv`).

#### The optional `session_date` column

If your file covers more than one clinic session, add a `session_date` column
naming the day each row belongs to. **It is optional** — a file without it is
treated as one single session, exactly as before.

Accepted forms: `2026-09-14` (ISO date), `2026-09-14 08:15` (ISO datetime,
with a space or a `T`), and `14/09/2026` (**day first**). Anything else is
reported as a validation issue naming the row, rather than guessed at.

Two things it changes:

- **Arrival order is checked within each session.** 09:50 on Monday followed
  by 08:15 on Tuesday is a gap of roughly −155 minutes, not 1335. Arrivals must
  not go backwards *inside* a session; the order resets at each new date.
- **The observation window comes from it.** See below.

Rows dated on a Friday or Sunday are **not** treated as errors — historical
data may well include a session the clinic now runs differently — but they are
left out of the observation window, because the clinic is closed on those days.
If *every* date in the file falls on a closed day, the app says
`No operating sessions detected in this file.` rather than showing a rate
computed from time the clinic was shut.

`samples/sample_multiday.csv` is a ready-made six-session example
(60 rows, 10 per session).

### 7.1a Observation window and the two arrival rates

<a id="observation-window"></a>

Once a file is loaded, the **Input** tab works out two arrival rates from it and
shows you both. They are not competing versions of one number, and neither is a
correction of the other — they answer different questions.

**Observation window** — how much *operating* time the file covers. The clinic
runs 08:15–11:00 on Monday–Thursday and Saturday, so one operating session is
**165 minutes (2.75 hours)**, and the weekend is not counted: a file running
Monday to the following Monday spans seven calendar days but only six operating
sessions. The dropdown reads:

| Option | Operating sessions | Operating minutes |
|--------|--------------------|-------------------|
| Auto (from file) | whatever the `session_date` column says | — |
| 1 day | 1 | 165 |
| 3 days | 3 | 495 |
| 1 week | 5 | 825 |
| 2 weeks | 10 | 1650 |
| 1 month | 20 | 3300 |
| Custom… | you type operating **hours** | hours × 60 |

"One month" means four operating weeks — 20 sessions. That is an approximation
by construction, because there is no calendar month of this clinic to count.

Choosing a different option **changes the divisor the run uses**, and the
window-λ readout below names the window it came from, so you can check the
division yourself. For **Custom…**, type operating hours; 2.75 hours is one
clinic session, so `5.5` is two. An unusable value is refused in the field with
a message saying what to enter, and the Window option is disabled rather than
silently using the old value.

**The two estimates**

- **MLE λ** = `1 ÷ mean of the within-session inter-arrival gaps`. Gaps that
  cross a session boundary are excluded, because an inter-arrival time is a
  within-session property — overnight clinic closures are not inter-arrival
  times.
- **Window λ** = `total arrivals ÷ the selected window's operating minutes`.
  This one includes the idle tail of each session.

On the six-session sample file these differ by about 55 %, and the app states
the divergence and its direction rather than leaving you to work it out. That
gap is expected: MLE measures the rate *while patients were arriving*, window λ
measures it across the whole session.

**Use for this run** — pick which one drives the simulation. **MLE is the
default**, because it is the estimator the course teaches and the one every
earlier result was produced with. A manual λ typed in the **Parameters**
section overrides both, since you asked for that number explicitly. If you pick
Window on a file where no window λ can exist, the run falls back to MLE rather
than failing.

The **View calculations** dialog records which estimate ran, the value of both,
and the window each was computed from — with the division printed, so you can
confirm `60 ÷ 825` really is the λ beside it. A result can be read back later
without guessing. See [§6.11](#611-reading-the-calculations-dialog).

### 7.1b Recording how many servers were working, and what the file says about them

<a id="historical-server-counts"></a>

The Input tab asks you one thing the file cannot answer: **how many servers were
working at each stage while the data was being collected.** There is one field
per stage the file's own columns describe, in clinic order, each starting at 1.

These fields say "recorded during data collection" because that is what they
are — your record, not a value in the file. The note under them says plainly
that **server-ID columns are not present**: no column in the file says which
server a patient saw, so the count you type is an assumption about how many
could work at once. If two tables shared one queue, the accurate answer is 1 for
that stage.

Enter a whole number of 1 or more. A blank or non-numeric field is refused in
place with a message saying what to type, rather than being quietly read as 1.

#### Historical utilisation, and how to check it

Underneath, each stage shows what utilisation *would* have been over the period
you recorded. It is calculated as:

```
utilisation = total service minutes recorded ÷ (servers × operating minutes)
```

So the number depends on the count you typed. Change the count and the figure
changes — that is the point of showing them together.

Every row prints the division that produced it, so you never have to trust a
percentage:

```
Screening   48.5 %   = 80.0 ÷ (1 × 165.0)   (observed window)
```

**Which operating minutes are used.** The app always names the basis, because
the two available answers are different numbers:

| Basis | When | How it is worked out |
|-------|------|---------------------|
| **Observed** | the file has a `session_date` column | operating days × 165 minutes |
| **Spanned** | no `session_date` column | last service completion − first arrival |

A file with no dates carries no evidence of how long the clinic was open, so the
app measures the span of the recorded work instead and says so. The spanned
window is measured to the **last service completion**, not the last arrival,
because the clinic was still open until the last patient finished.

#### A figure above 100 %

If a stage shows **more than 100 %**, the app does **not** cap it at 100. It
shows the real figure and a warning, because a number over 100 % is a finding
worth seeing rather than a glitch to hide. It means the recorded service time
cannot be explained by the number of servers you entered — either the true count
was higher, or the file's service times are wrong.

The remedy is to raise the server count for that stage and watch the figure
drop. Hiding the excess would leave a plausible-looking number that disagrees
with the data.

#### These counts and the run's server counts are two different things

The counts here describe the **collection period**. The **Stages** section of the
Simulation tab describes the **simulation**. They are shown separately and are
not linked while you type — editing a field here will not change the Stages
section.

To copy these counts across, use **Use for simulation**. It copies them into the
Stages rows **once**, at the moment you press it, and its label says that it
overwrites them. After that, the two are yours to set independently: a
simulation may try a busier clinic than the one that was recorded.

#### What historical utilisation is not

This figure is not the same as the **per-server utilisation** in the results
panel, which comes from the simulation's own run. One describes history, one
describes the model. They will not agree, and they are not meant to.

### 7.2 Check your file first

```bash
dotnet run --project src/OpdSimulator.Cli -- verify --file samples/sample_patients.csv
```

A clean file prints `File is valid: 60 row(s), 1 service stage pair(s).`
A file with problems prints **one line per problem** (each naming its row number),
then `Validation failed: …` — fix and re-upload before simulating.

### 7.3 Fit a distribution and run goodness-of-fit

```bash
dotnet run --project src/OpdSimulator.Cli -- fit --file samples/sample_patients.csv --stage all
```

This fits the **Exponential** distribution (or choose `--family normal`,
`lognormal`, `gamma`, `uniform`) to the inter-arrival times and to each stage's
service times, then prints:

- **Fitted parameters** (e.g. rate) and the sample mean.
- **Log-likelihood** and **AIC** (lower = better).
- **χ², df, p, decision** — if the p-value is below 5%, the fit is **Reject**ed;
- **p_exit** — the fraction of **screened** patients exiting after Screening (used for routing).
- **p_bypass** — the fraction of **all** arrivals that went straight to the Doctor (used for routing).

A machine-readable copy is written to `logs/fit-YYYYMMDD-HHMMSS.json`.

### 7.3a Choose the unit a fit is reported in

There is only **one** unit selector now: the **Time unit** in **3 · Parameters**
(see **Config fields explained → Time unit**). It governs the fit report *and*
every typed λ/μ and the service spread, so the fitted figures and the values
you type are always in the same unit.

Changing it rescales the numbers you read (`lambda = 15 per hour` instead of
`0.25 per minute`) but not the fit quality: the chi-square statistic, degrees
of freedom, p-value and **Reject / Fail to reject** verdict are identical in
every unit (rescaling the data does not change its shape). The simulation's
waiting times, queue lengths, backlog, drain and the trace clock stay in
minutes. The choice resets on launch and is not written into a preset. A
headless run can choose the same unit with `--fit-unit`.

### 7.4 Simulate a whole day from your data

```bash
dotnet run --project src/OpdSimulator.Cli -- simulate-data --file samples/sample_patients.csv --servers 1,2,3 --seed 42 --horizon 10000
```

The program reads λ = 1/mean inter-arrival and μ = 1/mean service from your file,
then runs one complete simulation **per server count**. For each count it prints a
metrics block (see §6.1) incl. **ρ = λ/(c·μ)**. Compare the counts to see how much
waiting extra servers remove. Curve counts that are unstable (ρ ≥ 1) are refused
with a single clear line.

**Multi-stage files (3 stages).** If your file contains more than one service stage
(columns like `reception_*`, `screening_*`, `doctor_*`), the program orders the
stages by the clinic flow (Reception → Screening → Doctor), fits each stage's own
μᵢ, estimates `p_exit` from the `departure_stage` column, and runs **one** network
simulation — `--servers` then takes exactly one count per stage in that order:

```bash
dotnet run --project src/OpdSimulator.Cli -- simulate-data --file samples/sample_3stage_clinic.csv --servers 1,2,3 --seed 42 --horizon 500
```

You will see a per-stage block for Reception/Screening/Doctor, the network totals,
and the fitted `p_exit`. A stage not visited by some patients (a Screening exit has
no doctor times) may leave those cells blank — the program accepts them.

### 7.5 Simulate a network from parameters (no data file)

```bash
dotnet run --project src/OpdSimulator.Cli -- simulate-network --lambda 0.2 --c 1,2,3 --mu 0.5,0.25,0.2 --p-exit 0.7 --days 5 --cap 80
```

Run the named 3-stage clinic directly, without uploading data: `--lambda` is the
arrival rate, `--c`/`--mu` give one server count and one service rate per stage,
`--p-exit` the probability of leaving after Screening. Add `--days N` to simulate
real clinic days (open Mon–Thu + Sat, arrivals 08:15–11:00, `--start-day` and
`--cap` optional) or `--horizon <minutes>` for the classic fixed-window run (the
two modes are mutually exclusive). `--verbose` prints each stage's ρᵢ before the
run. If any stage has ρ ≥ 1 the program refuses with one line naming every
unstable stage.

### 7.6 Trace a short run line by line

```bash
dotnet run --project src/OpdSimulator.Cli -- trace --lambda 3 --mu 4 --servers 1 --patients 5 --seed 42
```

Reruns the network you configure and prints one line per event — arrival, service
start/end, route, exit — stopping after `--patients` have fully left the system.
Use `--level debug` to also print every random-number draw with its sampled value
(`draw#1 U=0.6681 → service time 0.101 min`); the same seed produces the same output.
By default the trace prints to the terminal; add `--output trace.txt` to save it
to a file instead. Run the CLI with `--help` for the full flag list.

### 7.7 Regenerating the sample files

The committed samples were generated deterministically (seed 42). To regenerate
them and the validation fixture: `bash scripts/make-sample-data.sh`.

---

### 7.8 The run follows your data

When you load a usable CSV/XLSX file, the app fits the arrival pattern and each
stage's service pattern from **that file** and uses the winners for the run. It
does this on load and when you change the significance level in the background, **Start** is disabled while the fit is in
progress. Nothing about the fit is saved between launches.

**What you see.** Under **Inter-arrival distribution** and beside each stage's
**Service family**, a line says what the load decided and quotes the winning
family's chi-square p-value. Selection prefers fewer fitted parameters among
models not rejected at the chosen alpha, then higher p-values for equal
complexity. If none pass, the previous family remains with a warning. The
**Input** tab's histogram draws that
same winner, so the chart and the run agree. If a stage has too few timings
(the Doctor stage in `sample_3stage_clinic.csv` has six), it keeps its previous
family and says "insufficient samples"; the other stages still fit and the run
still completes.

**How to override.** Change the family, type a μ, or enter a p_exit/p_bypass
value. The field keeps your value and a ⚠ sentence appears naming the data's
winner, what you entered, and that the run will use your value. A typed μ is
honoured by the run; leaving the field blank keeps the fitted μ. If the
Parameters section is switched off, p_exit/p_bypass are still disclosed — the
app shows the value the run actually uses without writing a number the run
would ignore. **Use the data fit** restores the family, spread and μ the file
chose and clears the warning.

**Time units.** The fitted numbers are reported in the unit chosen in
**2 · Model** — see §4 (Time unit). The engine still consumes per-minute values.

**Stage names.** Loading a file whose stage names differ from your three
default rows renames those rows in place, because μ is matched to the data by
stage name. The stage **count** is not changed by a load: if the file has a
different number of stages you still see the mismatch warning and can choose
**Sync stages to data** yourself. A row the file does not cover is marked with
"no data for this stage".

---

---

## 8. The Theory Tab (single-server answer key)

The **Theory** tab answers textbook queueing questions without a data file and
without running a simulation. It is an **answer key**, not a quiz: type a
question on the left, read the worked solution on the right. It supports
exactly three **single-server** models — **M/M/1**, **M/G/1** and **G/G/1** —
and shares no input with the Simulation tab, so a λ or μ you typed for the
clinic run cannot leak into a textbook answer.

**Left side — the question**

| Section | Control | What it does |
|---------|---------|--------------|
| 1 · Model & units | **Model** | Picks M/M/1 (exact Erlang-C), M/G/1 (exact Pollaczek–Khinchine) or G/G/1 (two-moment approximation). |
| | **Parameter entry** | `Rate-wise` types λ and μ; `Mean-wise` types their reciprocals, `1/λ` and `1/μ`. The summary on the right keeps the same textbook rate formulas in both modes — in mean-wise mode it first shows the inversion of what you typed, e.g. `ρ = (1 / 2) / (1 / 1.25) = 0.5 / 0.8 = 0.625`. |
| | **Time unit** | One unit for **everything** on this tab (minutes, seconds, hours, days or sessions). Changing it rewrites the displayed numbers so the same physical rate is preserved. |
| 2 · Arrival & service | **Arrival rate λ / Mean inter-arrival time 1/λ** | In rate-wise mode, mean arrivals per unit of time (unit `/ time`); in mean-wise mode the field is labelled **Mean inter-arrival time 1/λ**, takes the mean gap between arrivals, and shows unit `time`. |
| | **Service rate μ / Mean service time 1/μ** | In rate-wise mode, mean completions per unit of time for the one server (unit `/ time`); in mean-wise mode the field is labelled **Mean service time 1/μ**, takes the mean service duration, and shows unit `time`. |
| 3 · Variability | **Enter spread as** | `CV`, `Variance`, `Second moment`, `Standard deviation (σ)` or `Squared CV (C²)` — five equivalent ways to state the same spread. Use whichever form the textbook question gives you: σ is entered in time units, C² is CV². |
| | **Inter-arrival spread** | Shown for G/G/1 only (M/M/1 and M/G/1 assume Poisson arrivals, Ca² = 1). |
| | **Service-time spread** | Shown for M/G/1 and G/G/1 (M/M/1 assumes exponential service, Cs² = 1). |

When the spread you enter is exponential (Cs² = 1), an **amber hint** explains
why M/G/1 gives exactly the M/M/1 answer — Pollaczek–Khinchine reduces to
Erlang-C at Cs² = 1. Change the service spread to see the models diverge. For
G/G/1 the hint appears when both Ca² and Cs² are 1, where all three coincide.

Numeric fields validate when the field **loses focus**, not on every keystroke.
A bad value turns the field red with an icon and an actionable message ("must
be greater than 0 — you entered 0"). Typing does not raise a new error while you
are still editing, but **as soon as the value becomes valid the red border and
the message clear immediately** — you do not have to click away a second time.
Dropdown changes recalculate immediately.

**Right side — the answer**

- A **headline** line states the model, ρ, stability and the two headline
  numbers (Wq and Lq).
- A red **error banner** appears instead when the inputs are invalid or the
  system is unstable (ρ ≥ 1): the engine refuses a steady-state answer whose
  queue would grow without bound.
- For **G/G/1 only**, a prominent amber **"Approximation — read before citing"**
  notice appears above the numbers. The Allen–Cunneen / Kingman two-moment
  formula is **exact when Ca² = 1** and **not exact generally**; treat its
  output as an estimate. P(wait) is **not** reported for G/G/1
  (arrivals are not Poisson, so PASTA does not apply); a note explains why.
- A **Worked substitutions** table lists each metric with its serial number,
  abbreviation, **full name**, closed-form formula, the substitution of your
  numbers and the value. **Each arithmetic step is on its own line**, so a
  substitution can be read top to bottom and copied straight into a coursework
  answer. The `Wait/h` row is the **aggregate customer wait per
  hour** (`60 × Lq`) — the total minutes waited by *all* customers in an hour,
  not one customer's Wq; it can exceed 60. A customer's own mean wait is Wq.
- The expandable **Formula sheet — <model>** gives one closed form per line,
  the symbol list and the stability condition. It starts collapsed; click its
  header to open it.

All arithmetic is performed by the same analytical code used by the
Simulation tab's steady-state widget — the Theory tab only presents the
substitutions.

---

## 9. Common Errors and Fixes

| Message | Meaning | What to do |
|---------|---------|------------|
| `ρ ≥ 1 at stage X` | The system is unstable — arrivals outpace service | Lower the arrival rate, add servers, or use different data |
| `Nothing to run yet: enter an arrival rate λ…or load a valid data file.` | No λ is available from Parameters or the loaded data | Enter a manual λ (§5 step 5) or upload data |
| `p_exit = 1.0: every row…exits after Screening…` | Fitted `p_exit` is 1.0 **and your network has a later stage**, so no patient would ever reach it | Load different data, or override `p_exit` below 1 in Parameters. With a **single stage** there is nothing downstream to reach, so this message does not appear and the run proceeds normally. |
| `File is missing required columns` | Excel file does not match expected format | Check column names; see §7.1 |
| `Row N: missing value` | Dirty data | Clean the row in Excel and re-upload |
| `Departure stage 'X' must be 'Screening' or 'Doctor'` | Invalid exit stage (ui) | Fix the `departure_stage` cell to `Screening` or `Doctor` |
| `Validation failed: N issue(s)` | The file has data problems | Run `verify` again; every issue lists its row number |
| `Parameter mode mismatch` | You selected Rate-wise but the data looks Mean-wise | Change the mode or re-check your data |

---

## 10. Getting Help

- Open the **Help** tab, or press **F1** from anywhere in the app. The guide is
  the embedded copy of this manual, so it works without an internet connection.
- Type in the search box to filter the section list; matching text is
  highlighted in the section body. Press **Escape** to return to the tab you
  were on before.
- Click the **?** icon beside a configuration field to jump straight to the
  section that explains that field.
- If the app will not start, confirm that the .NET SDK is installed and that
the solution builds from the repository root (`dotnet build`).

---

## 11. Glossary

- **λ (lambda)** — Arrival rate.
- **μ (mu)** — Service rate.
- **ρ (rho)** — Traffic intensity; must be < 1.
- **M/M/c** — Standard notation for a queueing model.
- **p_exit** — Probability a patient exits after Screening, out of the patients who were screened.
- **p_bypass** — Probability a patient skips Screening and goes straight from Reception to the Doctor.

---

## 12. Changelog

| Date | Change |
|------|--------|
| 2026-12-17 | Phase 6: **presets are available again** on the Simulation tab. **Save preset…** stores every configuration field, the data-file path, visible result widgets and collapsed sections; the **Preset** dropdown loads one, and **Manage presets…** (or **Ctrl+O**) lets you load, rename, duplicate, delete, export or import preset files. Presets live in your ApplicationData folder; startup is always **(none)**, and a missing data file shows an inline message asking you to reselect it (see *Presets*). |
| 2026-12-17 | Phase 6: **the Help tab is now the in-program guide.** It renders this manual from an embedded copy (works offline), with a searchable section list, highlighted matches, **F1** to open it, **Escape** to return, and a **?** icon beside each configuration field that jumps to the section explaining it (§10). |
| 2026-11-19 | Phase 9A: the Data source strip appears only on the **Fit from data** path; on **Enter manually** there is no file to manage, but the Input tab stays available as a top tab. **p_exit/p_bypass** hide below two stages and cannot block Start while hidden. Each row's Kendall first letter now follows the engine-wide **Inter-arrival distribution** in **2 · Model**; the per-stage **Arrival distribution** dropdown is gone, replaced by a read-only **Inflow λᵢ / ρᵢ** line. Captions and unit badges always name the selected **Time unit** (§4; D-225, D-229). |
| 2026-11-19 | Phase 9C: a load now fits arrival and per-stage service families from the uploaded file (§7.8). Auto-filled values disclose their winner and AIC; an explicit edit warns and is honoured; **Use the data fit** restores the winner. Effective p_exit/p_bypass are always disclosed. The Input histogram caption names the data winner after the run family on override. Stage names follow the file in place, but the stage count still needs an explicit **Sync stages to data** (D-236/B-014). |
| 2026-11-18 | Phase 9Q.2 audit (D-249, §8a): the Variability caption now names **all five** entry forms for every model, and inline validation errors **clear the moment you correct the field** — they no longer wait for a second blur. No new control or workflow. |
| 2026-11-18 | Phase 9Q.1 review (D-247, §8a): five spread entry forms now include **standard deviation σ** and **squared CV (C²)**; an amber hint explains why exponential spread makes M/G/1 (and G/G/1) agree with M/M/1. The worked table gained a **full-name column**, puts **each substitution step on its own line**, and labels `60 × Lq` as **aggregate customer wait per hour**. The formula sheet puts one formula per line and the redundant PASTA caption under the table was removed. |
| 2026-11-18 | Phase 9Q: a fourth tab, **Theory**, sits between Input and Help (§4, §8a) — a single-server answer key for **M/M/1, M/G/1 and G/G/1** that needs no data file. Rate-wise/mean-wise entry and one shared time unit; spread entered as CV, variance or second moment; a **Worked substitutions** table and an expandable **Formula sheet** per model. **G/G/1 shows a prominent approximation notice** (Allen–Cunneen / Kingman, exact only when Ca² = 1) and deliberately omits P(wait). Arithmetic reuses the Core analytical widget; the Core/CLI Kingman wording was corrected without changing any formula (FR-UI-44, D-246). |
| 2026-11-16 | Phase 9P: **one time unit and one μ authority.** One selector (minutes / seconds / hours / days / sessions) now governs λ, both μ entries and the service spread; the old *Distribution fitting unit* dropdown is gone and the Input tab reports fits in the same unit. A fitted μ is the default, an explicit edit overrides it, and each row names where its μ came from. The per-stage ρ summary is the run topology's own ρ and updates on routing edits. Start is blocked only by visible, in-use fields and always names the section and red fields (§4, §Config fields; D-240…D-245). |
| 2026-11-11 | Phase 8X: **four usability changes requested by the owner.** (1) All dropdowns were **rebuilt on the standard ComboBox** — the custom type-to-filter field is gone; clicking opens the list, the arrow keys move through it, Enter picks and Escape closes, like every desktop dropdown. (2) The **Start-blocked banner no longer appears on launch** — a fresh start is no longer greeted by "Cannot start: upload a usable data file"; the explanation only appears once you click or type in the configuration, and the Start button stays gated exactly as before. (3) The **Distribution fitting unit dropdown moved to the Simulation tab's Model section** (§7.3a); the Input tab now only reports the fit. (4) The placeholder **Token Generator tab was removed** — the window is **Simulation \| Input \| Help** (§8). A complete step-by-step manual was added at `docs/USER_MANUAL_FULL.md`. |
| 2026-11-11 | Phase 8W: **distribution fits can be reported in a unit you choose.** The Input tab's **Distribution fit** section has a new **Fitting unit** dropdown — `minutes` (default), `seconds`, `hours`, `days` (24 h) or `sessions` (165 operating minutes). It rescales the same loaded samples before fitting, so the fitted parameters, histogram bins and card titles all move to the chosen unit; a converted arrival rate says *"converted from minutes"*. The chi-square statistic, p-value and verdict are **identical** in every unit, because this is a unit change, not a different sample (§7.3a). The Parameters section keeps its own **Time unit**, and a fitted mu there states both units when they differ. Run outputs — waits, queues, backlog, the trace clock — stay in minutes. The choice is never saved and is not part of a preset. |
| 2026-11-19 | Phase 8Y: the queue chart no longer plots closed nights and days — `All sessions` shows one labelled slot per open session, and a selected session extends past the 165-minute `arrivals close` marker while its queue drains (§6.5). |
| 2026-11-09 | Phase 8T.3–8T.5: **the queue chart can show one operating session**, the **event trace is now a table**, and the **results panel scrolls as one sequence**. In the queue-length widget, a new **Operating session** dropdown lists `All sessions` plus `Day n (Weekday)` for every open session; picking one plots that session on a **0…165 minutes-from-open** axis, and `All sessions` still shows the whole run on the absolute clock (§6.5). The event trace is no longer one block of pre-formatted text: it is a virtualised, selectable **table** with minutes, clock, type, patient, stage, server, queue and detail columns, and a single muted note reports arrivals the generator refused (outside the opening window or over the session cap) (§6.3). The run header, widgets and trace now sit in **one scrolling panel** — nothing is pinned above or below, so a short window scrolls the whole thing instead of squeezing the widgets. The trace remains always present and is still not in the "Customise results" list. |
| 2026-11-07 | Phase 8V: **the arrival distribution now drives the simulation.** Choosing Gamma, Lognormal, Normal, Uniform or Deterministic for **Inter-arrival distribution** makes the engine sample that family instead of always drawing exponential gaps; a new **Arrival spread** field appears with the family-appropriate parameter and is validated (a Uniform or Normal spread at or above the mean is refused, because an inter-arrival time could be zero). The analytical widget now checks each model's assumptions separately — **M/M/c** needs exponential arrivals *and* service, **M/G/c** needs exponential arrivals, **G/G/c** accepts anything — and prints the specific reason plus the model that would work when a run does not qualify, instead of one fixed paragraph. It also gained **Run steady-state validation (100,000 min)**, which produces a comparable run without replacing the clinic-day results on screen (§6.9). The `validate` CLI takes `--ca2`/`--cs2` and **samples** those distributions (Gamma with shape 1/C², Deterministic at 0), so every row of `validation_report.txt` is a real validation rather than a sensitivity note (§6.9, §3). |
| 2026-10-04 | Phase 8T.1: **Days now means operating days.** The run length field reads **Operating days** and counts the clinic's open days, so 4 from a Saturday start is Sat/Mon/Tue/Wed — the Sunday in between no longer counts as a day and no longer adds an empty day of zeros to any average. The results panel names the sessions a run covered, e.g. *4 operating sessions: Day 1 (Sat) · Day 2 (Mon) · …* (§6.0). A **daily patient cap** resets at the start of each operating session rather than each calendar day. Single-day and diagnostic-trace runs are unchanged. |
| 2026-10-03 | Phase 8S — six fixes from a review of the app's own screenshots. **(1)** In the results panel's **System totals**, each value now sits **beside its label** instead of at the far right of the panel. **(2)** The pinned event-trace box no longer squeezes the widgets above it: on a short window you get a readable strip of results rather than a sliver. **(3) The event trace now fills in.** If your event box said *"No trace was recorded for this run."* after a run that clearly recorded one, that was a real fault — the trace was recorded and the panel was never told. It now updates after every run, in every run mode. **(4)** The **Per-server detail** table under the utilisation chart has been **removed**; hover a bar for that server's numbers instead (§6.4). **(5)** The equal-share **dashed benchmark line** now sits exactly where it is drawn relative to the bars. **(6)** The **Input** tab's last section can now scroll clear of the window edge. |
| 2026-10-03 | Phase 8Q.4: the **event trace** is now **always visible**, pinned in a box below the results widgets instead of scrolling away with them, so it can never be pushed off screen. It has been **removed from the "Customise results" list** — there is nothing to switch on. The box keeps a fixed maximum height and a long trace scrolls inside it. The widgets above now have a little breathing room at the bottom, so the last card is never hidden behind the trace box. If you had an older saved view that included the event trace, it is simply ignored — the trace stays visible and the setting is cleaned up the next time you change a widget. |
| 2026-10-03 | Phase 8Q.3: the results panel's first group is now headed **Performance Measures** and carries a **stability verdict** per stage plus a named **bottleneck** (§6.1a). Stages are numbered `#` in visit order. Bands: **Stable** below ρ 0.90, **Near capacity** from 0.90 up to 1.00, **Unstable** at 1.00 or above (which the simulator refuses to run, so it is normally not seen) |
| 2026-10-03 | Phase 8Q.2: patients who skip Screening can now be modelled and read from data. A new **p_bypass** field in the Parameters section fits "went straight to the Doctor" from your file, and the **p_exit** fit now counts only the patients who were actually **screened** — before, direct-to-doctor traffic diluted it. Blank screening times on a bypass row are accepted instead of being reported as errors, so the sample bypass file now loads cleanly; blank Reception times still are not (§7.1). The event log now records the destination the patient actually went to, instead of printing the default next stage before the decision was made. A new sample file, `samples/sample_overcapacity.csv`, demonstrates a stage booked beyond its capacity. |
| 2026-10-03 | Phase 8Q.1: the **Input** tab now has a **Servers** field for each stage the file records, and a **Historical utilisation** line beside it showing `busy ÷ (servers × minutes)` with the division printed so you can check it. The divisor is named on screen — *observed* when the file has a `session_date` column, *spanned* otherwise. A stage above 100 % is shown as recorded, with a warning suggesting more servers, and is never silently capped. **Use for simulation** copies these counts into the Stages configuration once (§7.1b). |
| 2026-09-26 | Phase 8E: four fixes you may notice. (1) A **single-stage** network now runs even when the fitted `p_exit` is 1.0 — the "every row exits after Screening" message only appears when there is a later stage to reach (§9). (2) Dropdown fields show a **green** focus ring instead of the system blue, matching the rest of the app; the ring is still there when you tab through the form. (3) Opening a dropdown that already has a value now lists **all** the options instead of only the current one, **clicking an option selects it**, and **× clears the value and leaves the list open** so you can pick a replacement straight away. (4) The Clear-all confirmation dialog has more breathing room. §9 and the field descriptions updated |
| 2026-09-18 | Phase 7D: the **Data** section and the old **Input Analysis** tab are merged into one **Input** tab (tabs are now **Simulation \| Input \| Token Generator \| Help**). The upload button, data preview table, validation banner, distribution-fit charts and the stage-mismatch warning all live on the Input tab. The **data preview** is no longer a Results widget (the "Customise results" list drops it). The Simulation tab's Data section becomes a **Data source status strip** showing which file is in use (or "Entering parameters manually") with a **Manage input →** link to the Input tab, plus a one-line reminder when the file's stages differ from the configured list. §4, §5 step 8, §6 and the "Data source" field description updated |
| 2026-09-18 | Phase 7C: a **Data source** dropdown at the top chooses between **Fit from an uploaded data file** (default — Data section + comma-list μ override shown) and **Enter parameters manually** (Data section hidden; per-stage **Service rate μ** fields become editable; p_exit defaults to 0.4). **Start Calculation is now a completeness gate** — it stays disabled and a banner names exactly what is missing (D-128, supersedes the old "runnable in principle" behaviour). See §Config fields → "Data source" and "Service rate" |
| 2026-09-18 | Phase 7B: each stage row now has a **Model** dropdown (Kendall shortcuts like M/M/2, M/D/1, G/G/1) that sets the row's server count and distribution families, plus an **Advanced** toggle that reveals independent **Arrival distribution** / **Service distribution** dropdowns (§Config fields → "Per-stage model setup"). Deterministic/General are notation-only placeholders — the engine still samples exponentially |
| 2026-09-18 | Phase 7A: manual λ/μ inputs now take a **Time unit** selector (per minute/second/hour) with the **Parameter mode** radios moved next to them at the top of the Parameters section, and the Horizon section gained a **Time span** preset (15 min / 1 hour / 1 day / 1 week / 1 month / custom days) covering §Config fields → "Time unit" / "Horizon" |
| 2026-09-17 | Phase 6c.4: the **Simulation** tab's results now include a **Per-server utilisation** widget (§6.4) — one bar per server, amber when a server deviates from its stage's average utilisation by more than 0.15, with a thin stage-average reference line. It appears once a run finishes ("Run a simulation to see utilisation." before that) and is toggleable via "Customise results" (§6) |
| 2026-09-16 | Phase 6c.3: each fitted series now shows a second card in the **Input Analysis** tab — a chi-square card ("Chi-square: …") plotting the observed (green) vs expected (teal) frequencies per bin side by side, with the verdict caption repeated exactly as the results table shows it (§4) |
| 2026-09-16 | Phase 6c.2: the **Input Analysis** tab now plots the loaded data — one histogram card per fitted series (observed columns + fitted-PDF overlay, bins shared with the chi-square verdict) with a fit/χ² caption, updating automatically on data load/clear and on distribution / significance-level changes (§4) |
| 2026-09-16 | Phase 6c.1: the **Input Analysis** tab is no longer a placeholder — it now shows a themed hint ("Load a data file to see fit analysis.") until a data file is loaded; distribution-fit charts replace this hint in Phase 6C (see §4) |
| 2026-09-16 | GUI run flow live (rebuild Phase 5): three run modes — Clinic day / Multi-day / **Diagnostic trace** — in the Horizon section; welcome card on first launch; results widgets (metrics, chi-square, trace, data preview) with a "Customise results" toggle; refused runs show an explanation banner instead of failing silently |
| 2026-09-14 | M4 CLI: new `trace` command (§7.6) prints a deterministic line-by-line event trace (ARRIVAL/START_SVC/END_SVC/EXIT, plus RNG draw rows with `--level rng`); use it to walk through any simulation by hand before the viva |
| 2026-09-13 | M3 CLI: `simulate-data` now runs multi-stage files (per-stage μᵢ, p_exit, one network run — §7.4) and a new `simulate-network` command with `--days`/`--start-day`/`--cap`/`--verbose` (§7.5); blank doctor cells for Screening exits are accepted; multi-stage runs print a per-stage block and network totals |
| 2026-09-13 | Added "Loading Real Data" (§7) — the M2 CLI path: `verify`, `fit`, `simulate-data`, required file format, error messages; renamed the headless command to `simulate-params` (§3) |
| 2026-09-13 | Added "Running without a GUI" section (§3) — the M1 CLI path with the metrics explained, the ρ < 1 rule, and the event trace location |
| 2026-09-13 | Initial draft |

## Priority scheduling and report exports (feature/priority-handling)

Choose one to three stages. A saved preset containing additional stages is refused before the current form is modified; its original JSON remains available for editing or export.

In Input, Download Sample CSV writes a parser-compatible patient file with optional priorities. Required headers are arrival_time, departure_stage, and paired stage_start/stage_end columns. Use clock times HH:mm or HH:mm:ss; session_date is optional ISO YYYY-MM-DD; priority is optional integer 1–10 (1 highest). If priority is present, every row requires a valid priority. A CSV supplies empirical priority frequencies for generated patients, not a replay of the historical arrivals.

In Model → Stages, enable patient priorities and enter 1–10 comma-separated relative probabilities (they are normalized), or use the CSV frequencies. Each stage chooses FIFO, non-preemptive or preemptive. Equal priority follows original stage arrival order; an interrupted patient retains its place relative to later equal-priority arrivals and resumes saved remaining work. Waiting queues are unlimited. The admission calendar and cap continue to gate external arrivals. The results display observed inflows separately from routing-derived expected λ. Priority averages use completed patients; arrival and blocked counts include rejected demand.

View Calculations opens the actual completed run and has a section selector. Export PDF Report opens a destination picker after the full-appendix choice. The report includes the completed run's calculations, vector charts, configuration, all patient and recorded trace records if requested (including those beyond the screen’s 50,000-row limit, at the trace detail level selected for the run), and a unique run identifier. No simulation is launched to calculate or export the report.

2026-12-22: The welcome page displays the current configured stage names and server counts, with routing pending until the simulation parameters form a valid topology. Priorities are assigned to patients and retained across all stages. Stage queue discipline determines whether the patient’s priority influences the order of service.

The welcome screen gives guidance under Quick Steps. Use Simulation Setup to move between configuration steps.

### Run charts and patient records
In View Calculations, use Jump to section to open Performance charts, Patient records or Team contributions. Hover over a Gantt segment for its patient and start/end times. Scroll sideways for Total wait and use Next for further records. All times are minutes. N/A indicates no visit and 0.000 indicates immediate service. An asterisk includes waiting still in progress at the stop clock. Each interruption adds the delay until service resumes. Select the full appendix during PDF export to include patient and event tables.

### Patient Gantt chart
Expand Patient Gantt chart on Results and page through 20 patients at a time. Each bar begins at arrival. The scale shows minutes since arrival, while the labels show absolute simulation minutes. Hover for service and waiting times. The black marker indicates exit. The PDF includes all journeys. Time labels round to whole minutes, clocks use HH:mm and calculations retain full precision. In Event Trace, END_SVC precedes ROUTE (for example Reception → Screening), followed by START_SVC when a server is available.

### Guided setup, compact windows and result updates

**Compact windows.** On small desktops, the navigation rail collapses. When the two panes no longer fit, use Simulation setup and Overview & results to switch views. Start Calculation stays below the scrolling setup. Starting a run opens results. Switch back to edit without losing entries. Input stacks the preview and fit panels on narrow windows. In Theory, scroll the worked substitutions horizontally to see the remaining columns.

**Setup navigation.** The Simulation Setup title and Data, Model and Run buttons stay visible while the fields scroll. Switching steps starts at the top of the new step.

### Server Gantt chart

Open Server Gantt chart below Patient Gantt chart in Results. Compare servers on a common 30-minute timeline. The first number is the stage and S0 is its first server. Hover for the patient and service times. Grey shows idle time. Next and Previous skip empty windows. A service spanning two windows keeps its original start and end labels. The PDF includes the same chart.

### Reading wide previews and comparisons

Drag the bottom scrollbar under Data preview to move headers and cells together. Expand How the distribution is selected for the chi-square rule. Automatic selection prefers fewer parameters among passing fits, then the higher p-value for ties. If none pass, the current selection remains and a warning is shown. In Analytical validation, run the comparison to see progress and then the stage table or the reason it is unavailable directly beneath the button. Δ% measures the relative gap in waiting time using unrounded values.

### Reading the run header

The model labels follow setup notation (external arrival family / service family / servers). M means exponential, D fixed and G general. Transfers follow upstream completions. FIFO serves in arrival order. Wq is mean waiting time, Lq mean queue length, W mean system time, X throughput, N served and T operating time. Compare expected load ρ with observed utilization U.

### Changing a completed run

Export results before editing the setup. Changing the data or simulation inputs clears previous results. Starting again replaces the previous output immediately. Switching setup steps preserves results.

**Sidebar model and overload warning.** After fitting, the model picker shows a supported concrete shortcut such as M/M/2 when available. The auto-fit badge identifies the service fit. The first letter describes the external arrival family. Downstream arrivals follow transfers. Start is blocked when any stage has offered load ρ ≥ 1. The warning names the stage and percentage. Check arrival and service rates and server counts.
