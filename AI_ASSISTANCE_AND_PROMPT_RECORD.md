# AI-Assisted Development Record

# 1. Statement of Responsible AI Use

AI coding agents were used as development assistants to draft and refine code, propose designs, document decisions, and help review requirements during the build of the OPD Clinic Queue Simulator. The team defined the problem, supplied requirements and domain rules, selected among alternatives, reviewed the resulting application, and accepted or rejected each change.

---

# 2. General Requirements and Prompt Themes (All Members)

These instructions applied to every member's contribution and were required to be followed throughout the build.

## 2.1 AI Collaboration and Project Discipline

| Prompt / requirement theme | What was required |
|---|---|
| Work from the project's persistent records | Before starting work, read the current task list, design decisions, requirement records, known blockers, and relevant project documents; update them when work changes state. |
| No silent assumptions | Ambiguous requirements had to be raised or recorded as unverified assumptions; no assumption was to be hidden inside code. |
| Requirement traceability | Every delivered requirement was tracked from its description to the part of the application that implemented it and the design decision that shaped it; speculative or orphan requirements were not allowed. |
| Decision logging | Every significant choice was recorded with the date, decision, rationale, implementation details, impact, and alternatives considered. |
| Change logging | Requirement updates and bug fixes were recorded with a status tag, date, previous state, and new state. |
| Shared documentation duty | Documentation and traceability were maintained collaboratively by all members as their workstream changed requirements, design, or behaviour; no separate documentation owner is claimed. |
| Honest status reporting | Completed work, in-progress work, blockers, and next steps had to be reported accurately at each stage. |

## 2.2 Typical Prompt Pattern Across Workstreams

1. **State the requirement** — describe the desired behaviour and its context.
2. **State the constraints** — preserve existing behaviour where required, follow project conventions, and keep the implementation simple.
3. **Request investigation** — read the relevant existing code and records before changing anything.
4. **Request implementation** — make the smallest coherent change that satisfies the requirement.
5. **Request explanation** — explain what changed and how it satisfies the requirement, and update the living project records.
6. **Review and refine** — the owner identifies visual, semantic, or usability gaps; the agents correct them without regressing earlier requirements.

---

# 3. Frontend and QA — Zayan

**Ownership summary:** Desktop user interface, visual design system, reusable Avalonia controls, configuration and results workflow, Input, Theory, Help, and About navigation surfaces, frontend validation and feedback behaviour, visual verification, and walkthroughs.

## 3.1 Main Requirement Areas

- **Layout and interaction:** desktop shell with configuration and results panels, responsiveness, scrollable configuration panel, collapsible sections, clear/reset actions, keyboard navigation, labelled controls, tooltips, inline validation, disabled-state explanations, themed dialogs, and notifications.
- **Configuration surfaces:** model and distribution choices, stage and server rows, arrival/service inputs, time units, horizon settings, seed, exit probability, priority settings, validation messages, and Start-action gating.
- **Results surfaces:** user-selectable results widgets, run summary, per-stage metrics, chi-square results, histograms, queue-length chart, per-server utilisation, event trace, analytical validation, calculations view, and report/export actions.
- **Input analysis surfaces:** file preview table, validation feedback, fitted distribution charts, chi-square verdicts, historical utilisation, observation-window context, recorded server counts, and fit captions.
- **Tabs and guidance:** Simulation, Input, Theory, Help, and About surfaces; embedded user guide with search and section navigation; deep links from fields to relevant help sections.
- **Theory tab presentation:** clear single-server queueing formulas, worked substitutions, notation, and visible outcomes for every validation attempt.
- **Analytical validation presentation:** explain what the comparison does, why a model may be unavailable, why a default clinic-day run cannot be treated as steady state, and how the dedicated steady-state action works.
- **Visual refinement:** improve navigation, layout density, charts, timelines, patient journey presentation, formula notation, and task-first help while preserving simulation outputs.

## 3.2 Prompt and Request Outline

