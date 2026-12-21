# OPD Clinic Queue Simulator

## A Discrete-Event Simulation of a Three-Stage Outpatient Department

- **Course:** CS-577 Simulation & Modelling
- **Instructor:** Dr. Shaista Rais
- **Department:** Department of Computer Science, UBIT, University of Karachi
- **Semester:** [[TBD: semester]] · **Submission:** [[TBD: date]]

**Group members:** Taha Hassan Khan, Anas Shoaib, Hamza Wahaj, M. Shayan Ghouri, Syed Zayan Ali, Yahya Arif Butt

**Status:** Preliminary draft — 15 December 2026

| Item | Value |
|------|-------|
| Sources | Repository source code, project PRD v1.17.3, decision log, requirements matrix, validation report, launch guide, test projects |
| Verification snapshot | Dead-state gate of 15 December 2026 (Release and Debug) |
| Not re-verified here | Runtime performance, Windows dead state, keyboard-only pass, human review of screenshots |
| Citation style | IEEE |
| Figures | Mermaid diagrams, rendered by the converter |

> Items needing an owner decision or a measured number are marked `[[TBD: ...]]` and listed in Appendix D. Historical claims say so rather than posing as fresh verification.

---

## Abstract

This report documents the design, implementation, and verification of the **OPD Clinic Queue Simulator**, a cross-platform discrete-event simulation (DES) application for a three-stage outpatient department. The pathway is Reception (one server) → Screening (two servers) → Doctor Consultation (three servers), with a probabilistic exit after Screening and an optional direct-to-doctor bypass. The simulator loads historical appointment data in CSV or XLSX form, validates and preprocesses it, fits inter-arrival and per-stage service distributions, performs chi-square goodness-of-fit tests, and runs a seeded DES network under a configurable clinic calendar.

The system is written in C# on .NET 8 with an Avalonia desktop front end and a headless command-line interface over a shared, UI-independent engine. Two configuration paths — fitting from a file and entering parameters manually — converge on one `SimulationParameters` object, one topology, and one engine. The engine uses a future-event list, FIFO queues, parallel servers, time-weighted queue statistics, per-server utilisation, and multi-day operating sessions, and it refuses a run when any stage has traffic intensity ρ ≥ 1.

Verification combines analytical comparison, 1,058 recorded test cases, deterministic replay, data-validation fixtures, and headless UI geometry checks. At seed 42, mean queue wait differs from closed-form results by 2.69 % (M/M/c), 1.70 % (M/G/c), and 0.66 % (G/G/c), all within the 5 % tolerance. The report also states the limits: those rows use a single stage with one server, the token generator is not built, the in-program manual is a placeholder, Windows and keyboard-only acceptance are outstanding, and no performance target has been benchmarked.

**Keywords:** discrete-event simulation; queueing theory; outpatient department; input modelling; chi-square goodness of fit; M/M/c; C#; Avalonia.

---

## Contents

**Front matter:** Abstract · List of figures · List of tables · Abbreviations

**1. Introduction** — 1.1 Background · 1.2 Problem statement · 1.3 Objectives · 1.4 Scope · 1.5 Structure

**2. Theoretical background** — 2.1 Queueing systems and Kendall notation · 2.2 The M/M/c model · 2.3 General processes · 2.4 Discrete-event simulation · 2.5 Input modelling and goodness of fit · 2.6 The clinic as a network

**3. Requirements and methodology** — 3.1 Requirements and traceability · 3.2 Functional requirements · 3.3 Non-functional requirements · 3.4 Two-path contract · 3.5 Development approach · 3.6 Verification philosophy · 3.7 Summary

**4. System design** — 4.1 Domain model · 4.2 Network, routing and stability · 4.3 Clinic calendar · 4.4 Discrete-event engine · 4.5 Metrics · 4.6 Data pipeline · 4.7 Fitting and chi-square · 4.8 Architecture · 4.9 User interface · 4.10 Logging · 4.11 Key decisions · 4.12 Summary

**5. Implementation** — 5.1 Technology stack · 5.2 Solution structure · 5.3 Simulation engine · 5.4 Data layer · 5.5 Analytics and validation services · 5.6 Application layer · 5.7 Concurrency · 5.8 Command-line interface · 5.9 Trace and logging · 5.10 Build and run · 5.11 Summary

**6. Verification and validation** — 6.1 Strategy · 6.2 Automated tests · 6.3 Analytical validation · 6.4 Determinism · 6.5 Data validation tests · 6.6 UI verification · 6.7 Performance · 6.8 Traceability · 6.9 Threats to validity · 6.10 Summary

**7. Results and discussion** — 7.1 Functional results · 7.2 Interpretation · 7.3 Trade-offs · 7.4 Defects and lessons · 7.5 Limitations · 7.6 Summary

**8. Conclusion and future work** — 8.1 Contributions · 8.2 Objectives achieved · 8.3 Future work · 8.4 Concluding remarks

**References**

**Appendices** — A. Sample data schema · B. Reproduction commands · C. Viva preparation notes · D. Open items

---

## List of figures

| Figure | Title |
|--------|-------|
| 2.1 | Three-stage clinic queueing network with exit and bypass |
| 3.1 | Two-path configuration and convergence on the engine |
| 4.1 | Domain model of the simulator |
| 4.2 | Discrete-event engine loop |
| 4.3 | End-to-end data pipeline |
| 4.4 | Layered system architecture |
| 4.5 | UI navigation and run states |

## List of tables

| Table | Title |
|-------|-------|
| 1.1 | Objectives and success criteria |
| 1.2 | Scope boundaries |
| 2.1 | Analytical models and their applicability |
| 2.2 | Supported distribution families and fitting methods |
| 3.1 | Representative functional requirements |
| 3.2 | Non-functional requirements and evidence |
| 3.3 | The two-path parameter contract |
| 4.1 | Clinic calendar rules |
| 4.2 | Event types and handler responsibilities |
| 4.3 | Metric definitions |
| 4.4 | Project responsibilities and dependency direction |
| 4.5 | Key design decisions |
| 5.1 | Direct package dependencies |
| 5.2 | CLI verbs |
| 6.1 | Automated test inventory |
| 6.2 | Analytical validation results |
| 6.3 | Performance requirements and available evidence |
| 7.1 | Capability status at the time of writing |
| 7.2 | Representative four-session clinic run (seed 42) |
| 7.3 | Design trade-offs |
| 7.4 | Limitations and corresponding future work |
| 8.1 | Future-work backlog |
| A.1 | Sample data schema |
| B.1 | Reproduction commands |

> Front-matter tables are unnumbered; page numbers are inserted at typesetting.

---

## Abbreviations

| Term | Meaning |
|------|---------|
| DES, FEL | Discrete-event simulation; future-event list |
| FIFO, OPD | First in, first out; Outpatient Department |
| M/M/c, M/G/c, G/G/c | Poisson/exponential/general arrival and service families with `c` servers |
| MLE, AIC | Maximum likelihood estimation; Akaike information criterion |
| CSV, XLSX | Comma-separated values; Microsoft Excel Open XML workbook |
| MVVM | Model–View–ViewModel |
| λ, μ, c | Arrival rate per minute; service rate per server per minute; parallel servers |
| ρ | Traffic intensity, λ / (cμ) |
| Wq, Lq | Mean queue wait; mean number waiting |
| W, L | Mean system time; mean number in system |
| Ca², Cs² | Squared coefficient of variation of inter-arrival / service times |
| p_exit, p_bypass | Exit probability after the exit stage; bypass probability |

---

# 1. Introduction

## 1.1 Background

Outpatient departments are queueing systems. Patients arrive without coordination, pass through several service points, wait in lines, occupy servers for variable times, and leave at different stages. As demand approaches capacity, waiting times grow non-linearly; capacity added at the wrong stage merely moves the bottleneck. Managers therefore need to know where queues form, how long patients wait, how much of each server's time is used, and how sensitive the system is to arrival rate, server count, and routing.

Analytical formulas answer some of this, but under restrictive assumptions and usually for one stage [1], [2]. A clinic is a network: reception feeds screening, screening feeds a doctor, and some patients leave early or skip a step. A discrete-event simulation represents that network directly and reports performance without a closed form [1].

This project builds such a simulator for a university Simulation & Modelling course. The clinic operates Monday–Thursday and Saturday, 08:15–11:00, for 165 operating minutes per session. The pathway is Reception (one server) → Screening (two) → Doctor (three). After Screening a patient exits with probability `p_exit`; a separate `p_bypass` models a patient who goes from Reception straight to the Doctor. A multi-day horizon counts operating sessions and skips closed days.

The technical goal is a correct, data-driven, statistically validated engine. The pedagogical goal is explainability: every choice must survive a viva, so the implementation favours explicit formulas, small functions, stable decision records, and an interface that discloses the numbers it uses.

## 1.2 Problem statement

The simulator must answer:

- Which arrival and service distributions describe the data?
- With one receptionist, two screening servers, and three doctors, where is the bottleneck?
- What happens if the arrival rate rises, a server is added, or `p_exit` changes?
- How many patients remain at 11:00, and how long does the clinic take to drain?
- Are the fitted distributions plausible, or is an inappropriate family driving the model?
- Can a run be reproduced exactly from a seed?

The problem is therefore a pipeline, not a loop: data → validation → preprocessing → fitting → goodness of fit → parameters → network → run → metrics → interpretation. Each arrow must be inspectable, and each number traceable to a definition.

## 1.3 Objectives

**Table 1.1 — Objectives and success criteria**

| ID | Objective | Success criterion |
|----|-----------|-------------------|
| O1 | Correct discrete-event engine | FEL, FIFO queues, server pools, routing, seeded RNG, deterministic replay |
| O2 | Network generalisation | One-, two-, and three-stage models from one engine; per-stage ρ; refusal of unstable stages |
| O3 | Clinic calendar | Mon–Thu and Sat, 08:15–11:00, 165 minutes; closed days skipped; service drains past 11:00 |
| O4 | Data-driven parameters | CSV/XLSX loading, validation, inter-arrival and service extraction, `p_exit`, `p_bypass`, six families |
| O5 | Statistical validation | Chi-square with verdict; AIC among accepted families; comparison with M/M/c, M/G/c, G/G/c |
| O6 | Usable, honest interface | Two paths, visible provenance, inline validation, metrics, charts, trace, explained Start gate |
| O7 | Defensible project | Traceability, decision log, tests, launch guide, validation report, viva-ready explanations |

## 1.4 Scope

**Table 1.2 — Scope boundaries**

