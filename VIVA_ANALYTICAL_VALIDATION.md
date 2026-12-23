# Viva Sheet — Analytical Validation (Results Widget)

## 1. What it is

The **Analytical validation** widget on the Results panel is an independent
**theory check of the simulation engine**. After a run, it compares the
simulated per-stage performance numbers with **closed-form queueing formulas**
computed from the same `λ`, `μ`, `c` and distribution shapes.

It answers: **“Does the simulator behave like queueing theory says it should?”**

It is **not** the input chi-square (which checks whether the uploaded data fits
a distribution) and **not** the Simulation verification chi-square (which checks
whether generated output matches the configured distribution). This widget
compares **performance metrics** — waiting time and queue length — against
mathematical queueing models.

It is a reporting/verification aid only. It is not part of the simulation
engine and never changes a run.

## 2. Requirement it fulfils

- **FR-STAT-5** in `docs/PRD.md`: automatic comparison against closed-form
  analytical results with a **model selector**:
  - `M/M/c` — Erlang-C, **exact**
  - `M/G/c` — Allen–Cunneen approximation; for `c = 1` exactly Pollaczek–Khinchine
  - `G/G/c` — Allen–Cunneen approximation; for `c = 1` Kingman/two-moment
    approximation (exact when `Ca² = 1`)
- Each model must state/enforce its own applicability; `Ca²` comes from the
  configured arrival distribution and `Cs²` from each stage's configured
  service distribution (never assumed or refitted from output).
- If a model does not apply, the table stays **empty** and names the reason and
  an applicable alternative.
- The widget offers **Run steady-state validation (100,000 min)**, which runs
  the current configuration for the steady-state horizon without replacing the
  clinic-day results on screen.
- Related decisions: **D-137** (100,000-minute steady-state guard), **D-208**
  (three models built on one Erlang-C base), **D-157** (use configured specs,
  not a refit), **D-212/D-214** (per-model applicability and dedicated run).

Code: `Core/Analytics/AnalyticalModels.cs`,
`App/Services/AnalyticalValidationService.cs`,
`App/ViewModels/AnalyticalValidationViewModel.cs`, Results panel widget.

## 3. What problem it solves

Without it, the simulator could produce plausible numbers that are silently
wrong because of a bug or a modelling mistake. This widget gives an
**independent mathematical reference**: if the engine’s simulated average wait
and queue length agree closely with Erlang-C (or the selected model) for the
same inputs, that is evidence the engine implements queueing logic correctly.

**Δ%** reported for each stage:

```
Δ% = 100 × |simulated Wq − analytical Wq| / max(analytical Wq, 1e-6)
```

A small Δ% (a few percent on a long run) means agreement. It is evidence, not
proof — especially for M/G/c and G/G/c, which are approximations.

## 4. How it works — step by step

1. **Take the completed run** and its per-stage inputs:
   `λ_i` (effective arrival rate into the stage), `μ` (service rate per
   server), `c` (number of servers), plus the configured arrival/service
   distribution specs for `Ca²` and `Cs²`.
2. **Check applicability before doing arithmetic** (`TryCompare`):
   - **Steady-state horizon:** requested arrival window must be at least
     **100,000 simulated minutes** (about 70 continuous days). A normal
     165-minute clinic day is transient, so it is refused with an explanation.
   - **Stability:** every stage must have `ρ_i = λ_i / (c_i μ_i) < 1`.
   - **FIFO only:** priority scheduling on non-FIFO stages is refused — Erlang-C
     assumes FCFS.
   - **No calendar/cap transients:** calendar admission, drain, and daily caps
     are refused; use the dedicated steady-state diagnostic run.
   - **Multi-stage network:** requires Poisson inflow at every stage, i.e.
     exponential arrivals and exponential service at upstream stages. Only
     under a feed-forward Jackson / M/M/c network does Burke’s theorem
     guarantee that departures from each stage are Poisson, so each stage can
     be analysed independently with its own `λ_i`.
   - **Per-model distribution checks:**
     - `M/M/c`: exponential arrivals **and** exponential service at every stage.
     - `M/G/c`: exponential arrivals; any service variability.
     - `G/G/c`: no distribution requirement (single stage); for multi-stage
       upstream Poisson-inflow requirement still applies.
   - If any condition fails: **no table** — a named refusal explains why.
     “A comparison made under violated assumptions is worse than no
     comparison.”
3. **Compute closed-form reference per stage** (`AnalyticalModels.TryCompute`).
   All three models start from exact M/M/c and scale `Wq`:
   - M/M/c: scale = `1`
   - M/G/c: scale = `(1 + Cs²) / 2`
   - G/G/c: scale = `(Ca² + Cs²) / 2`
   where `Ca² = Var(arrival)/mean²`, `Cs² = Var(service)/mean²`
   (Exponential = 1, Deterministic = 0, Gamma = 1/k, etc.).
   Then `Lq = λ·Wq`, `W = Wq + 1/μ`, `L = λ·W`.