| Prompt / request area | What was requested | Resulting features |
|---|---|---|
| **Build the desktop shell** | Create a modern Avalonia desktop layout with a left configuration panel and a right results panel that works on Linux and Windows. | Main window shell, navigation tabs/rail, config/results layout, responsive behaviour. |
| **Welcome and startup experience** | Provide a welcome card explaining the project and workflow; start with empty configuration and no automatic restore; provide an About page with contributor and project details. | Welcome card, live configuration preview, empty startup state, About page. |
| **Configuration form design** | Build a clear configuration panel covering model notation, distributions, stages, servers, arrival/service parameters, time units, horizon, seed, exit probability, priority settings, and reset/clear actions. | Structured Simulation Setup panel with collapsible sections, scrollable fields, fixed setup steps, pinned primary action. |
| **Reusable control library** | Replace one-off layout code with shared themed components so fields, dropdowns, dialogs, notifications, collapsible sections, info icons, and data preview behave consistently. | Shared controls for validated fields, dropdown wrappers, dialogs, toasts, collapsible sections, info icons, pinned footers, and data preview tables; shared theme resources. |
| **Validation and failure feedback** | Show validation errors inline with cause and remedy, mark the field visually and textually, focus the first invalid field, explain disabled states, and avoid showing unsolicited error banners before user interaction. | Inline validation, error icon plus message, blur validation, immediate clearing after correction, honest Start-gate feedback, deferred banner behaviour. |
| **Results panel widgets** | Build a results panel with run summary, metrics, chi-square results, histograms, queue-length chart, per-server utilisation, event trace, analytical validation, calculations, and report/export actions; let users choose Results-tab widgets. | Results dashboard, customisable widget list, metric sections, virtualised event trace, chart controls, analytical validation widget, export actions. |
| **Data preview and input analysis** | Provide a preview table for the loaded file and an Input tab for validation results, fitted distribution charts, chi-square verdicts, historical utilisation, observation window, and recorded server counts. | Virtualised preview with sorting and error states, Input-tab analysis layout, historical performance views, fit captions. |
| **Tabs and in-program guidance** | Organise the app into Simulation, Input, Theory, Help, and About; embed the user guide with section navigation and search; link help icons to relevant guide sections. | Tab navigation, searchable Help panel with rendered guidance, help deep links, About page. |
| **Theory tab presentation** | Present M/M/1, M/G/1, and G/G/1 worked substitutions and formulas clearly, with readable notation and visible outcomes. | Theory tab with formula sheet, input substitution panels, clear notation, and validation outcomes. |
| **Analytical validation clarity** | Make the analytical validation widget explain what it compares, why a model is unavailable, what an empty/refused state means, and how the dedicated steady-state run works. | Explanatory widget states, model selector, steady-state action/progress display, refusal wording. |
| **Accessibility and keyboard navigation** | Make the interface fully keyboard navigable with visible focus indicators, sensible tab order, accessible names, tooltips, and no mouse-only actions. | Keyboard-accessible views and dialogs, accessible labels and help affordances. |
| **Visual refinement rounds** | After owner review, refine the frontend: collapsible navigation, dashboard styling, clinic identity and app icon, adaptive window sizing, readable analysis panes, horizontal preview scrolling, clearer notation, annotated charts, patient journey/Gantt views, server timelines, and task-first Help. | Layout and visual improvements without changing simulation semantics. |
| **Frontend quality review** | Verify frontend behaviour by launching or remotely walking through the user click sequence; check resizing, scrolling, visibility, keyboard reachability, and consistency between setup, model, and results. | Frontend walkthrough checks, layout and resize checks, visual records, consistent labels and units, no clipped controls or misleading summaries. |

## 3.3 Key Design Decisions

- Colours, fonts, spacing, and radii live in one theme resource so the whole app can be restyled consistently.
- Standard prebuilt dropdown controls replaced the earlier custom searchable dropdown after owner review; labels, placeholders, tooltips, and help links remain.
- Validation messages appear after the user interacts with a field; the summary banner stays silent on launch and appears only after real input.
- The configuration panel keeps its setup title and steps visible while the fields scroll, with the primary action always reachable.
- Results widgets are user-selectable, while the Input tab's analysis set is fixed and describes the loaded data.
- Input-side analysis describes the uploaded data; Results-side widgets describe the completed run.
- A dedicated steady-state analytical comparison is available from its widget without replacing the visible clinic-day results.
- The Theory tab uses one canonical formula set and presents mean-wise inputs by showing the reciprocal conversion step.
- Frontend refinements must preserve existing simulation outputs and must not hide controls that genuinely cannot affect the active run.

---

# 4. Data Collection and Preparation — Anas

**Ownership summary:** Clinic data collection requirements, timestamp verification, dataset structure, CSV/XLSX data preparation rules, data-validation semantics, screening exit interpretation, observation-window rules, and historical data quality expectations.

## 4.1 Main Requirement Areas