| In scope | Out of scope (current version) |
|----------|-------------------------------|
| Reception → Screening → Doctor serial network | Multiple clinics or parallel specialties |
| One FIFO queue per stage, `c` parallel servers | Priority queues, appointments, scheduled slots |
| Probabilistic exit; direct-to-doctor bypass | Reneging, balking, abandonment |
| Exponential, deterministic, normal, lognormal, gamma, uniform service | Erlang and Weibull families |
| Single-day and multi-day operating sessions | Token generator (planned, not built) |
| CSV and XLSX input, first worksheet | Multi-sheet workbooks, live databases |
| Chi-square fit, analytical comparison | Replications with confidence intervals |
| Desktop GUI and headless CLI over one engine | Web or mobile client |

The boundary is deliberate: a smaller, correct, explainable model is more valuable here than a broad one that cannot be defended line by line. Absent features reappear in §7.5 and §8.3.

## 1.5 Structure

Chapter 2 introduces the theory. Chapter 3 states requirements and the two-path contract. Chapter 4 presents the design, Chapter 5 the implementation, and Chapter 6 verification and validation. Chapter 7 discusses results, defects, and limitations; Chapter 8 concludes. Appendices give the data schema, reproduction commands, viva notes, and open items.

---

# 2. Theoretical background

## 2.1 Queueing systems and Kendall notation

A queueing system is described by its arrival process, service process, number of servers, queue discipline, and capacity. Kendall notation summarises the first three as `A/S/c` [3], [4]; this project uses M (Poisson or exponential), G (general fitted family), D (deterministic), and `c` servers. The default is M/M/c at every stage; another service family makes a stage M/G/c, and a non-exponential arrival family makes the network G/G/c. The engine is generic over these choices because it samples from a `DistributionSpec` rather than hard-coding an exponential draw.

## 2.2 The M/M/c model

For a stable stage with Poisson arrivals at rate λ, exponential service at rate μ per server, and `c` servers, traffic intensity is

$$
\rho = \frac{\lambda}{c\mu},
$$

and the stage is stable only when ρ < 1. The Erlang-C derivation [3] gives

$$
P_0 = \left[\sum_{n=0}^{c-1}\frac{a^n}{n!} + \frac{a^c}{c!(1-\rho)}\right]^{-1},
\qquad
P_{\text{wait}} = \frac{a^c}{c!(1-\rho)}\,P_0,
$$

with offered load `a = λ/μ`, so that

$$
L_q = P_{\text{wait}}\frac{\rho}{1-\rho},
\qquad
W_q = \frac{L_q}{\lambda}.
$$

Little's law then yields the system measures [5]:

$$
L = \lambda W,
\qquad
W = W_q + \frac{1}{\mu}.
$$

`AnalyticalModels` implements exactly this derivation, and the simulator's `Wq` and `Lq` are compared against it. The stability condition is not a display warning: the engine refuses a run when any stage has ρ ≥ 1, because steady-state quantities do not exist and a finite-horizon run would be dominated by an ever-growing queue.

## 2.3 General processes

Real service times are rarely exponential: a receptionist may take almost the same time for every patient, while a doctor may have a long tail of complex cases. The simulator supports several families and two analytical extensions. For M/G/c and G/G/c it applies the Allen–Cunneen scaling of the M/M/c wait [6]:

$$
W_q(\text{M/G/c}) \approx W_q(\text{M/M/c}) \cdot \frac{1 + C_s^2}{2},
\qquad
W_q(\text{G/G/c}) \approx W_q(\text{M/M/c}) \cdot \frac{C_a^2 + C_s^2}{2}.
$$

At `c = 1` these reduce to Pollaczek–Khinchine and Kingman, which are exact for one server [6], [7]; for `c > 1` they are approximations. `Ca²` is read from the configured arrival distribution and `Cs²` from each stage's service distribution; neither is assumed to be 1 or refitted.

**Table 2.1 — Analytical models and their applicability**

| Model | Arrival | Service | Role |
|-------|---------|---------|------|
| M/M/c | Poisson | Exponential | Exact Erlang-C reference |
| M/G/c | Poisson | Any fitted family | Allen–Cunneen; exact at c = 1 |
| G/G/c | Any fitted family | Any fitted family | Allen–Cunneen; exact Kingman at c = 1 |

An inapplicable model is refused rather than silently used: M/M/c rejects non-exponential service, M/G/c rejects non-Poisson arrivals, and the interface names both the reason and an applicable alternative. A comparison is meaningful only when its assumptions match the run.

## 2.4 Discrete-event simulation

A DES represents time as a sequence of event timestamps rather than a fixed-step clock [1], [2]. The engine keeps a future-event list (FEL), removes the earliest event, advances the clock to that timestamp, and processes it; new events are scheduled as a consequence. Between events the state does not change, so no time is spent on intervals where nothing happens.

Four event types exist: an arrival and a service completion at each stage. Equal timestamps are ordered by type and then by a monotonic sequence number, so ordering is deterministic, and the clock never moves backwards because every sampled duration is positive. Consequently a 200,000-minute validation run completes in seconds, and the same seed, topology, and configuration reproduce the same event sequence and metrics. The engine seeds its source only after validating the topology, so a refused configuration consumes no draws.

## 2.5 Input modelling and goodness of fit

Input modelling turns observations into a probability model [2]. For inter-arrival times the exponential MLE is the reciprocal of the sample mean, and the same logic gives a per-stage service rate. Normal and lognormal use MLE, gamma uses method of moments (its MLE has no closed form), uniform uses the observed range, and deterministic uses the mean. Each fit retains parameters, log-likelihood, and AIC.

The chi-square test bins observations and compares observed with expected counts [8]:

$$
\chi^2 = \sum_{i=1}^{k}\frac{(O_i - E_i)^2}{E_i}.
$$

Degrees of freedom are `k − 1 − p`, where `p` is the number of fitted parameters; the p-value is the upper-tail probability, and a family is accepted when p ≥ α, with α = 0.05 by default. Bins are equal-probability with `k = ceil(sqrt(n))` clamped to 5–20, which keeps expected counts uniform and avoids empty tail bins that inflate the statistic.

AIC ranks only families that passed the test:

$$
\text{AIC} = 2p - 2\ln \hat{L}.
$$

A better AIC with a failed test is still rejected: AIC answers "which acceptable model is best?", not "is this model acceptable?".

**Table 2.2 — Supported distribution families and fitting methods**

| Family | Parameters | Fitting method | Notes |
|--------|------------|----------------|-------|
| Exponential | mean | MLE | Memoryless baseline |
| Deterministic | mean | Direct | Zero variance; fixed tasks |
| Normal | mean, standard deviation | MLE | Can sample negative values; the sampler guards |
| Lognormal | mean, standard deviation of `X` | MLE on `log(x)` | Positive, right-skewed |
| Gamma | shape, scale | Method of moments | Positive, flexible shape |
| Uniform | minimum, maximum | Observed range | Bounded contrast case |

## 2.6 The clinic as a network

**Figure 2.1 — Three-stage clinic queueing network with exit and bypass**

```mermaid
flowchart LR
    A["External arrivals<br/>rate λ₀"] --> R["Reception<br/>c = 1<br/>FIFO"]
    R -->|"1 − p_bypass"| S["Screening<br/>c = 2<br/>FIFO"]
    R -.->|"p_bypass"| D["Doctor consultation<br/>c = 3<br/>FIFO"]
    S -->|"1 − p_exit"| D
    S -->|"p_exit"| X["Exit after screening"]
    D --> Y["Departure"]
```

All arrivals enter Reception. After Reception a patient bypasses Screening with probability `p_bypass`; otherwise the patient joins Screening, then exits with probability `p_exit` or continues to the Doctor, which is terminal. The effective arrival rate at each stage is the sum of every route that reaches it, not a single product:

$$
\lambda_R = \lambda_0,
\qquad
\lambda_S = \lambda_0(1 - p_{\text{bypass}}),
$$

$$
\lambda_D = \lambda_0 p_{\text{bypass}} + \lambda_0(1 - p_{\text{bypass}})(1 - p_{\text{exit}}).
$$

The code propagates probability mass, the only form that stays correct when a bypass is enabled. With `p_bypass = 0` it reduces to the familiar single-exit product.


# 3. Requirements and methodology

## 3.1 Requirements and traceability

Requirements live in a master product requirements document (PRD) [9] and a derived traceability matrix. Each requirement has a stable identifier, a status, a source file, a test, and — where a design choice shaped it — a decision identifier. The matrix is updated when a requirement, source file, or test changes, and a bidirectional rule deletes rows absent from the PRD, so speculative scope cannot accumulate.

The discipline matters because requirements drift silently: an `[x]` row without a source or a test is a documentation defect, not a completed requirement.

Design choices are recorded in a decision log with identifiers such as D-128 and D-199 [10]. Each entry gives the date, choice, rationale, implementation, impact, and alternatives, and non-obvious code sites cite the identifier so the choice does not look arbitrary.

## 3.2 Functional requirements

The PRD defines 93 uniquely numbered functional requirements: UI (46), data (14), simulation (12), statistics (12), validation (6), and token generator (3). Table 3.1 gives representative rows in plain words rather than matrix tags.

**Table 3.1 — Representative functional requirements**

| ID | Requirement (abridged) | Status |
|----|------------------------|--------|
| FR-SIM-1 | N-stage generic serial network | Implemented and tested |
| FR-SIM-2 | DES with a future-event list | Implemented and tested |
| FR-SIM-5 | Arrival window 08:15–11:00, 165 minutes | Implemented and tested |
| FR-SIM-8 | Closed days skipped and not counted | Implemented; one acceptance row `[~]` |
| FR-SIM-11 | Direct-to-doctor bypass with validation | Implemented and tested |
| FR-DATA-1 | Load CSV and XLSX, first worksheet | Implemented and tested |
| FR-DATA-6 | Validate rows and report every issue | Implemented and tested |
| FR-STAT-1 | Chi-square goodness of fit | Implemented and tested |
| FR-STAT-5 | Analytical comparison with model selector | Implemented and tested |
| FR-STAT-7 | Per-server utilisation and imbalance flag | Implemented and tested |
| FR-UI-3 | Background run with progress feedback | Implemented and tested |
| FR-UI-14 | User-selectable results widgets | Implemented and tested |
| FR-UI-21 | Fresh launch is empty; no auto-restore | Implemented and tested |
| FR-UI-39 | Virtualised event-trace table | Implemented and tested |
| FR-UI-41..43 | One unit axis, μ provenance, gated Start | Implemented and tested |
| FR-VAL-1 | Refuse unstable stages, report every offender | Implemented and tested |
| FR-VAL-6 | Headless `validate` at 5 % tolerance | Implemented and tested |
| FR-TOKEN-1..3 | Sequential token and estimated wait | Not built |

