# Context Document – OPD Clinic Queue Simulation

> **Purpose of this document:** To build the knowledge base needed for the viva.
> Every formula, decision, and assumption is explained so the author can defend
> it orally. This is not just a spec — it is a study guide.

---

## 1. The Real-World System

### 1.1 Clinic Environment
- **Location:** OPD (Outpatient Department), multi-floor clinic.
- **Operating days:** Monday–Thursday and Saturday.
- **Closed:** Friday, Sunday.
- **Official hours:** 8:15 AM – 11:00 AM (165 operating minutes). _(Corrected 2026-09-29, D-172 — was recorded as 9:00 AM.)_
- **Server count per stage is user-recorded, not file-recorded.** _(Owner ruling 2026-10-03, D-178.)_ The clinic capture has **no server-ID columns**: nothing in it says which server a patient saw, so the per-stage count on the Input tab is an **assumption about how many could work simultaneously**, and the UI says so. A stage served by two tables sharing one queue is honestly `1`. The historical utilisation figure therefore divides by a number the user supplied, which is why the Input tab shows the count, the figure and the division together rather than the percentage alone.

- **Observed reality:** Patients begin arriving around **8:15 AM**; tokens issued from reception; screening service can begin as early as **8:45 AM**.
- **Patient cap:** Observed average of roughly 80–100 patients/day (subject to confirmation). Modelled implicitly; not enforced as a hard constraint unless the user sets it.
- **No shifts:** Staff do not rotate within the 2-hour window.

### 1.2 Patient Flow (3-Stage Serial Network)
[Arrival] → Reception (1 server) → Screening (2 servers) → ┬→ Exit (X-ray / Specialist / Discharge)
							│
							└→ Doctor Consultation (3 servers) → Exit
							
							

1. **Reception** — Single queue, one receptionist issues tokens.
2. **Screening** — Single queue, two parallel screening tables.
3. **Doctor** — Single queue, three parallel doctors (only for patients not exited after screening).

**Direct-to-doctor (bypass) — added 2026-10-03, D-179.** A patient may also
skip Screening entirely and go from Reception straight to the Doctor with
probability `p_bypass` (~1 in 6 in the real capture). This is not a stage — it
is a **route**, which is why the engine models it as a second coin toss on the
same service completion rather than as a fourth queue. The flow is therefore:

```
[Arrival] → Reception → ┬→ Screening → ┬→ Exit
                        │               └→ Doctor → Exit
                        └→ Doctor (bypass) → Exit
```

Consequences for the per-stage arrival rates (the D-007 formula is amended
here, since a bypassed patient arrives downstream **without** passing through
the stages in between, so their arrival must be *added*):

    λ_reception = λ₀
    λ_screening = λ₀(1 − p_bypass)
    λ_doctor    = λ₀·p_bypass + λ₀(1 − p_bypass)(1 − p_exit)

With `p_bypass = 0` these collapse to the original single-exit product, which
is why every pre-existing result is unchanged.

Each stage's `c` above is fixed, but the service distribution `S` is per-stage and
selectable in the model — see §2.2.

### 1.3 Early Exit Points
A patient may exit after **Screening** with a probability `p_exit`. This is an empirical parameter estimated from the `departure_stage` column in the uploaded data (see §5.4).

---

## 2. Why Queueing Theory? (Viva-Ready Explanation)

Queueing theory gives us **analytical (closed-form) formulas** for the long-run behaviour of a queue. These formulas are essential because they let us **validate** our simulation: if our simulator's output matches the analytical result under the same assumptions, we trust the simulator.

**But** real systems rarely satisfy all the assumptions of analytical models (exponential service, Poisson arrivals, single stage, no early exits). That's precisely **why we simulate** — to handle the messy reality. Analytical models are our **baseline check**, not our final answer.

### 2.1 Key Notation

| Symbol | Meaning | Units |
|---|---|---|
| λ (lambda) | Arrival rate (patients per minute) | 1/min |
| μ (mu) | Service rate per server (patients per minute) | 1/min |
| c | Number of parallel servers at a stage | integer |
| ρ (rho) | Traffic intensity = λ / (c·μ) | dimensionless |
| Lq | Average number of patients waiting in queue | patients |
| Wq | Average waiting time in queue | minutes |
| W | Average time in system (wait + service) | minutes |
| L | Average number in system | patients |

### 2.2 Kendall Notation
`A/S/c` where:
- **A** = inter-arrival distribution (`M` = Markovian/exponential, `G` = general, `D` = deterministic)
- **S** = service distribution (same codes)
- **c** = number of servers

Examples:
- `M/M/1` = exponential arrivals, exponential service, 1 server.
- `M/M/2` = our screening stage.
- `M/M/3` = our doctor stage.