- **Dataset format:** accept `.xlsx` (primary) and `.csv` (fallback); require arrival timestamp, per-stage start/end timestamps, and departure stage columns.
- **Timing derivation:** compute inter-arrival times from consecutive arrival timestamps; compute per-stage waiting and service times from matched start/end timestamps.
- **Data validation:** reject missing, non-numeric, unsorted, duplicate, or inconsistent stage-pair records and report specific issues.
- **Screening exit interpretation:** compute exit probability from the departure-stage column over the screened population only; handle records ending at Reception as warnings excluded from the exit denominator; reject files with no screened patients.
- **Incomplete-record rules:** define exactly which missing timestamp patterns are acceptable and which are errors, so incomplete records cannot be mistaken for valid routing.
- **Mode and unit consistency:** validate whether uploaded values match the selected rate-wise or mean-wise interpretation; warn on mismatch instead of silently reinterpreting.
- **Observation windows and arrival-rate estimates:** support an optional session-date column with accepted date formats, exclude closed-day rows from the observation window without rejecting historical data, and separate cross-session gaps from the fitting sample.
- **Dual arrival-rate reporting:** expose both the fitted arrival rate and the observation-window arrival rate as separate values with a recorded source choice.
- **Recorded server details:** support optional per-server identity columns, compute recorded server counts and historical stage utilisation, and allow one-time seeding of simulation settings from those counts.
- **Clinic domain assumptions:** document the 165-minute operating session (8:15–11:00 AM), Monday–Thursday and Saturday operation, and out-of-scope behaviour such as leaving at Reception.

## 4.2 Prompt and Request Outline

| Prompt / request area | What was requested | Resulting features |
|---|---|---|
| **Define the clinic dataset shape** | Establish the primary Excel and fallback CSV structure using clinic visit timestamps and stage records. | Documented dataset contract and column rules for arrival time, stage start/end times, and departure stage. |
| **Derive timing samples correctly** | Compute inter-arrival times from consecutive arrivals and per-stage wait/service times from the matching stage timestamps; keep arrival-order validation scoped to one operating session. | Inter-arrival derivation, per-stage wait/service derivation, session-aware ordering rules. |
| **Timestamp verification** | Verify timestamps are present, numeric/time-like, ordered where required, and internally consistent; reject bad records with specific issue reporting. | Validation issue model and rejected-file feedback with named reasons. |
| **Screening exit probability** | Define exit probability from the departure-stage column over the screened population; treat arrival records ending at Reception as warnings excluded from the denominator; reject files with no screened patients. | Explicit screened-patient denominator, Reception warning handling, exit-probability calculation. |
| **Incomplete-record policy** | Decide exactly which incomplete timestamp patterns are acceptable and which are data errors; never guess missing care records. | Strict validation rules for incomplete stage records and missing timestamps. |
| **Interpretation consistency** | Validate uploaded values against the chosen rate-wise or mean-wise interpretation mode and warn on mismatch. | Unit-safe warnings without silent re-interpretation. |
| **Observation window and dual rate estimates** | Support an optional session-date column in accepted formats; exclude clinic-closed days from the observation window without rejecting historical data; expose fitted and window arrival rates separately with a recorded source choice. | Session-aware window selection, two distinct arrival-rate estimates with source tracking. |
| **Recorded server counts and historical utilisation** | Support optional per-server identity columns; compute recorded server counts and historical stage utilisation; allow a one-time “use for simulation” action. | Per-server historical context and one-time seeding of simulation settings. |
| **Operating-session awareness** | Ensure prepared data respects clinic sessions: arrivals reset per session/date, closed days are valid historical data, and session boundaries do not contaminate inter-arrival estimates. | Session-aware validation and documentation. |
| **Document domain assumptions** | Capture clinic operating rules and data definitions, including the 165-minute session and out-of-scope behaviours. | Domain reference and assumptions register. |

## 4.3 Key Design Decisions

- Fitted arrival rate and observation-window arrival rate are separate values with a recorded source choice, not one number masquerading as another.
- Cross-session time gaps are excluded from the fitting sample, while the observation window is reported explicitly.
- The exit-probability denominator is named as screened patients, never an ambiguous "candidates" count; a file with no screened patients is rejected rather than reported as a meaningless ratio.
- Incomplete stage records follow strict rules: missing Reception data is always rejected; other missing timestamps are accepted only when consistent with recorded downstream care.
- Per-server identity columns are optional; their absence does not change existing file behaviour, while their presence enables historical server counts and utilisation.
- Clinic-closed days present in historical data are valid data but excluded from the observation window; they are not treated as file errors.

---