## 3.3 Non-functional requirements

**Table 3.2 — Non-functional requirements and evidence**

| ID | Requirement | Evidence and gap |
|----|-------------|------------------|
| NFR-1 | Modular projects, downward dependencies | Eight projects; Core references nothing; App and CLI depend on Core and Data |
| NFR-2 | XML documentation on public APIs | Present in Core and Data; less uniform in App |
| NFR-3 | 4,000 patients over 30 days in under 3 s | No measured result |
| NFR-4 | Deterministic given a seed | Seeded RNG, same-seed tests, golden values |
| NFR-5 | Linux and Windows | Linux dead state verified; Windows pending |
| NFR-6 | Charts under 500 ms for 10,000 points | Mechanisms exist; no formal timing |
| NFR-7 | Keyboard navigation, contrast, accessible names | Baseline implemented; acceptance outstanding |
| NFR-10/11 | Responsive preview and trace at 10,000 rows | Virtualisation tested structurally; no stopwatch |

A green build does not prove a performance target, and a screenshot does not prove accessibility. The report distinguishes "the mechanism exists" from "the target has been measured".

## 3.4 Two-path contract

**Path A** fits parameters from an uploaded file; **Path B** enters λ, μ, server counts, and routing probabilities manually. Both are required and both must remain functional.

**Figure 3.1 — Two-path configuration and convergence on the engine**

```mermaid
flowchart TD
    A["Path A<br/>upload CSV or XLSX"] --> B["Parse to DataSet"]
    B --> C["Validate every row"]
    C --> D["Preprocess inter-arrivals,<br/>service times, p_exit, p_bypass"]
    D --> E["Fit candidate families<br/>and run chi-square"]
    E --> F["DataBindingResult"]
    F --> G["Configuration fields<br/>with provenance"]
    H["Path B<br/>type λ, μ, c, p_exit, p_bypass"] --> G
    G --> I["SimulationParameters"]
    I --> J["SimulationCoordinator"]
    J --> K["NetworkTopology"]
    K --> L["Discrete-event Engine"]
    L --> M["SimulationResult"]
    M --> N["Results, charts, trace,<br/>analytical comparison"]
```

**Table 3.3 — The two-path parameter contract**

| Field | Path A source | Path B source |
|-------|---------------|---------------|
| Arrival rate λ0 | MLE from within-session gaps, or window estimate | Typed value, per minute |
| Per-stage rates μi | Fitted mean, or explicit override | Typed value, per minute |
| Server counts ci | Data-implied default, user-editable | Typed per stage |
| Stage list | Column pairs detected in the file | Typed rows |
| `p_exit` | Fitted over screened patients, or override | Typed value |
| `p_bypass` | Fitted from doctor-without-screening rows | Typed value |
| Service family | Auto-fit winner by AIC among accepted families | Selected family and spread |
| Arrival family | Selected or fitted family | Selected family |
| Seed, horizon, cap, trace | User values | User values |

The μ precedence in Path A is explicit: a fitted rate wins by default; an explicit edit reaches the run and is disclosed as an override; a comma-list fallback applies only where no fit exists. The coordinator applies `ManualServiceRates[i] ?? FittedRateFor(stage)`, so the fallback is folded into one field rather than competing with it.

Start is a completeness gate, not a try-then-banner gate. In Path A it requires a validated file and a resolvable μ at every stage; in Path B it requires a valid λ, a positive μ at every stage, `p_exit` in [0, 1), and every visible field valid. A disabled Start names the missing field. The coordinator still refuses a missing μ at runtime as defence in depth, but the GUI is designed never to reach it.

## 3.5 Development approach

Development was incremental: **M1** delivered the single-stage engine, **M2** the data layer (loaders, validation, preprocessing, fitting, chi-square, CLI output), **M3** the N-stage network with routing and the clinic calendar, **M4** the event trace, and **M5** the Avalonia GUI. **M6**, the token generator, was planned but not built; **M7** covered analytical comparison, sample-data runs, and cross-platform checks. Later work added bypass routing, multi-day sessions, per-server utilisation, a virtualised trace, general arrival families, and the disclosure layer.

## 3.6 Verification philosophy

Verification has four layers: unit tests for pure logic; integration tests for engine, data pipeline, coordinator, and CLI; analytical comparison with closed forms; and headless UI evidence.

UI work follows a stricter rule: a UI requirement is complete only when the click sequence it describes has been executed, observed, documented, and captured where practical. Where the host cannot drive a display, a headless walkthrough is accepted and the limitation recorded. The rule exists because an earlier milestone marked many rows complete on passing tests, and the owner later found defects by hand.

The dead-state gate — delete every `bin/` and `obj/`, restore, build Release and Debug, run the suite — was re-executed for this draft: zero warnings, zero errors, and 1,058 passing cases per configuration on 15 December 2026 [11]. The review fixes recorded in D-260–D-263 are part of that tree.

## 3.7 Summary

The requirements establish a two-path, data-driven simulator with a transparent engine and a conservative acceptance standard. Chapter 4 turns them into a design.

---

# 4. System design

## 4.1 Domain model

A `Patient` carries an identifier, arrival time, and per-stage timestamps. A `StageSpec` describes a stage's name, server count, rate, and distribution family. At run time a `Stage` owns a FIFO `Queue` and a pool of `Server` objects. `NetworkTopology` holds the ordered stages and routing indices; `ClinicCalendar` and `ClinicSession` describe the schedule; `Event` and `FEL` implement the schedule; `Engine` owns the loop; `SimulationResult` carries metrics and samples.

**Figure 4.1 — Domain model of the simulator**

```mermaid
classDiagram
    class SimulationParameters {
        +double ArrivalRate
        +IReadOnlyList~double?~ ManualServiceRates
        +double ExitProbability
        +double BypassProbability
        +int Seed
        +RunMode RunMode
    }
    class NetworkTopology {
        +IReadOnlyList~StageSpec~ Stages
        +int ExitStageIndex
        +int BypassStageIndex
        +int BypassDestinationIndex
        +Validate()
        +RhoFor(i)
        +EffectiveArrivalRate(i)
    }
    class StageSpec {
        +string Name
        +int Servers
        +double ServiceRate
        +DistributionSpec ServiceDistribution
    }
    class Stage {
        +Queue Queue
        +IReadOnlyList~Server~ Servers
    }
    class Server {
        +bool IsBusy
        +double BusyTimeMinutes
    }
    class Queue {
        +int Length
        +Enqueue(Patient)
        +Dequeue()
    }
    class Patient {
        +int Id
        +double ArrivalTime
        +double[] StageArrivalTimes
    }
    class Event {
        +double Time
        +EventType Type
        +int Sequence
    }
    class FEL {
        +Enqueue(Event)
        +Dequeue()
        +Count
    }
    class Engine {
        +Run(topology, seed, horizon)
        +Run(topology, calendar, sessions, cap)
    }
    class SimulationResult {
        +StageMetrics[] Stages
        +double AverageWait
        +double AverageQueueLength
        +double OperatingMinutes
        +int Completed
        +int NotAdmittedArrivals
    }
    SimulationParameters --> NetworkTopology : builds
    NetworkTopology --> StageSpec
    StageSpec --> Stage : materialises
    Stage --> Queue
    Stage --> Server
    Engine --> FEL
    Engine --> NetworkTopology
    Engine --> SimulationResult
    Patient --> Event : scheduled by
```

Invariants are enforced by the types: a stage has at least one server and a positive μ; a queue length is never negative; a server's busy time lies in [0, operating time]; the FEL always releases the earliest event; and the clock only moves forward. There is no `Appointment`, `Priority`, `Token`, `Renege`, or `Schedule` type — an absence that is deliberate, because a report claiming those features would be contradicted by the source.

## 4.2 Network, routing and stability

The network is a serial chain with optional routing. The canonical order is Reception → Screening → Doctor, but the engine is stage-count generic because routing is expressed as indices rather than names, so a two-stage file runs without a separate code path.

Routing is resolved in the topology, not the engine. The topology computes the exit stage, the bypass source and destination, and the effective arrival rate at each stage by propagating probability mass. The engine receives integers and probabilities and never sees a stage name, which keeps the loop simple and correct for different network sizes.

Stability is checked before any draw: `ρi = λi / (ci μi)`. If any ρi ≥ 1 the run is refused with `UnstableSystemException`, listing every offending stage with its λi, ci, μi, and ρi. The Start gate prevents users from reaching this refusal; the CLI and unit tests still can, which is why the runtime check remains. The optional daily cap limits screening-bound admissions per session; a bypassed patient does not consume a cap place, and the cap is converted to a rate using the calendar's session length rather than a literal.

## 4.3 Clinic calendar

**Table 4.1 — Clinic calendar rules**

| Rule | Value |
|------|-------|
| Open days | Monday, Tuesday, Wednesday, Thursday, Saturday |
| Closed days | Friday, Sunday |
| Arrival window | 08:15–11:00 |
| Session length | 165 operating minutes |
| Internal block | 1,440 minutes per calendar day |
| Service at close | Continues to completion |
| Horizon unit | Operating sessions, not calendar days |
| Daily cap | Optional, per session, screening-bound only |

The calendar is subtler than a repeated 165-minute loop. Arrivals are generated over 1,440-minute blocks and admitted only inside an open window; a refused arrival is counted in `NotAdmittedArrivals`, not dropped. A closed day consumes clock time but produces no session, no metrics row, and no zero in any average, so a four-session run starting on Saturday covers Saturday, Monday, Tuesday, and Wednesday. `StopTime` is the end of the last open block, not of a trailing closed day.

Services that begin before 11:00 continue past it. The result reports **backlog at close** (queue plus in-service at the arrival close) and **drain** (last service end minus close, clamped at zero), per stage and, for multi-day runs, per session.

## 4.4 Discrete-event engine

**Figure 4.2 — Discrete-event engine loop**

```mermaid
flowchart TD
    A["RunCore entry"] --> B["Validate topology"]
    B -->|unstable| X["Refuse with every<br/>offending stage"]
    B --> C["Seed the random source"]
    C --> D["Build stages, queues,<br/>servers, samplers"]
    D --> E["Schedule first arrival"]
    E --> F{"Future-event list<br/>empty?"}
    F -- yes --> Z["Collect StageMetrics<br/>and build result"]
    F -- no --> G["Dequeue earliest event<br/>and advance clock"]
    G --> H["Advance calendar gate"]
    H --> I["Capture backlog and<br/>time-weighted queue area"]
    I --> J{"Event type"}
    J -->|Arrival| K["Admit or refuse;<br/>schedule next arrival"]
    J -->|Service end| L["Free server;<br/>route patient or start next"]
    K --> M{"Completion cap<br/>reached?"}
    L --> M
    M -- no --> F
    M -- yes --> Z
```