> **[IMPLEMENTED — Phase 8I, 2026-09-26]** The **Core Engine now dispatches each stage
> on its own service distribution**, so the `S` code is chosen per stage rather than being
> fixed to `M` for the whole network: a `StageSpec` carries an optional `DistributionSpec`,
> and a stage declared with only (name, c, μ) still resolves to `M/M/c` via the
> exponential fallback. All six families from §3.3 are available, and stages may differ
> within one run — M/M/1 + M/D/2 + M/M/3 is a legal topology. The inter-arrival code `A`
> remains `M` (exponential) throughout: the arrival process is M/M/c by definition, and
> 8I changed the service side only.
>
> **[IMPLEMENTED — Phase 8V, 2026-11-07, D-211]** The paragraph above is history. The
> arrival code is now configurable too: `NetworkTopology.ArrivalDistribution` carries an
> optional `DistributionSpec`, and the engine samples that family for inter-arrival times.
> A null spec keeps the legacy exponential sampler, so every pre-8V run is bit-identical.
> The form offers Exponential (and its synonym Poisson), Deterministic, Normal,
> Lognormal, Gamma and Uniform, with the family's spread parameter validated and the spec
> relocated onto the resolved λ by `WithMean` so Ca² is preserved. A topology is
> therefore something like G/D/2 + M/M/3, and the analytical model must be chosen to
> match: M/M/c needs exponential arrivals and service, M/G/c needs exponential arrivals,
> G/G/c accepts any (D-212).
>
> **Reachable from Core and App as of Phase 8J, but not yet from the UI.** The Engine
> can do this, and 8J wired the App to supply a family per stage: `SimulationParameters`
> now carries `ServiceFamilies` + `ServiceRates` and `SimulationCoordinator` builds each
> `StageSpec` with μ passed through unchanged. **But there is still one service-family
> dropdown for the whole run, so every stage is still configured alike and every
> reachable run is still M/M/c.** Giving each stage its own control — and removing the
> vestigial `SimulationParameters.ServiceDistribution` shim that `MainViewModel` reads —
> is Phase 8K. See D-146, D-147.
>
> **μ is carried as a rate, never as a mean.** `ServiceRates[i]` is μ per minute exactly
> as entered; the spec's `Mean` is derived from it. Recovering μ by inverting a mean is
> not bit-reversible (13.7 % of arbitrary doubles fail the round trip, D-146), so no code
> path does it.

### 2.3 Why ρ ≥ 1 Means the System Is Unstable

If λ ≥ c·μ, then arrivals come in at least as fast as the system can serve them. Over time, the queue grows without bound — the system never reaches steady state. The analytical formulas assume ρ < 1. **Our simulator must refuse to run if any stage has ρ ≥ 1**, because the results would be meaningless.

> **[VERIFIED — owner ruling, 2026-10-03]** The owner supplied the **complete**
> blank-cell validity table, and it supersedes the fragment circulated during
> 8Q.2. Blank cells are judged **per cell and independently**, and the table is:
>
> | Departure stage | Reception | Screening | Doctor | Valid? |
> |---|---|---|---|---|
> | Screening | filled | filled | — | ✅ valid (patient left at Screening) |
> | Doctor | filled | filled | filled | ✅ valid |
> | Doctor | filled | — | filled | ✅ valid (skipped screening; the `doctor_*` pair vouches) |
> | Doctor | filled | filled | — | ✅ valid (incomplete `doctor_end` stamp; the patient left) |
> | Doctor | — | any | any | ❌ invalid — no recorded entry into the clinic |
> | Doctor | filled | — | — | ❌ invalid — no screening evidence **and** no doctor record |
> | Reception | any | any | any | ❌ invalid — reneging is out of scope (D-008) |
>
> Two facts worth defending. First, **Reception is never forgivable**: a patient
> with no `reception_*` times never entered the clinic, so there is nothing for
> the blank cells to be missing *from* — this is why the earlier reading that
> Reception's blanks were "acceptable" was wrong. Second, **blank `screening_end`
> on a *Screening* departure is still an error**, because that timestamp is the
> sample μ is fitted from: forgiving it discards data rather than recording a
> routing outcome. The whole table is pinned by
> `DataValidatorTests.TheOwnersValidityTable_RejectedRows_AreRefused` — both
> halves, because asserting only the valid half is how the fragment error arose.

> **[VERIFIED — owner clarification, 2026-09-13]** ρ is **per-stage**: ρᵢ = λᵢ / (cᵢ·μᵢ) for stage i. There is **no single whole-network ρ** in a multi-stage model — the traffic intensity is defined only stage-by-stage. λᵢ is derived from the external arrival rate λ₀ and the routing probabilities (e.g., with bypass off, λ_screening = λ₀ and λ_doctor = λ₀·(1 − p_exit); with bypass on, see §1.2 and D-179). The ρ ≥ 1 refusal check uses these routing-derived rates, and the results panel shows ρᵢ for every stage (PRD FR-STAT-6).

---

## 3. Distribution Choices (Viva-Ready Explanation)

### 3.1 Why Exponential for Inter-Arrival Times?
If arrivals are **independent** and **occur at a constant average rate** λ, the **Poisson process** describes them. The time between consecutive arrivals (inter-arrival time) is then **exponentially distributed** with rate λ.

The key property is **memorylessness**: the probability of an arrival in the next minute is independent of how long we've already waited. This matches most real queueing systems well.

**CDF:** F(x) = 1 − e^(−λx)
**PDF:** f(x) = λ·e^(−λx)
**Mean:** 1/λ
**Variance:** 1/λ²

### 3.2 Why Exponential for Service Times?
Exponential service times are a common simplifying assumption (M/M/c models). Real OPD service times often are **not** exponential — they may be lognormal or gamma (many short services, few long ones). Our simulator allows the user to select the distribution, and we fit it from data.

### 3.3 Distributions We Will Offer

| Distribution | Typical Use | Why |
|---|---|---|
| **Exponential** | Inter-arrival, service (default) | Classic M/M/c; simple, memoryless |
| **Normal** | Service (long-run average) | Symmetric; good for aggregated service |
| **Lognormal** | Service (right-skewed) | Common for real service times |
| **Gamma** | Service (flexible shape) | Generalizes exponential; can fit skew |
| **Uniform** | Sanity check / deterministic range | Simple; useful for testing |
| **Poisson** | Arrival *counts* (not times) | If data has counts per interval, not times |

**Excluded for now:** Erlang, Weibull — not mentioned by professor; may add later.

### 3.4 Fitting a Distribution — MLE

**Maximum Likelihood Estimation (MLE)** picks the parameter values that make the observed data most probable. For an exponential distribution, the MLE of λ is:

    λ̂ = 1 / (sample mean of inter-arrival times)

For other distributions (normal, lognormal, gamma), MLE requires numerical optimization; MathNet.Numerics provides built-in fitting.

### 3.5 Chi-Square Goodness-of-Fit (Viva-Critical)