# 5. Core Simulation Engine and Priority Extensions — Taha

**Ownership summary:** Discrete-event simulation engine, event scheduling, simulation clock, queues, servers, patient processing, multi-stage network, exit routing, calendar and session handling, engine statistics collection, stability refusal, reproducibility, stage-count limits, connected-network auditing, and priority scheduling with per-class statistics.

## 5.1 Main Requirement Areas

- **Discrete-event engine:** event list, simulation clock in minutes, patient entities, FIFO queues, servers, and seeded random streams.
- **Multi-stage network:** N-stage generic design supporting one to three configured stages, with configurable server counts and per-stage service distributions; standard clinic flow is Reception → Screening → Doctor.
- **Exit routing:** apply exit probability after Screening; carry patient identity through stages.
- **Clinic calendar and sessions:** 165 operating minutes from 8:15–11:00 AM; open Monday–Thursday and Saturday; skip Friday/Sunday without counting them as sessions; services in progress finish after close; stop admission at daily cap or close; support single-day and multi-day horizons.
- **Priority scheduling:** FIFO, non-preemptive priority, and preemptive priority per stage; per-class statistics; priority weights normalised when sampling; interrupted work resumes without resampling; equal priority follows original stage arrival order; disabled priority preserves FIFO behaviour and random streams; blocked demand is reflected in admission-cap accounting.
- **Event logging and traceability:** record every simulated event with time, patient, stage, queue lengths, server state, and random-draw information where enabled.
- **Engine statistics collection:** track per-stage waiting time, queue length, served counts, per-server utilisation, session totals, not-admitted arrivals, service spans, and patient journey records directly in the engine.
- **Stability and bounds checks:** compute per-stage traffic intensity before running; refuse when any stage is unstable and report every unstable stage with its inputs; assert utilisation stays within valid bounds.
- **Stage and network consistency:** allow one to three stages only and reject larger stage counts without silently truncating saved data; audit connected stages and report actual observed stage admissions separately from offered and cap-adjusted expected rates.
- **Reproducibility:** deterministic output for a fixed seed; no hidden global random state; new features that are disabled must not consume random draws or alter prior results.
- **Analytical boundary support:** expose the actual topology, inflow basis, and scheduling mode so analytical comparisons can be refused when their assumptions are not met.

## 5.2 Prompt and Request Outline

| Prompt / request area | What was requested | Resulting features |
|---|---|---|
| **Discrete-event engine foundation** | Build a discrete-event simulator with an event list, an internal minute clock, patient entities, queues, servers, and deterministic seeded random streams. | Event scheduling loop, simulation clock, patient lifecycle, queue/server handling, seeded randomness. |
| **Generic multi-stage network** | Make the engine multi-stage generic from the start while supporting the clinic's standard three-stage flow with configurable server counts and per-stage service distributions. | Generic topology and stage configuration for one to three stages. |
| **Exit routing** | Apply exit probability after Screening and carry the same patient through remaining stages. | Post-screening exit decision and patient identity preservation. |
| **Clinic calendar and operating sessions** | Model 165 operating minutes per session from 8:15 to 11:00 AM, open Monday–Thursday and Saturday; skip closed Friday/Sunday without counting them as sessions; let in-progress services finish after close; stop admission at daily cap or close; support single-day and multi-day horizons. | Session calendar, arrival window, drain-to-completion behaviour, operating-session horizon, multi-day runs. |
| **Initial patient admission and FIFO flow** | Assign each admitted patient an identity and record; preserve first-come-first-served ordering in FIFO queues. | Patient entity model and FIFO server assignment. |
| **Event logging and traceability** | Record every event with time, patient, stage, queue lengths, server state, and random information at the configured trace level. | Engine trace records sufficient for the event trace view and optional report appendix. |
| **Engine statistics collection** | Track wait, queue length, served counts, per-server utilisation, per-session totals, not-admitted arrivals, service spans, and patient journey records without reconstructing them from a lossy trace. | Engine statistics collectors, per-server busy accounting, patient records, session totals. |
| **Stability refusal** | Compute per-stage traffic intensity from routed stage inflow; refuse to run when any stage is unstable and report all unstable stages with their λ, server count, μ, and ρ values; assert utilisation bounds. | Stability gate and named diagnostic refusal. |
| **Priority scheduling** | Add FIFO, non-preemptive priority, and preemptive priority per stage with per-class statistics. Allow only strictly higher priority to interrupt a lower-priority busy patient; resume remaining work without resampling; use original stage arrival order for equal priority; normalise priority weights when sampling; keep disabled priority identical to FIFO. | Priority queues and disciplines, interruption/resume state, per-class wait/served statistics, priority weights and class distribution from data where supplied. |
| **Stage limit and connected-network integrity** | Enforce one to three stages across configuration and validation; reject more without silent truncation. Audit that connected stages have a valid external arrival stream and report actual observed stage admissions over operating time separately from expected rates. | Stage-count validation, network topology audit, observed-inflow reporting. |
| **Analytical boundary conditions** | Ensure the engine records the conditions needed for analytical comparison validity, including scheduling discipline and upstream arrival behaviour. | Shared applicability contract between engine output and analytical validation. |
| **Reproducibility and fairness checks** | Verify deterministic output for a fixed seed, preserve random streams when new features are disabled, and ensure random draws occur only when their feature is active. | Seeded random streams and legacy-preserving branching. |