Five properties matter. The clock is set to the next event's timestamp, never incremented; the simulator does not sleep, so time is data; the FEL is the only scheduling surface; state is rebuilt per run; and the engine is single-threaded, because a run owns its state and random source.

**Table 4.2 — Event types and handler responsibilities**

| Event type | Scheduled when | Handler responsibility |
|------------|----------------|------------------------|
| `Arrival` | The arrival process draws the next gap | Apply gate and cap; route to Reception or bypass; schedule next arrival |
| `ReceptionEnd` | Reception service completes | Free the server; route to Screening or Doctor; start the next patient |
| `ScreeningEnd` | Screening service completes | Free the server; apply exit and bypass; route to Doctor or exit |
| `DoctorEnd` | Consultation completes | Free the server; complete the patient; start the next |

Ordering is `(time, type, sequence)`. The type order is fixed and the sequence monotonic, so equal-timestamp events cannot swap between runs — part of the reproducibility contract.

## 4.5 Metrics

**Table 4.3 — Metric definitions**

| Metric | Definition | Why defined this way |
|--------|------------|----------------------|
| Average wait per stage | Sum of start − stage arrival over served patients, divided by served | Measures queueing delay only |
| Average queue length | Area under the queue-length step function divided by operating time | Exact time average, not a sample average |
| Stage utilisation | Busy server-time divided by operating time | Fraction of capacity used |
| Per-server utilisation | Each server's busy time divided by operating time | Detects imbalance hidden by an average |
| Throughput | Patients served divided by operating time | Completion rate |
| Average system time | Completed patients' end-to-end time divided by completed | Includes every wait and service |
| Backlog at close | Queue plus in-service at arrival close | Work remaining when the door closes |
| Drain | Last service end minus close, clamped at zero | Time to clear after close |
| Not admitted | Arrivals refused by window or cap | Makes the gate visible |

Two definitions are easy to misread. **Operating time is not the horizon**: it runs from first arrival to last service end, summed per session, because the horizon would dilute utilisation by the empty tail. **Queue length is time-weighted**, not an average of samples; per-event samples exist for the chart, not the metric.

Stability bands are green for ρ < 0.9, amber for 0.9 ≤ ρ < 1.0, and red for ρ ≥ 1.0. The red band is unreachable from the GUI because unstable stages are refused, but the classifier is implemented and tested.

## 4.6 Data pipeline

**Figure 4.3 — End-to-end data pipeline**

```mermaid
flowchart TD
    F["User selects .csv or .xlsx"] --> L["Loader factory<br/>CsvHelper or ClosedXML"]
    L --> DS["DataSet of original cell text"]
    DS --> V["DataValidator<br/>returns every issue"]
    V -->|issues| VR["Preview highlights<br/>and inline errors"]
    V -->|clean| P["Preprocess: inter-arrivals,<br/>service times, p_exit, p_bypass"]
    P --> G["GeneralDistributionFitter<br/>candidate families"]
    G --> C["Chi-square per candidate"]
    C --> A["AIC among accepted families"]
    A --> B["DataBindingResult"]
    B --> CFG["Configuration fields<br/>and provenance"]
    T["Typed parameters"] --> CFG
    CFG --> SP["SimulationParameters"]
    SP --> CO["SimulationCoordinator"]
    CO --> E["Engine"]
    E --> R["SimulationResult"]
    R --> UI["Results, charts, trace"]
```

The pipeline preserves original cell text until a column is deliberately parsed, so the validator reports the exact value the user typed rather than a lossy conversion. The `DataSet` stores string dictionaries and derives the row count from the list, so the two cannot disagree.

Blank-stage rules are the subtle part. A stage column pair may be entirely absent, making the file two-stage. A pair that exists but is blank on some rows is an issue unless the blank is explicitly forgivable: a blank doctor cell on a doctor departure, or a blank screening cell on a doctor departure when a doctor record exists. Reception is never forgivable, because a row without a reception record never entered the clinic, and a blank screening end on a screening departure is rejected because that timestamp is the service sample behind the stage μ.

The analyser computes two arrival-rate estimates: an **MLE** value `1 / mean(within-session gap)`, excluding gaps that cross a session boundary, and an **observation-window** value, arrivals divided by the window's operating minutes. The Input tab shows both; the user's choice travels on `SimulationParameters`, so a fitted value is never recorded as a typed one.

## 4.7 Fitting and chi-square

For each series the fitter rejects series below the minimum count, fits every valid candidate, bins with equal-probability edges, computes counts and the Pearson statistic, computes degrees of freedom and p-value, rejects families below α, chooses the lowest AIC among survivors, and persists the winner as a `DistributionSpec`. Bins use `k = ceil(sqrt(n))` clamped to 5–20, and degrees of freedom subtract one for the sample and one per fitted parameter. The verdict is computed once and read by both GUI and CLI; neither re-thresholds it.

The ordering is deliberate: AIC chooses among **acceptable** fits and never overrides a failed test. That is the difference between model selection and model checking, and it is worth defending in the viva.

## 4.8 Architecture

**Figure 4.4 — Layered system architecture**

```mermaid
flowchart TB
    subgraph Presentation
        APP["OpdSimulator.App<br/>Avalonia MVVM"]
        CLI["OpdSimulator.Cli<br/>headless commands"]
    end
    subgraph DomainServices
        DATA["OpdSimulator.Data<br/>loaders, validation, fitting"]
        CORE["OpdSimulator.Core<br/>engine, topology, distributions"]
    end
    subgraph Verification
        AT["App.Tests"]
        CT["Cli.Tests"]
        DT["Data.Tests"]
        KT["Core.Tests"]
    end
    APP --> CORE
    APP --> DATA
    CLI --> CORE
    CLI --> DATA
    DATA --> CORE
    AT -.-> APP
    CT -.-> CLI
    DT -.-> DATA
    KT -.-> CORE
```

**Table 4.4 — Project responsibilities and dependency direction**

| Project | Kind | Responsibility | References |
|---------|------|----------------|------------|
| `OpdSimulator.Core` | Library | Domain, engine, topology, distributions, metrics, analytics, trace | None |
| `OpdSimulator.Data` | Library | Loaders, validation, preprocessing, fitters, chi-square | Core |
| `OpdSimulator.App` | Desktop executable | Avalonia shell, MVVM, charts, configuration, results, logging | Core, Data |
| `OpdSimulator.Cli` | Console executable | Eight verbs over the engine and data layer | Core, Data |
| `*.Tests` (four) | Test | Unit, integration, CLI, and headless UI evidence | Project under test |

The graph is acyclic with Core as the single sink: there is no App → Cli or Cli → App edge. Shared presentation-agnostic logic lives in Core or Data, which is why the CLI formats its own output. There is no dependency-injection container: the GUI composition root is the XAML data context, and the CLI constructs one command per verb.

## 4.9 User interface

The shipped shell has three tabs: **Simulation** (configuration and results), **Input** (upload, preview, validation, historical metrics, observation window, dual λ estimates, fit cards), and **Help** (a placeholder in the current tree).

**Figure 4.5 — UI navigation and run states**

```mermaid
flowchart LR
    L["Launch"] --> W["Welcome card<br/>empty configuration"]
    W --> S["Simulation tab"]
    S --> I["Input tab<br/>upload and fit"]
    I -->|"Use for simulation"| S
    S --> R{"Start gate"}
    R -->|"missing field"| B["Banner names<br/>the missing input"]
    B --> S
    R -->|"valid"| RUN["Run in background"]
    RUN --> RES["Results panel"]
    RUN --> REF["Refused run<br/>with reason"]
    RES --> S
    S --> H["Help tab<br/>placeholder"]
```

The left panel carries source mode, model, parameters, stages, routing, horizon, seed, and Start; the right panel carries the run header, metrics, per-stage table, charts, calculations, and trace. A welcome card (course, group, instructor, logos) orients a first-time user and disappears on the first run attempt. The primary action sits in a pinned footer so Start is always reachable.

The interface uses reusable controls — a labelled dropdown wrapper, a validated field, a themed dialog, a collapsible section, an info icon, a pinned footer, and a data preview table — styled from one theme resource dictionary. The goals are state visibility, next-action visibility, explainable disabled states, and reset: a disabled Start says what is missing, and a red field carries an inline message and icon, not colour alone.

Accessibility is a baseline, not a certificate. The implementation provides labels, watermarks, tooltips, tab order, focus indicators, Escape-to-close dialogs, and accessible names for icons, following the intent of WCAG 2.1 [12]. A keyboard-only pass and human frame review remain outstanding, so the report does not claim conformance.

## 4.10 Logging

Serilog writes to three sinks: the console, a rolling application log `logs/app-YYYYMMDD.log` retained for seven days, and an error-only log `logs/errors-YYYYMMDD.log`; warnings stay in the application log. A crash log `logs/crash-YYYYMMDD.log` records type, message, stack trace, inner exception, timestamp, version, arguments, and environment.

The App installs handlers for `AppDomain.CurrentDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`, and Avalonia's dispatcher exception. Each writes the full exception and shows a dialog pointing to the log; none swallows it. The engine takes an `ILogger`, so logging is part of its contract rather than an App concern.

The event trace is separate from Serilog: a deterministic record intended for explanation and regression. Enabling it does not change the arithmetic, because the tracing source observes draws without consuming them.

## 4.11 Key decisions

**Table 4.5 — Key design decisions**

| ID | Decision | Rationale | Consequence |
|----|----------|-----------|-------------|
| D-049 | N-stage engine from the start | Three stages are a configuration, not a rewrite | One loop runs one to three stages |
| D-050 | Random idle server on service start | Lowest-index assignment produced systematic imbalance | Per-server bars agree within a stage |
| D-054 | Preserve the exponential draw order | Same seed must reproduce milestone-1 values | New families cannot perturb the stream |
| D-128 | Start is a completeness gate | A disabled button must explain itself | GUI never reaches the runtime μ refusal |
| D-166 | Tests may not override production sizing | A frame of another size is another program | Dialog tests read the declared size |
| D-169 | Resizable dialogs need a real resize test | Default-size frames miss shrink-only defects | Tests resize and assert position |
| D-172 | Opening 08:15; session 165 minutes | A shared wrong constant made every session too long | Calendar, fitting, UI, and docs share one value |
| D-185 | Assert a file write by re-reading the file | In-memory assertions pass while the wrong path is written | Preferences tests read the resolved path |
| D-199 | A day count means operating sessions | Closed days diluted averages and extended runs | Sessions are indexed by ordinal |
| D-211 | The arrival dropdown must drive the engine | A displayed choice that changes nothing is a lie | Non-exponential arrivals are sampled; exponential stays bit-identical |