4. **Compare with simulation**: one row per stage with simulated wait vs model
   wait, simulated queue length vs model queue length, and Δ%. Changing the
   model dropdown re-evaluates the retained run without rerunning the engine.

## 5. The formulas behind the exact M/M/c model

With `c` parallel servers, one shared unlimited queue, Poisson arrivals `λ`,
exponential service `μ`, FCFS, steady state `ρ = λ/(cμ) < 1`:

```
offered load a = λ / μ

P0 = [ Σ(k=0..c−1) aᵏ/k!  +  aᶜ / (c!(1−ρ)) ]⁻¹

P(wait) = Erlang-C = [ aᶜ / (c!(1−ρ)) ] · P0

Lq = P(wait) · ρ / (1−ρ)
Wq = Lq / λ
W  = Wq + 1/μ
L  = λ·W = Lq + a
```

For `c = 1` (M/M/1): `Lq = ρ²/(1−ρ)`, `Wq = ρ/(μ−λ)`,
`W = 1/(μ−λ)`, `L = ρ/(1−ρ)`.

Little’s Law: `L = λW` and `Lq = λWq`.

## 6. Why is exact validation only for M/M/c?

- **Memorylessness makes the maths exact.** With exponential inter-arrivals
  and exponential service times, the number of patients in an M/M/c queue is a
  birth–death Markov chain. Its steady-state balance equations solve exactly
  and give the Erlang-C formulas. That is why M/M/c is the exact reference.
- **General distributions lose that exact structure.** M/G/c and G/G/c have
  no simple exact closed form for `c > 1`; the widget uses standard
  **Allen–Cunneen approximations**, scaling the Erlang-C wait by variability
  terms. They are approximate evidence, not exact answers. (For `c = 1`,
  M/G/1 reduces to exact Pollaczek–Khinchine; G/G/1 is Kingman’s
  approximation, exact when arrivals are Poisson, `Ca² = 1`.)
- **Multi-stage decomposition needs Poisson at every stage.** A downstream
  stage sees the upstream stage’s departure stream. Only for M/M/c queues does
  Burke’s theorem guarantee that departures are Poisson with the same rate.
  If an upstream stage has non-exponential service/arrivals, the next stage’s
  input is not generally Poisson and a per-stage Erlang-C comparison is
  unjustified. That is why the network comparison is strictest for M/M/c.
- **Other assumptions also matter:** FIFO discipline, unlimited queue, no
  abandonment/renumbering, infinite population, steady state (`ρ < 1`), and no
  transient calendar/cap effects. Violating these is why the widget refuses
  rather than showing a misleading table.

## 7. How the steady-state button works

The normal clinic run is one 165-minute operating session, which starts empty
and drains at close — **transient**, not steady state. The widget therefore
offers **Run steady-state validation (100,000 min)**:

- Copies the current configuration, keeps the same seed and distributions,
  switches to DiagnosticTrace mode, sets horizon `100,000` minutes, no daily
  cap/calendar.
- Runs that long simulation in the background, fills the comparison table,
  and **leaves the Results panel showing your original clinic-day run**.
- Shows a progress line while running and disables the button until it
  finishes.
- If the current configuration violates model assumptions, it prints the exact
  refusal reason instead of numbers.

## 8. 30-second viva script

> “Analytical validation is the Results widget that implements FR-STAT-5. It
> takes the finished run’s per-stage λ, μ, c and compares simulated average
> wait and average queue length with closed-form queueing theory. M/M/c uses
> exact Erlang-C; M/G/c and G/G/c use Allen–Cunneen scalings on the same
> Erlang-C base, with Ca² and Cs² taken from the configured distributions, not
> from a refit. It checks assumptions first — steady-state horizon of 100,000
> minutes, ρ < 1 everywhere, FIFO, no calendar transients, and exponential
> arrivals/upstream service for multi-stage networks — because those are
> needed for the formulas to be valid. If assumptions fail it shows a named
> reason instead of a table. It exists to verify the simulator against
> independent theory; a small Δ% is evidence the engine is correct. Exactness
> is M/M/c only because exponential memorylessness makes Erlang-C exact and
> Burke’s theorem guarantees Poisson departures between stages; the other two
> models are approximations.”

## 9. Quick comparison of the three checks

| Check | Where | Question it answers |
|---|---|---|
| Input chi-square | Input tab | Does the uploaded data fit the chosen distribution? (input modelling) |
| Simulation verification chi-square | Results tab | Does generated output match the configured distribution? (distribution verification) |
| Analytical validation | Results tab | Do simulated wait/queue metrics match queueing theory? (model verification) |