## 5.3 Key Design Decisions

- The engine uses one event list and one simulation clock; service completions are tied to exact event identities so discarded interrupted events cannot advance the clock.
- The engine is N-stage generic and limited to one to three stages, rather than hard-coding a three-stage network.
- Patient identity is preserved through stages; arrivals are generated externally and routed internally rather than regenerated at each stage.
- Operating sessions are the unit of a multi-day horizon: closed days consume calendar time but not a requested session count.
- Services already in progress finish after closing time, while admission stops at closing time or the daily cap.
- Priority is optional per stage; disabled priority preserves FIFO behaviour and existing random draws. Preemptive priority resumes remaining work without resampling and uses deterministic tie-breaking.
- Equal-priority patients retain original stage arrival order, including after interruptions.
- Stability is a pre-run gate: if any stage has traffic intensity at or above one, the run is refused with every unstable stage named.
- Service spans are collected in the engine so interruptions and gaps are preserved independently of trace verbosity.
- Stage admissions are reported from actual observed flows over operating time, separate from offered and cap-adjusted expected rates.

---

# 6. Statistical and Queueing Analysis and Theory — Shayan

**Ownership summary:** Distribution fitting, maximum likelihood estimation, model selection, chi-square goodness-of-fit, fitted histograms, queueing formulas, analytical validation models, stability bands and performance measures, and the Theory tab's single-server textbook calculations and formula logic.

## 6.1 Main Requirement Areas

- **Distribution fitting:** fit selected distributions by maximum likelihood for inter-arrival and per-stage service samples; report parameters, means, rates, and family-appropriate inputs.
- **Chi-square goodness-of-fit:** default significance level 0.05, user-selectable; automatic bin count based on sample size; display observed, expected, chi-square, degrees of freedom, p-value, and accept/reject decision.
- **Fitted histograms:** render the observed histogram with the fitted PDF/PMF overlaid using the same bin count as the chi-square test.
- **Model selection:** compare distributions using AIC and chi-square; after owner review, select among fits not rejected by chi-square, preferring fewer parameters; report no automatic fit when none pass; refit automatically when the significance level changes.
- **Stability and performance measures:** show per-stage traffic intensity, per-server utilisation, performance measures, and stability bands; keep preview traffic intensity consistent with the run's routed inflow.
- **Analytical validation models:** exact M/M/c using Erlang-C formulas; M/G/c using Allen–Cunneen scaling (Pollaczek–Khinchine exact at one server); G/G/c using Allen–Cunneen scaling (Kingman at one server). Coefficient-of-variation inputs must come from configured arrival/service distributions, never assumed or refitted from output.
- **Applicability checks:** require a steady-state horizon of 100,000 simulated minutes, stable stages, FIFO discipline, no calendar/cap transients, appropriate Poisson inflow assumptions for multi-stage decomposition, and per-model distribution requirements. A refused model leaves the table empty and names the reason plus an applicable alternative.
- **Dedicated steady-state validation:** run the current configuration for 100,000 minutes in diagnostic mode without replacing the visible clinic-session results.
- **Theory tab calculations:** single-server M/M/1, M/G/1, and G/G/1 worked substitutions, formula sheet, clear notation, and visible outcomes for every validation attempt.
- **Data-side versus run-side statistics:** input analysis describes the uploaded file; run analysis describes the completed simulation; the two must not be mixed.

## 6.2 Prompt and Request Outline