The decision log holds 90 identifiers referenced in C# and XAML.

## 4.12 Summary

The design separates the engine from data preparation and presentation. The engine is a single-threaded DES loop with a FEL, validated topology, FIFO queues, parallel servers, calendar gate, and time-weighted metrics. The data layer preserves raw text until validation, fits six families, and applies chi-square before AIC. The UI converges two configuration paths on one parameter object.

---

# 5. Implementation

## 5.1 Technology stack

The solution targets .NET 8 (`net8.0`) with the SDK pinned to `8.0.100` through `global.json`. Nullable reference types and implicit usings are enabled throughout. Paths use `System.IO.Path`, and no OS-specific API appears outside Avalonia's abstractions.

**Table 5.1 — Direct package dependencies**

| Package | Version | Project(s) | Purpose |
|---------|---------|------------|---------|
| `MathNet.Numerics` | 5.0.0 | Core, Data | Distribution functions, chi-square tail |
| `Serilog` + Console + File | 4.4.0 / 6.1.1 / 7.0.0 | Core, App, CLI | Structured logging and sinks |
| `ClosedXML` | 0.105.1 | Data | XLSX reading, first worksheet |
| `CsvHelper` | 33.1.0 | Data | CSV reading |
| `Avalonia` + Desktop + Fluent | 11.3.3 | App, App.Tests | Cross-platform UI framework |
| `CommunityToolkit.Mvvm` | 8.4.2 | App | Observable properties and commands |
| `LiveChartsCore.SkiaSharpView.Avalonia` | 2.0.5 | App | Histograms, bars, queue and wait series |
| `Avalonia.Headless` + XUnit | 11.3.3 | App.Tests | Headless platform and `[AvaloniaFact]` |
| `xunit` + runner + Test.Sdk | 2.4.2 / 2.4.5 / 17.6.0 | All tests | Test framework and host |
| `coverlet.collector` | 6.0.0 | All tests | Coverage hook |

The restore graph contains 133 package nodes: 17 direct references, 44 named transitive packages, and 72 `NETStandard.Library` leaves. The leaves come from an older target graph some dependencies pull in; they are not 72 separately chosen libraries, so the report says "17 direct packages". Versions are pinned so a restore elsewhere resolves the same graph [13]–[20].

## 5.2 Solution structure

```text
OpdSimulator.sln
├── src/
│   ├── OpdSimulator.Core/      # engine, domain, distributions, analytics, trace
│   ├── OpdSimulator.Data/      # loaders, validation, preprocessing, fitting
│   ├── OpdSimulator.App/       # Avalonia desktop application (MVVM)
│   └── OpdSimulator.Cli/       # headless command-line front end
├── tests/                      # four test projects
├── docs/                       # PRD, decisions, requirements, guides, manual
├── samples/                    # synthetic CSV/XLSX fixtures
├── validation_report.txt       # checked-in analytical output
└── global.json                 # SDK pin
```

Eight projects are in the solution; a ninth under `scripts/sample-data-generator` sits outside it, generates fixtures, and is not shipped. The layer rule is enforced by project references rather than convention, which is the structural guarantee that the engine is UI-independent.

## 5.3 Simulation engine

`Engine.Run` overloads for a flat horizon and for a calendar both delegate to the same `RunCore` loop. Before the loop the engine validates the topology, seeds the source, and materialises fresh stages. Validation precedes seeding deliberately: a refused configuration consumes no draws, so the same seed still produces the same sequence after the user fixes the problem.

```text
RunCore:
    topology.Validate()                     // refuse ρ ≥ 1, name every offender
    random.SetSeed(seed)                    // seed only after validation
    stages = build stages, queues, servers  // fresh state per run
    schedule first Arrival at t = 0
    while FEL is not empty:
        event = FEL.Dequeue(); clock = event.Time
        gate.AdvanceTo(clock)
        capture backlog at session close
        accumulate time-weighted queue area
        switch event.Type:
            Arrival:
                admit or refuse by window and cap
                route to Reception or bypass
                schedule next Arrival
            ReceptionEnd / ScreeningEnd / DoctorEnd:
                free the server; route or complete
                start the next queued patient if any
        if completion cap reached: break
    collect StageMetrics and build SimulationResult
```

Four details matter. **Server selection:** a service ending with a non-empty queue picks a random idle server; the earlier lowest-index policy gave server 1 more work than server 3 even with symmetric servers, and a regression test pins the fix. **Routing:** exit is applied before bypass and the trace row records the destination that occurred; with bypass disabled both indices normalise to −1 and no draw is consumed, keeping older runs bit-identical. **Calendar gate:** an arrival is admitted only inside an open window and only if the screening-bound cap has room, so the random stream is independent of opening hours. **Statistics:** queue length is a time-weighted area, utilisation is busy time over operating time asserted within [0, 1], and wait sums start − stage arrival over served patients.

## 5.4 Data layer

**Loaders.** `DataLoaderFactory` chooses `CsvLoader` or `ExcelLoader` by extension. Both return a `DataSet` of original strings; Excel reads only the first worksheet, a documented contract. CsvHelper is configured tolerantly so a dirty cell becomes a validation issue rather than a parse crash.

**Validation.** `DataValidator` offers a non-throwing `ValidateReturningIssues` that returns every issue, and a throwing `Validate` for callers that have decided to abort. The GUI uses the first to highlight preview rows, the CLI the same to print every issue. Checks cover required columns, timestamp parseability, end-after-start ordering, stage-pair completeness, departure-stage legality, and the blank-cell rules. It never stops at the first issue, because a user fixing a file needs the whole list.

**Preprocessing.** `InterArrivalCalculator` differences consecutive arrivals, `ServiceTimeCalculator` computes end − start per stage, and `PExitCalculator` estimates `p_exit` over screened patients and `p_bypass` over all arrivals. `TimeParser` accepts the fixture forms, including Excel day fractions, and returns minutes since midnight. A row whose end precedes its start is a validation error, not a negative service time.

**Fitting.** Each family has an `IDistributionFitter` (exponential, normal, lognormal by MLE; gamma by moments; uniform from range; deterministic from mean). `GeneralDistributionFitter.FitBest` fits candidates, runs chi-square, rejects failures, and selects the lowest AIC among survivors; `ToSpec` persists the winner. `FittedDistribution` keeps parameters, the MathNet distribution, CDF and inverse CDF, sample size, log-likelihood, and AIC, so charts and text share one parameter path.

**Chi-square.** `BinSelector` builds equal-probability edges from the inverse CDF; `ChiSquareTest` computes counts, the Pearson statistic, degrees of freedom, and the p-value; `ChiSquareResult` carries statistic, df, p-value, α, and verdict. The verdict is computed once and read everywhere.

## 5.5 Analytics and validation services

`AnalyticalModels` computes the closed-form reference for one stage: M/M/c exactly, and Allen–Cunneen scaling for M/G/c and G/G/c. It refuses ρ ≥ 1, non-positive rates, invalid server counts, and negative or non-finite `Ca²`/`Cs²`. The result carries model and formula names, ρ, `Lq`, `Wq`, `L`, `W`, `P0`, and `Pwait`.

`AnalyticalValidationService` compares a run with that reference and refuses runs shorter than 100,000 minutes, because closed forms are steady-state results and a clinic day is transient. The App exposes this as a separate "Run steady-state validation" action that does not replace clinic-day results. Applicability is enforced: M/M/c needs exponential arrivals and service; M/G/c needs exponential arrivals; G/G/c accepts any variability. `Ca²` and `Cs²` come from the configured specs, never assumed.

`SimulationVerificationService` performs the output-side check: it compares retained samples with the configured distributions, producing a histogram and chi-square result per series. This is distinct from the input-side fit — input asks whether the fitted distribution models the file, output asks whether the engine generated values consistent with the distribution it was given.

## 5.6 Application layer

The App uses Avalonia with CommunityToolkit.Mvvm. The main window's data context is a `MainViewModel`, created in XAML, which owns the configuration, input, and results view models plus the services that connect them. View models hold strings, rows, and chart records; they do not compute statistics.

The run path is: Start raises `RunRequested`; `MainViewModel` builds `SimulationParameters` through `TryBuildRunParameters`, and a null result produces a banner; `ResultsPanelViewModel.StartRun()` resets the surface; `Task.Run` calls `SimulationCoordinator.Run` on a worker; status callbacks are posted with `Dispatcher.UIThread.Post`; one final lambda calls `CompleteRun`, `ApplyVerification`, and `ApplyAnalyticalValidation`.

The coordinator is the convergence point for both paths. It resolves `p_exit`, `p_bypass`, and λ, builds `StageSpec`s, derives exit and bypass indices, constructs the topology, and calls the engine. It refuses a fitted `p_exit = 1` when a downstream stage exists, because such a run would send nobody to the doctor, and applies manual rates over fitted rates per §3.4.

The results panel is one scrolling sequence: header, customise control, widgets, and trace. The trace is a virtualised table of `TraceEvent` records. The queue-length chart plots one session on a 0–165 minute axis or all sessions on the absolute clock. Per-server utilisation bars sum to the stage utilisation, with an amber marker for a server deviating from the stage average by more than 0.15.

The Input tab hosts upload, preview, validation highlights, stage-mismatch banner, historical server counts, observation window, dual λ estimates, and fit cards. "Use for simulation" sets the source mode, copies recorded server counts into the stage rows once, and switches tabs; the copy is acknowledged so a later visit cannot overwrite hand tuning. The Help tab remains a placeholder: the manual is embedded as a resource, but no view reads it.

## 5.7 Concurrency

Avalonia has a single UI thread. Long work moves off it in exactly six places — auto-fit on load, the simulation run, steady-state validation, input analysis charts, output verification, and analytical validation — all following the same shape: capture immutable inputs, run on a worker, post the result back through `Dispatcher.UIThread.Post`, and guard against staleness with a generation counter (`_autoFitGeneration` for the fit, `_generation` for the three chart and validation workers, a `StartRun` reset for the simulation, and an await with no overlap window for steady-state validation).

No worker takes a `CancellationToken`. Each increments an integer before starting and compares afterwards; a mismatch drops the result. Superseded work runs to completion and is discarded, acceptable because each pass is bounded by file size and results are pure, but not acceptable for an unbounded stream. There is no lock in the App and no shared mutable state; the only cross-thread mutation is the posted UI update.