**Purpose:** To test whether the observed data is consistent with the fitted distribution.

**Procedure:**
1. Divide the observed values into **k bins** (bins are auto-selected by the simulator based on sample size — a common rule is `k ≈ √n`).
2. Count observed frequencies `O_i` in each bin.
3. Compute expected frequencies `E_i` using the fitted CDF.
4. Compute the test statistic:
   `χ² = Σ (O_i − E_i)² / E_i`
5. Degrees of freedom: `df = k − 1 − p` where `p` = number of estimated parameters
   (p = 1 for exponential, p = 2 for normal/lognormal/gamma).
6. Compare χ² with the **critical value** from the chi-square table at the chosen significance level (default 5%), or compute the **p-value** directly.
7. **Decision rule:** If p-value < α, reject the fit. Otherwise, fail to reject (fit is acceptable).

**Interpretation caveat (say this in your viva):** "Fail to reject" does **not** mean the distribution is correct — it means we don't have enough evidence to rule it out. Always report the p-value, not just the verdict.

---

## 4. Discrete-Event Simulation (DES) — Viva-Ready Explanation

### 4.1 Why DES?
Time-stepped simulation advances in fixed ticks (e.g., every minute). That wastes computation when nothing happens. **DES jumps from event to event**, keeping a **Future Event List (FEL)** — a priority queue of upcoming events sorted by time. This is efficient and exact.

### 4.2 Event Types in Our Model

| Event | Trigger | Effect |
|---|---|---|
| **Arrival** | Scheduled inter-arrival time elapsed | Create patient; join Reception queue |
| **Reception Service End** | Reception service time elapsed | Move patient to Screening queue |
| **Screening Service End** | Screening service time elapsed | Route patient: exit (`p_exit`) or join Doctor queue |
| **Doctor Service End** | Doctor service time elapsed | Exit patient from system |

### 4.3 Simulation Loop (Pseudo-code)
clock ← 0
FEL ← {Arrival at t=0}
while FEL not empty and clock < horizon:
event ← FEL.pop_earliest()
clock ← event.time
handle(event)
if event is Arrival and clock < closing_time:
schedule next Arrival
if event opened a server:
draw service time from distribution
schedule corresponding Service End



### 4.4 Random Variate Generation

Given a uniform random `U ~ Uniform(0,1)`, we transform to the target distribution using the **inverse CDF**:

- **Exponential(λ):** `X = −ln(U) / λ`
- **Normal(μ, σ):** Box-Muller transform (or MathNet's built-in)
- **Lognormal, Gamma:** MathNet provides samplers directly

The **random seed** (default 42) ensures the same sequence of `U` values → same simulation output every time.

---

### Stage-list ownership on load (Phase 9C, D-236)

> **[VERIFIED — owner ruling 2026-12-15, B-014]** A load adopts the uploaded file's stage **names** in place only when the file's stage count already equals the configured count; it never adopts the **count**. Full count adoption was rejected because it deletes an owner's configuration and contradicts the established mismatch-warning + explicit *Sync stages to data* contract (D-114). The brief's §8 was amended to match; D-236 and D-264 record the ruling. Source: owner ruling 2026-12-15.

## 5. Data & Modelling Assumptions

### 5.1 Time Anchor
- Internally: `t = 0` is the **start of arrival generation** (currently 8:15 AM).
- The simulation clock is in **minutes since t = 0**.
- The UI displays **real clock times** (e.g., "08:42 AM") alongside internal minutes.

### 5.2 Day Length
A "day" begins at t = 0 and ends when **all patients within the daily cap have been served**. Services in progress at 11:00 AM continue to completion.

### 5.3 Closed Days
Friday and Sunday are skipped entirely. The simulator advances from Saturday end to Monday t = 0 with no activity in between.

### 5.4 Departure Stage Column

Each row of input data represents one patient. Columns:

| Column | Meaning |
|---|---|
| `arrival_time` | When the patient arrived (absolute or relative) |
| `<stage>_start` | When service at that stage began |
| `<stage>_end` | When service at that stage ended |
| `departure_stage` | Where the patient exited: `Screening`, `Doctor`, `Reception` |

**Exit probability** (corrected 2026-10-03, D-179):
`p_exit = count(departure_stage = "Screening") / ScreenedPatients`,
where `ScreenedPatients` counts rows that reached the screening decision —
rows with a non-empty `screening_start`, or, on a file that has no
`screening_start` column at all, the legacy population
`departure_stage ∈ {Screening, Doctor}`.

**Bypass probability** (new, 2026-10-03, D-179):
`p_bypass = count(bypass rows) / count(all arrivals)`,
where a bypass row is one that reached a Doctor with **no** screening record.
On the real clinic capture (`opd_collection_28_sep_2026_1.csv`: 109 arrivals,
17 bypass, 92 screened, 88 Screening exits, 21 Doctor visits) this gives
**p_bypass ≈ 0.156** and **p_exit = 88 / 92 ≈ 0.956**. The project's earlier
documents carried **0.185** (17 / 92), which divided by the *screened* count
while calling it a fraction of arrivals — the two conventions are not
interchangeable, and the stale figure is the one that reads like a percentage
of everyone who walked in.

> **[VERIFIED — implemented 2026-10-03, Phase 8Q.2, D-179]** Both rulings below were
> carried as `[UNVERIFIED]` through 8Q.1 and are now **implemented and tested**
> (`PreprocessTests`, `BypassRoutingTests`, `BypassCoordinatorTests`), with
> `FR-DATA-6` amended and `FR-DATA-14` / `FR-SIM-11` added at PRD **v1.8.0**.
> One detail the ruling did not pin, decided here and recorded as **D-179**: the
> screened denominator is read from the **rows** where the `screening_start`
> column exists (a blank cell means "not screened"), and detection of the
> bypass population is **gated on that column being present** — a file with no
> `screening_start` column predates the schema, cannot answer the question, and
> keeps the legacy denominator rather than being reinterpreted as all-bypass.

> **[VERIFIED — owner clarification, 2026-09-13]** ρ is **per-stage**: ρᵢ = λᵢ / (cᵢ·μᵢ) for stage i. There is **no single whole-network ρ** in a multi-stage model — the traffic intensity is defined only stage-by-stage. λᵢ is derived from the external arrival rate λ₀ and the routing probabilities (e.g., λ_screening = λ₀, λ_doctor = λ₀·(1 − p_exit)). The ρ ≥ 1 refusal check uses these routing-derived rates, and the results panel shows ρᵢ for every stage (PRD FR-STAT-6).

---

### 5.5 Current Data Format (for Wednesday's Demo)
- One service stage only (Screening).
- Columns: `arrival_time`, `screening_start`, `screening_end`, `departure_stage`.
- All rows exit at `departure_stage = "Screening"` → `p_exit = 1.0`.
- The engine and loader will be built to **support N stages generically**, so refactoring to add Reception/Doctor columns later is a **config change, not a rewrite**.

> **[VERIFIED — owner clarification, 2026-09-13]** Demo target (2026-09-16): load the sample data → fit distributions (MLE) → chi-square goodness-of-fit → run a single Screening-stage (M/M/2) simulation via the CLI/engine path. The GUI is **not** required for this demo. Engine is N-stage generic from day one.

### 5.6 Rate-Wise vs Mean-Wise Input
Users may provide parameters as:
- **Rate-wise:** λ, μ (events per minute)
- **Mean-wise:** 1/λ, 1/μ (minutes per event)

The UI has a **toggle** so the user declares the mode **before** uploading. The loader validates consistency (e.g., if user says rate-wise but mean is > 1 for a service, that's a mismatch for typical OPD — warn, don't block).

**Manual λ override:** The user may enter λ manually. When this happens, the simulator:
1. Still runs fitting on the data.
2. Shows **both** the fitted distribution and the manual entry side by side.
3. Runs chi-square on **both** for comparison.
4. Uses the **manual λ** in the simulation (manual takes precedence).

### 5.7 Utilisation: Historical vs Simulated, Stage-Level vs Per-Server

**Two sources:**
1. Historical utilisation — derived from uploaded data. Per-server requires
   server-ID columns; without them, only stage-level is possible.
2. Simulated utilisation — computed by the engine. ALWAYS per-server,
   because the engine assigns patients to servers itself.

**Two granularities:**
- Stage-level: sum of all server busy times / (c × operating time).
- Per-server: each server's busy time / operating time.

**Relationship:** util_stage = mean(util_server_1, ..., util_server_c).
The mean can hide imbalance.

**Assignment policy (simulation):** random among idle servers — see
DECISIONS.md entry for rationale.

**Operating time (denominator):** time from the day's **first arrival** to
its **last service end**, identical for historical and simulated values. A
fixed 8:15–11:00 window would let close-time overtime push utilisation
toward (and past) 1, so it is rejected (Decision D-018).

### 5.8 Arrival Variability Is a Property of the Run, Not an Assumption

From Phase 8V (D-211) the inter-arrival distribution is configurable and the
engine samples it. Ca² is therefore read from the run's own
`DistributionSpec`, never assumed: Gamma shape k gives `1/k`, Lognormal σ
gives `e^{σ²} − 1`, Uniform half-width a around mean m gives `a²/(3m²)`,
Deterministic gives 0, and Exponential (or its synonym Poisson) gives 1.

Two consequences the reader must hold together:

- A configured family is what the engine sampled, not a label attached to a
  fit. If the form says Gamma, the run drew Gamma gaps, and the analytical
  model must be one whose assumptions accept that (M/G/c and G/G/c do; M/M/c
  does not).
- A Normal arrival process is truncated at zero by rejection
  (`NextPositiveArrival`), so its realised Ca² is slightly below the
  configured value. The analytical inputs use the configured value and the
  report names the family; nothing refits the sample.

> **[VERIFIED — implemented 2026-11-07, Phase 8V, D-211/D-212]** The
> exponential path is still the default and is bit-identical to every
> pre-8V run, including the D-054 seed-42 baseline.

**Imbalance flag (simulated source — implemented 6c.4):** flag a server when
|util_server − stage mean| > 0.15. Shown as an amber bar in the Results
per-server utilisation widget, with the gap in the tooltip
("Above/Below average by …"). The stage mean is `StageUtilisation`, which the
engine defines as the mean of its per-server utilisations (D-121).

> **[VERIFIED — owner, 2026-09-17]** Two imbalance rules coexist by owner
> decision ("keep both, document the distinction"): **PRD FR-STAT-7 keeps
> max − min > 0.15 as the standing analytical definition** (stage range);
> the Results **per-server utilisation widget** instead flags
> |util − stage mean| > 0.15 (owner's 6c.4 decision message, D-121) — a
> per-server visual variant, because max−min only ever contrasts the two
> extreme servers of a stage and cannot say *which* of the others deviate.
> The historical per-server source was not implemented (the sample data has
> no server-ID columns), so the widget flag applies to simulated engine runs
> only, on the Results tab (run-derived figure — AGENTS §16.12).

> **[UNVERIFIED — assumption, 2026-09-13]** Blank cells inside an optional
> server-ID column: where the patient WAS served at that stage, a blank
> server cell is a **data-quality warning** and the row is excluded from
> that stage's per-server calculation; where the patient was NOT served at
> that stage (e.g., exited at Screening → no `doctor_server`), the blank is
> **expected** and excluded silently.

> **[VERIFIED — 2026-09-16 — D-112 supersedes D-100]** A blank per-stage
> "Service rate μ (per server)" field means *use the fitted value*. This
> assumption is now **implemented without a per-row field at all**: Phase 5d
> removed the editable μ from the Stages rows (topology only — name +
> servers). Rates come from the single **Parameters** comma list (applied in
> stage order; blank entries use the fitted value) or from the loaded data,
> reflected by each row's read-only "(from data)" / "(manual)" / "(no
> source)" label. This matches the Section-3 λ/μ override pattern exactly, so
> D-100's "blank means fitted" intent is preserved with one canonical entry
> point (D-112).

> **[VERIFIED — owner A′, 2026-09-18 — D-128 / Phase 7C]** Configuration now
> has **two explicit paths**, chosen by the top-level **Data source** dropdown:
> **Fit from an uploaded data file** (default) or **Enter parameters manually**.
> In manual mode the per-stage **Service rate μ (per server)** field is
> re-introduced and is the single entry point; the Parameters comma list is
> hidden. In fit mode the comma list remains the bulk override and the
> per-stage field appears only for a stage the data does not cover. **Precedence
> in fit mode: fitted rate → comma list → per-stage fallback** (a fitted rate
> wins — this reverses 5d.1's manual-over-fitted order). **Start is a
> completeness gate**: it stays disabled until the chosen path is complete, and
> a banner names the missing input; the coordinator's run-time μ refusal is
> retained as defence in depth but is no longer GUI-reachable (D-128,
> supersedes the 5d.1 "runnable in principle" contract).

---

## 6. Visual Output Analysis

Charts are the standard way to communicate simulation results. For our
project, they serve three purposes:

1. **Input validation** — a histogram with the fitted PDF overlaid shows
   instantly whether the chosen distribution is plausible. If the fit is
   bad, you can see it before reading the chi-square p-value.

2. **Bottleneck identification** — a per-stage utilisation bar chart
   makes the bottleneck stage visually obvious. Combined with per-stage
   ρ, this is the single most informative output for a clinic manager.

3. **Behaviour over time** — a queue-length line chart shows whether the
   system reaches steady state or grows (a sign of instability that the
   ρ check should already have caught).

The simulator uses LiveCharts2. Charts are a presentation layer: the
underlying numbers are always available in the metrics table, so a
chart failure never blocks the results.

> **[VERIFIED — 2026-09-17, Phase 6C complete]** The chart suite landed in
> Phase 6C in two groups by data source, and a figure appears on exactly one
> tab (AGENTS §16.12): the **Input** tab (data-derived) holds the
> inter-arrival / per-stage-service histograms with the fitted-PDF overlay and
> the paired chi-square observed-vs-expected bars — both built from the
> verdict's own bins, never recomputed (D-118); **Results** (run-derived)
> holds the per-server utilisation bars (D-121), the queue-length-over-time
> lines (min-max decimated to ≤ 2000 pts, D-122) and the one-stage
> waiting-time histogram (D-123). The M1 collector supplied per-server busy
> times + per-stage `QueueLengthSeries` + `WaitingTimeSamples`, and M2
> supplied binned data + fitted PDF points, so no engine rework was needed.
> The 6C completion gate is D-124 (Phase 6c.6).
>
> **[VERIFIED — 2026-10-03, Phase 8Q.4, D-184]** The **event trace is always
> visible** and is **not** a toggleable widget. It sits in its own grid row *below*
> the scrolling results body, with a 240 px ceiling and its own internal scrollbar.
> The reasoning worth keeping: as the last card *inside* the scrolling list it was
> one scroll away from not existing, and "always visible" was a default value
> rather than a property of the layout — so any future widget added below it would
> have re-broken it silently. A trace you have to scroll to find is a trace that was
> not read. See `VIVA_ANSWERS.md` for the Q&A form.
>
> **[VERIFIED — 2026-09-18, Phase 7D]** The data-derived charts and the data
> upload/preview UI now share one **Input** tab (tab 2 of four:
> Simulation | Input | Token Generator | Help). The Simulation tab's former
> "1 · Data" section is a status strip linking to it, and the data preview is
> no longer a Results widget. The tab/content split is unchanged in meaning:
> data-side content on Input, run-side content on the Results panel
> (D-130..D-134).

---

## 7. External Tooling — SPSS

SPSS is used **outside** the simulator for:
1. **Input analysis:** Fitting distributions independently to confirm MathNet.Numerics results.
2. **Output analysis:** Confidence intervals, ANOVA, regression across scenarios.
3. **Validation:** Cross-check chi-square p-values and parameter estimates.

It is **not** integrated into the simulator. In the viva, frame it as: *"SPSS was used as an independent statistical workbench; our simulator reimplements the core tests for self-containment."*

---

## 8. Validation Strategy

| Check | Method |
|---|---|
| **Unit correctness** | Unit tests for each class (queue, server, RNG). |
| **Model verification** | Event log trace — walk through a 5-patient example by hand. |
| **Analytical validation** | Compare simulator output against M/M/c formulas for exponential parameters. Report % error. |
| **Stability check** | Refuse to run if ρ ≥ 1 at any stage. |
| **Utilisation sanity** | Assert 0 ≤ utilisation ≤ 1 at all times. |
| **Data validation** | Reject dirty data; report specific issues. |
| **SPSS cross-check** | Manual comparison of fitted parameters and chi-square results. |

---

## 9. Glossary (Viva Quick-Reference)

- **DES** — Discrete-Event Simulation
- **FEL** — Future Event List
- **MLE** — Maximum Likelihood Estimation
- **ρ (rho)** — Traffic intensity
- **p_exit** — Probability a patient exits after Screening, out of the patients who were **screened**
- **p_bypass** — Probability a patient skips Screening and goes straight from Reception to the Doctor, out of **all** arrivals
- **λ, μ** — Arrival rate, service rate
- **Balking** — Customer refuses to join a long queue (out of scope)
- **Reneging** — Customer leaves before being served (out of scope)

---

## 10. References

1. Law, A.M. & Kelton, W.D. (2000). *Simulation Modeling and Analysis*. McGraw-Hill.
2. Banks, J. et al. (2010). *Discrete-Event System Simulation*. Pearson.
3. Gross, D. & Harris, C.M. (1998). *Fundamentals of Queueing Theory*. Wiley.
4. MathNet.Numerics documentation: https://numerics.mathdotnet.com/
5. Avalonia UI documentation: https://docs.avaloniaui.net/

## Phase 8Q.5 findings — table structures in the Results panel (2026-10-03)

**[VERIFIED] "Which tables lack serial numbers" was the wrong question.** The
deeper defect was that `grep -c 'HorizontalAlignment\|TextAlignment'
src/OpdSimulator.App/Views/ResultsPanel.axaml` returned **0**. No cell in the
whole panel declared an alignment, so 17 numeric columns across four tables were
left-aligned. Adding serial columns without fixing alignment would have produced
tables that look numbered and still cannot be compared down a column.

**[VERIFIED] Two of the seven audit targets were not tables.**

| Target | What it actually is |
|---|---|
| Overview metrics | `ItemsControl` → Grid `170,*`, **no header row** — a label:value list. Serial numbers do not apply. |
| Per-server utilisation | `ItemsControl` of **pre-formatted monospace strings** faking columns with `string.Format`. Converted to a real table. |
| Chi-square | Real `Grid`, 6 columns. Serial column added. |
| Per-stage / Performance Measures | Real `Grid`, 10 columns, `#` already present (8Q.3). |
| Data preview | `ListBox` + `VirtualizingStackPanel`; cells are a horizontal `StackPanel` of positional `Width` doubles. **No row numbers at all**, despite the brief stating otherwise. |
| Calculations dialog | Code-built `Auto,*` Grid in `CalculationsDialog.axaml.cs:113`, hosted by an empty `<ContentControl x:Name="RowsContainer"/>`. A label:value list. |

**[VERIFIED] `CollapsibleSection` takes exactly one content child.** Adding a
header `Grid` and a rows `ItemsControl` as siblings produces `AVLN3000`
("multiple assignments to the property Content"). They need a `StackPanel`.

**[VERIFIED] Headless Avalonia cannot measure text alignment from control
bounds.** Every cell is stretched to its column, so cell rectangles coincide
whether the text inside is left- or right-aligned. An alignment test must assert
the declared `TextAlignment`, or it passes over the defect. Relatedly, Avalonia's
default `TextAlignment` is `Start`, not `Left` — so "left-aligned" columns need
an explicit `Left` for the requirement to be readable in the XAML.

**[VERIFIED] A collapsed `CollapsibleSection` realises no rows.** Any test
asserting on the per-server table must expand it and assert the expansion took
effect, or every assertion passes vacuously over zero rows (D-169).

**[VERIFIED — owner ruled 2026-10-03]** The per-stage serial header is `#`
(FR-UI-34, signed off) while the three tables added in 8Q.5 used `No.` (the 8Q.5
brief). The owner unified all of them to **`#`**, on the grounds that the split came
from their own two prompts rather than from the implementation, so no requirement
is amended. All three serial tests assert `#`. See D-188.

**[VERIFIED — pre-existing defect, not fixed here]**
`DataPreviewTable` computes `RowBackground`, `RowBorderBrush` and
`RowBorderThickness` per row (`Controls/DataPreviewTableModels.cs:101-112`) but
its `DataTemplate` (`Controls/DataPreviewTable.axaml:53-74`) binds **none** of
them, so the FR-UI-17 invalid-row treatment is constructed and discarded. The
data path is live (`InvalidRows` is exposed and consumed); only the rendering is
missing.


## Phase 8Q.6 findings — the data preview's invalid-row treatment (2026-10-03)

**[VERIFIED] `PreviewRow` was never wrong.** It has computed `RowBackground`,
`RowBorderBrush` and `RowBorderThickness` for an invalid row since D-080
(2026-07). The `DataTemplate` bound none of them, so a rejected row rendered
identically to a good one: no red border, no icon, no reason. The treatment was
built and thrown away at render time.

**[VERIFIED] FR-UI-20 read `[x]` with a green test that could not have caught this.**
Its test column names `DataPreviewStoreTests`, which covers the store — which rows
the validator rejected, and why. The data path was thoroughly tested and the
rendering path was not tested at all. A requirement marked complete on evidence
that never touched the defect is the generalisable failure here, not the missing
binding.

**[VERIFIED] An in-memory assertion would have passed against the broken control.**
`Assert.Equal(3, rows[1].RowBorderThickness.Left)` is green before and after the
fix, because the value was always correct. Every new test reads the realised
`Border` instead. Same shape of mistake as D-185: observing the value rather than
the location.

**[VERIFIED] The cells are positional fixed widths, so an in-row icon must not be
a strip element.** `ComputeWidths` assigns each column a pixel width shared by the
header `Button` and every cell; an icon inside the cell `StackPanel` would shift
that row's columns right and break alignment with the headers. A fixed-width
leading gutter plus a matching header spacer keeps every row's columns aligned.

**[VERIFIED] Collapsing the icon with `IsVisible` reintroduces the same shift.**
A hidden element leaves an auto-sized slot at zero width. `IssueGlyph` returns
`string.Empty` for a valid row and the width is forced from outside instead.

## Phase 8T findings — why the third session's screening queue reached 28 (2026-10-04)

The owner ran `Days = 4` from a **Saturday** start and asked why the third
simulated day had a screening queue of 28 when the first two had 8 and 7. The
log is `logs/app-20261004.log`, last run at line 10062.

**[VERIFIED] The run.** Stages `Screening(c=2, μ=0.280) → Doctor(c=3, μ=0.106)`,
`λ₀ = 0.794117647`, seed 42, `days = 4`, `cap = 85`, start **Saturday**, window
08:15–11:00.

**[VERIFIED] "Day 3" was the fourth calendar block.** Sat, **closed Sun**, Mon,
Tue. The engine's `StopTime = (generatorDays − 1) × 1440 + 165` assumed the
fourth block was open, so the run's fourth block (Wednesday) was truncated at the
165-minute mark, and the per-session series carried an entry per **block** — so
Sunday contributed a `0` backlog and a `0.0` drain that entered every average.
That is FR-SIM-12 / D-199, and it is the first thing 8T fixes.

**[VERIFIED] The 28 is consistent with the configured model, not evidence of an
arithmetic defect.** Under the cap the effective screening arrival rate is
`85 ÷ 165 = 0.515`/min against a capacity of `2 × 0.28 = 0.56`/min, so
`ρ ≈ 0.92`. A near-critical M/M/2 has a **heavy tail**: the mean number in
system is under 1, while `P(N > 10)` is roughly 0.4. A peak of 28 on one
session out of three is what ρ = 0.92 predicts; the mean queue length reported in
the metrics table (~1) and the peak queue in the trace (28) are both correct and
measure different things. Defensible line for the viva: *"a near-capacity
multi-server queue has a long right tail, so the peak is far above the mean —
which is exactly why the backlog metric exists alongside the average."*

**[VERIFIED] What makes the sessions differ from each other.** λ, μ and the seed
are identical for all three, so the difference is the arrival realisation plus
whatever backlog the previous session left behind (D-191). Expected arrivals per
session are `0.794 × 165 ≈ 131` (sd ≈ 11 under Poisson), and the cap truncates
screening-bound admissions at 85 — so the session that starts with residual
backlog compounds: a stage at ρ = 0.92 recovers slowly, and a slow session hands
the next one a head start it did not ask for.

**[VERIFIED — pre-existing modelling wart, still open after 8T.1]** Arrivals are
generated across the **whole 1440-minute block** and rejected outside the
165-minute window: 3,201 of 3,524 arrival events (91 %) in this run were refused,
and they are interleaved with the rows the trace is read from. 8T.1 changes which
days are generated, not how a day's arrivals are drawn, so the wart survives it.
The fix — draw arrivals only inside the opening window — is **not** cosmetic: it
changes the RNG stream and therefore every published result, so it needs the same
like-for-like hash discipline as D-189 rather than landing inside a display phase.
Recorded as an open candidate, not scheduled.

**[VERIFIED] What this rules out.** No evidence of a queue leak, a double-counted
patient, a wrong ρ or a wrong cap: the fourth session was merely cut short, the
per-session averages were diluted by one empty session, and the 28 is the model
working. The fix list is therefore 8T.1 (sessions), 8T.2 (per-session figures so
the difference between sessions is *shown* rather than inferred) and 8T.4 (the
rejected-arrival note, so the 3,201 are accounted for).

**[VERIFIED] G/G/1 has no simple exact steady-state mean formula (Phase 9Q,
D-246).** The two-moment Allen–Cunneen / Kingman expression used by Core is exact
for M/G/1 when `Ca² = 1` (Poisson arrivals) and asymptotically correct in heavy
traffic, but it is a heuristic for general G/G/1. The Theory tab therefore says
"approximation" next to the answer and omits P(wait), which needs arrival-epoch
information beyond `Ca²` and `Cs²`. Sources consulted: Whitt (Columbia), Adan &
Resing (TU Eindhoven), MIT 6.263 lecture notes.

**[UNVERIFIED] Owner's 2026-11-18 phrase "give user ability to manage sigma and other variables" was interpreted as two more spread entry forms — standard deviation (σ) and squared coefficient of variation (C²) — alongside the existing CV, variance and second moment (D-247).** Rationale: σ is the textbook parameter the user wants to type directly, and C² is the quantity that actually appears in the Pollaczek–Khinchine and Kingman formulas. This does NOT change which models are offered or any formula. Owner confirmation still needed; if a different variable was meant, add it as another entry form rather than replacing these.

**[VERIFIED — implementation fact, Phase 9Q.2, 2026-11-18, D-248]** The solution's only configured NuGet source is `https://api.nuget.org/v3/index.json`; all 133 resolved packages were hash-matched against the NuGet catalogue and carry signature metadata, and each direct package ID maps to a recognised upstream project (Avalonia, MathNet.Numerics, LiveCharts2, CsvHelper, ClosedXML, Serilog, CommunityToolkit.Mvvm, xunit). No C# `using` or XAML `xmlns` in `src/` or `tests/` references an unrecognised namespace. `dotnet list "$PWD/OpdSimulator.sln" package --vulnerable --include-transitive` reports no vulnerable packages after the D-248 pins.

**[VERIFIED — implementation fact, Phase 9Q.2, 2026-11-18, D-249]** The Theory tab holds exactly three single-server models (M/M/1, M/G/1, G/G/1) in answer-key mode, and all comments in its six source/test files were removed. Two false behaviours the comments had obscured were corrected rather than merely reworded: the Variability caption now names all five entry forms for every model, and an inline validation error waits for explicit blur **and clears immediately when the value is corrected** (FR-UI-17). The only `//` sequences remaining in those files are the two XAML namespace URLs, which are URI syntax rather than comments.

**[VERIFIED — owner ruling + implementation fact, Phase 9Q.3, 2026-11-18, D-250]** Mean-wise is an *input convention*, not a second queueing model. `AnalyticalModels.TryCompute` remains the single arithmetic authority; the App inverts each typed mean to a per-minute rate and shows that inversion in the worked substitution before evaluating it. For λ = 0.5/min and μ = 0.8/min typed as means 2 and 1.25, ρ reads `(1 / 2) / (1 / 1.25) = 0.5 / 0.8 = 0.625`. The λ/μ fields relabel to "Mean inter-arrival time 1/λ" / "Mean service time 1/μ" with unit `time`; the formula sheet stays in rate notation. Rate-wise output is byte-for-byte unchanged and the two modes give the same physical answer (existing `RateWiseAndMeanWise_SamePhysicalInputs_GiveTheSameAnswer` still passes). Owner ruled on 2026-11-18: keep one canonical formula set, show the inversion step.

## Phase 8Z findings — the FEL always drains; the histogram's problem was binning (2026-11-19)

**[VERIFIED] A GUI run never leaves a patient queued at the run end.** `RunCore`
loops `while (fel.Count > 0)`. Arrivals stop at the close, but every busy server
has a pending service-end event, so the loop cannot terminate until the system is
empty. A patient queued at minute 165 is served during the drain and sampled at
service start with the full wait. The earlier claim that the histogram "omits the
longest waits" was therefore wrong for every GUI run; the visible problem was
binning (16 equal-width bins over `[min, max]`, with one outlier flattening the
non-zero waits), corrected in D-224.

**[VERIFIED] `trace --patients N` is the only production early-stop caller.**
`maxCompletedPatients` is passed only by `TraceCommand` (`horizonMinutes:
10_000`); `SimulationCoordinator.Run` supplies a trace sink but no cap, so even
DiagnosticTrace mode drains. `StageMetrics.UnfinishedWaitSamples` is therefore
empty for every app run and non-empty only for capped trace runs. The engine work
in 8Z is a correctness guarantee for those runs and a guard against a future
stop mode — not the fix for the histogram the owner saw.

[VERIFIED] 2026-12-21 Owner confirms the existing per-stage ρ ≥ 1 refusal, with live feedback. Work on local feauture/ui-enhancement only.

[VERIFIED] 2026-12-21 Owner supplied the display name Syed Zayan Ali.


[VERIFIED] 2026-12-21 Owner screenshots show Screening G/G/1 at ρ = 1.485 and a stale missing-server message with G/G/2. Changing focus did not clear it.

[VERIFIED] 2026-12-22 Owner requests 1–3 stages, priority scheduling, sample CSV, calculations and a PDF. Existing queue capacity is unlimited; the existing admission gate is the blocking mechanism. Travel delay and reassignment are not currently configured.

[VERIFIED] 2026-12-22 Owner supplied logo set and requested live network. Patient priority remains stable across the network; each stage chooses its discipline.

[VERIFIED] UI-283 Git records engine and integration work by Taha Hassan and priority and dashboard work by Syed Zayan Ali. [UNVERIFIED] Four other member domains need team confirmation.

[VERIFIED] C07 Diagnostic mode has no calendar admission gate. B04/B05 the final service event differs from the requested horizon.
[UNVERIFIED] B01 original failing key and B07 exact cause. QA-Recheck-Files.zip unavailable.

[VERIFIED] UI-285 Rounded journey endpoints can coincide even during a positive short wait. Geometry and queue statistics use the original times.

[VERIFIED] 2026-12-23 UI-286 Windows Release benchmark against c25bcc3. Continuous 100000-minute FIFO, seed 42, 0.5 arrivals/minute, 0.8/0.8/0.6 service rates, 1/1/2 servers, screening exit 0.4, no trace sink. Two isolated batches per version in alternating order, one warmup and five timings per batch. Medians 685 and 964 ms before, 168 and 189 ms after. Current-thread allocations 324.0 MB to 101.1 MB. Identical patient record hashes for 50,269 patients, mean wait 4.400077174626593. These figures exclude the UI and exports.

[VERIFIED] UI-287 The network validation guard checks exponential external arrivals and each upstream service family. It cannot infer downstream Poisson arrivals from the external rate alone.

[VERIFIED] UI-288 Stage.cs assigns server IDs from zero independently within each stage. The chart matches ServiceInterval stage and server pairs.

[VERIFIED] UI-289 Validation must check Start eligibility before building parameters. Invalid manual lambda can otherwise reach execution.

[VERIFIED] REL-290 Windows x64 isolated executable responded without companion files. Delivery directory is ignored by Git.
[VERIFIED] VID-291 Historical sample 109 records. Seed 42 generated 151, completed 85 and blocked 66. Gamma fit rejected by chi-square.

[VERIFIED] UI-292 Results use recorded topology and setup family codes. The arrival code describes the external stream.

[VERIFIED] UI-293 Clear All must reset verification independently of dashboard state.

[VERIFIED] UI-294 The first markdown heading is selected on F1. The 20-visit sample has 26 waiting and 150 service minutes.

[VERIFIED] REL-295 Seed 42 through 51, one vs two receptionists. Mean Wq 3.9143 vs 0.3168 minutes under cap 85.

[VERIFIED] REP-297 Collected data differs from earlier walkthrough. The 130-cap study used 109 observed visits and ten runs, mean wait 1.290 minutes.

[VERIFIED] User identified Frontend and QA as evaluation responsibilities. Use collected CSV with 130 cap for this demo.

[VERIFIED] DOC-299 Ctrl+O opens preset management in MainWindow.axaml.cs. Input provides file upload.

[VERIFIED] FIT-301 uses chi-square non-rejection at the configured alpha. Minute-resolution observations may contain ties; the existing continuous-fit test does not model timestamp rounding. Source: existing parser and chi-square implementation.

[VERIFIED] DATA-302 is synthetic demonstration data, seed 42. The collected CSV is unchanged. CLI exponential p-values are 0.3699, 0.7449, 0.2956 and 0.8016 for arrivals, reception, screening and doctor.

[VERIFIED] FIT-304 Windows integration check at alpha 0.05 with 1/2/3 servers. Collected file selected Exponential arrivals and Gamma services. Regenerated seed-42 synthetic 120 selected Exponential for all four series. The older exponential-arrivals file had no automatic service fits. The retained defaults are fallback settings.

[VERIFIED] FIT-307 CLI JSON retains logLikelihood and chi-square results. Consumers of the removed aic property need to update. Verified with sample_3stage_gof.csv.