| Prompt / request area | What was requested | Resulting features |
|---|---|---|
| **Distribution fitting foundations** | Fit selected distributions by maximum likelihood for inter-arrival and per-stage service samples; report fitted parameters and rates. | Fitting service and fit reports for arrival and service data. |
| **Chi-square goodness-of-fit** | Compute chi-square with default 0.05 significance (user-selectable), automatic bin count, and display observed, expected, chi-square, degrees of freedom, p-value, and decision. | Chi-square calculator and result display. |
| **Histograms with fitted curves** | Render the observed histogram and overlay the fitted PDF/PMF with the same bin count as the chi-square test so visual and statistical evidence agree. | Fitted distribution histograms with consistent binning. |
| **Model selection and automatic fitting** | Compare distributions with AIC and chi-square; select among non-rejected fits preferring fewer parameters; report no automatic fit when none pass; refit automatically when the significance level changes. | Automatic fit report, selection logic, and user-visible fit captions. |
| **Stability and performance measures** | Display per-stage traffic intensity, per-server utilisation, performance measures, and stability bands; keep preview values consistent with the run's routed inflow. | Stability-banded performance display and shared preview/run rho calculation. |
| **Analytical validation: exact M/M/c** | Implement exact Erlang-C formulas for M/M/c stages: server-occupancy probability, wait probability, queue length, wait time, total time, and total number in system, with traffic-intensity below one. | Exact M/M/c analytical reference. |
| **Analytical validation: M/G/c and G/G/c** | Add model selector with M/G/c (Allen–Cunneen; Pollaczek–Khinchine at one server) and G/G/c (Allen–Cunneen; Kingman at one server), using configured coefficient-of-variation values rather than assuming one; state applicability and name an alternative when refused. | Multi-model analytical engine with model-specific applicability and refusal reasons. |
| **Steady-state guard and dedicated validation run** | Do not present transient clinic-day results as steady-state validation; require a long steady-state horizon, stable stages, FIFO discipline, no calendar/cap transients, and appropriate inflow conditions; offer a dedicated steady-state run that keeps the original results visible. | Applicability gate, 100,000-minute steady-state action, comparison table showing simulated versus theoretical wait and queue length and percentage difference. |
| **Priority and network applicability** | Refuse analytical comparison when priority scheduling is active on a non-FIFO stage or when downstream stages do not satisfy the assumed arrival process; explain why in the widget. | Priority and network refusal rules in analytical validation. |
| **Theory tab calculations** | Build single-server textbook Theory tab for M/M/1, M/G/1, and G/G/1 with worked substitutions, formula sheet, clear notation, input validation outcomes, and consistency with the core analytical models. | Theory tab formulas, calculation steps, and results. |
| **Validation clarity** | Give every validation attempt a visible outcome, name the model/formula and inputs used, and explain why a model was refused. | Clear formula/result presentation and refusal messages. |
| **Statistical reporting integration** | Feed fitted parameters, chi-square verdicts, analytical rows, stability bands, and historical performance measures into the results and input views consistently, keeping data-derived and run-derived figures separate. | Consistent analysis data for Input and Results views. |

## 6.3 Key Design Decisions

- M/M/c is the exact reference because exponential arrivals and exponential service give a birth–death queue with closed-form Erlang-C results.
- M/G/c and G/G/c use Allen–Cunneen scaling of the Erlang-C reference; they are approximations, exact only in stated special cases such as one server with Pollaczek–Khinchine or Kingman when arrival variability equals one.
- Coefficient-of-variation inputs are read from the configured arrival and service distributions, never assumed to be one and never refitted from simulation output.
- Analytical validation refuses a run rather than showing a misleading table: the default 165-minute clinic day is transient, priority scheduling violates FIFO, and non-Poisson upstream stages break per-stage decomposition.
- The 100,000-minute steady-state action copies the current configuration with the same seed and distributions and runs without replacing the displayed clinic-session results.
- The Theory tab uses one canonical formula set from the core analytical model; mean-wise entry shows the reciprocal conversion step while the underlying model remains rate-based.
- Automatic fit selection favours simpler fits among those not rejected by chi-square and reports no automatic fit when none pass; changing the significance level triggers a full refit.
- Input-side analysis describes the loaded data; run-side analysis describes the simulation; the two are kept separate by design.

---

# 7. Backend Integration, Data Management and Reporting — Hamza

**Ownership summary:** Loading CSV/XLSX data into the application, binding UI inputs to the simulation engine, two-path configuration convergence, parameter resolution and validation wiring, preset persistence and management, background run orchestration, application logging and error handling, in-app guide integration, calculations workspace data, and run-bound PDF reporting and exporting.

## 7.1 Main Requirement Areas