## 5.8 Command-line interface

**Table 5.2 — CLI verbs**

| Verb | Purpose |
|------|---------|
| `simulate-params` | Single-stage or network run from typed parameters |
| `verify` | Validate a file and print every issue |
| `fit` | Fit distributions and print parameters and chi-square results |
| `simulate-data` | Fit a file and run the resulting network |
| `simulate-network` | Named multi-stage run with calendar and routing |
| `trace` | Write a deterministic event trace |
| `export` | Export computed columns or results |
| `validate` | Compare a run with M/M/c, M/G/c, or G/G/c |

The CLI shares Core and Data with the GUI but formats its own output because it cannot reference the App. The duplication is a consequence of the dependency rule and stays small: it formats numbers and tables, not statistics.

## 5.9 Trace and logging

Each `TraceEvent` carries a serial number, simulation time in minutes, wall-clock time, event type, patient identifier, stage, server, queue length, and a detail string. The App projects these into a virtualised table; the CLI writes them to a file. A reader can follow one patient from arrival to departure or inspect state at a chosen event.

`TraceRandomSource` wraps the seeded source and records each draw without consuming an extra one, so tracing does not change the arithmetic — which is what allows a trace to serve as evidence for a run whose metrics are also reported.

## 5.10 Build and run

```bash
dotnet restore
dotnet build --no-restore -c Release
dotnet test --no-build -c Release
dotnet run --project src/OpdSimulator.App -c Release
```

A headless network run:

```bash
dotnet run --project src/OpdSimulator.Cli -- simulate-network \
  --lambda 0.2 --c 1,2,3 --mu 0.5,0.25,0.2 \
  --p-exit 0.7 --days 4 --start-day Saturday --cap 80 --seed 42
```

The Linux dead state was verified on Ubuntu 24.04 with .NET SDK 8.0.131 [11]. The Windows dead state has not been verified on a Windows machine; CI targets `windows-latest`, but a green CI build is not a manual launch check.

## 5.11 Summary

The implementation follows the design: a UI-independent Core, a pipeline that preserves raw text until validation, a fitter that checks before it selects, an App that keeps work off the UI thread, and a CLI over the same engine. Chapter 6 describes verification.

---

# 6. Verification and validation

## 6.1 Strategy

Verification asks whether the system was built correctly; validation asks whether the right system was built. Unit and integration tests verify the code against its specification; analytical comparison validates output against independent closed forms; data fixtures validate ingestion; UI tests verify structure and geometry.

The layers are complementary rather than ranked: a unit test can be green while the program is wrong, and a screenshot can look clean while the layout breaks at another size.

## 6.2 Automated tests

**Table 6.1 — Automated test inventory**

| Project | Test files | Test attributes | Main focus |
|---------|------------|-----------------|------------|
| `Core.Tests` | 23 | 163 | Event loop, determinism, topology, calendar, distributions, trace |
| `Data.Tests` | 14 | 114 | Loaders, validation, preprocessing, fitters, chi-square |
| `Cli.Tests` | 10 | 31 | Verb dispatch, output, refusals, trace, validate |
| `App.Tests` | 86 | 641 | Shell, theme, layout, Start gate, charts, dialogs, screenshots |
| **Total** | **133** | **949** | |

The 949 figure counts attributes (`[Fact]`, `[Theory]`, `[AvaloniaFact]`, `[AvaloniaTheory]`); a theory with several `[InlineData]` rows is one attribute and several cases. The last recorded gate reported **1,058 passing cases** per configuration: Core 189, Data 139, CLI 45, App 685. The gap between attributes and cases is theory expansion.

The App suite dominates because it carries per-phase UI and screenshot tests. It disables xUnit parallelisation because the headless platform keeps process-global rendering state and one shared session; parallel classes made frame capture intermittently return null. The CLI suite does the same for its shared Serilog logger. No mocking library is used: tests construct real objects and files, and App tests boot the real `App` class headlessly with Skia, so XAML load, theme merge, and lifetime wiring are exercised.

## 6.3 Analytical validation

The checked-in validation report [21] contains three runs from the same engine at seed 42 over 200,000 minutes, with 5 % tolerance on `Wq` and `Lq`.

**Table 6.2 — Analytical validation results**

| Model | λ | μ | c | Ca² | Cs² | Wq sim. | Wq anal. | Δ% | Lq sim. | Lq anal. | Δ% | Verdict |
|-------|---|---|---|-----|-----|---------|----------|----|---------|----------|----|---------|
| M/M/c | 0.5 | 0.8 | 1 | 1 | 1 | 2.1393 | 2.0833 | 2.69 | 1.0696 | 1.0417 | 2.69 | PASS |
| M/G/c | 0.5 | 0.8 | 1 | 1 | 2 | 3.1782 | 3.1250 | 1.70 | 1.5907 | 1.5625 | 1.81 | PASS |
| G/G/c | 0.7 | 0.8 | 1 | 0.25 | 2 | 9.7785 | 9.8437 | 0.66 | 6.8415 | 6.8906 | 0.71 | PASS |

The M/M/c row uses exact Erlang-C; the M/G/c and G/G/c rows use Pollaczek–Khinchine and Kingman, both exact at `c = 1`. For `c > 1` they would be Allen–Cunneen approximations, and the gate would compare the simulator with an approximation rather than with truth. The report says so because a validation table that hides the distinction is misleading.

The evidence is narrow. All rows use a single stage with one server, while the clinic has two and three servers downstream, a probabilistic exit, and an optional bypass; no closed form exists for that network in the project, so it is verified structurally and behaviourally instead. A 200,000-minute run is also steady-state, whereas a 165-minute session starts empty, closes its door, and drains, so a steady-state match does not guarantee the transient clinic-day wait.

## 6.4 Determinism

Determinism rests on four points: event ordering by `(time, type, sequence)`; a seeded source; seeding only after topology validation; and a bit-identical exponential path so new families cannot silently change old runs.

The Core tests include a same-seed test that runs twice and compares results, a milestone-1 golden regression asserting specific served and wait values, and trace tests against a golden file. The tracing source observes draws without consuming them. These tests are why the report can claim reproducibility rather than merely "we used a seed".

## 6.5 Data validation tests

The Data suite covers the rules a dirty upload can violate: missing columns, unparseable timestamps, end-before-start ordering, partial stage pairs, illegal departure stages, blank cells on bypass rows, and p_exit denominators. Fixtures include clean three-stage files, a variable-service file, a multi-day file, a bypass file, an over-capacity file, and a deliberately dirty file. The validator returns every issue, and tests assert the count and the specific message.

Two rules matter most. A blank screening cell on a doctor departure is forgivable only when a doctor record exists; a row with neither record is rejected. Reception is never forgivable, because a row without a reception record never entered the clinic. These rules prevent an incomplete capture from passing as real routing.

The bypass tests also pin the `p_exit` denominator to screened patients, not all arrivals. Before the fix, direct-to-doctor traffic diluted `p_exit`; on the real capture the estimate moved from 0.807 to 0.956. That test encodes a modelling decision, not just arithmetic.

## 6.6 UI verification

The App suite renders the real window on Avalonia's headless platform and asserts structure (a control exists, a panel contains the expected children), geometry (a footer stays inside the client area, a scrolling region has `Extent > Viewport`), and content (a label names the missing field, a chart has the expected series count). The screenshot helper retries up to ten times and never returns a blank image.

Two rules emerged from defects. A test **may not override production sizing**: a dialog test that set `Width = 760` while production ran at 440 produced a clean frame and a clipped dialog. And a **resizable dialog needs a test that actually resizes it**: the default size is the size in which the shrink-only bug does not appear, so the test must change the size, confirm the change took effect, and assert position rather than a visibility flag.

Thirty screenshot frames exist in `logs/screenshots/`. They are structurally asserted, but a human has not reviewed all of them, so the report treats them as evidence that a frame was produced and its geometry is correct, not as proof that the interface looks right. A keyboard-only pass is also outstanding, because it needs the real focus system and a person to judge the focus indicator.

## 6.7 Performance

**Table 6.3 — Performance requirements and available evidence**

| Requirement | Target | Available evidence | Status |
|-------------|--------|--------------------|--------|
| NFR-3 | 4,000 patients over 30 days in under 3 s | No stopwatch benchmark | Unverified |
| NFR-6 | Charts under 500 ms for 10,000 points | Decimation and background preparation; no timing | Partial |
| NFR-10 | Preview responsive at 10,000 rows; sort under 200 ms | Virtualised preview and sorting tests; no stopwatch | Partial |
| NFR-11 | Trace first paint under 1 s | Virtualised trace and structural tests; no stopwatch | Partial |

The mechanisms exist but the numeric targets are not certified. A performance claim should read "the design is event-driven and virtualised; the target has not yet been benchmarked".

## 6.8 Traceability

The PRD holds 93 uniquely numbered functional requirements and 11 non-functional requirements, for 104 identifiers; the matrix holds 113 rows because amended requirements add rows. At the last recount, 76 of 98 core rows were complete (77.6 %), with later rows added complete afterwards. Coverage is complete for the engine and network (`FR-SIM-1`, `FR-SIM-2`, `FR-SIM-11`, `FR-VAL-1`), data ingestion and fitting (`FR-DATA-1`, `FR-DATA-6`, `FR-DATA-14`, `FR-STAT-1`, `FR-STAT-3`), and the UI shell and honesty rows (`FR-UI-3`, `FR-UI-14`, `FR-UI-39`, `FR-UI-41`–`FR-UI-43`). Open rows concentrate in the unbuilt token generator (`FR-TOKEN-1`–`3`), packaging and CI, performance measurement, and UI acceptance.

The matrix is a living document: a reader can follow a requirement to a source file, a test, and a decision, and where a row is `[~]` the reason is recorded rather than hidden.

## 6.9 Threats to validity

**Construct validity.** The model measures queue wait, queue length, utilisation, throughput, system time, backlog, and drain — standard queueing metrics, but not the only outcomes a clinic cares about; satisfaction, clinical outcomes, staff fatigue, and cost lie outside it.

**Internal validity.** The engine is deterministic given a seed and tests pin draw order, but the pipeline depends on assumptions about column names, formats, and departure-stage semantics. A file that violates them may be rejected or misread; the validator reduces that risk without eliminating it.

**External validity.** Fixtures are synthetic or de-identified and the real capture is not in the repository, so parameters describe the fixtures and a user's local capture rather than the clinic's long-run behaviour. If the clinic changes its hours, the model must change with it.