- **Data loading and binding:** load Excel and CSV files through the data layer, expose validation issues to the interface, preserve the loaded file path, and provide clear missing/unreadable-file states without stale data.
- **Two-path configuration:** both "fit from data" and "enter parameters manually" must converge on the same simulation parameters; neither path may be broken or required.
- **Parameter precedence and provenance:** fitted service rates are the default; explicit per-stage edits must reach the run and be disclosed; fallback values must be clearly sourced; units converted once; preview and run must share one resolver.
- **Honest Start gate:** Start is enabled only when every visible, required field is valid and every stage has a resolvable service rate; the blocking reason names missing fields; hidden controls never block or affect the run; eligibility refreshes on every edit.
- **Run orchestration:** validate parameters, build network topology, run the engine in the background, marshal progress and results back to the interface, ignore obsolete background completions, and clear or preserve results according to the current run state.
- **Routing and configuration plumbing:** wire stage count, stage names, server counts, service distributions, exit probability, priority settings, calendar/horizon, and seed into the engine topology; reject invalid stage counts without truncating saved data.
- **Background fitting and analysis:** run automatic distribution fitting off the interface thread, apply results idempotently, refresh input analysis, captions, and histograms, and handle alpha changes and no-fit outcomes.
- **Analytical validation orchestration:** validate the current form, build a diagnostic-mode copy with a 100,000-minute horizon, run it in the background without replacing the visible clinic-session results, and return either comparison rows or the named refusal reason.
- **Preset system:** store presets as versioned JSON under application data; list, load, save, rename, duplicate, delete, import, and export; sanitise names; handle collisions case-insensitively; show a clear missing-file message and clear stale bindings; store widget/collapse preferences; provide no seeded demo preset and no automatic restore.
- **Configuration reset and persistence boundaries:** reset to defaults clears values and provenance; clear selections resets file and dependent state; persist only preset files and interface widget/collapse preferences; do not persist last-run configuration or results across launches.
- **Logging and global error handling:** configure structured logging to console, rolling application file, and separate error file; log simulation events, warnings, errors, and crash details; install global exception handlers; show a friendly dialog pointing to the log file.
- **In-app guide integration:** embed the user manual as an application resource; render it with an in-repository lightweight markdown parser; provide section list, search, keyboard shortcuts, and field deep links; keep the embedded copy aligned with the repository manual.
- **Calculations workspace:** provide a separate run-bound calculation surface with section navigation, observed and analytical inputs from the completed run, no rerun, and shared calculation rows used by both the interface and the PDF report.
- **PDF report and export:** generate a run-bound, selectable A4 vector PDF from the actual completed run snapshot using the existing charting dependency; include shared calculations, actual topology, patient-level records, charts, and optional complete recorded event appendix; keep the interface trace cap separate; generate on a background task.
- **Chart and results data delivery:** supply consistent data projections for results widgets, historical performance, patient journeys, Gantt views, and server timelines in both the interface and PDF; ensure snapshots use actual run configuration.
- **Cross-platform file handling:** use standard path APIs so presets, logs, settings, exports, and file loading behave consistently on Linux and Windows, including filename casing rules.

## 7.2 Prompt and Request Outline