**Statistical validity.** One seed and one horizon per model, with no confidence intervals, replications, or seed sensitivity. A 2.69 % difference at seed 42 is evidence that the engine is in the right neighbourhood, not a 95 % confidence statement, and the `c > 1` approximations are not exercised by the checked-in report.

**Cross-platform validity.** Linux is verified and Windows is not, so "runs on Windows" remains unverified (§5.10).

## 6.10 Summary

Verification combines 1,058 recorded cases, three analytical validations, deterministic replay, data fixtures, and headless UI geometry. The analytical results pass at 5 % but cover one server at steady state, so the core engine and data pipeline are well tested while the full network and cross-platform claims retain evidence gaps.

---

# 7. Results and discussion

## 7.1 Functional results

**Table 7.1 — Capability status at the time of writing**

| Capability | Status | Evidence |
|------------|--------|----------|
| CSV/XLSX loading, validation, preprocessing | Implemented | Loaders, validator, fixtures |
| `p_exit` and `p_bypass` estimation | Implemented | PExitCalculator, bypass fixtures |
| Six families, chi-square, AIC among accepted | Implemented | Fitters, BinSelector, ChiSquareTest |
| Single- and multi-stage DES | Implemented | Engine, M1 regression, network tests |
| Per-stage and per-server utilisation | Implemented | Engine metrics, utilisation chart |
| Probabilistic exit and bypass | Implemented | Routing tests, bypass fixtures |
| Calendar, sessions, daily cap | Implemented | Calendar gate, session and cap tests |
| Deterministic replay and event trace | Implemented | Same-seed tests, golden trace, virtualised table |
| Analytical comparison | Implemented | Validation report |
| Desktop GUI, two configuration paths | Implemented | Three-tab shell, coordinator tests |
| CLI with eight verbs | Implemented | CLI tests |
| Token generator, manual, presets | Not built | No token type or tab; Help placeholder; no preset store |
| Windows, keyboard pass, frame review | Pending | See §5.10, §6.6 |
| Performance benchmark | Pending | No stopwatch result |

The table is the honest answer to "what does the program do?". Core simulation, data, statistics, and results are present; peripheral features that would make it a finished product are not. What the implemented capability produces is shown by one network run.

**Table 7.2 — Representative four-session clinic run (seed 42)**

| Measure | Reception | Screening | Doctor | Network |
|---------|-----------|-----------|--------|---------|
| Patients served | 120 | 120 | 33 | 120 |
| Average wait (min) | 1.491 | 1.312 | 0.000 | 2.803 |
| Average queue length | 0.270 | 0.238 | 0.000 | — |
| Stage utilisation | 44.1 % | 41.2 % | 8.9 % | — |
| Throughput (patients/min) | 0.181 | 0.181 | 0.050 | 0.181 |
| ρ = λᵢ / (cᵢ μᵢ) | 0.40 | 0.40 | 0.10 | — |

The run used the network command in §5.10 with λ₀ = 0.2, c = 1, 2, 3, μ = 0.5, 0.25, 0.2 per minute, `p_exit` = 0.7, four operating sessions from Saturday, a cap of 80, and seed 42; it was executed for this draft on 15 December 2026 against the current Release build and serves as an illustration, not a benchmark.

The shape of the result is the lesson. Reception is the busiest stage at 44.1 % utilisation and the longest wait (1.491 min), while the Doctor stage sits at 8.9 % with no measurable queue: three doctors at μ = 0.2 offer 0.6 patients per minute against roughly 0.06 arriving downstream, so a fourth doctor would change nothing. Screening's two servers share the load almost exactly (41.4 % and 41.1 %), the observable consequence of random idle-server selection (D-050). Total time in system averages 11.262 min, and the network wait is the sum of the stage waits because a patient experiences each queue in series.

## 7.2 Interpretation

All three validations pass at 5 %, with errors of 2.69 %, 1.70 %, and 0.66 % on `Wq` and similar errors on `Lq`, so single-stage arithmetic, sampling, queue accounting, and metric definitions agree with closed forms. The G/G/c case is the most reassuring: a non-unit `Ca²`, a non-unit `Cs²`, a traffic intensity of 0.875, and a much longer queue still land within 0.66 %.

The caveats are those of §6.3. Every row uses `c = 1`, and a 200,000-minute horizon is steady state, so the results support the engine, not the multi-server clinic day. Exact M/M/c rows at `c = 2` and `c = 3` would strengthen the claim; M/G/c and G/G/c at `c > 1` would compare the simulator with an approximation rather than with truth.

## 7.3 Trade-offs

**Table 7.3 — Design trade-offs**

| Trade-off | Choice | Benefit | Cost |
|-----------|--------|---------|------|
| Generality vs simplicity | N-stage engine from the start | One loop for one to three stages | More indices and routing cases to test |
| Data-driven vs manual | Both paths on one parameter object | Runs with or without a file | More UI state and precedence rules |
| Rigour vs speed | Chi-square before AIC; refuse unstable stages | A fit is never accepted because it looks good | More computation and refusal paths |
| Transparency vs polish | Calculations dialog, provenance badges | Every number is defensible | More text and state to keep consistent |
| Determinism vs extensibility | Preserve exponential draw order | Old runs stay bit-identical | New families cannot perturb the stream |
| Headless tests vs real display | Avalonia headless with Skia | CI runs without a display | Some visual and keyboard defects need a human |

The most consequential choice is transparency over polish, because the assessment is oral and an unexplained number is a liability.

## 7.4 Defects and lessons

**A green test can test a different program (D-166).** A screenshot test for the calculations dialog set `Width = 760`, while production set no width and ran at 440. The frame was clean, every assertion passed, and the dialog a user opened was clipped. The fix was a rule that a test may not override production sizing: a test that supplies a value the app does not supply is a test of a different program.

**A default-size screenshot cannot catch a shrink-only bug (D-169).** The same dialog rendered correctly at 800 px and fell apart when shrunk: its root was a vertical `StackPanel`, which lays out every child at its desired height, so the footer sat about 1,900 px below the window and the unbounded scroll viewer reported `Extent == Viewport`. A `Grid` with `Auto/*/Auto` rows and a bounded body fixed it, and the rule now requires a resize test to confirm the change took effect and to assert position rather than a flag.

**A constant can be wrong in every document at once (D-172).** The clinic opens at 08:15, but the project's own documents said 09:00, so every session was 45 minutes too long and every per-session count and divisor was consistently wrong. No test could see it because code and documents agreed with each other. The fix corrected the calendar, fitting unit, captions, and documentation together: consistency is not correctness.

**A file write must be asserted at the file (D-185).** `WidgetPreferences.Load(path)` returned the object `System.Text.Json` had built, which satisfied the parameterless constructor and carried the default `~/.config/OpdSimulator/ui.json` instead of the caller's path, so a preferences object loaded from a temp file wrote to the developer's real settings. The natural test — "toggling a widget updates the visible list" — passed under both broken and fixed code; only re-reading the file from disk failed against the bug.

**A parsed flag can be silently ignored (D-205).** The CLI parsed, validated, and echoed `--start-day`, but handed the engine a Monday calendar, so `--start-day Saturday` simulated Monday–Thursday beneath a receipt that said Saturday. A test that exercised the flag only at its default could not see it; the fix passes the resolved start day into the calendar and asserts the resolved sessions.

The pattern repeats: the program can be green, the frame clean, and the documents in agreement while the user still sees the wrong thing. The later rules are responses to that pattern.

## 7.5 Limitations

**Table 7.4 — Limitations and corresponding future work**

| Limitation | Effect on the claims | Future work |
|------------|----------------------|-------------|
| Token generator not built | The PRD's extra feature is absent | Tokens and estimated waits in a tab |
| Help placeholder; no presets | Guide and saving unusable | Render the manual; versioned preset store |
| Validation only c = 1, steady state | Multi-server and transient arithmetic unproven | c = 2/3 rows; transient experiments |
| One seed per validation | No confidence intervals | Replications with mean and 95 % CI |
| Synthetic or de-identified data | Parameters may not represent the clinic | Protocol for a real de-identified capture |
| No appointments, priorities, reneging | Common behaviour omitted | Scheduling, priority classes, patience |
| No breaks or shifts | Capacity constant within a session | Server schedules and breaks |
| Six families only | Erlang and Weibull unavailable | Add fitters if required |
| Linux only verified | Windows claim unproven | Run the dead state on Windows |
| Frames and keyboard unreviewed | Visual quality not certified | Owner review and keyboard pass |
| Performance unmeasured | Four NFRs unproven | Stopwatch benchmarks and a CI gate |

One limitation deserves its own sentence. When a file is loaded, the configuration adopts the file's stage names in place when the count matches, but it does not adopt a different count; a mismatch produces a warning and an explicit "Sync stages from data" action rather than silently deleting the user's configuration. A report saying "the stage list follows the file" without that qualification would overstate the behaviour.

## 7.6 Summary

The simulator achieves its core technical objectives: a correct DES engine, a data-driven fitting pipeline, a statistically checked input model, a multi-stage clinic network, a usable GUI, and a reproducible validation report. It does not achieve every planned feature, and Chapter 8 sets out the remainder.

---

# 8. Conclusion and future work

## 8.1 Contributions

The project contributes a complete, explainable simulation workflow for a three-stage OPD clinic:

- a UI-independent DES engine with a FEL, FIFO queues, parallel servers, probabilistic routing, a clinic calendar, and deterministic replay;
- a data layer that loads CSV and XLSX, validates every row, derives inter-arrival and service samples, estimates `p_exit` and `p_bypass`, fits six families, and tests goodness of fit;
- an analytical layer that compares a run with M/M/c, M/G/c, and G/G/c under enforced assumptions;
- an Avalonia application with two paths, visible provenance, a gated Start, per-stage and per-server metrics, charts, a virtualised trace, and a calculations dialog;
- a headless CLI with eight verbs, including `validate`;
- 1,058 recorded cases at the last gate.

## 8.2 Objectives achieved

O1 (engine), O2 (network), O3 (calendar), O4 (data-driven modelling), and O7 (defensibility) are achieved: the mechanisms exist, are tested, and are documented. O5 is achieved for single-stage, single-server cases and partially for the network, where no closed form exists. O6 is largely achieved — three tabs, two paths, provenance, gate, charts, and trace — with visible gaps: the Help placeholder, the absent token generator, and outstanding keyboard and frame reviews. No objective is claimed beyond the evidence in Chapter 6.

## 8.3 Future work

**Table 8.1 — Future-work backlog**

| Priority | Item | Why it matters | Approach |
|----------|------|----------------|----------|
| High | Token generator | The PRD's extra feature | Sequential token per admitted arrival; wait estimate from queue and service rate; dedicated tab |
| High | Windows dead state | Cross-platform claim unproven | Run the documented sequence on Windows and record it |
| High | Keyboard-only acceptance | Accessibility claim unproven | Execute the checklist; fix focus order, Escape, focus return |
| High | Frame review | Visual quality asserted, not judged | Open the 30 frames; record defects; regenerate only unreviewed ones |
| High | Validation at c = 2 and c = 3 | The clinic uses multi-server stages | Add exact M/M/c rows; label c > 1 approximations as such |
| Medium | Replication study | Single-seed evidence is weak | N seeds; mean and 95 % CI |
| Medium | Manual and presets | Help is a placeholder; nothing can be saved | Render embedded Markdown; versioned JSON store |
| Medium | Performance benchmarks | Four NFRs unmeasured | Stopwatch tests for the four targets |
| Medium | Stage-count adoption | Current behaviour is a partial brief | Decide adopt-or-warn; update tests |
| Low | Appointments, priorities, breaks; Erlang/Weibull; CI | Broader model and automated builds | Add schedules, classes, patience, fitters, `ci.yml` |

The first five items most affect the credibility of current claims; the rest broaden the model without being required to defend what exists.

## 8.4 Concluding remarks

The simulator is a substantial student project: a real engine, a real data pipeline, a real statistical layer, a real interface, and a documentation trail that makes the work auditable. Its strongest feature is not any single algorithm but the decision to make the whole chain visible — data, fit, parameters, run, metrics, and assumptions — and to record evidence at each step.

The project also shows where transparency is hard. A test can pass against the wrong program, a document can agree with a wrong constant, and a clean frame can hide a clipped dialog. The later verification rules are the response to those failures, and they are as much a result as the simulator.

The defensible position for the viva is this: the core engine and data pipeline are implemented and tested; analytical validation passes for single-stage, single-server cases; the network, calendar, and UI are implemented with documented acceptance gaps; and the token generator, manual, presets, Windows verification, and performance numbers are future work. That position is narrower than "the project is finished", and stronger because it is true.

---

# References

[1] J. Banks, J. S. Carson, B. L. Nelson, and D. M. Nicol, *Discrete-Event System Simulation*, 5th ed. Upper Saddle River, NJ, USA: Pearson, 2010.

[2] A. M. Law, *Simulation Modeling and Analysis*, 5th ed. New York, NY, USA: McGraw-Hill, 2015.

[3] D. Gross, J. F. Shortle, J. M. Thompson, and C. M. Harris, *Fundamentals of Queueing Theory*, 5th ed. Hoboken, NJ, USA: Wiley, 2018.

[4] D. G. Kendall, "Stochastic processes occurring in the theory of queues and their analysis by the method of the imbedded Markov chain," *Ann. Math. Statist.*, vol. 24, no. 3, pp. 338–354, Sep. 1953.

[5] J. D. C. Little, "A proof for the queuing formula: L = λW," *Oper. Res.*, vol. 9, no. 3, pp. 383–387, May–Jun. 1961.

[6] A. O. Allen, *Probability, Statistics, and Queueing Theory with Computer Science Applications*, 2nd ed. San Diego, CA, USA: Academic Press, 1990.

[7] J. F. C. Kingman, "The single server queue in heavy traffic," *Math. Proc. Cambridge Philos. Soc.*, vol. 57, no. 4, pp. 902–904, Oct. 1961.

[8] W. G. Cochran, "The χ² test of goodness of fit," *Ann. Math. Statist.*, vol. 23, no. 3, pp. 315–345, Sep. 1952.

[9] Project Team, "Product requirements document, version 1.17.2," OPD Clinic Queue Simulator, Department of Computer Science, UBIT, University of Karachi, Karachi, Pakistan, internal document, 2026.

[10] Project Team, "Design decision log," OPD Clinic Queue Simulator, Department of Computer Science, UBIT, University of Karachi, Karachi, Pakistan, internal document, 2026.

[11] Project Team, "Developer launch guide," OPD Clinic Queue Simulator, internal document, 2026.

[12] W3C, "Web Content Accessibility Guidelines (WCAG) 2.1," W3C Recommendation, Jun. 2018. [Online]. Available: https://www.w3.org/TR/WCAG21/

[13] Microsoft, ".NET 8 documentation," Microsoft Corp., 2024. [Online]. Available: https://learn.microsoft.com/dotnet/

[14] Avalonia UI, "Avalonia documentation," 2024. [Online]. Available: https://docs.avaloniaui.net/

[15] Math.NET, "Math.NET Numerics documentation," 2024. [Online]. Available: https://numerics.mathdotnet.com/

[16] ClosedXML, "ClosedXML repository," 2024. [Online]. Available: https://github.com/ClosedXML/ClosedXML

[17] J. Close, "CsvHelper documentation," 2024. [Online]. Available: https://joshclose.github.io/CsvHelper/

[18] Serilog, "Serilog documentation," 2024. [Online]. Available: https://serilog.net/

[19] LiveCharts, "LiveCharts2 documentation," 2024. [Online]. Available: https://livecharts.dev/

[20] xUnit.net, "xUnit.net documentation," 2024. [Online]. Available: https://xunit.net/

[21] Project Team, "Analytical validation report," OPD Clinic Queue Simulator, internal artefact, 2026.

---

# Appendix A — Sample data schema

The loader accepts CSV and XLSX and reads the first worksheet for XLSX. Column names are matched case-insensitively after trimming.

**Table A.1 — Sample data schema**

| Column | Required | Meaning | Used for |
|--------|----------|---------|----------|
| `arrival_time` | Yes | Patient arrival time | Inter-arrival sample; ordering |
| `departure_stage` | Yes | Stage at which the patient left | `p_exit`, `p_bypass`, routing |
| `session_date` | Optional | Date or date-time of the session | Multi-day grouping; window |
| `<stage>_start` | Optional pair | Service start at the stage | Wait and service time |
| `<stage>_end` | Optional pair | Service end at the stage | Service time; stage detection |

Canonical prefixes are `reception`, `screening`, and `doctor`. A file may omit a stage pair, and the detected stage count follows the columns. A pair that exists but is blank on some rows is an issue unless the row matches a forgivable bypass pattern.

```csv
arrival_time,departure_stage,reception_start,reception_end,screening_start,screening_end,doctor_start,doctor_end
8:15,Doctor,8:16,8:18,8:18,8:22,8:23,8:28
```

Committed fixtures are a 60-row two-stage sample, a 20-row clean three-stage sample, a 50-row variable-service sample, a 60-row multi-session sample, a 20-row bypass sample, a 9-row over-capacity sample, and a 108-row de-identified clinic-shaped capture. All are synthetic or de-identified; a real capture should not be committed.

---

# Appendix B — Reproduction commands

**Table B.1 — Reproduction commands**

| Purpose | Command |
|---------|---------|
| Build and test | `dotnet restore` → `dotnet build --no-restore -c Release` → `dotnet test --no-build -c Release` |
| Launch the GUI | `dotnet run --project src/OpdSimulator.App -c Release` |
| M/M/c validation | `dotnet run --project src/OpdSimulator.Cli -- validate --lambda 0.5 --mu 0.8 --servers 1 --horizon 200000 --seed 42 --ca2 1 --cs2 1 --model M/M/c` |
| M/G/c validation | `dotnet run --project src/OpdSimulator.Cli -- validate --lambda 0.5 --mu 0.8 --ca2 1 --cs2 2 --model M/G/c --horizon 200000` |
| G/G/c validation | `dotnet run --project src/OpdSimulator.Cli -- validate --lambda 0.7 --mu 0.8 --ca2 0.25 --cs2 2 --model G/G/c --horizon 200000` |
| Validate a file | `dotnet run --project src/OpdSimulator.Cli -- verify samples/sample_3stage_clinic.csv` |
| Fit a file | `dotnet run --project src/OpdSimulator.Cli -- fit samples/sample_3stage_variable.csv` |
| Write a trace | `dotnet run --project src/OpdSimulator.Cli -- trace --lambda 0.5 --mu 0.8 --servers 1 --horizon 1000 --seed 42 --out /tmp/trace.txt` |

The GUI launch and analytical commands were exercised in the recorded gate; output depends on the working tree and the seed.

---

# Appendix C — Viva preparation notes

1. **Why DES rather than a fixed-step simulation?** Time is data; the clock jumps between events, so no time is wasted on empty intervals.
2. **Why is the engine single-threaded?** A run owns its state and random source, which makes replay easy and removes locks; the UI moves long work off its own thread.
3. **How do you know it is correct?** Analytical comparison at 5 %, same-seed replay, golden metric and trace regressions, and 1,058 recorded cases.
4. **Why refuse ρ ≥ 1?** Steady-state formulas do not exist, and a finite run would be dominated by an ever-growing queue; the refusal names every offender.
5. **Why propagate probability mass for arrival rates?** A downstream stage can receive patients from more than one route, so a single product is wrong when a bypass exists.
6. **Why is queue length time-weighted, and why does operating time exclude the empty tail?** Sampling at event times is biased by event frequency; the area under the step function divided by operating time is exact. Utilisation should measure the period served, not idle time after the last patient.
7. **Why chi-square before AIC, and why equal-probability bins?** Chi-square tests acceptability and AIC chooses among acceptable families; equal-probability bins keep expected counts uniform and avoid empty tail bins.
8. **Why method of moments for gamma, and why two arrival estimates?** The gamma MLE has no closed form; within-session gaps and arrivals over operating minutes answer different questions, and the user chooses.
9. **What would you do with more time?** Token generator, Windows verification, keyboard pass, c = 2/3 validation, replications, performance benchmarks.

A good answer gives a definition, a reason, and a consequence: "ρ is λ/(cμ); at 1 the queue has no steady state; so the engine refuses the run and lists every unstable stage."

---

# Appendix D — Open items

The following items remain open for the owner before submission.

- **Cover details.** Semester, submission date, and roll numbers must be filled from course and student records.
- **Final test gate (§6.2).** Recorded 15 December 2026 from a dead state: 1,058/1,058 in Release and Debug. Re-run only if source changes again before submission.
- **Manual verification (§5.10, §6.6).** Run the Windows dead state, a keyboard-only pass, and a human review of the screenshot frames.
- **Performance benchmarks (§6.7).** Add stopwatch measurements against NFR-3, NFR-6, NFR-10, and NFR-11.
- **Typesetting.** Insert page numbers and confirm caption placement; captions sit above figures here.
- **AI-assistance declaration.** Add to the front matter if course policy requires it.

**End of preliminary draft.**