| Prompt / request area | What was requested | Resulting features |
|---|---|---|
| **Data loading and binding** | Load Excel and CSV files through the data layer, expose validation issues and data bindings to the interface, preserve the loaded file path, and provide clear missing/unreadable-file states without stale data. | File loading service, data binding, validation-error surfacing, Input-tab data integration. |
| **Two-path configuration convergence** | Ensure both workflows converge on the same simulation parameters: fit from uploaded data and enter parameters manually. Neither path may be broken or required; both must populate every shared parameter field. | Shared simulation-parameter construction from both paths. |
| **Parameter precedence and provenance** | Implement service-rate precedence: explicit user edit, fitted rate, fallback list, then blank; keep fitted and typed values distinct; let explicit edits win and be disclosed; recompute preview topology from the same resolver as the run. | Precedence resolver, provenance labels, change persistence, shared preview/run topology. |
| **Honest Start gate and hidden-field rules** | Enable Start only when every visible required field is valid and every stage has a resolvable service rate; explain missing fields in the banner; hidden controls must not block or affect the run; refresh eligibility on every edit. | Completeness gate, blocked-message generation, visibility flags. |
| **Run orchestration and interface responsiveness** | Validate parameters, build topology, run the engine in the background, marshal results back, prevent obsolete background completions from replacing newer results, and clear/preserve results according to the current run state. | Run coordinator, asynchronous generation handling, results clearing rules. |
| **Routing and stage-configuration plumbing** | Wire stage count (one to three), stage names, server counts, service distributions, exit probability, priority settings, calendar/horizon, and seed into the engine topology; reject invalid stage counts without truncating saved data. | Topology builder, parameter mapping, priority and routing integration. |
| **Background fitting and analysis** | Run automatic distribution fitting off the interface thread; apply fitted values idempotently; refresh input analysis, captions, and histograms; handle alpha changes and no-fit outcomes; keep the interface responsive with re-entrancy control. | Background auto-fit service/apply pipeline and analysis refresh orchestration. |
| **Analytical validation orchestration** | When the user requests steady-state validation, validate the current form, build a parameter copy in diagnostic mode with a 100,000-minute horizon, run it in the background without replacing the Results panel's clinic-session run, and return comparison rows or the named refusal reason. | Steady-state validation runner, validation state management, background completion handling. |
| **Preset system** | Implement a cross-platform JSON preset store under application data (not executable folder or current directory): versioned schema, list/load/save/rename/duplicate/delete/import/export, sanitised names, case-insensitive collision handling, clear missing-file message and stale binding clearing, widget/collapse preferences, no seeded preset, no auto-restore, ignore legacy last-session files. | Preset store, preset mapping, preset manager wiring, keyboard shortcut. |
| **Configuration reset and persistence boundaries** | Reset to defaults clears values and provenance; clear selections resets file and dependent state; persist only preset files and interface widget/collapse preferences; never persist last-run configuration or results across launches. | Reset/clear workflows and persisted preference handling. |
| **Logging and global error handling** | Configure structured logging sinks from settings; log simulation start/end, warnings, errors, and crash details; install handlers for unhandled interface-thread, task, and application-domain exceptions; show a friendly dialog pointing to the log file. | Logging configuration, crash handlers, error dialog, dated crash logs. |
| **In-app guide integration** | Embed the user manual as an application resource, render it with a lightweight in-repository markdown renderer, provide section list and search in the Help tab, support deep links from field help icons, and keep the embedded copy aligned with the repository manual. | Guide asset loading, markdown renderer, section/search model, anchor navigation. |
| **Calculations workspace** | Create a separate run-bound calculation surface with section navigation, observed and analytical inputs from the completed run, no rerun, and shared calculation rows used by both interface and PDF report. | Calculations view and shared calculation row data contract. |
| **PDF report and export** | Generate a run-bound selectable A4 vector PDF from the actual completed run snapshot using the existing charting dependency: shared calculations, actual topology, patient-level records, charts, and optional complete recorded event appendix; keep the interface trace cap separate; generate on a background task. | PDF report generator, trace retention for appendix option, export controls. |
| **Chart and results data delivery** | Supply consistent data projections for results widgets, historical performance, patient journeys, Gantt views, and server timelines in both interface and PDF; ensure run snapshots use actual configuration and preserve outputs during visual upgrades. | Shared records and chart projections, snapshot capture, results data integration. |
| **Cross-platform file and path management** | Ensure every persisted file path uses standard path APIs, resolves under the correct application-data or user-selected location, and behaves consistently on Linux and Windows, including filename casing rules. | Path handling in presets, logs, settings, exports, and file loading. |

## 7.3 Key Design Decisions

- Both configuration paths converge on the same simulation-parameter object; a field populated by only one path is treated as a defect.
- Fitted values remain the default, while explicit user edits win, persist, and are clearly labelled as user-set; preview and run read the same value through one resolver.
- Hidden controls do not block Start and do not affect the run; only visible, in-use fields can explain a disabled Start action.
- Background runs carry a generation marker so obsolete completions cannot overwrite newer results; the steady-state analytical run does not replace the visible clinic-session results.
- Presets live under application data, never next to the executable or in the current directory; startup always begins empty, with no seeded preset and no automatic restore.
- Missing preset files load the remaining configuration but clear the stale data binding and show the exact reselect-file message.
- The PDF report is generated only from an actual recorded run snapshot, not from a reconstructed configuration; it keeps the interface trace cap separate from optional full appendix retention.
- The PDF uses the existing charting dependency for vector layout and charts, avoiding a new external dependency.
- The in-app guide uses a lightweight in-repository markdown parser rather than adding a new package, keeping the Help tab offline and consistent with the repository manual.
- Normal reset and clear actions remove values and provenance; last-run configuration and results are never persisted across launches.
