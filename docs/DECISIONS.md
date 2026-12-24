# DECISIONS.md — Design & Architecture Decision Log

Every design/architecture choice is logged here the moment it is made. Never
batched. Each entry: date, decision, rationale, implementation details,
impact (positive and negative), alternatives considered.

---

## D-001 Lang/stack: C# on .NET 8 LTS

- **Date:** 2026-09-13
- **Decision:** Build the simulator in C# targeting .NET 8 LTS.
- **Rationale:** Agent instructions require a stable current LTS that is cross-platform (Linux dev, Windows deploy). .NET 8 is the current LTS; SDK 8.0.131 is already installed on the dev machine. PRD NFR-5 confirms.
- **Implementation details:** `dotnet` CLI; classic solution layout under `OpdSimulator/`. No `global.json` yet (SDK version pinned later if needed).
- **Impact (+):** Official LTS support; single `dotnet build`/`dotnet run` on Linux and Windows.
- **Impact (−):** None identified versus alternatives.
- **Alternatives considered:** .NET 9 (STS, not LTS at decision time), .NET 6 (end-of-support window), Python (rejected — project moved from Python ML to C# DES).

## D-002 GUI framework: Avalonia UI

- **Date:** 2026-09-13
- **Decision:** Use Avalonia UI (MVVM) for the desktop app.
- **Rationale:** Requirement is "modern, clean UI with advanced widgets", cross-platform with first-class Linux support. Avalonia is the only mainstream .NET XAML framework with genuinely supported Linux desktop targets, a rich widget set (DataGrid, charts), and strong MVVM.
- **Implementation details:** `OpdSimulator.App` targets Avalonia; Views/ViewModels/Controls folders; DI via `Microsoft.Extensions.DependencyInjection`. Templates installed via `dotnet new install Avalonia.Templates`.
- **Impact (+):** Single codebase for Linux + Windows; MVVM keeps Core UI-free.
- **Impact (−):** Avalonia runs on Linux via X11/Wayland — runtime libraries must be present on demo machines (offline demo pre-restore required, see DEV_LAUNCH).
- **Alternatives considered:** .NET MAUI (Linux desktop not officially supported — rejected); Uno Platform (heavier toolchain, WinUI-oriented — rejected for a small 2-panel toolbar app).

## D-003 Statistics library: MathNet.Numerics

- **Date:** 2026-09-13
- **Decision:** Use MathNet.Numerics for distributions, random variate generation, and chi-square support.
- **Rationale:** Cross-platform, pure managed, well-documented; provides Exponential/Normal/Lognormal/Gamma distributions, CDFs (needed for expected-bin computation in chi-square GoF), and the ChiSquared distribution for p-values. Exponential MLE is closed-form (λ̂ = 1/mean) — implemented by hand so every line is defensible in the viva.
- **Implementation details:** `OpdSimulator.Core` references MathNet.Numerics. Nested χ² critical values (df, α) obtained from the ChiSquared CDF rather than lookup tables.
- **Impact (+):** One trusted source for rare-function math (gamma CDF, ln-gamma); self-contained reimplementation of the core tests for the viva.
- **Impact (−):** Third-party dependency to list in the viva + DEV_LAUNCH; adds nuance that "fail to reject ≠ correct" must be explained.
- **Alternatives considered:** Meta.Numerics (smaller ecosystem — rejected); hand-rolled math only (unbounded scope for gamma/normal CDFs — rejected).

## D-004 Data I/O libraries: ClosedXML + CsvHelper

- **Date:** 2026-09-13
- **Decision:** Use ClosedXML for `.xlsx` and CsvHelper for `.csv` in `OpdSimulator.Data`.
- **Rationale:** PRD FR-DATA-1 and NFR-5 mandate `.xlsx` (primary, Google-Sheets-exports) and `.csv` (fallback). Both libs are MIT-licensed and cross-platform.
- **Implementation details:** Loader maps uploaded sheet/CSV columns (`arrival_time`, `<stage>_start/end`, `departure_stage`) onto a canonical patient record.
- **Impact (+):** Handles both file types; avoids hand-rolled XLSX parsing.
- **Impact (−):** Two extra NuGet packages to document.
- **Alternatives considered:** EPPlus (paid licence for commercial use — rejected); NPOI (heavier — rejected).

## D-005 Unit test framework: xUnit

- **Date:** 2026-09-13
- **Decision:** Use xUnit for `OpdSimulator.Core.Tests` and `OpdSimulator.Data.Tests`.
- **Rationale:** Default, lightweight, most common for modern .NET; good `dotnet test` integration on Linux and Windows CI.
- **Implementation details:** `Microsoft.NET.Test.Sdk` + `xunit` + `xunit.runner.visualstudio`.
- **Impact (+):** Simple, conventional, CI-friendly.
- **Impact (−):** None material.
- **Alternatives considered:** NUnit (attribute styles differ, no benefit here); MSTest (heavier conventions).

## D-006 DES engine is N-stage generic from day one

- **Date:** 2026-09-13
- **Decision:** The Core engine models an N-stage serial network; the 3-stage OPD layout (Reception 1 / Screening 2 / Doctor 3 + `p_exit`) is a configuration.
- **Rationale:** PRD FR-DATA-9 and the Wednesday-demo data (single Screening stage) both require that adding/removing stages is a config change, not a rewrite. Milestone 1 still validates against M/M/1 and M/M/2 analytically.
- **Implementation details:** `Stage` = queue + c servers + service distribution; `Engine` iterates over an ordered stage list; routing table decides next stage vs exit.
- **Impact (+):** Demo (Screening-only, M/M/2) and final (3-stage) both run on the same engine.
- **Impact (−):** Slightly more design work up front than a literal M/M/1-first build.
- **Alternatives considered:** Strict M/M/1 single-stage first (simplest, but would be reworked for the demo — rejected); M/M/1 core + abstract stage layer (middle ground — superseded by full generic).

## D-007 ρ guard uses effective per-stage arrival rate

- **Date:** 2026-09-13
- **Decision:** ρ for each stage = λ_eff / (c·μ) where λ_eff = λ for Reception/Screening and λ·(1 − p_exit) for Doctor. The ρ ≥ 1 refusal runs on effective rates.
- **Rationale:** Only non-exited patients reach the Doctor stage; raw λ would falsely reject stable configurations and mis-report stability.
- **Implementation details:** Engine computes per-stage λ_eff from p_exit before the stability check; refusal message names the offending stage.
- **Impact (+):** Correct stability screen, consistent with physical reality.
- **Impact (−):** None.
- **Alternatives considered:** Raw λ (conservative but incorrect — rejected); ask professor (deferred, no need).

## D-008 `departure_stage = Reception` handled as data anomaly

- **Date:** 2026-09-13
- **Decision:** Rows with `departure_stage = "Reception"` are warned about on upload and excluded from `p_exit`; never routed.
- **Rationale:** Leaving at Reception is reneging — explicitly out of scope. Including them would bias `p_exit` and imply a false third route.
- **Implementation details:** Data loader counts and reports such rows; `p_exit` denominator uses only {Screening, Doctor}.
- **Impact (+):** Model and `p_exit` stay consistent with the 3-stage flow.
- **Impact (−):** Rows are effectively dropped — report count to the user so nothing is silent.
- **Alternatives considered:** Model as valid early exit (adds reneging — rejected); CONTEXT typo theory (verified with owner: real cases must be handled).

## D-009 Run mode = structure, time horizon = span

- **Date:** 2026-09-13
- **Decision:** `Run mode` selects single-day vs multi-day structure; `time horizon` selects the simulated span (single-day: 15 min / 1 hour / full day; multi-day: 1 week / 1 month / custom days).
- **Rationale:** The two dropdowns overlap in the PRD; this separates "how many days" from "how much of that span".
- **Implementation details:** Horizon dropdown options filter by run mode; closed days and per-day cap reset apply in multi-day.
- **Impact (+):** Unambiguous user semantics; single code path for both modes.
- **Impact (−):** Slightly more UI logic (dependent dropdowns).
- **Alternatives considered:** Drop run mode entirely (PRD lists both — rejected); get professor ruling (deferred, non-blocking).

## D-010 All living docs live in `docs/`

- **Date:** 2026-09-13
- **Decision:** PRD, CONTEXT, DECISIONS, REQUIREMENTS, TODO, PROGRESS, BLOCKERS, DEV_LAUNCH, USER_MANUAL, and AGENTS.md all live in `docs/`.
- **Rationale:** Owner request (2026-09-13) moved DEV_LAUNCH.md and USER_MANUAL.md from the repo root into `docs/`; §4's canonical layout already places the rest there.
- **Implementation details:** CAPS.md names in §9.1/§10 refer to `docs/<file>`.
- **Impact (+):** One documentation home; dead-state and manual guidance colocated with specs.
- **Impact (−):** None.
- **Alternatives considered:** Root-level DEV_LAUNCH/USER_MANUAL (original Agent §10 wording — superseded by owner).

## D-011 Demo scope (2026-09-16): CLI path, not GUI

- **Date:** 2026-09-13
- **Decision:** The Wednesday demo targets Milestones 1–2 only: load sample data → fit distributions (MLE) → chi-square GoF → run a Screening-only (M/M/2) simulation and print stats + trace, via the CLI/engine path. GUI is not required for the demo.
- **Rationale:** Three days to a demo; the CLI path proves the data→fit→sim→stats spine with far less risk than a full Avalonia GUI.
- **Implementation details:** `OpdSimulator.Cli` gets commands for fit/simulate; DEV_LAUNCH `DEMO_CHECKLIST` covers offline restore for the demo machine.
- **Impact (+):** Achievable, defensible demo; engine + validation visible.
- **Impact (−):** GUI demo value is deferred; UI still targeted for final delivery.
- **Alternatives considered:** Full GUI demo in 3 days (high risk — rejected); postpone demo expectations (demo date fixed by group/class — rejected).

## D-012 AGENTS.md at repo root; DEV_LAUNCH + USER_MANUAL confirmed in `docs/`

- **Date:** 2026-09-13
- **Decision:** AGENTS.md lives at the repository root; DEV_LAUNCH.md and USER_MANUAL.md stay in `docs/`. Partially supersedes D-010 for AGENTS.md.
- **Rationale:** Owner confirmed 2026-09-13 that the Agent Instructions belong where opencode and graders look first (repo root), while the two launch/user documents remain in `docs/` with the rest of the living docs.
- **Implementation details:** Root `AGENTS.md` replaces the deprecated Python-era instructions; Agent §10.1 and README already reference `docs/DEV_LAUNCH.md` and `docs/USER_MANUAL.md`.
- **Impact (+):** Single, discoverable AGENTS.md; one docs home for the remaining living documents.
- **Impact (−):** D-010's "all living docs incl. AGENTS" is no longer literal.
- **Alternatives considered:** Keep AGENTS.md in `docs/` (repository root still held the deprecated copy — rejected); root for all three launch/user/agent docs (rejected by owner).

## D-013 global.json pins .NET SDK 8.0.100 with `rollForward: latestFeature`

- **Date:** 2026-09-13
- **Decision:** Add `global.json` at the repo root: `version: 8.0.100`, `rollForward: latestFeature`.
- **Rationale:** Locks the toolchain to the .NET 8.0.1xx feature band while tolerating patch-level drift. Dev machine runs SDK 8.0.131, which resolves under `latestFeature`.
- **Implementation details:** File placed at repo root; DEV_LAUNCH §1 documents the pin and its failure mode. Update the file (and DEV_LAUNCH) whenever the SDK policy changes.
- **Impact (+):** Reproducible, deliberate SDK resolution on Linux and Windows; build fails loudly if no 8.0.1xx SDK is installed.
- **Impact (−):** A machine with only a different feature band (e.g., 8.0.4xx) also rolls forward to the newest 8.0.x — acceptable, documented.
- **Alternatives considered:** Pin exact `8.0.100` (would require installing an older SDK on this machine — rejected); no `global.json` (non-reproducible — rejected).

## D-014 No synthetic sample data

- **Date:** 2026-09-13
- **Decision:** Do not generate a fabricated `samples/sample_patients.*`; wait for the owner's real sample file (BLOCKERS B-004).
- **Rationale:** CONTEXT §5.5 documents the real demo format (one Screening stage, `p_exit = 1.0`); a hand-made sample could mask dirty-data behaviour and differ from the real file, weakening demo validity.
- **Implementation details:** `samples/` gets a `.gitkeep` placeholder; B-004 tracks delivery; sample-dependent TODO items stay unstarted.
- **Impact (+):** Demo data matches reality; loader behaviour tested against real quirks.
- **Impact (−):** M2 sample-path work and DEV_LAUNCH §7 verification wait on the owner.
- **Alternatives considered:** Generate synthetic xlsx + csv now (rejected by owner 2026-09-13).

## D-015 Per-stage ρ via routing probabilities (refines D-007)

- **Date:** 2026-09-13
- **Decision:** ρ is computed per stage as ρᵢ = λᵢ / (cᵢ·μᵢ), where λᵢ is derived from the external arrival rate λ₀ and the routing probabilities (e.g., λ_screening = λ₀, λ_doctor = λ₀·(1 − p_exit)). The pre-run stability check reports **all** unstable stages (with λᵢ, cᵢ, μᵢ, ρᵢ), and the results panel displays ρᵢ for every stage.
- **Rationale:** In a multi-server, multi-stage network there is no single whole-system ρ — traffic intensity is defined only stage-by-stage. D-007 established effective per-stage rates; this decision makes the per-stage definition and its derivation from routing explicit and refines the refusal/output behaviour.
- **Implementation details:** PRD §5.4 — FR-VAL-1 rewritten as the per-stage stability check, new FR-STAT-6 (per-stage ρ display); PRD §8 assumption 11 reworded; CONTEXT §2.3 extended with the per-stage ρ + routing explanation; PRD version bumped to v1.1.0, §10 change history updated.
- **Impact (+):** Bottleneck stage visible at a glance; stable vs. unstable diagnosis is complete and actionable.
- **Impact (−):** Slightly more output to display; refusal message now enumerates every unstable stage.
- **Alternatives considered:** Single global ρ (meaningless in multi-stage networks — rejected); keep the vague "effective rate" wording (superseded — replaced by routing-derived λᵢ); literal FR-SIM-6 placement of the display requirement (rejected — FR-SIM-6 already means "services in progress continue to completion").

## D-016 Simulated per-server utilisation always available

- **Date:** 2026-09-13
- **Decision:** The engine tracks busy time per individual server and reports per-server utilisation for every stage, independent of input columns.
- **Rationale:** The engine assigns patients to servers, so it always knows who served whom. Per-server granularity reveals load imbalance that stage-level averages hide (e.g., 100% + 0% averages to 50%).
- **Implementation details:** Each `Server` object tracks `TotalBusyTime`; the statistics collector aggregates per-server and stage-level values. Reports the imbalance flag when max − min utilisation > 0.15, for both simulated and historical values.
- **Impact (+):** Per-server visibility; a stronger viva answer.
- **Impact (−):** Extra aggregation logic and UI columns.
- **Alternatives considered:** Report stage-level only (rejected — hides imbalance, weaker viva answer); require server-ID columns in input (rejected — blocks real data).

## D-017 Server assignment policy: random among idle

- **Date:** 2026-09-13
- **Decision:** When multiple servers at a stage are idle, the incoming patient is assigned to one chosen uniformly at random.
- **Rationale:** Matches the real clinic ("patient can go to either table"). Avoids artificial load imbalance from lowest-ID preference.
- **Implementation details:** Engine uses the seeded RNG for the assignment, so runs remain reproducible (FR-VAL-3).
- **Impact (+):** Realistic, no starvation of any server.
- **Impact (−):** Per-server busy times vary run-to-run (controlled by seed).
- **Alternatives considered:** Round-robin (deterministic, less realistic — rejected); shortest queue (realistic but couples stages — rejected); lowest-ID (unrealistic, creates starvation — rejected).

## D-018 Operating time = first arrival → last service end

- **Date:** 2026-09-13
- **Decision:** The utilisation denominator ("operating time") per day = time from the day's first arrival to its last service end, identical for historical and simulated values.
- **Rationale:** The system is only genuinely active between those two moments. A fixed 8:15–11:00 window would let close-time overtime push utilisation toward (and past) 1, violating FR-VAL-2's 0 ≤ util ≤ 1 assertion.
- **Implementation details:** Denominator computed per day from the actual service timeline; used for both stage-level and per-server utilisation.
- **Impact (+):** util ∈ [0, 1] guaranteed; one consistent denominator across both sources.
- **Impact (−):** Denominator is load-dependent (differs day to day); must be displayed alongside utilisation for transparency.
- **Alternatives considered:** Fixed 8:15–11:00 window (rejected — overtime breaks util ≤ 1); run horizon (rejected — denominators differ between sources).

## D-019 Charts via LiveCharts2

- **Date:** 2026-09-13
- **Decision:** Use LiveCharts2 for all in-app charts. Include P1 charts (histogram + fitted PDF, chi-square bars, utilisation bars) in v1. P2 charts (queue length over time, waiting time histogram) as time permits.
- **Rationale:**
  (a) Simulation output analysis is standard practice; tables alone are insufficient for a strong viva.
  (b) LiveCharts2 is MVVM-native, cross-platform (Linux + Windows), and produces presentation-quality visuals.
  (c) Histogram + fitted PDF is the canonical visual proof of a distribution fit.
- **Implementation details:** Charts live in the GUI (M5), driven by data the M1 statistics collector (per-server busy time, waiting-time samples) and M2 fitting module (binned data + fitted PDF curve points) already expose. Fit histogram bin count = chi-square bin count (FR-STAT-3 / FR-STAT-8). New "Input Analysis" tab hosts the input charts; results-panel charts refresh after each run (NFR-6 rendering budget: < 500 ms / 10k points, non-blocking).
- **Impact (+):** Stronger viva; bottleneck stage visible at a glance; fits visually verifiable before reading p-values.
- **Impact (−):** New dependency; more UI surface; rendering budget must be honored via downsampling when needed.
- **Alternatives considered:** OxyPlot (mature but visually dated — rejected on presentation quality); ScottPlot (excellent for science, overkill for our scope — rejected); custom SkiaSharp (too much work for marginal benefit — rejected); no charts (rejected — weakens the viva, ignores standard simulation practice).

## D-020 Git/GitHub workflow: trunk-based, conventional commits, CI

- **Date:** 2026-09-13
- **Decision:** Adopt AGENTS.md §11 as the version-control protocol: default branch `main` (local `master` renamed to `main`), trunk-based development with short-lived feature branches (`feat/`, `fix/`, `docs/`, `chore/`), Conventional Commits, `dotnet build && dotnet test` gate before every commit, review-merge to `main` (no direct pushes, no auto-PRs, no force-push). CI: `.github/workflows/ci.yml` on `ubuntu-latest` + `windows-latest` (restore/build/test) once the solution builds locally; README badge added once green.
- **Rationale:** A clean, always-green `main` is required by the milestone completion protocol, and the viva demands attributable, reviewable history. Raw patient data is not committable (AGENTS §11.3), so the demo sample stays anonymised; raw files are gitignored.
- **Implementation details:** `git branch -M main` executed 2026-09-13 (local only; remote untouched until the first push). `.gitignore` replaced 2026-09-13 with the owner's template (build artifacts `[Bb]in/`/`[Oo]bj/`/logs, IDE `.vs/`/`.idea/`, test results, NuGet packages, publish output, OS junk, `samples/*.xlsx`+`*.csv` ignored except `sample_patients.xlsx`, secrets `*.env`/`secrets.json`/`appsettings.*.json`). First bootstrap commit goes on short-lived `chore/bootstrap`.
- **Impact (+):** Reproducible reviewable history; CI catches cross-platform breakage early.
- **Impact (−):** Merge discipline adds ceremony; CI workflow exists only after the solution scaffolds.
- **Alternatives considered:** Long-lived dev branch (rejected — extra merge complexity); keep local `master` (rejected — mismatch with §11.1 and GitHub default); commit real patient data (rejected — privacy).

## D-021 Logging & error monitoring: Serilog + global exception handlers

- **Date:** 2026-09-13
- **Decision:** Adopt AGENTS.md §12: Serilog with Console, rolling file `logs/app-YYYYMMDD.log` (7-day retention) and error-only `logs/errors-YYYYMMDD.log` sinks; configuration in committed base `appsettings.json`; log-level discipline (Verbose RNG draws → Fatal exit); App project installs global handlers for `AppDomain.CurrentDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException` and Avalonia `Dispatcher.UnhandledException`, each writing `logs/crash-YYYYMMDD.log` (ISO timestamp, version, args, sim state, full exception, environment) and showing a user dialog.
- **Rationale:** Supersedes the provisional "e.g. Microsoft.Extensions.Logging" note in AGENTS §3 with a concrete, cross-platform, structured choice. Crash logs are the primary debugging evidence for the viva (§12.6), and the empty-catch ban (AGENTS §12.4) keeps failures loud rather than silent.
- **Implementation details:** `!appsettings.json` negation added to `.gitignore` so the base config is committable while `appsettings.*.json` environment/secret variants stay ignored. DEV_LAUNCH §9.1 documents where to find logs plus Linux/Windows tail commands.
- **Impact (+):** Structured, searchable logs; reproducible debugging story for the viva; loud failures.
- **Impact (−):** Serialized-to-disk I/O per event; extra packages and config surface.
- **Alternatives considered:** Microsoft.Extensions.Logging (no Serilog-level structured console/file sinks — replaced); plain file writes (no envelope, no rolling — rejected); no logging (rejected — impossible to debug or defend in the viva).

> **Note:** Superseded by D-027: only `appsettings.template.json` is committed; `appsettings.json` is gitignored.

## D-022 Session wrap-up format standardized

- **Date:** 2026-09-13
- **Decision:** Adopt AGENTS.md §13: every session end (or "wrap up") produces the exact Session Handoff block — ISO 8601 timestamp, branch & status, Done (only TODO `[x]` items), In Progress, What is complete/remains, Next Session Should Start With, Blocked (BLOCKERS.md link), Git State, Build & Test (never blank), Files Touched, Decisions (DECISIONS.md anchors), Assumptions (CONTEXT.md tags), Notes. Saved to the top of `docs/PROGRESS.md` (newest first) and pasted into the chat.
- **Rationale:** §9.4's loose "short handoff" produced inconsistent handoffs; a fixed template forces cross-checked, non-blank state handoffs and gives the owner an auditable end-of-session contract.
- **Implementation details:** §9.4 end-protocol bullet now points to the §13 format; PROGRESS.md carries a header note that handoffs are stored newest-first at the top.
- **Impact (+):** Predictable, complete session summaries; stale-state drift caught at every wrap.
- **Impact (−):** Requires running `dotnet build`/`dotnet test` at each session end before wrapping.
- **Alternatives considered:** Keep loose paragraph handoff (rejected — inconsistent); handoff-only-on-request variable structure (rejected — template must be fixed); store handoffs at bottom of PROGRESS.md (rejected — newest-first at top is the convention).

## D-023 Session resume protocol (cold-start reconciliation)

- **Date:** 2026-09-13
- **Decision:** Adopt AGENTS.md §14: on "RESUME SESSION", run a mandatory cold-start reconciliation — read persistent files in a fixed order (AGENTS → TODO → PROGRESS top 3 → BLOCKERS → DECISIONS last 5 → DEV_LAUNCH Last-verified), inspect reality (git status/log/branch, newest crash log), detect drift ([~] tasks without matching [x], uncommitted changes, crash logs newer than PROGRESS, stale DEV_LAUNCH verification, doc disagreements), then produce the exact 6-line state summary and wait for "go". Reality wins over recorded state; "cannot determine" beats guessing; others' uncommitted changes are never discarded. Result is a single `## Resume — <ts> — reconciled: N findings` line in PROGRESS.md.
- **Rationale:** Agent sessions end abruptly (crash, timeout, exhausted context); a cheap, scripted reconciliation catches state drift before any work starts. DEV_LAUNCH §11 gives the owner the human-side resume flow (clean vs abrupt end, the resume prompt, and the "tell the new session what broke" line).
- **Implementation details:** DEV_LAUNCH renumbered so the new "Resuming Work" section is §11 and the Changelog moved to §12.
- **Impact (+):** Reliable hand-offs, drift detected in ~1 minute, no lost work.
- **Impact (−):** Slight ceremony at resume time; REQUIREMENTS.md is absent until its creation task lands, so reconciliation will list it as missing meanwhile.
- **Alternatives considered:** Trust PROGRESS.md alone on resume (rejected — stale state risk); full manual re-read without git cross-check (rejected — reality may differ); skip reconciliation and continue cold (rejected — mid-task ambiguity).

## D-024 REQUIREMENTS.md as PRD traceability matrix

- **Date:** 2026-09-13
- **Decision:** Redefine `REQUIREMENTS.md` from "consolidated superset of PRD" to a **derived traceability matrix**: every PRD requirement maps to status → source file → test → decision ID. PRD.md is the source of truth; if they disagree, PRD wins and the matrix must be reconciled immediately (AGENTS §9.1 source-of-truth rule).
- **Rationale:** A superset duplicate of PRD invites silent drift; a per-requirement matrix makes the viva trace (requirement → implementation file → unit test → design decision) auditable and is cheap to maintain alongside §9.7 discipline.
- **Implementation details:** AGENTS §9.1 row updated (traceability-matrix purpose; update triggers = status/source/test changes); §9.7 Traceability Discipline added ([~] on start, [x] + Source + Test on completion, Decision filled on design impact, re-ID rows in-session, ≤ 1 session of drift). TODO creation item reworded to the traceability-matrix framing.
- **Impact (+):** Source-of-truth clarity; viva-ready requirement/test/decision chain; drift caught quickly.
- **Impact (−):** Matrix must be maintained on every requirement change; one more file to keep current from the first milestone.
- **Alternatives considered:** Keep REQUIREMENTS.md as a superset snapshot (rejected — duplicates PRD, encourages drift); make REQUIREMENTS.md the master (rejected — PRD was authored and versioned as product spec); no matrix, rely on PRD alone (rejected — loses status/source/test/decision linkage).

## D-025 Drop orphan FR-SIM-11 from traceability matrix; add bidirectional rule

- **Date:** 2026-09-13
- **Decision:** Formalize the removal of the orphan FR-SIM-11 row (dropped during initial REQUIREMENTS.md creation, per owner approval) and add a **bidirectional rule** to AGENTS §9.7: REQUIREMENTS.md must not contain any row absent from PRD.md; orphan rows are deleted unless the owner explicitly promotes them into PRD.md; placeholder/"to be decided"/speculative rows are forbidden.
- **Rationale:** The matrix is a derived view of PRD (D-024); invented or speculative rows reintroduce the drift the traceability discipline exists to prevent, and mislead the viva trace.
- **Implementation details:** AGENTS §9.7 now ends with the bidirectional rule. REQUIREMENTS.md audited against PRD v1.3.0 — zero orphan rows; Changelog row added; "Last synced" already reads 2026-09-13 (v1.3.0), unchanged.
- **Impact (+):** One-way-only PRD → matrix mapping; orphan/placeholder rows eliminated by construction.
- **Impact (−):** Any new requirement must first be added to PRD.md (an extra step for ad-hoc ideas).
- **Alternatives considered:** Keep FR-SIM-11 as a placeholder pending PRD (rejected by owner — projector of invented requirements); allow speculative rows to guide future work (rejected — violates source-of-truth and clamp, and PRD.md is the change channel for new ideas).

## D-026 NuGet package versions (pinned at scaffold)

- **Date:** 2026-09-13
- **Decision:** Pin the following NuGet package versions, resolved as latest-stable on the scaffold date, explicitly listed per project:
  - `OpdSimulator.Core` — MathNet.Numerics **5.0.0**
  - `OpdSimulator.Data` — ClosedXML **0.105.1**, CsvHelper **33.1.0**
  - `OpdSimulator.App` — Avalonia **11.3.3**, Avalonia.Desktop **11.3.3**, Avalonia.Themes.Fluent **11.3.3**, CommunityToolkit.Mvvm **8.4.2**, LiveChartsCore.SkiaSharpView.Avalonia **2.0.5**, Serilog **4.4.0**, Serilog.Extensions.Logging **10.0.0**, Serilog.Sinks.Console **6.1.1**, Serilog.Sinks.File **7.0.0**
  - `OpdSimulator.Cli` — Serilog **4.4.0**, Serilog.Sinks.Console **6.1.1**
  - Test projects — xUnit + runner from the SDK template (pinned by the template itself)
- **Rationale:** Latest stable pins avoid silent upgrades breaking the validated build; the exact list is required for DEV_LAUNCH and the viva's "external libraries" disclosure (AGENTS §8). Avalonia is pinned to the **11.3.3** line, **not** the newer 12.1.2: 12.1.2's bundled analyzers reference Roslyn 4.14, newer than the .NET 8 SDK's compiler 4.8, which produced `CS9057` warnings (2) — violating the project's zero-warning policy. 11.3.3 builds warning-free on the .NET 8 SDK and satisfies LiveCharts 2.0.5's `Avalonia ≥ 11.0.0` dependency (verified from its nuspec). A later upgrade to Avalonia 12.x is a reviewed change (needs SDK ≥ 9).
- **Implementation details:** Versions written directly into each `.csproj` by `dotnet add package` (no version ranges). `OpdSimulator.App` references the UI packages but is a classlib placeholder this session (no Avalonia template installed — B-005), so the packages are not exercised until M5.
- **Impact (+):** Reproducible restore; visible dependency list for documentation.
- **Impact (−):** Manual version bumps required later; a future Breaking Change in any major (e.g., Avalonia 13) needs a reviewed upgrade.
- **Alternatives considered:** Version ranges (`8.*`) — rejected (non-reproducible); add packages later per milestone (rejected — owner specified them at scaffold time).

## D-027 `appsettings.template.json` must ship in the repo

- **Date:** 2026-09-13
- **Decision:** `.gitignore` negates `appsettings.template.json` (`!appsettings.template.json`) so the config template is committed, while `appsettings.*.json` (including the local `appsettings.json` created by copying the template) stays ignored.
- **Rationale:** DEV_LAUNCH §3 instructs fresh clones to `cp appsettings.template.json appsettings.json`. Under the un-negated owner template, `appsettings.*.json` matched the template too, so a fresh clone would lack it and the bootstrapping step would fail (dead-state rule, AGENTS §10.4). Deviance from the exact owner block is deliberate and minimal.
- **Implementation details:** `.gitignore` "Configuration" section: `appsettings*.json`, then `!appsettings.template.json`. Verified with `git status`: template shows as untracked/committable, `appsettings.json` and per-env variants stay ignored.
- **Impact (+):** Template is present in the bootstrap commit and on any fresh clone; §3 copy step works from a dead state.
- **Impact (−):** Minor deviation from the literal owner-provided `.gitignore` block (order/negation preserved otherwise).
- **Alternatives considered:** Keep template local-only and have first run create `appsettings.json` (rejected — breaks dead-state §3); rename to `appsettings.template.json.example` (rejected — owner preferred the negation).

## D-028 Root commit on `main`; §11.2 applies from second commit onward

- **Date:** 2026-09-13
- **Decision:** The repository's very first commit (the bootstrap: AGENTS, docs/, global.json, scripts/, scaffold, config templates) goes **directly on `main`**. From the second commit onward, AGENTS §11.2 feature branches apply in full.
- **Rationale:** There is no upstream base branch yet for a pull request — a `feat/` branch would have nothing to merge into but the same commit. Standard practice is a root commit on the trunk; this matches the AGENTS §11.2 exception already present and is a one-time-only carve-out for the root commit.
- **Implementation details:** `git add -A && git commit` on `main` (conventional `chore:` message). AGENTS §11.2 "Exception — root commit" now references D-028. `Simulator Start Prompt.txt` moved to `docs/agent-prompts/kickoff-bootstrap.md` so the starting prompt is archived in the repo rather than littering the root.
- **Impact (+):** Clean single-branch start; history begins on the trunk as PR tooling expects.
- **Impact (−):** None material — the root commit is the only exception; all later branches follow §11.2.
- **Alternatives considered:** Create `chore/bootstrap` and PR-merge the root (no base exists — rejected); keep the file at root (rejected by owner — archive it in `docs/agent-prompts/`).

## D-029 appsettings.template.json Committed via Negation

- **Date:** 2026-09-13
- **Decision:** Keep `appsettings.template.json` committed by adding `!appsettings.template.json` after the `appsettings.*.json` ignore pattern in .gitignore.
- **Rationale:**
  (a) Standard .NET idiom — recognisable to any reviewer.
  (b) The filename is self-documenting.
  (c) Preserves the fresh-clone flow in DEV_LAUNCH.md §3.
- **Alternatives:**
  (a) Rename to `appsettings.json.example` — works, but non-standard and the negation pattern is cleaner.
  (b) Leave template ignored — rejected: forces manual config creation on every fresh clone, breaks the dead-state promise.
- **Impact:** .gitignore config section grows by one line. DEV_LAUNCH.md §3 gains a single copy step. No code impact.

## D-030 Single Canonical Location for Docs Instructions

- **Date:** 2026-09-13
- **Decision:** Each instruction in DEV_LAUNCH.md and USER_MANUAL.md has one canonical location. Duplicates are consolidated and replaced with cross-references.
- **Rationale:** Duplicated instructions drift apart over time; readers cannot trust either version. One location = one source of truth.
- **Alternatives:** (a) Keep both — rejected: guaranteed drift. (b) Delete both, put in a separate file — rejected: over-splitting.
- **Impact:** DEV_LAUNCH §3 consolidated. New rule added to AGENTS.md §10.7. Agents must grep before marking docs tasks done.

## D-031 Root commit goes directly on `main`

- **Date:** 2026-09-13
- **Decision:** The repository's very first commit (bootstrap: AGENTS.md, docs/, global.json, scripts/, README, solution scaffold, appsettings.template.json) goes directly on `main` as the root commit. All subsequent changes use short-lived feature branches per AGENTS §11.2. Supersedes the `chore/bootstrap` branch plan recorded in D-020's implementation details.
- **Rationale:** A branch can only exist relative to an existing commit; splitting the bootstrap onto a branch that merges into an empty `main` adds ceremony with no review value. The Conventional Commit + build/test gate still applies to the root commit, and the owner reviews it before it is created.
- **Implementation details:** AGENTS §11.2 gains the "Exception — root commit" note; TODO bootstrap item updated from `chore/bootstrap` to direct-on-`main`; D-020's `chore/bootstrap` wording is superseded by this entry.
- **Impact (+):** Simplified bootstrap; `main` starts with the full documented state; no throwaway branch.
- **Impact (−):** The one commit that skips the feature-branch flow is the largest (the whole scaffold) — mitigated because it is the root, reviewed by the owner before creation.
- **Alternatives considered:** Keep the `chore/bootstrap` branch (recorded plan, but adds no review value over a reviewed root commit — superseded); split the scaffold across multiple bootstrap commits (rejected — history would pretend the scaffold grew incrementally when it did not).

## D-032 Reconciliation fixes gated before M1

- **Date:** 2026-09-13
- **Decision:** The documentation-hygiene drifts found during the AGENTS §14 reconciliation were fixed on a dedicated `docs/` branch before any Milestone 1 code: duplicate decision IDs renumbered, appsettings-gitignore doc claims realigned with the actual rule, PROGRESS.md history gap filled.
- **Rationale:** Decision-ID collisions corrupt traceability — a REQUIREMENTS.md row or viva citation can point at two different decisions under one ID, or at none. Stale claims about a `!appsettings.json` negation would mislead anyone debugging the config flow.
- **Implementation details:** The three tail entries of DECISIONS.md collided with earlier IDs; renumbered to D-029 (template-negation draft), D-030 (single canonical location), D-031 (root-commit draft). The canonical root-commit entry stays D-028. Cross-references corrected in PROGRESS.md, DEV_LAUNCH.md, TODO.md (AGENTS.md already pointed at the canonical D-028 and needed no change; verified by re-grep). DEV_LAUNCH §3 and D-021/D-027 corrected to the actual rule (`appsettings*.json` ignored, only `!appsettings.template.json`). PROGRESS.md gained the missing `9537d46` entry.
- **Impact (+):** M1 starts from a clean, unambiguous, traceable doc state.
- **Impact (−):** None — doc-only changes, no application code.
- **Alternatives considered:** Fixing the drifts silently inside M1 commits (rejected — conflates doc hygiene with feature work); deferring until the viva (rejected — traceability is a live artifact that must stay current).

## D-033 FEL ordering: time → event type → patient id

- **Date:** 2026-09-13
- **Decision:** The Future Event List (`Event` class implementing `IComparable<Event>`) orders events by simulation time, then by `EventType` enum value (`Arrival=0 < ReceptionEnd=1 < ScreeningEnd=2 < DoctorEnd=3`), then by patient id. Ties at equal time are broken by type; equal time **and** type break by patient id (smaller first).
- **Rationale:** DES correctness is order-sensitive: at an identical clock time the events a model generates are not physically simultaneous (or must be given an agreed order), and the choice changes waits/queue lengths. A **total, documented order** makes the FEL deterministic for the same seed — required by NFR-4 and the REPRODUCIBLE enforcement rule. The type ordering (Arrival before Service End at the same instant) is a stated convention so the viva can be answered precisely: a patient arriving at the exact instant a server frees up is handed to that server.
- **Implementation details:** `Event.CompareTo` compares `Time`, then `(int)Type`, then `PatientId`. `FEL` wraps `System.Collections.Generic.PriorityQueue<Event, Event>` whose default priority comparer uses `Comparer<Event>.Default` — i.e. our `CompareTo`. ARM-verdict-free, no custom comparer needed.
- **Impact (+):** Deterministic, explainable tie-breaking; no ambiguity in the trace; PriorityQueue supplied by the BCL (nothing to hand-roll).
- **Impact (−):** The enum-value ordering couples event semantics to priority; adding a new event type in M3 must place it in the numeric order of stage execution.
- **Alternatives considered:** FIFO insertion order for ties (rejected — insertion order is implementation-defined and not reproducible across collection resizes); random tie-breaking (rejected — never reproducible for the same seed); a custom `IComparer<Event>` (rejected — redundant, `IComparable<Event>` is the natural home for a total order).

## D-034 UnstableSystemException replaces silent endless growth (FR-VAL-1)

- **Date:** 2026-09-13
- **Decision:** `EngineConfig.Validate()` refuses to run when ρ = λ/(c·μ) ≥ 1 for any stage, throwing `UnstableSystemException` carrying the stage name, λ, c, μ and the exact ρ. The CLI prints the message and exits with code 1.
- **Rationale:** A queue with ρ ≥ 1 never reaches steady state; the analytical M/M/c formulas break down and a simulation's queue lengths would grow without bound, producing misleading metrics. FR-VAL-1 mandates refusal. Carrying the numeric ρ in the exception gives the user (and the viva) an immediate, quantified reason.
- **Implementation details:** `EngineConfig.Rho` = `ArrivalRate / (ServerCount * ServiceRate)`; `Validate()` uses `Rho >= 1.0 - 1e-9` to avoid double-representation flakiness at exactly ρ = 1. `UnstableSystemException` is a subclass of `Exception` with a formatted message. `StabilityTests` cover ρ > 1 and ρ = 1 throwing, and ρ < 1 running.
- **Impact (+):** Fails loud and early (AGENTS §5.0); the message is directly viva-presentable; prevents garbage "results" from unstable runs.
- **Impact (−):** A threshold float-precision guard (`- 1e-9`) must be explained in the viva; users with genuinely unstable data must change inputs (λ down, c up, μ up).
- **Alternatives considered:** Run anyway and let queue length grow (rejected — misleading); seed/cap the queue (rejected — hides instability); warn but run (rejected — FR-VAL-1 explicitly refuses).

## D-035 Deterministic RNG: System.Random wrapper + inverse-CDF exponential

- **Date:** 2026-09-13
- **Decision:** M1 randomness comes from `IRandomSource` (SetSeed/NextDouble) backed by `SeededRandomSource`, a thin wrapper over `System.Random` with default seed 42. `ExponentialSampler` transforms ~U(0,1) to Exp(λ) via the inverse CDF `X = -ln(U)/λ`, clamping U to `double.Epsilon` when the draw is 0.
- **Rationale:** NFR-4 (deterministic given seed) requires the engine to re-seed at run start so the same seed always reproduces the identical event sequence. The inverse-CDF transform is simple enough to defend line-by-line in the viva and needs no third-party dependency for the exponential case. MathNet.Numerics remains the library for the rarer distributions (Normal/Lognormal/Gamma) later (D-003).
- **Implementation details:** `Engine.Run()` calls `_random.SetSeed(_config.Seed)` before the loop. `Sampled` draws log to Debug (FR-VAL-4). The `ln(0)` edge case is clamped to `double.Epsilon` so it can never produce `+∞`. `System.Random` is not thread-safe, but the engine is single-threaded by design (the GUI will run the whole run on a background thread, M5).
- **Impact (+):** Zero-dependency exponential sampling; fully reproducible runs; deterministic unit tests.
- **Impact (−):** `System.Random` is implementation-defined across .NET versions — acceptable because both CI platforms run the same .NET 8 and the seed contract only promises run-to-run equality on a given runtime, not across runtimes.
- **Alternatives considered:** MathNet's `Exponential.Sample` (deferred to the distribution-parameterized stage, D-003/D-026); `System.Random.Shared` (rejected — not seedable per-run); crypto-grade RNG (rejected — overkill, no seed contract).

## D-036 Engine event trace at Serilog Debug level

- **Date:** 2026-09-13
- **Decision:** Every event the engine processes is logged at `Debug` level with clock time, event type, patient id, queue length, server states, and the RNG draws consumed (inter-arrival and service time). The CLI configures three sinks per AGENTS §12.1: console at Information (the metrics table stays readable), rolling file `logs/app-YYYYMMDD.log` at Debug (the full trace, 7-day retention), and `logs/errors-YYYYMMDD.log` at Warning+.
- **Rationale:** FR-VAL-4 requires an event log capturing all state and RNG draws — this is the viva's step-by-step evidence ("here is patient 12's arrival, this draw produced service time X") and the basis for the M4 human-readable trace file. Keeping the console at Information avoids flooding while the file retains the Debug trace.
- **Implementation details:** `Engine` receives a Serilog `ILogger` via constructor injection; `HandleArrival`, `StartService`, `HandleServiceEnd` each emit Debug lines including the draw values. The CLI builds the logger programmatically for M1; the appsettings.json-driven configuration (todo item) remains.
- **Impact (+):** Complete, citable event trace for the viva; log-driven debugging (AGENTS §12.6); no behavior change to the engine when logging is disabled.
- **Impact (−):** Verbose files for long horizons (mitigated by 7-day retention and Debug-only in files); console stays sparser by design.

## D-037 CLI refusal prints a clean line; stack trace stays in file logs

- **Date:** 2026-09-13
- **Decision:** When the CLI refuses to run an unstable configuration (ρ ≥ 1), stderr receives exactly one line beginning `Refusing to run: {message}`. The exception and its stack trace are no longer printed to the console; they are logged `Error` to the file logs (`logs/errors-YYYYMMDD.log` and `logs/app-YYYYMMDD.log`) via a file-only Serilog logger. The `Program` class was converted from top-level statements to a class-based `Program` exposing public `static int Run(args, stdout, stderr, fileLogger)` so `OpdSimulator.Cli.Tests` can assert exit code and console output in-process. Both file writers use `shared: true` to avoid concurrent-writer handle conflicts between the two loggers.
- **Rationale:** A stack trace on stderr made a *deliberate, documented refusal* (FR-VAL-1) look like a crash — misleading in a demo and in the viva. The detail must remain available for debugging (AGENTS §12.5/§12.6) but belongs in the logs, not the terminal. The user-facing template stays `Refusing to run: {ex.Message}`; to give that template ownership of the "Refusing to run:" phrasing, `UnstableSystemException.Message` no longer repeats the prefix (it now begins with `stage '…' is unstable — …`), otherwise the line would read "Refusing to run: Refusing to run: stage …".
- **Implementation details:** `Program.Main` creates the console+file logger and a separate file-only logger, then delegates to `Program.Run`. `Run` catches `UnstableSystemException`, writes the single line to `stderr`, calls `fileLogger.Error(ex, …)`, returns 1. New project `tests/OpdSimulator.Cli.Tests` (xunit) with `CliRefusalTests.UnstableConfig_ExitsOne_WithCleanStderr_AndFileLogKeepsStackTrace`, which in-process runs `--lambda 5 --mu 4 --servers 1 --horizon 1000` and asserts: exit 1; stderr starts `Refusing to run:` and contains neither `at OpdSimulator` nor the exception type name; no metrics on stdout; the detail logger captured exactly one event carrying the `UnstableSystemException` with `at OpdSimulator` in its trace; the console-level logger captured no exception.
- **Impact (+):** The refusal finally looks intentional; the console never gets a stack trace; in-process test coverage of the CLI path; exit 1 and F2 behaviour unchanged.
- **Impact (−):** `Program.Run`'s additional parameters slightly widen the CLI's public surface (accepted for testability); message wording for `UnstableSystemException` changed in a way that only caller is the CLI refusal line, so no other formatting is affected.
- **Alternatives considered:** Catching the exception at the `Main` level and wrapping Serilog output — rejected: `Main` is not cleanly testable in-process. Launching the CLI as a subprocess in tests — rejected: slower and OS-dependent, and it cannot observe the file-detail logger.
- **Verification:** `dotnet run --project src/OpdSimulator.Cli -- --lambda 5 --mu 4 --servers 1 --horizon 1000` → stderr single line, exit 1; `grep -c 'at OpdSimulator.Core.Engine' logs/errors-*.log` ≥ 1 confirms the stack trace survives in the file log. Full solution: 37 tests green, 0 warnings.
## D-038 M2 validation stricter than CONTEXT §5.4 for `departure_stage`

- **Date:** 2026-09-13
- **Decision:** The M2 `verify`/`fit`/`simulate-data` path validates `departure_stage` ∈ {Screening, Doctor} (case-insensitive) strictly, per kickoff rule B1 ("bad departure_stage cell value → reject"). Any other value — including `Reception` — is a per-row rejection issue.
- **Rationale:** Kickoff B1 explicitly enumerates this rule and B3 demands rejection tests; it is the newest owner instruction and trivially testable. CONTEXT §5.4 (verified 2026-09-13) instead said Reception rows warn-and-are-excluded from p_exit. This is a real conflict between two owner instructions; per AGENTS §7 we do not average — we pick the newer, concrete rule for the CLI path and surface the conflict.
- **Implementation details:** `DataValidator.IsValidDepartureStage` accepts exactly Screening/Doctor (OrdinalIgnoreCase). `PExitCalculator` still implements the FR-DATA-6 exclusion logic (Reception counted but excluded from numerator/denominator) so the computation stays correct for any future non-validation-gated path; its unit test exercises the Reception branch directly. In the CLI path Reception rows never reach it (validator rejects the file).
- **Impact (+):** dirty-data handling is unambiguous; matches kickoff tests.
- **Impact (−):** a real clinic file containing Reception rows from the demo data (all exit Screening) is unaffected; if the owner wants warn-and-exclude at the CLI, this decision flips to a check in `ModeValidator`-style soft warning instead.
- **Alternatives considered:** Warn+exclude Reception at the CLI (CONTEXT §5.4) — rejected for now because B1 explicitly says reject; ambiguity flagged to owner.
- **Verification:** `DataValidatorTests.InvalidDepartureStage_IsRejected`; `AllIssuesCollected_NotStoppedAtFirst` (bad stage among 3 issues).

## D-039 TimeParser accepted formats and the bare-number heuristic

- **Date:** 2026-09-13
- **Decision:** `TimeParser.TryParse` accepts 24-hour (`H:mm`, `HH:mm`, with optional `:ss`), 12-hour `h:mm AM/PM` (case-insensitive; lowercase meridiem normalised), and bare numbers. A bare number `< 1` is an Excel fraction of a day (×1440); a number `≥ 1` is already minutes since midnight.
- **Rationale:** Excel (ClosedXML) serialises time cells as day-fractions (0.34375 = 08:15) — confirmed in the loader test — and clinic data may arrive typed as "8:15", "08:15:30" or "8:15 AM". The three formats cover what the demo CSV/Excel realistically contains; the bifurcation `<1` vs `≥1` is unambiguous because a day-fraction is always < 1 and minute-counts are always ≥ 0.
- **Implementation details:** Uses `DateTime.TryParseExact` (invariant culture) rather than `TimeSpan.TryParseExact`, because TimeSpan custom formats have no meridiem specifier and no uppercase hour specifier. Meridiem text is normalised (`prefix + " AM/PM"`) so lowercase "am/pm" parses.
- **Impact (+):** one parser for every file type; round-trips Excel fractions and human text alike.
- **Impact (−):** a bare integer like `60` means 01:00, not 60 seconds — acceptable because column semantics are minutes (documented in USER_MANUAL).
- **Verification:** `TimeParserTests` (theories for 24h, 12h, fraction, bare number, invalid).

## D-040 Chi-square: equal-probability bins, square-root count, df = k − 1 − p

- **Date:** 2026-09-13
- **Decision:** Bins are equal-probability (interior edges at the fitted distribution's quantiles i/k; outer edges at sample min/max). Bin count k = ceil(√n) clamped to [5,20]. Degrees of freedom df = k − 1 − p with p = number of fitted parameters.
- **Rationale:** Equal-probability bins are the textbook approach for continuous GOF; every interior bin is expected to hold n/k observations, which keeps the test unbiased regardless of the fitted shape. k≈√n is the standard rule of thumb (CONTEXT §3.5 predates this choice); clamping keeps tiny samples testable and huge samples printable.
- **Implementation details:** `BinSelector.BinCount`, `BinomialSelector.EqualProbabilityEdges` build edges from the fitted CDF captured as a delegate (see D-042); `ChiSquareTest` computes Σ(O−E)²/E and p = 1 − CDF_χ²(statistic). MathNet `ChiSquared` supplies only the CDF; the test itself is implemented here (D-003 note about nested critical values applies).
- **Impact (+):** deterministic, defensible, matches the viva formula.
- **Impact (−):** outer-edge approximation makes the first/last bin expected counts slightly less than n/k — immaterial in practice (guarded, see D-044).
- **Verification:** `ChiSquareTests.BinCount_FollowsSquareRootRule_ClampedToFiveAndTwenty`.

## D-041 Gamma fitter uses method-of-moments

- **Date:** 2026-09-13
- **Decision:** `GammaFitter` estimates shape = x̄²/Var, rate = x̄/Var (moment matching).
- **Rationale:** Gamma MLE has no closed form (numeric optimisation). The viva can derive MoM in one line from E[X]=shape/rate and Var[X]=shape/rate²; the uniform and normal fitters are closed-form MLE, so MoM is the only approximate family and is clearly documented, per kickoff D ("Gamma MoM").
- **Implementation details:** MathNet `Gamma(shape, rate)` is shape–rate parameterised; parameters stored as `shape`/`rate`.
- **Verification:** `FittingTests.Gamma_MomentEstimatesMatchSampleMoments` (shape/rate ≈ mean, shape/rate² ≈ variance within 5%).

## D-042 FittedDistribution carries CDF/InverseCDF delegates

- **Date:** 2026-09-13
- **Decision:** `FittedDistribution` wraps the MathNet distribution instance plus `Func<double,double>` `Cdf`/`InverseCdf` delegates captured at construction from the concrete distribution type.
- **Rationale:** MathNet's public `IContinuousDistribution` interface exposes densities and sampling but NOT the CDF/quantile function (the class carrying them is internal — confirmed by reflection). The equal-probability binning needs exactly those two functions; capturing them where the concrete type is known keeps `FittedDistribution` dependency-light and its consumers type-agnostic.
- **Implementation details:** Each fitter builds `new Exponential(rate)` etc. and passes `dist.CumulativeDistribution` / `dist.InverseCumulativeDistribution` as method groups. BinSelector/ChiSquareTest consume the delegates, not the MathNet type.
- **Impact (+):** no reliance on an internal MathNet type name; binning logic testable with any fit.
- **Impact (−):** three extra properties in the record — worth it to keep the API honest.
- **Verification:** full FittingTests + ChiSquareTests green.

## D-043 Normal/Lognormal σ use MLE denominator n

- **Date:** 2026-09-13
- **Decision:** `NormalFitter` and `LognormalFitter` divide the squared deviations by n (not n−1).
- **Rationale:** We report MLE parameter estimates; the MLE of σ² divides by n. The chi-square test treats parameters as fixed, so the bias correction is irrelevant to the GOF and mixing estimators would only confuse the viva narrative.
- **Verification:** `FittingTests.Normal_RecoversTrueMoments` / `Lognormal_RecoversMuSigma`.

## D-044 Chi-square guards fail loud (E ≥ 1, df ≥ 1)

- **Date:** 2026-09-13
- **Decision:** `ChiSquareTest.Run` throws `InvalidOperationException` when any expected bin count is < 1 or when df = k−1−p drops below 1.
- **Rationale:** The χ² approximation is unreliable below these thresholds; printing a p-value anyway would silently endorse a garbage test. Per AGENTS §12, fail loud rather than fabricate a number.
- **Implementation details:** k is clamped ≥ 5 and df≥1 normally holds; the guard protects degenerate fitters (e.g. uniform with tiny n) and 2-parameter families at the lowest bin count.
- **Verification:** `ChiSquareTests` green; degenerate paths raise clean exceptions (fit command prints them as errors, not stack traces).

## D-045 Sample CSV tracked alongside the XLSX via .gitignore negation

- **Date:** 2026-09-13
- **Decision:** `.gitignore` now also negates `!samples/sample_patients.csv`, so both the XLSX and its CSV twin are committed.
- **Rationale:** The demo (2026-09-16) may run entirely from a terminal; the CSV is the zero-dependency twin of the XLSX (no ClosedXML needed to inspect the data).
- **Implementation details:** Data files remain otherwise ignored — real patient data must never be committed.
- **Impact:** (+) Easy terminal-side verification and diffing of the sample. (−) An extra committed binary-adjacent file to keep in sync.
- **Alternatives considered:** Keep CSV in `.gitignore` and regenerate on demand — rejected, because the demo machine may be offline (Agents §10.4).
- **Verification:** `git status` shows the CSV tracked after regeneration; `verify --file samples/sample_patients.csv` exits 0.

## D-046 CLI reworked as a subcommand dispatcher in Milestone 2

- **Date:** 2026-09-13
- **Decision:** `Program.Run(args, stdout, stderr, fileLogger)` dispatches on `args[0]`. Commands: `simulate-params` (the renamed M1 command — remains the only rate-driven path), `verify`, `fit`, `simulate-data`, `export`, each in `src/OpdSimulator.Cli/Commands/`.
- **Rationale:** Milestone-1 bare flags would have collided with data-driven entry points. A first argument dispatcher keeps each command's parser tiny and lets the test runner hand a StringWriter/StringReader into every path (public `Run`), which is how the CLI tests drive the whole app headlessly.
- **Implementation details:** `simulate-data` accepts `--servers 1,2,3` and runs one full M1 engine per count; each count is refused independently when ρ ≥ 1 (no stack trace), and the command exits 0 if at least one run completed. Only `exponential` is accepted by `simulate-data` in M2 (clean refusal, exit 2, for other families). `fit` writes a JSON report (`logs/fit-YYYYMMDD-HHMMSS.json`, System.Text.Json) for independent SPSS cross-checking.
- **Impact:** (+) One logical entry point; testable end to end; each command self-documenting with its own `--help`-style usage. (−) A reworked entry surface — the old bare-flag form is gone (documented in USER_MANUAL §3 and DEV_LAUNCH §5).
- **Alternatives considered:** Separate executable per command, and positional `--file`-only forms — both rejected as heavier than a dispatcher with subcommands.
- **Verification:** `CliRefusalTests` updated with the `simulate-params` prefix; `CliDataCommandTests` (5 tests) cover verify exit codes, issue listing, unknown-command exit 2, the server sweep, and the non-exponential refusal. Live runs verified on Ubuntu 24.04.

## D-047 Sample data + dirty fixture are generated by a standalone tool, not hand-written

- **Date:** 2026-09-13
- **Decision:** `scripts/sample-data-generator` (a standalone console app NOT in the sln) writes `samples/sample_patients.{xlsx,csv}` and the dirty fixture `tests/OpdSimulator.Data.Tests/Fixtures/dirty_missing.xlsx`. Driven by `scripts/make-sample-data.sh`. Seeded `Random(42)`; inverse-CDF exponential draws.
- **Rationale:** The sample must be (1) reproducible for the viva ("why is the mean inter-arrival 1.78, not 2.0?" — sampling variation of a documented seed), (2) tied to the generator's intended ρ = 0.75 (inter-arrival Exp(λ=0.5)/min, service Exp(μ=0.666…)/min, c=1), and (3) able to produce a dirty file with exactly one defect per row for the validator tests.
- **Implementation details:** Arrivals start 08:15; `screening_start = arrival + small pre-service delay`; all rows exit at Screening ⇒ p_exit = 1.0. The dirty fixture triggers: missing arrival, bad stage value, `end < start`, empty row, out-of-order arrival — each on its own row.
- **Impact:** (+) Deterministic, self-healing fixtures; the CSV sample is diffable. (−) A third generator to keep in sync with the loader schema (columns) — guarded by FixtureTests, which fail loudly if the fixtures no longer pass validation.
- **Alternatives considered:** Hand-writing the Excel once by scripted commands — rejected: not reproducible for the viva.
- **Verification:** `FixtureTests` (3 tests) green: both samples validate clean, the dirty fixture is rejected with exact row numbers; live `verify`/`fit`/`simulate-data` runs match the committed files.

## D-048 Sample data stores wall-clock times at second precision (HH:MM:SS)

- **Date:** 2026-09-13
- **Decision:** `scripts/sample-data-generator` writes times as `H:mm:ss` (e.g. `8:17:12`), quantised to whole seconds, instead of `H:mm` whole minutes. Chosen over decimal minutes (e.g. `8.25`).
- **Rationale:** The M2 smoke test showed chi-square rejecting a genuinely exponential sample at p ≈ 0 for BOTH inter-arrival and service times. The test is calibrated correctly — the minute-rounded storage collapsed the continuous exponential to ties, so the empirical distribution looked discrete. Quantising at 1/60 min keeps the distortion (~0.008 min) far below the chi-square bin width (≈13 min at k = 8), which the divergence from p ≈ 0 to p ≈ 0.10/0.26 confirms. HH:MM:SS wins over decimal minutes because the wall-clock strings remain human-readable in the viva and match a plausible real clinic log format; decimal minutes are opaque to field staff.
- **Implementation details:** The RNG stream is untouched — seed 42 draws the same exponential gaps/ service times as before; only the string format changes. TimeParser already accepted `H:mm:ss`, so no parser change was needed; a new `TimeParserTests` case (`8:17:30` → 497.5) pins the `H:mm:ss` path alongside the existing `HH:mm` cases (no HH:MM regression).
- **Impact:** (+) chi-square now honestly accepts the fitted exponential (p 0.103 / 0.258); (+) demo output is sample-consistent with the fitted means. (−) Simulated ρ at c=1 nudges 0.81 → 0.82 because μ̂ now uses untruncated service times (1.45 → 1.464 min).
- **Alternatives considered:** (a) HH:MM:SS — chosen, see rationale. (b) Decimal minutes — rejected: unreadable and unlike clinical logs.
- **Verification:** `fit --file samples/sample_patients.xlsx --distribution exponential` → p = 0.103 (inter-arrival) and p = 0.258 (service), both Fail-to-reject at α = 0.05. Full suite 98 tests green.

## D-049 Engine generalised to run a NetworkTopology; the single-stage path delegates

- **Date:** 2026-09-13
- **Decision:** `Engine` now runs any ordered `NetworkTopology` via `Run(NetworkTopology, seed, horizon)`. The classic single-stage `Run()` simply builds a one-stage topology (`NetworkTopology.CreateSingleStage`) and delegates. New Core types: `StageSpec` (immutable config), `Stage` (runtime: queue + servers + derived λᵢ), `NetworkTopology` (λ₀, ordered stages, one probabilistic exit stage, product-rule effective rates, all-stage ρ validation), and `StageMetrics` (per-stage ρᵢ, utilisation, wait, queue, throughput) attached to `SimulationResult`.
- **Rationale:** Realises D-006 (N-stage generic) exactly as the kickoff demanded — "extend, don't rewrite": `Run()` now returns the identical M1 numbers (metric-identical) through the same loop code, with the per-stage state generalised from a lone `Server[]`+`Queue` to a `Stage[]`. A separate `NetworkEngine` class was rejected because the two loops would drift apart and the M1 regression would silently rot.
- **Implementation details:** Routing uses the existing `EventType` mapping (stage `i` completes via event type `i+1`), so no new event types were added. Completion routes downstream except at the exit stage, where a uniform draw against `p_exit` decides continuation (FR-SIM-3). Effective rates follow the product rule λᵢ = λ₀·Π_{j<i}(1−exitProb_j) (D-007). `Patient` gained `SystemArrivalTime` (whole-journey clock) and `AdvanceToStage` (per-visit re-anchor that resets stage service milestones). Each run materialises fresh `Stage[]` runtime so queue/server state never leaks between seeds.
- **Impact:** (+) Multi-stage clinic network is now a config change; (+) per-stage metrics and ρᵢ exist for FR-STAT-6/FR-VAL-1. (−) `SimulationResult` aggregate `AverageQueueLength`/`StageUtilisation` are means over stages — whole-network values deliberately stay stage-explicit in `StageMetrics`.
- **Alternatives considered:** (a) Generic network engine from the start (rejected — rewrites M1). (b) Bite the D-017 idle-pick first (see D-050).
- **Verification:** `EngineTests.Run_M1Regression_SingleStage_GoldenValues` + the CLI golden test lock served = 29892 / wait = 0.724 / ρ = 0.75; 3-stage `Run_ClinicNetwork_*` tests assert derivation λ_doctor = λ₀·(1−p_exit) and routing fractions; 114 tests green, 0 warnings.

## D-050 Server assignment: Milestone-1 lowest-ID bias fixed to random-among-idle

- **Date:** 2026-09-13
- **Decision:** Idle-server selection is now an injectable `IServerSelectionPolicy`. Production default `RandomIdleSelection` picks uniformly among idle servers using one `NextDouble` when ≥2 are idle (no draw when exactly one is idle, preserving the single-server M1 RNG stream); `LowestIdSelection` reproduces the old M1 behaviour for one negative regression test.
- **Rationale:** D-017 documented random-among-idle, but the Milestone-1 engine actually used `FirstOrDefault(!IsBusy)` — the lowest-ID server. That is a latent bug: the lowest-index server is always the first choice, so in low-load regimes (both servers idle) it grabs nearly all arrivals. The FR-STAT-7 imbalance flag (max−min utilisation > 0.15) is only meaningful once the assignment policy is fair.
- **Implementation details:** `Stage.Queue` + `Server[]` per stage; the engine calls the policy only when `HasIdleServer` (always true at the call sites). The negative test uses a low-load symmetric 2-server stage (λ = 2, μ = 4, c = 2, ρ = 0.25) where the bias is strongest: lowest-ID yields |util₀−util₁| ≥ 0.10 while random stays below.
- **Impact:** (+) Fair per-server metrics; (−) Multi-server M/M/c runs now consume extra RNG draws, so the M2 sample sweep numbers for c=2,3 (ρ 0.41/0.27 waits) will be refreshed during M3 verification (G). Single-server numbers are unchanged.
- **Alternatives considered:** (a) Round-robin — rejected: periodic assignment correlates arrivals to servers and is less defensible orally than "random among idle". (b) Lowest-ID "as-is" — rejected: breaks FR-STAT-7 intent.
- **Verification:** `EngineTests.Run_NetworkSymmetricServers2_RandomSelection_BalancesUtilisation` (diff < 0.10) and `..._LowestIdPolicy_RecreatesImbalance` (diff ≥ 0.10) both green on seed 42.

## D-051 Clinic calendar model: block-relative days, gated Poisson stream, per-open-day operating time

- **Date:** 2026-09-13
- **Decision:** `ClinicCalendar` (Core/Calendar) models the schedule as: t = 0 anchored at the day-0 arrival window; a "day block" is 24 h from that anchor, whose weekday is `(startDay + blockIndex) mod 7`; admissions are allowed only in the first `OpenDurationMinutes` (default 165 = 08:15→11:00) of an open day's block (open Mon–Thu + Sat per CONTEXT §1.1). Arrivals are one continuous Poisson stream for `generatorDays` blocks; the gate admits only arrivals landing inside an open-day window and under the optional daily cap (resets per block). Operating time (D-018) is summed per open-day block as first admitted arrival → last service end, so overnight gaps never dilute utilisation.
- **Rationale:** (1) Anchoring blocks at the window start keeps every simulation time ≥ 0 and avoids the pre-8:15 negative-time problem of a midnight anchor. (2) A single Poisson stream with fire-time gating is the simplest viva-defensible model: "the clinic's potential demand is a Poisson process; the calendar is the admission gate" — no per-day draw resets, no special-casing the first arrival after a weekend, and closed days are just blocks where the gate always refuses. (3) D-018's per-day denominator must be summed per open day in a multi-day run, or weekend/night gaps would falsely halve utilisation.
- **Implementation details:** New `Engine.Run(NetworkTopology, ClinicCalendar, generatorDays, seed, dailyCap)` + a private nested `CalendarGate` holding admittedPerDay, per-day first-arrival/last-service-end, the daily cap counter and StopTime = `(generatorDays−1)·1440 + openDuration`. The existing horizon `Run` delegates to the same `RunCore` with `calendar == null`, so the M1 path (served 29892, wait 0.724, ρ 0.75) executes identical statements and stays guarded by its regression tests. `SimulationResult` gained `AdmittedPerDay`, `GeneratorDays`, `DailyCap`. `ClinicCalendar.FormatClock` renders wall-clock strings for the viva/UI (C4). Closed blocks simply admit nothing; services already in progress drain past 11:00 (FR-SIM-6), which the drain test forces with ρ = 0.5, μ = 0.1.
- **Impact:** (+) Multi-day, calendar-accurate runs; (−) Calendar runs are a separate engine entry point from the M1 path (intentional — isolation keeps the M1 regression guard meaningful).
- **Alternatives considered:** (a) Per-day Poisson reset (fresh first arrival each morning) — rejected: less defensible phrasing and more edge cases. (b) Midnight-anchored day boundaries with a pre-window dead zone — rejected: negative times for t < 08:15 complicate gating. (c) Synthetic WindowOpen FEL events to skip idle nights — rejected: unnecessary, the continuous stream already moves the clock through them.
- **Verification:** `ClinicCalendarTests` (defaults, window-boundary theory, Friday/Sunday closure, `--start-day` weekday shift, FormatClock, ctor guards) and 7 `EngineTests.Run_Calendar_*` facts (single-day admit+drain, 7-day Fri/Sun zero admissions, start-day Friday first block closed, cap binds 4/day × 5 open days, same-seed reproducibility, drain past 165, arg guards). 139 tests green, 0 warnings; M1 metric regression unchanged.

## D-052 Stage-aware `simulate-data`: clinic-flow ordering, blank-downstream-stage rule, per-stage server-count contract

- **Date:** 2026-09-13
- **Decision:** `simulate-data` fits **each detected stage** with its own μᵢ and orders the stages by the canonical clinic flow via `ClinicStageOrder` (Reception → Screening → Doctor, Data/Preprocess), regardless of CSV column order. Single-stage files keep the M2 `--servers 1,2,3` sweep — one M/M/c run per count with **numerically identical metrics** (the output text is normalised to canonical stage names and the network log form; see D-054). Stage-aware files require exactly **one `--servers` count per detected stage in flow order** (count mismatch = usage error exit 2) and run a single network through `Engine.Run(topology, …)`. `DataValidator` acquires one relaxation: a stage cell may be blank **only when that stage comes strictly after the row's `departure_stage`** in the clinic flow (a Screening exit has no doctor times). p_exit is estimated and bound to Screening **only when Doctor exists**; otherwise the exit stage index is −1 and everyone leaves at the last stage.
- **Rationale:** (1) Clinic knowledge belongs in the Data layer, never the engine (AGENTS §4); the engine consumes an already-ordered `NetworkTopology`, so simulated order always matches the real flow and `simulate-data` vs `simulate-network` stay consistent. (2) Single-stage metric preservation protects the M2 demo path and the M/M/c sweep's validation value (one command = M/M/c table). (3) Blank downstream cells are real data, not dirt: forcing fabricated doctor times would corrupt μ_doctor. (4) p_exit only matters when a stage follows Screening, mirroring the routing law λ_doctor = λ₀·(1 − p_exit) of D-015; with no Doctor, "exit probability" is meaningless. (5) The relaxation is directional and strict in both directions: earlier-stage blanks and arrival blanks are still rejected, so D-038's strictness survives where it matters.
- **Implementation details:** `ClinicStageOrder.Flow` is the single source of the clinic flow; `ClinicStageOrder.FlowIndex(stage)` returns the flow position (unknown stage → int.MaxValue). `DataValidator.ValidateStageCell` checks `StageMayBeBlankFor(column, row)`: the column's stage name (split off `_start`/`_end`) must have flow index strictly greater than the row's `departure_stage`. `SimulateDataCommand` builds `StageSpec[]` from flow-ordered μᵢ and server counts, computes p_exit via `PExitCalculator` when Doctor is present, and prints results with the new `Program.PrintNetworkMetrics` (per-stage block: served, avg wait, avg queue, stage util, per-server util, throughput, ρᵢ = λᵢ/(c·μ); network totals block). Unstable stage-aware runs refuse with exit 1 and the single message listing ALL unstable stages.
- **Impact:** (+) Realistic M3 data validates and simulates without fabrication; (−) `--servers` now surprises M2 users who pass 3 counts on a 3-stage file — mitigated by the explicit flow-order usage wording and the count-mismatch exit-2 error naming the detected stages.
- **Alternatives considered:** (a) Keep the M2 alphabetical pair order — rejected: μ would be burned onto the wrong stage whenever columns aren't written in flow order. (b) Allow any blank cell — rejected: silently weakens D-038 everywhere, including columns before `departure_stage`. (c) Warn-and-exclude rows with blank downstream cells — rejected: excludes statistically valid rows and changes p_exit denominators.
- **Verification:** 2 new `DataValidatorTests` facts (blank doctor cells accepted for Screening exit; blank reception cell for Doctor exit still rejected) + 3 new `CliSimulateDataNetworkTests` facts (3-stage file → exit 0, `p_exit = 0.7`, 3 per-stage metric blocks + network totals, and `Fitted from data: λ = 0.2`; unstable 3-stage file → exit 1 listing Reception ρ = 6.00 and Screening ρ = 4.00; `--servers 1,2` on a 3-stage file → exit 2 usage error). Full suite 144 tests green (76 Core + 58 Data + 10 Cli), 0 warnings; live CLI smoke: 3-stage run serving 109 patients with per-stage blocks and network totals.

## D-053 `simulate-network` command: inline parameter flags instead of a JSON config, with the B3 pre-run ρᵢ print

- **Date:** 2026-09-13
- **Decision:** The parameter-driven network command is `simulate-network --lambda λ₀ --c 1,2,3 --mu μ₁,μ₂,μ₃ [--stages …] [--p-exit p] [--days N] [--start-day …] [--cap N] [--horizon m] [--seed s] [--verbose]` — **named inline flags, not a JSON config file**. `--verbose` prints the routing-derived ρᵢ = λᵢ/(cᵢ·μᵢ) per stage before the run (the B3 trace aid). `--p-exit` is bound to the second-to-last stage (Screening) and requires ≥ 3 stages; `--days`/`--start-day`/`--cap` carry the D-009 day model through `Engine.Run(…, ClinicCalendar(), generatorDays, …)`; `--days` and `--horizon` are mutually exclusive run modes.
- **Rationale:** (1) The M3 TODO row said "named network JSON/config" — a JSON file adds a ser/deser dependency, a schema to document, and a file to find on the demo machine for zero behavioural gain; the stage list, server counts, rates and p_exit are naturally *options*, and stage-aware `simulate-data` already proves the same five parameters can be validated and run. (2) Named flags are viva-defensible ("the c/μ alignment defines the network") and testable in-process without temp files. (3) The routing-derived λᵢ (D-007) is already exposed by `NetworkTopology.EffectiveArrivalRate`/`RhoFor` (D-049), so the B3 print is a pure read with no new engine state.
- **Implementation details:** New `Cli/Commands/SimulateNetworkCommand.cs`; `CliShared.TryParsePositive` shared option parser helper; dispatch added to `Program.Run` + GlobalUsage. Pre-run print iterates `topology.StageSpecs` calling `EffectiveArrivalRate/RhoFor`. Calendar runs add a `── Clinic day model ──` header (generator days, start day, open weekdays, 08:15–11:00 window, daily cap) then `PrintNetworkMetrics` (D-052). Refusals reuse `UnstableSystemException` → stderr + exit 1.
- **Impact:** (+) One less file/dependency; the exact demo command is visible in the manual; (−) a named JSON "scenario file" that could later be reused/audited is postponed — revisit only if the GUI milestone (M5) needs scenario persistence.
- **Alternatives considered:** (a) JSON config file — rejected (rationale 1). (b) Reuse `simulate-data` with `--stages` fixed to a required network — rejected: fitting and parameter-driven runs are different intents; `simulate-params` is already the single-stage parameter path, so this extends that idea uniformly. (c) Expose ρᵢ only post-hoc via StageMetrics — rejected: B3 explicitly wants the *pre-run* print that names which stage would refuse.
- **Verification:** `CliSimulateNetworkTests` (3-stage run exit 0 with 3 metric blocks; `--p-exit 0.7` run reduces Doctor to ≈ 0.3·λ₀ (empirical util ≈ 8%; ρ_doctor = 0.1); `--verbose` prints ρᵢ in flow order incl. Doctor `→ ρ = 0.1`; `--days 5 --cap 80 --start-day Monday` identical stdout across two same-seed runs; unstable → exit 1 stderr listing BOTH unstable stages with ρ 6.06 and 4.00; 7-arg usage-error theory). Full suite **156 green** (76 Core + 58 Data + 22 Cli), 0 warnings; live CLI smoke with `--verbose --days 5 --cap 80` shows the pre-run block, the day model, and 124 served across three stages.

## D-054 `simulate-data` single-stage output text is normalised; the metrics are the contract

- **Date:** 2026-09-14
- **Decision:** Stage names are reported via `ClinicStageOrder`, so a single-stage file now prints the canonical name (`Screening`) instead of the raw CSV spelling (`screening`), the section header follows suit, and the engine's start-of-run log line uses the same network form as multi-stage runs (`stages=Screening(c=1, μ=…) λ0=… ρs=[…]`) instead of the old single-stage layout. The M2 `--servers 1,2,3` sweep keeps its one-run-per-count semantics with **numerically identical metrics**.
- **Rationale:** The "byte-for-byte" stability claim (D-049/D-050/D-052) was falsified by the M3 merge-verification diff against the pre-merge tip `b5f6a7d`: the fitted line's stage-name case, the section header, and the INF start line all changed, while every simulation number was identical (served 29892, wait 0.724, ρ 0.75; sweep ρ/waits 0.82/6.058, 0.41/0.315, 0.27/0.030). Output text is for humans and will continue to evolve; it must not be treated as a stability contract.
- **Implementation details:** Wording in DEV_LAUNCH, DECISIONS, PROGRESS, TODO and VIVA_ANSWERS tightened from "byte-for-byte" to "metric-identical"/"numerically identical"; the Core regression test renamed `Run_SingleStage_ByteForByteRegression` → `Run_M1Regression_SingleStage_GoldenValues` and the CLI test → `SimulateParams_Regression_M1GoldenValues`; both assert numbers, never string formats.
- **Impact:** (+) Honest contract — metrics stable, text free to improve; (−) the earlier "byte-for-byte" phrasing in committed docs is now out of date (corrected by this entry).
- **Alternatives considered:** Restore the old single-stage output exactly — rejected: canonical casing and the unified log line are improvements, and what the M2 demo depends on is the metrics, not the formatting.

## D-055 The M4 viva trace is a first-class sink feature, not a Serilog side-effect

- **Date:** 2026-09-14
- **Decision:** Milestone 4 lands a new public feature: a deterministic, ordered
  event trace (`OpdSimulator.Core.Trace` namespace) that the engine emits through
  an `ITraceSink` per run, surfaced to the user by the new `trace` CLI command.
  The trace is a compact flat-file story ("T=… wall  TYPE  P#  location  q=…")
  that a patient-level simulation produces — distinct from the existing Serilog
  channel, which logs with free text and structure for debugging (FR-VAL-4).
- **Rationale:** The viva needs a human-readable walk-through that is independent
  of log-file volumes (Debug events at 29892 patients are unreadable as a story).
  A dedicated event stream also gives a byte-stable artefact that can be locked by
  regression tests, which free-form Serilog output never can be.
- **Implementation details:** Nine new files under `src/OpdSimulator.Core/Trace/`
  (`TraceLevel`, `TraceEventType`, `TraceEvent`, `ITraceSink`, `TraceFormatter`,
  `TraceClock`, `TraceRandomSource`, `TextWriterTraceSink`, `NullTraceSink`).
  The engine emits a `TraceEvent` per occurrence only when a sink is attached.
  The CLI command `dotnet run --project src/OpdSimulator.Cli -- trace …` renders
  levels `events|state|rng`, writes to stdout or `--output`, and reports served
  counts. Level filtering lives in `TraceFormatter`, never in the engine.
- **Impact:** (+) Strong viva evidence and a testable contract; (+) a seam for the
  M5 GUI event log reuse; (−) two "log" concepts in the codebase (Serilog + trace)
  that must be kept clearly separate — the former is free-form diagnostics, the
  latter is the deterministic record of simulation events.
- **Alternatives considered:** (a) Emit the trace only from the CLI by re-running
  events — rejected: the engine is the only trustworthy source of event ordering;
  (b) extend Serilog with a compact template — rejected: Serilog output is not a
  stable machine-readable contract and formatting is on the critical path.

## D-056 TraceEvent schema: five patient rows + one RNG row, with queue semantics fixed column-by-column

- **Date:** 2026-09-14
- **Decision:** `TraceEvent` is a record with `Time, Type, PatientId, StageName,
  ServerId, QueueLength, Details`. Types: `Arrival|StartService|EndService|Route|
  Exit|Rng`. The `q=` column semantics are documented per row type:
  Arrival = stage queue length + 1 (the arriving patient is present); StartService =
  queue after any dequeue; EndService = queue before the freed server pulls the
  next patient; Route = destination queue after placement; Exit = null (`q=-`).
  Server ids are zero-based (`s0`) to match `Server.Id`; wall clock is anchored at
  the arrival-window start (08:15) with seconds truncated (floor), never rounded.
- **Rationale:** Each window must tell exactly one defensible number. A byte-stable
  golden file requires deterministic formatting — invariant culture everywhere and
  floor-truncated seconds so 0.999 of a minute cannot flip the seconds column.
  Zero-based server ids avoid a 1-off explanation during the viva.
- **Implementation details:** `TraceFormatter` uses `CultureInfo.InvariantCulture`
  for all numbers; `TraceClock.Format` floors wall minutes and truncates the
  fractional-minute seconds term. The engine owns the q values (it builds each
  event knowing the live queue), so the numbers cannot drift from the metrics.
- **Impact:** (+) A human can recompute every row by hand from the RNG line;
  (+) byte-stable across OS/locale for the golden test; (−) the q= semantics must
  be explained once in the viva (documented in `TraceEvent` XML remarks).
- **Alternatives considered:** Report Arrival as queue-before (excluding the new
  patient) — rejected: the patient is already present at the stage, so "+1" matches
  the state the metric counters see at that instant.

## D-057 TraceRandomSource is a passive wrapper: the trace observes, never changes the RNG stream

- **Date:** 2026-09-14
- **Decision:** The engine always runs its RNG through `TraceRandomSource`, which
  counts draws and remembers the last uniform deviate, forwarding `NextDouble` and
  `SetSeed` unchanged. The engine reads `DrawCount`/`LastDraw` right after each
  draw to emit an `Rng` row. Attaching a sink must change no metric; a regression
  test (`AttachingTraceSink_DoesNotChangeResults`) locks this.
- **Rationale:** A trace that re-randomised the run would be corrupt — the numbers
  in the story would never again match the metrics. Because the wrapper forwards
  draws verbatim, seed-42 reproduces the Milestone-1 golden values (served 29892,
  wait 0.724, ρ 0.75) with a sink attached or not.
- **Implementation details:** `SetSeed` also resets the draw counter and last draw,
  so each `Run` starts echoing from draw #1. Server selection consumes a draw only
  when more than one server is idle (D-050), so Rng rows appear only for actual
  draws; the `EmitRngDrawIfDrawn` helper emits nothing when no draw occurred.
- **Impact:** (+) Trace fidelity is test-locked; (+) the M1 regression guarantee is
  preserved by construction, not by luck; (−) one more indirection on the RNG hot
  path (a single counter increment — negligible).
- **Alternatives considered:** Pass the wrapper only at `--level rng` — rejected:
  the event stream must be identical at every level (level only filters rendering),
  so the wrapper is always present.

## D-058 The trace and the statistics are cross-checked by test: they must tell the same story

- **Date:** 2026-09-14
- **Decision:** Regression tests prove the trace is faithful to the engine's own
  bookkeeping: the number of `Exit` rows equals `TotalPatientsServed`, and the
  per-patient average wait recomputed from trace rows (start − arrival per patient
  id) equals `AverageWaitMinutes` to 9 decimal places. The golden file
  (`tests/OpdSimulator.Core.Tests/Fixtures/trace-5-patients.txt`) is the frozen,
  hand-verified 5-patient walk-through.
- **Rationale:** A trace that contradicted the metrics table would embarrass the
  viva ("your own two outputs disagree"). This cross-check turns that impossibility
  into a test, and the golden file turns "the story" itself into a regression
  target so any future engine change that alters a patient's journey fails.
- **Implementation details:** `TraceRegressionTests` renders fresh runs against the
  fixture with byte equality (CRLF normalised), asserts the tamper-detection works
  (`GoldenLock_DetectsTamperedFixture`), and locks draw-by-draw parity with the
  reference `System.Random(42)` sequence (`RngRows_TrackTheReferenceRandomSequence`).
  Six new Core tests → 163 total.
- **Impact:** (+) The viva's central artefact is guarded by CI; (+) any RNG change
  (D-050-style) now ripples visibly instead of silently degrading the story;
  (−) the fixture must be regenerated and hand-re-verified if the draw sequence or
  a formatting rule intentionally changes.
- **Alternatives considered:** Auto-update the golden file on mismatch — rejected:
  an automated overwrite would let drift in silently ("no auto-overwrite" rule).

## D-059 The `trace` command writes with a file-only logger so stdout is pure trace lines

- **Date:** 2026-09-14
- **Decision:** The CLI's `trace` command constructs the engine with the parsed
  `fileLogger` (the `--file-only` Serilog logger with Debug-minimum sinks but NO
  console sink), and "CLI run requested" was demoted from `Log.Information` to
  `Log.Debug` so the demo-response console sink (Information-minimum) stays quiet.
  Trace lines are the only content on stdout; diagnostics still go to file logs.
- **Rationale:** A trace piped into `grep`/a file must contain only trace rows —
  an INF prefix line ("CLI run requested") would corrupt downstream parsers and
  look sloppy in the viva. The engine never writes Serilog narration to stdout
  because it is given the file-only logger.
- **Implementation details:** `TraceCommand.Run(rest, stdout, stderr, fileLogger)`;
  the trace itself is rendered via `TextWriterTraceSink` bound to stdout or an
  `--output` file. Exit codes: 0 success, 1 unstable-system refusal (single stderr
  line), 2 usage or file-write error.
- **Impact:** (+) Pipeline-friendly output; (+) engine noise isolated in file logs;
  (−) the global "CLI run requested" line is now only in file logs (nothing lost —
  everything is still logged, just at Debug).
- **Alternatives considered:** Route stdout through the Serilog console sink and
  filter — rejected: sinks filter by level, not content; a dedicated writer is the
  only clean way to guarantee byte-pure trace output.

## D-060 Welcome Panel Content Source

- **Date:** 2026-09-14
- **Decision:** Course info, member names, professor name, and logo paths live in
  `CourseInfo.cs` constants, not hardcoded in XAML.
- **Rationale:** a single source of truth makes updating for the next cohort a
  one-file change; branding cannot drift from the view.
- **Implementation details:** `Views/WelcomeCard.axaml` + `ViewModels/WelcomeCardViewModel.cs`
  bind to `CourseInfo.cs` (PRD FR-UI-5, AGENTS §16.6).
- **Impact:** (+) one file to edit for any branding change; (+) view model stays a
  pure projection of constants.
- **Alternatives considered:** hardcode in XAML — rejected: drift, harder to localise.

## D-061 Searchable Dropdown as Reusable Control

- **Date:** 2026-09-14
- **Decision:** A custom `SearchableDropdown` control, not a styled `ComboBox`.
  Built once, used for every dropdown in the app.
- **Rationale:** consistent behaviour, a single place to fix bugs, and one
  implementation that guarantees FR-UI-6 across the UI.
- **Implementation details:** `controls/SearchableDropdown.axaml` — type-to-filter,
  "×" clear, Up/Down/Enter/Escape, "no matches" empty state (FR-UI-6, AGENTS §16.5).
- **Impact:** (+) one component to test and document; (+) uniform UX.
- **Alternatives considered:** style ComboBox per instance — rejected: drift and
  duplication.

## D-062 Theming via Single Resource Dictionary

- **Date:** 2026-09-14
- **Decision:** All colours, fonts, and spacing in `Theme.axaml`, referenced via
  `DynamicResource`. No inline style values anywhere.
- **Rationale:** consistency, an accessibility audit that can inspect one file, and
  a trivial future rebrand.
- **Implementation details:** `Theme.axaml` resource dictionary; common controls
  inherit via `DynamicResource` (NFR-8, AGENTS §16.3).
- **Impact:** (+) reviewers can restyle the whole app by editing one file; (+)
  Accessibility-relevant values are auditable in one place.
- **Alternatives considered:** per-view styles — rejected: inconsistency risk.

## D-063 Welcome Card Dismissal

- **Date:** 2026-09-14
- **Decision:** Welcome card fades out on "Start Calculation" and does not return
  within the session.
- **Rationale:** the user has seen it; blocking the results view again wastes
  screen space.
- **Implementation details:** fade ≤ 300 ms on click; not shown again for the rest
  of the session (FR-UI-5, AGENTS §16.6).
- **Impact:** (+) one-time onboarding; (+) no session-flag persistence needed.
- **Alternatives considered:** persist dismissed state — rejected: over-engineered
  for a session-scoped card.

## D-064 Results Panel Customisation

- **Date:** 2026-09-14
- **Decision:** The user selects which widgets appear in the results panel; the
  choice persists to local app settings.
- **Rationale:** different users care about different outputs — the professor may
  want chi-square, a developer may want the trace.
- **Implementation details:** settings icon / "Customise View" button; defaults =
  metrics + chi-square + trace; persisted across sessions (FR-UI-14, AGENTS §16.11).
- **Impact:** (+) settings schema and first-run defaults; (+) per-user storage.
- **Alternatives considered:** fixed layout — rejected: does not map to different
  stakeholder priorities.

## D-065 Keyboard-Only Navigation as a Contract

- **Date:** 2026-09-14
- **Decision:** Every UI workflow must be completable with keyboard alone, tested
  by unplugging the mouse before commit.
- **Rationale:** accessibility baseline; the keyboard-only test also catches
  tab-order bugs that a mouse naturally hides.
- **Implementation details:** AGENTS §16.7 keyboard contract + §16.8 pre-commit
  checklist; Tab/Shift+Tab/Escape/Enter/Space/F1 semantics (FR-UI-15, NFR-7).
- **Impact:** (+) accessibility baseline met; (+) tab-order bugs surface early.
- **Alternatives considered:** keyboard as afterthought — rejected: retrofits are
  expensive and fragile.

## D-066 Label + Placeholder + Tooltip + Accessible Name Pattern

- **Date:** 2026-09-14
- **Decision:** Every input carries four sources of clarity: a persistent visible
  label, format-example placeholder text, a hover tooltip, and a screen-reader
  accessible name.
- **Rationale:** different users access meaning differently; placeholder-only
  labels fail screen readers and low-vision users.
- **Implementation details:** AGENTS §16.7 example pairs; the pattern is enforced
  through the `ValidatedField` control (FR-UI-8, FR-UI-16).
- **Impact:** (+) all inputs built via `ValidatedField`; (+) WCAG AA labels.
- **Alternatives considered:** placeholder-only — rejected: WCAG failure.

## D-067 ValidatedField Reusable Control

- **Date:** 2026-09-14
- **Decision:** Build one `ValidatedField.axaml` control for every input — wraps
  label, input, placeholder, tooltip, and error message in a styled unit driven
  by `HasError` + `ErrorMessage`.
- **Rationale:** one place to enforce FR-UI-16, FR-UI-17, and the accessibility
  checklist.
- **Implementation details:** `controls/ValidatedField.axaml`; error state switching
  per AGENTS §16.9.
- **Impact:** (+) one control to test; (+) error UX is uniform everywhere.
- **Alternatives considered:** per-field validation markup — rejected: duplication
  and drift.

## D-068 Validate-on-Blur for Numeric Fields

- **Date:** 2026-09-14
- **Decision:** Numeric fields validate on blur (focus leaving), not on every
  keystroke. Dropdowns and file pickers validate on selection.
- **Rationale:** keystroke validation flashes false errors while typing
  (0 → 0. → 0.5).
- **Implementation details:** AGENTS §16.9 behaviour rules; validation timing is
  part of the field contract (FR-UI-17).
- **Impact:** (+) calm UX; (−) slightly delayed feedback is accepted.
- **Alternatives considered:** keystroke validation — rejected: noisy UX.

## D-069 Red + Icon + Message (Never Colour Alone)

- **Date:** 2026-09-14
- **Decision:** Error highlighting pairs a red border with an icon and an inline
  message; the accessible name updates to include "invalid".
- **Rationale:** ~8% of men and ~0.5% of women have red-green colour blindness;
  colour-only cues are invisible to them (WCAG 1.4.1).
- **Implementation details:** red border ≥ 2 px + icon + inline text + live-region
  announcement; colour is redundant, never sole (FR-UI-17, AGENTS §16.9).
- **Impact:** (+) three independent error channels; (+) WCAG 1.4.1 satisfied.
- **Alternatives considered:** colour-only — rejected: accessibility failure.

## D-070 Data Preview Is Read-Only by Design

- **Date:** 2026-09-14
- **Decision:** The selected-data preview is a verification surface, not an editor.
  It supports sort, scroll, copy, and row-level validation highlighting — not
  editing, formulas, row/column manipulation, or export.
- **Rationale:** (a) the preview answers "did my file load correctly?"; (b) editing
  inside the app would require save-back semantics that contradict the
  immutable-input contract; (c) a smaller feature set is faster to build, test,
  and defend.
- **Implementation details:** `controls/DataPreviewTable.axaml`, virtualised and
  read-only; `DataPreviewTable.axaml` (FR-UI-20, AGENTS §16.10).
- **Impact:** (+) focused scope; (−) editing workflows out of scope — answered with
  "export to Excel."
- **Alternatives considered:** (a) full editable grid — rejected: scope creep; (b)
  no preview at all — rejected: users can't verify load.

## D-071 Data Preview Virtualisation

- **Date:** 2026-09-14
- **Decision:** The preview uses row virtualisation (Avalonia `ItemsRepeater`) and
  does not materialise all rows into the visual tree.
- **Rationale:** 10,000+ rows would freeze the UI if rendered eagerly.
- **Implementation details:** only visible rows materialised; sort under 200 ms
  (NFR-10, AGENTS §16.10); tests include a 10k-row synthetic file.
- **Impact:** (+) NFR-10 performance target achievable; (+) smooth scroll at
  full-year scale.
- **Alternatives considered:** (a) pagination — rejected: extra clicks, worse UX;
  (b) hard row cap — rejected: hides real data.

## D-072 In-Program Guide Renders Embedded Markdown

- **Date:** 2026-09-14
- **Decision:** The in-program guide renders `docs/USER_MANUAL.md` (embedded as a
  resource) using Markdig, rather than hand-coded XAML help pages.
- **Rationale:** a single source of truth; updates propagate; contributors write
  markdown, not XAML.
- **Implementation details:** Markdig dependency; embedded resource + CI drift guard
  (FR-UI-18, AGENTS §17.1).
- **Impact:** (+) adds Markdig dependency; (+) content cannot drift; (−) guide is
  tied to the embedded copy's build timing.
- **Alternatives considered:** (a) hand-coded XAML help — rejected: content drifts;
  (b) external .chm — rejected: Windows-oriented.

## D-073 Presets Stored Under ApplicationData

- **Date:** 2026-09-14
- **Decision:** Presets live under
  `Environment.GetFolderPath(SpecialFolder.ApplicationData)/OpdSimulator/presets/`.
- **Rationale:** cross-platform, user-writable, survives app updates.
- **Implementation details:** AGENTS §17.2 storage path; `.gitignore` does NOT cover
  this path (outside the repo); `.gitignore` DOES cover `presets/` at repo root in
  case a developer creates one during testing (FR-UI-19, NFR-9).
- **Impact:** (+) install location is never written; (+) CWD changes cannot lose
  presets.
- **Alternatives considered:** (a) next to the .exe — rejected: Program Files is
  read-only on Windows; (b) CWD — rejected: changes with launch method; (c)
  registry — rejected: not cross-platform.

## D-074 Preset Schema Versioned

- **Date:** 2026-09-14
- **Decision:** Every preset carries `schemaVersion`. Loader refuses unknown future
  versions with a clear error; older versions are migrated forward.
- **Rationale:** prevents silent misinterpretation if the config schema changes in
  a later milestone.
- **Implementation details:** `schemaVersion` mandatory on load (AGENTS §17.2);
  NFR-9 backward compatibility; migration tests.
- **Impact:** (+) explicit versioning policy; (−) migration code cost for future
  schema changes.
- **Alternatives considered:** no version — rejected: silent breakage.

## D-075 Startup Starts Empty (No Auto-Restore)

- **Date:** 2026-09-14
- **Decision:** On launch, the application starts with empty fields. No preset is
  auto-loaded. No `_lastSession.json` is read for auto-restore. The user selects a
  preset explicitly.
- **Rationale:** (a) an empty start is predictable — the user sees the same screen
  every time; (b) auto-restore hides state the user may have forgotten (e.g., a
  stale data file path from weeks ago); (c) it forces a deliberate choice before
  running a calculation.
- **Implementation details:** FR-UI-21 + AGENTS §§16.11/17.2; `_lastSession.json`
  handling is NOT implemented; preset tests include a "startup is empty" test.
- **Impact:** (+) predictable startup; (−) slight friction each launch is accepted.
- **Alternatives considered:** (a) auto-load last session — rejected per above; (b)
  ask "Load last session?" on launch — rejected: extra prompt friction.

## D-076 Preset Dropdown Default State

- **Date:** 2026-09-14
- **Decision:** The Presets dropdown shows `(none)` until the user loads a preset.
- **Rationale:** reflects the true state — no preset is loaded at startup.
- **Implementation details:** dropdown and Manage dialog both show `(none)` as a
  valid state (FR-UI-19/FR-UI-21, AGENTS §17.2).
- **Impact:** (+) honest UI state.
- **Alternatives considered:** pre-select the most recently created preset —
  rejected: implies a state the user didn't choose.

## D-077 Welcome Card Logos Use PNG Sources Instead of SVG

- **Date:** 2026-09-14
- **Decision:** The welcome card shows
  `Assets/uok-logo.png` (1080×1080) and `Assets/ubit-cs-logo.png` (369×293),
  both supplied by the department as PNG; the SVG assets named in
  `M5_UI_SPEC.md` do not exist.
- **Rationale:** only PNG variants were provided; requesting SVG conversion
  would block M5-A for no functional gain at 100 px display size.
- **Implementation details:** logos are embedded via `AvaloniaResource` (csproj
  `Assets\**` glob) and referenced **by URI string in `CourseInfo.cs`**, so a
  swap to higher-resolution SVG needs no XAML or code change. Quality flag:
  `ubit-cs-logo.png` is 369×293 (long edge < 512 px) — acceptable at intended
  display size; reported to owner, did not block.
- **Impact:** (+) no dependency on assets we don't have; (+) single-path swap
  later; (−) slight quality ceiling on the UBIT logo at large sizes.
- **Alternatives considered:** (a) wait for SVG files — rejected: blocks M5;
  (b) vector-render in code — rejected: over-engineering for a static logo.

## D-078 Avalonia App Scaffolded by Hand Rather Than via the dotnet Template

- **Date:** 2026-09-14
- **Decision:** The Avalonia application shell (Program.cs, App.axaml/.cs,
  ViewLocator, ViewModels, Views, Logging/CrashReporter, app.manifest) was
  written directly instead of creating the project through the
  `dotnet new avalonia.mvvm` template.
- **Rationale:** `OpdSimulator.App.csproj` already pinned Avalonia 11.3.3,
  Avalonia.Desktop, Avalonia.Themes.Fluent and CommunityToolkit.Mvvm 8.4.2
  from the scaffold milestone; the template would have duplicated those
  references and required installing `Avalonia.Templates` (BLOCKERS B-005),
  which needs network + a template decision for zero benefit.
- **Implementation details:** csproj switched to `WinExe`, enabled
  `AvaloniaUseCompiledBindingsByDefault`, added `app.manifest`
  (PerMonitorV2, Windows-only element, harmless on Linux), added
  `AvaloniaResource` for `Assets\**`, added ProjectReferences to Core and
  Data. B-005 resolved as "resolved via hand-build".
- **Impact:** (+) no extra tooling/network; (+) every line of the thin shell
  was authored and is viva-defensible; (−) must keep the shell aligned with
  Avalonia conventions manually.
- **Alternatives considered:** (a) install Avalonia.Templates — rejected:
  network + no benefit; (b) defer App work until GVNCI — rejected: UI needs
  a runnable shell for every later sub-block.

## D-079 Avalonia on Linux Requires Native X11/Fontconfig Libraries

- **Date:** 2026-09-14
- **Decision:** The App requires `libx11-6 libice6 libsm6 libfontconfig1`
  on Linux for window creation and font discovery. The owner installed these
  system-wide before M5-A began; the agent does NOT run `sudo apt install`
  (system changes are the owner's responsibility).
- **Rationale:** NuGet cannot ship native X11/client libraries; without them
  Avalonia renders nothing on X11.
- **Implementation details:** added one row to DEV_LAUNCH §1 Prerequisites and
  cross-referenced it from §9 Troubleshooting (single canonical apt command per
  §10.7). The old blank-window row using `-dev` packages was folded into the
  cross-reference, since runtime (not dev) packages satisfy Avalonia.
- **Impact:** (+) demo machine setup is documented; (−) Linux-only; Windows
  bundles these.
- **Alternatives considered:** (a) document only in the README — rejected: the
  dead-state guide is the canonical setup path; (b) keep the `-dev` command —
  rejected: duplicates the same fix, violates §10.7.

## D-080 Reusable Controls: ContentControl-Themes vs UserControl Composites

- **Date:** 2026-09-14
- **Decision:** Split the eight M5-B reusable controls (§16.5) into two
  groups. Chrome-only controls (`CollapsibleSection`, `PinnedFooterBar`) are
  `ContentControl` subclasses rendered by type-keyed `ControlTheme`s in
  `Controls/ControlStyles.axaml`; functional composites (`InfoIcon`,
  `ThemedToast`, `SearchableDropdown`, `ValidatedField`, `DataPreviewTable`,
  `ThemedDialog`) are `UserControl`s whose parts are wired in code-behind with
  generated field references (with `{ReflectionBinding}` for self/ancestor
  bindings inside templates).
- **Rationale:** A custom control's own `Content`, `Header` etc. are first-
  class styled properties only if it derives from `ContentControl`; a
  `UserControl` subclassing approach hides the base `Content` and forces
  re-declaring properties (a compile-time trap seen while drafting the first
  `PinnedFooterBar`). Type-keyed `ControlTheme`s keep the visual to a switch
  statement-free resource, and group-local styles for both chrome controls
  live in `App.axaml` `Application.Styles` (not the dictionary, whose `Style`
  children need keys). Composites go `UserControl` because they want plain
  event wiring and accessibility names per child.
- **Implementation details:** `ControlStyles.axaml` is merged into App.axaml
  resources (with `Theme.axaml`). All visuals reference `DynamicResource`
  from Theme.axaml only — no hex outside it. `DataPreviewTable` uses a
  virtualizing `ListBox` for the body (stock Avalonia 11.3 has no
  `ItemsRepeater` — D-081) and a fixed header row; columns are equal `1*`
  widths plus a trailing Auto badge column, so every row grid aligns without
  shared-size groups. Pure logic (ranking, sort cycle, toast expiry) is
  extracted to `Services/` and covered by `OpdSimulator.App.Tests` (20 tests).
- **Impact:** (+) every view later binds to the same chrome; (+) pure helpers
  are unit tested without an Avalonia session; (−) two idioms to explain in
  the viva (ControlTheme vs composited UserControl).
- **Alternatives considered:** (a) UserControl everywhere — rejected: content
  property clash; (b) always-composited UserControls + `ControlTheme` at
  application level — rejected: adds indirection where a plain composite is
  clearer; (c) ItemsRepeater body — rejected, not in stock Avalonia (D-081).

## D-081 DataPreviewTable Uses Virtualizing ListBox, Not ItemsRepeater

- **Date:** 2026-09-14
- **Decision:** The preview body is a stock `ListBox` (virtualizes via its
  built-in panel) with `SelectionMode` defaulting to single but the selected
  state styled transparent, rows built by a `FuncDataTemplate<DataPreviewRow>`
  where every cell is a read-only `TextBox`.
- **Rationale:** During M5-B the XAML name `Rows` for an `ItemsRepeater`
  produced no generated field and the C# type resolved to nothing — the type
  is not shipped in stock Avalonia 11.3.3 (only references remain in its XML
  docs). Adding the separate `Avalonia.Controls.ItemsRepeater` package is an
  extra dependency and an unfamiliar experimental API; the viva must be
  defended with minimal, known-idiomatic code. `ListBox` virtualizes out of
  the box, gives scrolling for free, and the FR-UI-20 performance target
  (10k rows < 1 s) is measurable directly on it.
- **Implementation details:** read-only `TextBox`es give selectable text and
  native Ctrl+C; invalid rows tint `BrushErrorBackground`/`BrushErrorDark`
  and carry a warning glyph whose tooltip states the specific validator
  reason; header cells are `StackPanel`s with a chevron indicator, sorted
  via the pure `DataPreviewStore.ToggleSort` cycle.
- **Impact:** (+) zero new packages, viva-safe; (+) real virtualization
  instead of a 10k-element `StackPanel` (explicitly an anti-pattern §16.10);
  (−) star-scaled columns (no per-column pixel widths yet).
- **Alternatives considered:** (a) install `Avalonia.Controls.ItemsRepeater`
  — rejected (extra dependency, API unfamiliarity); (b) `ItemsControl` in a
  `ScrollViewer` — rejected: does not virtualize, fails FR-UI-20.

## D-082 In-Program Guide Uses a Hand-Rolled Parser Instead of Markdig

- **Date:** 2026-09-14
- **Decision:** The guide renders `docs/USER_MANUAL.md` (embedded as
  `OpdSimulator.App.Assets.UserManual.md`) through a small purpose-built
  parser (`Services/GuideMarkdown.cs`) rather than the Markdig NuGet package.
- **Rationale:** The manual is a constrained subset of markdown (headings,
  paragraphs, bullet/numbered lists, inline code, inline bold, links). A
  150-line parser covers exactly that subset with zero dependencies; Markdig
  adds a package and (worse) its AST is generic HTML-flavoured markup, so we
  would still have to walk its tree to map to our blocks. For the viva, a
  parser we can explain line-by-line beats a third-party dependency for a
  four-block subset. The original AGENTS §17.1 suggestion of Markdig was a
  recommendation, not a mandate.
- **Implementation details:** `GuideMarkdown.Parse` returns `GuideSection[]`
  (Id = lower-hyphen slug of the title, used for deep links); `GuidePanel`
  renders blocks (Heading/Paragraph/Bullet/Numbered/Code/Separator) with a
  `SimpleStackPanel`, splitting inline runs for **bold** and `` `code` ``;
  search ranks by ranking (title words ⇒ body-word matches).
- **Impact:** (+) no extra package; (+) drift-guard test compares embedded
  copy against `docs/USER_MANUAL.md`; (−) non-markdown manual files render
  with degraded formatting (acceptable — the file is ours).
- **Alternatives:** (a) Markdig — rejected (extra dep, generic AST);
  (b) raw `TextBox` of the whole file — rejected: no sections/search,
  violates FR-UI-18.

## D-083 Preset Schema v1, "arrivalParameter" Field, No Auto-Restore

- **Date:** 2026-09-14
- **Decision:** Presets are JSON files under `<ApplicationData>/OpdSimulator/
  presets/` with `schemaVersion: 1`, a `config` object mirroring the view
  model fields, an optional `dataFile` path, and a `view` object persisting
  only widget visibility + collapsed sections. A new `arrivalParameter`
  field (a double, minutes) carries the manual arrival value when the user
  configures it — the earlier M4-era design (a `manualLambda` in one mode,
  `manualMean` in another) could not round-trip mean-wise mode.
- **Rationale:** FR-UI-19 needs a cross-platform, validated, human-readable
  format; JSON via `System.Text.Json` is dependency-free and diffable.
  `arrivalParameter` is stored in canonical units (minutes) and converted
  per the active `parameterMode` at load time, so a preset round-trips
  identically in both modes. FR-UI-21 forbids auto-restore, so presets are
  strictly opt-in (dropdown default `(none)`; no `_lastSession.json`).
- **Implementation details:** `PresetStore` on `<ApplicationData>` (resolved
  via `Environment.GetFolderPath` — never CWD or the exe directory);
  `PresetNaming.Sanitize` strips `/\:*?"<>|` + control chars; comparisons are
  case-insensitive; unknown JSON fields ignored (forward-compatible);
  missing dataFile on load → preset still loads, inline "reselect data"
  error shown (FR-UI-9/17).
- **Impact:** (+) testable round-trip; (+) same store works on Linux/Windows;
  (−) schema v1 written before all M5 fields are final — v2 can add fields
  without breaking v1 (unknown fields ignored).
- **Alternatives considered:** (a) store next to exe — rejected (Program
  Files read-only on Windows); (b) CWD — rejected (launch-location
  dependent); (c) re-use `manualLambda` — rejected (mean-wise round-trip
  broken).

## D-084 Chart Resource Colours via Application.Resources Fallback Factory

- **Date:** 2026-09-14
- **Decision:** `ChartsPanelViewModel` never hardcodes hex colours; a static
  `ForResources()` factory reads `ColorBrandGreen`/`ColorAccentInfo` from
  `Application.Current?.Resources.TryGetResource(...)`, falling back to the
  same literal values baked only in `Theme.axaml` (D-084 fallback exists for
  headless/test sessions where no Avalonia application is running).
- **Rationale:** AGENTS §16.3 demands a single colour source. `TryFindResource`
  (the classic Avalonia extension) was observed in this codebase to fail on
  `Application.Current` during tests, so the resolver uses the framework API
  directly and falls back deterministically so unit tests (no app session)
  still construct charts.
- **Implementation details:** fallback `SKColor` literals live in the
  factory only and duplicate the Theme values; **if Theme.axaml changes
  either colour, this fallback must be updated too** (guarded by a comment
  in both files).
- **Impact:** (+) charts work in headless tests; (−) duplicated literal as a
  drift risk, mitigated by an explicit comment pair rather than a coupling.
- **Alternatives considered:** (a) hardcode in VM — rejected (§16.3);
  (b) require an Avalonia app in tests — rejected (chart VM tests are pure
  data tests).

## D-085 Computed ViewModel Booleans Instead of Value Converters

- **Date:** 2026-09-14
- **Decision:** View-state predicates (`ResultsViewModel.ShowResults`,
  `HasError`; `ChartViewModel.ShowEmpty`; `ChartsPanelViewModel.ShowEmpty`)
  are computed properties raised via `partial void On...Changed` hooks from
  their source observable properties, not `IValueConverter`s.
- **Rationale:** No `ObjectConverters.IsNotNull`/`BoolConverters.Not`
  converters exist in this codebase (hand-built shell, D-078), and adding
  converter classes for two booleans duplicates logic in two files. A
  computed property is one line, testable, and XAML stays
  `IsVisible="{Binding ShowResults}"`.
- **Impact:** (+) no converter infrastructure; (+) logic lives beside its
  source in the VM; (−) compiled bindings must still reference the computed
  member (compiler enforces this — catching typos).
- **Alternatives considered:** (a) add converter classes — rejected (extra
  files for trivial negation); (b) bind `IsVisible` with a data-trigger
  Style — rejected (Avalonia style triggers over a dynamic container are
  fiddly and hard to eyeball; a VM predicate is simpler).

## D-086 GUI Rebuild Mandate — View Layer Disposed, Rebuilt on feat/gui-rebuild

- **Date:** 2026-09-15
- **Decision:** The M5 view layer (`src/OpdSimulator.App` Views/Controls/
  ViewModels/Services/Logging/Models/ViewLocator/app.manifest) is deleted on
  `feat/gui-rebuild` and rebuilt phase-by-phase to the owner-approved layout.
  M6 chart/token files remain on `feat/milestone-6-charts-and-token`;
  Core/Data/Cli and their tests are untouched.
- **Rationale:** M5_FAILURES.md documents 2 crash root causes (Preview NRE;
  p_exit=1 boundary), FR-UI rows marked [x] without in-app verification, and
  27 owner-reported defects. Owner ruled patching insufficient.
- **Impact:** (+) clean slate under the §18 "verified in the running app"
  definition of [x]; (0) M6 restores chart infra later; (−) M5 tests that
  referenced old shapes deleted (rebuilt per phase).
- **Alternatives considered:** (a) patch M5 iteratively — rejected by owner.

## D-087 Phase 1 Token Contract — Theme.axaml + Motion.axaml

- **Date:** 2026-09-15
- **Decision:** `Theme.axaml` owns every non-animation visual token: palette +
  brushes, exactly 3 font families (Default/Heading/Mono), font sizes 18/14/12
  (Title/Body/Caption), spacing 4/8/12/16/24 (SpaceXxs..SpaceL + Thickness
  twins), radii 4/8/12 (CornerRadiusS/M/L), 2 shadows (ShadowCard,
  ShadowOverlay), focus ring (BrushFocusRing + Thickness 2 + offset 1).
  `Motion.axaml` owns the 4 durations 150/200/250/600 ms
  (Fast/Medium/Normal/Slow) plus MotionDurationReduced (0 ms) for
  reduced-motion collapse (G8). Hex values appear in exactly this one file
  (AGENTS §16.3).
- **Rationale:** An owner-specified layout spec drives the values; separating
  motion from visuals lets a single Motion.axaml host the reduced-motion
  behaviour later (Phase 2 controls consume these tokens).
- **Impact:** (+) single restyle point; (+) token values asserted by 6
  headless smoke tests; (−) moving more tokens later = small churn.
- **Alternatives considered:** (a) keep M5's richer scale (11px..24px) —
  rejected, rebuild spec fixed 18/14/12.

## D-088 Phase 1 Kept Proven M5 Infra — Serilog 3 Sinks + CrashReporter

- **Date:** 2026-09-15
- **Decision:** Program.cs's §12.1 pipeline (console + rolling app log,
  7-day retention + separate errors-only file) and the §12.3 CrashReporter
  (AppDomain/TaskScheduler/Dispatcher → crash-YYYYMMDD.log + dialog) survive
  the rebuild. CrashReporter moves from `Logging/` to `Services/` per the new
  layout; namespace becomes `OpdSimulator.App.Services`.
- **Rationale:** The audit (M5_FAILURES §5-F-20) faulted exceptions reaching
  the process, not the handlers themselves; the plumbing was already §12
  conformant. Rewriting it would be churn with no fix.
- **Impact:** (+) less code to re-verify; (−) namespace move touched
  App.axaml.cs.
- **Alternatives considered:** (a) rewrite handlers — rejected (no defect);
  (b) keep `Logging/` namespace — rejected by the rebuild layout.

## D-089 Phase 1 Screenshot Method — Headless Frame Capture (Wayland Constraint)

- **Date:** 2026-09-15
- **Decision:** §18 screenshots are produced by rendering the real window
  through Avalonia.Headless (`.UseSkia()` + `UseHeadlessDrawing=false`) into
  `logs/screenshots/<name>.png`. Reason: this host session is Wayland-only,
  and ImageMagick `import` against XWayland root returned "Resource temporarily
  unavailable"; xdotool cannot enumerate Wayland windows, so no real-display
  X capture is possible here. The real maximized app IS launched and kept alive
  (>10 s, 0 crash-log entries) per the gate; the pixel evidence is the
  headless render of the identical XAML + theme.
- **Impact:** (−) screenshots lack window chrome/OS decorations; disclosed —
  owner eyeballs `phase-1-window.png` before Phase 2. (+) deterministic,
  theme-faithful renders on any machine.
- **Alternatives considered:** (a) gnome-screenshot/scrot/grim — none installed;
  (b) XWayland window capture — blocked by the compositor.

## D-090 DataPreviewTable Virtualisation — ListBox Over ItemsRepeater

- **Date:** 2026-09-15
- **Decision:** NFR-10's virtualised preview table is a virtualising `ListBox`
  (`VirtualizingStackPanel` ItemsPanel, `ScrollViewer.VerticalScrollBarVisibility="Auto"`,
  `MaxHeight`-capped, non-virtualising `ItemsRepeater` explicitly rejected) with
  file-driven header `Button`s built in code and a code-behind `ApplySort`
  (asc → desc → original, ordinal-ignore-case via `CellOf`).
- **Rationale:** `ItemsRepeater` is a separate NuGet (`Avalonia.Controls.ItemsRepeater`)
  NOT in Avalonia core; the only 11.x version is **11.1.5** and it ships
  `StackLayout`/`UniformGridLayout`/`WrapLayout` only — **no `VirtualizingStackLayout`
  (12.x+)** — so it cannot meet the NFR-10 performance contract (10k rows < 1 s,
  scroll never blocks > 100 ms). `ListBox` provides built-in container recycling
  today. Doesn't help D-081's component-count goal but meets the hard NFR.
- **Impact:** (+) NFR-10 achievable on 11.3.3 with zero extra packages; (+) sort + *▲/▼*
  indicator + invalid-row banner (`LoadErrorSummary`) verified by headless tests. (−)
  header row is not pixel-scrolled with the body (declaration-order column alignment
  preserved; scrolls below the header) — documented as acceptable for a preview-only
  surface.
- **Alternatives considered:** (a) keep `Avalonia.Controls.ItemsRepeater` 11.1.5 —
  non-virtualising, re-checked against nuget flat-container metadata; (b) drop the
  header into the ListBox template — defeats the fixed-header goal; (c) upgrade to
  Avalonia 12 — out of scope (M5 pinned 11.3.3, D-086).

## D-091 Template Wiring Pattern — `OnApplyTemplate` + `INameScope.Find`

- **Date:** 2026-09-15
- **Decision:** Any control that needs a named part inside its `ControlTemplate`
  resolves it via `protected override void OnApplyTemplate(TemplateAppliedEventArgs e)`
  + `e.NameScope.Find("PART_…") as T` into a private field (used by CollapsibleSection,
  DataPreviewTable, PinnedFooterBar). No WPF-style `GetTemplateChild`, no template
  `Loaded`/`TemplateApplied` event wiring.
- **Rationale:** verified against the 11.3.3 XML docs: `TemplatedControl.OnApplyTemplate`
  takes `TemplateAppliedEventArgs` whose `NameScope` is an `INameScope`;
  `NameScopeExtensions.Find<T>` exists. XAML-name generator fields are NOT emitted
  for elements inside a `ControlTemplate` (the CS0103/CS0102 confusion in early Phase 2),
  so named parts must be located at runtime.
- **Impact:** (+) one canonical, framework-idiomatic wiring path for all template-based
  controls; (+) parts are null-safe (only wired when the template supplies them). (−)
  devs must remember to null-guard before use and to re-fetch on template re-apply.
- **Alternatives considered:** (a) `Loaded` handler + `GetTemplateChild` — nonexistent
  API, rejected; (b) `TemplateApplied` routed event — works, but scatters wiring across
  handlers.

## D-092 Compiled-Binding `$parent` Rule, ContentControl Templates, and Test-Input API on 11.3

- **Date:** 2026-09-15
- **Decision:** Three 11.3-compatible conventions the whole App follows:
  1. `$parent[<ConcreteControl>]` (e.g. `$parent[controls:ValidatedField]`, never
     `$parent[UserControl]`) — compiled bindings resolve the concrete named base the
     declaring type expects, whereas `$parent[UserControl]` resolves the *framework's*
     base UserControl and binds nothing.
  2. Composite controls that host caller content (PinnedFooterBar) are
     `ContentControl` + `ControlTemplate`; `TemplateBinding` targets all DP bindings
     inside the template (no `$parent` needed there). A plain UserControl whose inner
     `ContentPresenter` re-binds `$parent.Content` is **self-recursive** — it crashed
     under Measure ("Border already has a visual parent ContentPresenter"); the tests
     caught it, and rule 2 kills the class of bug.
  3. Headless tests use real input where the pipeline matters: buttons that execute
     `ICommand` (PinnedFooterBar primary) need a real `window.MouseDown/MouseUp` — a
     manually `RaiseEvent`d routed Click bypasses Button's command pipeline; dialogs are
     driven with `KeyPressQwerty(PhysicalKey.Escape, …)` (the bare `KeyPress(Key,…)`
     overload is CS0618-obsolete on 11.3).
- **Rationale:** each sub-decision is a correction to an assumption that failed
  against the 11.3.3 implementation (verified by build errors + headless test output).
- **Impact:** (+) App-wide rules that prevent the recurring failure trios; (+) tests now
  exercise real input paths. (−) caller content in footer arrows must go through
  `Content` (the intended slot).
- **Alternatives considered:** templating every composite as a UserControl with slotted
  panels — rejected for recursion/ordering hazards.

## D-093 ErrorBanner Visibility — Self-Hidden Control Is a Dead Control

- **Date:** 2026-09-15
- **Decision:** `ErrorBanner` flips BOTH the root `Border` and its own `IsVisible` from
  `UpdateVisibility()`; the XAML chrome keeps `IsVisible="False"` only as a transient
  default. Previously the code toggled only `Root.IsVisible`, so the UserControl instance
  carried `IsVisible=false` from the constructor forever (§16.4: a hidden error surface
  is worse than none).
- **Rationale:** the FR-UI-9 headless check (`Message set → visible`, `dismiss → hidden`)
  failed at assert time — it encoded the product intent (an ErrorBanner must actually
  appear) and exposed the dead-control bug before any screen could.
- **Impact:** (+) errors are definitely visible; (+) automation name now reflects
  `"Error: ⟨message⟩"` / `"No error"` for screen readers. (−) none identified.
- **Alternatives considered:** collapsing via DataTriggers — indirect, harder to test;
  keep binding-only — the bug we just fixed.

## D-094 MainWindow Shell — Four-Tab TabControl + 380 px Config / Fill Results

- **Date:** 2026-09-16
- **Decision:** `MainWindow` is a header bar + top `TabControl` with exactly four
  tabs in order — **Simulation | Input Analysis | Token Generator | Help**. The
  Simulation tab is a `380,6,*` grid (380 px config column, 6 px `GridSplitter`,
  fill results column), mirroring the M5 design's `400,6,*` split. All four tabs
  use the new reusable `Controls/PlaceholderContent` (Title + Hint) until the real
  panels land (ConfigPanel P4, ResultsPanel P5, Help P6).
- **Rationale:** the phase contract names the tabs, the sizes and the min window
  (1100×700) explicitly; one reusable placeholder avoids four copies of the same
  centered-empty-state layout (§16.5). Placeholders are non-focusable so the
  keyboard contract is "tab headers are the first focusable element", matching
  the "tab-first focus cycle" requirement.
- **Impact:** (+) shell is evaluable standalone; (+) both screenshots
  (`phase-3-shell.png`, `controls-demo.png`) stay reproducible because the demo is
  captured from its own host window rather than MainWindow. (−) ConfigPanel and
  ResultsPanel are not yet wired — placeholders will be swapped in P4/P5.
- **Alternatives considered:** stacking panels in one page without tabs — rejected,
  the PRD/AGENTS prescribe tabs; hosting ControlsDemo inside the shell — rejected,
  it would leak a dev surface into the product shell.

## D-095 Avalonia Realisation Note — Tab Content Lives in the TabControl ContentPresenter

- **Date:** 2026-09-16
- **Decision:** When testing TabControl-backed layouts headlessly, locate the tab's
  root grid by walking **visual descendants of the window** and filtering for the
  specific column count/units — NOT descendants of the `TabItem`. The tab content
  element is hosted in the TabControl's selected-item content presenter and is not
  a descendant of the `TabItem` node itself.
- **Rationale:** discovered when `SimulationTab_LaysOut380pxConfigAndFillResults`
  threw "Sequence contains no matching element" while searching inside the TabItem.
  The assertion intent stayed the same (380 px pixel column + star results column);
  only the traversal root changed.
- **Impact:** (+) a reusable test recipe for any future tab-scoped assertions;
  (+) prevents a whole class of "content doesn't exist inside the TabItem" cargo
  culting. (−) none.
- **Alternatives considered:** asserting only counts/sizes on the window without
  narrowing — weaker (masks wrong-config regressions).

## D-096 ConfigPanel Layout — One ScrollViewer + PinnedFooterBar

- **Date:** 2026-09-16
- **Decision:** The Phase-4 config panel is a single `ScrollViewer`
  (`VerticalScrollBarVisibility="Auto"`) hosting six `CollapsibleSection`
  groups (1 · Data, 2 · Model, 3 · Parameters, 4 · Stages, 5 · Horizon,
  6 · Advanced), with the `PinnedFooterBar` placed **outside** the
  ScrollViewer in a second grid row — so Start Calculation / Clear All
  never scroll away with the configuration (AGENTS §16.2 "Pinned primary
  action").
- **Rationale:** the config column can outgrow the 760 px window (stage rows
  grow 1→5); a pinned footer keeps the run action reachable at every scroll
  position without a sticky-position hack. Six sections, not one tall form,
  so related fields collapse behind chevrons when a user is focused on a
  single concern.
- **Impact:** (+) primary action always visible; (+) grouping maps 1:1 to the
  specification's six sections. (−) the footer consumes vertical space even
  when collapsed sections minimise the form (acceptable — it is the
  contract's primary action).
- **Alternatives considered:** footer inside the ScrollViewer — scrolls out of
  view (rejected); sticky header/footer via a custom layout — reinvents what
  a two-row grid provides; a single ungrouped form — no collapse affordance.

## D-097 p_exit Hidden for 1-Stage Configurations

- **Date:** 2026-09-16
- **Decision:** The `p_exit override` field is only rendered when the stage
  count is 2 or more (`PExitVisible => StageCount >= 2`). At 1 stage no
  early-exit route exists after screening, so the field (and its validation)
  is hidden entirely rather than disabled-showing-an-error.
- **Rationale:** an exit-after-screening route requires a downstream stage to
  exit from; a hidden field avoids confusing an "orphan" parameter and
  matches the PRD's 3-stage framing where p_exit routes Screening → Doctor.
  Hiding (not disabling) also keeps the p_exit state out of the Start gate:
  a stale 1-stage value cannot silently block a run.
- **Impact:** (+) the panel self-explains for 1-stage experiments; (+) no
  dead "why is this disabled" tooltips needed. (−) resizing 2+ → 1 hides the
  field but preserves its entered value (restored on resize back) — intended.
- **Alternatives considered:** disable + reason tooltip — more noise in the
  exact axis-case the field is meaningless; always show — violates the spec
  ("VISIBLE ONLY WHEN 2+ STAGES CONFIGURED").

## D-098 p_exit Boundary [0, 1) Matches the Core Contract

- **Date:** 2026-09-16
- **Decision:** The p_exit field accepts only values in **[0, 1)**: empty is
  valid (fitted value is used later), a parse failure or a negative value
  yields the inline error *"Enter a number between 0 and 1 (exclusive)."*,
  and `1 ≤ v` yields *"Exit probability must be less than 1. You entered
  ⟨v⟩."* — matching the Core engine's stability contract exactly. A p_exit
  of exactly 1 is an inline error **and** blocks `Start Calculation`
  (`StartCalculationCommand.CanExecute == false`).
- **Rationale:** p_exit = 1 means *every* patient exits at Screening, which
  is the degenerate "no doctor flow" case the core refuses (see p_exit
  estimation in CONTEXT §5.4). The GUI must not let a run be configured that
  the engine itself would reject — encode the boundary at the input, not at
  the engine worker.
- **Impact:** (+) the refusal reason is inline (FR-UI-9/FR-UI-17) instead of
  a late worker error; (+) the boundary is single-sourced in one guard so a
  future Core change is a one-line edit. (−) the field cannot express "every
  patient exits" — this is a model decision, not a UI restriction.
- **Alternatives considered:** allow `p_exit == 1` and let the run refuse —
  worse UX (start fails after the user believes they configured a valid
  model); allow `p_exit > 1` — clearly invalid analytically.

## D-099 Stage Row Is a Dedicated View-Model Class (Not a Tuple)

- **Date:** 2026-09-16
- **Decision:** A simulated stage row is represented by a dedicated
  `StageRow` view-model class (declared alongside `ConfigPanelViewModel` in
  `ConfigPanelViewModel.cs`), owning its `StageName` string plus two
  validated `ConfigFieldViewModel`s (`Servers`, `ServiceRate`) — not a C#
  tuple or an anonymous record.
- **Rationale:** each row needs (a) a validated string field with inline
  error state, (b) per-row blur validation rules, and (c) an observable
  display name — exactly what a class exposes. Tuples cannot carry
  `INotifyPropertyChanged` state cleanly and would force the ItemsControl
  DataTemplate to reach through indexer syntax. A class also gives the
  pattern a name for the viva: "each stage row is a mini view-model".
- **Impact:** (+) blur validation has a natural home (`ValidateServers`,
  `ValidateServiceRate`); (+) `HasErrors => Servers.HasError ||
  ServiceRate.HasError` feeds the Start gate; (−) slightly more files… none
  — the class lives in the same file. No downside identified beyond
  boilerplate.
- **Alternatives considered:** `(string Name, string Servers, string Rate)`
  tuples — no change notifications/validation; a `record` — immutable,
  wrong for two-way input fields; three parallel arrays in the panel VM —
  loses the row encapsulation.

## D-100 Stage Service-Rate Blank = Use the Fitted Value (Start enabled by default)

- **Date:** 2026-09-16
- **Decision:** A stage's *Service rate μ (per server)* field treats an
  **empty value as valid** (the run will fall back to the fitted value in
  Phase 5), mirroring the Section-3 manual λ/μ overrides. A non-empty value
  must parse as a positive double or the field errors inline. This keeps the
  factory-default config (3 empty stage rates) fully **Start-enabled**.
- **Rationale:** the whole app premise is "fit parameters from the uploaded
  data" (Milestone 2); per-stage rates are overrides of the fitted
  per-stage μ, exactly like manual λ. Forcing a number by default would also
  make the very first launch red-flag three required fields, contradicting
  FR-UI-21's clean-start principle and the spec's intent that Start is
  blocked only by genuinely invalid input (p_exit out of range, bad numbers).
- **Impact:** (+) fresh window is runnable; (+) blank rate renders "—" in
  the ρ summary rather than a dead state. (−) a blank rate is silently
  "unset" — the ρ preview and Phase 5 will make the fitted substitution
  visible. Tagged `[UNVERIFIED]` in CONTEXT.md — needs owner sign-off
  against the PRD wording "double > 0".
- **Alternatives considered:** require a number per row (empty = error) —
  blocks Start out of the box and needs an invented default rate; default
  each row to "0.5"/"1.0" — manufactures a made-up clinical rate the owner
  never specified.

## D-101 CollapsibleSection Header Redesign — Brand Bar, 12/10 Padding, Right-Anchored Help Icon

- **Date:** 2026-09-16
- **Decision:** The `CollapsibleSection` header is a **brand-green bar**
  (`BrushBrandGreen`) with the title in `BrushTextOnBrand` (white). The bar
  uses the new theme thickness resource **`ThicknessSectionHeader = "12,10"`**
  (left/right 12 px, top/bottom 10 px; 4b.2). The header layout is a
  `Grid ColumnDefinitions="Auto,*,Auto,Auto"`: column 0 = the collapse
  ToggleButton (chevron + title, spanning the Auto and `*` columns so a click
  anywhere left of the toggle/icon still collapses), column 2 = the
  optional-section toggle (hidden unless set), column 3 = the InfoIcon pinned
  to the **extreme right** (4b.3). The chevron stroke also becomes white.
- **Rationale:** readability on the coloured bar (dark text on brand blue
  failed AGENTS §16.4 contrast), and a taller touch/click target. Moving the
  InfoIcon outside the ToggleButton also stops a tooltip hover from toggling
  the section, and gives the icon a stable far-right anchor regardless of
  title length. The existing header ContentPresenter (col 2) was never bound
  to anything and is removed.
- **Impact:** (+) consistent branding and contrast across all six sections;
  (+) icon position predictable. (−) slightly taller headers reduce the
  visible config area; the collapse ToggleButton no longer covers the
  toggle/icon area — collapse is via chevron + title only.
- **Alternatives considered:** keep the light header (fails the "brand bar"
  requirement); shrink padding to keep compactness (worse touch target).

## D-102 Optional-Section Enable Toggle Pattern (Parameters / Advanced)

- **Date:** 2026-09-16
- **Decision:** Sections whose **entire contents are optional** (Phase 4b:
  "3 · Parameters" = manual λ/μ/p_exit overrides; "6 · Advanced" = random
  seed/trace level) get a `ToggleSwitch` in the header, right-aligned before
  the InfoIcon. `CollapsibleSection` exposes `IsOptional` (hides the toggle
  when false) and two-way `IsEnabledToggle`. The toggle **defaults to OFF**;
  while OFF the section content presenter is `IsEnabled=false` and dimmed to
  `Opacity 0.5`, and every descendant field receives an injected FR-UI-7
  tooltip "Enable '<SectionName>' above to edit this field." (only where no
  hand-authored tooltip exists). The state is persisted in the **view model**
  (`ParametersIsOptionalEnabled`, `AdvancedIsOptionalEnabled`) so Clear All
  resets both to OFF.
- **Behaviour semantics:** when Parameters is OFF, the run sees **no manual
  overrides** (`ParametersSupplied == false`) and the ρ preview reads "—"
  (λ unknown); when Advanced is OFF the effective seed is **42** and trace
  level **State** (`EffectiveSeed` / `EffectiveTraceLevel`). The Start
  **blocking** equation is deliberately left unchanged from Phase 4 — an
  error in any field, optional section on or off, still blocks Start, because
  the 213-test baseline asserts `p_exit = 1` blocks with Parameters at
  factory ground (error-state blocking is orthogonal to run-value semantics).
- **Rationale:** a first-time user faces two sections of scary blanks they
  must never fill (λ/μ/p_exit override the fitted values; seed/trace are
  power-user knobs). A visible OFF switch explains that these fields are
  optional, dims them so they do not read as "unfilled required fields", and
  still lets the run proceed with fitted defaults. Keeping the blocking
  equation intact preserves the Phase-4 gate guarantee that Start never runs
  with a visibly red field.
- **Impact:** (+) honest optionality, cleaner launch state, keyboard-reachable
  toggle (Tab order col 0 → toggle → InfoIcon); (+) tooltip satisfies FR-UI-7
  for disabled fields. (−) two more interactions before manually overriding
  parameters; tooltip injection walks the body subtree on toggle (cheap for
  this panel's size).
- **Alternatives considered:** grey-out placeholders instead of a switch
  (unexplained, and a disabled field must *say why*); a global "advanced
  mode" checkbox (coarse — hides p_exit as well); making the sections
  always-editable and only visually muted (accidental input into clearly
  optional fields).

### D-103 — Optional section OFF means its fields do not participate in Start gating — 2026-09-16
- **Decision:** An optional section (Parameters / Advanced) whose enable
  toggle is OFF contributes **nothing** to the Start button computation:
  its fields' inline errors are cleared and the fields are skipped entirely
  when deriving `IsStartEnabled`. Turning the section back ON re-evaluates
  Start but does not re-flag any field — each field re-validates on its own
  next blur (view-model `Validate*` call).
- **Rationale:** "OFF = not supplied" was already the effective-value rule
  (D-101); it is inconsistent to then let an OFF section's stale text block
  Start. Owner review required this: the Phase-4b deviation note (keeping the
  blocking equation unconditional to preserve the p_exit=1 baseline test) is
  **superseded** by this decision.
- **Implementation details:** `ConfigPanelViewModel.OnParametersIsOptional
  EnabledChanged` / `OnAdvancedIsOptionalEnabledChanged` call `ClearError()`
  on the section's fields when the value transitions to `false`
  (CommunityToolkit setters suppress the callback when the value is
  unchanged, so ground-false is a no-op). `RecomputeBlockingState()` gates
  `ManualLambda`/`ManualMuPerStage`/`PExit` behind `ParametersIsOptional
  Enabled` and `Seed` behind `AdvancedIsOptionalEnabled`. The Phase-4 test
  `PExit_ValueOne_SetsInlineError_AndBlocksStart` now enables the Parameters
  toggle first so its assertion still tests blocking. Three new tests cover
  clear-on-OFF, skip-in-gating, and revalidate-on-next-blur.
- **Impact:** (+) Start is disabled only by fields the user is actually
  using; (+) toggling OFF visually and semantically removes a section's
  values. (−) a user who types a bad p_exit while the section is OFF sees it
  "disappear" when they toggle OFF — intended, and surfaced by the switch
  label.
- **Alternatives considered:** keeping the original unconditional equation
  (owner rejected — contradicts "OFF"); pre-flagging on re-enable (spec
  explicitly rejected — fields must not be marked before their next blur).
- **Note (build, not a behaviour decision):** the temporary cascade of
  `AVLN2000/AVLN2200/AVLN2207` compile errors came from the custom
  `HeaderToggleSwitch` theme — `PART_MovingKnobs` must be a `Panel` subtype
  (ToggleSwitch's knob-animation contract) and inline part Styles inside a
  `ControlTheme` need `x:SetterTargetType="Border|Panel"` so compiled XAML
  knows each part's CLR type. A failed partial compile also left a stale
  duplicated `AvaloniaResources` manifest (`/Assets/ControlStyles.axaml`
  twice), which crashed `StandardAssetLoader` in the headless tests; a clean
  rebuild after the fix resolved it. No csproj change required (the
  tentative `Exclude="Assets\**\*.axaml"` was reverted).

### D-104 — Phase 5 coordinator re-implements the M5 data/run seam inside the App — 2026-09-16
- **Decision:** The rebuilt `feat/gui-rebuild` run flow re-introduces the M5
  App-layer seam — `Models/{DataBindingResult,FitReport,SimulationParameters}`,
  `Services/{DataAnalyzer,CollectionTraceSink,FitsService,WidgetPreferences,
  SimulationCoordinator}` — because the Phase-1 rebuild intentionally deleted
  the M5 view layer wholesale. The coordinator is **re-written**, not copied:
  the M5 copy built `NetworkTopology` *outside* the `try` block, so a fitted
  `p_exit = 1.0` surfaced as an unhandled `ArgumentOutOfRangeException` instead
  of a clean refusal (owner gotchas G3/G4). The rebuild builds the topology
  **inside** the `try`: `UnstableSystemException` → refused outcome carrying
  the **exact Core message** (no prefix rewrite); `ArgumentOutOfRangeException`
  for the `exitProbability` parameter → refused outcome; fitted `p_exit ≥ 1.0`
  is detected before the topology is built and refused with the user-meaningful
  "every row in the loaded data exits after Screening…" message (5-F).
- **Rationale:** `Core`, `Data`, and `Cli` are frozen (GUI-rebuild mandate);
  the fitting (λ = 1/mean inter-arrival, μ per stage, p_exit from
  `departure_stage`) and refusal semantics already exist and are tested in the
  Data/Core layers — duplicating them in the App contradicts "one canonical
  location" (D-077 heritage) and forces a second, untested implementation.
- **Implementation details:** `DataAnalyzer` (from M5) is the GUI twin of the
  CLI `simulate-data` loading stage; `CollectionTraceSink` caps at 50,000
  rendered lines so long runs cannot grow the trace unboundedly. Manual λ / μ /
  p_exit overrides take precedence, then fitted, then default
  `p_exit = 0.4` (M5 `DefaultExitProbability`). Sizes/G12: the refused-run
  banner uses a content-sized strip (32 px minimum, 96 px cap) so a refusal
  never claims the full results panel.
- **Impact:** (+) One tested path for fitted values and one for refuse; (+)
  exact Core wording preserved for the ρ ≥ 1 refusal (viva evidence); (−) the
  App now carries Data-layer references (already transitively true).
- **Alternatives considered:** duplicating fitting inside the App (rejected —
  untested copy, violates canonical-location); letting the exitProbability
  exception reach the UI (rejected — owner G4).

### D-105 — "Diagnostic trace" run mode for the event trace — 2026-09-16
- **Decision:** The GUI Horizon section becomes a three-valued run mode:
  **ClinicDay** (one operating session, default) | **MultiDay** (N consecutive
  operating days) | **DiagnosticTrace** (a minutes-horizon run with the full
  event trace). Diagnosed during Phase-5 recon: the frozen Core `Engine` only
  emits `ITraceSink` events on the plain horizon overload; the calendar
  overload hardcodes `traceSink: null`. The rebuilt Phase-4 config had **no**
  minutes horizon, so the trace viewer and TraceLevel dropdown could never
  populate. Owner decision: expose the trace as a **diagnostic** mode, not a
  co-equal clinic mode. Deliberately **not** named `HorizonMode.Minutes` — the
  M5 semantic was a general minutes run; here the mode exists solely to walk
  DES correctness on a bounded run.
- **Rationale:** the viva needs a step-by-step trace (M4/M5 requirement), but a
  clinic-day run spans dozens of days and tens of thousands of events — an
  impractical hand-walk target. A bounded minutes-horizon run is the natural
  trace surface. The frozen-Core rule is untouched: both `Engine.Run`
  overloads already exist.
- **Implementation details:** `RunMode { ClinicDay, MultiDay, DiagnosticTrace }`
  on `ConfigPanelViewModel`; `IsSingleDay`/`IsMultiDay` become derived views
  (existing bindings and Phase-4 tests intact). DiagnosticTrace reveals the
  `Horizon (minutes)` `ValidatedField` (integer ≥ 1, default 10000) and the
  Trace level dropdown and hides Days / Start day / Daily patient cap; the other
  modes hide Horizon and Trace level entirely (hidden, not merely disabled).
  Start gating follows 4-c.1: only the fields visible in the current mode
  participate, and toggling a field out of view clears its stale error. The
  coordinator dispatches DiagnosticTrace → `Engine.Run(topology, seed,
  horizonMinutes, sink)`; ClinicDay / MultiDay → `Engine.Run(topology,
  ClinicCalendar(startDay), generatorDays, seed, dailyCap)` with no sink.
- **Impact:** (+) trace viewer + TraceLevel dropdown become functional; (+)
  day-model default and semantics untouched; (−) one extra config field and
  mode radio, slightly larger config panel.
- **Alternatives considered:** keeping the trace widget as a "no trace for
  calendar runs" note (owner rejected — trace feature visibly dead); dropping
  the trace widget from Phase 5 (owner rejected — it is a Phase-5 deliverable).
- **Viva note (owner-supplied, lands in VIVA_ANSWERS.md):** see §13 wrap-up for
  the exact framings.

### D-106 — Manual-μ source resolution and seed-gating fix (Phase 5, 5-G) — 2026-09-16
- **Decision:** Manual service rates come from **two sources**: each stage row's
  `ServiceRate` field is authoritative; the Parameters list `ManualMuPerStage`
  fills in the blanks in stage order, both after mode conversion (Mean-wise
  divides 1 by the value). Raw `Seed.Value` **never gates Start** — the Advanced
  seed is optional and `EffectiveSeed` falls back to the default `42` when
  Parameters are OFF.
- **Rationale:** adding a second manual-μ path beside the per-stage rows was a
  Phase-5 decision inherited from the M5 seam; two inputs feeding one rate is
  confusing, so the per-stage row wins and the list only backfills blanks (a
  Phase-5 polish item already captured in TODO §5-A1). The seed-gating bug
  surfaced when Phase-5 tests failed: `TryBuildRunParameters` refused to start
  unless `Seed.Value` parsed, but the Advanced section is optional and OFF by
  default, so the whole factory-default config was un-startable — a flat
  contradiction of factory-defaults-Start-enabled (D-100).
- **Implementation details:** `SimulationParameters.ManualServiceRates` holds
  the resolved rates; `ConfigPanelViewModel.TryBuildRunParameters` merges
  `ManualMuPerStage` into blank rows and gates only on the parameters actually
  visible in the active RunMode (D-105). Unstable ρ ≥ 1 still surfaces the
  exact `UnstableSystemException` message (G3/G4).
- **Impact:** (+) factory-default config Start-enabled; (+) single resolved
  rate per stage; (−) two input paths still visible to the user until the
  polish phase consolidates them.
- **Alternatives considered:** making the Advanced seed mandatory (rejected —
  breaks D-100 and the optional-section semantics decided in 4-c.1); dropping
  the ManualMuPerStage list (deferred — removal belongs to the consolidation
  polish task, not 5-G).

### D-107 — Wayland `AppMenu.Registrar` DBus quirk is ignored, not reported as a crash (5c.2) — 2026-09-16

- **Decision:** The `TaskScheduler.UnobservedTaskException` handler ignores the
  unobserved `org.freedesktop.DBus.Error.ServiceUnknown: The name
  com.canonical.AppMenu.Registrar was not provided by any .service files`
  error, but **only** that error. `CrashReporter.IsIgnorableWaylandQuirk`
  walks the inner-exception chain and matches BOTH the `com.canonical.AppMenu.Registrar`
  marker AND `ServiceUnknown`/`org.freedesktop.DBus.Error.ServiceUnknown`.
  The matching quirk is `SetObserved()` + Information-logged; everything else
  still routes to `CrashReporter.Report` unchanged.
- **Rationale:** The marker query is a cosmetic probing of the global app-menu
  DBus name, and on Wayland this box there is no registrar; the CLR raises it
  as an UNOBSERVED task exception even though the query needs no result.
  Crashing is wrong (ordering a quote), but swallowing arbitrary exceptions is
  worse — hence the strict two-condition match. The real 2026-09-16 02:49
  crash log (`logs/crash-20260916.log`) shows the inner type is
  `Tmds.DBus.Protocol.DBusException` (class name "DBusException"), which is
  why the filter matches the SERVICE-UNKNOWN TEXT, not the CLR type name
  (that class name varies across Tmds.DBus versions).
- **Implementation:** `Services/CrashReporter.cs::IsIgnorableWaylandQuirk`
  (internal, visible to tests via the new `InternalsVisibleTo
  Include="OpdSimulator.App.Tests"` in the App csproj — the repo's first
  InternalsVisibleTo, needed so the App's own log/banner machinery is
  unit-testable); wired in `App.axaml.cs` before `CrashReporter.Report`.
  Test: `Phase5cFixesTests.CrashReporter_IgnoresAppMenuRegistrarDBusError`.
- **Impact:** (+) 0 crash dialogs for a benign Wayland interaction; (+) real
  crashes still surface with the full report. (−) none observed.
- **Alternatives considered:** matching on the marker string alone (rejected —
  would suppress real errors that merely mention the registrar); matching on
  the type name alone (rejected — type name is not stable across Tmds.DBus
  versions); filtering in `UnhandledException` (rejected — the quirk arrives
  via the TaskScheduler path, is the one seen in production logs).

### D-108 — Persisted widget visibility was never restored; default seed corrected to all-on (5c discovery) — 2026-09-16

- **Decision:** `MainViewModel` now builds the results view model with
  `WidgetPreferences.Load()` (it previously passed `new WidgetPreferences()`,
  which never reads the per-user `ui.json` — FR-UI-14 restore was dead code),
  and `WidgetPreferences.VisibleWidgets` now defaults to
  `["metrics", "chiSquare", "trace"]` (all-on) instead of an empty list.
- **Rationale:** The restore path is contractual (AGENTS §16.11 / FR-UI-14:
  "Persist: UI widget visibility preferences"); a store that is never loaded
  plus an empty default caused EVERY fresh launch to hide all four widgets,
  contradicting `ResultsPanelViewModel`'s documented "seeded to all-on"
  contract and its own all-on `VisibleWidgets` property default.
- **Implementation:** `ViewModels/MainViewModel.cs:21` (`new(WidgetPreferences.Load())`);
  `Services/WidgetPreferences.cs` default seed. Tests stay hermetic: the
  Phase 5c screenshot test hosts `ResultsPanelViewModel` with an explicit
  temp-file `WidgetPreferences` rather than the real machine file.
- **Impact:** (+) the user's widget choices survive restarts; (+) fresh
  installs show all widgets as documented. (−) the dev machine's stale
  `~/.config/OpdSimulator/ui.json` (`VisibleWidgets: []`, written 03:08 by a
  pre-fix test run) now gets honoured — flagged to the owner for a one-time
  reset rather than silently deleted.
- **Alternatives considered:** keeping the empty default and special-casing
  "empty means all-on" (rejected — ambiguous with a user who explicitly hid
  everything, and drift-prone); deleting the stale file in code (rejected —
  never delete user config).

### D-109 — Welcome card must be bound as Content, not just IsVisible (5c part 3) — 2026-09-16

- **Decision:** `Views/ResultsPanel.axaml`'s welcome `ContentControl` gained
  `Content="{Binding Welcome}"`. Before the fix it bound only
  `IsVisible="{Binding IsWelcomeVisible}"`, so its `Content` stayed null and the
  `ContentTemplate` **never instantiated `WelcomeCard`** — the FR-UI-5 card
  rendered nothing on every launch even though `IsWelcomeVisible` defaults to
  true and `ResultsPanelViewModel.Welcome` was already populated.
- **Rationale:** in this layout an Avalonia `ContentControl` applies its
  `ContentTemplate` only when `Content` is non-null; the missing binding was a
  silent no-op, exactly the "welcome card absent" defect the owner spotted in
  every screenshot/launch. The view and view model were both complete (AGENTS
  §16.6: logos, CourseInfo-driven course/professor/members, instruction line) —
  the only gap was the binding.
- **Implementation:** one-line XAML addition;
  `Phase5cFixesTests.WelcomeCard_VisibleOnFreshLaunch_AndHiddenAfterRun`
  asserts the `WelcomeCard` is in the tree, is effectively visible on a fresh
  launch, and hides once `StartRun()` replaces it.
- **Impact:** (+) the required launch state now actually shows; (+) the test
  pins the binding so a future refactor cannot silently drop it again. (−) none.
- **Alternatives considered:** setting `Content` in code-behind on loaded
  (rejected — XAML binding is the declarative, testable form).
- **Note (ID reallocation):** 5c/5d decision IDs shifted — welcome card is
  now D-109; 5c.3's Core traceSink change took D-110; the 5c.4 Clear All
  reset takes D-111; the 5d entries (previously planned as D-111..D-114)
  become D-112..D-115 in order.

### D-110 — Calendar Engine.Run overload forwards an optional traceSink (5c.3) — 2026-09-16

- **Decision:** the calendar `Engine.Run` overload gained a final optional
  `ITraceSink? traceSink = null` parameter (forwarded to `RunCore`), mirroring
  the minutes-horizon overload which already took a sink. Owner-approved (the
  "Do NOT touch Core" rule protects against GUI-driven churn, not additive
  seams; the change is byte-compatible).
- **Rationale:** with a real sink the App can collect the event trace for
  ClinicDay/MultiDay runs — `SimulationCoordinator` now forwards its
  `CollectionTraceSink` in **every** run mode — so the event-trace widget
  populates after a normal clinic-day run instead of only in DiagnosticTrace.
  Default `null` keeps every existing Core/CLI/test caller unchanged, proven
  by the Core suite: **85 green before AND after** the edit.
- **Implementation:** one parameter (Engine.cs) + one forwarded line; the
  removed `traceSink: null` literal and its "The calendar run has no trace
  output" comment are the same edit site. App side: `SimulationCoordinator`
  calendar branch passes `sink`; the transient ResultsPanel placeholder
  "Only the Diagnostic trace mode records events (D-105)" was removed.
  Tests: `TraceViewer_PopulatesAfterClinicDayRun` (new); the old
  `Assert.Empty(outcome.TraceLines)` assertions in
  `ClinicDay_IsOneSessionCalendarRun_WithNoTrace` and
  `MultiDay_GeneratesExactlyTheRequestedDays` were updated to Assert.NotEmpty
  (renamed the first to `ClinicDay_IsOneSessionCalendarRun_RecordsTrace`).
- **Impact:** (+) trace evidence for the modes a clinic user actually runs;
  (+) Core surface stays backward-compatible. (−) none observed.
- **Alternatives considered:** keeping calendar runs sink-less (rejected — a
  trace widget that ignores the modes a clinic user actually runs); a second
  overload (rejected — one additive optional parameter is the minimal
  surface). D-105's "only DiagnosticTrace records events" wording is
  superseded; DiagnosticTrace remains the recommended hand-walk mode.

### D-111 — "Clear All" performs a full reset to the fresh-launch state (5c.4) — 2026-09-16

- **Decision:** confirming the Clear All dialog is now a **full** reset owned
  by `MainViewModel.ResetAll()`: it calls `Config.ResetToDefaults()` (which
  already unloads the uploaded file by nulling `Binding`/`LoadedFileName` and
  restoring "No file loaded"), calls the new `ResultsPanelViewModel.Reset()`
  (welcome card back, `HasRun=false`, `RunError=null`, `TraceText=""`,
  metrics/chi-square/`StageRows` cleared, preview rows dropped, then
  `ApplyPreferences()` re-applies the persisted widget-visibility set), and
  logs an Information line. The ConfigPanel code-behind invokes it after the
  themed confirmation — falling back to config-only reset when no MainWindow
  hosts the panel (standalone tests/demo).
- **Rationale:** the previous reset only cleared fields, leaving a stale run,
  banner and hidden welcome card — the opposite of the user's "return to the
  clear screen" (FR-UI-5/13/21). Owner spec, quoted: "Clear All must return
  the app to the state it was in on fresh launch: empty config, no uploaded
  file, welcome card visible, results panel empty."
- **Implementation:** `MainViewModel.ResetAll()` (public, invoked by the view
  post-confirm — the entry point stayed the config's `ClearAllCommand` →
  `ClearAllRequested` → themed dialog, so the confirmation gate is unchanged;
  a MainWindow-scoped RelayCommand would bypass it); `ResultsPanelViewModel.
  Reset()`; tooltip now reads "Resets the configuration, the uploaded file,
  and the results panel to the fresh-launch state". Tests:
  `ClearAll_ResetsResultsPanel_ToWelcomeState` (post-run → welcome state,
  widget CONTENT cleared — visibility is a persisted preference, FR-UI-21,
  and survives by design), `ClearAll_UnloadsUploadedFile` (samples/sample_
  patients.csv → "No file loaded", `Binding` null), `ClearAll_KeepsPinnedFooter_
  Visible` (footer + button survive the reset).
- **Impact:** (+) predictable factory ground on demand; (+) welcome-card fix
  (D-109) is now reachable by the user, not only on launch. (−) none observed.
- **Alternatives considered:** binding a new MainViewModel RelayCommand
  directly to the button (rejected — would skip or duplicate the existing
  confirmation dialog); keeping the reset config-only (rejected — that is the
  bug being fixed).

### D-112 — μ leaves the Stages rows: topology-only rows + one manual entry point (5d.1) — 2026-09-16

- **Decision:** the editable per-row "Service rate μ (per server)" field in
  the Stages section is removed. Each stage row is now **topology only** (name
  + server count) plus a read-only **μ-source label** in one of three forms:
  `μ = {v:0.##} (from data)` (fitted rate for that stage name), `μ = {v:0.##}
  (manual)` (taken from the Parameters comma list at that index, converted
  1/v in mean-wise mode), or `μ = — (no source)`. The single manual entry
  point is the Parameters comma list (blank entries use the fitted value).
  When a stage has no rate from either source the run is refused with a
  banner naming the stage: `Stage '{name}' has no service rate. Upload data
  covering this stage, or enable Parameters to enter μ manually.`
- **Rationale:** owner spec 5d.1 ("removes per-row [μ]; stage rows = name +
  servers only; single manual entry point in Parameters; Start must be
  blocked with ErrorBanner if μ is missing after loading data"). One canonical
  μ input removes the duplicate-source ambiguity the per-row field created
  (D-100's "blank means fitted" intent is preserved, but expressed as the
  Parameters-list back-fill rather than a silent empty row). The Start gate is
  deliberately a **run-time refusal banner**, not a disabled button: a factory
  default config (no μ explicit anywhere) must stay runnable in principle, and
  the (0,1)-validated gap between "no μ yet" and "invalid μ" is better
  explained at the moment of impact.
- **Implementation:** `StageRow` dropped `ServiceRate`/`ValidateServiceRate()`
  (`HasErrors` = servers only), gained `ServiceRateLabel`; `ConfigPanelViewModel`
  `RefreshStageSourceLabels()`/`BuildServiceRateLabel()`/`ManualMuParts()`/
  `FittedRateFor()`/`EffectiveMu()` recompute labels on load, manual-list
  change, mode toggle, Parameters toggle and stage-list resize;
  `RecomputeRho()` now uses the same sources (labels and ρ cannot disagree);
  `SimulationCoordinator.BuildStageSpecs` returns a `(Specs, MissingStageName)`
  tuple and `Run` refuses via `MissingServiceRateMessage` (format string
  naming the stage). ConfigPanel.axaml renders the label (TextBlock) in place
  of the ValidatedField and the section HelpText says "topology only".
- **Impact:** (+) one authoritative μ-source; (+) refusal names the exact
  stage — the viva can reproduce it ("Stage 'Doctor' has no service rate…");
  (+) ρ preview always shows what the run will use. (−) renaming a row after
  load does not re-derive its label without a reload/resync (limited: labels
  describe the source the run will use at run time, and Start's banner is
  authoritative).
- **Alternatives considered:** keeping the per-row field disabled-until-data
  (rejected — the owner's split of concerns is cleaner: one entry point, and
  richer labeling than a blank box); a per-stage manual list keyed by name
  (rejected — the Parameters comma list is positional and matches the λ list
  already there).

### D-113 — significance level α selector with (0,1) validation (5d.2) — 2026-09-16

- **Decision:** a new "Significance level (α)" field in the Model section
  (default **0.05**), validated strictly between 0 and 1 (blur validation,
  inline error: "Enter a number between 0 and 1." for non-numeric,
  "Significance level must be strictly between 0 and 1. You entered {value}."
  for out-of-range). Invalid α blocks Start. The value threads through the
  whole chi-square path: `ConfigPanelViewModel.SignificanceLevelForRun` →
  `SimulationCoordinator.Run(…, significanceLevel)` → `BuildFits` →
  `FitsService.Fit(…, alpha)` → `ChiSquareTest.Run(…, alpha)` → every verdict
  uses it. The results panel caption is dynamic:
  `Chi-square goodness-of-fit (α = 0.05)` → `(α = 0.01)` etc., set via
  `ResultsPanelViewModel.SetChiSquareAlpha` and restored by Clear All.
- **Rationale:** owner spec 5d.2 ("significance level selector … default
  0.05 … must be > 0 and < 1"). Previously every chi-square verdict silently
  used the hard-coded 0.05 constant; the user could not adjust the test's
  strictness and the caption lied about nothing (it was static). The validity
  set (0,1) excludes the degenerate boundaries where the test is meaningless
  (α=0 → nothing ever rejected; α=1 → everything rejected).
- **Implementation:** `ConfigPanelViewModel.SignificanceLevel` (ConfigField,
  added to `AllFieldErrors` + `RecomputeBlockingState`,
  `ValidateSignificanceLevel()` routed from `ValidationKey="significance-level"`),
  `SignificanceLevelForRun` falls back to `FitsService.DefaultAlpha` on parse
  failure (defence in depth, matching configuration-time validation);
  `FitsService.Fit(string, …, double alpha = DefaultAlpha)`; `SimulationCoordinator`
  carries α through to every `FitReport`; `ResultsPanelViewModel.ChiSquareCaption`
  (+ `SetChiSquareAlpha`); ConfigPanel.axaml adds the ValidatedField after the
  two distribution dropdowns.
- **Impact:** (+) the goodness-of-fit decision is now a user-controlled knob,
  defensible in the viva; (+) one constant lives in one place
  (`FitsService.DefaultAlpha`, still the fallback). (−) a third numeric in the
  Model section — mitigated by group help text and the (0,1) validation.
- **Alternatives considered:** fixing at 0.05 with no field (rejected — the
  spec demands the selector and a competence question in the viva is "how do I
  change the test's strictness?"); a (0,1] acceptance (rejected — α=1 makes
  the test vacuous, spec says strictly less than 1).

### D-114 — stage-count mismatch amber warning with Sync / Keep actions (5d.3) — 2026-09-16

- **Decision:** after loading data whose detected stage count differs from the
  configured stage list, the Data section shows an **amber warning banner**
  with the exact counts and names — N < M: "…Configured stages not covered by
  the data will have no service rate."; N > M: "…Extra stages in the data will
  be ignored." — plus two actions: **Sync stages from data** (themed confirm
  dialog, then the VM's `SyncStagesToData()` resizes the rows, adopts the
  data's stage names, clears the warning and refreshes the μ labels) and
  **Keep current stages** (non-destructive dismiss for the session). The
  message conflict between the 5d.1 spec wording and the 5d.3 "NEW" wording is
  resolved to the 5d.3 text as the single canonical banner: `Stage '{name}'
  has no service rate. Upload data covering this stage, or enable Parameters
  to enter μ manually.` (the older 5d.1 snippet is dropped).
- **Rationale:** owner spec 5d.3 ("must NOT be wrapped in the 5d.1 error; the
  user sees [New] message … warning is amber"). Sync surfaces the fastest
  fix (adopt the data's topology); Keep guarantees no silent mutation — the
  warning must never auto-change the user's stage list. The 5d.1-vs-5d.3
  conflict appears only when the warning is visible with a missing-μ banner
  pending; the spec's later, more specific wording wins (AGENTS §7: pick the
  more recent).
- **Implementation:** `RecomputeStagesMismatch()` (invoked from
  `ApplyLoadedFile`), `IsStageMismatchWarningVisible`/`StageMismatchMessage`
  observables, `SyncStagesFromDataCommand`/`KeepCurrentStagesCommand` raising
  `SyncStagesRequested`/`KeepStageMismatchRequested` (the view confirms the
  destructive Sync via `ThemedDialog`, calls `SyncStagesToData()`, and just
  calls `DismissStageMismatchWarning()` for Keep); ConfigPanel.axaml amber
  `Border` (theme warning tokens) below the Data status. Recompute, Sync and
  Dismiss are all cleared by `ResetToDefaults` (5d + 5c.4).
- **Impact:** (+) the user always learns *why* a stage "has no service rate"
  before the run is refused; (+) N>M silently ignoring extra data is no longer
  invisible. (−) an extra banner needs a dismiss for users who knowingly run a
  subset — provided by Keep.
- **Alternatives considered:** overloading the ErrorBanner (rejected — the
  banner is failure-red and this is an advisory state); resizing automatically
  on load (rejected — silent topology mutation breaks AGENTS §3 and surprise
  the user); warning-only without actions (rejected — the spec asks for
  Sync).

### D-115 — amber theme tokens + `ErrorBanner.Severity` (5d.4) — 2026-09-16

- **Decision:** the warning palette is the theme's existing amber tokens
  (`ColorWarning #8A5300` / `ColorWarningBackground #FFF4E0` + the
  `BrushWarning`/`BrushWarningBackground` brushes) — **no new colours** — and
  `ErrorBanner` gains a `BannerSeverity` attached property
  (`Error` default / `Warning` / `Info`) whose `ApplySeverity()` picks
  foreground, background, border and accent glyph from theme resources. The
  automation name becomes `"{Severity}: {Message}"`.
- **Rationale:** AGENTS §16.3 forbids hard-coded colours; the banner is now
  reused for a non-fatal advisory (mismatch), so "error-red" semantics are
  wrong. One control, three severities, zero new tokens.
- **Implementation:** `BannerSeverity` enum + styled `Severity` property;
  `BrushOf(name, r, g, b)` resolves each brush via `TryFindResource` with a
  literal fallback triple (unreachable when the theme loads; kept for nullable
  analysis — 0 warnings). Warning = amber, Info = muted neutral, Error = the
  existing red trio. The StageMismatchMessage banner in ConfigPanel uses
  `BrushWarningBackground`/`BrushWarning` directly in XAML (no Severity
  plumbing needed for a static-colour advisory).
- **Impact:** (+) one visual language for severity; (+) theming survives a
  single-file restyle. (−) none observed.
- **Alternatives considered:** a separate `NoticeBanner` control (rejected —
  identical layout, duplicated logic, AGENTS §16.5); new `ColorWarningBright`
  tokens (rejected — Theme.axaml already had them from earlier phases).

### D-116 — LiveChartsCore.SkiaSharpView.Avalonia 2.0.5 re-pinned for charts (6c.1) — 2026-09-16

- **Decision:** `OpdSimulator.App` re-adds the chart package as
  **LiveChartsCore.SkiaSharpView.Avalonia 2.0.5** (exact version, no range).
  It was dropped in Phase 1 of the GUI rebuild (the view layer was deleted);
  Phase 6C brings the Input Analysis + results chart suite back on top of the
  rebuilt Avalonia 11.3.3 shell.
- **Rationale:** 2.0.5 is the latest stable of the 2.0.x line (2.1.x is
  dev-only pre-releases on NuGet), and its dependency contract —
  Avalonia ≥ 11.0.0, Avalonia.Skia ≥ 11.0.0, LiveChartsCore.SkiaSharpView ≥
  2.0.5 — matches our Avalonia 11.3.3 exactly. The parked M6 branch
  (`feat/milestone-6-charts-and-token`) already paired the same two versions,
  so this re-pin has in-repo precedent rather than an untested guess.
- **Implementation:** one `<PackageReference>` in `OpdSimulator.App.csproj`;
  restore verified. Probe of the 2.0.5 assembly confirmed the exported
  Avalonia controls (`CartesianChart`, `PieChart`, `PolarChart`, `GeoMap`,
  `MotionCanvas`, `XamlAxis`, `Xaml*Series`) and that legend/tooltip are
  **not** Avalonia controls — they are themed via per-chart paint objects
  (`LegendTextPaint`, `LegendBackgroundPaint`, `LegendTextSize`,
  `TooltipTextPaint`, `TooltipBackgroundPaint`, `TooltipTextSize`, per-axis
  `LabelPaint`) drawn as `SKPaint` from ChartTheme brushes in 6c.2+.
- **Impact:** (+) same LiveCharts flavour as the archived M5 charts, so
  `ChartsBuilder`/`ChartViewModels` lessons transfer; (+) SkiaSharp native
  deps already satisfied (libfontconfig/libfreetype) — no new apt
  prerequisites. (−) none observed.
- **Alternatives considered:** stay package-free (rejected — NFR-6 asks for
  charts and hand-rolled Skia drawing would be slower to defend in the viva);
  `LiveChartsCore.SkiaSharpView` 2.1.x pre-release (rejected — unstable).

### D-117 — chart series palette + `ChartTheme.axaml` brush contract, hex never inline (6c.1) — 2026-09-16

- **Decision:** the 6c.1 chart infrastructure adds four colour tokens to
  `Assets/Theme.axaml` — the existing `ColorChartSeries1` (brand blue) and
  `ColorChartSeries2` (teal), plus **`ColorChartSeries3` #6B2FBA** (violet)
  and **`ColorChartSeries4` #E54600** (vermillion) — all ≥ 3:1 contrast
  (WCAG AA non-text) against the white `ColorBackgroundPanel`. A
  brush-*only* resource dictionary, `Assets/ChartTheme.axaml`, maps those
  colour tokens to chart brushes (`BrushChartSeries1..4`, grid, axis text,
  axis ticks, legend text/background/border, tooltip background/border/text).
  Charts reference ChartTheme brushes only; hex values appear **only** in
  Theme.axaml. Legend/axis/tooltip colours are handed to LiveCharts as
  SKPaints built from these brushes (D-116) — never as literal ARGB.
- **Rationale:** AGENTS §16.3 (one file restyles the whole app) extends to
  charts; the violet/vermillion pair stays distinguishable from brand
  blue/teal under colour-blindness (blue-violet vs orange-red axes).
  Contrasts: #6B2FBA ≈ 7.7:1, #E54600 ≈ 4.0:1 vs #FFFFFF — comfortably inside
  WCAG AA for non-text UI.
- **Implementation:** Theme.axaml tokens + `ChartTheme.axaml` merged in
  `App.axaml` after Theme/Motion (tokens resolve first, brushes reference
  them). `Controls/ChartCard.axaml` (reusable Title / Caption /
  EmptyStateText / ShowEmptyState / ChartContent) toggles the empty-state
  Border vs the ChartHost ContentPresenter; the screenshot + tests assert on
  the *named container parts* — a hidden `ContentPresenter` prunes its
  content from the visual tree, and `Control.IsVisible` is **local**, not
  effective, so child TextBlocks under a hidden Border still report
  `IsVisible = true` (implementation lesson, recorded for every future
  chart test).
- **Impact:** (+) chart look follows the theme contract; (+) empty/error
  states are first-class (FR-UI-9) from day one; (−) two resource files to
  keep in sync (tokens vs brushes), mitigated by the brush-only rule.
- **Alternatives considered:** hard-code ARGB in LiveCharts configuration
  (rejected — violates §16.3, breaks one-file restyle); reuse the two
  existing series tokens for all four series (rejected — queue-over-time and
  waiting-time charts in 6c.5 would reuse identical colours on one panel).

### D-118 — input histogram reuses the chi-square result's bins, never recomputes (6c.2) — 2026-09-16

- **Decision:** the Input Analysis histograms are built exclusively from
  `ChiSquareResult.BinEdges` + `Observed` — the exact arrays the goodness-of-
  fit verdict was computed on. The fitted PDF overlay per bin is
  `Density(midpoint) × (edgeHigh − edgeLow) × N`, with N = fit sample count.
  Bin categories render as `[low, high)` (invariant culture). One card per
  series in the run's own fit order (`"Inter-arrival"`, then `"<stage>
  service"`), each captioned `Family (params) — χ²(df) = stat, p = p — verdict`.
  A failed fit still produces a card, in seriesless empty state.
- **Rationale:** 6c.2's owner spec was explicit: "bins from the chi-square
  result (never recomputed)". Equal-probability chi-square bins have *varying*
  widths, so a "16 fixed bins" histogram (the M6 `ChartsBuilder` approach)
  would disagree with the goodness-of-fit table — a viva-hostile
  inconsistency. Scaling density by the *actual* bin width keeps the fitted
  curve a fair comparison to the observed counts.
- **Implementation:** `Services/InputAnalysisService.cs` (pure numbers, no UI
  types): `FitAll` mirrors `SimulationCoordinator.BuildFits` labels; `BuildHistogram`
  maps one `FitReport` → `HistogramChartData`. `Services/ChartControlBuilder.cs`
  builds the `CartesianChart` (observed `ColumnSeries` in `BrushChartSeries1`,
  fitted `LineSeries` in `BrushChartSeries2`) on the UI thread; every colour
  resolves a `ChartTheme.axaml` brush with hex fallbacks matching those theme
  colours (headless tests). Legend/tooltip paints + axes come from the theme.
  Cache lesson: the LiveCharts enums (`LegendPosition`, `TooltipPosition`) live
  in `LiveChartsCore.Measure`, not `LiveChartsCore`.
- **Impact:** (+) chart and verdict can never disagree — same bins, observed
  copied verbatim; (+) pure service is unit-testable without a UI session
  (PDF scaling and bin reuse asserted exactly); (−) a card only appears when a
  fit ran at all — an α or degradation that skips fitting shows the card's
  empty state instead of bars; acceptable, surfaces the failure.
- **Alternatives considered:** recompute histogram bins from samples at a
  fixed count (rejected — the anti-pattern the owner overrode); put `Data`'s
  binned output in Core and feed LiveCharts stateless models like M6's
  `ChartViewModel` (rejected — the M6 branch is retired; live controls bound
  to simple card VMs suit the single-tab layout and keep Core untouched).

### D-119 — Input Analysis refresh wiring: explicit binding-change event + background fit, superseding generation guard (6c.2) — 2026-09-16

- **Decision:** `ConfigPanelViewModel` raises a new `DataBindingChanged` event
  when `Binding` changes (file load in `ApplyLoadedFile`, reset in
  `ResetToDefaults`). `MainViewModel` subscribes to it plus
  `Config.PropertyChanged` on the two distribution dropdowns and
  `Config.SignificanceLevel.PropertyChanged` (α drives the card captions), all
  funneling into one `InputAnalysis.ApplyAsync(...)`. Preparation (fits +
  binning) runs on a `Task.Run` (G5); the chart controls are built on the UI
  thread. A monotonically increasing generation counter is captured at apply
  and checked inside `Dispatcher.UIThread.Post` — a stale background apply from
  an older generation is dropped with a warning. A synchronous `Apply` (and
  `ApplyPrepared`) power deterministic wiring/UI tests and the screenshot path.
- **Rationale:** the Input Analysis tab must mirror exactly what the run uses —
  same binding, same distribution labels, same α — and must refresh whenever
  any of those change, or the tab lies next to the results panel. G5 forbids
  creating LiveCharts controls off the UI thread; the generation guard prevents
  a slow background job overwriting a newer refresh (e.g. user re-uploads while
  a fit is running). Labels and α values are passed straight to `FitsService`
  mirroring `SimulationCoordinator`, so no label→family mapping code exists.
- **Implementation:** `ConfigPanelViewModel.DataBindingChanged` (internal
  `RaiseDataBindingChanged()` invoked at the end of load/reset); `MainViewModel`
  handlers described above; `InputAnalysisViewModel.{ApplyAsync, Apply,
  ApplyPrepared}` + `ObservableCollection<InputAnalysisChartViewModel> Charts`
  rendered by `InputAnalysisView` as `ChartCard`s. Wiring covered by
  `MainViewModel_UploadResetAndDistributionChange_StayInSync` (awaits the
  posted apply via a deadline poll; headless dispatcher pumps during `await`).
- **Impact:** (+) reviewers see the same fit on the tab and in results;
  (+) deterministic sync path makes the async UI wiring itself testable; (−)
  three event sources into one refresh — mildly coupled, but each carries one
  datum and there is no cross-talk.
- **Alternatives considered:** poll `Binding` on a timer (rejected — polling is
  silent work and late by nature); recompute inside `ApplyLoadedFile`/reset
  directly (rejected — couples data analysis to the tab and skips distribution
  changes); re-evaluate every `PropertyChanged` (rejected — noisy, re-fits on
  unrelated fields).

### D-120 — chi-square cards reuse the verdict's own bins and two side-by-side columns (6c.3) — 2026-09-16

- **Decision:** Each fitted series gets a second Input Analysis card below its
  histogram: a paired observed-vs-expected bar chart. The categories are the
  bin indices ("bin 1", "bin 2", …) derived from `ChiSquareResult.BinEdges` — no
  re-binning, no recomputation; Observed and Expected are the exact arrays the
  verdict was computed from. The bars are two ordinary `ColumnSeries` sharing
  every coordinate, which LiveCharts2 renders **grouped side-by-side by
  default** (stacking would require `StackedColumnSeries`). The card's caption
  restates the ResultsPanel chi-square row verbatim
  (`χ² = {stat}, df = {df}, p = {p} — {Decision}`, same `0.###` invariant
  format, `Decision` copied as-is), so the verdict is readable on the card
  without cross-checking the table. A fit with no chi-square renders only its
  histogram empty-state — no fabricated second card.
- **Rationale:** the whole point of the bar chart is to *show* whether the
  observed bins track the expected frequencies (the χ² statistic is their
  aggregate). Reusing the verdict's bins/arrays is the only way the bars and
  the goodness-of-fit table can never disagree. Grouped columns, not stacked,
  because observed-vs-expected is a comparison, not a composition; side-by-side
  makes the gap per bin the visible signal. The verbatim caption makes the card
  self-explanatory during the viva.
- **Implementation:** `InputAnalysisService.BuildChiSquareChart(FitReport)`
  returns `ChiSquareChartData` (Title "Chi-square: {label}", Caption, HasSeries,
  Categories, Observed, Expected); `ChartControlBuilder.BuildChiSquareChart`
  emits two `ColumnSeries` (Observed = BrushChartSeries1, Expected =
  BrushChartSeries2) via a shared `CreateChart` shell factored out of the
  histogram builder (categorical X labels, frequency Y axis, theme-resolved
  paints). `InputAnalysisChartViewModel` already hosts any `ChartContent`, so
  the common `IInputChartData` interface lets `ApplyPrepared` dispatch on the
  concrete record to the right builder — one card slot, either chart kind.
  `Prepare` emits histogram then chi-square per fit, in fit order. Covered by
  `Phase6c3ChiSquareTests` (same bin count, observed sum = n, caption format,
  categories from BinEdges, null-fit empty state) + `Phase6c3Screenshot`.
- **Impact:** (+) every verdict is verifiable at a glance on the same tab that
  chose the distribution; (+) single source of bin truth eliminates a whole
  class of chart-vs-table drift bugs; (−) two cards per series makes the list
  longer — mitigated because the Input Analysis list is short (≤ a handful of
  fitted series).
- **Alternatives considered:** re-bin the samples independently for the chart
  (rejected — two binning rules = two disagreeing pictures); `StackedColumnSeries`
  (rejected — stacks hide the per-bin gap); print χ² into a static label only
  (rejected — the owner asked for the paired bars).

### D-121 — per-server utilisation is a Results widget, run-driven; |Δ − stage mean| > 0.15 is the imbalance rule (6c.4) — 2026-09-17

- **Decision:** The per-server utilisation chart lives in the **Results** panel,
  shown **only after a finished run** ("Run a simulation to see utilisation."
  before that), and is a toggleable widget in the "Customise results" selector
  (FR-UI-14) like Metrics, Chi-square, Data preview and Event trace. It answers
  the question "what did this run do to that server?" — a run-derived figure —
  so it sits with the other run outputs (metrics, trace), never on the Input
  Analysis tab, per AGENTS §16.12 Tab Semantics. Data source is the engine's
  own report: `StageMetrics.PerServerUtilisation` (server-by-server usage) and
  `StageMetrics.StageUtilisation` — which the engine defines as the **mean of
  the stage's per-server utilisations** (Engine.cs) — used as the "stage
  average" reference. A server is **flagged** when
  |server utilisation − stage mean| > 0.15: bar goes amber (`BrushWarning`) and
  the tooltip states the gap ("Above average by {delta:.1%}" /
  "Below average by {delta:.1%}"); a thin reference line per stage marks the
  stage mean. Widget order in the Results stack: metrics → utilisation →
  chi-square → data preview → trace. This **supersedes** the earlier quick
  answer given during pre-flight ("historical utilisation from data") — the
  owner's DECISION message states the Results-panel option explicitly; no
  historical utilisation was requested and no Data-layer work was done.
- **Rationale:** the historical/simulated dichotomy in CONTEXT §5.7 predates
  the widget and is out of scope here — the sample data has no server-ID
  columns, so a per-server historical value cannot exist, and the owner chose
  the simulated engine path. Comparing each server against its **stage mean**
  (not the whole-clinic mean, and not max−min spread) makes the flag local:
  a clinic where one doctor is worked unfairly relative to the other two is
  exactly the decision-relevant signal, and "mean of the stage" is what
  `StageUtilisation` already is, so the chart can never disagree with the
  metrics table. The run-driven placement follows the tab-semantics rule that
  run-derived figures describe a run (FR-UI-14 only customises Results
  widgets); putting historical or fitted-data figures here would violate the
  Input Analysis/Results split. A threshold of 0.15 keeps the amber signal
  meaningful (a ±15% workload gap is the agreed "imbalance" magnitude) while
  ordinary sampling noise at this clinic's volumes (~60 services/server/session)
  almost never crosses it on its own.
  **Relationship to PRD FR-STAT-7 (owner decision, 2026-09-17 — "keep both,
  document the distinction"):** PRD's imbalance flag
  `max(server_util) − min(server_util) > 0.15` remains the standing
  **analytical** definition (stage range). This widget's rule — per-server
  |Δ vs stage mean| > 0.15 — is a **per-server visual variant** of the same
  concern: max−min cannot say *which* servers deviate (a 3-server stage could
  hide an overworked middle server), and pairing every bar against its own
  stage mean is what the toggleable widget can display. The two rules coexist
  and are documented as such in CONTEXT §5.7; they answer different questions
  (stage dispersion vs per-server deviation) and are not averaged.
- **Implementation:** `Services/UtilisationChartService.Build(SimulationResult?)`
  returns pure `UtilisationChartData` (Bars: StageName/ServerNumber/Utilisation/
  IsOutlier/DeltaFromAverage; ReferenceLines per stage with bar-index spans;
  `ImbalanceThreshold = 0.15` and `Caption` as public constants) — UI-agnostic so
  the flag logic is unit-testable headlessly. `ChartControlBuilder.BuildUtilisationChart`
  emits one `ColumnSeries<double?>` per server (a single non-null value at the
  server's categorical index; `double?` nulls create the gaps) filled green or
  amber, with per-series `YToolTipLabelFormatter` (LiveCharts 2.0.5: cartesian
  series expose `YToolTipLabelFormatter`/`XToolTipLabelFormatter`; the bare
  `ToolTipLabelFormatter` is Pie-only — compiler-confirmed), plus one thin
  `LineSeries<double?>` per stage at the stage mean; legend hidden because
  series ≈ bars + stages (X labels + tooltips carry the meaning); Y axis labels
  percent (`P0`). The shared `CreateChart` shell gained optional `yLabeler` and
  `showLegend`. `ResultsPanelViewModel` gains `ShowUtilisation` (default-on,
  FR-UI-14), `UtilisationChart` (built `CartesianChart`), empty-state flags, and
  wiring in `CompleteRun` via `SetUtilisation`. `WidgetPreferences` default seed
  includes "utilisation"; a **pre-6c.4 ui.json** gets the key inserted once on
  load so existing users see the new widget (a deliberate later-off is restored
  to on a single time — accepted one-time migration cost; no schema version
  exists to detect it). `BrushColor` resource lookup is wrapped so a lazily
  built theme dictionary that throws degrades to the documented theme-matching
  hex; `SetUtilisation` drops to the widget empty state when no fully-initialised
  Avalonia app exists (plain unit tests) — the real chart path is proven by the
  AvaloniaFact screenshot (`logs/screenshots/phase-6c4-utilisation.png`).
  Covered by `Phase6c4UtilisationTests` (bar layout across stages in order,
  outlier flag for ±0.32 around a 0.50 mean, no flag at the mean, caption
  contains the threshold, null result → empty card, toggle/defaults) +
  `Phase6c4Screenshot` (real 3-stage run, servers 1/2/3 → 6 bars + 3 reference
  lines rendered).
- **Impact:** (+) the metric the metrics table hides — a single over/under-used
  server — is now visible at a glance; (+) flag rule is local, deterministic
  and unit-tested; (+) tab semantics stay clean (run figures on Results).
  (−) one more widget to customise; (−) pre-6c.4 preference files re-enable the
  widget once after a deliberate hide (documented migration; harmless).
- **Alternatives considered:** historical utilisation from the data (rejected —
  no server-ID columns exist, and the owner's decision message chose the
  engine's run output); flag by max−min **spread** > 0.15 per CONTEXT §5.7
  (rejected for this widget — the owner's spec is per-server |Δ vs stage mean|,
  which also composes cleanly with N servers whereas spread only pairs two);
  place in Input Analysis next to the histograms (rejected — violates §16.12,
  and there is nothing to plot until a run exists); stage-level aggregate bar
  (rejected — the whole point is per-server imbalance).

### D-122 — queue-length-over-time + waiting-time histograms are Results widgets; 2000-point min-max decimation (6c.5) — 2026-09-17

- **Decision:** Phase 6c.5 adds two run-derived charts to the Results panel as
  default-on FR-UI-14 widgets (widget order metrics → utilisation → queue
  length → waiting-time histogram → chi-square → data preview → trace):
  1. **Queue length over time** — one `LineSeries` per stage, each from
     `StageMetrics.QueueLengthSeries` (`QueueSample` time-steps; the engine
     already emits one sample per queue-change event, so sampling density
     scales with patient count). With > 2000 points per stage the series is
     **downsampled to ≤ 2000 points by pairwise min-max bucket decimation**
     (D-122 algorithm): the time span is split into equal-sized buckets
     covering `[t₀, tₙ]`, each bucket contributes ≤ 2 points — its local
     min-length point and its local max-length point — sorted by time, and
     the **first and last original points are kept verbatim**. Both the global
     Q-max and the max-length bucket in any interval survive by construction;
     monotonic original time stays monotonic. Complexity O(n), no RNG, no
     per-point interpolation → output is deterministic and the caption states
     the source plus "downsampled from {N} samples" whenever points were
     reduced. No Core/VML change is needed because the series already exists;
     engine behaviour is untouched (hard 6c.5 rule — no Core/Data/Cli edits).
  2. **Waiting-time distribution** — see D-123.
- **Rationale:** a queue chart with 20,000+ points is unreadable columns of
  ink and costs memory; but dropping points naively (every-nth) hides the
  peaks — the sharp upward spikes are exactly the instability/bottleneck
  signal a clinic manager must see. Min-max bucket decimation is the smallest
  correct fix that a student can defend orally (two lines of arithmetic per
  bucket) and, unlike Largest-Triangle-Three-Buckets (LTTB), it provably
  preserves the **global min and max** and every bucket's extremes — the
  guarantee that matters for a Q-over-time chart. LTTB was the alternative:
  it produces visually smoother results but is harder to explain and cannot
  guarantee that any extreme survives, which is a worse trade-off for a viva
  than slightly jagged lines. Downsampling lives in the **service**, not the
  control, so its properties are unit-testable headlessly (tests pin:
  ≤ MaxPoints for 20,000 samples; first/last points verbatim; the global
  max sample survives; monotonic time).
- **Implementation:** new `Services/QueueLengthChartService` (pure):
  `QueueChartPoint(Time, Length)`, `QueueStageSeries(StageName, Points)`,
  `QueueLengthChartData` (`HasSeries`, `Caption`, `MaxPoints = 2000`, static
  `Empty`). `SetQueueLength` in `ResultsPanelViewModel` builds it from the
  run outcome and swaps the `ChartContent`; before any run the widget shows
  "Run a simulation to see queue length over time."; `Reset()` clears it.
  `ChartControlBuilder.BuildQueueChart` types each series as
  `LineSeries<ObservablePoint>` (flat lines — `LineSmoothness 0`, `GeometrySize
  0`), X axis in minutes, stage-name legend, palette colours from the shared
  `SeriesPalette` cycled colour-consecutively (green → teal → violet →
  vermillion) so 6+ stages still use only theme tokens, never inline hex
  (D-117).
- **Impact:** (+) the "behaviour over time" purpose §6.3 of the visual-analysis
  strategy is finally on screen; (+) a 100,000-event trace still draws; (+)
  deterministic headless tests prove the extremes survive compression. (−) a
  per-stage chart adds rows to the Results stack; (−) decimation is piecewise
  constant where buckets merge two points — accepted and documented in the
  caption.
- **Alternatives considered:** LTTB (rejected above — no extreme guarantee,
  harder viva story); naive every-nth downsampling (rejected — hides peaks);
  render raw without downsampling (rejected — memory + unreadable ink at high
  patient counts); accumulate fewer `QueueSample` events in the engine
  (rejected — would alter Core statistics and break the trace↔metrics
  cross-check in D-058).

### D-123 — waiting-time histogram: one stage at a time, base-10 log-scale drops zero bins, selector resets to first stage; headless chart tests must construct windows (6c.5) — 2026-09-17

> **Superseded in part by D-224 (2026-11-19, Phase 8Z):** the one-stage-at-a-time
> selector, reset-to-first-stage, log toggle and headless-window test pattern
> **survive unchanged**. Only this decision's *binning* clauses (16 equal-width
> bins over `[min, max]`, three-decimal `[low, high)` labels) and its *log-presentation*
> clause (unexplained axis) are superseded — see D-224 for the zero bar, p95
> ladder bins, overflow bar, named axes and integer ticks. Cross-reference
> recorded at D-224's request.

- **Decision:** The waiting-time distribution widget shows **one stage at a
  time** — a `SearchableDropdown` (Label "Stage", `HelpAnchor
  "waiting-time-histogram"`) over the stage names lets the user switch
  between a reception vs screening vs doctor delay profile; the selector
  **resets to the first stage on every new run** so a fresh run cannot show a
  stale stage selection. Default: 16 equal-width bins over
  `[min, max]` of `StageMetrics.WaitingTimeSamples` (each bin's label is an
  invariant-culture "[low, high)" range so the axis reads correctly on any
  locale); the histogram widget rows live on the Results tab because they
  describe a **run** (AGENTS §16.12) — the Input Analysis tab keeps its own
  per-stage fitted-PDF histograms of the *data*. An optional **log-scale Y**
  checkbox swaps the Y axis for a base-10 `LogarithmicAxis`; because log(0)
  is undefined, zero-count bins are rendered as **gaps (null values) only on
  the log axis** — the linear axis keeps zero-height bars. Chart construction
  happens on the UI thread (G5); the pure binning lives in the service.
- **Rationale:** one stage at a time because the delay distributions of an
  80-minute clinic differ violently across stages (reception waits are small
  and tight, doctor waits are long and skewed); a single stacked chart would
  flatten every shape onto one axis. First-stage-on-run is the least-surprise
  default and keeps the dropdown consistent with the queue widget's per-stage
  lines. Log scale only when asked: skewed long-tail data (a few 500-minute
  outliers vs hundreds of 2-minute waits) makes 15 of 16 linear bars
  invisible, and a base-10 log axis is the honest viva answer to "why do
  small bins vanish" — dropping rather than faking them (log 0 is undefined,
  a zero bar on a log axis would lie). Widget-level decision so nothing in
  Core changes.
- **Implementation:** new `Services/WaitHistogramService` (pure):
  `WaitHistogramData(StageName, HasSeries, Categories, Counts)` with `Empty`,
  `DefaultBinCount = 16`, `Caption`, `EmptyStateText = "Run a simulation to
  see the waiting-time distribution."`, `Build(result, stageName)`,
  `StageNames(result)`, `BuildForSamples(...)` (a zero-width sample range
  yields one degenerate bin rather than 16 empty labels). `ResultsPanelViewModel`
  adds `WaitStageNames`, `SelectedWaitStage`, `IsWaitLogScale`, `WaitHistogramChart`;
  `SetWaitHistogram(result)` stores the run and forces the selector to the
  first stage; changing the selector or the log toggle rebuilds the chart in a
  try/catch that degrades to the widget empty state (G5 — never crash the UI);
  `Reset()` clears widget + chart. `ChartControlBuilder.BuildWaitHistogramChart`
  emits a `ColumnSeries<double?>` (null → gap on log axis), and the shared
  `CreateChart` shell gained an `IChartSeries[]` + `yAxisOverride` overload.
  **Test lessons (D-121 extended):** bare `CartesianChart` construction
  outside a rendered window intermittently throws
  `PlatformNotSupportedException` at `Dispatcher.PushFrame` under full-suite
  load (headless dispatcher contention), even though it passes in isolation —
  so chart *behaviour* is asserted on the pure service seam in plain `[Fact]`
  tests (decimation, first/last, min/max, one line per stage, selector
  change/reset, empty states) and axis/rendering proof lives only in
  window-based `[AvaloniaFact]` tests (the log-axis swap is driven through
  the real VM `IsWaitLogScale` path in a `MainWindow`; the gate screenshot
  renders both widgets from a real 3-stage run — see D-121's now-fixed
  pattern). One screenshot file per phase gate is the evidence convention
  (owner reviews it; the agent cannot see PNGs).
- **Impact:** (+) the long-tail signal (and its inverse, a tight symmetric
  delay profile) is now visible per stage; (+) log-scale is opt-in so small
  waiting sets don't look alarmingly empty by default; (+) pure service
  seams keep the whole binning/decimation logic viva-defensible and
  headlessly testable. (−) one more widget in the picker; (−) per-stage
  exploration requires a dropdown click instead of one glance.
- **Alternatives considered:** bin by the chi-square result's own edges
  (rejected — that is a *fit* visual for Input Analysis, D-118; the widget
  shows the run's actual waiting-time distribution, and the chi-square
  result does not exist per wait sample); histogram all stages stacked
  (rejected — shapes collapse onto one axis); log axis by default
  (rejected — surprising for the day-1 user and unnecessary when samples are
  well-behaved); a plain `Axis` swap done by recreating the chart from
  scratch (accepted as implementation — LiveCharts axes are fixed at
  construction, so the rebuild is the mechanism).

### D-124 — 6c.6 gate normalises then restores the machine's real ui.json; post-6c.4 widget migration pinned as unconditional-restore (2026-09-17)

- **Context:** Phase 6c.6 closed the 6C chart suite with verification + docs only (owner: "no new features", `feat/milestone-6c-input-analysis-charts`). The gate added `Phase6c6WidgetSelectorTests`, `Phase6c6EmptyStateTests`, `Phase6c6Nfr6Tests` and `Phase6c6Screenshots` (3 consolidated frames: `phase-6c-input-analysis.png`, `phase-6c-results-all.png`, `phase-6c-widget-toggled.png`).
- **Decision:** (1) The rendered-window gate needs a stable "all seven widgets" frame, but `MainViewModel` loads the per-user `~/.config/OpdSimulator/ui.json` (FR-UI-14 persistence, non-injectable), so on this machine `trace` was off in prefs. The screenshot tests therefore **force all seven widgets visible before capture and restore the original visible-set in `finally`** — assertions on the *picker* and the *VM toggle-key contract* use a fresh `ResultsPanelViewModel()` (no prefs file) so they are hermetic. (2) The D-121/D-123 widget migration was re-examined and intentionally left as-is: a ui.json missing a post-6c.4 key gets that key **restored on every load** (no schema marker exists; D-121's "restored once" wording is optimistic). No App code changed in 6c.6 (verification phase); the real contract is now **pinned by a test** (`Post64Widget_MissingFromPreferences_RestoredToVisibleOnLoad`) so a future change to genuine one-time migration has a behaviour baseline to break.
- **Rationale:** FR-UI-14 says widget visibility persists; it applies cleanly to pre-6c.4 keys (trace/metrics/chi-square/data-preview), which is what the §18 walkthrough's restart step demonstrates. The three post-6c.4 keys carry a documented migration that deliberately favours "new widget visible" over "remembered off" for old configs; keeping it avoids an unrequested schema/flag change mid-verification. Normalise/restore makes the automated gate stable, repeatable and non-invasive to the developer machine (it does not silently flip real preferences).
- **Impact:** (+) gate screenshots are deterministic and show all seven widgets; (+) machine prefs untouched after the suite; (+) the unconditional-restore migration is now locked by a test with a clear rationale. (−) a real user can still not keep one of the three new widgets *off* across restarts — surfaced to the owner (task list) as a candidate follow-up PRD change, not silently "fixed".
- **Alternatives considered:** inject a temp `WidgetPreferences` into `MainViewModel`/`ResultsPanelViewModel` for tests (rejected — App code change, out of scope for a verification phase; the VM already accepts prefs but the window's VM is constructed in `MainViewModel`); assert only whatever prefs happen to show (rejected — the C5 evidence frame must show all seven widgets); fix the migration to true one-time (rejected for this phase — needs a schema marker design decision, deferred).

### D-125 — Phase 7A: input units convert only at the parameter boundary; engine stays per-minute; time-span presets are generator-day shortcuts (2026-09-18)

- **Context:** Phase 7A (`feat/milestone-7-model-driven`) added three model-driven inputs: a **time-unit selector** (Minutes / Seconds / Hours) for the manual λ and μ entries, the **parameter-mode radio relocated** into the Parameters section (D-102's optional section) as the owner's PRD FR-UI-1 layout fix, and **time-span presets** in the Horizon section (15 minutes / 1 hour / 1 day / 1 week / 1 month / custom days) that drive the run-mode semantics. The Core engine, Data layer, CLI and all Phase-6C chart code were frozen (owner: "no touch").
- **Decision:** (1) The engine (and every downstream consumer) continues to speak **per-minute** exclusively; the new unit applies **only** in `ConfigPanelViewModel.TryBuildRunParameters`.Convert when assembling `RunParameters` from the manual fields: Minutes→value, Seconds→value×60, Hours→value/60, applied to either the rate (Rate-wise) or the mean inverted first (Mean-wise: rate = 1/mean, **then** per-minute scaling). `ToPerMinute` is a private static seam, tested through `TryBuildRunParameters`. `TimeUnit` is a single two-way `ObservableProperty` (default `Minutes`); the `TimeUnitSelector` control wraps the existing string-based `SearchableDropdown` with a value-converter binding rather than duplicating its UI. (2) `TimeSpanPreset` (default `OneDay`) maps: FifteenMinutes→1 generator-day with a 15-minute horizon, OneHour→1 day / 60-minute horizon, OneDay→1, OneWeek→6 (Mon/Tue/Wed/Thu/Sat + the following Monday so a full week of consecutive operating days runs), OneMonth→26 (30 calendar days ≈ 22 operating days at 5/7, ×1.2 buffer), CustomDays→the parsed field (0 when unparseable → the multi-day run refuses). Short spans bound the simulated window; day+ spans drive the generator-day count. Run-mode wiring: Multi-day forces `Days.Value = ResolveGeneratorDays()`; Single-day applies the 15/60-minute horizon bounds; Diagnostic-trace mode is untouched.
- **Rationale:** unit conversion must never leak into Metrics/Statistics or the FEL, or the viva's M/M/c cross-check (which assumes minutes) breaks; a single conversion boundary is the smallest defensible seam. Clamping week-to-6 and month-to-26 keeps "choose a span" honest about clinic operating days (closed Fri/Sun, §1.1) without reimplementing a calendar in the VM — the engine already skips closed days, so 6/26 are the generator-day counts the engine needs.
- **Impact:** (+) unit choice and parameter mode now sit logically together above the manual fields; (+) short/preset spans give a one-click analysis window; (+) Core/Data/Cli untouched → Core 85 / Data 58 / Cli 35 baseline preserved. (−) the engine remains minutes-only, so a "Seconds" output mode would need a separate presenter (not requested); (−) TimeSpan/ParameterMode are not yet serialised into presets — they default on load (preset persistence is Phase 6 / the deferred preset system).
- **Alternatives considered:** convert units in the Core engine (rejected — leaks UI concerns in, Core/Data frozen); a global app unit (rejected — over-broad, unrequested); dropdown built from scratch (rejected — reuses the tested SearchableDropdown); Week/month presets resolving to literal calendar days (rejected — the engine loops over generated operating days, not real dates, so 6/26 are the honest equivalents).

### D-126 — Phase 7B: per-stage Kendall model notation is a UI convenience; distribution families flow to the engine from the FIRST stage only (2026-09-18)

- **Context:** Phase 7B (`feat/milestone-7-model-driven`) gave every stage row a **Kendall-notation model dropdown** (`M/M/1` … `G/G/1`, 11 standard entries) plus an **Advanced** toggle that reveals two independent family dropdowns ("Arrival distribution" / "Service distribution"). The owner froze Core/Data/Cli and the chart code for this phase; `SimulationParameters` (App `Models/SimulationParameters.cs`) remains a flat record with a single `InterArrivalDistribution` and a single `ServiceDistribution` string.
- **Decision:** (1) A new pure `Services/ModelNotationParser` owns the notation grammar: three `/`-separated parts, families `M`→"Exponential"/`D`→"Deterministic"/`G`→"General", integer server count 1–5; anything else throws `ArgumentException` with an actionable message. `StandardModels` is the single source of dropdown options (also reused by the tests). (2) Selecting a model on a row sets its `ArrivalFamily`, `ServiceFamily` and `Servers.Value` (a string field, so the write is `Servers.Value = parsed.ServerCount.ToString()` — the existing `Servers.ValueChanged → RecomputeRho()` hook then fires for free). When a row's **Advanced** toggle is on, `OnSelectedModelChanged` returns early — advanced editing owns the family fields and must not be overwritten by a stale shortcut. (3) `TryBuildRunParameters` now reads `StageRows[0].ArrivalFamily` / `StageRows[0].ServiceFamily` instead of the old `?? "Exponential"` fallbacks. Arrivals are external (one stream for the whole network), so the first stage is the only meaningful source; service families are wired the same way because **`SimulationParameters` carries a single service family**, which the engine already applies to every stage. Per-stage service override is therefore **deferred** (would require a Core/record shape change, explicitly out of scope).
- **Rationale:** the model dropdown is a *convenience* over three real fields the row already had (or needed) — it adds no engine concept. Keeping the parser pure and UI-free makes the grammar viva-defensible and headlessly testable (12 of the 17 new tests are plain `[Fact]`s). Reusing `Servers.Value` rather than introducing a numeric server property preserves the single validation path (`ConfigFieldViewModel`) and the ρ recompute. First-stage wiring is honest given the flat record and is documented rather than silently averaged.
- **Impact:** (+) one-click `M/M/c` shortcuts with the server count set for you; (+) advanced users can still choose families explicitly; (+) Core/Data untouched → the 315-green pre-7B baseline is preserved (App +17 only). (−) **all stages share the first stage's service family** — choosing a different family on stage 2/3 changes the UI but not the engine until per-stage service is modelled (surfaced, not hidden); (−) `Deterministic`/`General` are display-only today (D-127); (−) a duplicate visible label exists — the Model section already has a "Service distribution" dropdown, so a stage's Advanced "Service distribution" can look identical out of context (flagged to the owner; §16.2 labels are otherwise persistent).
- **Alternatives considered:** give `SimulationParameters` a per-stage service-family collection (rejected — Core/record change, out of scope, and the engine has no per-stage override); rename the stage family labels to avoid the collision (not chosen unilaterally — surfaced to the owner; the phase spec named them "Arrival distribution"/"Service distribution"); make the parser return a Core enum (rejected — Core has no `DistributionKind` and strings are already the `SimulationParameters` currency); validate via a typed dropdown-only contract and never throw (rejected — `SearchableDropdown` only commits list items, but the parser still guards direct/typed callers and is unit-tested to throw).

### D-127 — "Deterministic" and "General" are display-only placeholders; the engine still samples exponentially (2026-09-18)

- **Context:** The Kendall shorthand accepts `D` and `G` (`M/D/2`, `D/M/1`, `G/G/1`), but the App's run path only ever selected Exponential before 7B, `DistributionFitterFactory.SupportedNames` = Exponential / Normal / Lognormal / Gamma / Uniform, and the Core engine samples exponentially. A user can now select `M/D/1` or `G/G/1`.
- **Decision:** Treat `Deterministic` and `General` as **parse-and-display placeholders**. `FitsService.Fit` returns a **null** fit report for an unsupported family (no crash, and the Input Analysis widget shows its own empty/degraded state), and the engine continues to sample exponentially. They are offered because the notation grammar requires them and because the dropdown should not silently lie about the model the user typed; they are **not** claimed to change the run. This is recorded as a known limitation, not a bug.
- **Rationale:** implementing a deterministic (constant) sampler and a general/empirical sampler is a Core change and a distribution-fitting project of its own — explicitly out of scope for 7B (owner froze Core). Refusing `D`/`G` in the parser would contradict the notation already presented in CONTEXT §2.2; silently mapping `D`→Exponential would be a correctness lie. Returning `null` from the fit service keeps the "a chart/fit failure never blocks results" G5 posture.
- **Impact:** (+) the full standard notation parses and renders, so a 7C+ stage can light up real samplers without touching the parser; (+) no crash path from an unsupported family; (−) `D`/`G` runs behave like `M` to the engine today — must be stated for the viva and revisited when/if deterministic/general sampling is added.
- **Alternatives considered:** reject `D`/`G` at parse time (rejected — breaks the notation the PRD/CONTEXT present); add Core samplers now (rejected — out of scope, Core frozen); map `D` (mean) to Exponential with a note (rejected — misleading results).

### D-128 — Start button is a completeness gate; supersedes 5d.1's "runnable in principle" contract (7C) — 2026-09-18

- **Decision:** Start is enabled only when the current mode's required inputs are complete and valid. `FitFromData`: a loaded, validated data file **and** every stage has a resolvable μ (fitted or overridden). `EnterManually`: λ valid, every per-stage μ > 0, p_exit in [0,1). While incomplete the button stays disabled and its tooltip names the missing fields. The coordinator's run-time μ refusal is retained as defence in depth and is no longer reachable from the GUI.
- **Rationale:** FR-UI-7 requires disabled controls to explain themselves; an enabled Start that then refuses at run time violates that. The professor's demonstrated flow and the group plan both describe configuring then running; the ρ ≥ 1 stability guard already works this way; and the group plan's Phase 11 acceptance criterion is "Invalid configuration never reaches simulation".
- **Supersedes:** Phase 5d.1 `DefaultConfig_StagesShowNoSourceLabels_StartEnabled` ("an empty configuration is runnable in principle — the per-stage μ refusal surfaces as a clean banner at run time"). That contract is retired from the GUI surface; the affected tests are updated in place, not deleted.
- **Implementation:** `ConfigPanelViewModel.RecomputeBlockingState()` gains per-mode completeness rules (`CollectServerGaps`, `CollectManualModeGaps`, `CollectFitModeGaps`); `StartBlockedMessage` drives the FR-UI-9 `ErrorBanner`. The per-stage μ field is authoritative in `EnterManually` and hidden; `ManualMuPerStage` visibility inverts between modes. Fitted rates win over manual overrides in `FitFromData`.
- **Impact:** (+) Start is a true readiness signal, consistent with FR-UI-7; (−) the coordinator's runtime refusal loses GUI coverage — its unit/CLI tests now carry that load.
- **Alternatives considered:** B′ — keep 5d.1 (Start enabled on an empty config, refuse at run time) and merely improve the banner. Rejected: it leaves an enabled action that cannot succeed and contradicts the group plan's Phase 11 criterion.

### D-129 — Screenshot tests serialize; no async in `[AvaloniaFact]` — 2026-09-18

- **Decision:** The `OpdSimulator.App.Tests` assembly disables xUnit test-collection parallelization (`[assembly: CollectionBehavior(DisableTestParallelization = true)]`), and every screenshot capture goes through a synchronous `HeadlessScreenshot.Capture(window)` helper with bounded retry. No `[AvaloniaFact]` in this project uses `await Task.Delay` or any other yield point.
- **Rationale:** the single Avalonia headless session is process-global; parallel collections race on it and `CaptureRenderedFrame` intermittently returns null for a random window under full-suite load. Awaiting inside a headless fact triggers `Dispatcher.PushFrame`, which Avalonia.Headless 11.3.3 rejects with `System.PlatformNotSupportedException`.
- **Implementation:** `HeadlessScreenshot.Capture` does `UpdateLayout → Dispatcher.UIThread.RunJobs → AvaloniaHeadlessPlatform.ForceRenderTimerTick → CaptureRenderedFrame`, retrying up to 10 times and failing loud (never a blank PNG). All 15 former ad-hoc capture sites across 13 test files now call it. `TestParallelization.cs` carries the assembly attribute.
- **Alternatives considered:** async-pump per test (rejected — `PlatformNotSupportedException` in `HeadlessUnitTestSession.DispatchCore`); leaving the flake as a polish-backlog item (rejected — every remaining phase's gate would be exposed).
- **Impact:** (+) suite is stable (12/12 full-solution runs green at time of commit, previously ~8/10); (+) one helper replaces fifteen ad-hoc capture sites; (−) the App test assembly runs serially, though wall-clock is unchanged (~11 s) at the current size.

### D-130 — Phase 7D: the data preview is extracted into `InputPreviewViewModel`; the shared `DataPreviewTable` control is left untouched (2026-09-18)

- **Context:** Phase 7D (`feat/milestone-7-model-driven`) merges the Simulation tab's "1 · Data" section and the separate "Input Analysis" tab into one **Input** tab, and removes the data-preview widget from the Results panel (AGENTS §19.6 forward note). The preview's column titles, rows, invalid-row map and load-error summary previously lived on `ResultsPanelViewModel`.
- **Decision:** Move those members, unchanged in behaviour, into a new `InputPreviewViewModel` (RULING 1) owned by `InputTabViewModel.Preview`. `SetPreview(DataBindingResult?)` assigns **fresh** collection instances on every load and raises change notifications for the computed surface (`HasValidationIssues`, `HasValidationErrors`, `Severity`, `BannerMessage`, `IssueSummary`, `HasRows`); `Clear()` is `SetPreview(null)`. The `DataPreviewTable` control is **not modified** — its styled properties are reference-typed (`IEnumerable<string>?`, `IEnumerable<IReadOnlyList<string?>>?`, `IReadOnlyDictionary<int,string?>?`, `string?`) and it rebuilds only when a property reference changes, so the VM assigns flat projections rather than an `ObservableCollection` of row view models.
- **Rationale:** the control is shared, tested and virtualised (D-081/D-090); a preview "move" must not become a control rewrite. Keeping the four public properties (column titles, rows, invalid rows, load-error summary) identical means the only changed thing is which view model owns them, so the §16.10 preview contract and its tests carry over. Reference-assignment matches the pre-7D behaviour exactly (no new observable plumbing, no per-row VM allocation for 10,000 rows).
- **Impact:** (+) preview state is now UI-location-independent and has its own focused tests (`Phase7DTests`); (+) the DataPreviewTable contract is provably unchanged; (−) `HasValidationIssues`/`BannerMessage` must be manually re-raised because they are computed properties — always done inside `SetPreview`/`Clear`, which are the only mutators.
- **Alternatives considered:** an `ObservableCollection<PreviewRowViewModel>` projection (rejected — would require changing the shared control's styled property types, risking NFR-10 render/sort timings and the 6C screenshot evidence); leave the preview on `ResultsPanelViewModel` and have the Input tab bind across to it (rejected — defeats the merge; the Results panel must lose the widget); duplicate the control (rejected — AGENTS §16.5 forbids duplicated UI logic).

### D-131 — Phase 7D: tab navigation is a view-model event routed by `MainViewModel` (RULING 2) — 2026-09-18

- **Context:** The Input tab offers "Use for simulation →" (return to the Simulation tab and switch to `FitFromData`) and the config status strip offers "Manage input →" (open the Input tab). A view model cannot touch the `TabControl` directly without breaking MVVM.
- **Decision:** `MainViewModel` exposes `SetSelectedTabIndex(int)` and a `TabSelectionChanged` event. `ConfigPanelViewModel` raises `NavigateToInputTabRequested` (→ index 1); `InputTabViewModel` raises `UseForSimulationRequested` (→ set `SourceMode = FitFromData`, then index 0). `MainWindow.axaml.cs` subscribes to `TabSelectionChanged` and sets `MainTabs.SelectedIndex`. Tab indices are fixed: Simulation = 0, Input = 1, Token Generator = 2, Help = 3.
- **Rationale:** keeps the views thin and the routing logic unit-testable without a window (the events and indices are asserted in `Phase7DTests`); avoids a static/singleton navigation service for a four-tab shell.
- **Impact:** (+) navigation is testable and centralised in one event; (+) the config panel no longer knows about tab controls; (−) the numeric indices are a small implicit contract shared by VM and view — pinned by the `TabIndex_*` tests.
- **Alternatives considered:** an `INavigationService` interface (rejected — over-abstraction for four fixed tabs, AGENTS §2); direct `TabControl` access from `ConfigPanel.axaml.cs` (rejected — couples the panel to the shell it lives in).

### D-132 — Phase 7D: one file picker and one load path for both Upload buttons (RULING 3) — 2026-09-18

- **Context:** After the merge, upload can be triggered from the Input tab ("Upload Data") and from the Simulation tab's status strip. Before 7D each surface had its own picker and load code.
- **Decision:** Both `InputTabViewModel.UploadFileRequested` and `ConfigPanelViewModel.UploadRequested` route to a single `MainViewModel.PickAndLoadDataFileAsync()`, which awaits the shell-supplied `PickDataFileAsync` delegate and applies the chosen path exactly once through `ConfigPanel.ApplyLoadedFile(path)`. The config panel then pushes the analysed `DataBindingResult` to every subscriber via `DataBindingChanged`; `MainViewModel` mirrors it to `InputTab.SetLoadedFile(binding)`. No second picker exists.
- **Rationale:** a single load path is the only way to guarantee the preview, the fit analysis, the config strip and the run all see the same binding; two pickers would let the surfaces diverge (the failure mode the 7D spec exists to remove). `ApplyLoadedFile` already owned analysis + gating; reusing it avoids a parallel loader.
- **Impact:** (+) loading, clearing and mismatch state stay consistent across tabs; (+) the picker is the only OS-failure point and is caught+logged (AGENTS §12.4); (−) the shell must inject `PickDataFileAsync` before an upload can work — done in the `MainWindow` constructor and asserted by `InputTab_UploadRequested_UsesTheSinglePickerPath`.
- **Alternatives considered:** keep a picker in `ConfigPanel.axaml.cs` and have the Input tab call into it (rejected — two code paths, the exact duplication 7D removes); have the Input tab own the picker and the strip call the Input tab (rejected — the strip is a link, not a second picker).

### D-133 — Phase 7D: the D-114 stage-mismatch warning relocates to the Input tab; Sync goes straight to `SyncStagesToData` (RULING 4) — 2026-09-18

- **Context:** The stage-count mismatch warning (D-114) lived inside the Simulation tab's Data section. With the Data section gone, the warning had to move. `ConfigPanelViewModel` previously raised `SyncStagesRequested` so the view could show its confirmation dialog before calling `SyncStagesToData()`.
- **Decision:** The **full** warning (amber banner + "Sync stages from data" / "Keep current stages") now lives in the Input tab below "Use for simulation →". The Simulation tab's status strip shows only a one-line indicator: `"Stages differ from data — see the Input tab."` bound to `ConfigPanelViewModel.HasStageMismatch` plus the "Manage input →" link. `InputTabViewModel.StageMismatchSyncRequested` routes through `MainViewModel` **directly** to `Config.SyncStagesToData()`, dropping the intermediate view-owned confirmation dialog.
- **Rationale:** the mismatch is a property of the loaded data, so its remediation belongs on the data tab (AGENTS §16.12 semantics). One authoritative warning avoids the two-surfaces-force-two-states risk. The old confirm dialog existed only to intercept the config section's own button; the Input tab's warning already states the consequence ("replaces the configured stages"), so a second modal is friction, not safety.
- **Impact:** (+) exactly one full mismatch UI; (+) the Simulation strip keeps the user informed without duplicating actions; (−) the old view-level confirmation for stage-sync is gone (documented deviation from the pre-7D flow); (−) `ConfigPanelViewModel.SyncStagesRequested`/`KeepStageMismatchRequested` remain for compatibility but are no longer raised by the panel's (removed) buttons.
- **Alternatives considered:** keep the full warning on both tabs (rejected — duplication; the AGENTS §16.5 rule and the 7D diff-review check both forbid it); keep the confirmation dialog in the Input tab's code-behind (rejected — re-introduces view logic for a state the VM already describes); demote the warning to the strip only (rejected — the strip has no room for the two actions the user needs).

### D-134 — Phase 7D: tab header 2 is renamed "Input Analysis" → "Input" in place (Q2) — 2026-09-18

- **Context:** The pre-existing Phase 3 shell test asserted the exact four headers, including `"Input Analysis"`. 7D merges the Data section and the Input Analysis tab into one tab, so the header changes while the tab **count and positions** do not.
- **Decision:** Rename the header in place in `MainWindow.axaml` and update `Phase3ShellTests.MainWindow_HasFourTabs_InExpectedOrder` to expect `["Simulation", "Input", "Token Generator", "Help"]`, keeping the test's name, its four-item count, and the three `TabIndex_*` tests. The rename carries an explanatory comment in the test.
- **Rationale:** the tab count is unchanged and the four-tab shell contract still holds; only the label of an existing tab moved. Asserting the new header keeps the shell contract honest, and the added `Phase7DTests.Shell_Tabs_AreSimulationInputTokenHelp` pins it from the 7D side too.
- **Impact:** (+) header text matches the merged tab's purpose; (+) no churn in the shell structure; (−) any doc or screenshot that still says "Input Analysis tab" must be updated — tracked by the TODO polish-backlog row and updated in `AGENTS.md` §19.6/§16.12, `USER_MANUAL.md` and `DEV_LAUNCH.md` in this same change.
- **Alternatives considered:** keep the header "Input Analysis" to avoid touching the test (rejected — the tab now also uploads and previews data, so the name is wrong); rename to "Data & Analysis" (rejected — "Input" is the term the owner uses and the shortest honest label).

### D-135 — Phase 8A: `SimulationResult` retains the RNG-generated inter-arrival and per-stage service samples — 2026-09-18

- **Context:** Phase 8B needs to run a chi-square goodness-of-fit test on the **simulation output** (simulation-verification charts, AGENTS §19.2 Path B). That requires the engine to hand back the raw inter-arrival and service times it drew, which it previously discarded. The engine already retains per-run chart samples (`_stageWaitSamples`, `_stageQueueSeries`) via instance buffers that are released at the end of a run.
- **Decision:** Add two init-only properties to `SimulationResult` — `GeneratedInterArrivalSamples` (`IReadOnlyList<double>`) and `GeneratedServiceSamplesByStage` (`IReadOnlyList<IReadOnlyList<double>>`) — defaulting to `Array.Empty<…>`. Populate them from two new per-run instance buffers (`_generatedInterArrivals`, `_generatedServiceSamples`) that mirror the existing chart-buffer lifecycle: allocated at the top of `RunCore`, appended inside `HandleArrival` (only when the next arrival is actually scheduled) and `StartService` (indexed by `patient.StageIndex`), projected into the result, then released. No existing property, method, or constructor signature changes; the two public overloads of `Run` are untouched in shape.
- **Rationale:** (1) The existing chart-buffer pattern is the codebase's idiom for "record raw per-run values without changing private method signatures" — reusing it keeps the change surgical and reviewable. (2) Retaining only inter-arrival draws that produced a scheduled arrival makes the sample stream the actual arrival-process gaps (N patients → N−1 gaps), which is what a goodness-of-fit test should consume; a draw beyond the window is discarded exactly as before and must not enter the fit. (3) Always recording (no feature flag, no conditional) keeps both `Run` paths converging on the same result shape (AGENTS §19.2); the cost at the 4000-patient × 3-stage scale is ≈ 128 KB, which is acceptable.
- **Impact:** (+) simulation output can now be fitted and chi-square tested (unblocks 8B); (+) the result object is the single convergence point for both config paths; (+) no matrix rework — private helpers unchanged; (−) every `SimulationResult` now carries two extra collections (~128 KB at demo scale); (−) `GeneratedServiceSamplesByStage` must be kept index-aligned with `NetworkTopology.Stages` by every future caller.
- **Alternatives considered:** pass the buffers by `ref` through `HandleArrival`/`StartService` (rejected — changes two private method signatures, wider blast radius than the instance-buffer idiom); record a fixed-size cap or a "record samples" flag (rejected — a flag fragments the result shape across paths and is not needed at demo scale); recompute samples from the trace sink (rejected — trace is optional/level-gated, so it is not a reliable source); write a separate sample log file (rejected — I/O in the hot loop and not a result object).

### D-136 — Phase 8B: output-side chi-square verification is a seventh Results widget built from `SimulationResult`'s retained samples — 2026-09-18

- **Context:** Phase 8A made the engine hand back the raw inter-arrival and per-stage service samples it drew (`SimulationResult.GeneratedInterArrivalSamples` / `GeneratedServiceSamplesByStage`, D-135). Phase 8B turns that data into the **simulation-verification** step of the methodology (Banks; Law & Kelton): test whether the engine's *own output* is consistent with the distribution the user configured. This is distinct from the Input tab's chi-square, which tests whether the MLE fit is a good model of the *historical data* (AGENTS §19.6 / §16.12).
- **Decision:** Add two App-layer types and surface them as a new Results widget. (1) `Services/SimulationVerificationService.cs` — a pure `VerifyAll(result, arrivalFamily, serviceFamilies, α)` that returns one `VerificationReport` per series (inter-arrival + one per `result.StageMetrics`, in stage order) and, per series, runs a single `FitsService.Fit(label, samples, effectiveFamily, α)` and builds the histogram via the existing `InputAnalysisService.BuildHistogram` (reusing the fit's own bins, D-118). (2) `ViewModels/SimulationVerificationViewModel.cs` — empty until a run finishes, `ApplyAsync` preps the reports on a thread-pool thread and builds the LiveCharts controls on the UI thread via `Dispatcher.UIThread.Post`, with the D-119-style generation guard (a newer run supersedes a stale apply). The widget is the seventh key (`simulationVerification`) in `ResultsPanelViewModel`/`WidgetPreferences`, and `MainViewModel`'s run-completion closure calls `ApplyVerification` after `CompleteRun`.
- **Rationale:** (1) Output-side chi-square is the standard model-verification check and completes the two-chi-square story the viva asks about (input modelling vs implementation check). (2) The service deliberately reuses `FitsService`/`InputAnalysisService` rather than adding a second fit/histogram path — one fitter, one binner, consistent verdicts. (3) Verification runs on the engine's retained samples, so it works identically in Path A (fit-from-data) and Path B (manual) — the convergence point is `SimulationResult`, not the config (AGENTS §19.2). (4) Background preparation + UI-thread chart build preserves NFR-6 responsiveness, matching the Input-tab precedent. (5) "Deterministic" and "General" are special-cased honestly: Deterministic skips the test with a note, General is flattened to Exponential with a note (consistent with D-127). Fewer than two samples also yields a note, not a fabricated verdict (AGENTS §12 — fail loud).
- **Impact:** (+) the simulator now demonstrates both input-side and output-side chi-square, with a clear methodological distinction; (+) no Core/Data/Cli change — 8B is App-only on top of 8A; (+) one widget shares the existing chart/report patterns. (−) the Results panel now has seven widgets and the picker/visibility/preferences contract grows by one key; every count-based assertion had to move 6→7 (done in place in `Phase6c6WidgetSelectorTests`/`Phase6c6Screenshots`); (−) a low-arrival run can legitimately leave a downstream stage with too few service samples, so that card renders its explanatory note rather than a histogram (surfaced, not hidden).
- **Alternatives considered:** recompute fits in a new `VerificationFitter` (rejected — duplicates `FitsService` and risks divergent verdicts); a dedicated "Verification" tab (rejected — it is run-derived output, so it belongs on the Results panel per AGENTS §16.12); fold the verdict into the existing chi-square widget (rejected — that widget is data-side/Input; mixing run output into it would violate the semantic split); synchronous apply on completion (rejected — chart construction on the UI thread after a background run can jank the panel).

### D-137 — Phase 8C: the analytical-validation widget is guarded by a steady-state horizon threshold — 2026-09-18

- **Context:** Phase 8C adds the analytical-validation Results widget (FR-STAT-5): it compares simulated per-stage wait/queue length against closed-form M/M/c (Erlang-C) values. The widget's applicability rule originally looked only at the configured distribution families (exponential arrivals/service) and per-stage stability (ρ < 1). The first version of the gate test exposed a real defect in that rule: with the brief's own configuration (λ=0.5, μ 0.8/0.6/0.4, c 1/2/3, p_exit 0.4, seed 42) the comparison reported +127% / +358% / +18% deltas — not because the engine is wrong, but because the GUI's default run is a single **165-minute clinic day**, and M/M/c formulas are **steady-state** results. Measured deltas at the same configuration: 50,000 min → ~5%, 200,000 min → ~1%, with the sign of the error flipping as N grows — i.e. finite-sample noise, not modelling bias.
- **Decision:** Add a third applicability condition — the run's operating time must be at least `AnalyticalValidationService.MinimumSteadyStateMinutes` (**100,000 simulated minutes**, ≈ 70 operating days). `Compare` checks the horizon **before** the family/ρ checks and returns an empty list when it is not met; the widget then shows its explanatory `EmptyMessage` naming all three conditions. The threshold is a fixed, named constant; no per-configuration time-constant heuristic.
- **Rationale:** (1) Comparing a transient run to a steady-state formula is mathematically invalid; a caption does not prevent a reader misreading a table of 100–350% deltas as an engine defect. (2) 100,000 is the conservative midpoint of the measured convergence (50k → ~5%, 200k → ~1%) and is easy to defend orally. (3) A fixed constant avoids a heuristic that would vary per configuration and be hard to justify in the viva. (4) The horizon is read from `SimulationResult.OperatingTimeMinutes` — the elapsed simulated time for a diagnostic/horizon run, and the summed open-day block time for a calendar run — so clinic-day runs are refused exactly as intended. (5) The 5% gate assertion is honoured on the long, uninterrupted `DiagnosticTrace` run it was actually designed for.
- **Impact:** (+) the widget can never display a misleading steady-state comparison; (+) the 5% gate is meaningful; (+) the message explains *why* the widget is hidden, so the user can act (run a long diagnostic). (−) a user who runs the default one-day clinic sees the empty message instead of a table (by design, and explained); (−) the legacy 6C all-widgets screenshot now shows the analytical card in its empty state, so `AssertWidgetsFromRealRun` asserts the empty state there rather than rows (the populated state is covered by `Phase8CValidationTests`).
- **Alternatives considered:** show the widget on every exponential + ρ < 1 run with a "steady state" caveat caption (rejected — a caption does not prevent misreading a table); relax the 5% gate to 10% on the default 10,000-minute run (rejected — the brief mandates 5%, and 10% would still be transient-limited); auto-scale the horizon per configuration via a time-constant heuristic (rejected — indefensible in a viva and non-deterministic across configs).

### D-138 — Phase 8D: `TraceLevel` members renamed (`Minimal/Standard/Detailed/Debug`) as a pure ordinal-preserving relabel — 2026-09-18

- **Context:** The M4 trace feature named its four levels `None`/`Events`/`State`/`Rng`. The names leaked implementation detail (`Rng` is a *verbosity tier*, not a data source; `None` reads as "no trace feature" rather than "no rows rendered") and the brief for the Phase 8D polish pass asked for user-facing level names. The enum's numeric ordinals are load-bearing: `CollectionTraceSink`/`TextWriterTraceSink` compare with `>=` and the CLI/`SimulationCoordinator` parse names, so a reorder would silently change every threshold.
- **Decision:** Rename the four members **without changing their ordinals or comparisons** — `None(0)→Minimal`, `Events(1)→Standard`, `State(2)→Detailed`, `Rng(3)→Debug`. This is a **pure relabel**: every `>=` threshold keeps the same numeric meaning, and `Minimal` continues to collect **no** trace rows (the `CollectionTraceSink.Write` early-return on `_level == TraceLevel.Minimal` is kept). The string tokens become `minimal|standard|detailed|debug` (CLI `--level`, default `detailed`) and the App's `TraceLevels` list `{ Minimal, Standard, Detailed, Debug }` (default `Detailed`); `EffectiveTraceLevel` falls back to `Detailed` when Advanced is off. `TraceLevelFromName` maps MINIMAL/STANDARD/DETAILED/DEBUG and unknown → `Minimal`.
- **Rationale:** (1) No behaviour change means no test rewrite beyond name/token updates and no risk to the M4 golden fixture, so the polish pass cannot regress the trace. (2) The new names describe what the user sees (how much detail) instead of the sink internals. (3) Ordinal preservation is the only way to keep the `>=` comparisons correct while satisfying the rename request; any reorder would have required auditing every sink and parser.
- **Impact:** (+) clearer, viva-defensible level names; (+) `Minimal` is self-documenting as "no rows" rather than "feature absent"; (+) all level tests now assert the public names. (−) a rename touches every reference — `TraceFormatter`, `TextWriterTraceSink`, `CollectionTraceSink`, `SimulationCoordinator`, `TraceCommand`, `ConfigPanelViewModel`, `SimulationParameters` doc, `ConfigPanel.axaml`, `AGENTS.md` §19.2, `DEV_LAUNCH.md` §7.6, `USER_MANUAL.md`, `REQUIREMENTS.md`, `VIVA_ANSWERS.md` and seven test files — but all are mechanical. (−) historical changelog rows that cite the old names are left verbatim as of their date.
- **Alternatives considered:** reorder members to a conventional Verbose→Fatal ascending scale (rejected — silently changes every `>=` threshold and endangers the golden fixture); keep the old names and add display aliases (rejected — two names for one concept); rename `None`→`Off`/`Silent` (rejected — "Minimal" reads better next to the three detail tiers).


### D-139 — Phase 8E: the fitted p_exit = 1.0 refusal is gated on the topology having a downstream stage, and the one-stage routing probability normalises to 0.0 — 2026-09-26

- **Context:** `SimulationCoordinator.ResolveExitProbability` refused **every** run whose resolved `p_exit` was `1.0` with `FittedPExitEqualsOneMessage` ("every row exits after Screening" — the 5-F banner). That message is only true when there *is* a stage after the exit point. `sample_patients.csv` is a single-stage file (only `screening_start`/`screening_end` columns) whose every row departs at Screening, so its fitted p_exit is exactly 1.0 — and the refusal made that canonical single-stage demo file unrunnable. The GUI never showed the cause either: `ConfigPanelViewModel.PExitVisible` is `false` below two stages, so a one-stage user has no `p_exit` control to change and no banner to explain.
- **Decision:** Gate the refusal on the topology — `hasDownstreamStage = parameters.StageNames.Count >= 2` — and refuse only when `exitProbability >= 1.0 && hasDownstreamStage`. For a one-stage network the **routing** probability handed to the engine and to `exitStageIndex` becomes `0.0`; the resolved `p_exit` reported back in the successful `RunOutcome` is unchanged, so the UI still displays the fitted `1.0` that the data supports. The manual-override path and the 2+/3-stage message are untouched.
- **Rationale:** (1) The refusal exists to stop a *nonsense* configuration ("nobody ever reaches a downstream stage"), and a one-stage network cannot be nonsensical in that way — exiting after the only stage is the only possible behaviour. (2) The check lives in the coordinator because that is the one place that sees both the resolved p_exit and the stage count, so CLI callers and tests get the same answer as the GUI. (3) `0.0` rather than `1.0` is passed to the engine because `NetworkTopology`'s constructor requires `exitProbability < 1` — passing 1.0 would throw, and relaxing the Core invariant to accommodate a UI case would weaken a genuine guard. The routing decision is a **no-op** for one stage either way, so `0.0` changes no behaviour, only the value handed over.
- **Implementation details:** `SimulationCoordinator.Run` computes `hasDownstreamStage` once, refuses only for 2+ stages, and derives `routingExitProbability = hasDownstreamStage ? exitProbability : 0.0`, using it for the `NetworkTopology` construction and the `exitStageIndex` ternary. `exitStageIndex` already evaluated to `0` (the only stage) for any p_exit, so it is unchanged in effect. Tests: `Phase8EFixTests.SingleStageNetwork_FittedPExitOne_RunsWithoutRefusal`, `TwoStageNetwork_FittedPExitOne_StillRefused`, `ThreeStageNetwork_FittedPExitOne_StillRefused`.
- **Impact:** (+) the single-stage demo path runs; (+) the refusal still protects every multi-stage clinic; (+) the 5-F banner wording is preserved verbatim, so no existing test or user expectation moved. (−) the refusal is no longer unconditional, so the coordinator's guard depends on `StageNames.Count` being populated — a caller passing an empty stage list would be treated as single-stage; the CLI always builds a non-empty list from the YAML/flags. (−) `SimulationResult` does not expose the topology, so the test asserts observable outcomes (served patients, refusal message) rather than the internal `0.0`.
- **Alternatives considered:** drop the refusal entirely (rejected — it still catches a genuinely broken multi-stage file where every row departs before the doctors); refuse unless the stage names came from data (rejected — the p_exit only ever comes from data or an explicit manual override, and stage provenance is not a meaningful proxy for "is there a downstream stage"); move the check into `ConfigPanelViewModel` (rejected — that would leave the CLI and unit tests able to reach the broken configuration, contradicting §19.7).

### D-140 — Phase 8E: `SearchableDropdown` owns its outside-press closing instead of using `Popup.IsLightDismissEnabled` — 2026-09-26

- **Context:** Bug 3 had two root causes (the filter box doubled as the value display, so opening filtered the list down to the committed item; and the `ListBox` had no `SelectionChanged` handler, so a mouse click never committed). Fixing the second meant the ×-then-pick sequence had to survive the × click. The × lives **outside** the popup, and the popup was `IsLightDismissEnabled="True"` — so the framework tore the popup down underneath the clear handler. The clear's own state changes (nulling `SelectedItem`, resetting the filter, re-marking the list) then raced that teardown, and the committed value came back.
- **Decision:** Set `IsLightDismissEnabled="False"` and let the control close itself: while the popup is open the control hooks its `TopLevel`'s `PointerPressed` and closes on any press whose source is neither `ComboHost` nor the `ItemList`; the hook is removed when the popup closes (`OpenPopup` attaches, `ClosePopup` and the `Popup.Closed` safety net detach). Every programmatic list mutation is now wrapped in `_suppressListCommit` so a teardown-induced `SelectionChanged` is never read as a user choice.
- **Rationale:** (1) The framework's light-dismiss defines "inside" as "inside the overlay that happens to be on top", which is the wrong question for this control — the × is legitimately outside the popup. (2) Hooking the `TopLevel` is required, not stylistic: a press on a sibling control never bubbles *into* this control, so a control-level handler would silently miss every outside click (verified — a sibling press reached a control-level hook in no case during the gate). (3) The blur handlers (`OnFilterLostFocus` / `OnListLostFocus`) were **not** sufficient as a replacement: a press on a non-focusable area in the headless harness left focus where it was, so the popup stayed open forever. The outside-press hook is what actually preserves click-away-to-close.
- **Impact:** (+) "clear, then pick" is deterministic; (+) click-away-to-close is preserved and is now covered by a test (step 4 of `SearchableDropdown_ClearThenSelect_CommitsNewValue`) so the trade cannot silently regress; (+) the commit path can no longer be triggered by Avalonia's internal teardown. (−) the control now owns a behaviour it used to delegate, so the popup no longer closes on a press that lands on neither the field nor the list but also produces no blur (e.g. a press inside a scrollbar of an unrelated overlay) — accepted, and narrower than the bug it fixes. (−) the × press is verified by raising the control's own routed `PointerPressed` rather than a synthesised headless pointer, because the harness routes the translated coordinates to the filter `TextBox`; the real click path needs the owner's interactive confirmation.
- **Alternatives considered:** keep light dismiss and re-open the popup at the end of the clear (rejected — the ordering between the framework's dismiss and the control's handler is not observable in the headless harness, so the fix would have been unverifiable); move the × inside the popup (rejected — it is the field's affordance and must stay on the field); disable light dismiss with no replacement (rejected — that regressed click-away-to-close and was caught in the gate).

### D-141 — Phase 8F: the Fluent system accent is pinned to the brand green via `FluentTheme.Palettes`, not via `SystemAccentColor` resources — 2026-09-26

- **Context:** The CollapsibleSection header title area rendered **blue** on one machine and **orange** on another — the same build. Avalonia's Fluent theme asks the OS for an accent colour and derives its highlight brushes from it, so the UI inherited the desktop's accent. `RequestedThemeVariant="Light"` does not disable that lookup. This is a theme-integrity bug under AGENTS §16.3 ("reviewers must be able to change one file to restyle the entire app") and it also breaks the §16.7 promise that focus indication is consistent.
- **Decision:** At startup, `App.PinSystemAccentToBrand` sets `FluentTheme.Palettes[Light|Dark].Accent` to the app's `ColorBrandGreen`, read from Theme.axaml. Existing palette entries are mutated in place rather than replaced.
- **Rationale:** The prescribed fix — declaring `<Color x:Key="SystemAccentColor">…` (and `…Light1/2/3`, `…Dark1/2/3`) in Theme.axaml — **cannot work on this stack, and the tests prove it rather than assuming it.** Measured on Avalonia 11.3.3: (a) no `SystemAccentColor` resource exists or is consulted — `Application.Resources.TryGetResource("SystemAccentColor")` misses, and `FluentTheme` exposes no such key; (b) the resource that actually drives the highlight is `SystemControlHighlightAccentBrush`, which resolved to `#0078D7` (the machine accent) with no override in place; (c) assigning `Palettes[Light] = new ColorPaletteResources { Accent = … }` changes that brush to the injected colour. The loose-key approach would have looked correct in the source and left the UI blue. Two further facts shaped the implementation: `Palettes` **rejects `ThemeVariant.Default`** with "only supports Light and Dark variants" (caught by the gate, not by inspection), and `ColorPaletteResources` exposes a single `Accent` knob — there is no Light1/Dark1 ladder to populate as the brief assumed.
- **Implementation details:** `App.Initialize` calls the method right after `AvaloniaXamlLoader.Load`, so the `FluentTheme` is in `Styles` and Theme.axaml is in `Resources`. The colour is read via `Resources.TryGetResource("ColorBrandGreen")` rather than hardcoded, keeping the hex in exactly one file (§16.3). Both skip paths log a warning rather than failing silently (§12.4). **Safety was measured, not assumed:** injecting an Accent-only palette entry changed exactly **1 of 25** probed Fluent brush resources (the accent) and left the other 24 — button, text, tooltip, checkbox, combobox backgrounds and foregrounds — byte-identical, so the override cannot silently wreck the rest of the theme. Tests: `ThemeAccent_IsBrandGreen_NotSystemDefault` (asserts the brush is brand green, is *not* `#0078D7`, and that both Light and Dark are pinned — and asserts `SystemAccentColor` does *not* exist, so nobody re-attempts the broken fix) and `CollapsibleSectionHeader_Focused_StaysBrandGreen` (Tab-focused header: title and chevron on-brand, bar still brand green, accent still brand green).
- **Impact:** (+) the UI is now identical on every machine, which is the actual requirement; (+) a future Avalonia upgrade that seeds non-accent palette values keeps them, because an existing entry is mutated rather than replaced; (+) the hex stays in Theme.axaml. (−) the override is applied in code rather than declaratively in XAML, so a reader looking only at Theme.axaml will not see the accent pin — mitigated by the XML doc and this entry. (−) it depends on `ColorPaletteResources.Accent` remaining the accent source in future versions; a Fluent major upgrade could move the knob, and the two tests would fail loudly rather than silently regress. (−) The CollapsibleSection header binds no accent brush at all (its title/chevron are `BrushTextOnBrand` on a `BrushBrandGreen` bar), so the brief's "replace any SystemControlHighlightAccent binding" instruction had nothing to replace — the blue came from the Fluent-styled `ToggleButton`'s own focus/checked visuals, which is why fixing the palette (not the control) was the correct level of intervention.
- **Alternatives considered:** declare the loose `SystemAccentColor`/`…Light1/2/3`/`…Dark1/2/3` keys as prescribed (rejected — measured to be inert on 11.3.3; it would have shipped as a plausible-looking no-op); restyle the CollapsibleSection header's `ToggleButton` with an explicit local theme (rejected — treats the symptom, leaves every other accent-derived control machine-coloured, and duplicates Fluent's internals); set `AccentBaseColor` (rejected — not a key 11.3.3 consults); pin per-control brushes across the app (rejected — the opposite of §16.3's single-theme-file rule).

### D-142 — Phase 8F: the config panel's padding moves off the `ScrollViewer` onto a content `Border`, plus a token-sized scroll buffer — 2026-09-26

- **Context:** The last config section (§ Advanced, containing the Random seed field) could not be scrolled fully into view; its bottom edge was clipped by the pinned `PinnedFooterBar`. The naive reading — "add bottom padding to the ScrollViewer" — is what the panel already had, and it demonstrably did not work.
- **Decision:** Remove `Padding` from the `ScrollViewer`, wrap its content StackPanel in a `Border` carrying `Padding="{DynamicResource ThicknessWindowPadding}"`, and add a trailing transparent `Border` of `Height="{DynamicResource SpaceL}"` as the scroll buffer.
- **Rationale:** Measured on the real panel: with `Padding` on the ScrollViewer, `Extent.Height` came out **2962** while the content's own height was **2994** — exactly `content − 2×padding`. The ScrollViewer's padding is therefore *not* part of the scrollable extent, and its bottom padding is dead space the user can never scroll to. That is the bug, and it also means a taller spacer alone can never fix it: the first attempt added a 24 px spacer and the last section still ended 8 px below the viewport bottom, because the content is arranged clamped to the short extent. `Border.Padding` **is** part of the desired size, so it scrolls. After the change `Extent` is 3026 (= 2994 + 32) and, at maximum scroll, the content bottom lands exactly on the viewport bottom with the last section's bottom edge 56 px clear (24 spacer + 16 padding + 16 window padding). `RowDefinitions="*,Auto,Auto"` was already correct (ScrollViewer `*`, ErrorBanner `Auto`, footer `Auto`) and was left alone.
- **Implementation details:** The buffer is a real element inside the scrollable content and sits inside the content padding, so it extends the extent. Both the padding and the buffer reference existing tokens, so the fix restyles with the theme (§16.3). A `StackPanel` cannot host the padding directly — Avalonia's `Panel` has no `Padding` property, which is why a `Border` wrapper is used. Test: `ConfigPanel_ScrollToBottom_LastSectionFullyVisible` asserts the content genuinely overflows (precondition), then scrolls to the true maximum and asserts the viewport ends at or above the footer, the last section's bottom is inside the viewport, and the buffer's height equals the `SpaceL` token rather than a hard-coded number.
- **Impact:** (+) the whole last section, Random seed included, is reachable; (+) the buffer is token-driven, so a future spacing change moves it; (+) the panel's visual inset is unchanged, because the same padding value simply moved. (−) one extra `Border` in the visual tree, and any test that located the scroller by `s.Content is StackPanel` had to be updated — `Phase5dScreenshot` did, and it now locates the scroller by the sections it contains, which is what the test actually meant. (−) a screenshot test elsewhere could still assert the old padding geometry; the full suite was run to confirm none does.
- **Alternatives considered:** raise the `ScrollViewer`'s bottom padding (rejected — proven unreachable, it is not in the extent); add a `Margin` to the last `CollapsibleSection` (rejected — a margin token is 24 on all four sides, so it would indent the last section out of alignment with its siblings); grow the spacer until it over-corrects (rejected — it gets clamped away; the measured overshoot does not shrink with a bigger spacer); shorten the footer or drop the pin (rejected — §16.2 requires the primary action pinned and always visible).

### D-143 — Phase 8F: `StageRow`'s model notation and server count are kept in sync both ways behind one re-entrancy guard — 2026-09-26

- **Context:** Choosing M/M/2 set Servers to 2, but typing 3 into Servers left the Model dropdown still reading M/M/2 — two fields disagreeing, with nothing telling the user which one the run would use.
- **Decision:** `Servers.ValueChanged` rewrites the trailing number of the notation, and `OnSelectedModelChanged` writes the server count, both behind a single `_suppressModelServerSync` guard set with `try/finally`.
- **Rationale:** The two properties notify each other, so without the guard a write to one re-enters the other. The supplied sketch assumed `Servers` was an `[ObservableProperty] int` with a generated `OnServersChanged(int)` partial hook; it is actually a get-only `ConfigFieldViewModel` whose `Value` is a `string`, so the hook is an explicit subscription to its `ValueChanged` event — the same event the ρ summary already uses. Two further adaptations were required, both found by the gate rather than by inspection: (1) the sketch's reverse sync would append the raw number, so typing 9 would fabricate "M/M/9", which is not in `StandardModels` and makes the next `ModelNotationParser.Parse` **throw out of a property setter**; the sync now only writes a value present in `StandardModels`, leaving the inline field error to own the invalid case. (2) `Parse` throws on malformed input, so `OnSelectedModelChanged` now catches `ArgumentException` and logs a warning rather than letting a bad value crash a run from a plain field edit.
- **Implementation details:** `OnServersValueChanged` returns early when the guard is set or `UseAdvancedSetup` is on (mirroring the existing early return in the forward direction), requires a whole count ≥ 1, rebuilds the notation from the substring up to the last `/`, and skips the write when the result is not a listed model or is unchanged. `OnSelectedModelChanged` wraps only its `Servers` write in the guard. Tests: `StageRow_ServersChanged_UpdatesModelNotation`, `StageRow_ModelChanged_UpdatesServers`, `StageRow_SyncIsNotReentrant` (asserts one user edit yields exactly one notation change and one field write, then that re-applying identical values raises nothing at all — the settle proof), and `StageRow_ServersOutsideNotationRange_LeavesModelAlone` (`""`, `0`, `-1`, `abc`, `9` all leave the notation intact and the row still usable).
- **Impact:** (+) the two fields can no longer disagree; (+) a server count outside the notation's 1–5 range can no longer crash the VM; (+) the guard is released even if a parse throws, so one bad value cannot permanently freeze the row's sync. (−) the guard is a plain bool rather than a counter, which is sufficient for a strictly two-party sync but would not be for a cycle of three; noted rather than over-engineered. (−) `Servers` being a `ConfigFieldViewModel` means the sync sees every keystroke, so a half-typed value such as "1" while typing "12" briefly rewrites the notation to M/M/1; that is harmless because the field's own blur validation owns the final value, and 12 is out of range so the last write is skipped.
- **Alternatives considered:** add `TryParse` to `ModelNotationParser` (rejected — Phase 8F rules forbid touching that file, and it was unnecessary: the sync needs the prefix substring, not a full parse); re-parse the notation and compare `ServerCount` instead of rebuilding the string (rejected — equivalent, and rebuilding keeps the user's family letters verbatim); debounce the sync until blur (rejected — the user asked for live agreement, and blur is too late to explain a mismatch that was visible while typing).

### D-144 — Phase 8G: six `IDistributionSampler` families over MathNet.Numerics 5.0.0, with a `System.Random` adapter to preserve the project's `IRandomSource` — 2026-09-26

- **Context:** Phase 8G adds a sampler per distribution family behind one small interface, so the engine never branches per family. Two library-level surprises were found by **measuring the installed assembly before writing any sampler**, and both would have produced silently wrong output rather than a compile error.
- **Decision:** `IDistributionSampler` / `DistributionFamily` / `DistributionSpec` exactly as briefed. Normal, Lognormal, Gamma and Uniform delegate to MathNet; Exponential uses the inverse-CDF transform already used by the legacy `ExponentialSampler`; Deterministic is hand-rolled. All MathNet-backed samplers receive the project's `IRandomSource` through a new `MathNetRandomAdapter : System.Random`. Validation lives in `DistributionSamplerFactory`. The new class is `ExponentialDistributionSampler` (owner ruling, replacing the briefed `ExponentialSamplerV2`).
- **Rationale (measured, not assumed):**
  1. **No package was needed.** `dotnet list src/OpdSimulator.Core package` shows `MathNet.Numerics 5.0.0` **already referenced by Core** (and by Data), so "Core additions only" was satisfied without touching a csproj.
  2. **The briefed adapter cannot be built as written.** `MathNet.Numerics.Random.IRandomSource` **does not exist in 5.0.0** — confirmed by reflection over the loaded assembly. All five family constructors take `System.Random` (`Normal(mean, sd, random)`, etc.); the `IRandomSource` overloads are the 4.x API. So "wrap the source in a thin adapter that exposes `double NextDouble()`" has nothing to attach to. The intent is still achievable because **all 10 `System.Random` instance methods are `virtual` on net8.0** (`Next`, `Next(int)`, `Next(int,int)`, `NextBytes(byte[])`, `NextBytes(Span<byte>)`, `NextDouble`, `NextInt64()`, `NextInt64(long)`, `NextInt64(long,long)`, `NextSingle`), so the adapter overrides every one of them and forwards to `IRandomSource.NextDouble()`.
  3. **A forgotten override is a silent reproducibility bug,** because the base `Random` would keep drawing from its own state while the project source advanced — the sequence would still *look* plausible in a 5% statistical band. `MathNetRandomAdapter_DelegatesEveryOverriddenMethodToSource` therefore drives all ten overrides against a scripted source returning 0.75 (a value base state would not produce) and asserts both the derived value and the running draw count. **Mutation-verified:** reverting `NextSingle` to `base.NextSingle()` makes the test fail (0.726 vs 0.75), then restored.
  4. **MathNet's `Gamma` is rate-parameterised, not scale.** Measured: `Gamma(4, 2)` reports **Mean 2, Variance 1** (α/β, α/β²) — not 8 and 16. Wiring the briefed scale θ straight through would have returned a mean of k/θ and a variance of k/θ² while every test still looked plausible. `GammaSampler` converts with `beta = 1/θ`, keeping the public contract scale-based (mean k·θ, variance k·θ²). `Gamma_MeanIsShapeTimesScale_NotShapeDividedByScale` pins the exact pitfall, and Exponential remains the k=1 special case as a cross-check.
  5. **Two parameterisations were verified as the brief assumed** (my first probe's "expected" values were my own arithmetic slip, not a MathNet defect): `ContinuousUniform(2, 10)` → mean 6, variance 64/12; `LogNormal(0, 1)` → mean e^0.5, variance (e−1)e.
  6. **`NextDouble(double)` and `NextBoolean()` exist on `Random` but are not `virtual`,** so they cannot be forwarded; a hypothetical call would read base state. A constant base seed of 0 is supplied purely as a determinism backstop. The five families used here only call `NextDouble()`, so base state is never consulted in practice.
- **Implementation details:** Each sampler is `sealed`, takes `IRandomSource` first, and exposes the exact five members of the interface. Lognormal takes the mean and sd **of X** and derives MathNet's (μ, σ) via σ² = ln(1 + (StdDev/Mean)²), μ = ln(Mean) − σ²/2; the −σ²/2 term is the one that is easy to omit and would shift the distribution off its stated mean. Deterministic accepts `IRandomSource` for factory-signature uniformity but never reads it, and its `Pdf` is a unit mass (`+∞` at the mean, 0 elsewhere) with variance 0 — a degenerate law, not a continuous density. Factory validation rejects a spec **before** constructing anything and names the offending field (e.g. `"Normal distribution requires StdDev > 0."`, `"Gamma distribution requires Shape > 0."`). One validation rule was **added beyond the briefed table**: Lognormal also requires `Mean > 0`, because the constructor needs `ln(Mean)` and a non-positive mean would otherwise yield a silent NaN. Gamma's shape/scale, and Uniform's Min/Max, are validated per the briefed rules.
- **Impact:** (+) one seed still controls the entire run end to end — the samplers never touch `System.Random` directly, so the "all samplers take `IRandomSource`" contract holds even though MathNet demands a `Random`; (+) pdf/cdf come from the same library object that produces the draws, so the analytics cannot drift from the sampling; (+) the delegation test is the alarm for any future override removal. (−) `ExponentialDistributionSampler` and the legacy `ExponentialSampler` now coexist in the same namespace, describing the same distribution with different APIs. This is deliberate and **interim**: the new class implements the interface and the old one does not, so 8H migrates callers and retires the legacy class. Exponential is the one family where the duplication could have been avoided by wrapping the old class, but the old class's `Sample(double rate)` signature is rate-based and would have needed a shim anyway, so the transform is duplicated instead to keep the 8H migration a pure drop-in — the sequence for a given seed is identical to the legacy sampler's. (−) the adapter is coupled to MathNet 5.x's `System.Random`-based API; a future MathNet major that reintroduces its own `IRandomSource` would make the adapter redundant (harmless) but a MathNet 6 that dropped the `Random` overloads would break it loudly at compile time, not silently. (−) the samplers are not yet consumed by anything; wiring them into `Engine` is 8H, so this phase adds code that is currently reachable only from tests.
- **Alternatives considered:** hand-roll all six families (rejected — MathNet is already a dependency and is the library the course expects; hand-rolling Normal/Gamma risks exactly the parameterisation mistakes this decision documents); seed a private `System.Random` per sampler from the spec seed (rejected — it would satisfy MathNet but bypass `IRandomSource`, breaking the one-seed-controls-the-run contract and the "no direct `System.Random`" rule, and reproducibility would depend on MathNet's internals); use the 4.x-style `MathNet.Numerics.Random.IRandomSource` (rejected — the type is absent from 5.0.0, verified by reflection); name the new class `ExponentialSamplerV2` (rejected by owner in favour of `ExponentialDistributionSampler`, which says what it is rather than which revision); put validation only in the sampler constructors (rejected — the brief requires the message to name the spec field, which is the factory's job, and rejecting before construction keeps a bad spec from half-initialising anything); have `LognormalSampler` expose MathNet's μ/σ instead of mean/sd (rejected — the caller thinks in the units it measured, and CONTEXT's fitted data is in minutes).

### D-145 — Phase 8H: `GeneralDistributionFitter` selects a family by AIC over the existing Data fitters; Deterministic is excluded, and Data now references Core — 2026-09-26

- **Context:** Phase 8G landed six samplers and a `DistributionFamily` enum in Core but nothing chose a family from data — G/G/1's auto-fit path did not exist. 8H adds it. The phase also had to resolve a **dependency inversion discovered by the 8H.0 survey**: Core and Data were sibling leaf projects with **zero project references in either direction**, so 8H's mandated fit-result records (Core `DistributionFamily`/`DistributionSpec` inside Data) could not compile.
- **Decision:** Four rulings, all owner-confirmed. (1) Add `Data → Core` as a single `ProjectReference`; orchestration of a fit into a run stays in App, and the Engine never calls the fitter. (2) Bridge Data's family *names* to Core's family *enum* privately inside the fitter; `IDistributionFitter.Name` is untouched. (3) 8H.1 skipped — no duplicate enum exists. (4) 8H.4 skipped — `ChiSquareResult.Expected` already exposes the array.
- **Rationale:**
  - **The missing reference was a documentation/implementation gap, not a new direction.** AGENTS §4 already describes Data as depending on Core; the csproj simply never expressed it. Core still references no projects, so the added edge creates **no cycle** — verified by a clean Release build of all four projects. Without it, `DistributionFitResult` cannot name a Core type at all.
  - **The Engine must not call the fitter.** Core cannot reference Data, so an Engine-side auto-fit would need the opposite edge and close the cycle. App and Cli already reference both projects and `App/Services/FitsService.cs` already consumes `OpdSimulator.Data.Fitting`, so App is the existing bridge: fit → `DistributionSpec` → engine configuration. `Data.Tests` reached Core **transitively** through Data, so no test-project change was needed either.
  - **No MLE was reimplemented.** All five families go through the existing `IDistributionFitter`s, discovered from `DistributionFitterFactory.SupportedNames` rather than a second hand-written list, so a family added there is picked up automatically. The fitters already return `LogLikelihood`, and `FittedDistribution` already computes `AIC = 2·parameters.Count − 2·LL` where `parameters.Count` equals the k used here (Exponential 1, the rest 2) — so AIC is recomputed from an explicit k for auditability and agrees with `FittedDistribution.AIC` for all five families. **BIC existed nowhere in the solution** and is new (`k·ln n − 2·ln L`).
  - **Deterministic is excluded because it cannot be a finding.** A constant series fits a degenerate distribution perfectly, so offering it would let the "best-fitting family" report a user's choice rather than a property of the data. It remains available as an explicit user selection.
  - **Gamma's method-of-moments penalty was measured, not assumed.** `GammaFitter` is MoM, not MLE, so Gamma's likelihood is not maximised and AIC penalises it slightly. Tested first, as instructed: on 5,000 Gamma(k=2, θ=1.5) samples drawn through the 8G sampler, **Gamma wins outright with a 394.6 AIC margin** over the runner-up (Lognormal), and its chi-square p-value is 0.1234. The margin is far outside the 5-point "top-2" and 15-point "stop" thresholds, so **MoM is kept and `GammaFitter` was not touched.**
  - **The `< 5` expected-bin-count rule was kept literally, and its firing band measured.** `ChiSquareTest` bins by equal probability, so every bin expects exactly n/bins and the minimum is that same number; with `bins = clamp(ceil(√n), 5, 20)` the rule fires at **n ∈ {20…24}** (n/5 < 5) and **n ∈ {26…29}** (n/6 < 5), while n = 25 and n = 30 land on exactly 5.0 and survive. Two tests pin both sides of that boundary, because "n ≥ 20" therefore does **not** imply a usable fit — a real property of the binning rule, not a defect.
  - **Nothing throws for bad data.** `IDistributionFitter.Fit` and `ChiSquareTest.Run` both throw on unusable input (four distinct cases between them); every throw is caught and reported as a rejected candidate carrying the original message. A null, empty or short sample set yields an all-rejected result rather than an exception.
- **Implementation details:** `ToSpec` is the translation layer between two different parameterisations, and both directions are the D-144 trap in reverse: the fitters report MathNet's **shape–rate** for Gamma (the spec carries `scale = 1/rate`), and MathNet's **(μ, σ)** for Lognormal, which are the mean and sd of *ln X*, so they are converted back to the mean and sd *of X* that Core's `LognormalSampler` expects (E[X] = e^(μ+σ²/2), Var[X] = (e^σ²−1)·e^(2μ+σ²)). Ranking is lowest AIC, then lowest BIC, then highest chi-square p-value. Rejections are split in two: a candidate rejected **before** fitting carries a placeholder `Spec` with `Mean = NaN` (never 0, which would look like an estimate), while a candidate rejected **after** a successful fit keeps its real parameters, likelihood, AIC, BIC and chi-square — otherwise the caller could not see that a family out-scored the winner on likelihood and was dropped only for a 4-per-bin chi-square. Non-finite fitted parameters are rejected rather than allowed to propagate into a sampler. Tests (13): five synthetic-family recoveries that assert both the AIC ranking **and** that the winner passes its own chi-square at α=0.05; the `< 20` guard; the `< 5` boundary at n=20 (rejected) and n=25 (survives); candidate list and order; AIC/BIC finiteness; a manual AIC/BIC recomputation agreeing to 1e-6; and the NaN-placeholder contract. All synthetic samples come from the 8G Core samplers at seed 42, so every assertion is deterministic.
- **Impact:** (+) G/G/1's auto-fit path exists and is unit-tested against all five families; (+) nothing existing was rewritten — the fitters, `ChiSquareTest`, `BinSelector`, `FittedDistribution` and `ChiSquareResult` are all untouched; (+) `Expected.Min()` is the whole of 8H.4, so `ChiSquareResult` needed no new field; (+) one architectural edge now matches what AGENTS §4 always claimed. (−) **Data now carries a dependency on Core**, so Data can no longer be compiled or reasoned about in isolation, and a future need for the Engine to consume a fit directly would require a redesign (a shared leaf project, or moving the fitter into Core) rather than another project reference. (−) family identity is still a string in Data's public surface (`IDistributionFitter.Name`, consumed by App's `FitsService` and Cli's `FitCommand`) and an enum in Core's; `ToFamily` is the single bridge, but the two vocabularies are still both public and could drift if a fitter is renamed. Not fixed in 8H because the fix would touch App and Cli, which the phase forbids. (−) the winner is chosen by AIC alone; a candidate whose chi-square *rejects* the fit (p < α) is not disqualified, because the brief specified rejection only on the `< 5` rule. In practice all five recovery winners pass their own chi-square, but a real dataset could in principle be won by a family its own test rejects. (−) **Gamma vs Exponential is a genuinely close call on exponential data**: on 5,000 exponential samples the margin is only **1.87 AIC** (24054.5 vs Gamma's 24056.4), because Gamma with k≈1 is nearly exponential. The test passes deterministically at seed 42, but that specific recovery has little headroom and should not be read as robust.
- **Alternatives considered:** put the fitter in Core so the Engine could call it (rejected — needs Core→Data *and* the mandated records need Data→Core, so it is a cycle; also inverts AGENTS §4's layering); extract a shared leaf project for `DistributionFamily`/`DistributionSpec` (rejected — relocates the types 8G just landed and still does not let the Engine call the fitter); change `IDistributionFitter.Name` to return the enum (rejected — it is public and consumed by App and Cli, which 8H forbids touching); add a `BIC` property to `FittedDistribution` (rejected — the fitter does not know n's weighting choice, and BIC is computed here from `LogLikelihood` + `SampleSize` without touching an existing type); let a chi-square rejection disqualify a candidate (rejected — not in the brief, and it would conflate "cannot validate" with "validated and refused"); upgrade `GammaFitter` from MoM to MLE (rejected — unnecessary, Gamma wins by 394.6 AIC as measured, and changing an existing fitter mid-phase was explicitly out of bounds).

### D-146 — Phase 8I: `StageSpec` gains an optional `DistributionSpec`; the Engine builds one sampler per stage; the exponential path is held to `-ln(U)/λ` so the RNG stream is unchanged — 2026-09-26

- **Context:** Phase 8G gave Core six samplers and 8H made the Data layer able to *choose* a family, but nothing consumed a choice. `Engine.cs` held a single `private readonly ExponentialSampler _serviceSampler` shared by every stage, so a `StageSpec` could not describe anything except M/M/c no matter what the UI or the fitter said. 8I makes per-stage families real, backward-compatibly.
- **Decision:** Three parts. (1) `StageSpec` takes an **optional** fourth constructor argument `DistributionSpec? serviceDistribution = null`, exposed as a nullable `ServiceDistribution` property, plus a computed `EffectiveServiceDistribution` that falls back to `Exponential` with mean `1/ServiceRate`. (2) The Engine builds `IDistributionSampler[]` once per run from `topology.StageSpecs.Select(s => DistributionSamplerFactory.Create(s.EffectiveServiceDistribution, _random))` and draws stage service times from `_serviceSamplers[patient.StageIndex]`. (3) `ExponentialDistributionSampler` is **required** to keep the `-ln(U)/λ` inverse-CDF and one-`NextDouble` pattern, and it already did — so the mandated change was verified, not made.
- **Rationale:**
  - **Optional, not a required parameter, is the whole backward-compatibility story.** All five pre-8I construction sites — `NetworkTopology.cs:138` (Core), `SimulateDataCommand.cs:208`, `SimulateNetworkCommand.cs:172`, `TraceCommand.cs:155` (Cli) and `SimulationCoordinator.cs:200` (App) — pass three arguments. A fourth optional parameter leaves every one of them compiling *and* semantically identical: they get the exponential fallback, which is exactly the model they were already running. A survey for positional `Deconstruct` usage found **none**, so no call site needed updating for arity.
  - **`StageSpec` was deliberately NOT converted to a positional record,** although the phase brief showed it that way. A positional record takes PascalCase parameters (`ServerCount`, `ServiceRate`), which would have broken the ~20 named-argument call sites of the form `new StageSpec("Reception", serverCount: 1, serviceRate: 10.0)` in `EngineTests.cs` and `NetworkTopologyTests.cs`, and those files are outside 8I's declared file set. The existing explicit-constructor shape was kept and the optional parameter appended: same capability, same intent, zero call-site churn, one file touched. The record's validation (non-empty name, `c ≥ 1`, `μ > 0`) is preserved verbatim. `ServiceRate` is **kept** because it is not merely a fallback input — `NetworkTopology.RhoFor` computes the `ρ = λ/(c·μ)` stability check from it, so a stage with a deterministic service time must still declare a consistent rate (mean 5 min ⇒ `ServiceRate = 0.2`) or the analytical check would describe a different model than the one simulated.
  - **The exponential RNG stream was treated as a contract, and verified rather than assumed.** The 8H golden values and every recorded trace depend on the exact draw sequence, so before editing the Engine the pre-8I output of a three-stage M/M/c run (λ=3; c=1/μ=10, c=2/μ=4, c=3/μ=1.6; seed 42; horizon 10000) was captured and compared after. `git stash` produced the pre-8I build, and the two outputs are identical across ~2.36 million characters of round-trip (`"R"`) formatted values — all 30,015 service draws of all three stages, all 30,014 inter-arrivals, and every aggregate total. Building the samplers consumes **no** draws (the factory only validates the spec), and each exponential draw consumes exactly one `NextDouble()`, so the stream is untouched. All 108 pre-existing Core tests pass unchanged, including the D-054 guard (`served = 29892`, `wait = 0.724`).
  - **Known imprecision, measured rather than glossed over:** the fallback derives the sampler's rate as `1/mean` where `mean = 1/ServiceRate`, so the rate actually used is `1/(1/μ)`, which is **not** always bit-equal to `μ` — about **13.7 %** of arbitrary doubles fail that round trip, though every rate in the existing fixtures (10, 4, 1.6, 1.5, 1, 0.8, 0.5, 6) is exact and so is unaffected. Consequences are bounded: a given configuration remains fully deterministic either way, so no reproducibility guarantee is broken; what can differ is a service time from a non-round-trip μ by one ulp versus a trace generated before 8I. It is recorded here rather than engineered away, because removing it would mean giving the exponential sampler a rate-based entry point and undoing the mean-based public parameterisation fixed in 8G.
  - **Inter-arrivals were left exponential on purpose.** The arrival process is M/M/c by definition; 8I changes the service side only. `_interarrivalSampler` is untouched.
  - **The shared `_serviceSampler` field was deleted, not left dangling** — an assigned-but-unused private field is CS0414 and would have breached the 0-warning gate. Its constructor call drew nothing, so removing it does not shift the stream.
  - **`_serviceSamplers` is released alongside the other per-run buffers** so a later run cannot inherit a stage's samplers, consistent with NFR-4's no-leakage rule.
- **Implementation details:** `StartService` indexes by `patient.StageIndex` rather than the local `stage` so the dispatch stays correct on the post-screening routing path as well. Samplers are built once per run, not per draw. Tests (6): the exponential default and the explicit-spec override of `EffectiveServiceDistribution`; a single-stage M/D/1 run asserting every recorded service time equals 5.0; zero standard deviation with a control proving an exponential stage on the same setup *does* spread, so the zero is caused by determinism and not by an empty sample list; a heterogeneous M/M/1 + M/D/2 + M/M/3 run over 10,000 minutes asserting all three stages served patients and that only the middle one is variance-free; and the byte-identity guard, which pins the pre-8I FNV-1a digests of all 30,015 service draws per stage plus the inter-arrival stream, and additionally proves that naming `Exponential` explicitly with mean `1/μ` yields the identical stream to naming nothing. The digests fold the raw little-endian bytes of each double, so a one-ulp change anywhere in ~30,000 draws would break them; a sum would not, because it discards exactly the low bits that make this a byte-level check.
- **Impact:** (+) a stage can now be M/M/c, M/D/c, M/G/c, M/E₂/c, M/L/c or M/U/c, and several can be mixed in one network — the phase's goal. (+) Zero existing call site changed, and the exponential path is proven bit-identical rather than asserted to be. (+) The homogeneity bug the fitter's per-family output would have hit is now impossible to reach through the Engine. (−) **The UI cannot reach any of this yet:** `SimulationCoordinator` still builds every `StageSpec` with three arguments, so in the running application every stage is still M/M/c. Wiring `SimulationParameters` and the stage rows to pass distributions is 8J, and was out of scope here. (−) `ServiceRate` and `ServiceDistribution` can now disagree, and nothing validates the relationship; correctness is the caller's responsibility, and a stage declaring mean 5 with `ServiceRate = 4.0` would pass the `ρ` check while running a different model than the rate implies. A cross-field validation is a candidate for 8J, when the UI starts producing these values. (−) A deterministic stage consumes **zero** RNG draws, so it desynchronises the stream relative to an exponential stage on the same seed; this is correct (they are different models) but means deterministic and exponential runs are not comparable draw-for-draw, which cost one wrong assertion while writing the tests. (−) The 1-ulp rate round-trip described above.
- **Alternatives considered:** convert `StageSpec` to a positional record (rejected — breaks ~20 named-argument call sites outside the phase's file set, and makes properties `init`-only, widening the public API for no gain); add a separate `StageSpec.WithDistribution(...)` factory instead of an optional parameter (rejected — leaves two construction paths and keeps the 3-arg one easy to reach by accident, whereas an optional parameter makes the fast path the *only* path); let `StageSpec` build its own sampler (rejected — a spec is a value object and must not hold an RNG reference, and it would spread sampler construction across callers instead of one place in the Engine); keep one shared sampler and switch family per draw (rejected — per-family samplers may hold cached state, and rebuilding per draw would also make the draw count family-dependent in a way that is much harder to reason about); route the exponential fallback through the legacy `ExponentialSampler` to avoid the `1/(1/μ)` round trip (rejected — forks the exponential path in two, guaranteeing they drift, which is the opposite of what this phase is for); reject a `ServiceDistribution` whose implied mean disagrees with `1/ServiceRate` (deferred — correct in principle, but it would reject legitimate variance-reducing fits whose mean is not exactly `1/μ`, and the right threshold is a modelling question for 8J).

### D-147 — Phase 8J: `SimulationParameters` carries per-stage `ServiceFamilies` + `ServiceRates`; the coordinator passes μ through unchanged; a DEBUG-only invariant ties a spec's mean to its rate — 2026-09-26

- **Context:** D-146 gave Core the ability to describe a stage as something other than M/M/c and proved the exponential path byte-identical, but it ended with the feature unreachable: `SimulationCoordinator` still built every `StageSpec` with three arguments, so the running app sampled Exponential no matter what the user chose. The UI already held the data — each `StageRow` has its own `ServiceFamily` — and it was discarded, because the record collapsed all stages to `StageRows[0].ServiceFamily` (D-126 deferred). 8J wires the two ends together.
- **Decision:** Four parts. (1) `SimulationParameters` loses the stored `ServiceDistribution` constructor field and gains two parallel `init` properties — `IReadOnlyList<DistributionSpec> ServiceFamilies` and `IReadOnlyList<double?> ServiceRates` — both defaulting to empty. (2) `ConfigPanelViewModel.TryBuildRunParameters` builds both from the **same** `rate` value inside the existing per-stage loop, so a family and the rate it belongs to cannot disagree. (3) `SimulationCoordinator` builds each `StageSpec` with `ServiceRates[i]` as the rate and `ServiceFamilies[i].Family` as the family, re-deriving the mean from the μ that actually won, and **never** inverts a mean to recover a rate. (4) `StageSpec` gains a `#if DEBUG` constructor assertion that a supplied spec's implied rate matches `ServiceRate` to a relative `1e-9`, resolving the D-146 deferral.
- **Rationale:**
  - **The two new lists are `init` body properties, not positional parameters.** The brief showed them in the parameter list, but a positional record parameter cannot carry a default unless every parameter after it does too — which would mean giving all twelve existing parameters a default, a far wider change to a shared record than the phase calls for. Body properties carry a real `Array.Empty` default, and the empty case is then *meaningful*: a record built without them is incomplete, and the coordinator refuses it loudly (`RequirePerStageList`) rather than guessing a family for a network it was never told about. A mismatch of counts is a misconfiguration, and a plausible-but-wrong network is worse than a refusal.
  - **`ServiceRates` is a separate list from `ManualServiceRates` on purpose, and this is the most easily reversed decision in the phase.** The two answer different questions. `ManualServiceRates` is the mode-precedence input (D-128) that decides *whether* a manual value applies; `ServiceRates` is the rate the stage is actually configured with, handed to `StageSpec.ServiceRate` unchanged. Because the view model fills both from one `rate` value they normally agree exactly — a test asserts it — so the duplication buys no behaviour today. It is kept because it removes the only available alternative: recovering μ by inverting a spec's mean, which D-146 measured as failing a bit-exact round trip for **13.7 %** of arbitrary doubles. A 1-ulp drift in every service draw is a far worse outcome than a redundant field. *If* a future phase wants one list, the collapse is safe **only** if the mode-precedence chain is re-expressed so that no inversion is ever required.
  - **`ServiceRates` is `IReadOnlyList<double?>`, not `IReadOnlyList<double>` as the brief stated.** In FitFromData mode a stage covered by the data has no as-entered μ at all — the `rate` variable is deliberately `null` there to signal "the fitted rate wins" (7C.5) — so a non-nullable element type could not be populated for the very case Path A exists to serve. The null is the honest value; the coordinator resolves `ServiceRates[i] ?? ManualServiceRates[i] ?? FittedRateFor(name, binding)`, and every reachable configuration behaves exactly as it did before 8J. **Flagged as a deliberate deviation from the brief's literal wording.**
  - **`ServiceDistribution` survives as a derived, setter-less property, not as a constructor field.** `MainViewModel` reads it at two sites to label every stage with one family, and that file is outside 8J's declared set; deleting the member outright would have broken the build in a file the phase forbids editing. Returning `ServiceFamilies[0].Family.ToString()` preserves the text exactly — the enum member names are the same five strings the UI dropdowns use — and it is no longer an input to anything. It is a transitional shim that lies the moment stages disagree, which is precisely what per-stage families exist to express; 8K replaces those label sites. The cost is one vestigial property; the alternative was either widening the phase's file set or leaving a second writable source of truth in place, and the second is the failure mode this phase exists to remove.
  - **The `1e-9` DEBUG assertion is a developer safety net, not a production guard, and it is `#if DEBUG` for that reason.** `NetworkTopology.RhoFor` validates ρ = λ/(c·μ) from `ServiceRate` while the Engine samples from `ServiceDistribution`; when the two disagree the engine validates one model and simulates another and reports metrics that look entirely plausible. D-146 called this out as "correctness is the caller's responsibility" and deferred the threshold to 8J as a modelling question. The ruling: a **relative** tolerance of `1e-9 × |1/Mean|`, not absolute, because the quantity spans many orders of magnitude and a fixed epsilon would be simultaneously too strict at μ = 100 and too loose at μ = 0.01. It is compiled out of Release so a legitimate variance-reducing fit whose mean is not exactly `1/μ` can never be rejected in a user's build. The test is `#if DEBUG`-paired so both configurations still report 8 tests.
  - **No existing 253 App test was edited, and behaviour is byte-identical rather than merely close.** The pre-8J output of the gate configuration was captured with `git stash` and diffed: identical on all eight system metrics and all three per-stage metrics, last bit included. The reason is arithmetic rather than luck — before 8J the mean was Core's implicit fallback `1/μ` and the sampler rate `1/(1/μ)`; after 8J the App supplies the spec with mean `1/μ` and the sampler rate is `1/(1/μ)`, the same two operations in the same order. Moving where the mean is computed does not change what is computed. The 8J screenshot test pins those baseline doubles as exact literals through the real `MainWindow` + `ConfigPanelViewModel` path, so a future regression surfaces as a failing number rather than a plausible-looking panel.
  - **The per-stage chi-square now tests each stage against the family that stage was configured with**, matched by name (case-insensitively) because the binding's stage list comes from the data and need not match the configured list in length or order. An unmatched stage falls back to the first configured family, which is what every stage was tested against before 8J. This is a behaviour change only for configurations that were previously impossible to express.
- **Implementation details:** `MapStringToFamily` is a private five-case switch in the view model, not a reuse: `GeneralDistributionFitter.ToFamily` (D-145) expresses the same mapping but is `private static` in Data, and Data is outside 8J's file set, so calling it would have widened scope. The two must stay in step, which is recorded as a known duplication rather than hidden. When no μ was entered, `ServiceFamilies[i].Mean` is `double.NaN`, not a guess — the mean is genuinely unknown until the coordinator resolves a rate, and nothing consumes the value before then; the DEBUG assertion skips non-positive means, so `NaN` cannot trip it. `RequirePerStageList` logs the counts at Error level and throws an `ArgumentException` naming both the stage count and the offending list, and it is called before the loop, so a short list is caught before indexing rather than mid-run. Tests (8): the stored field is gone (by reflection — a C# test cannot name an absent member) and nothing can set the surviving derived property; both lists default to empty; μ is not inverted and both rate lists agree; `StageSpec` accepts an explicit spec and returns it; the mismatch assertion in Debug and its absence in Release; a short `ServiceFamilies` and a short `ServiceRates` each refuse the run with both counts in the message; and the config panel maps one dropdown to identical Exponential specs with per-stage means.
- **Impact:** (+) The M/M/c-only limitation is gone from the App: a stage is now M/D/c, M/M/c, M/G/c, M/E₂/c, M/L/c or M/U/c as configured, and several may differ in one network. (+) The D-126 deferral is lifted and the per-stage data the UI already held is finally used. (+) An inconsistent spec can no longer reach the Engine in a Debug build. (+) Zero existing App test was touched. (−) **The UI still cannot reach any of it.** There is one service-family dropdown for the whole run, so every stage is still configured alike and every reachable run is still M/M/c; 8J makes the plumbing real and provable, and 8K is what exposes it. (−) `ServiceDistribution` lingers as a derived shim for a file 8J could not edit, so the record still answers the ambiguous question "which family?" twice until 8K removes the second answer. (−) `ServiceRates` duplicates `ManualServiceRates` for no behavioural gain today; justified above, but it is duplication that a later phase should collapse. (−) The name→family mapping is duplicated between App and Data and can drift if a family is renamed. (−) Per-stage chi-square reports are matched by name, so a data stage with no configured counterpart is fitted against the first family's spec — a fallback, not a real per-stage answer. (−) The App can express only a family and a mean per stage; Gamma shape, Normal sd and Uniform bounds are not reachable from the UI, so those families fall back to the samplers' own defaults derived from the mean.
- **Alternatives considered:** add the two lists as positional parameters (rejected — forces defaults onto all twelve existing parameters, widening a shared record, and buys nothing over body properties); collapse to a single rate list and let the coordinator apply mode precedence itself (rejected — requires recovering μ by inverting a mean, the 13.7 %-broken round trip D-146 measured; it is the exact inversion 8J was told to avoid); widen the phase to edit `MainViewModel` and delete `ServiceDistribution` outright (rejected for now — correct as an endpoint, but the owner scoped 8J to three App files, and a vestigial read-only property is a smaller cost than an unrequested scope change; 8K does it); validate rate/spec agreement in Release too (rejected — a legitimate fit whose mean is not exactly `1/μ` would be rejected in a user's build, and the check's value is to catch a developer's wiring slip); reuse Data's `ToFamily` by promoting it to public (rejected — edits Data, which 8J forbids, and widens Data's public surface for an App-internal need); assert the coordinator's family propagation through trace RNG rows (rejected — it requires Debug trace level, formats a number to four decimals and then parses it back, and is strictly worse than `GeneratedServiceSamplesByStage`, which 8A already retains as raw doubles); put the family in the per-stage row only and let the coordinator read the rows (rejected — the coordinator must not know about UI types, which is the D-104 seam `SimulationParameters` exists to preserve).

### D-148 — Per-stage distribution verification requires observing the effect at the sampler — 2026-09-26

- **Context:** The seven tests written for Phase 8J verified that the view model produces per-stage specs, that Core accepts them, and that the rate is not inverted — but not that a non-Exponential family survives the coordinator. A mutation test (dropping the spec at coordinator construction) passed all 480 tests, proving the coverage gap. Added `Coordinator_DeterministicFamily_ReachesEngineSampler` which asserts zero service-time variance when a Deterministic stage is configured end-to-end.
- **Rationale:** The lesson generalises: tests that bridge A→B→C must assert the observable effect of C, not just that A produced B. Here the failure was invisible because an all-Exponential network is indistinguishable from the configured one when every stage is Exponential anyway — the reachable UI configuration — so no assertion on metrics can tell the two apart, and the phase's own regression would have shipped undetected. Deterministic was chosen over Gamma or Normal because a constant service time has zero variance, a signature no other family produces; Gamma and Exponential differ only statistically, and on a fixed seed a test built on that difference could sit inside a noise band and pass or fail for reasons unrelated to the plumbing.
- **Implementation details:** The probe reads `SimulationResult.GeneratedServiceSamplesByStage`, which 8A already retains as raw doubles, rather than parsing formatted trace text — strictly better, and it avoids depending on trace level or on a number surviving a `"0.####"` format. The mutation validation is recorded in PROGRESS: the test fails with the spec dropped (28 of 28 samples are Exponential draws — 0.827, 0.629, 2.425 minutes — against the expected constant 1.25) and passes with it restored.
- **Impact:** (+) The coordinator link is now covered, and the suite would fail if per-stage families stopped reaching the engine. (+) The check is exact rather than statistical, so it cannot flake. (−) One more test than the phase brief specified, and the suite is 482 rather than the 481 predicted, because the AGENTS §18 screenshot walkthrough is itself a test.
- **Alternatives considered:** assert the family via `FitsService` reports (rejected — the input-side fit reports the *data's* families, not the run's, so it cannot observe what the engine sampled); assert that a Deterministic stage produces different metrics from an Exponential one (rejected — true but statistical, and it reintroduces exactly the noise-band fragility Deterministic was chosen to avoid); fold the assertion into an existing test to keep the count at 7 (rejected — it would mix a view-model test with a coordinator run, and the count being right is worth less than the gap being closed).

### D-149 — Phase 8K.0: `StageRow` is extracted to its own file, byte-identical, as preparation for giving every stage its own family — 2026-09-26

- **Context:** 8J left the per-stage family data plumbed from the row all the way to the Engine, but unreachable from the UI. 8K's first job is to make the row independently testable and reusable, because the alternative is a 1600-line `ConfigPanelViewModel` that owns a second view, its bindings, and its view model — a view that the panel had been inlining as an `ItemsControl` template.
- **Decision:** Move the 231-line `StageRow` class out of `ConfigPanelViewModel.cs` into `src/OpdSimulator.App/ViewModels/StageRow.cs` with a namespace-first header and its three real usings, and change nothing inside it.
- **Rationale:** The move is byte-identical inside the class body, so it carries no behaviour change and needs no new test — the 482 existing tests are the evidence. Doing it as its own commit, before any family logic, is what makes the later diffs reviewable: a reviewer can read the 8K.1–8K.4 changes as *additions* to a known file rather than as a rewrite of a class that was previously buried in another. A structural change bundled with a behavioural change is unreviewable in practice, because there is no way to attribute a failing test to one or the other.
- **Implementation details:** Namespace-first, usings inside the namespace, matching the two files that already did so (`MainViewModel.cs`, `SimulationCoordinator.cs`). The extracted class keeps its own `[ObservableProperty]` fields and the Model-standard-notation parsing that would have reached into `ConfigPanelViewModel` had it stayed nested; that parse is what 8K.1 rewrites.
- **Impact:** (+) The row becomes unit-testable without constructing a panel, and a reusable `StageRowControl` can bind to it. (+) The 482-test suite is unchanged, so the extraction is provably behaviour-free. (−) One more commit in the phase, and the row is briefly duplicated across two commits, which is normal for a structural move.
- **Alternatives considered:** leave the row nested and add a `DataTemplate` in `ConfigPanel.axaml` (rejected — it keeps a view model and its view inside a class that is already the largest in the project, and makes the row impossible to test without a panel); extract the view only, keeping the class nested (rejected — the view binds to the class, so the class has to be independently referenceable for the control to be reusable); do the extraction inside the 8K.1 commit (rejected for the reviewability reason above).

### D-150 — Phase 8K: μ is the only location parameter for all six service families; every spread parameter is separate and the sampler's mean is derived from μ — 2026-09-26

- **Context:** 8J made per-stage families reachable from Core, and 8K's job is to make them reachable from the UI. The first design offered to the owner let a stage specify both μ and the family's raw parameters — Normal's μ *and* σ, Uniform's μ *and* Min/Max — and reconcile the two. The owner rejected that architecture and gave a corrected ruling after the first proposal was found to contradict itself.
- **Decision:** For every family, the mean is derived from μ alone, and each family has exactly one user-entered spread parameter that cannot move the mean:
  - Exponential, Deterministic — mean `= 1/μ`, no spread input.
  - Normal, Lognormal — mean `= 1/μ`, user σ.
  - Gamma — mean `= 1/μ`, user shape `k`, derived `Scale = Mean / k`.
  - Uniform — mean `= 1/μ`, user half-width `w`, derived `Min = Mean − w`, `Max = Mean + w`.

  `ServiceRates[i]` is always the converted μ passed through unchanged, and D-147's `ServiceRate == 1/Mean` invariant therefore holds by construction rather than by reconciliation.
- **Rationale:**
  - **One location parameter is the only architecture under which D-147 can hold.** If the user could move the mean — by typing θ for a Gamma, or Min and Max whose midpoint is not `1/μ` — then `ServiceRate` and `Mean` are two independent inputs to the same stage, and the only possible outcomes are a DEBUG assertion failure or, in a Release build, a run that validates one distribution and samples another while reporting ρ from the first. D-147 is compiled out of Release, so the second outcome is the one a user would actually see. Deriving the mean removes the disagreement rather than detecting it.
  - **The rejected first proposal's own probe proved the defect.** Entering `Mean = 2` and `Min = 1.5, Max = 2.5` for a Uniform with μ = 0.5 made the coordinator pass μ as `ServiceRate = 2` (the mid-point rule) and produced, verbatim: `StageSpec 'Probe': ServiceRate (2) disagrees with ServiceDistribution.Mean (2), which implies a rate of 0.5.` The two numbers were equal and the assertion still fired, because it compares the spec's implied rate to the service rate and the mid-point was the wrong quantity. A design that produces that message is not a design.
  - **A derived scale or bound is checked at run time, and the failure is impossible to reach.** With `Scale = Mean/k`, `k·Scale == Mean` holds for any input, so D-147 cannot fire and no reconciliation code is needed. The user's entered value can only be wrong in the sense of modelling something they did not intend — which is a modelling question, answerable, not a wiring bug.
  - **Uniform needed the bound check the other families do not.** `Min = Mean − w` goes to zero at `w = Mean` and negative beyond it, and `DistributionSpec` only requires `Min < Max`, so a half-width of 2.0 at μ = 0.5 would pass every existing check and sample negative service times. `BuildSpec` refuses it and names the remedy. This is the one place where the ruling needed a rule the owner did not supply; it is recorded here rather than left implicit.
  - **`ParsedModel` uses `DistributionFamily?` rather than a separate flag.** `G/G/c` names no family, so it maps to `(null, null, c)` and `StageRow` raises `AutoFitRequested` instead of guessing. A nullable pair makes "names no family" a value the type system can carry, where a `bool IsGeneral` alongside non-null enums would permit the inconsistent state "general, but also Exponential".
- **Implementation details:** `ConfigPanelViewModel.BuildSpec(StageRow, double?)` is `internal static` so the derivation is testable without a panel, and it writes a family-specific `SpreadError` on the row rather than letting the sampler factory throw — a Core exception naming neither the stage nor the field would fail FR-UI-17. `StageRow` holds `ServiceStdDev`, `ServiceShape`, `ServiceSpread`; `ServiceScale`, `ServiceMin` and `ServiceMax` were removed rather than left as unused fields, because a hidden field that no longer affects the spec is the same second-source-of-truth defect the phase exists to remove. The visibility properties `NeedsStdDev` / `NeedsShape` / `NeedsSpread` / `NeedsShapeParameters` / `HasSpreadError` are **computed**, and `RaiseDerivedSpreadNotifications()` exists because a computed property nobody raises is a property the binding system never re-reads — without it the user changes the family and the row keeps rendering the previous family's input. The UI test caught exactly that, which is the argument for having written it.
- **Impact:** (+) A stage can be any of six families with a spread the user actually controls, and the D-147 invariant is structural rather than checked. (+) No family can be configured into a state where ρ and the sampled distribution disagree. (+) A Normal, Gamma or Uniform stage is no longer silently sampled with the sampler's own default spread. (−) The user cannot specify a Gamma θ or a Uniform bound directly, so a model whose *scale* is the known quantity has to be entered as k. That is the cost of a single location parameter and the owner accepted it. (−) μ can no longer be inferred from other fields, so a fitted stage still depends on the D-128 chain for its rate. (−) `StageRow.ArrivalFamily` is typed and exposed per row but the inter-arrival process remains global; the row's value is informational, which is a second surface that can be mistaken for a per-stage setting, and 8K.6 must not let it become one.
- **Alternatives considered:** enter θ for Gamma and Min/Max for Uniform, deriving μ from the mean (rejected — that is the inversion D-146 measured as breaking a bit-exact round trip for 13.7 % of doubles, and it puts the invariant at the mercy of an arithmetic round trip); keep μ and the raw parameters and reconcile with a warning (rejected — a warning that the user proceeds past means the run is wrong; there is no safe default to reconcile to); let the family own a mean and have ρ be computed from the spec's mean instead of μ (rejected — that is the same inversion with a different name, and it would break the mode-precedence chain, where a fitted rate must be able to win over a manual one); expose a `SpreadSpec` union instead of three nullable strings (rejected — three optional fields on a row the panel already renders is simpler than a discriminated union, and only one is ever visible, so there is no ambiguity for a reader to resolve).

### D-156 — Gamma's log-likelihood is summed over positive samples only, and Lognormal keeps refusing non-positive samples

- **Date:** 2026-09-26
- **Decision:** `GammaFitter` computes its log-likelihood as a sum over samples with `x > 0` only, refuses the fit when fewer than `GeneralDistributionFitter.MinimumSampleCount` positive samples survive (`"Not enough positive samples (need ≥ 20, have N)."`), and refuses a non-finite sum (`"Log-likelihood is non-finite (numerator collapse)."`). The moment-matched `shape` / `rate` are still computed from the **full** sample. `LognormalFitter` is **not** changed: it already refuses the whole family when any sample is non-positive, and that refusal is what keeps it out of the same arithmetic.
- **Rationale:** Gamma's density is supported on `x > 0` and **diverges at the origin** whenever the fitted shape `k < 1`, so `pdf(0) = +∞`, `ln pdf(0) = +∞`, and because `AIC = 2k − 2·ln L`, one zero service time in an otherwise ordinary sample yields `AIC = −∞`. Since `−∞` is lower than every real number, Gamma then **won the `G/G/c` family search on any dataset containing a single zero**, regardless of how well it fitted. Measured on `samples/sample_patients.csv` (60 screening services, several zeros): Gamma reported `AIC = −∞` against Exponential 168, Normal 232, Uniform 247. The defect was invisible in the UI until Phase 8K gave the auto-fit a badge to print the number in. After the repair the same data reports Gamma 166.7 vs Exponential 167.7 — Gamma still wins, but by 1.0 AIC units on merit rather than by arithmetic accident, with `p = 0.0715`.
- **Implementation details:** The exclusion is confined to the `Sum`; `shape = mean²/variance` and `SampleSize` still see every sample, so an existing all-positive fit is bit-identical (pinned by `GammaFitter_AllPositiveSample_IsUnchangedByTheRepair`). `GeneralDistributionFitter.MinimumSampleCount` was widened `private` → `internal` so `GammaFitter` re-tests **the one** threshold rather than hard-coding a second copy of 20 that could drift; no fitting logic in `GeneralDistributionFitter` changed, and `ChiSquareTest` was not touched. The two sibling fitters now behave differently on purpose: for Lognormal a zero is unrepresentable in the estimator itself (`ln 0 = −∞`), so the family is refused; for Gamma the moment estimate survives the zero and only the likelihood sum is corrupted, so only the sum is repaired. `LognormalFitterTests` exists solely to pin that protection, so aligning the two later cannot happen by accident.
- **Impact:** (+) The family search is decided by fit quality. (+) No ±∞ AIC can reach the badge or a chi-square verdict. (+) The exclusion and both refusal reasons are reported in text the user reads, not hidden. (−) **AIC is not perfectly comparable across families when the sample contains zeros**, because Gamma's `ln L` is a sum over fewer terms than the other candidates'. This is recorded rather than hidden; it is strictly better than the previous `−∞` and it only bites on data containing zeros. (−) A Gamma fit on zero-containing data is a fit to a repaired sample, not to the sample as given, so it should be read alongside the raw values.
- **Alternatives considered:** drop the family's candidate whenever the sample contains a zero (rejected — discards a legitimate fit because of one artefact value, and would have cost the demo its only winning family); clamp the density at the origin (rejected — invents a finite likelihood that corresponds to no distribution, which is harder to defend in a viva than an explicit exclusion); switch Gamma to the Lognormal rule and refuse the family outright (rejected — the master principle says delete dead paths, not disable working ones, and Gamma's moment estimate is not actually invalidated by a zero); exclude non-positive samples from the moment match too (rejected — silently changes previously correct estimates, and the ruling scopes the repair to the likelihood sum).

### D-152 — The variable-variance fixture keeps its whole-minute lattice, so every chi-square p-value is ~0 and the app is left to report that

- **Date:** 2026-09-26
- **Decision:** `samples/sample_3stage_variable.csv` is generated by `scripts/generate-3stage-variable-fixture.py` (stdlib `random`, seed 42, no new dependencies) with service times rounded to whole minutes and floored at 1. Its per-stage means are **exact** (2.000 / 4.000 / 5.000 min) by a post-draw recalibration, giving λ = 0.371/min and ρ = 0.74 / 0.74 / 0.62. The resulting chi-square p ≈ 0.0000 on all three stages is **accepted and documented, not engineered away**.
- **Rationale:** Phase 8K's G/G/c auto-fit had no fixture for its success path, because `sample_3stage_clinic.csv` has zero service-time variance (reception all 2 min, screening all 4 min) and every family is therefore correctly rejected — good for the refusal path, useless for the success path. The clock format is `H:MM`, so whole minutes are not a choice but a constraint of the file format. The consequence is that the observations are discrete, no continuous family fits them, and the goodness-of-fit test rejects the family the fitter selected. Choosing a seed or a rounding rule to produce a flattering p-value would be fabricating data to make a test look good, and the Phase 8K test ruling explicitly forbids pinning a "good" p-value. The disagreement is the honest result, and it is the more instructive one: AIC **selects** a family and chi-square **accepts** it, and the auto-fit badge shows both side by side so the user can see the two questions answered differently.
- **Implementation details:** `recalibrate()` nudges single minutes into the values **nearest the mean** so the sample mean hits its target exactly without reshaping the distribution. Taking the largest values first — the obvious ordering — was tried first and inflated Doctor's tail into a 36-minute service, which is a different fixture from the one the script documents; the comment in the code records this so it is not "fixed" back. The 36-minute value that survives is inherent to seed 42's raw draws (largest of 50 draws at a 5-minute mean ≈ 4.5σ) and is left in, because the ruling fixes the seed and an occasional very long consultation is the realistic case. Service times are floored at 1 minute so no row carries a zero-minute service: a zero sends Gamma's density to +∞ and produced the `AIC = -inf` defect of D-156. `p_exit` is **0** here, because all 50 patients must reach all three stages for every stage to have 50 samples; early exit stays covered by `sample_3stage_clinic.csv` (p_exit = 6/20 = 0.30).
- **Impact:** (+) The auto-fit success path has a fixture whose three stages all produce a non-null winner with finite AIC (Lognormal on all three, p ≈ 0.0000). (+) Arrivals sit inside the observed 08:15–11:00 window and ρ < 1 everywhere, so the documented walkthrough cannot trip the instability refusal. (+) Whole-minute times match the committed `H:MM` format of both existing samples, so one loader path covers all three files. (−) No stage's winning family passes the goodness-of-fit test, so a demo that shows only p-values will look alarming; the badge must be shown, not just the p-value. (−) Doctor's CV is 1.38 against an exponential's 1.00 because of the single long visit, so the Doctor family search is the most sensitive of the three. (−) p_exit = 0 means this file cannot be used to demonstrate early exit.
- **Alternatives considered:** emit sub-minute precision and change the loader's clock format (rejected — a format change to accommodate a test fixture, and it would invalidate the two committed samples); report fractional service times in a second column (rejected — a second source of truth for the same quantity); keep drawing until a seed produced p > 0.05 (rejected — that is exactly "choose the data until the number looks good", and it makes the fixture unreproducible from its stated seed); reduce the service time to the inter-arrival scale to avoid the outlier (rejected — it would make ρ ≥ 1 at Reception and break the walkthrough's stability).
- **Numbering note:** the Phase 8K ruling that reserved D-152 for configured-spec verification was overtaken by this fixture entry, which was committed first. The verification decision is therefore logged as **D-157**; see that entry for the configured-spec contract. No decision number is used twice.

### D-151 — A G/G/c row that cannot be fitted refuses the auto-fit in text and leaves the row exactly as the user left it

- **Date:** 2026-09-26
- **Decision:** `StageRow.RaiseAutoFitRequested` (raised by `Model` and by `Advanced` on its `AutoFitRequested` event, the same event that unblocks the `Advanced` early return) routes through `ConfigPanelViewModel.HandleAutoFitRequested`. That handler resolves the stage's service samples through the **same** `Binding.ServiceMinutesByStage` lookup `SimulationCoordinator` uses, calls `GeneralDistributionFitter.FitBest`, and on a `null` winner sets the row's `InlineError` to the fitter's **own** first rejection reason and applies nothing. On success it transfers only the **spread** field, fills a blank μ with `1 / fittedSpec.Mean`, and sets `IsMuFittedLocally`. It never overwrites a μ the user typed.
- **Rationale:** G/G/c promises the panel will choose a family from the data, so the failure path is part of the feature, not an edge case. A refusal that says "could not fit" is useless at the desk; the fitter already knows **why** each family was rejected (`insufficient samples`, `Log-likelihood is non-finite`, `constant series`), and that text is the actionable part. Silently keeping G/G/c would leave the user staring at a stage that cannot start with no indication of why. Transferring only the spread is what keeps D-150's invariant intact: μ is the user's number, and the fit's *mean* is a derived quantity that must never overwrite it.
- **Implementation details:** `ApplyFittedSpec` records `SelectedModel` into a private `_previousModel` **before** writing the fitted family, and sets `_suppressNotationSync` so the two-way model/notation sync of D-143 does not rewrite `G/G/1` back to the fitted family's canonical notation. This is deliberate and load-bearing: the user's G/G/c request stays on screen, and the badge records the decision the fitter actually made. The badge reads `"Best fit: {family} (AIC {value}, p {p})"`, and `BuildServiceRateLabel` returns `μ = 1/mean (fitted)` whenever `IsMuFittedLocally`, so a μ that came from the data is distinguishable from one the user typed. Spread and auto-fit share a single `InlineError` channel and a single `ShowRowLevelError` gate; `MuError` stays separate because μ validity is a different question with a different remedy.
- **Impact:** (+) The refusal path names the actual reason instead of failing opaquely. (+) A user-typed μ is never overwritten. (+) The row still shows `G/G/1` after a successful fit, so the panel never claims the user asked for a family they did not ask for. (−) `_suppressNotationSync` must be reset on every exit path, including the failure path, or notation sync stays dead for the rest of the session. (−) Badge and row can disagree if the user changes the family by hand afterwards; the badge is retired on any manual family change so the two cannot drift.
- **Alternatives considered:** overwrite μ with the fitted mean (rejected — destroys user input and breaks the μ-is-the-only-location rule of D-150); keep G/G/c on failure and only log (rejected — violates AGENTS §12 "fail loud" and leaves the user with a stage that silently cannot start); show a modal (rejected — the panel already has an inline error channel with a tooltip, and a modal for a bad dataset is heavier than the problem).

### D-153 — A Uniform half-width at or beyond the mean service time is refused, because it would derive a negative lower bound

- **Date:** 2026-09-26
- **Decision:** `ConfigPanelViewModel.BuildSpec` refuses the Uniform family when `halfWidth >= mean`, with an inline error naming the mean and the value entered, instead of emitting a `DistributionSpec` whose `Min` is 0 or negative.
- **Rationale:** Uniform's bounds are **derived** as `mean ± halfWidth` rather than typed, which is what guarantees the spread is symmetric about the user's μ (D-150). The cost of deriving them is that `w` alone no longer bounds the result: any `w ≥ mean` produces `Min ≤ 0`, so the sampler would quietly produce zero and negative service durations, and every wait time, utilisation and queue length derived from them would be wrong while looking plausible. `DistributionSpec` only requires `Min < Max`, so **nothing downstream would catch this** — the run would complete and report confident nonsense. Refusing at the point where the mean is known is the only place the information exists.
- **Implementation details:** The blur-time numeric check cannot make this call, because it would have to re-derive the mean from the row's own μ and could disagree with the value `BuildSpec` uses; keeping the rule in `BuildSpec` keeps one authority for the derived bounds. The companion `w > 0` check is the ordinary positivity rule. `FittedDistribution.FromSpec` (D-154) re-checks `Max > Min` on the way back in, because a spec can also arrive from a preset file rather than from this panel.
- **Impact:** (+) Impossible to configure a stage that samples negative durations. (+) The error states the constraint and the offending value. (−) A user who genuinely wants a uniform that touches zero cannot express it; that is intended, since a zero service time is the artefact that produced the `AIC = −∞` defect of D-156.
- **Alternatives considered:** clamp `Min` to 0 silently (rejected — changes the configured distribution without telling anyone, which is the same class of bug as a silent family default); widen the `DistributionSpec` invariant to require `Min > 0` (rejected — `Min`/`Max` are not the only fields, and a general "positive support" rule in Core would be a larger change than the one guard the panel needs); let `DistributionSamplerFactory` refuse (rejected — too late to give the user an actionable message, and it would fire in headless CLI runs where nobody sees the panel).

### D-154 — `FittedDistribution.FromSpec` renders a configured `DistributionSpec` as a distribution, with a NaN likelihood because nothing was fitted

- **Date:** 2026-09-26
- **Decision:** Data gains one factory, `FittedDistribution.FromSpec(DistributionSpec, int)`, which builds the MathNet distribution a spec describes (Exponential from `Mean`, Normal and Lognormal from `Mean` + `StdDev`, Gamma from `Mean` + `Shape`, Uniform from `Min`/`Max`) and hands the existing `ChiSquareTest` a ready object. It records `LogLikelihood = NaN` and therefore `AIC = NaN`, and it **refuses** a spec whose required field is missing, whose mean is not positive, or whose family has no testable distribution (Deterministic).
- **Rationale:** The chi-square pipeline consumes exactly one shape — a `FittedDistribution` supplying a CDF and its inverse — and building a second, parallel test path for "the spec I configured" would duplicate the binning, the expected counts and the histogram, all of which must agree with each other or the widget contradicts itself on screen. Reusing the pipeline means the only thing that changes is **where the distribution came from**, so the verdict cannot drift between the two routes. The NaN likelihood is the honest value: a likelihood is the probability of a sample under a distribution, and this distribution was not estimated from any sample. NaN is already this codebase's "no value" sentinel — a rejected candidate in `GeneralDistributionFitter` carries a NaN AIC for exactly the same reason — so the convention is consistent rather than invented.
- **Implementation details:** The inverse CDF is captured **per case from the concrete MathNet type**, because `IContinuousDistribution` exposes `CumulativeDistribution` but not `InverseCumulativeDistribution`; this is the same reason the class-level constructor takes delegates. App has no MathNet reference, which is why the factory lives in Data and why the App layer passes specs rather than distributions. Lognormal is the one family that derives a parameter: the spec carries σ in arithmetic terms (how the user reads it) while `LogNormal` is parameterised by the parameters of `ln X`, so `σ_ln = sqrt(ln(1 + σ²/μ²))` is recomputed here exactly as `LognormalFitter` does on a sample, guarded so the argument of `ln` cannot round to 0. `FromSpec` lives in `FittedDistribution.cs` rather than a new file: it is the same concept, and a new type for one static method would be a second name for the same thing.
- **Impact:** (+) One chi-square implementation serves both tabs, so the input-side and output-side verdicts are computed identically. (+) Nothing is fitted, so the verdict cannot be contaminated by a re-estimate. (+) Every refusal names the missing field. (−) `AIC` and `LogLikelihood` are `NaN` on these instances, so any future caller that reads them will get `NaN` rather than an exception; the XML doc states they must not be read. (−) The Lognormal conversion is duplicated arithmetic between the fitter and the factory and must be kept in step by hand; it is pinned by a test that compares the CDF against a reference `LogNormal` to 9 decimal places.
- **Alternatives considered:** add a new `SpecChiSquareTest` beside `ChiSquareTest` (rejected — a second copy of the binning and expected-count logic that could disagree with the first, and the master principle says delete parallel paths, not add them); refit and compare AICs to detect a mismatch (rejected — a much larger statistical argument for a much weaker guarantee, and it reintroduces the fit); have the spec carry MathNet objects (rejected — Core would take a MathNet dependency it has no use for, and specs must stay serialisable for presets).

### D-155 — The analytical M/M/c comparison is fed the real per-stage families, so its existing all-or-nothing refusal can finally fire

- **Date:** 2026-09-26
- **Decision:** `MainViewModel` passes `parameters.ServiceFamilies.Select(spec => spec.Family.ToString())` to `AnalyticalValidationService` instead of repeating one shimmed family. The service's existing rule is unchanged: if the arrival family or **any** stage's family is not Exponential, it returns no rows and the widget shows its explanatory empty state.
- **Rationale:** The refusal itself already existed and was already correct; what was missing was the input that could trigger it. Every caller previously supplied `Repeat(ServiceDistribution, stageCount)`, so a run configured as Normal/Exponential/Exponential was reported to the analytical service as Exponential/Exponential/Exponential and the M/M/c comparison happily produced a table for a run that is not M/M/c at all. The service is M/M/c-only by construction (it solves the Erlang-C fixed point), so feeding it the truth is the whole change. Names rather than specs is deliberate: the service needs to know **whether each stage is Exponential**, and a `DistributionSpec` would invite it to pretend it can validate the rest of the spec, which it cannot.
- **Implementation details:** The all-or-nothing shape is kept, not made per-stage: a comparison table where two of three rows are meaningful would be read as "the model is validated for this run", which is exactly the false impression that produced this defect. `SimulationParameters.ServiceDistribution` is retained as a deprecated shim because it is still read for the **arrival** family default and by older callers; it is no longer a source of truth for stages. This decision changes no statistics — only which runs are eligible for the comparison.
- **Impact:** (+) A mixed or non-M/M/c run can no longer display an analytical table implying its configuration was validated. (+) No change to the maths or to the existing refusal. (−) A run that is Exponential at every stage is unaffected and keeps its table. (−) Users who configured a non-Exponential stage lose the analytical widget entirely rather than seeing a partial table; that is the intended reading of "validated".
- **Alternatives considered:** compute Erlang-C for non-exponential stages (rejected — outside 8K, and it is a different feature); show the table with a warning banner over the non-comparable rows (rejected — the current empty state already explains itself, and a banner invites the reader to ignore it); keep the shim and warn (rejected — the defect was precisely that the shim hid a real configuration difference).

### D-157 — Simulation-output verification tests the engine's samples against the configured per-stage spec, never against a refit of those same samples

- **Date:** 2026-09-26
- **Decision:** `SimulationVerificationService.VerifyAll` takes `IReadOnlyList<DistributionSpec>` and verifies each stage through `FittedDistribution.FromSpec` (D-154). The pre-8K "General is treated as Exponential" branch is **deleted**. A stage with no spec reports `not configured`; a spec that cannot produce a distribution reports the fitter's reason. A configured spread much narrower than the output now reaches a new branch: `ChiSquareTest`'s refusal to test when an expected bin count falls below 1 becomes a note on the card. Both `MainViewModel` shim sites are replaced. The **inter-arrival** series still verifies by family name and refit.
- **Rationale:** Refitting the engine's output and then testing the refit against that same output answers a question nobody asked. The service re-estimated the family and its parameters from the samples, then reported how well its own estimate fitted — which passes for any output that is *some* plausible distribution, whether or not it is the one the user configured. In its worst form the old code could not even see a per-stage difference: it was handed one family repeated across stages, so a Normal stage was verified against the first stage's family. The ruling that governs this project is that a verification surface must describe the thing it claims to describe, and a green chi-square that certifies the wrong distribution is the exact opposite of that. The narrowing-spec crash is the same principle seen from the other side: it is genuine evidence that the configuration and the output disagree, so it belongs on the card as a reason rather than as an exception that blanks the widget.
- **Rationale for keeping inter-arrival on the old path (recorded, not tidied away):** the per-stage spec is *configured* and is carried on `SimulationParameters`; the inter-arrival mean is `1/λ`, and λ is resolved by the coordinator at run time rather than being a configured distribution. There is therefore no configured arrival spec to verify against yet. 8K does not change the arrival contract, and the asymmetry is documented at the call site and on the method so it reads as a known boundary instead of an oversight. When an arrival spec is added it should use the spec path too.
- **Implementation details:** The old code's three fallbacks — "missing entry → last entry → `Exponential`" — are gone. Defaulting a stage nobody configured to Exponential is how a misconfiguration could show a green chi-square, and the master principle says delete dead paths rather than keep a forgiving default. `Deterministic` keeps its exact D-128 note. A single `Report(...)` helper builds the card and takes the histogram from `InputAnalysisService.BuildHistogram`, so the chart and the verdict always share one set of bins. The catch widened from `ArgumentException` to include `InvalidOperationException`: this is the first release in which the bin-count refusal is reachable, because a fitted distribution always agrees with the samples it came from and a configured one need not.
- **Impact:** (+) The verdict now answers "did the engine produce what was configured?". (+) Each stage is judged by its own spec, so mixed configurations are meaningful. (+) A misconfigured or unconfigured stage is named instead of defaulted. (−) A correctly configured stage can now legitimately show a note or a low p-value where the old refit would have shown a pass; that is the defect being fixed, not a new one. (−) The inter-arrival card is still a refit, so the widget holds two different verification semantics, documented at both call sites.
- **Alternatives considered:** refit and compare the refit's parameters against the spec (rejected — a far larger statistical argument, and a fit can agree with a spec by coincidence); keep the refit and add a warning when the family differs (rejected — still certifies a distribution the user did not choose); verify only stages and drop the inter-arrival card (rejected — removes evidence that exists and is useful); widen `DistributionSpec` into an arrival spec in 8K (rejected — λ resolution is the coordinator's job and out of scope here).
- **Numbering note:** this decision was ruled as D-152, but D-152 was already committed for the variable-variance fixture and a pushed commit is not rewritten. It is logged here as D-157 with this note so the ruling remains traceable and no number is used twice.

### D-158 — carry the configured spec through the coordinator; override only the mean (B-010)

- **Date:** 2026-09-26 · **Status:** Accepted (owner ruling, "GO for the B-010 fix") · **Resolves:** `docs/BLOCKERS.md` B-010
- **Decision:** `SimulationCoordinator.BuildStageSpecs` stops rebuilding each engine spec from `.Family` and instead carries the configured spec through whole, substituting only the mean: `parameters.ServiceFamilies[i] with { Mean = 1.0 / mu }`.
- **Rationale:** The coordinator was discarding the one thing the whole of Phase 8K exists to configure. `ConfigPanelViewModel.BuildSpec` computes a complete spec per family — σ for Normal, `Shape` **and derived `Scale`** for Gamma, derived `Min`/`Max` for Uniform — and the coordinator then kept only `.Family` and rebuilt the rest. Every spread 8K built therefore reached *validation only, never the engine*, and `DistributionSamplerFactory` refused the stage with an opaque Core exception (`Normal distribution requires StdDev > 0`). A configuration field that cannot affect the run is not a configuration field, and an exception from Core is not a way to tell a user their row is wrong. Rebuilding was also strictly redundant: the spec was already built by the one function designated as the single place a family becomes a `DistributionSpec` (8K.2), so the coordinator was duplicating that derivation and getting it wrong.
- **Implementation details:** the μ resolution chain is **unchanged** — `ServiceRates[i] ?? ManualServiceRates[i] ?? FittedRateFor(name, binding) ?? NaN` — so manual-mode and FitFromData precedence are untouched, and the D-147 invariant holds because `ServiceRate == 1/Mean == μ` still comes from one resolved `mu`. The owner-supplied patch showed a two-level fallback; the real three-level chain was kept deliberately, because collapsing it would have regressed manual and FitFromData precedence. Tests observe the **sampler's output** (sample sd vs σ, bounds vs Min/Max, variance vs mean²/k) rather than the spec object, because the spec is precisely what the bug threw away — a behavioural observation is the only thing that can prove the spread arrived. Reverting the fix fails 5 tests.
- **Impact:** (+) Four non-Exponential families now run end to end; per-stage family selection is real. (+) The mixed-family evidence frame is now produced by a genuinely mixed run instead of a documented stand-in. (+) The one-line shape of the change means there is no second derivation to keep in sync. (−) `with` substitutes only `Mean`, so the two families whose stored fields are *derived from* the mean (Gamma's `Scale`, Uniform's `Min`/`Max`) can be left stale when the mean changes. That residual is **not** a regression — probed against the pre-fix code, the blank-μ path threw for all three families and now throws for two — but it is a real, reachable defect, so it is logged as **B-011** for a ruling rather than fixed silently here.
- **Alternatives considered:** rebuild the spec but pass the spread through explicitly per family (rejected — six near-identical branches, i.e. a second copy of `BuildSpec`'s derivation that can drift); move the derivation into a `DistributionSpec` method such as `WithMeanOf` (rejected for now as over-engineering for one caller, but it is the right shape if B-011 sub-case 1 is approved, since that is a second caller); refuse non-Exponential families in the GUI (rejected — deletes the feature); have `BuildStageSpecs` return the configured spec untouched and let `Engine` re-derive (rejected — moves a config concern into Core).


### D-159 — the μ a stage *resolves against* and the mean its *spec is built from* are two values (B-011)

- **Date:** 2026-09-26
- **Status:** Approved by the owner (B-011 ruling), implemented and verified.

- **Decision:** `ConfigPanelViewModel.TryBuildRunParameters` resolves **two** rates per stage instead of one. `rate` is what the **coordinator** resolves against and keeps the existing behaviour: `null` for a stage the loaded file covers, so the coordinator's fitted rate still wins (7C.5). `specRate` is what the **spec is built from**, and for that same file-covered stage it carries the fitted rate. When no source yields a **finite positive** μ, a Gamma or Uniform stage is refused with a field-level `InlineError` and `TryBuildRunParameters` returns `null`.
- **Rationale:** B-010 made the coordinator honour the configured spread, and its residual defect was that Gamma's `Scale` and Uniform's `Min`/`Max` are *derived from* the mean, so substituting only `Mean` left them stale. The instinct was to add a re-derivation step. Probing the live panel first showed the premise was wrong: the comma-list rows already passed a concrete rate into `BuildSpec`, so their specs were complete. The real defect sat one branch away — a file-covered stage needs `rate = null` for coordinator precedence, but that same `null` was the spec's mean, leaving `Scale`/`Min`/`Max` as `NaN` for a stage whose mean the fit already knew. Collapsing both concerns into one variable is what produced it. Splitting them fixes the spec without touching the precedence the Path A contract depends on, and it is a smaller change than a `WithMeanOf` extension on `DistributionSpec`, because no new derivation is introduced: `BuildSpec` already re-derives from the mean it is given, and it now gets the real one.
- **Implementation details:** the refusal is scoped to **Gamma and Uniform only**. Those are the two families that store the mean a second time; the other four (Exponential, Deterministic, Normal, Lognormal) need no mean at build time, so a blank μ for them legitimately means "fit me at run time" (D-104/7C.5) — refusing them broke the Path A workflow §19.1 requires, in 9 tests. The condition is `double.IsFinite(mu) && mu > 0`, not just `> 0`: `double.TryParse("1e400")` returns `true` with value `+∞`, and in **rate-wise** mode that passed straight through and produced a Gamma with mean 0, `Scale` 0 and **no error at all**. Mean-wise mode hides this — the inversion turns `+∞` into 0 and the plain `> 0` test already refuses — so the regression test deliberately sets rate-wise mode, where it fails without the guard. The D-128 Start gate needed **no edit**: `CollectFitModeGaps` already resolves through `EffectiveMu` (fitted → comma list → row); it is pinned by tests instead, so gate and build cannot drift apart.
- **Impact:** (+) A file-loaded Gamma or Uniform stage no longer throws `ArgumentException` out of Core about a spread field the user never touched. (+) A blank μ that cannot be resolved fails at the field, naming the stage and the three places to enter μ. (+) The refusal-vs-fit-at-runtime split is now stated in one comment next to the code that implements it, rather than spread across two mental models. (−) Two rate variables per stage is more to hold in one's head than one, and the `specRate` value is only correct because `BuildSpec` re-derives from it — a future caller that passes a `rate` to `BuildSpec` directly would reintroduce the same class of bug. (−) The Start gate and `TryBuildRunParameters` resolve μ through two separate code paths (`EffectiveMu` and the local `specRate` chain); they are behaviourally equivalent today and test-pinned, but they are not one function.
- **Alternatives considered:** re-derive `Scale`/`Min`/`Max` in `SimulationCoordinator` when `with` changes the mean (rejected — it fixes the symptom one layer up, leaves the panel building an invalid spec, and would need a `WithMeanOf` on `DistributionSpec` to know the half-width; the mean is simply not unknown at build time, so passing it is more honest than reconstructing it); refuse blank μ for **every** family (rejected — deletes Path A, 9 failures); return `0`/default and let the coordinator complain (rejected — produces a silently wrong simulation instead of a refusal, which is the worse of the two failure modes); add a shared `ResolveMu(row, index)` used by both the gate and the build (deferred — it is the right shape, but the two paths are not yet divergent in behaviour, and consolidating them in the same change as the fix would have made the diff harder to review).

### D-160 — A server's bar is its **contribution** (`busy ÷ (c × operating time)`), one series per stage, amber as a marker, and a fixed `1/c` ceiling

- **Date:** 2026-09-29
- **Status:** Approved by the owner (N2 ruling, "GO"), implemented and verified.
- **Decision:** `UtilisationChartService` stops emitting one row per server at the server's raw utilisation and emits one row per server at its **contribution** — `PerServerUtilisation[i] / ServerCount`. `ChartControlBuilder.BuildUtilisationChart` draws **one `ColumnSeries` per stage** (null at every category that is not its own) instead of one series per server, paints deviating servers with a per-stage amber `ScatterSeries` on the same slot, and draws a dashed `LineSeries` per stage at the **equal-share benchmark** `StageUtilisation / ServerCount`. The y-axis is **fixed** at `1 / min(server count)`. The widget caption states all four facts in fixed text. Amber remains `|server utilisation − stage utilisation| > 0.15`.
- **Rationale:** The old bar height was the server's own utilisation, which made a stage's bars *sum* to something far above the stage's utilisation — a 3-doctor stage at 60% showed three 60% bars next to a metric card reading "60%". A reader comparing the chart to the table had to already know that the chart was on a different scale from the number it appeared to illustrate, and nothing on screen said so. Contribution fixes the arithmetic: a stage's bars now sum to exactly the stage utilisation printed beside them, so the chart and the table can be checked against each other. The fixed `1/c` ceiling is the other half of the same argument — a ceiling derived from the tallest bar *this* run produced would resize the axis whenever the balance changed, so two runs of the same clinic would not be comparable at a glance, and a bar could be silently clipped by a ceiling that happened to be too low.
- **Implementation details:** `ChartControlBuilder.BarAt(data, globalIndex)` is a named method rather than an inline `data.Bars[point.Index]` because the two are not the same lookup and the difference is invisible at the call site. Every series in the chart carries a value array spanning **all** categories with nulls where it has nothing to draw, so a LiveCharts point index is a position in the run-wide category list, not a position inside the reporting stage's own bars. Resolving the earlier version through the stage-local list threw `ArgumentOutOfRangeException` on hover for the last bar of any stage whose local list was shorter than its global offset — a 1/2/3 run threw on the sixth category. The fixed ceiling is `1d / Math.Max(1, data.Bars.Min(b => b.ServerCount))`, taken from **server counts** and never from the data, so it cannot clip: a bar reaches that ceiling only if a server in the smallest stage ran at 100% while the rest of the run was quiet. The four-sentence caption is a `const`, so the widget, the tests and the manual cannot drift apart.
- **Impact:** (+) The chart and the metrics table now agree by construction, and "contributions sum to the stage utilisation" is a checkable identity rather than a claim. (+) The equal-share line makes imbalance legible without arithmetic: a stage's bars straddle its own line. (+) A fixed ceiling makes two runs visually comparable and cannot clip. (−) A wide-only clinic (4+ servers everywhere) gets a compressed axis, because the honest ceiling for a 6-server stage is 1/6; that is the cost of a scale that does not move between runs. (−) The data now carries a `StageIndex` and a `ServerNumber` per row that no other consumer needs, kept because the axis order and the palette both key off the stage index. (−) The overlay series triple the series count (one column + one scatter + one line per stage), which is invisible because the legend is hidden, but it does mean a stage list of more than a handful produces more series than a reader might expect from a bar chart.
- **Alternatives considered:** keep raw utilisation as bar height and relabel the axis (rejected — the sum-then-exceeds-100% confusion survives, and the reader still has to divide in their head); one series per server with a shared colour per stage (rejected — it is what produced the null-heavy category axis in D-161, and it cannot paint a marker on top of a bar); derive the ceiling from the tallest bar in the run (rejected — the axis moves with the imbalance, which is the one thing the reader is trying to measure); clamp the ceiling to the tallest bar plus headroom (rejected — silently clips); a log or sqrt scale to fit wide stages (rejected — a bar chart whose heights are not proportional to their values cannot be read as contributions at all).

### D-161 — Category labels are an **axis** concern: fix the series shape *and* the `Labeler`, because LiveCharts2 ships a non-null default

- **Date:** 2026-09-29
- **Status:** Approved by the owner (N1 ruling, "GO"), implemented and verified.
- **Decision:** The utilisation chart's X axis gets an explicit categorical `Labeler` that maps the numeric category position back to its own text, alongside the change from one-series-per-server to one-series-per-stage. The two are required together, and neither alone fixes the symptom.
- **Rationale:** The X axis rendered only some of its category labels, and the obvious one-line fix — "assign `Axis.Labels`" — did not work, because LiveCharts2 2.0.5's `Axis.Labeler` is **non-null by default**. A default labeler that formats the numeric axis value wins over the attached `Labels` collection, so the strings were present, correct, and never drawn. Diagnosing that from the data alone is impossible: the service tests all passed, because the data was never wrong. It is only observable on the rendered axis, which is why `Phase8MChartControlTests` asserts against a built `CartesianChart` and not against `UtilisationChartData`. Separately, one `ColumnSeries` per server forced each series to pad the whole category list with nulls, and that null-heavy category is the second half of the label loss. Fixing only the labeler leaves a sparse axis; fixing only the series shape leaves the labeler shadowing the labels.
- **Implementation details:** `CreateChart` assigns `Labeler = index => labels[index]` for the categorical utilisation axis and sets `LabelsRotation = 30`, verified present on `Axis` by reflection before use. The required test `UtilisationChart_EveryCategoryHasAVisibleLabel` asserts all three halves on the real control: the `Labels` array equals the expected six `"<Stage> S<n>"` strings in stage order, `axis.Labeler(i)` returns `axis.Labels[i]` for every category, and the rotation is non-zero. `UtilisationChart_DrawsOneColumnAndOneAmberOverlayPerStagePlusEqualShareLines` pins the series composition (3 + 3 + 3 for a three-stage run) and checks that a stage's column is null outside its own slots.
- **Impact:** (+) Every category carries a visible label, which is the defect this decision exists to close. (+) The test suite can now catch a label regression, because it asserts on the axis rather than on the data. (+) Series count now scales with the number of *stages*, not the number of servers, so a six-server stage stops multiplying the chart's series. (−) The control-level tests need a rendering platform, so they are `[AvaloniaFact]` rather than plain `[Fact]` and cannot run in a bare `dotnet test` without the headless fixture. (−) `LabelRotation` is applied to every categorical axis the shared `CreateChart` builds, so the 30° tilt is now the default for queue and histogram categories too; that is an improvement, but it is a shared-code change rather than a per-widget one.
- **Alternatives considered:** set `Axis.Labels` only (rejected — demonstrably does nothing while the default labeler is non-null); null out the default `Labeler` and rely on `Labels` (rejected — depends on undocumented version behaviour, and the numeric formatter is the safer default to keep in place); switch to an `XAxis` type that renders category strings (rejected — a large change to the shared chart path to work around one default); label only the deviating bars and drop the rest (rejected — the reader cannot tell which category a bar belongs to, which is the whole reason for the labels).

### D-162 — The queue chart draws **step** lines, busiest stage first, with one unit of headroom above the tallest queue

- **Date:** 2026-09-29
- **Status:** Approved by the owner (N3-adjacent ruling), implemented and verified.
- **Decision:** `BuildQueueChart` uses `StepLineSeries<ObservablePoint>` per stage instead of smoothed `LineSeries`, orders the series by **descending** average queue length so the busiest stage is drawn first (behind) and the quietest last (on top), and fixes the y-axis maximum at `observed maximum + 1`.
- **Rationale:** The engine only changes a queue length at an event. A straight or smoothed segment between two samples draws a queue length the system never had — visually asserting a gradual drain that the simulation did not record, which is a fabricated value in a project whose whole purpose is not to fabricate. A step line is the honest shape for a quantity that is piecewise constant. The draw order matters for a second reason: the stages are opaque to each other, so a line drawn last covers the ones under it. Putting the busiest stage at the back means the *small* curve is the one that stays visible where they overlap, which is where the eye is already looking. The one-unit headroom keeps the tallest peak from touching the top border, where it reads as clipped.
- **Implementation details:** ordering is by the series' own average queue length, taken from `QueueLengthChartService` output, so it stays correct for any network shape. Because the sort reorders the series, the stage colour is resolved from the **original stage index** rather than the draw position — otherwise a quiet Doctor stage would silently take the colour that belonged to Reception. `QueueStageSeries.StageIndex` was added for exactly this, and the palette call site is where the mapping is made explicit. `QueueChart_DrawsStepLinesWithOneHeadroomAboveTheTallestQueue` asserts the concrete series type on the built chart and the `max + 1` axis bound; an earlier version of this test only located the builder method by reflection, which proved nothing about the type actually drawn.
- **Impact:** (+) The chart no longer draws queue lengths that never existed. (+) Overlapping stages stay readable without needing transparency or a legend trick. (+) The axis ceiling no longer collides with the tallest peak. (−) Sorting by average means a stage with a low average but one tall spike is drawn behind a busier stage and can be hidden at exactly the moment it matters; the average is the right tie-breaker for a typical run but is not the peak-aware ordering. (−) `QueueStageSeries` now carries a `StageIndex` that only the colour lookup needs.
- **Alternatives considered:** keep `LineSeries` and disable smoothing (rejected — still draws the diagonal, which is the actual defect); use a column/area chart per stage (rejected — the series overlap by design and area fills occlude worse than lines); keep declaration order and rely on transparency (rejected — the reader cannot tell which band is on top); sort ascending (rejected — the same reasoning inverted, hiding the quiet stage under the busy one); cap the axis at the observed maximum with no headroom (rejected — the peak reads as clipped against the frame).

### D-163 — One `StageColourPalette` service owns stage identity; four themed bases, hue-wrapped every four stages

- **Date:** 2026-09-29
- **Status:** Approved by the owner (N2 palette ruling), implemented and verified.
- **Decision:** `StageColourPalette.ForStageIndex(int)` is the single place that answers "what colour is this stage". It reads the four `ColorChartSeries1..4` tokens from `Theme.axaml` and wraps past the fourth with a hue shift of `15° × floor(index / 4)`. The queue chart, the waiting-time histogram, the utilisation chart, and the new dynamic stage legend all call it. `ChartTheme.axaml`'s `BrushChartSeries1..4` are repointed at those same tokens so no chart has a private palette.
- **Rationale:** Before this, each chart asked a resource dictionary for a colour by **series position**, so the same stage was a different colour in the queue chart than in the utilisation chart, and the utilisation chart's reordering made its own colours move between runs. Colour was not carrying stage identity; it was carrying draw order. That is a chart that cannot be read across panels, and it is the reason the new dynamic legend is necessary at all — a legend that has to restate the mapping proves the mapping was never shared. Keying on the stage index makes colour mean *stage* everywhere, so the legend is a restatement rather than a repair.
- **Implementation details:** the base colours are `#1B7A4C`, `#0B7285`, `#6B2FBA`, `#E54600` — chosen for separation in hue **and** lightness, because two adjacent bars in a categorical chart must be told apart without relying on hue alone. The wrap is hue rotation through Skia's HSL round-trip, cached per stage index so repeated calls are stable, with index 0 pinned to the first base colour. `ThemeColor(key, fallback)` reads through `Application.Current.Resources` and falls back to a hardcoded literal when no application is initialised, which is what lets the palette be exercised by plain `[Fact]` tests. `ImbalanceHighlight` is a separate, non-palette colour: amber is a **meaning** (deviation), not a stage, and it is deliberately never drawn from the stage palette.
- **Impact:** (+) One stage looks the same in every chart, which is what makes the cross-chart reading possible. (+) A run with more than four stages still gets distinct colours instead of silently repeating. (+) Changing the chart colours is now a one-file theme edit (§16.3). (−) The stage identity is carried on the data (`StageIndex` on queue series, waiting histogram and utilisation rows), so a chart built from data that predates this change would key off a default; all producers are updated together. (−) The palette caches, so a live theme swap would not be picked up without a cache clear — acceptable because the app has no runtime theme switch today. (−) The hue shift means stage 4 and stage 8 are the same colour at two lightnesses rather than two unrelated colours, which is a deliberate readability trade.
- **Alternatives considered:** keep per-chart colour lookup and add a legend that explains the mismatch (rejected — documents the bug instead of removing it); colour by server number within a stage (rejected — the amber flag already encodes the per-server dimension, and two colour channels would compete); add more base tokens instead of wrapping (rejected — an unbounded token list in the theme for a case that occurs once a run exceeds four stages); use a colour-blind-safe qualitative palette of eight (rejected — doubles the token count for a case the wrap already covers, and the existing four were specified by the owner).

### D-164 — "View calculations" is a **pure text builder** rendered by a dialog that already existed

- **Date:** 2026-09-29
- **Status:** Approved by the owner (calculations ruling), implemented and verified.
- **Decision:** `CalculationsTextBuilder.Build(result, parameters, sourceDescription)` is a pure static function producing the plain-text body. The Results panel grows one "View calculations" action that opens a `ThemedDialog` with that text, and `ThemedDialog` gains **optional** body content and an optional clipboard copy button. The three sections the user asked for (utilisation and derived busy time, flow balance, per-stage results) are joined by run configuration, the arrival process and the per-stage service processes, because a calculations panel that omits λ, μ and c is not a derivation the reader can follow.
- **Rationale:** These numbers are the defence of the whole simulation in the viva, and a derivation that lives in a view model is a derivation nobody can test. Making it a pure function means every rule it writes down — `ρ = λ / (c·μ)`, `utilisation = busy ÷ operating time`, `contribution × T` back to minutes — can be asserted headlessly against a real result, and the dialog becomes a renderer rather than a second source of truth. The existing `ThemedDialog` was already the app's confirmation surface, so extending it with an optional body and an optional copy button avoids a second dialog type for the same job. Optional rather than new-style is the important part: the message-only callers keep working untouched, and §16.2's "themed dialog, never OS-native" still holds in one implementation.
- **Implementation details:** busy time is **derived, not stored** — the engine records per-server utilisation, and `T` is the only route back to minutes, so each line is labelled `(derived)` and carries the utilisation it came from. That is deliberate honesty: a reader must be able to tell a measured figure from one reconstructed for display. `sourceDescription` is passed in as prose from `MainViewModel` ("fitted from …" / "entered manually") so the reader can tell which of the two configuration paths (AGENTS §19) produced the numbers. Nothing is per-network: a two-stage run prints two service rows and an eleven-bar run prints eleven utilisation rows. `MainViewModel.CompleteRun` now carries the `SimulationParameters` and the provenance string into `ResultsPanelViewModel`, so the dialog can describe the run it is attached to; the refusal path passes `null` and the builder returns the "no simulation has been run yet" body rather than throwing.
- **Impact:** (+) Every printed number is testable without a UI, and the tests assert on a real engine result rather than on a hand-built object. (+) One dialog implementation serves confirmations and derivations. (+) The reader can see which configuration path produced a run. (−) The builder takes three nullable inputs and defends each, so a caller can legitimately produce a thin panel. (−) The clipboard path goes through Avalonia's `IClipboard`, which is only available on a live `TopLevel`; the handler logs and reports rather than throwing when it is not, so the copy button is a no-op in a headless test rather than a failure. (−) `ResultsPanelViewModel` now holds the last parameters and provenance, which is state it did not have before and which must be cleared when results are reset or it will describe a run that is no longer on screen.
- **Alternatives considered:** build the text in the view model and bind it (rejected — untestable, and it puts a derivation in a class whose job is presentation state); add a new `CalculationsDialog` control (rejected — a second dialog implementation for one job, which §16.5 calls a defect); show the calculations inline under the metrics table instead of in a dialog (rejected — it would push the run's own metrics off screen and make the panel unbounded); store busy time in the engine so it need not be derived (rejected — a metric added to the result purely so a display can show it, which is the wrong owner for it).

### D-165 — The calculations dialog is its own `Window` with a two-column body; `Build()` is rendered *from* the rows, not walked beside them

- **Date:** 2026-09-29
- **Status:** Approved by the owner (5 rulings, including the full-refactor ruling over the minimal one), implemented and verified. **Supersedes part of D-164** — see "Reversal" below.
- **Decision:** (1) `CalculationsTextBuilder.BuildRows()` returns `IReadOnlyList<CalculationRow>`, where a row is `(Kind {Section, Field}, Label, Value, IndentLevel)`. (2) `Build()` — the flat, monospace, clipboard form — is now *rendered from* those rows rather than produced by a second traversal of the same data. (3) A new `Controls/CalculationsDialog.axaml` is a **dedicated `Window`**, not a `ThemedDialog` and not derived from one; it declares its own sizing in its own XAML (`Width=800`, `MinWidth=640`, `MaxWidth=1200`, `MinHeight=400`, `MaxHeight=800`, `CanResize=True`, no `Height`), lays its body out in a `Grid` with `ColumnDefinitions="Auto,*"` inside a `ScrollViewer`, and has a `*,Auto,Auto` footer (spacer, Copy, Close). (4) Section headings span both columns and **drop their `----` underline** on screen; `Build()` keeps it for the clipboard.
- **Rationale:** The clipping was not a starved column — there was no column. The body was a **single** `TextBlock` with `TextWrapping.NoWrap` inside a 440-pixel window, and the longest line is ~74 monospace characters. No width in that design would have been a real fix, because the label and the value could not be laid out independently at all. A `Grid` with an `Auto` label column and a `*` value column is the smallest change that makes the value column *exist*: a long stage name widens the labels, the value takes the remainder, and `TextWrapping.Wrap` moves an over-long value to the next line instead of deleting it. Truncating a figure would be worse than the bug being fixed — a clipped number is indistinguishable from a real one, in a project whose entire claim is that its numbers are not fabricated. On the single-traversal point: two walks over the same data are two things that can disagree, and the dialog and the clipboard disagreeing about what a run did is precisely the failure this project is arguing against. Rendering the flat text *from* the rows makes disagreement structurally impossible, and the 30 `Field()` call sites are byte-for-byte unchanged, so the clipboard format is provably the same (the Phase 8N test locks the two-space/`PadRight(42)`/colon contract).
- **Reversal of D-164:** D-164 explicitly rejected "add a new `CalculationsDialog` control" as "a second dialog implementation for one job, which §16.5 calls a defect". That reasoning was right for the 8M scope — at that point the job really was "show a paragraph and offer Copy", and one control did it. It stopped being true the moment the body needed a layout model a 440-pixel confirmation dialog cannot provide: the two surfaces are no longer the same job, they are the same *role* with different content shapes. `ThemedDialog` keeps its 440-pixel width, which is correct for the four callers that use it, and none of them changed. Recorded rather than quietly overwritten, because the reversal is the interesting part.
- **Implementation details:** `IndentLevel` is **derived**, not declared — the call sites already bake nesting into labels as leading spaces (`"  Doctor S1 — busy (derived)"`), and `Field()` reads that back as an indent and strips it, so no call site was touched. Invisible leading spaces are exactly the wrong way to indent in a proportional font, so the on-screen render uses layout and `Build()` re-adds the spaces. The `NoRunMessage` is a single `public static` string read by both shapes, so the empty case cannot say one thing on screen and another in the clipboard. The body grid is built in code because the row count is decided by the run and the column span varies by row kind; the window and footer stay declarative. Writing it exposed a latent defect — a dialog whose `Rows` were never assigned rendered a blank box — now fixed by building the body for the empty set in the constructor.
- **Impact:** (+) Values cannot be clipped, and cannot be silently wrong. (+) A six-stage or eleven-bar run grows the dialog and scrolls instead of hiding the buttons. (+) The dialog and the clipboard are now provably the same content. (+) The four `ThemedDialog` callers are untouched. (−) `Build()` is no longer a straight-line walk; it is a renderer, so the "one obvious way" property of that method is slightly reduced, bought back by the single traversal. (−) A second `Window` class now exists, with its own Escape/focus/copy handling (~40 lines duplicated from `ThemedDialog`) — a shared base was rejected because it would couple the two layouts again, but the duplication is real and is the obvious thing to revisit if a third dialog shape appears. (−) The section underline is visible in the clipboard and absent on screen, so the two renderings are not pixel-identical. That was ruled deliberate: the dashes are a monospace alignment artifact, not wording.
- **Alternatives considered:** widen `ThemedDialog` itself (rejected — it would resize all four confirmation dialogs, including a one-line "Clear all fields?"); set only `Width` and leave the single text block (rejected — the minimal option, and it makes the symptom less likely without making the layout correct; long stage names would still clip, and `PadRight(42)` means nothing in a proportional font); keep two independent traversals of the data (rejected — the drift risk is precisely what D-166 describes); keep the `----` underline on screen (rejected — a stray row of dashes under every heading in a grid); give the value column a `MaxWidth` to guarantee wrapping (rejected — a fixed width reintroduces the clipping at a narrower window size).

### D-166 — A screenshot test may not override a control's production sizing; screenshot evidence is append-only

- **Date:** 2026-09-29
- **Status:** Approved by the owner (root-cause ruling), implemented and verified.
- **Decision:** (1) **A test may not set `Width`, `MinWidth`, `MaxWidth` or `Height` on a control it is rendering.** If a test needs a different size, the sizing belongs in the control's own XAML. (2) **Never overwrite a screenshot cited as evidence of a known defect.** Always add a new file. Unreviewed frames may be regenerated freely. (3) The obsolete `Render_CalculationsDialog_SavePhase8mCalculationsPng` is deleted, and Phase 8N writes `phase-8n-calculations.png`.
- **Rationale:** The Phase 8M screenshot test set `Width = 760` on the dialog it built. The production path in `ResultsPanel` set **no width at all**, so the real dialog ran at `ThemedDialog`'s declared `Width="440"`. The frame was clean, every assertion was green, and the dialog a user opened was clipped — because the test was rendering a configuration no user could ever reach. A screenshot test that overrides the thing under test is not a weaker test; it is a test of a different program. The generalisation is the point: any test that supplies a value the app does not supply is asserting about a fiction, and the more confident it looks, the more it hides. The second rule exists because the natural instinct after finding a defect is to re-render the same filename, which deletes the evidence that it was ever broken.
- **Correction to the record:** B-012 originally read as though a headless frame had failed human review. It did not. The 8M frame was rendered at 760 px and was **clean**; the clipping was observed in the **running app** at 440 px. The two artefacts are different pictures, which is exactly why the 760-vs-440 mismatch went unnoticed for a whole phase. B-012 has been reworded to say what was actually seen, and the honest before/after pair is *the owner's app screenshot* (before) against `phase-8n-calculations.png` (after) — not the 8M frame, which is frozen as an example of the misleading artefact rather than as a picture of the bug. An earlier reconciliation also re-saved the 8M frame twice (05:23, 05:27) before the ruling existed; it was re-rendered from the same fixed fixture at the same 760 px, so it is materially the same image, but the overwrites are disclosed rather than glossed.
- **Impact:** (+) Screenshot evidence can no longer be destroyed by re-running the suite. (+) A layout regression now shows up as a failing assertion, because the test and production read the same declared size. (+) The 8M frame stays available as the worked example of this rule. (−) A test that legitimately needs a different size now has to change the control or be written at a different level, which is more friction than assigning a property. (−) The eight other frames remain regenerable and so are not reproducible artefacts; they are re-renders, and should not be cited as byte-stable evidence.
- **Alternatives considered:** assert the width in the test only (rejected — that is the defect restated; it would still permit a test and production to disagree); parameterise the render size and document the mismatch (rejected — the whole failure was a size the test chose and production did not); delete all screenshot tests (rejected — they are the only gate on §18's visual requirement, and 8M proved they catch real defects when written honestly); freeze every frame (rejected — the other ten have not been reviewed, so freezing them would trade a false-evidence risk for a stale-evidence risk); allow overwriting with a git-tracked history (rejected — `logs/` is not tracked, so there is no history to recover).

### D-169 — The calculations dialog's root is `Grid RowDefinitions="Auto,*,Auto"`, not a vertical `StackPanel`; `SizeToContent` is Manual with a declared `Height`

- **Date:** 2026-09-29
- **Status:** Approved by the owner (3 rulings after a root-cause report), implemented and verified. **Supersedes the "no fixed `Height`" clause of D-165** — see "Reversal" below.
- **Decision:** (1) The window root is `Grid RowDefinitions="Auto,*,Auto"` — title in row 0, `ScrollViewer` in row 1, footer in row 2. (2) `SizeToContent="Manual"` with an explicit `Height="800"`. (3) The title keeps its own padding; the footer is a `Border` with `ThicknessSpaceM` padding and `BorderThickness="0,1,0,0"` in `BrushBorderDefault`. The body `Grid ColumnDefinitions="Auto,*"`, `BuildRows()`, `Build()`, and the default `Width` are untouched.
- **Rationale:** D-165 diagnosed the wrong structure and the owner found the consequence by hand: shrinking the dialog vertically made the footer buttons vanish. The predicted cause — the footer sitting *inside* the `ScrollViewer` — was **false**; it was already a sibling. The real cause was the container. A **vertical `StackPanel` arranges every child at its desired height and never shrinks one to fit.** Once the children wanted more room than the window had, the excess spilled below the bottom edge and the *last* child — the footer — went with it. Measured against the pre-fix layout, with a ten-stage run on an 800 px window: the Copy and Close buttons were laid out at **y ≈ 2713**, about 1900 px below the bottom edge, and the `ScrollViewer` reported **`Extent.Height = Viewport.Height = 2632`** — extent equal to viewport means nothing to scroll, which is the second half of the report ("scrolling stops"). The overflow was *past* the window, never *inside* the viewer, so `VerticalScrollBarVisibility="Auto"` had nothing to react to.
  Three rows state the same intent properly: `Auto` for the title's natural height, `*` for the body so it absorbs whatever is left, `Auto` for the footer so it keeps its natural height and is always present. The `*` row is bounded by the `Window`, which is what replaces the `MaxHeight` the `ScrollViewer` never had. A `MaxHeight` on the viewer would have been the local patch; it would have fixed the scrolling and left the footer sitting in an unbounded stack, one content change away from the same bug.
- **`SizeToContent` is the second, independent defect.** With `SizeToContent="Height"` the window sizes itself from its content, so the user's drag is contested: in the headless harness the resize was **rejected outright**, `Bounds.Height` staying at 800 whatever height was requested. That is why the two symptoms arrived together and why a "just cap the height" patch would not have been enough. `SizeToContent` and user resize are mutually exclusive; the window has to take its size from the user.
- **Reversal of D-165:** D-165 recorded `no fixed Height` as a feature, and one of its tests asserted `double.IsNaN(dialog.Height)` to lock it. That reasoning was right *given a vertical `StackPanel`*: with no row structure, the only way to stop a long run pushing the buttons off the bottom was to never declare a height and let the window grow instead. The ruling was to preserve the symptom's cure, not the symptom. Once the root became a three-row `Grid`, the buttons could not be pushed out at any height, so the prohibition was retired and the test rewritten as `CalculationsDialog_DeclaredHeight_IsBoundedAndTheBodyTakesTheRemainder`. Recorded rather than quietly overwritten, because the reversal is the interesting part: the rule was not wrong, it was load-bearing for a layout that was itself wrong.
- **Implementation details:** `Height="800"` preserves the default a long run already opened at (content height clamped to `MaxHeight=800`). The visible change is that a *short* run now also opens at 800 instead of collapsing to `MinHeight=400` — flagged to the owner before implementation and ruled the correct trade, because a dialog that respects the user's resize is worth more than one that shrinks itself to fit a short list. The title was **kept**: the first proposed layout had a two-row `Grid` with no home for it, and putting the title in a `StackPanel` inside row 0 would have recreated the exact defect being fixed. `BrushBorderDefault` was confirmed to exist (`Theme.axaml:85`) before the footer separator was written against it.
- **Two test-quality findings, both of which would have let a broken dialog pass:**
  (1) **`IsEffectivelyVisible` is a flag check, not a bounds check.** It returned `True` for a button sitting 1914 px outside the window. The test asserts it *and* a `TranslatePoint`-based position check; the position check is the one that catches the bug, and its comment now says so. An assertion that reads like the meaningful one while doing nothing is worse than no assertion.
  (2) **A resize test that does not verify the resize is a default-size test.** The first version of these tests set `Height = 300` after `Show()` and passed — against a dialog that had never shrunk, and would have passed against the broken layout too. The headless platform applies a window resize through the dispatcher, so `UpdateLayout()` alone is not enough; `ResizeAndSettle` pumps the queue and then **asserts the height actually decreased**, so the test cannot silently degrade. The 8M frame and D-166's sizing rule could not have caught this bug: the default size is not the failing size.
- **Impact:** (+) The footer is now unreachable-by-construction rather than unreachable-in-practice. (+) The body scrolls at every window size, not just large ones. (+) `ScrollViewer` needs no `MaxHeight`. (+) A resize regression is now caught by a test that fails, verified by reverting the XAML: **5 of 15 fail against the pre-fix layout, 0 against the fix.** (−) A fixed `Height` is a size the user can change but the app cannot; the auto-shrinking-to-fit behaviour is gone, deliberately. (−) The `Auto,*,Auto` root assumes the body is the only scrolling region. A future third region needs a fourth row, and someone must notice that the `*` went to the wrong one. (−) The retired `double.IsNaN(Height)` assertion means a future "no fixed Height" regression would be caught by the row-structure test instead, which is a weaker signal than a direct assertion — accepted, because the row structure is the actual invariant now.
- **Alternatives considered:** put the footer in a `DockPanel` with `DockPanel.Dock=Bottom` (rejected — correct in principle and one line, but it leaves the body's height to a `*` row implicit and the failure mode is the same silent overflow if the dock is ever changed; the explicit three rows state the intent in the place a reader looks). Cap the `ScrollViewer` with `MaxHeight` and leave the `StackPanel` (rejected — fixes the scrolling, leaves the footer in an unbounded stack). Keep `SizeToContent="Height"` and rely on `MaxHeight` (rejected — the window fights the user's drag, measured). Drop the title to fit a two-row grid (rejected — the title is a required label per §16.7, and removing it to simplify a layout is backwards). Leave the screenshot at the default size (rejected — the default size is the size where the bug does not appear; the resized frame is the only one that shows the failure, and `phase-8n-calculations.png` is left untouched as the pre-D-169 artefact it is).

### D-170 — The bottom buffer is a trailing element inside the scrollable content, never `ScrollViewer.Padding`

- **Date:** 2026-09-29
- **Status:** Approved by the owner (bottom-buffer ruling), implemented and verified.
- **Decision:** The calculations dialog's body ends with a real spacer — `BottomBuffer`, a `Border` of `SpaceL` height — as the **last child of the `StackPanel` inside the `ScrollViewer`**. The content is wrapped in a `Border Padding="{DynamicResource ThicknessSpaceL}"`, and `RowsHost` carries **no** `Padding`. The footer, the `Auto,*,Auto` root, the body `Grid`, `BuildRows()` and `Build()` are untouched.
- **Rationale:** The owner's report was that the last lines of the per-stage result sat under the footer's top edge at maximum scroll. The cause is the one D-142 already measured for the config panel, and the reason the fix cannot be padding: **a `ScrollViewer`'s own `Padding` is not part of its scrollable extent.** D-142's numbers were `extent = content − 2 × padding`, so increasing it cannot give the user one more pixel of travel — the last row would still arrive flush against the footer's edge. The buffer has to be an element inside the content so that `Extent.Height` accounts for it. A trailing element is also the only version of this fix that is self-describing: `BottomBuffer` says what it is, and a reader who removes it sees a named absence rather than a spacing value that silently means something else.
- **Implementation details:** there is no `SpaceXl` token; the scale is `SpaceS=12`, `SpaceM=16`, `SpaceL=24`. The spacer is therefore `SpaceL` (24), and it sits inside a `ThicknessSpaceL` (24) content `Border`, so the clear space at maximum scroll is **48 px** — more than the ~32 px asked for, and the same arrangement D-142 landed on for the config panel. The `Border` was kept rather than folding its padding into the spacer because the content needs horizontal inset from the viewport edge too, and one element doing both would mean a second, differently-sized spacer per axis. `CalculationsDialog_HasBottomBuffer` asserts the element exists, is the last child, and has real height; `CalculationsDialog_LastLineNotClippedAtScrollBottom` asserts the **position** — the deepest body `TextBlock` ends at or above the footer's top edge at maximum offset — because the height is the means and the clearance is the end (D-169's rule). The frame is `phase-8n-calculations-buffer.png`, a **new** file: `phase-8n-calculations.png` is the frozen pre-D-169 artefact and `phase-8n-calculations-resized.png` is D-169's evidence, so neither was re-rendered (D-166).
- **Verified by reverting the XAML.** With `BottomBuffer` deleted and nothing else changed: `CalculationsDialog_HasBottomBuffer` fails (no trailing element) and `CalculationsDialog_LastLineNotClippedAtScrollBottom` fails, reporting **26.0 px of clearance** against the required 32 px. With the fix in place both pass, at **50 px** of clearance.
- **A test that passes after you delete the fix is not testing the fix.** The first version of the position test asserted only `lastBottom <= footerTop` — "the line is not *under* the footer" — and **it passed with the buffer removed**, because the content `Border`'s own `ThicknessSpaceL` padding already supplies 24 px. A non-overlap assertion measured nothing the padding did not already provide, so it would have been a green gate standing over the reported defect. The test now asserts the owner's figure (32 px, a named constant) rather than a sign, and the render test that writes the frame uses the same threshold so the frame is evidence of the buffer rather than of the padding. This is D-169's lesson again in a new form: after writing a fix, delete it and confirm the test goes red. A test that stays green is measuring something else.
- **Impact:** (+) The last line of any run is readable at the bottom of the scroll. (+) The fix is testable as a position, not as a feeling. (+) The scrollbar now travels the full content height, so the end of the content is actually reachable. (−) Every run's dialog is 24 px taller than it was, for the buffer. (−) The buffer is a fixed size rather than a function of the footer, so if the footer ever grows to two lines the clearance shrinks and the test will catch it, but nothing makes it adapt. (−) A future third row in the root grid does not change this; the spacer is inside the body either way.
- **Alternatives considered:** `ScrollViewer.Padding` (rejected — the owner's explicit prohibition, and D-142 measured that it does not enter the extent); `Margin` on the last row (rejected — the last row is one of thirty `Field()` call sites' output and its identity changes with the run, so there is no stable thing to hang a margin on); a `Spacer`/`*` row inside the body `StackPanel` (rejected — inside a vertical stack a `*`-height row is not bounded, which is the D-169 defect in miniature); `Height` on the `ContentControl` (rejected — it would clip rather than scroll). The requested 32 px became 48 px because the two nearest existing tokens are 24 and, per §16.3, a hardcoded literal in a layout is the thing that makes theming fail; the surplus was reported to the owner rather than rounded down.

### D-171 — Per-server utilisation and its stage contribution are **both** shown wherever a per-server utilisation appears

- **Date:** 2026-09-29
- **Status:** Approved by the owner (contribution ruling), implemented and verified.
- **Decision:** Every surface that shows a per-server utilisation shows its **contribution** beside it, computed at display time as `perServerUtilisation / stage.ServerCount`. **No engine change, no new field on `StageMetrics`, no new stored metric.** The three surfaces are the utilisation chart's bar tooltips, the "Per-server detail" rows under the chart, and the calculations dialog's `UTILISATION` block; the CLI's per-server lines were updated in the same pass so the two reporting paths cannot disagree.
- **Rationale:** the chart is drawn at the contribution (D-160), so a bar's **height is not the server's utilisation** — it is that server's share of its stage's capacity. A 37.75 % bar means a server that is 75.5 % busy on a 2-server stage, and the same 37.75 % bar on a 1-server stage would mean a server that is 37.75 % busy. Showing one number makes the reader guess which; showing both lets them divide one by the server count to get the other, which is the whole point of printing the count. It also fixes a real ambiguity in the *old* text: the detail row read `S2: 16.67% (stage util 50.00%)` with no indication that 16.67 % was a share rather than a load, so a reader comparing it to the stage figure saw a contradiction rather than a relationship. The two numbers are only meaningful as a pair, and the arithmetic is worth more to a viva examiner than either figure alone: **utilisations do not sum, contributions do.** That sentence appears in the calculations block and in the row text is arranged so the reader can check it.
- **Implementation details:** the contribution is derived in `UtilisationChartService` and carried on `UtilisationBarRow` (D-160) and now on `UtilisationServerDetail`, which gained `ServerUtilisation` and `ServerCount` as `init`-only properties populated from the bar. Both are display values on a presentation record; the engine's `StageMetrics.PerServerUtilisation` and `ServerCount` remain the only stored figures, and the divisor prefers the stage's own `ServerCount` with the per-server list length as the fallback. `ResultsPanelViewModel.FormatPerServerDetail` now reads `"Reception S2: 50.00% busy, contributes 25.00% of stage  (stage util 50.00%)"`, so the sentence itself names which is which.

- **Amended 2026-10-03 by D-187:** the *sentence* form named above is superseded. The per-server listing is now a real table whose column headers (`Busy`, `Contrib.`, `Stage util`) carry the naming role the sentence gave, and `FormatPerServerDetail` no longer exists — it is `BuildPerServerRows`, returning `PerServerDetailRow` records. D-171's substance is untouched: both numbers are still on the row, side by side, so the division remains checkable on screen. The calculations-dialog lines (`Rule`, the per-server division, the contributions sum) are unchanged. `CalculationsTextBuilder` prints a definition line, a per-server `— contribution` line carrying its own division (`6.37 ÷ (2 × 158.19)`), and a per-stage `— contributions sum` line showing the addition and that it matches the stage figure, so the derivation is reproducible from the screen rather than trusted. The **outlier** tooltip was updated too: it reports a deviation from the stage mean, and the mean is the mean of per-server utilisations (D-121), so a delta with neither number beside it is unverifiable.
- **The c = 1 case is a real case, not an edge case.** On a 1-server stage the contribution **equals** the server's own utilisation, and the two sums are equal by definition. The first version of `PerServerDisplay_StageTotalEqualsSumOfContributions` asserted "utilisations do not sum" for every stage and failed on Reception for exactly that reason — the test was wrong, not the code, and the fix is to branch on the server count rather than to weaken the assertion. The fixture keeps a c = 1 stage precisely so a formula that divided by `c + 1` cannot pass.
- **A finding about the screenshot surface:** the "Per-server detail" rows live in a `CollapsibleSection` that ships `IsExpanded="False"`, and its `ItemsControl` **does not realise its item containers while the section is closed** — expanding it in the headless tree still produced no row `TextBlock`s. A window capture of that surface would therefore have been a frame with no rows in it, which is the D-166 failure in a new dress: a confident green frame that shows nothing. The evidence surface is the **calculations dialog**, which renders every row unconditionally and is the receipt a viva examiner actually reads. The finding is recorded rather than fixed here because changing the section's default expansion is a UX ruling, not a test fix.
- **Impact:** (+) The chart can be read without knowing what its axis means. (+) A per-server figure and the stage figure stop looking contradictory. (+) The CLI, the chart and the dialog now print the same two numbers, so the two reporting paths cannot drift. (+) The "contributions sum" line turns a claim into a check the reader can perform on screen. (−) The detail rows are wider, so they wrap at 640 px. (−) Two numbers per server is more to read than one, which is the deliberate cost. (−) `UtilisationServerDetail` now carries two derived fields that duplicate values already on the matching `UtilisationBarRow`; a caller could construct a detail row whose two numbers disagree, and only the tests catch that. Building a detail row from its bar is the only construction used in production.
- **Alternatives considered:** add `Contribution` to `StageMetrics` in Core (rejected — a stored metric whose only consumer is a display, in the engine, is the wrong owner; the owner's ruling was explicitly no new field); show only the contribution and put the definition in the chart caption (rejected — a caption is read once, the per-server numbers are read per server, and a single-server stage's bar would still read wrong to anyone who skipped the caption); show only the server's own utilisation and abandon the contribution scale (rejected — the contribution scale is what makes an eleven-bar chart's y-axis ceiling 100 % and is load-bearing for D-160's caption and the equal-share reference line); show both in the tooltip only and leave the printed rows alone (rejected — the calculations dialog is the artefact a viva examiner reads, and a number that is only available on hover is a number the reader cannot copy); add a per-server table to the metrics grid (rejected — no per-server rows exist there today and inventing one is out of scope for this ruling).

### D-172 — The observation window is derived from `session_date` in OPERATING minutes, and it is input-side only

- **Date:** 2026-09-29
- **Status:** Approved by the owner (five rulings: clock change, window semantics, window-λ denominator, preset list, custom hours), implemented and verified.
- **Decision:** (1) The clinic day is **08:15–11:00**, 165 operating minutes (2.75 h) — the earlier 09:00–11:00 in `AGENTS.md` and `CONTEXT.md` was wrong and is corrected here and in both files. (2) A new optional `session_date` column declares the operating session a row belongs to; absent, the file is a single session and the pre-8O behaviour is preserved byte-for-byte. (3) A new `ObservationWindowService` derives the window as **distinct** session dates filtered to clinic-open days, and returns null when none are open. (4) The dropdown offers `Auto (from file)`, 1 day, 3 days, 1 week, 2 weeks, 1 month, `Custom…` — at 1, 3, 5, 10 and 20 **operating** sessions, which is 165, 495, 825, 1650 and 3300 operating minutes respectively (1 session = 165 min = 2.75 h). (5) Custom takes operating **hours**; the day count is floored for internal arithmetic but the UI speaks in hours and minutes.
- **Rationale:** Without the column there is no way to tell a patient who arrived Monday 08:15 from one who arrived Tuesday 08:15, and every derived quantity silently mixes them. The choice of **operating** rather than wall-clock minutes is the whole content of this decision: a file running Monday to the following Monday spans seven calendar days but six operating sessions, and the difference is 165 minutes in which no patient could have arrived. Counting them would divide the arrival count by time the clinic was shut and produce a rate lower than anything the data supports. The old Time-span dropdown counted **calendar** days for exactly this reason, which is why "1 week" used to mean six generator days for a five-day clinic (D-174). The service is **input-side** and has no authority over how long a simulation runs; mixing those two meanings is the coupling D-174 removes, and extracting the service is what makes the separation visible in the type system rather than in a comment.
- **Implementation details:** `ObservationWindow(int OperatingDays, double OperatingMinutes)` is a record; `FromSessionDates` is the one rule, and `Resolve` applies a preset over the auto-detected value. "One month" is four operating weeks (4 × 5 × 165 = 3300) — an approximation **declared**, not derived, because there is no calendar month of this clinic to count. Friday and Sunday rows are **validator-clean** and excluded only here: `DataBindingResult.IsUsable` is false whenever the validator reports *any* issue, so flagging a Friday as a problem would reject the whole file and refuse the fit (ruling 5). All-weekend input returns null, and the panel says `No operating sessions detected in this file.` rather than showing an infinite rate.
- **The distinctness finding, and why it is a correctness issue rather than cosmetics:** `DataAnalyzer` accumulated one `DateOnly` per parsed row, so the six-day, 60-row fixture published 60 "days". `ObservationWindowService` de-duplicated internally, so the window arithmetic was right and the tests passed — the defect was invisible in the output and would have surfaced in any consumer that reasoned about the published set. The fix is `sessionDates.Distinct()` in **first-appearance order**, so the picker lists days the way the file shows them. `SessionDates_AreDistinctDates_InFileOrder` now asserts count *and* membership *and* order; a count-only assertion would pass for a different set of six dates.
- **Impact:** (+) A multi-day file's arrival rate is computable at all, and the two estimators below stop disagreeing for no reason. (+) Operating minutes are stated on screen, so a reader can check the division. (+) Friday rows are no longer a data error. (−) Two date formats and a new column are new things for a user's spreadsheet to get wrong; the accepted set is ISO date, ISO datetime with space or `T`, and `DD/MM/YYYY`, and an unparseable value is an issue rather than a guess. (−) "One month" is four weeks by construction and will disagree with a user counting calendar days. (−) `DataAnalyzer` reads the session column itself rather than receiving it from the validator, because the validator's contract is a list of issues and widening it to carry data couples "what is wrong" to "what was read" — one extra pass over the rows is the cheaper trade.
- **Alternatives considered:** count calendar days (rejected — divides by time the clinic was shut, and it is the exact error D-174 corrects); make `session_date` mandatory (rejected — every existing sample and every user's single-day file would be rejected, and FR-DATA-11's removal shows the project is willing to make a column optional but not to break Path B); flag weekend rows in the validator (rejected — `IsUsable` goes false on any issue, so a legitimate Friday would refuse the whole fit); derive the window from min/max arrival time (rejected — the file is only a SAMPLE of the days the clinic ran, so its span understates the observation window; the column is the only statement of intent a file can make); put the window on `SimulationParameters` (rejected — it is derived from the file, not configured, and re-deriving it per run would be a second answer to a question the file already answers).

### D-173 — Two arrival-rate estimates are always shown, and the CHOICE travels on `SimulationParameters` — not the number

- **Date:** 2026-09-29
- **Status:** Approved by the owner (five rulings: show both, show the divergence, name the divisors, window-λ as default-able, one owner), implemented and verified.
- **Decision:** (1) **MLE λ** = `1 ÷ mean(within-session inter-arrival gaps)`, cross-session gaps excluded. **Window λ** = `total arrivals ÷ the selected window's operating minutes`. Both are always displayed with their divisors named, and the divergence between them is stated in percent with its direction. (2) The user picks which drives the run; **MLE is the default** because it is what the course teaches and what every pre-existing result was produced with. (3) `SimulationParameters` carries `LambdaSource { Mle, Window }` — the **choice**, not the chosen number. (4) `MainViewModel` owns the choice; the Input tab and config panel read and write it through delegates.
- **Rationale:** On the six-session fixture the two differ by 55 %, and neither is a correction of the other: MLE describes the rate *while patients were arriving*, window λ the rate *across the whole session including the idle tail*. Showing only one hides a real modelling choice the user has to make, and showing both without saying which ran is worse than showing neither. Carrying the **number** in `ManualArrivalRate` would have been the smaller edit and was rejected on a specific ground: it would dress a value the app **fitted** from the user's data as one the user **typed**, and that record is read back to label the run's provenance in the calculations dialog. A provenance field that cannot distinguish fitted from manual is worse than no provenance field.
- **Implementation details:** `DataBindingResult.FittedArrivalRate` keeps its name and meaning, and `WindowLambda` / `ObservedWindow` / `SessionDates` are new beside it — no `MleLambda` alias, so nothing existing has to be renamed. The MLE sample and the **reported** inter-arrival sample are the same `withinSessionGaps` list computed once: reporting 59 gaps while fitting on 54 would put a negative overnight gap into a histogram whose PDF has no negative support, and the Input tab's chi-square verdict would then be about a sample the engine never used. The coordinator's chain is `ManualArrivalRate ?? (Window ? selected-or-fitted window λ ?? MLE : MLE)` — window λ falls back to MLE rather than refusing a run, because a display preference is not a reason to fail a simulation the user can otherwise perform.
- **The seam defect this decision had to grow an override for.** `DataBindingResult.WindowLambda` is fixed at analysis time from the **auto-detected** window, so a user who picked "1 week" on a six-day file had changed the divisor — and the first implementation displayed 60 ÷ 825 while the coordinator read 60 ÷ 990. Two numbers, one on screen, neither contradicting the other in any way a user could detect. `SimulationParameters.WindowLambdaOverride` carries the Input tab's selected-window figure, which is the same value the panel renders, so the two cannot diverge. It is null when the Input tab was not involved (the CLI builds parameters directly), and the coordinator falls back — the same defence in depth D-128 established for the Start gate. The override is preferred over the binding's figure only for the window estimate; the auto-detected window is still what the calculations dialog reports as **observed**, because that is a statement about the file rather than about the run.
- **Verification, by reverting.** Each of the seven defects fixed under this phase has a test that **fails when the fix is reverted**: 7 of 42 red with the fixes removed, 0 with them in place. `SelectedWindow_ChangesTheRateTheRunUses` asserts against the rate the **engine generated**, not the view model's own copy — a view model agreeing with itself is not evidence that the run used the figure. Two test corrections were needed along the way and are recorded because both were wrong tests rather than wrong code: the custom-window test asserted "5.5" appeared in the readout when the readout reports the divisor (330 minutes) by design, and the run-path test initially used a single 165-minute clinic day, whose ~12 inter-arrival gaps cannot support a 5 % tolerance — at that sample size the test was measuring the seed.
- **Impact:** (+) A modelling choice the user should be making is visible and made. (+) The run's λ and its provenance are both recoverable from the record. (+) A six-day file no longer produces a window λ that silently disagrees with the MLE shown beside it. (−) Two estimates must be explained to a viva examiner, which is more work than one — that is the deliberate cost, and the divergence sentence is written to be read aloud. (−) `WindowLambdaOverride` is a second source of a number that also lives on the binding, kept honest only by construction (the same value is rendered and carried) and by a test that reads the engine's rate back. (−) The divergence note is hidden while MLE is selected, so a user who never switches never reads it.
- **Alternatives considered:** pick one estimator silently (rejected — the choice is the deliverable, and the 55 % gap is exactly why it matters); make window λ the default (rejected — it would move every historical number without being asked, and MLE is the taught estimator); put the chosen number in `ManualArrivalRate` (rejected — destroys the fitted/manual distinction, above); recompute the binding on every dropdown change (rejected — re-reads the file from disk to change a divisor, and would make the auto-detected window, which the file still describes, depend on a display control); refuse a run when window λ is unavailable (rejected — a preference is not a validity condition); show the estimates only in the calculations dialog (rejected — the dialog is a receipt, not a decision surface; the choice must be made where the numbers are).

### D-174 — Horizon's "Time span" dropdown split: calendar length comes from Days, diagnostic minutes from Duration

- **Date:** 2026-09-29
- **Status:** Approved by the owner (six rulings: defect statement, default value, rename, visibility, preset set, default ordering), implemented and verified.
- **Decision:** (1) The single `Time span` dropdown is **removed**. A calendar run's length comes only from the **Days** field (`RunMode.GeneratorDays`); a diagnostic trace's arrival window comes only from a new **Duration** dropdown, **visible in diagnostic mode alone**. (2) `DiagnosticDurationPreset { OneHour, FifteenMinutes, CustomMinutes }`, options in that order, default **1 hour** = 60 minutes. (3) The free-text field backs only `Custom minutes…` and validates on blur. `TimeSpanPreset`, `ResolveGeneratorDays` and the old custom-days field are deleted.
- **Rationale:** One control drove two unrelated quantities, and a value in the diagnostic set was silently reinterpreted as a day count. "1 week" meant 5 **operating** days in the run length but 6 **calendar** days as a generator count, so a five-day clinic ran for six — a run whose length did not match the clinic it models, and one no assertion noticed, because the arithmetic in each place was individually correct. The default was worse: it was **10000 minutes**, roughly four operating sessions, which produced a trace too long to read and made the dropdown's first option a value no user would choose. Splitting the control means each quantity has one owner, and the two cannot be reconciled by a label.
- **Implementation details:** `ResolveDiagnosticMinutes()` returns 60, 15, or the validated field. **A calendar run does not read the field at all** — it carries `DefaultDiagnosticMinutes` (a named constant) in `HorizonMinutes` because the record's field is not optional, and that number is inert for the mode. Reading it unconditionally was a real defect: a user who mistyped the custom value, switched to Multi-day, and pressed Run got a silent refusal about a control scrolled out of sight. `CalendarMode_IgnoresAnInvalidDiagnosticDuration` and its mirror `DiagnosticMode_RefusesAnInvalidDuration` pin both directions, because the first would pass just as well if the field were ignored everywhere.
- **The assertion that had to change, and why the old one was worse than useless.** `Horizon_DiagnosticDurationDoesNotDriveCalendarRunLength` asserted that a calendar run's `HorizonMinutes` still equalled the custom value — documenting an earlier draft's "harmless pass-through". Harmless is not what it was: the record then carried 10000 minutes beside a 3-day run, which is a second copy of a duration that can disagree with the first, readable by anyone inspecting the parameters. The test now asserts the custom value does **not** reach the record, which is a stronger statement of the same intent. Three `Phase7ATests` duration tests also selected no run mode, so they read a field their mode ignores; the 15-minute one failed and the 1-hour one **passed for the wrong reason** (60 is also the value a calendar run carries), so all three now select diagnostic mode explicitly.
- **Impact:** (+) A run's length is traceable to one field. (+) "1 week" no longer runs a five-day clinic for six days. (+) The diagnostic default produces a readable trace. (+) The custom field's error can no longer refuse a run that never reads it. (−) One more control on the panel, and the diagnostic-only visibility is a thing to get wrong — hence the test pair that pins both directions rather than one. (−) A calendar run's `HorizonMinutes` is now a placeholder rather than a mirror, so a reader inspecting parameters sees 60 where it once saw 10000; the constant's doc comment says why, because a value with no explanation is worse than the pass-through it replaced.
- **Alternatives considered:** keep one dropdown and re-label the calendar options in operating days (rejected — leaves one control answering two questions, which is the defect; the user still cannot tell which question a value answers); keep the coupled dropdown and document it (rejected — a documented trap is still a trap, and 1 week → 6 generator days is not a labelling problem); add a second dropdown beside the first (rejected — two controls on screen where one is inert for the active mode is worse than one control per mode); default the diagnostic to 15 minutes (rejected — too short to show a queue forming; 1 hour is the smallest window in which the multi-stage interaction is visible, and it is the first option so the dropdown opens on the value in force); drop the custom option (rejected — the course asks for a run of a length the user chooses, and 60/15 do not cover it); refuse a calendar run whose hidden field is invalid (rejected — a mode must not fail on a control it does not show).

### D-175 — Phase 8O screenshot frames are new files, and the Input tab's custom-hours field uses the shared `ValidatedField`

- **Date:** 2026-09-29
- **Status:** Approved by the owner (Phase 8O rulings 5 and 9), implemented and verified.
- **Decision:** (1) Phase 8O writes **five new** frames: `phase-8o-input-single-session.png`, `phase-8o-input-multiday.png`, `phase-8o-horizon-clean.png`, `phase-8o-horizon-diagnostic.png`, `phase-8o-calculations.png`. No Phase 8N frame is re-rendered. (2) The custom-hours input is the shared `ValidatedField` control — label, watermark, unit, tooltip, help anchor, 2 px red border, error icon, cause-and-remedy text, accessible name — not a hand-rolled `TextBox` plus a `TextBlock`.
- **Rationale:** D-166 is append-only because re-rendering a filename destroys the evidence a defect existed. The 8O frames have never been reviewed, so regenerating them is free and the rule does not bite — but the five names are new, which is what keeps the 8N evidence intact and byte-identical (verified: `phase-8n-calculations.png` still hashes `3fdac6213e55005e72845529bbc52ff8`). The second ruling is §16.5's: "duplicating UI logic is a defect". The first version of the custom-hours row was a `TextBox` with a red `TextBlock` under it, which is `ValidatedField` with four of its features removed — the error message, the border state, the icon, and the accessible name each had to be remembered separately, and every one of them is a §16.4 checklist line. The control already did all of it and was already built.
- **The fields the reworked control exposed.** The old caption read "operating hours (internal: whole operating days, floored)" — an implementation note shown to a user, describing arithmetic the user does not perform and inviting them to wonder why their 5.5 became 3. The label is now "Custom window (operating hours)" with the unit shown as `h`, and the tooltip carries the conversion ("one clinic session is 2.75 hours, so 5.5 is two") where a user who wants it can find it. The error text names the cause, the value entered, and a valid example, per §16.9.
- **The first screenshot run found two things the unit tests had not.** The multiday frame's assertion on the window-λ readout failed because the readout named only the divisor, not the window it came from — a reader could not tell which of the seven preset options the number belonged to. The text now ends "across 6 operating days (990 operating minutes)". The calculations frame could not run at all: the fixture's rows all exit at Screening, so the fitted `p_exit` is 1.0 and the coordinator correctly refuses a three-stage network with no downstream route, and the doctor cells are blank so the third stage has no μ. Both were **correct refusals**, and the test now does what the refusal message recommends (override `p_exit`) and supplies the μ for the stage the file does not cover — the Path A fallback AGENTS §19.3 already specifies. Neither was a bug in the app; both were the test asking for a run that a user could not perform.
- **Impact:** (+) Five frames exist for the phase and the 8N evidence is provably intact. (+) The custom-hours field satisfies §16.4 and §16.9 by construction instead of by four remembered lines. (+) A test that renders a frame asserts the window-λ readout names its window, which is a documentation property of the panel, not just of the test. (−) `ValidatedField` brings its own label row, so the custom window is laid out slightly taller than the old inline row; the screenshot frames are the record of how it looks, and they await owner review. (−) `HelpAnchor="observation-window"` requires a matching guide section, so `docs/USER_MANUAL.md` must gain one or the `?` icon deep-links nowhere — a dependency this decision creates and the docs step discharges.
- **Alternatives considered:** re-use the 8N filenames (rejected — D-166's whole content); freeze the 8O frames as byte-stable evidence (rejected — nothing has reviewed them, so freezing trades a false-evidence risk for a stale-evidence risk for no benefit); a bespoke inline error `TextBlock` (rejected — that is `ValidatedField` rebuilt smaller, and §16.5 calls duplication a defect); the shared control with a narrower layout (rejected — a size override to make one instance fit an inline row would be the D-166 sizing rule in miniature, overriding production sizing to suit a test's expectation); validating the custom hours only when the user leaves the field (rejected — the readout and the run need it on every change, since the window λ is recomputed as the user types).
## D-176 — The calculations receipt names the divisor the run used, not the file's

- **Date:** 2026-09-29
- **Status:** Found by review of D-173's own rationale, implemented and verified.
- **Decision:** (1) The `λ — window` line reports the estimate the **run** used — `parameters.WindowLambdaOverride ?? binding.WindowLambda` — and is labelled `λ — window (used)` when the run's figure differs from the file's. (2) The `window rule` line prints the actual **division** (arrivals ÷ minutes) rather than the rule alone, whenever both halves are known. (3) A new `Selected window (used)` line appears only when the selected window differs from the file's observed window, and names the divisor the run used. (4) `Observation window` keeps its original label and still reports the file's own window, because that remains a true statement about the data. (5) `SimulationParameters.SelectedWindow` and `ConfigPanelViewModel.SelectedWindowAccessor` carry the selected window for this purpose, set from the same object-initializer as the override.
- **Rationale:** D-173 added `WindowLambdaOverride` to stop the panel and the engine disagreeing, and it fixed the **run path**. The receipt had the mirror defect and it is the more dangerous of the pair, because the receipt is what a viva examiner and a later reader trust: it printed `λ — window` from `DataBindingResult.WindowLambda`, the **auto-detected** figure, so a user who picked "1 week" and opened View calculations was told the run used 60 ÷ 990 while the engine used 60 ÷ 825. Printing the correct number was not sufficient on its own, and that is the part the first fix would have missed — the line above it still described a different window, so dividing the printed arrivals by the printed minutes would have failed to reproduce the printed λ. A receipt whose numbers do not divide to each other is worse than the two-number defect it replaced, because it looks self-consistent. The fifth defect of the seven reverted under this phase was found this way: the run path was already correct, and the review that looked for it looked at the wrong layer first.
- **Implementation details:** the window and the λ that divides by it are read through two delegates invoked in one object-initializer, so they cannot be captured at different moments. The `Selected window (used)` line is conditional — on the default **Auto** selection the run's window *is* the file's, and printing both would be noise, so `Calculations_OnAutoSelectionShowOneWindowLine` pins that the qualifiers do not appear. The `Observation window` label was deliberately left alone after an initial rename broke `Calculations_PrintsBothEstimatesAndTheSource`, which looks rows up by exact label: the disambiguation is better carried by the new line, which already says "not the file's own window above", than by a parenthetical on every run.
- **Verification, by reverting.** Changing the single line `parameters.WindowLambdaOverride ?? binding.WindowLambda` back to `binding.WindowLambda` fails `Calculations_ReportTheWindowTheRunUsed_NotTheFilesOwn` with the receipt printing `λ — window (used): 0.06061` (60 ÷ 990) against the `0.07273` the run used. 44/44 `Phase8OTests` green with the fix in place, 49/49 across the `Phase8O` filter.
- **Impact:** (+) The receipt is now checkable — the reader can divide the printed arrivals by the printed minutes and land on the printed λ. (+) A result recorded under a non-default window says which window it was, so the run is reproducible from the receipt alone. (−) A third `SimulationParameters` field carries something the binding already knows, kept honest only by construction; the alternative was a receipt that lies. (−) A conditional label (`λ — window` vs `λ — window (used)`) means a reader looking for a fixed string can miss the line, which is why the test asserts on the VALUE rather than on the label alone.
- **Alternatives considered:** leave the receipt reporting the file's own window (rejected — it is a true statement that answers a different question from the one the `λ source` line poses, and putting it under that heading is misleading); print both windows unconditionally (rejected — on Auto they are the same number stated twice, and the common case should not pay for the rare one); recompute the binding's window λ on every dropdown change so no override is needed (rejected in D-173, and D-173's reasoning holds — it would make the file's own observation depend on a display control).

#
## D-177 — One 8O frame is taken at the window size the app ships with

- **Date:** 2026-09-29
- **Status:** Found by review of D-175's own evidence, implemented and verified.
- **Decision:** Phase 8O writes **six** frames, not five: the four D-175 tall captures are kept as **document captures**, and a sixth — `phase-8o-input-multiday-default-size.png` — is taken at the size `MainWindow.axaml` declares, read from the window's own bounds rather than typed into the test.
- **Rationale:** D-166 says a test may not set `Width`/`Height` on a control it builds, because "a test that supplies a value the app does not supply is a test of a different program, and it looks more confident than one that does not". The four tall frames set 1400×2200 while the app opens at 1200×760, so a user has never seen the layout they show and a control that re-wraps or clips at 1200 would not appear in them. The letter of D-166 cannot be satisfied by moving the size into the XAML — an app that opens 2200 px tall is unusable on a 1080p screen — so the honest resolution is to keep the document captures, label what they are, **and** supply a frame at the real size. The Input tab is the one at risk: it is the densest new content in the phase (two λ blocks, a window dropdown, a divergence sentence, the `?` help anchor).
- **Implementation details:** the test reads `window.Width`/`window.Height` **before** `Show()` and asserts they equal the XAML's declared 1200×760, then asserts `window.Bounds` matches after layout. Reading rather than hardcoding means a future size change moves the frame with it; asserting the declared value is the half that stops the test quietly drifting into a different program. The frame also asserts the two λ labels survive the narrower layout, which is the claim the tall frames cannot make.
- **Verification:** the size assertions fail the moment the XAML and the test disagree, which is the failure D-166 was written about.
- **Impact:** (+) At least one 8O frame is a picture of the app rather than of a document. (+) The declared size is now asserted somewhere, which nothing asserted before. (−) One more unreviewed frame, and the owner has six rather than five to look at — paid for by removing a class of green-gate-over-a-real-defect.
- **Alternatives considered:** move 1400×2200 into `MainWindow.axaml` so the test supplies nothing (rejected — that is D-166's letter applied where its purpose inverts: the app would open unusably tall); drop the tall frames and capture only at 1200×760 (rejected — then a tall tab is cut off, and the evidence cannot show the whole Horizon panel or the calculations dialog; the two kinds of frame answer different questions and both are wanted); widen the production window to 1400 (rejected — a UI change made to suit a test, and it is not the size the user has today).

#

## D-178 — The server count is recorded on the Input tab, beside the stage it belongs to, and the historical figure is printed as the division that produced it

- **Date:** 2026-10-03
- **Status:** Approved by the owner (Phase 8Q rulings 1, 3, 5, 6 and 8), implemented and verified for 8Q.1.
- **Decision:** (1) The per-stage server count is a **field on the Input tab**, one per stage the file's own columns imply, and it is **not** a property of the binding — it is data the user recorded, not data the file contains. (2) Stage discovery reuses `StagePairDetector.Detect` and `ClinicStageOrder.Flow`; no new prefix-matching detector is written, because a second detector would disagree with the first the first time a file had an unusual column pair. (3) Each stage row prints `busy ÷ (servers × operating minutes)` as literal text beside the percentage, so the figure is reproducible from the row alone (rulings 3, 8 — the D-176 lesson applied to a new surface). (4) The operating-minute divisor is **observed** when `session_date` is present (`OperatingDays × 165`) and **spanned** otherwise (last service completion − first arrival), and the basis is **always named on screen**, never inferred. (5) A stage reading **above 100 %** is shown raw with a warning that names the remedy, and is **never clamped**. (6) "Use for simulation" seeds the Stages counts **once**; later edits on the Input tab do not rewrite them. (7) The UI states the limitation that server-ID columns are absent, so the recorded count is an assumption about simultaneous capacity rather than a measurement. (8) Two frames, new filenames only (D-166).
- **Rationale:** The count is the one input the project had been **inferring** — a single stage server number driving a three-stage network — while the file in hand records three stages with visibly different load. That inference had no place on screen, so a reader could not tell it from something the data said. Putting the field beside the stage it belongs to is what makes the historical figure meaningful: utilisation is not a property of a stage alone, it is busy minutes over `servers × minutes`, and with no `servers` term there is nothing to divide by. Ruling 5 is the phase's substantive choice. A figure over 100 % means the recorded busy time cannot be explained by the recorded capacity — a data inconsistency, or evidence the true count was higher. Clamping would convert a finding into a plausible-looking number, and in a viva that is the failure mode that costs everything: a defensible over-100 % is the most interesting sentence in the whole file. Ruling 4 exists because the divisor is a **choice** (observed vs spanned), and 165 minutes is itself a documented assumption (D-172); a figure printed without its basis is a number whose reader cannot check. Ruling 6 is the D-176 defect in a new place — the panel and the Input tab are two views of one configuration, and a value that silently follows edits in the other view is the mirror image of the override that fixed it.
- **The defect the tests found before the code was right.** Four of the 8Q.1 tests failed on first run, and **three of the four were the test's fault**, each of which would have passed over a real defect. (a) The synthetic-row helper formatted minutes with `F0`, emitting `8:0` where `TimeParser` requires `8:00` — so the loader rejected the fixture and the spanned-window test measured a window derived from a mis-parsed arrival. A helper that produces an invalid fixture is indistinguishable from a service-time bug, and the fix is zero-padding plus a comment saying why. (b) The divisor test asserted the busy-time **string** (`"40.0 min"`) appeared inside a line that prints the number without its unit; the number is the thing the reader divides, so the assertion now checks the number and both divisors numerically. (c) The bypass-fixture test asserted an empty issue list, which is not what a bypass row produces — see the gap below. (d) **The resize test failed first on purpose-of-test grounds and then on a genuine ambiguity:** it asserted the historical-utilisation heading was inside the window at 1100×700, found it at Y = 773, and the finding was *not* a clipping bug — the Input tab body is a `ScrollViewer`, so below the fold is normal. The test was rewritten to assert what actually has to hold: the resize **took effect** (bounds shrank), the region still **scrolls** (`Extent.Height > Viewport.Height`), and the section can be **scrolled into view** by offset. It then failed again at Y = −3206 because the first version scrolled to the scroll *extent* rather than to the heading, sailing ~4000 px past it. Both of those would have been green tests written against a wrong belief, which is the outcome D-169 exists to prevent.
- **The validator gap this phase deliberately did not close.** `DataValidator.StageMayBeBlankFor` forgives a blank stage cell only when the stage comes **after** `departure_stage`. A bypass row has blank `screening_*` and a `departure_stage` of Doctor, so the blank is reported as a **missing value** and the file is unusable — 8 issues for 4 bypass rows. The validator cannot currently tell a bypass from a genuinely omitted screening time, because the distinguishing evidence (a filled `doctor_*` pair) is not consulted. That fix belongs to 8Q.2 with the bypass **detection** it serves; doing it here would put half a bypass feature into the phase whose scope is the count input. The gap is **pinned by an assertion of the current behaviour** in `SampleBypassFixture_CarriesBypassRowsAndKeepsTheRestValid`, with a comment naming 8Q.2 as the phase that must invert it — so the change cannot land quietly and the test that watches it fails loudly. **CLOSED by D-180 on 2026-10-03**: the assertion is now inverted and the fixture reports zero issues.
- **The frame that skips, and why it is not a weakened gate.** The above-100 % frame is taken from the **real clinic capture**, which is the only file where a stage exceeds capacity at c = 1. That capture is real operational data and is deliberately uncommitted (ruling 1), so **CI never has it** and the frame test returns early when it is absent. The obvious alternative was to assert the warning against the committed `sample_bypass.csv`, which peaks at 48.5 % at c = 1 and therefore **never shows the warning** — a green test standing in for evidence that does not exist, which is the exact failure D-166 and D-089 were written after. The behaviour is instead asserted against constructed data in `HistoricalMetrics_BusyTimeAboveCapacity_ReportsWarningAndDoesNotClamp`, which runs everywhere, including CI; the frame adds the owner's picture of the real figure and nothing else.
- **Impact:** (+) A stage's server count is a visible, per-stage, user-recorded input, and the historical utilisation beside it is checkable arithmetic rather than a bare percentage. (+) An over-100 % figure is now surfaced instead of hidden, which is the file's most useful sentence. (+) The Input tab and the Stages panel are two views of one value with one direction of travel. (−) The bypass fixture is committed **and currently reports validation errors**, so anyone loading it sees a red banner; the banner is the honest state of a feature 8Q.2 owns, and the assertion says so. *(Both clauses of this impact line describe 8Q.1 and were resolved by D-180 on 2026-10-03 — the fixture now loads clean.)* (−) Two more frames for the owner to review (B-012). (−) The span basis depends on the file's last service **completion**, so a file that stops recording mid-service reports a shorter window than the clinic actually ran; the label names the basis but the limitation is real and belongs in the manual.
- **Alternatives considered:** deriving `servers` from the count of distinct server-ID columns (rejected — that is 8Q's later phase and it cannot work on these files, which have no such columns); putting the count on the Stages panel only (rejected — that panel is the run's configuration, and the count is a property of the collection period; AGENTS §19 separates the two paths and this field belongs with the data); seeding Stages continuously rather than once (rejected — it re-creates the D-176 mirror defect, where a value follows a control in a view the user did not edit); clamping at 100 % with a footnote (rejected — a footnote on a fabricated number is worse than no footnote); printing the observed window unconditionally at 165 min (rejected — a file without `session_date` has no evidence of its session length, so the constant would be an assumption presented as a measurement); computing the spanned window from the last **arrival** rather than the last service completion (rejected — the clinic was open until the last patient left, so arrival-based span systematically understates it); fixing the validator in this phase (rejected — see the gap note above).


## D-179 — Direct-to-Doctor routing: p_bypass is a first-class parameter, and the per-stage inflow becomes a sum over routes

- **Date:** 2026-10-03
- **Status:** Approved by the owner (Phase 8Q.2 rulings: FINDING 1–4, ITEM 1, ITEM 2, the flow-balance formula and the D-007 amendment), implemented and verified.
- **Decision:** (1) `NetworkTopology` gains `BypassProbability` (constructor-validated `[0, 1)`, get-only, same shape as `ExitProbability`), `BypassStageIndex` (validated in `[0, StageSpecs.Count)`) and `BypassDestinationIndex` (validated strictly after the bypass stage and inside the list). (2) **`BypassProbability == 0` normalises both indices to −1**, mirroring the existing rule at line 51 that zeroes `ExitStageIndex`. (3) The constructor **rejects `BypassStageIndex == ExitStageIndex`**, because two coin tosses on one completion make the destination depend on which was consulted first. (4) `RouteToNextStage` is renamed **`RouteTo`**; the body already accepted an arbitrary index, so this is a rename with no behavioural change. (5) The bypass draw sits **after** the exit draw at the same call site and **consumes an RNG draw only when `BypassEnabled`** — which is why every pre-existing golden hash is unchanged. (6) The `EndService` trace row is emitted **after** both decisions, so the printed destination is the one that happened. (7) `EffectiveArrivalRate` becomes a **probability mass propagated over stages**, summing every route that reaches a stage. (8) `p_bypass = bypass rows ÷ all arrivals`; the `p_exit` denominator becomes the **screened** patients, with `PExitResult.TotalCandidates` renamed **`ScreenedPatients`**. (9) The CLI JSON key `pExit.candidates` becomes **`screenedPatients`**. (10) Reception is **mandatory** whenever a Doctor departure exists, so the arrival path keeps `stages[0]` / `stageIndex: 0` hardcoded.
- **Rationale:** The clinic capture contains rows that reach a doctor with no screening record — about one in six. Before this the project had exactly two behaviours for such a patient: screen them anyway, or reject the row as dirty. Both are wrong, and the second one made a quarter of the file unloadable. The mechanism is deliberately the **same shape as the exit draw** rather than a second routing concept, because the two are the same idea — at one completion, toss a coin, either continue or don't — and a reader who understands `p_exit` now understands `p_bypass` for free. Ruling 3 exists to remove a real ambiguity rather than a hypothetical one: with both indices pointing at Screening, whether a patient exits or bypasses would depend on the order of two `if` statements, which is exactly the kind of answer that changes when someone reorders code.
- **Why the draw must be conditional — this is the load-bearing detail.** The bypass draw is guarded by `topology.BypassEnabled`, which is false whenever `BypassProbability == 0`. If it were drawn unconditionally, every existing run would consume one extra RNG value per service completion, the FNV-1a64 hashes in `GeneratedServiceSamples_AreStableAcrossRuns` would all change, and the whole reproducibility chain (D-055/D-056, the golden trace fixture, `RngRows_TrackTheReferenceRandomSequence`) would silently restate its own history. The tests pass with **every hash byte-identical**, which is the evidence that bypass is purely additive.
- **The D-007 amendment is forced, not stylistic.** The old rule was a **product** over one exit stage: λᵢ = λ₀ × Π<sub>j&lt;i</sub>(1 − p<sub>j</sub>). A bypassed patient arrives at a downstream stage **without** passing through the stages in between, so their arrival has to be *added* to that stage's inflow, and a single-exit product has no way to add anything. The replacement propagates a probability mass forward and multiplies by λ₀ at the end; with bypass off it collapses to the original product, so **no existing number changed**. The owner's closed form is what it reproduces: λ_screening = λ₀(1 − p_bypass), λ_doctor = λ₀·p_bypass + λ₀(1 − p_bypass)(1 − p_exit).
- **The p_exit denominator was quietly biased, and the name was the tell.** The old denominator was "Screening exits + Doctor exits", i.e. *every row with a departure stage*. Once direct-to-doctor traffic exists, that population includes patients who never reached the coin toss, so p_exit was diluted by exactly the traffic 8Q.2 exists to model — the more direct-to-doctor traffic the clinic had, the lower the reported p_exit. The denominator is now the screened population and the bypass rows are removed from it. `TotalCandidates` → `ScreenedPatients` because "candidates" described the old, wrong population; keeping the name would have kept the lie.
- **Bypass detection is inferred, not declared, and needs the column to exist.** `p_bypass` is read off the *absence* of `screening_start` on a doctor-reaching row, so a file that never mentions bypass still measures it. But detection is gated on the `screening_start` **column** being present: a missing cell in a file that has the column means "not screened", while a missing column means the file predates the schema and cannot answer the question. Inferring from a missing column would have silently reinterpreted every legacy file as all-bypass.
- **An all-bypass file is refused rather than reported as 0.** With no screened patients the denominator is zero, so `Compute` throws `DataValidationException`. Returning `0/0` as a number would put an undefined p_exit into the UI as though it were a measurement.
- **The trace fix is a correctness fix, not cosmetics.** The `EndService` row used to be emitted *before* the exit draw, so a patient leaving at Screening was recorded `→ Doctor` and then immediately recorded as an exit — the same event contradicting itself, and a reader replaying the trace could not tell which line was true. `q` still reads correctly after the move because routing only ever touches the **destination's** queue, never the one being left.
- **Impact:** (+) A quarter of the real clinic file now loads and simulates. (+) Routing is now general: a stage's λ is the sum of what reaches it, so a third routing edge needs no new arithmetic. (+) The trace cannot contradict the run. (+) The bypass fixture is usable instead of red. (−) `p_bypass` defaults to **0**, unlike `p_exit`'s 0.4 — deliberate, because there is no documented norm for skipping screening and an invented default would route patients through a stage nobody asked for. (−) A network with fewer than three stages cannot express a bypass; it runs with bypass off and `RunOutcome.EffectiveBypassProbability` reports **0**, so the calculations receipt cannot claim a bypass the engine did not perform. (−) The JSON key rename is a breaking change for any external consumer of the fit report. (−) `PatientsServed` counts service **completions** at each stage, so a patient who is screened and then continues is counted at both — the counts are not additive, and two of my own first-draft conservation assertions were wrong because of it.
- **Alternatives considered:** modelling bypass as a second exit stage (rejected — an exit leaves the system, a bypass stays in it, and reusing the exit machinery would make `BypassStageIndex == ExitStageIndex` a legal and meaningless configuration); an explicit `bypassed` column in the data format (rejected — the capture has no such column, so the feature would be unavailable on exactly the file that motivates it); keeping `TotalCandidates` and only changing the arithmetic (rejected — the name is the defect; a correct number under a wrong name is read wrongly later); unconditional bypass draw for simplicity (rejected — see the reproducibility note above); making the draw conditional on `> 0` *inside* the loop rather than on `BypassEnabled` (rejected — same effect, but it would compare a double against zero at every completion instead of once at construction).

## D-180 — A blank screening cell is a bypass when a doctor record vouches for it, and only then

- **Date:** 2026-10-03
- **Status:** Approved by the owner (8Q.2 FLAG 2), implemented and verified. **2026-10-03: the owner supplied the full validity table, and it agrees with this decision** — the earlier attribution was mine and was wrong; see the amendment below.
- **Decision:** `DataValidator.StageMayBeBlankFor` is extended with exactly three rules, and no more: (a) **Reception is never forgivable** — a row with no `reception_*` never entered the clinic; (b) a blank `doctor_*` cell on a `departure_stage = Doctor` row **is** forgivable, because the capture's `doctor_end` stamps are incomplete; (c) a blank `screening_*` cell on a `departure_stage = Doctor` row is forgivable **only when a doctor record is present**. Everything else keeps the original "blank only after the departure stage" rule.
- **Rationale:** The validator's whole problem was that it had two readings for a blank screening cell — "skipped" and "omitted" — and no evidence to choose between them. The filled `doctor_*` pair *is* that evidence, so rule (c) reads it rather than guessing. The asymmetry with Screening is deliberate and is the point worth defending in a viva: a blank `screening_end` on a Screening departure is **not** forgiven, because that timestamp is the service sample the stage's fitted μ is computed from — forgiving it would silently discard data rather than record a routing outcome. Rule (b) exists for the opposite reason: a `doctor_end` blank loses nothing, since the patient has already left.
- **Impact:** (+) `samples/sample_bypass.csv` goes from 8 errors to 0 and becomes usable. (+) The genuinely-dirty pair (no screening *and* no doctor, on a Doctor departure) is still rejected, so an incomplete capture cannot pass as real routing. (−) `departure_stage = Reception` remains rejected on its own **value** (D-008, reneging out of scope) even though the owner's table describes its blank cells as valid — the table governs blank-cell forgiveness, not which departure values are legal, and relaxing `IsValidDepartureStage` was not ruled on. Flagged here rather than changed silently.

- **Amendment (2026-10-03, owner ruling):** at 8Q.2 I recorded that the owner's
  table "describes [the Reception row's] blank cells as acceptable" and that I had
  kept the rejection on the value anyway. **That reading was wrong.** The owner
  then supplied the complete validity table, and it lists **every** Reception row
  as invalid. The distinction I drew does not survive the full table: the earlier
  seven rows shown to me described the *blank cells* of a row, and I generalised
  from a fragment about which blanks are forgivable to a claim about which
  departure values are legal. A patient with no `reception_*` times has no
  recorded entry into the clinic, so there is nothing for those blanks to be
  missing from. `DataValidator` was already correct and **D-008 is unchanged** —
  the defect was in the documentation, not the code. The whole table is now pinned
  by `DataValidatorTests.TheOwnersValidityTable_RejectedRows_AreRefused`, valid
  half and rejected half, because a partial assertion of a table is how the
  fragment error happened in the first place.
- **Alternatives considered:** forgiving every blank on a Doctor departure (rejected — that is precisely the dirty pair above); adding a `bypassed` boolean column (rejected — see D-179); forgiving blank `screening_end` for consistency (rejected — discards a fitted sample; the test `ScreeningExit_WithoutScreeningEnd_IsStillReported` pins this).

## D-181 — The over-capacity warning frame is taken from a synthetic fixture so CI can actually render it

- **Date:** 2026-10-03
- **Status:** Approved by the owner (8Q.2 FLAG 3), implemented and verified.
- **Decision:** `samples/sample_overcapacity.csv` is committed: 10 rows, one session, `sample_3stage_clinic.csv`'s exact header, every `departure_stage = Screening`, 20 minutes of screening each — **200 busy minutes against 155 observed minutes, 129 % at one server**. `Phase8Q1Screenshot.Render_InputHistoricalUtilisationAboveCapacity_...` now loads it and **runs in CI**. The real capture's own frame survives as a separate, explicitly-skipping test writing a **new** filename `phase-8q-real-capture.png` (D-166).
- **Rationale:** The 8Q.1 frame returned early in CI because the clinic capture is deliberately uncommitted, which meant the warning's **picture** had never been rendered by an automated gate. D-166's rule is that a test needing data the repository does not have must skip rather than fake — but that rule is about not faking the *behaviour*, and here the behaviour was already asserted honestly against constructed data while the *frame* had no path to CI at all. A synthetic file that reaches the same condition removes the gap without committing operational data or weakening any assertion.
- **Impact:** (+) The warning is now rendered by CI, so a future regression that hides it fails a gate instead of waiting for the owner. (+) The owner's real-capture picture is preserved under its own name. (−) One more frame for the owner to review (B-012 stands at twenty-two).
- **Alternatives considered:** asserting the warning against `sample_bypass.csv` (rejected — it peaks at 48.5 % at c = 1 and never triggers); dropping the real-capture frame (rejected — the real number is the interesting one and D-166 keeps evidence); making the fixture three-stage (rejected — every row leaves at Screening, so a Doctor column would be a field with no visits behind it; the header is kept only because "same schema" was an explicit instruction).

## D-182 — Bypass is normalised away on a network that cannot express it, and the receipt reports what actually ran

- **Date:** 2026-10-03
- **Status:** Approved by the owner (8Q.2 FINDING 1 and the App-side rulings), implemented and verified.
- **Decision:** The coordinator applies a bypass only when the network has **≥ 3 stages** (there must be a stage to skip). `RunOutcome` carries `EffectiveBypassProbability`, and the results panel shows it beside the existing `EffectiveExitText`. The p_bypass override field is visible only at ≥ 3 stages (`PBypassVisible`). The calculations receipt prints p_bypass, the expected skipping/reaching shares, and — when p_bypass > 0 — the resulting λ_screening and λ_doctor.
- **Rationale:** Refusing the run would be disproportionate: a user who typed a bypass probability into a two-stage network has made a harmless mistake, not asked for an impossible experiment. Silently applying it would be worse, because the topology constructor would reject it. Normalising to zero **and reporting zero** is the only option that leaves the receipt and the run agreeing — the alternative, showing the typed value, would tell the user their data was applied when it was not, which is the D-176 class of defect.
- **Impact:** (+) The receipt and the run cannot disagree. (+) A meaningless field is hidden rather than shown inert. (−) A user who typed a bypass into a two-stage network sees 0 and must infer why; the manual states the three-stage requirement.
- **Alternatives considered:** refusing the run (rejected — disproportionate); leaving the field visible at any stage count (rejected — a control that cannot do anything); showing the typed value with a warning (rejected — the number in the receipt would be a value the engine did not use).

## D-183 — The stability band is one pure function in Core, and the Results section is named for what it measures

- **Date:** 2026-10-03
- **Status:** Approved by the owner (8Q.3 scope and four named boundary tests), implemented and verified.
- **Decision:** (1) Banding is `StabilityClassifier.Classify(ρ)` in `OpdSimulator.Core.Engine` — green `< 0.9`, amber `[0.9, 1)`, red `>= 1` — as a pure static function returning the `StabilityBand` enum, with no App, Avalonia or XAML dependency. (2) `ClassifySet(stageRhoPairs)` returns the worst band plus the **highest-ρ stage** as the bottleneck, resolving ties to the earliest stage. (3) The Results panel's `Overview` group is renamed **Performance Measures**, gains a `#` serial column on the per-stage table, and gains a `Stability` sub-block listing every stage's ρ and plain-language verdict under one bottleneck caption. (4) The verdict reaches the row as a theme `IBrush` from `StabilityBandPalette`, alongside the verdict text.
- **Rationale:** The band boundary is the one number in this feature an examiner will ask about, so it is asserted four times as named tests with no display involved — a classifier checkable only by looking at a coloured label has boundary bugs nobody finds. The thresholds are half-open on the upper side because "the last stable moment" is strictly below 1; `<= 0.9` and `< 0.9` look identical in the implementation and disagree at exactly one value. `ClassifySet` lives beside `Classify` because "which stage is the bottleneck" is the same fact as "which band are we in", and splitting them would invite two implementations of the argmax. The bottleneck is the **highest** ρ rather than the first stage, the last stage, or the lowest utilisation — the three plausible wrong answers — and a tie resolves to the earliest stage so the caption cannot flicker between two names across runs with identical inputs. Colour travels as a theme brush on the row, not as three booleans plus a style block: it matches how `StageLegendItem` already carries its swatch and it makes the colour assertable in a test. **The section is renamed rather than added, because the content was already there** — the panel already computed arrivals served, average wait, average queue length, utilisation and ρ per stage. The defect was not a missing table; it was that the table sat under a heading ("Overview") that named nothing, so a reader could not tell whether the per-server bars below it belonged to the same set of figures. Renaming names the existing measurement without duplicating it.
- **Impact:** (+) One function decides the band, so the GUI, the CLI and any future surface cannot disagree about what 0.93 means. (+) The heading now tells the reader what the figures are before they read them. (−) Renaming touches a heading asserted by `Phase8DScreenshots.ExpectedHeadings`, which is a real cost paid by exactly the test that should catch a rename — recorded here so the changed line is not mistaken for an unrelated edit later. (−) Red is unreachable from the running app: the engine throws `UnstableSystemException` and the GUI gates Start (D-128), so the red row and its test document a defensive path rather than a shipped behaviour.
- **Alternatives considered:** computing the band inside the view model (rejected — the boundary would be asserted only through a label); colour via `Classes.green/amber/red` booleans and a style block (rejected — three redundant flags for one enum, and a rule that no test can read); a second "Performance Measures" group wrapping the existing table (rejected — it would show the same rows twice on one panel); exposing red as a user-visible possibility in the manual (rejected — the app refuses to produce it, so the manual must not imply a state a user can reach).

## D-184 — The event trace is pinned below the widget scroller, not placed inside it, and the buffer is a trailing element rather than scroll padding

- **Date:** 2026-10-03
- **Status:** Approved by the owner (8Q.4 rulings 1-8), implemented and verified.
- **Decision:** (1) `SpaceXl` (32) and `ThicknessSpaceXl` are added to `Theme.axaml`; the results panel's bottom buffer is a trailing `Border` named `ResultsBottomBuffer` whose `Height` is that token, the **last child of the scrollable StackPanel**. (2) The results grid becomes `RowDefinitions="Auto,*,Auto"`: header, scrolling widget body (`WidgetScroller`), and the trace **as a sibling of the ScrollViewer in row 2**. (3) The trace border declares `MaxHeight="240"` and its body is a nested ScrollViewer, so a long trace scrolls in place instead of pushing the widgets out of the panel. (4) The trace keeps one heading, `Event Trace`, plus one fixed caption; `ShowTrace` stays on the view model but is forced true and no longer read from preferences, and `"trace"` is removed from `VisibleWidgets`, from `ToggleWidget`, from the seven-key default, and from the Customise-results checkboxes. (5) A preferences file that still lists `"trace"` loads, and the stale key is ignored: the panel filters it and rebuilds the list from its flags, so the next visibility change rewrites the file without it. (6) `SpaceL` (24) is unchanged — the calculations dialog's footer buffer keeps its own token (D-170). (7) The widget ScrollViewer is **named** `WidgetScroller`, because several tests had been finding it by guessing which ScrollViewer held both the metrics and the trace. (8) `Phase5cFixesTests.ResultsPanel_ScrollViewer_ContainsAllWidgets`, which asserted the trace was **inside** the scroller, now asserts the opposite.
- **Rationale:** A trace inside the scroll body is a trace you have to scroll to find, and the trace is the artefact a viva is read from. Moving it out of the scroller makes "always visible" a structural property of the layout rather than a default value: no scroll position, and no future widget added above it, can push it off screen. 240 px is a ceiling, not a height — small enough that the widgets keep the panel, large enough to read a dozen lines without scrolling. The buffer is an element rather than `ScrollViewer.Padding` because padding on a ScrollViewer sits outside the scroll extent, so it shrinks the viewport instead of extending the content and the last widget still cannot travel clear (D-142, the same trap the calculations dialog hit). Removing the trace from the selector is not a restriction of the user's control so much as the removal of a control that could only produce states the requirement now forbids: a hidden trace. `ShowTrace` is retained rather than deleted because it still drives the panel's row visibility before any run exists, and deleting a property that other code reads would be a wider change than the requirement needs. Naming the ScrollViewer is the cheapest available defence against the class of bug found here: four separate tests identified "the widget scroller" by a description, and every one of those descriptions became false the moment the trace left the scroll body.
- **Impact:** (+) The trace cannot be scrolled away, and that is now asserted by position (translate-and-compare) rather than by an `IsVisible` flag, which is the D-169 failure mode. (+) An old `ui.json` heals itself instead of carrying a dead key forever. (+) One less control in the picker, and the count 8 → 7 is consistent across the view model, the preferences default and every test. (−) The trace always occupies up to 240 px, so a panel showing only one widget now has a large empty area where the trace's box sits — accepted, because an empty trace box is honest ("No trace was recorded for this run") where a scrolled-away one is invisible. (−) The panel gained a second ScrollViewer, which is why the naming was not optional. (−) FR-UI-34's identity changed: the stability bands moved into it and FR-UI-35 was reused for the trace, so any external reference to "FR-UI-35 stability bands" now means the trace.
- **Alternatives considered:** keeping the trace in the scroll body but adding a "jump to trace" button (rejected — a button that scrolls to content is the workaround for content that is in the wrong place); a collapsible trace (rejected — collapsed is a second hidden state, and the requirement is one visible state); `MaxHeight` on the inner ScrollViewer only (rejected — the outer border would still grow with the caption and padding, so the ceiling would not be a real bound, which `ResultsPanel_EventTrace_HasFixedMaxHeight` now measures); `ScrollViewer.Padding` for the buffer (rejected — D-142); deleting `ShowTrace` entirely (rejected — it is read before a run exists, and removal is a wider blast radius than the requirement justifies); an enum for `VisibleWidgets` (rejected by the owner — the stale key is a `List<string>` entry and must stay parseable; an enum would make the old file throw, which would lose the user's other seven choices to defend one dead key).

## D-185 — `WidgetPreferences.Load` rebinds to the file it read, because the deserialiser silently substitutes the default path

- **Date:** 2026-10-03
- **Status:** Found while implementing FR-UI-35, fixed and verified in the same phase. **Pre-existing defect, not introduced by 8Q.4.**
- **Decision:** `Load` no longer returns the deserialised instance. It copies the parsed collections onto `new WidgetPreferences(filePath)`, so the returned object is bound to the path the caller asked for. Pinned by `WidgetPreferences_Load_RebindsToTheFileItRead`.
- **Rationale:** `System.Text.Json` satisfies the **public parameterless constructor** when one exists, and `WidgetPreferences()` chains to `DefaultFilePath`. The deserialised instance therefore carried `~/.config/OpdSimulator/ui.json` regardless of which file was read, and every later `Save()` from that instance — including the `ToggleWidget` path — wrote to the developer's real per-user file while the caller's file sat unchanged. Two consequences, both real: `Phase6c6EmptyStateTests` had been overwriting the developer's own preferences on every test run, and a test that loads a temp file and toggles a widget asserts against a file nothing wrote. The second is why the owner's FR-UI-35 test is asserted **against the file on disk** rather than the in-memory list: the in-memory object updates correctly under both the broken and the fixed code, so asserting it would have passed over the defect. This is the D-176 shape — a receipt that does not describe what actually happened — arriving through a serialiser constructor rather than through a routing decision.
- **Impact:** (+) Preferences loaded from an explicit path now round-trip to that path. (+) Test runs no longer mutate machine state outside the temp directory. (−) One more copy of the parsed state on load; the object holds two small lists, so the cost is not worth measuring. (−) Any behaviour that *relied* on `Load(path)` writing to the default path is now fixed rather than preserved — no such caller was found (`MainViewModel` is the only production caller and passes no argument, where old and new behaviour are identical).
- **Alternatives considered:** making the parameterless constructor private and requiring a path (rejected — a larger API change for the same effect, and `System.Text.Json` would then need a `[JsonConstructor]` attribute); setting `_filePath` after deserialising via reflection (rejected — reflection to work around a constructor is a worse habit than copying two lists); adding a `FilePath` property and `[JsonIgnore]` (rejected — widens the public surface to carry information the object should already hold); changing the owner-facing test to assert only the in-memory list (rejected — that assertion passes over exactly this bug, which is how it survived in the first place).

## D-186 — An assertion that only observes a value after a mutation does not prove the mutation landed in the right place

- **Date:** 2026-10-03
- **Status:** Owner-directed codification of the D-185 miss. Added to `AGENTS.md` §10.6 alongside the screenshot and resize rules.
- **Decision:** `AGENTS.md` §10.6 gains a third rule: wherever a side effect has a **location** — a file, a directory, a channel, a log, a server, a socket — the test must assert against that location, not against the value in memory.
- **Rationale:** The resize rule (D-169) and the screenshot rule (D-166) are both about *observing enough*. This one is about *observing the right thing*, and it is the only one of the three that survives review, because a green assertion is compatible with a bug that does its work in the wrong place. D-185 is the proof: "toggling a widget updates the visible list" passed under both the broken and the fixed code, because the in-memory list was correct either way. Only re-reading the file from disk fails against the defect. The rule is stated with the project's own concrete cases (preferences, screenshots, Serilog lines, file writes) because a rule with no worked example is a rule nobody applies.
- **Impact:** (+) Three rules now sit together and a reviewer can point at the family. (+) The screenshots written this phase assert the PNG on disk rather than the return value of `Save`. (+) `Phase8Q5Screenshot` deletes a preferences file it created and restores one that existed, so it leaves machine state exactly as it found it — verified by an md5 comparison across a test run. (−) Slightly longer §10.6.
- **Alternatives considered:** extending D-169's wording instead of adding a rule (rejected — that rule is about layout measurement; folding "assert the file" into it would bury the point); leaving it as a lesson in `PROGRESS.md` only (rejected — a lesson in a log is not a rule applied at review time).

## D-187 — The per-server detail became a real table; `#` and `No.` now coexist, deliberately

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8Q.5. **One item needs an owner ruling** — see the note below.
- **Decision:** (a) The per-server detail listing was converted from a list of pre-formatted monospace strings into a `Grid` table with a `No.` serial column and right-aligned numerics. (b) New serial columns use the header `No.`; the Phase 8Q.3 per-stage table keeps its `#` header. (c) The overview "System totals" listing and the calculations dialog stay label:value lists with **no** serial column. (d) The data preview table was left untouched.
- **Rationale:**
  - **(a)** The strings faked columns with run-together `string.Format` arguments, so nothing could be aligned and no column could carry a header — while the data was already structured in `UtilisationServerDetail` and was being flattened purely for display. The string also asserted D-171's intent by *naming* each number ("busy", "contributes", "stage util"); those names live on in the column headers. `CollapsibleSection` accepts one content child, so the header grid and rows control are wrapped in a `StackPanel`.
  - **(b)** This is a genuine conflict, not an oversight. The owner's 8Q.5 rule says the serial header is `No.`; FR-UI-34 says the per-stage table's serial column is `#`, and that requirement is signed off, asserted by `PerformanceMeasuresTable_HasSerialNumberColumn`, and was accepted on 2026-10-03. Unifying them means amending an accepted requirement, which is the owner's call and not this phase's. Both conventions are now readable in one panel.
  - **(c)** Both have no header row and no shared column set, so there is no fixed order to number rows against. A serial there would be decorative. Alignment *does* apply: the overview's value column holds magnitudes and is right-aligned.
  - **(d)** It renders cells through a horizontal `StackPanel` of positional `Width` doubles, carries no per-column type information, and **has no row numbers at all** — the 8Q.5 brief stated it already had them, and it does not. Numeric alignment is not expressible there without inferring a type per column, which would mean second-guessing the file's contents on the Input tab. Out of scope; raised rather than done.
- **Impact:** (+) 17 numeric columns across five tables are right-aligned and every text column declares `Left` explicitly, so a text column can no longer inherit the numeric rule unnoticed. (+) Three serial columns are contiguous `1..n`, so a row can be cited in the viva. (+) The per-server table's D-171 numbers are now individually checkable (divide one by the server count, get the other). (−) `#` and `No.` coexist until the owner rules. (−) Four tests that asserted on substrings of the old per-server strings now assert on row members, which is the stronger form: a row showing the right number in the wrong column no longer passes.
- **Open for the owner:** unify the serial headers (amend FR-UI-34 and change one string) or keep both. Also flagged, not fixed: `DataPreviewTable` computes `RowBackground`, `RowBorderBrush` and `RowBorderThickness` per row (`Controls/DataPreviewTableModels.cs:101-112`) but its `DataTemplate` binds none of them, so the FR-UI-17 invalid-row treatment is constructed and discarded.
- **Alternatives considered:** numbering the overview listing anyway (rejected — decorative); rebuilding the preview table with a serial column and per-column type detection (rejected — a large change to a virtualised control, on the Input tab, for a phase scoped to alignment); asserting alignment on cell bounds rather than on `TextAlignment` (rejected — cells are stretched to their column, so their bounds coincide whether the text inside is left- or right-aligned; the test would pass over the defect it was written for. See `TableSerialAlignmentTests`' remarks).


---

## D-188 — FR-UI-17 invalid-row treatment in the data preview, and how it was missed

**Date:** 2026-10-03
**Status:** Accepted (owner ruling 2026-10-03, Phase 8Q.6)

### Decision

1. **Bind the three computed row values in the `DataTemplate`.** The row's root
   `Border` carries `Background="{Binding RowBackground}"`,
   `BorderBrush="{Binding RowBorderBrush}"` and
   `BorderThickness="{Binding RowBorderThickness}"`.
2. **Add an inline issue indicator in its own fixed-width leading gutter**, whose
   glyph is `⚠` for an invalid row and empty for a valid one, with the validator's
   specific reason as both its tooltip and its accessible name. The row's `Border`
   carries the same tooltip, so hovering anywhere on the row explains it.
3. **`PreviewRow.IssueGlyph` is a new property** on the model.
4. **`DataPreviewTable.IndicatorGutter` is a public `const double`**, bound as the
   indicator's `Width` in XAML and used to size a matching spacer added to the
   header strip, so the value exists in exactly one place.

### Rationale

**The model was never wrong; the template simply ignored it.** `PreviewRow` has
computed a red background, a red leading accent and a 3 px thickness for an
invalid row since D-080 (2026-07). Nothing bound them. A rejected row and a good
row were byte-identical on screen, so the promise in FR-UI-20 — "invalid rows
inherit the FR-UI-17 error treatment (red border + icon + tooltip with the
specific reason)" — was unmet while FR-UI-20 nonetheless read `[x]` with a green
test beside it.

**That combination is the actual lesson.** FR-UI-20's test column names
`DataPreviewStoreTests`, which covers the store: which rows the validator
rejected and why. The data path was well tested; the *rendering* was not tested at
all, so a requirement could be marked complete on evidence that never touched the
defect. The three new tests are therefore all rendering tests, and each one asserts
on the realised `Border` rather than on `PreviewRow`. An assertion like
`Assert.Equal(3, rows[1].RowBorderThickness.Left)` would have been green against
the broken control — the value was always right — so a test in that shape would
have documented the bug rather than caught it.

**Why the indicator is not appended to the cell strip.** The cells are
`SelectableTextBlock`s with positional fixed `Width`s, matched to the headers by
`ComputeWidths`. Putting an icon inside that strip makes its width part of the
strip, so an invalid row's columns start further right than a valid row's and
neither lines up with its heading. A variable-width leading icon would also mean
the first column of a file with many invalid rows is ragged. Hence a fixed-width
gutter, present on every row, with a matching spacer in the header strip.

**Why `IssueGlyph` returns `string.Empty` rather than collapsing the element.**
Hiding the icon with `IsVisible` would let the auto-sized slot collapse to zero,
shifting that row's cells — the exact defect the gutter exists to prevent. The
slot's width is forced from outside, so it holds its size whether or not there is
a glyph to show. An empty `Text` also leaves nothing for a screen reader to
announce on a valid row, and `AutomationProperties.Name` is empty there for the
same reason.

**Why no screenshot.** The owner is closing the B-012 review backlog after 8Q.6.
Adding a twenty-sixth unreviewed frame to demonstrate a one-line visual change
would work against that. The tests assert the rendered brushes, thickness, glyph
and tooltip directly, which is stronger than a frame nobody has looked at.

### Impact

**Positive.** FR-UI-17's preview-table promise is now real and tested at the
location it lands. A rejected row is distinguishable without relying on hue
(border, glyph, tooltip, accessible name). Every row's columns align with the
headers, invalid or not.

**Negative.** The rows are now one `Border` deeper, which costs one layout node per
realised row — negligible against the 10,000-row budget, since only visible rows
are realised by the `VirtualizingStackPanel`. The `PreviewRow` type gained a
property. FR-UI-17 remains `[~]`, not `[x]`: this covers the preview-table path,
and `ValidatedField`'s live-region announcements are still outstanding.

**Alternatives considered.**
- *Bind the brushes onto the `ListBoxItem` container style instead of the template
  root.* Fewer nodes, but it puts presentation into the control's code-behind and
  hides the treatment from the template, which is where a reviewer looks.
- *An icon at the trailing end of the row*, avoiding the header spacer. It would not
  disturb column alignment, but a red accent on the leading edge with its icon at
  the far right reads as two unrelated marks.
- *Inline text in the row instead of a tooltip.* FR-UI-17's "inline message below
  the field" is written for form fields; a message on every cell of a rejected row
  would reflow the fixed-width grid the control's alignment depends on. The owner
  specified icon plus tooltip, and the tooltip is also on the row itself.
- *Overturning FR-UI-20's `[x]` retroactively.* Rejected: the requirement was met
  for sorting, virtualisation, header sourcing and selection. Only its
  FR-UI-17 clause was unmet, and that is recorded here and in the PRD rather than
  by rewriting history.

### Related

- D-080 — the requirement and the model that computed the treatment nobody bound.
- D-186 — assert where the side effect landed. Every test here reads the rendered
  element; the in-memory equivalent would have passed either way.
- D-169 — the rendered rows are asserted only after proving the list realised
  them, so a virtualised list that realised nothing cannot pass vacuously.

## D-189 — Bypass is an index, not a stage name: S = count − 2, D = count − 1

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8R.
- **Decision:** The skipped stage `S` and the destination `D` are derived from the stage COUNT (`S = n − 2`, `D = n − 1`) and passed as indices. The engine never compares a stage NAME. The bypass draw happens **at arrival when `S = 0`** and **on completion of `S − 1` when `S > 0`**. The rejection rule is narrowed to `S > 0 && S − 1 == ExitStageIndex`; `S = 0` is never rejected on that ground, and `BypassProbability == 0` normalises `S = D = −1`.
- **Rationale:** The clinic capture is a genuine TWO-stage network (Screening → Doctor; the file has no reception column), and 8Q refused it because it had no "middle" stage to skip. The pre-8R code also drew the bypass at the skipped stage's own arrival, which double-counts in a three-stage network: the share belongs at the node that feeds the skip. With `S = 0` the skipped stage IS the front door, so arrival is the correct node — the old special case becomes the general rule's first case rather than a separate code path.
- **Impact:** (+) A two-stage file runs instead of being refused, and its λ_screening is `λ₀(1 − p_bypass)` rather than `λ₀`. (+) No stage-name comparisons anywhere in the routing path, so a rename cannot silently reroute a network. (+) A validation that was only correct for one topology now rejects only the genuinely impossible case. (−) `S > 0` and `S = 0` take different draw sites; the trace shows which.
- **Verified empirically (2026-10-03, after owner challenge):** FNV-1a64 hashes on the existing test suite are unchanged before and after the index reformulation. The 3-stage routing under S=1/D=2 draws at the same node (S−1 = 0) as 8Q.2's S=0/D=2, so the RNG stream is identical. The check was run as a like-for-like baseline: a `git worktree` at 8Q.2 (`da5511c`) and the 8R tree, each given the **same** temporary harness, differing only in the skip index (0 vs 1). Every value matched exactly — interarrival hash `A99F0EA406FFBDD8`, Reception `32A2B933FC2C53A2`, Screening `AB7C172BE91850F1`, Doctor `090539E170F904DE`; served 85/58/59; `avg_wait` 1.716936646060989; `avg_system` 6.0339313636760865; `avg_qlen` 0.29389326620446005; `throughput` 0.5135191217661628. The harness was deleted from both trees afterwards and neither committed.
- **Correction to the record:** the hashes were **not** verified before the 8R commit. The identity was argued algebraically and then wrongly corroborated by the green suite — the only FNV-1a64 literals in the repository (`StageFamilyDispatchTests.cs`) run on a topology with **no bypass at all**, so they cannot detect a moved bypass draw and were never evidence. The conclusion was right; the claim of having checked it was not. A green suite is not evidence for a property that suite never exercises.
- **Alternatives considered:** inferring S from stage names (rejected — brittle, and the engine would need to know domain names); keeping the 8Q refusal for two-stage networks (rejected — it refuses the only real capture the project has); drawing at `S` and dividing the inflow afterwards (rejected — double-counts the bypass share in three-stage).

---

## D-190 — The daily cap is a Screening admission gate, and its rate is cap ÷ session minutes

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8R.
- **Decision:** A new `DailyCap` field, default **85**, visible for both calendar run modes and hidden for DiagnosticTrace; blank means unlimited. `cap_rate = DailyCap / ClinicCalendar.OpenDurationMinutes` — the session length is read, never hardcoded. The cap applies **only to Screening-bound admissions**: the gate counts them separately from all admissions, and the bypass stream is never throttled. Effective λ is `min(offered routed screening λ, cap_rate)`; the Doctor's λ is `uncapped bypass inflow + capped screening continuation`. `ρ >= 1` still refuses, and the refusal now names BOTH the fitted λ (before the cap) and the cap-derived λ actually used.
- **Rationale:** A clinic's capacity is an admitted-load limit per session, not a uniform rate limit, so modelling it as a rate cap on every stage would be wrong twice over: it would throttle the Doctor (which never queued for screening) and it would hide the fitted demand. Naming only the capped figure leaves a user staring at λ = 0.515 with no way to tell it was 0.670 except by assuming the fit is wrong.
- **Impact:** (+) The user can reproduce a real clinic's session behaviour. (+) A refusal is now diagnosable: both numbers are on screen. (+) 165 appears once, in `ClinicCalendar`, so a session-length change moves the cap rate automatically. (−) Two admission counters instead of one. (−) The cap default changed one pre-existing locked baseline (Phase 8J), which now runs explicitly uncapped with the reason recorded in the test.
- **The Phase 8J locked baseline declares DailyCap = null explicitly because it records a run from before the cap existed. The new default of 85 must not silently rewrite it.**
- **Alternatives considered:** capping total arrivals (rejected — that is a different policy, and the bypass share does not consume screening places); hardcoding the 85-minute divisor (rejected — the session length is already configuration); hiding the cap when the fitted λ is under it (rejected — the cap is a session limit, not a λ override).

---

## D-191 — Backlog at close and drain time are measured per stage, per session

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8R.
- **Decision:** `StageMetrics` gains `BacklogAtClose` (queue + in-service when arrivals stopped) and `DrainMinutes` (last service end minus the arrival window's close). A calendar run records both per session; `SimulationResult` exposes `BacklogPerDay` and `DrainPerDay`, and the results panel shows a per-stage table whose Basis column reads `single session` or `average of N sessions`. The summary line is the **maximum** drain across stages, never the sum.
- **Rationale:** "Average wait" says nothing about what a patient faces at closing time, and utilisation can look healthy while a queue is left stranded. Drain is the number a clinic manager can act on. The maximum is correct because the system is empty once its slowest stage is empty; summing would double-count patients moving between stages.
- **Impact:** (+) Performance Measures answers "how bad was the end of the session", which it previously could not. (+) Multi-day runs label their figures rather than passing one day off as the week. (−) Two more fields on `StageMetrics` and two arrays on `SimulationResult`. (−) The table duplicates the per-stage row count already shown in the metrics table.
- **Alternatives considered:** reporting only the drain and deriving backlog from it (rejected — backlog is the state, drain is the consequence); summing stage drains (rejected — double-counts).

---


## D-193 — Per-stage, per-session series alongside the unchanged scalar (Phase 8R.1)

- **Date:** 2026-10-03
- **Status:** Accepted (owner ruling)
- **Context:** 8R.0 gave each stage a scalar `BacklogAtClose` and `DrainMinutes` and
  gave `SimulationResult` a system-wide `BacklogPerDay` / `DrainPerDay`. The results
  table then averaged the SYSTEM series and printed that one number on every stage
  row. On a single-day run this was accidentally correct. On a multi-day run it was
  wrong in the exact case the feature exists for: two stages with genuinely different
  backlogs were reported with identical figures.
- **Decision:** the scalar keeps its original meaning — the state at the final close
  of the run. Two new per-stage series, `StageMetrics.BacklogAtCloseBySession` and
  `StageMetrics.DrainMinutesBySession`, carry one entry per operating session. The
  results table averages each stage's OWN series. Where a scalar and a mean are shown
  together, both are named ("final session" vs "mean across N sessions", with a range)
  so no reader can mistake one for the other. A single-session run produces a
  one-entry series and shows the scalar alone.
- **Rationale:** the two figures answer different questions. The scalar is a
  point-in-time reading at the end of the run; the mean is a typical session. Collapsing
  them loses one of the two, and the 8R.0 table collapsed them into the *wrong* one.
- **Implementation details:**
  - `CalendarGate` gains `_dayStageLastServiceEnd[day][stage]` alongside the existing
    system-wide `_dayLastServiceEnd`. The system array is deliberately untouched: it is
    the numerator's counterpart in `OperatingTimeMinutes` and repurpose it would move
    every recorded utilisation baseline.
  - `NoteServiceEnd` therefore takes a stage index, and the call moved from the event
    switch in `Run` into `HandleServiceEnd` — the first point where the completing
    patient's stage is known. Recording it in the switch would have meant deriving the
    stage from the event type and keeping that mapping in step with `HandleServiceEnd`.
  - `SimulationResult.BacklogPerDay` / `DrainPerDay` are retained unchanged for
    compatibility; the per-stage table no longer reads them.
  - `CalculationsTextBuilder` emits both figures with their labels for multi-day runs.
- **Impact:**
  - *Positive:* stage rows are finally stage-specific; the total-drain summary keeps
    `max()` (the system empties when its slowest stage empties) and is labelled
    "final session" so it cannot be read as the mean shown beside it.
  - *Negative:* two similarly named figures now coexist, which is a presentation
    cost. Mitigated by labelling both at every point they appear.
- **Owner ruling (2026-10-03), accepted without change:** the total-drain summary
  **stays on the final-session scalars**. It answers "when does the clinic actually
  finish on the last day", which is a final-session question, and the scalars mean
  final session. Putting the summary on the mean basis would reintroduce exactly the
  semantic confusion the per-stage series was added to remove. The summary therefore
  reads `max()` of the per-stage final-session drains and says "final session" in its
  own text, so it cannot be read as the mean displayed beside it.
- **Alternatives considered:** (a) redefining the scalar as the mean — rejected, it
  silently changes the meaning of an existing, already-documented field; (b) dropping
  the scalar and showing only series — rejected, the final-session reading is the one
  that describes the run that just finished; (c) a sum of per-stage drains — rejected,
  it double-counts patients moving between stages.


## D-192 — Phase 8R verification: behaviour tests on constructed data, evidence frames for the UI

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8R.
- **Decision:** Every 8R behaviour is asserted on constructed data that CI can run. The real clinic capture keeps one test and one frame each, and both **return early when the file is absent** rather than asserting against a fixture that never reaches the two-stage shape (D-178). The capture is analysed at run time and the reference figures are re-derived, not written down; literals appear only where they are the contract (85, 165).
- **Rationale:** Hardcoding the owner's reference numbers would make the test agree with the code by construction — it would pass under a wrong fit and fail under a correct one. Re-deriving them means a change to the fitting or the routing shows up as a failure.
- **Impact:** (+) The tests fail for the reason they were written. (+) CI needs no patient data. (−) The capture-gated assertions are not exercised in CI, which is why every one of them has a constructed twin.
- **Alternatives considered:** committing a de-identified excerpt (rejected — not the owner's call to make); asserting only the constructed data (rejected — the real numbers are the point of the gate).

---

---

## D-187 amendment — serial header unified to `#` (owner ruling, 2026-10-03)

The point (b) open item below is **closed**. The owner reviewed the split and ruled
that `#` is the accepted form, on the grounds that the inconsistency originated in
their own prompts — 8Q.3 said `#`, 8Q.5 said `No.` — so this corrects the brief,
not the implementation. The three tables added in 8Q.5 now read `#`, no
requirement is amended (FR-UI-34 already specified `#`), and all three serial tests
assert `#`. Recorded as v1.11.1 in the PRD and D-188 here.

---

## D-194 — A computed get-only property needs its own `PropertyChanged` (Phase 8S, issue 3)

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8S.
- **Decision:** `ResultsPanelViewModel.TraceBody` is computed from `TraceText`, and the XAML binds `TraceBody`. Because a computed get-only property has no field for the `[ObservableProperty]` generator to attach to, the class raises it explicitly from `partial void OnTraceTextChanged(string value) => OnPropertyChanged(nameof(TraceBody))`.
- **Rationale:** The generated setter raised only `TraceText`. The panel is on screen from launch and the run arrives afterwards, so the trace binding was first evaluated against the empty state and never re-evaluated: a ClinicDay/Detailed run recorded **9,471 characters** and the screen said *"No trace was recorded for this run."* for the rest of the session. The recorder, the coordinator and the engine were all correct — a direct probe produced 136 trace lines — so the defect was entirely in the notification.
- **Impact:** (+) The trace panel is a live surface in every run mode. (+) The failure mode is impossible to reintroduce silently: the rendered assertion reads the `TextBlock`, not the property. (−) One extra notification per trace update; negligible at these sizes.
- **Alternatives considered:** binding the XAML to `TraceText` and dropping `TraceBody` (rejected — `TraceBody` carries the "state why it is empty" behaviour, AGENTS §16.1); making `TraceBody` an observable field (rejected — it would duplicate the state and let the two disagree).

**The test that was wrong, and why it matters.** `ResultsPanel_EventTrace_AlwaysVisible_AfterRun` built a completed run and *then* showed the window, so the binding was first read against populated state — a state the app never reaches. It passed against this defect. It is now
`ResultsPanel_EventTrace_PopulatesAfterRunShownWindow`: the window is shown empty, the run lands afterwards, and the assertion reads the rendered `SelectableTextBlock`. Verified by mutation — removing the notification makes it fail with *"Assert.Contains() Failure"* while the six sibling tests stay green. This is D-166's family again: a test that modelled a state the user never sees.

---

## D-195 — The pinned trace ceiling is 208 px and the scrolling middle has a 120 px floor (Phase 8S, issue 2)

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8S.
- **Decision:** Keep the existing `Grid RowDefinitions="Auto,*,Auto"`. Lower the trace `Border`'s `MaxHeight` from 240 to **208** px and add `MinHeight="120"` to `WidgetScroller`.
- **Rationale:** The owner reported the header and the trace as overlapping the widget area at a short window. Measured, the three rows **tiled exactly and never overlapped** — what actually happened is that the 240 px ceiling left the `*` row only **101 px** at a 420 px window, a strip rather than a readable area. 208 px sits just above the trace's own inner `ScrollViewer` (176 px), so the box gives up only heading chrome it cannot scroll away. The floor guarantees a usable middle at any window height.
- **Measured after the change** (`Phase8SLayoutTests`, 1200 px wide):

  | Window | Header | Middle | Trace | Middle extent vs viewport |
  |---|---|---|---|---|
  | 760 | 63 | **473** (was 441) | 208 | 2875 / 473 |
  | 560 | 63 | 273 | 208 | 2875 / 273 |
  | 420 | 63 | **133** (was 101) | 208 | 2875 / 133 |

- **Impact:** (+) +32 px of scrolling area at both 760 px and 420 px. (+) The tiling is asserted in window coordinates, so "they do not overlap" is a test rather than a claim. (−) The trace panel is 32 px shorter at full size; it scrolls internally.
- **Alternatives considered:** restructuring to explicit proportional rows (rejected — `Auto,*,Auto` is not the defect and rewriting it would change the tiling that D-169 relies on); a `MaxHeight` in the 180–200 range (rejected — below 208 the box would clip its own scrollbar chrome).

---

## D-196 — The Per-server detail table is removed; the chart's bars carry everything (Phase 8S, issue 4)

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8S.
- **Decision:** Remove the collapsed "Per-server detail" section from `ResultsPanel.axaml`, and with it `PerServerDetailRow`, `PerServerDetailRows`, `BuildPerServerRows`, the `FormatPercent` helper it orphaned, and `UtilisationChartData.PerServerDetail` with the `UtilisationServerDetail` record. Nothing else in the codebase consumed them.
- **Rationale:** The owner's ruling. The section existed to give back the individual server numbers that the chart's 1/c rescale hides — but `UtilisationBarRow` already carries every one of them (`StageName`, `ServerNumber`, `Utilisation`, `Contribution`, `ServerCount`, `IsOutlier`), the bar tooltip prints them, and the caption states the arithmetic. The table duplicated a surface that was already complete, and D-171's "both numbers" requirement is a property of the **data**, which outlives the table.
- **Impact:** (+) One fewer collapsed section and one fewer representation of the same numbers to keep in step. (+) `PerServerDetail_...` could not go stale against the bars, because it no longer exists. (−) A reader who wanted a per-server number must hover a bar or read the tooltip.
- **Verification:** `UtilisationChart_BarsCarryEverythingTheDetailTableCarried` asserts the removal claim rather than assuming it — 11 bars in flattened order, both numbers in range on every bar, `Contribution == Utilisation / ServerCount` to 6 places, and exactly 2 outliers. The two D-171 invariants that previously read the detail rows now recover the stage total from the equal-share benchmark (`EqualShare × c`), which is the same number by a different route.

---

## D-197 — The equal-share benchmark is verified structurally, not by pixel extraction (Phase 8S, issue 5)

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8S. **Pixel-level verification was attempted and abandoned; recorded rather than glossed.**
- **Decision:** Assert the benchmark's position from the structure that decides it, and add `Padding = 0` to the per-stage `ColumnSeries`.
- **Rationale:** The owner asked for verification against realised bar geometry. A pixel probe was written: capture the window, scan for tall dark runs (bars) and wide dark runs (the line). **`HeadlessScreenshot.Capture` does not contain LiveCharts' Skia layer** — the probe found the x-axis rule and the plot border but no bar or benchmark pixels, so there is nothing to measure. Rather than claim a verification that did not happen, the alignment is pinned by the invariant that determines it: there is one `ColumnSeries` per stage, each holding a value only at its own stage's slots, so **every category is claimed by exactly one column series**. LiveCharts divides a category's band between the series that have a value in it; with one claimant the bar is centred, and a line at the same index is centred on it. Two claimants would split the band and slide the bar off the line.
- **Verified by mutation:** forcing every stage to start at slot 0 made `UtilisationChart_BenchmarkLine_AlignedWithBarCentres` fail with *"category 0 ('Triage S1') is claimed by 3 column series — the band would split and the benchmark would miss the bar centre"*.
- **`Padding = 0`:** LiveCharts insets each bar inside its share of the band by `Padding`, which moves the drawn bar off the category centre the line is drawn at. Zero removes the inset.
- **Impact:** (+) The alignment has a test with teeth and a stated mechanism. (+) Markers stay off (`GeometrySize = 0`) so the benchmark reads as a reference, not a second data series. (−) The exact pixel position is still unverified in an automated gate; `phase-8s-utilisation-benchmark.png` is the owner's visual check, per §18 / D-089.

---

## D-198 — Bottom buffers: Input tab gains one, Config panel's is measured and kept (Phase 8S, issue 6)

- **Date:** 2026-10-03
- **Status:** Implemented and verified in Phase 8S.
- **Decision:** Add a `SpaceXl` (32 px) trailing buffer inside the Input tab's scrolling `StackPanel`. **Keep the Config panel's existing `SpaceL` (24 px)** — measured, not assumed.
- **Rationale:** Both buffers are real elements inside the scrolling content, because a taller `ScrollViewer.Padding` would extend the **viewport** rather than the scrollable **extent** and would not let the last section travel clear. The Config panel's `PinnedFooterBar` measures **67 px** tall and begins exactly where the viewport ends, so its 24 px buffer is the gap the last section gets when scrolled fully down — real clearance, and the test asserts a ≥ 16 px floor so a future token change cannot quietly remove it. The Input tab has nothing pinned beneath its scroller, so the buffer is the only breathing room its last section gets, and it gets `SpaceXl`.
- **Impact:** (+) The Input tab's last section can scroll clear of the window edge. (+) Both buffers are asserted at 900 px **and** 420 px, and `InputTab_LastFieldFullyVisible_OnShortWindow` scrolls to the end and checks the content no longer overruns the viewport (D-169 — a default-size frame is not the failing size).
- **Note on the fixture:** the empty Input tab fits a 420 px window, so that test would pass vacuously. It loads the committed `samples/sample_3stage_clinic.csv` rather than inventing data, so the scrollable content is what a user actually sees after choosing a file (D-178).

---

## D-187 amendment — the numeric-alignment rule needs a shared column (Phase 8S, issue 1, owner ruling)

The owner reviewed the System totals widget and ruled that its values belong **beside
their labels**. D-187 right-aligns numeric columns so their decimal points line up,
and that rule is unchanged for the **four real listing tables** (per stage,
performance measures, chi-square, analytical) — all of them keep right-alignment and
their serial columns.

The amendment is to the Overview **System totals** widget only. It is a `label:value`
list, not a listing table: it has no header row and no shared column set, because every
row is its own `Grid`. `ColumnDefinitions="170,*"` with `TextAlignment="Right"` pushed
every value to the panel's far right edge — measured at **x = 1118** when the label
column ends at **x = 186** — without lining any two values up with each other, since
each row sizes independently. `ColumnDefinitions="170,Auto"` with
`TextAlignment="Left"` puts the value next to its own label, which is what a
label:value list is for.

The test that proves it measures **where the glyphs are**, not the cell: a
right-aligned `TextBlock` in a `*` column has an identical box either way — the digits
move inside it — so measuring `Bounds` is precisely the mistake to avoid (D-186).
Measured after the fix, every value starts at **x = 179**, matching the label column
plus the 8 px spacing, and each value cell hugs its text.

---

## D-199 — The horizon counts operating sessions; the clock stays block-indexed (Phase 8T.1, owner ruling)

- **Date:** 2026-10-04
- **Status:** Ruled by the owner 2026-10-04. **Recorded before implementation** — PRD v1.14.0 FR-SIM-12; not yet built.
- **Decision:** `RunMode.GeneratorDays` counts **operating sessions**. `Days = 4` from a Saturday start simulates Sat, Mon, Tue, Wed; the Sunday is skipped and does not consume one of the four. The engine enumerates open days from `StartDayOfWeek`, generates enough 1440-minute blocks to reach the Nth open day, and sets `StopTime` at the end of the **last open block**. Per-session figures are indexed by session ordinal `1..N`. **The internal clock's arithmetic is not touched.**
- **Rationale:** The owner ran `Days = 4` from Saturday and read three sessions on screen, the third of them labelled by position. The cause is arithmetic that has nothing wrong with it: `StopTime = (generatorDays − 1) × 1440 + 165` assumes the Nth block is open, and `Enumerable.Range(0, gate.GeneratorDays)` assumes the Nth *session* is the Nth *block*. Both hold only when no closed day falls inside the horizon — true for a single day, false for any multi-day run that crosses a weekend, which is every run longer than five days. Two separate consequences follow, and the second is the one a screenshot would not show: the per-session series (`BacklogAtCloseBySession`, `DrainMinutesBySession`, D-193) get an entry per **block**, so a Sunday contributes a `0` backlog and a `0.0` drain that then enter every average. A run of Sat/Sun/Mon/Tue averaged three real sessions with one empty one.
- **Why not simply generate N open days back to back** (the obvious "fix"): because the clock is wall-clock based (FR-SIM-10) and the trace is read in the viva as a real timetable. Compressing a Sunday out of the clock would make "Day 2 = Monday 08:15" render at Monday's t = 1440 with no Sunday in between, and every clock-facing figure — `FormatClock`, the queue-length x-axis, the trace timestamps — would become a lie that only a reader who checked the arithmetic would catch. **The gap between sessions is the model**, so it is kept, and only the count and the projections change.
- **Impact:** (+) `Days` means what a user reading it means. (+) A closed day produces no row, no zero, and no dilution. (+) Session metadata (ordinal, weekday, block index) travels on the result, so FR-UI-38 and FR-UI-40 label rows from run data instead of re-deriving the calendar. (+) The cap resets per operating session rather than per block, which is the same bug one layer down. (−) `StopTime` and the per-session array sizes become functions of the calendar rather than of `GeneratorDays`, so every array indexed by "day" in `CalendarGate` needs re-checking — **nine** sites today (`Engine.cs:307, 308, 444, 449, 453, 464, 469, 975, 1059`). (−) A run's absolute duration in minutes grows (from Saturday the fourth session is block 4, so the arrival window now closes at **5 925** minutes (`4 × 1440 + 165`) instead of 4 485 (`3 × 1440 + 165`)), so any test asserting a horizon from `Days` must be rewritten to assert sessions instead.
- **Alternatives considered:** (a) *keep block indexing and let the user count closed days* — the current behaviour; rejected by the owner as the reason for the request. (b) *rename the field* to "Calendar days" — rejected: it documents the bug instead of fixing it, and the field is what the user is reading when they are misled. (c) *let the user choose* between the two readings — rejected as speculative flexibility for a case with one correct answer (rule 2, AGENTS).

---

## D-200 — The results panel becomes one inline sequence; D-184's pinning is withdrawn (Phase 8T.5, owner ruling)

- **Date:** 2026-10-04
- **Status:** Ruled by the owner 2026-10-04. **Recorded before implementation** — PRD v1.14.0 FR-UI-37 + FR-UI-35 amendment. **Implemented in Phase 8T.5 (2026-11-09):** `ResultsPanel.axaml` is one `ResultsScroller`; the pinned-row tests were replaced, not repaired.
- **Decision:** Run header, widgets and event trace form **one vertical sequence in a single scroll region**, in that order. Nothing is pinned above or below it. FR-UI-35's pinning clause, its 240 px ceiling and its internal scrollbar are withdrawn; the parts that survive are that the trace is always in the flow, is never a toggleable widget, and a stale preferences entry cannot hide it. FR-UI-11's pinned **Start Calculation** is explicitly untouched.
- **Rationale:** D-184 pinned the trace below the scrolling body for one stated reason: *"scrolling to any widget can never push the trace off screen — a trace you have to scroll to find is a trace that was not read."* D-195 then measured what that guarantee cost, in the same panel: at a 420 px window the two pinned `Auto` rows left the `*` row **101 px**. The mechanism is unavoidable — row 1 is a `*` between two `Auto` rows, so every pixel the pinned rows do not want is taken from the one row that has to absorb it. So the row added to guarantee the trace's presence is the row that made the widgets unreadable, and the owner judged the widgets the more important consumer. The reversal is recorded with its reasoning intact rather than as a quiet edit, because D-184's argument was not wrong — it was **outranked by a measurement taken later**.
- **What survives the reversal:** the trace is still not a widget the user can switch off (FR-UI-14 keeps it out of the picker, and a pre-8Q.4 preferences file still loads with the stale key ignored), and the sequence ends with a bottom buffer so the trace's last row is never flush against the panel edge (D-198). The trace keeps the **last** position rather than a pinned one: last is the one placement that is never pushed off by a widget added later, which was D-184's real worry, satisfied without spending viewport.
- **Impact:** (+) One scrollbar instead of three independent regions; a short window scrolls the whole panel rather than crushing one row. (+) The header and the Customise control scroll with the content instead of holding ~180 px of it permanently. (−) The trace is now below the fold after a run — the viva cost D-184 was written to avoid — which is why FR-UI-39's side note and the per-session table are ordered to be readable without it. (−) `ResultsPanel_EventTrace_HasFixedMaxHeight` and `_InternallyScrollable` encode the withdrawn clause and are **replaced, not repaired**; `Phase8SLayoutTests.ResultsLayout_TracePanelCeilingLeavesTheMiddleRoomAtAShortWindow` measures a ceiling that will not exist, so it is re-pointed at the new layout. (−) Every test that located the body by guessing ("the ScrollViewer containing the widgets") has to name the single scroller.
- **Alternatives considered:** (a) *keep pinning, shrink the trace to a collapsed header that expands on demand* — a persistent collapse state is state to persist, test and document, and the owner's instruction was the inline flow. (b) *pin the header, trace inline* — rejected: the header is the cheaper of the two to lose (three text lines the run's own numbers already state in the metrics table), and pinning anything re-creates the `Auto,*,Auto` squeeze. (c) *keep both pinned and let the window scroll* — that is what D-195 already does with `MinHeight="120"`, and it means the pinned rows stay on screen while the widgets scroll under them, which is the layout the owner rejected.

---

## D-201 — Per-session totals need collected data, so wait samples become timestamped (Phase 8T.2, owner ruling)

> **Cross-reference (D-224, Phase 8Z):** this decision changed the *container*
> of `WaitingTimeSamples` to `(Time, Minutes)` while leaving the wait value
> untouched — that guarantee still holds, and the waiting-time histogram still
> reads `Minutes` only. D-224 later reshaped the histogram's *binning* (zero
> bar, p95 ladder bins, overflow, named axes) and added the separate
> `UnfinishedWaitSamples` list for censored waits; it does not alter this
> decision's timestamping or its byte-identical-bin gate.

- **Date:** 2026-10-04
- **Status:** Ruled by the owner 2026-10-04 (per-day totals must include served counts and wait times). **Recorded before implementation** — PRD v1.14.0 FR-STAT-9 + FR-UI-38; not yet built.
- **Decision:** Collect per-session, per-stage served counts, mean queue wait and mean queue length. `StageMetrics.WaitingTimeSamples` changes from `IReadOnlyList<double>` to timestamped samples `(Time, Minutes)`. `PatientsServed` keeps its whole-run meaning; a per-session count is added beside it, never in place of it.
- **Rationale:** The owner's "per-day totals including served and wait times" cannot be built from what exists. `PatientsServed` is one number for the whole run, and `WaitingTimeSamples` is a bare list of doubles with **no time**, so a session cannot be attributed to a sample. The tempting shortcut is to assume sample order implies session order — samples are appended as waits complete, which usually is the session order, and "usually" is exactly the failure that produces a plausible wrong number in a viva. Timestamping the sample removes the assumption: `Time` is already known at the point the sample is taken, so bucketing is arithmetic.
- **Why the consumers are safe:** the waiting-time histogram (FR-UI-4/D-123), the simulation-verification widget (D-136) and the output-side chi-square all read **the wait value**, which is unchanged; only the container gains a field. The gate for this phase is that the histogram's bins stay **byte-identical** before and after — a change to a public `StageMetrics` shape that does not perturb a single downstream number is the evidence that it was additive.
- **Impact:** (+) The per-session table becomes a projection of collected data instead of a re-read of the trace, which is what FR-UI-38 needs. (+) The timestamp is independently useful — a wait distribution by clock time is a question the trace currently answers by hand. (−) `StageMetrics` is a public Core record, so this is a breaking shape change for every consumer, including the CLI. (−) A session with no arrivals at a stage has **no** mean (absent, not `0.0`); printing `0.0` would read as "patients waited no time", so the table renders an em-dash there, and a test must pin the difference between absent and zero.
- **Alternatives considered:** (a) *attribute samples by index range* — rejected above. (b) *recompute waits from the retained queue series* — the queue series is sampled per event and does not pair a patient with a wait, so it cannot recover the distribution, only its length. (c) *store one pre-aggregated histogram per session instead of per-sample times* — cheaper, but it discards the samples that FR-UI-4 and the output-side chi-square already consume, trading a reusable collection for a narrow one.

---

## D-202 — The trace becomes a virtualised table of structured events, and rejected arrivals get one muted line (Phase 8T.4, owner ruling)

- **Date:** 2026-10-04
- **Status:** Ruled by the owner 2026-10-04. **Recorded before implementation** — PRD v1.14.0 FR-UI-39 + FR-STAT-10 + NFR-11. **Implemented in Phase 8T.4 (2026-11-09):** `RunOutcome.TraceEvents`, structured `TraceRow` projection, `ItemsControl` table with a subtle not-admitted note, and a refused-arrival counter on the result.
- **Decision:** Render the Results-panel trace as a virtualised table of the engine's `TraceEvent` records, one row per event. Beside it, a single subtle caption reports the run's total **not-admitted arrivals** and names both reasons. The formatted text trace stays in the model (CLI `trace`, trace file, existing tests); only the on-screen rendering changes. A copy-trace control is **out of scope** for this phase, recorded rather than silently dropped.
- **Rationale:** The engine already emits structured events (`Core.Trace.TraceEvent`: `Time`, `Type`, `PatientId`, `StageName`, `ServerId`, `QueueLength`, `Details`) and `TraceFormatter` renders them to text. The App keeps only the **strings** (`RunOutcome.TraceLines`), so the structure is thrown away at the boundary and the GUI has one `SelectableTextBlock` of pre-formatted prose. For a 4-day run that is **12,371 lines**, of which **3,201** are `arrival not admitted` and **3,524** are arrivals at all — so roughly nine in ten arrival rows describe a patient who never entered the clinic, and they are interleaved with the rows the viva is read from. A table makes the trace scannable by time/type/patient; the side note accounts for the rest so the padding is explained rather than silently trimmed (deleting those rows would hide a real property of the generator).
- **Why the rows come from `TraceEvent` and not from splitting the text:** the formatted string is a **rendering**. Building a table by parsing it makes every future formatting change — a column, a caption, a clock-format preference — a latent parsing break in the GUI, and it would silently drop any field the formatter chooses not to print. The structured records are already there.
- **Why the count is one total, not two:** the two reasons (outside the opening window, over the session cap) are distinguishable in principle, but splitting them is a second requirement the owner did not ask for. The caption names both reasons and shows one number, which is enough for the reader to understand the padding. A two-way split is recorded as out of scope so it can be asked for rather than assumed.
- **Impact:** (+) The trace becomes readable and countable, and the padded rows are accounted for. (+) `TraceEvent` reaches the GUI, so future widgets can filter by type without re-parsing. (−) A virtualised table is a new control with its own layout and keyboard obligations (AGENTS §16.7), and NFR-11 adds a performance contract because this is the one widget whose row count is not bounded by the patient count. (−) The rendered text trace disappears from the GUI, so `ResultsPanel_EventTrace_PopulatesAfterRunShownWindow` — the test that caught the empty-trace defect in 8S — has to be re-pointed at rows rather than at a `SelectableTextBlock`, or it will pass over a table that never populates. (−) 3,201 rows still cost memory; virtualisation bounds the **rendered** rows, not the retained events.
- **Alternatives considered:** (a) *drop not-admitted rows from the GUI trace* — rejected: it would make the GUI trace disagree with the CLI trace and the trace file, which is worse than a long trace. (b) *keep the text block and add the table below it* — rejected: two renderings of one artefact, and the text block is the part the owner asked to replace. (c) *write the trace to a file and show a path* — rejected: it moves the viva artefact out of the app.

---

## D-203 — The queue-length chart selects an operating session (Phase 8T.3, owner ruling)

- **Date:** 2026-10-04
- **Status:** Ruled by the owner 2026-10-04. **Recorded before implementation** — PRD v1.14.0 FR-UI-40. **Implemented in Phase 8T.3 (2026-11-09):** session options, filter + rebase, per-selection decimation, reset on a new run, and a 0…165 axis when one session is selected.
- **Decision:** The queue-length widget gains a `SearchableDropdown` listing `All sessions` plus one `Day n (Weekday)` entry per operating session. Selecting a session filters the series to that session's minutes and switches the x-axis to **minutes from session open (0…165)**. `All sessions` keeps today's absolute-clock axis and the ≤ 2000-point decimation.
- **Rationale:** `QueueSample(Time, Length)` carries the absolute clock time and is sampled once per processed event, so a session is recoverable from `Time` by mapping the block index to a session ordinal (FR-SIM-12). A week of lines in one frame is not unreadable — it is unreadable *comparably*: with an absolute axis, Monday's lines sit at t ≈ 1 440–1 605 and Tuesday's at t ≈ 2 880–3 045, so a reader comparing two sessions compares positions as well as values, and the 165-minute structure of a session is invisible. Minutes-from-open makes two sessions directly comparable and matches what the owner asked for when they pointed at the Saturday/Monday/Tuesday differences.
- **Why `All sessions` stays the default:** it is the only view that shows the thing the multi-day run is actually evidence of — that one session's backlog is cleared before the next one begins (D-191's backlog and drain figures). Filtering must not become the only way to see it.
- **Impact:** (+) A single session's queue shape is readable; two sessions can be compared directly. (+) The selector is built on the existing `SearchableDropdown` (FR-UI-6), not a new control. (−) The decimation must be applied **per selection**, or a single session of ~500 samples would be decimated against a 7-day series' budget. (−) Session ordinals belong to the run that produced them, so the selection resets to `All sessions` on a new run — a persisted selection would point at a session that no longer exists. (−) Closed days must not appear as options; an option that plots nothing is worse than no option.
- **Alternatives considered:** (a) *one small multiple per session* — rejected as unspecified scope, and it fights the widget picker for vertical space. (b) *filter by weekday rather than by session* — rejected: the clinic week has five open days, so "Saturday" would match one session and read as a rule it is not. (c) *shade closed-day bands on the existing plot* — genuinely useful and cheap, and **not** what was asked for; recorded here as a candidate rather than smuggled in.

---

## D-204 — The pinned trace box gives up 8 px so the middle row keeps its floor (Phase 8T.1, consequence of D-199)

- **Date:** 2026-10-04
- **Status:** Decided and implemented with 8T.1. Recorded here rather than left as an unexplained number, because `ResultsPanel_EventTrace_HasFixedMaxHeight` asserts it.
- **Decision:** Lower the event-trace Border's `MaxHeight` from **208 px to 200 px** (`ResultsPanel.axaml` row 2). Nothing else about the pinned layout changes.
- **Rationale:** FR-SIM-12 added a fourth caption line to the run header naming the resolved operating sessions. At a 420 px window the three rows then wanted **426 px** (Auto header 98 + `MinHeight` 120 + trace 208), and Avalonia's Grid resolved the overflow by shrinking the **Auto** header row by 3 px, so the header's box and the scrolling middle overlapped by 3 px and `Phase8SLayoutTests.ResultsLayout_MiddleRowKeepsAUsableHeightAtEveryWindowSize(420)` went red (expected 98, actual 95). The trace box is the row whose declared purpose is to give up space under pressure — D-195 set its ceiling precisely so it could not starve the middle — so it is the row that gives. 200 px is still above the inner ScrollViewer's own 176 px, so the box still gives up only the heading chrome it cannot scroll away, which was the whole point of 208.
- **Why not the alternatives:** (a) *relax the 8S test's 1 px tiling tolerance* — rejected: the overlap is real, the test is the thing that caught it, and a 3 px seam that grows with every added header line is a layout that will eventually cover content. (b) *drop the session caption from the header* — rejected: FR-SIM-12's point is that the resolved sessions are visible on the run, and the header is where the run's other facts already live. (c) *make the trace row shrink responsively to the window* — rejected for this phase: it puts layout arithmetic in the view model, and Phase 8T.5 deletes all three rows in favour of one inline scroll sequence (D-200), so a responsive pinned row would be built only to be removed.
- **Impact:** (+) The 8S middle-row floor and exact tiling are preserved at 420 px with a header line added; 426 - 6 = 420 fits. (+) The change is one number, in the place whose comment already explained the ceiling. (−) The pinned trace box is 8 px shorter in every window size, which is invisible at any real window height and is deleted by 8T.5 anyway. (−) `ResultsPanel_EventTrace_HasFixedMaxHeight` had to be re-pointed at 200 px; that assertion is on the 8T.5 replacement list, so it is edited once here rather than rewritten twice.
- **Verification:** `Phase8SLayoutTests` (760/560/420 px tiling, floor and scroll-extent), `ResultsPanelBufferTraceTests.ResultsPanel_EventTrace_HasFixedMaxHeight`, and the new `Phase8T1CaptionTests` — 23 tests green in Release, and the full 876-test suite green in Release and Debug on 2026-10-04.

---

## D-205 — The CLI honours `--start-day`, and prints the sessions it resolved (Phase 8T.1, defect found while documenting the command)

- **Date:** 2026-10-04
- **Status:** Fixed with 8T.1, before the branch was committed. Recorded because the same shape of defect — a receipt describing something other than what ran — already cost D-176.
- **Decision:** `SimulateNetworkCommand` passes `new ClinicCalendar(startDayOfWeek: startDay ?? DayOfWeek.Monday)` to the engine instead of a default calendar, and the "Clinic day model" block prints `Operating sessions`, `First session weekday`, `Per-session cap` and a `Sessions` line listing `Day n (Weekday)` for every resolved session.
- **Rationale:** `--start-day` was parsed, validated, printed and then dropped on the floor: the run was handed `new ClinicCalendar()`, which starts on Monday. So `--start-day Saturday --days 4` simulated Mon/Tue/Wed/Thu while the receipt above the metrics said `Start day: Saturday`. It is the same class of defect as D-176 — the printed line was individually correct and described a run that never happened — and it survived every existing CLI test because the one test that passed `--start-day` passed `Monday`, which is what the code did anyway. A test cannot catch a flag that is exercised only at its default value.
- **Why printing the sessions is the point, not the decoration:** the owner-facing reason for 8T.1 is that a run should say which days it covered. The new `Sessions` line is the honest form of that, and it is what exposed the bug: the line read `Day 1 (Mon) · … ` directly beneath `First session weekday: Saturday`. Printing the resolved sessions and asserting *those* — rather than asserting the echoed flag — is the assertion that fails against the old code. **Verified by reverting:** with `new ClinicCalendar()` restored, **2 of the 3 new cases fail** (Saturday and Friday) and 0 fail with the fix; the Monday case passes both ways, which is exactly why the old suite was green.
- **Impact:** (+) `--start-day` does what its help text says, on every weekday, not only Monday. (+) The CLI now reports the sessions a run covered, so a reader can check the calendar arithmetic without re-deriving it from the weekday. (−) A run that previously started Monday by accident now starts where it was told, so **CLI numbers produced with `--start-day` other than Monday change** — they were answering a different question. (−) `Sessions` can be a long line for a long horizon; the CLI is a terminal surface and prints them all rather than abbreviating, because a truncated list is the defect this phase exists to remove.
- **Alternatives considered:** (a) *remove `--start-day`* — rejected: 8T.3 makes a session selector a first-class control in the GUI, and dropping a calendar control from the CLI would make the two surfaces disagree about what a run can be asked for. (b) *warn when `--start-day` is not Monday* — rejected: it documents the bug instead of fixing it. (c) *make the engine default its calendar from a process-wide setting* — rejected: ambient state in a simulation library is exactly what D-199's session list exists to avoid.


## D-207 — Absent per-session means displayed as '—', not 0
- **Date:** 2026-10-04
- **Decision:** For the per-session totals table (FR-UI-38, D-201), a session that has no wait/queue samples is shown as `—` (an em dash). The served count for such a session remains `0` if no patients completed at that stage in that session, because zero completed is a verifiable fact.
- **Rationale:** A mean over an empty set has no value. Printing `0.0` would mislead the reader into thinking "patients waited no time" when in fact there were no patients whose wait could be averaged. The absence carries information the number would lose.
- **Implementation details:** `StageMetrics.MeanWaitMinutesBySession` and `MeanQueueLengthBySession` are `double?` (null = absent). The App's `ResultsPanelViewModel.SetSessionTotals` renders `—` when null; it renders the numeric value (formatted as `0.###`) when present. `PatientsServedBySession` remains `int` and renders as `"0"` when zero.
- **Impact:** Pos/neg: explicit truthfulness; no numeric misinterpretation. Slight visual change to the new table. Backward compatible (only affects the new per-session table).
- **Alternatives considered:** show `0` (loses the "no data" distinction), or `n/a` (less compact), or omit the cell (harder to scan columns). The em dash matches existing "unavailable" convention in the UI where a value is absent rather than zero.

## D-208 — The analytical widget offers three closed-form models, built on one Erlang-C derivation (Phase 8U)

- **Date:** 2026-11-04
- **Decision:** `OpdSimulator.Core/Analytics/AnalyticalModels` computes M/M/c (exact Erlang-C), M/G/c and G/G/c. The latter two scale the exact M/M/c queue by Allen–Cunneen: `(1 + Cs²)/2` and `(Ca² + Cs²)/2` respectively. At c = 1 those factors are exactly Pollaczek–Khinchine and Kingman, which is asserted by test rather than claimed in prose. The Results widget gains a model selector; `AnalyticalValidationService.Compare` takes the model as a parameter.
- **Rationale:** The owner asked for M/G/1, G/G/1, M/G/c and G/G/c at the same time (2026-11-04). Presenting them as three families rather than six separate calculators keeps **one** derivation to defend at the viva — the Erlang-C queue — with two documented scalings, instead of six formulas that could drift apart. It also removes the 8C limitation that a single non-exponential stage refused the whole comparison: Cs² is now read from that stage's configured `DistributionSpec`, per D-157's rule that verification describes the configured spec and never a refit of the output.
- **Implementation details:** `AnalyticalModels.TryCompute` validates λ, μ, c, Ca², Cs² and refuses ρ ≥ 1 with a named reason. `SquaredCoefficientOfVariation(spec)` maps each family to Var/Mean² (Exponential 1, Deterministic 0, Gamma 1/k, Uniform (b−a)²/12/mean², Normal and Lognormal (σ/mean)²). M/M/c keeps its exponential-service precondition; M/G/c and G/G/c do not require it, which is the whole point.
- **Impact:** (+) Any service family now has an analytical reference, single- or multi-server. (+) Three model names instead of six formulas to defend. (−) M/G/c and G/G/c are approximations (Allen–Cunneen), so a Δ% under them is evidence of approximate agreement, not proof — stated in the report and the manual.
- **Alternatives considered:** six independent calculators (rejected — six derivations, six chances to disagree, no extra evidence); implementing only P–K and Kingman (rejected — the owner asked for the multi-server forms too); keeping the all-exponential refusal and adding M/G only (rejected — it would leave a Normal stage still unverifiable).

## D-209 — Ca² is 1 by construction, so G/G/c and M/G/c agree on every run this engine can produce

> **Superseded 2026-11-07 by D-211 (configurable arrival process) and D-212 (Ca² read from the configured spec).** Kept for the record: it describes the engine before Phase 8V, and the reason the G/G/c option could not yet differ from M/G/c.

- **Date:** 2026-11-04
- **Decision:** The analytical layer takes Ca² = 1 for arrivals and states it in the UI, the report and the tests. The engine's inter-arrival process is `ExponentialSampler`, hard-wired at `Engine.cs:50/110`; there is no configured arrival distribution to read a different Ca² from.
- **Rationale:** A verification surface must describe the thing it claims to describe (D-157). Reporting a G/G/c number computed with an invented Ca² would be a fabricated input wearing a formula's name. The algebra then makes G/G/c equal M/G/c exactly, and `Ggc_EqualsMgc_WhenArrivalsAreExponential` asserts that identity so the equality reads as a proved consequence rather than a bug.
- **Impact:** (+) Nothing in the UI or report claims a variability the run does not have. (−) The G/G/c option shows the same numbers as M/G/c for now; that is the correct answer, and the viva answer is one sentence: exponential arrivals ⇒ Ca² = 1 ⇒ Allen–Cunneen G/G/c reduces to M/G/c.
- **Alternatives considered:** let the user type Ca² (rejected for now — it would make the widget describe a hypothetical run while sitting on real results); add configurable arrival distributions (rejected today — engine change, both-path plumbing, and the owner's deadline; recorded as the natural successor feature).

## D-210 — `validation_report.txt` is produced by a headless `validate` command, not by the GUI

- **Date:** 2026-11-04
- **Decision:** `dotnet run --project src/OpdSimulator.Cli -- validate --lambda … --mu … [--servers --horizon --seed --cs2 --model --out]` runs the engine and writes the report (FR-VAL-6). Default horizon 200,000 minutes, above the D-137 threshold, so a default invocation is valid; a shorter horizon is refused with a named reason.
- **Rationale:** AGENTS §7 has asked for this artefact since M1 and it has been `[ ]` throughout. A CLI command is cross-platform, testable without a display, reproducible by the examiner, and reuses the engine rather than a parallel calculation path. The GUI already shows the same comparison; duplicating the file writer in the view layer would give two sources for one artefact.
- **Implementation details:** The report prints the reproduce-command, inputs (λ, μ, c, Cs², seed, horizon), the model and its formula name, Δ% for Wq and Lq, and PASS/FAIL against the 5% gate. When `--cs2` differs from 1 the report states that the *run* sampled exponential service and the Cs² is an assumption for the model only — the run must not be credited with variability it did not have. Such a run is labelled a **sensitivity analysis** and issues **no verdict**: a PASS/FAIL there would grade the engine on a distribution it never sampled. The CLI has no service-family argument, so it cannot run a genuine M/G/c validation; that comparison is only real from the GUI, where the engine builds each stage's sampler from its configured `StageSpec` (`Engine.cs:298`).
- **Impact:** (+) The §7 deliverable exists and can be regenerated byte-for-byte from the seed. (−) Single-stage only for now: the CLI has no per-stage service-spec arguments, so a three-stage configuration is validated stage by stage or through the widget.
- **Alternatives considered:** a GUI "export" button (rejected — a UI change needing §18 verification for an artefact that has to be reproducible headlessly); writing the report inside the engine (rejected — the engine must not know about file formats).

## D-211 — The arrival process is configurable, and the null spec keeps the legacy Poisson path bit-identical (Phase 8V)

- **Date:** 2026-11-07
- **Decision:** `NetworkTopology` gains an optional `ArrivalDistribution` (`DistributionSpec?`). When it is null the engine builds the legacy `ExponentialSampler` and draws exactly as before; when it is set the engine builds the same `IDistributionSampler` family the service stages use. `DistributionSpecOperations.WithMean` relocates a configured spec onto the λ the run resolved, preserving Ca². `NextPositiveArrival` redraws non-positive samples so a truncated Normal cannot move the clock backwards.
- **Rationale:** The owner asked for a **true G/G simulator** (2026-11-07). Until this phase the engine's arrival process was hard-wired exponential, so the G/G/c model could only ever reproduce M/G/c — the formula existed but the simulation it claimed to validate did not. Sampling the configured family is what makes `Ca² ≠ 1` a measurable property of the run rather than an assumption typed into a widget. The null path is load-bearing: it is what keeps every pre-8V run, including the pinned D-054 seed-42 regression, numerically identical.
- **Implementation details:** `Engine.Run` selects `_legacyInterarrivalSampler` or `_arrivalSampler` from the topology, per run, because the seed is set inside the run. `NetworkTopology` refuses a spec whose mean implies a different rate than `ArrivalRate` and names `WithMean` in the message. `ConfigPanelViewModel` maps the dropdown label to a family (`"Poisson"` → Exponential), carries the family's spread parameter in `ArrivalSpread`, and builds the spec with the λ it can see; `SimulationCoordinator` relocates it with `WithMean(configured, 1/λ)`. A Uniform half-width at or above the mean is refused at the form, because the lower bound would be zero or negative.
- **Impact:** (+) M/D/c, M/E₂/c, G/G/c and the rest are one code path, not a family switch. (+) The analytical layer can read Ca² from the same spec the engine sampled. (+) The form now offers every family the fitter supports. (−) A Normal arrival process is truncated at zero by rejection, so its realised Ca² is slightly below the configured value; the engine refits nothing and reports the configured value, and the report says the family that ran.
- **Alternatives considered:** let the user type Ca² only (rejected — the widget would describe a hypothetical run while sitting on real results, the D-157 mistake); a phase-type approximation of general arrivals (rejected — large machinery for an approximation when the engine can sample the family directly); exponential arrivals with a user-chosen “variability multiplier” (rejected — no distribution corresponds to it, so the analytical inputs would be invented).

## D-212 — Each analytical model states its own applicability, and Ca² comes from the configured arrival spec (Phase 8V)

- **Date:** 2026-11-07
- **Decision:** `AnalyticalValidationService.TryCompare` decides applicability before arithmetic: M/M/c requires exponential arrivals **and** exponential service, M/G/c requires exponential arrivals, G/G/c accepts any variability. Ca² is computed from the run's `DistributionSpec`, never assumed. Each refusal names the model, the offending input and a model that would accept it; `Compare` remains the empty-list wrapper for callers that only need rows.
- **Rationale:** A model selector that silently computes M/G/c numbers for a run with Gamma arrivals would be a formula wearing the wrong label — the same defect class as D-157, one level up. The widget must also explain itself (FR-UI-9): “M/M/c requires exponential service; choose M/G/c or G/G/c” is actionable, a blank table is not. The previous implementation refused every non-exponential service family for every model, which made the selector’s other two entries unreachable.
- **Implementation details:** The service families are read from the per-stage specs when available, because a spec carries the family and parameters the engine sampled; the string list is the fallback for spec-less callers. The steady-state refusal names the actual operating minutes and the 100,000-minute threshold. `AnalyticalValidationViewModel.EmptyMessage` is now an observable refusal channel, so the widget prints the reason that run produced instead of one fixed paragraph.
- **Impact:** (+) The three model names describe three different runs correctly. (+) A refused comparison is diagnosable without reading source. (−) `M/G/c` can no longer be selected for a Gamma-arrival run; the user must switch to G/G/c, which is the model whose assumptions hold.
- **Alternatives considered:** auto-switch to the strongest applicable model (rejected — it would silently change the reference the user chose); keep Ca² = 1 and label G/G/c “not applicable” (rejected — the engine can now run the general process, so refusing to describe it wastes the phase’s evidence).

## D-213 — `validate` samples the requested Ca² and Cs² instead of labelling them assumptions (Phase 8V)

- **Date:** 2026-11-07
- **Decision:** `validate` gains `--ca2` and maps each non-unit squared coefficient of variation to a real distribution: Gamma with shape `1/C²`, Deterministic for `C² = 0`, and the legacy exponential path for `C² = 1`. The report is always a **validation** now; M/M/c and M/G/c refuse a request whose arrival Ca² is not 1, naming G/G/c as the model that accepts it.
- **Rationale:** The D-210 report called `--cs2 ≠ 1` a “sensitivity analysis” because the CLI could not sample a non-exponential service time. That was honest but useless as evidence: it measured the assumption rather than the engine. The engine can sample the distribution (Phase 8I for service, D-211 for arrivals), so the report should make it do so. A G/G/c row is now a comparison between two things that both exist.
- **Implementation details:** The CLI builds `StageSpec(..., serviceSpec)` and `NetworkTopology(..., arrivalDistribution: arrivalSpec)` explicitly, so the sampled distributions are the ones the analytical inputs describe. Defaults keep `--ca2 1 --cs2 1` on the null-spec path, so the published M/M/c numbers reproduce. `validation_report.txt` is a concatenation of three invocations (M/M/c, M/G/c, G/G/c), each with its own reproduce-command; all three PASS at seed 42.
- **Impact:** (+) M/G/c and G/G/c rows are real validations. (+) The report names the family actually sampled. (−) The 5% gate on G/G/c for c > 1 grades an approximation, so the report says so in its Notes.
- **Alternatives considered:** keep the sensitivity label and document the CLI limitation (rejected — the limitation no longer exists); add a `--service-family` flag instead of `--cs2` (rejected — two ways to name the same shape, and `Cs²` is the quantity the model consumes); report only M/M/c (rejected — the owner asked for all three).

## D-214 — The analytical widget can run its own 100,000-minute validation instead of refusing the clinic day forever (D-137)

- **Date:** 2026-11-07
- **Decision:** The widget gains a **Run steady-state validation (100,000 min)** button. It raises an event to `MainViewModel`, which builds a copy of the current parameters with `RunMode = DiagnosticTrace` and `HorizonMinutes = 100,000`, runs it on a background thread, and feeds only the analytical widget. The Results panel keeps showing the run the user asked for; the configuration is untouched.
- **Rationale:** D-137’s steady-state gate is correct — the closed forms are long-run results — but it made the widget permanently empty in the default clinic-day workflow unless the user discovered, by reading the manual, that they had to switch run mode and type a horizon. A validation surface that requires the user to leave it to use it is not finished. A dedicated run keeps both truths: the displayed results are the clinic day, and the comparison is steady state.
- **Implementation details:** The button is visible while the widget is empty and disabled while a validation run is in flight. The run keeps the seed and every distribution, so it validates the configuration on screen. `IsSteadyStateRunning` drives the progress line and the command’s `CanExecute`. The run is not recorded in the Results panel or the trace, so it cannot be mistaken for the user’s run.
- **Impact:** (+) The widget is usable from the default workflow. (+) The comparison is always apples-to-apples with the configured model. (−) A click can spend a few seconds simulating 100,000 minutes; the progress line and disabled button make that visible. (−) A refused configuration leaves the button visible with the reason, so the user can fix the fields and retry.
- **Alternatives considered:** auto-switch the run mode when the widget is opened (rejected — a hidden configuration change the user did not ask for); lower the threshold (rejected — it would report transient numbers as steady state); keep the manual instructions only (rejected — that is the defect).

## D-215 — The trace virtualises inside the results panel's one scroller, using `ItemsControl` + `VirtualizingStackPanel` (Phase 8T.5)

- **Date:** 2026-11-09
- **Decision:** `TraceRowList` is an `ItemsControl` whose `ItemsPanel` is a `VirtualizingStackPanel`, hosted directly in the panel's single `ResultsScroller`. It owns no `ScrollViewer`, no `MaxHeight` and no `MinHeight`. The table is bound to the structured `TraceRows` projection; only the rows in the viewport are realised.
- **Rationale:** FR-UI-37 requires exactly one scrollbar for the results body, which rules out a nested scroller around the table. But a plain `ItemsControl` in an outer scroller realises every item by default — a 10,000-row trace would build 10,000 row visuals at once and defeat NFR-11. `ItemsRepeater` is the usual answer, but it is **not in the base Avalonia 11.3.3 package** (`Avalonia.Controls.ItemsRepeater` is a separate package and is removed in Avalonia 12); adding it for one table would be a new dependency for behaviour the built-in panel already provides. A `VirtualizingStackPanel` as the `ItemsControl`'s items panel uses the outer `ScrollViewer`'s viewport and virtualises against it, which is exactly the contract the panel needs: one scrollbar, bounded realised rows.
- **Implementation details:** The trace is the last item of the single sequence, followed by `ResultsBottomBuffer`. `Phase8T4TraceTableTests.TenThousandRowTrace_RealisesOnlyTheVisibleRows` scrolls the outer scroller to the trace, asserts the realised `ContentPresenter` count is `< 200`, and asserts `ResultsScroller.Extent.Height > Viewport.Height`. `ResultsPanelBufferTraceTests` asserts the trace panel has no `ScrollViewer` descendant and that moving the outer offset moves the trace.
- **Impact:** (+) One scrollbar, bounded visual cost, no new package. (+) The table's rows are ordinary controls, so text selection and keyboard scrolling keep working. (−) Virtualisation depends on the outer scroller's realised viewport; a future change that collapses or remeasures the trace out of the tree would stop realising rows. The tests scroll the trace into view before asserting, which is the same thing the user does. (−) A row cannot be scrolled independently of the panel, by design.
- **Alternatives considered:** (a) *add `Avalonia.Controls.ItemsRepeater`* — a new dependency for one control, and the package is on the path to removal in Avalonia 12. (b) *keep the nested `ListBox` with its own `MaxHeight`* — that is the pinned layout D-200 withdraws, and it gives the body a second scrollbar. (c) *use a `ListBox` without a height cap inside the outer scroller* — a `ListBox` brings selection chrome and its own scrolling expectations into a read-only table, and its default template still introduces a `ScrollViewer`.

---

## D-216 — A categorical axis labeler is assigned, never `??=` (Phase 8T.3 regression)

- **Date:** 2026-11-09
- **Decision:** `ChartControlBuilder.CreateChart` assigns `xAxis.Labeler = CategoricalXLabeler(xCategories)` (or the supplied numeric labeler) unconditionally. It must not use `xAxis.Labeler ??= ...`.
- **Rationale:** LiveCharts2's `Axis` ships a **non-null default** `Labeler` that prints the bare index. The 8T.3 queue-axis work changed the assignment to `??=`, so the default survived and every categorical chart printed `0`, `1`, `2` instead of `Reception S1`, `Screening S1`, … . The string `Labels` were still attached and correct, which is why the data-level assertions passed; only `Phase8MChartControlTests.UtilisationChart_EveryCategoryHasAVisibleLabel`, which invokes the labeler, caught it. This is the D-186 family: the value in memory was right and the rendered output was wrong.
- **Implementation details:** When a numeric `xLabeler` is supplied, assign it; otherwise, when `xCategories` is non-empty, assign the categorical labeler. Added regression coverage is the existing `UtilisationChart_EveryCategoryHasAVisibleLabel`, which now passes against the assignment.
- **Impact:** (+) Categorical axes render their category text again. (+) The failure mode is recorded where the next chart change will read it. (−) None; the fix is one assignment and no behaviour change for numeric axes.
- **Alternatives considered:** keep `??=` and set `Labels` only (rejected — LiveCharts2 prefers `Labeler` when it is non-null); clear the default first (rejected — assigning the correct labeler is simpler and does not depend on the default's identity).

---

## D-217 — The fitting unit is a scale conversion, applied before every fit and never persisted (Phase 8W)

- **Date:** 2026-11-11
- **Decision:** The Input tab's fitting unit (`minutes`, `seconds`, `hours`, `days`, `sessions`) rescales the existing minute samples before fitting. One shared selector governs the inter-arrival fit and every stage's service fit; `minutes` is the default and returns the sample list untouched, so today's output is byte-identical. The unit travels through `InputAnalysisService.FitAll` and is carried on each `FitReport`; charts rebuild their bins, axes and captions in that unit. The engine and every run output (waits, queue lengths, backlog/drain, trace clock) stay per minute. Fitted lambda readouts state the chosen unit and mark converted values "converted from minutes"; a fitted mu in the Parameters section states the fit unit and the manual-unit equivalent. The choice is never read from or written to disk and is not part of the preset schema. The CLI accepts the same named units via `--fit-unit` on `fit` and `simulate-data` only.
- **Rationale:** Divide-before-fit is the only reading that is *honest*: it changes the numbers a reader sees and nothing else. MLE and Pearson chi-square are scale-equivariant, so the fitted family, statistic, p-value and verdict are invariant — the unit is a reporting choice, not a different sample. Aggregating counts per interval would change the random variable (gaps to counts), and time-of-day filtering would change which samples are fitted; the owner explicitly ruled both out. Never persisting follows FR-UI-21's no-auto-restore rule and avoids a preset written on one machine reporting a different unit on another.
- **Implementation details:** `src/OpdSimulator.Data/Fitting/FittingTimeUnit.cs` owns the enum, the minute counts (60/1440/165), scaling, rate conversion, labels, definitions and parsing, so no view hard-codes "minutes". `FitsService.Fit` and `InputAnalysisService.FitAll` take the unit; `InputAnalysisService.BuildHistogram`/`BuildChiSquareChart` title and caption with it (`DefinitionNote` appends `(1 day = 24 h)` / `(1 session = 165 operating minutes)`). `InputTabViewModel.SelectedFittingUnit` is the single selector state, raises `FittingUnitChanged`, recomputes the lambda readouts (the consumed `SelectedWindowLambda` stays per minute) and the shell refits through the existing `ApplyAsync` generation guard. `ConfigPanelViewModel.FittingUnitAccessor` plus `RefreshFittedUnitLabels` restate the Parameters rows' fitted mu. `FitCommand` scales the fitted samples and adds `fitUnit`/`sampleMean` to the JSON beside `sampleMeanMinutes`; `SimulateDataCommand` prints converted lambda/mu with the native per-minute figure in parentheses.
- **Impact:** (+) A user can report and defend a fit per hour, per day or per session without hand conversion, and every figure on screen agrees with its caption. (+) The invariance is tested, not assumed: the same data must produce the same chi-square statistic and p-value in every unit. (+) Minutes remains the untouched default, so all existing fits, CLI output and tests are unchanged. (−) One more state to keep coherent across the Input tab, the Parameters labels and the CLI; a wrong divisor would be invisible in the verdict because the verdict cannot change.
- **Alternatives considered:** aggregate counts per interval and fit a count distribution (rejected — changes the random variable and the verdict, which the owner did not ask for); filter to a time-of-day window (rejected — changes which samples are fitted; that is a different feature); offer a user-entered custom factor (rejected by the owner after first asking for it — named units keep the CLI and presets unambiguous); make the fitting unit also govern typed lambda/mu (rejected — the Parameters section keeps its own Time unit so typed values are never silently reinterpreted); persist the choice in `ui.json` or presets (rejected — startup starts clean, FR-UI-21).

---

## D-218 — Dropdowns are the platform-standard ComboBox, wrapped in `DropdownField` (Phase 8X)

- **Date:** 2026-11-11
- **Decision:** Every dropdown in the app is now Avalonia's built-in **`ComboBox`**, wrapped in one shared control `src/OpdSimulator.App/Controls/DropdownField.axaml` (label + `InfoIcon` + tooltip + optional help anchor around a `ComboBox`). The former custom `SearchableDropdown` was renamed and rewritten around the prebuilt control; its type-to-filter box, "×" clear button and "no matches" empty state are removed. The interaction is the standard one: click or Alt+Down opens, Up/Down moves, Enter/Space commits, Escape closes. `Items` is `IEnumerable?` and `SelectedItem` is `object?`, so the same wrapper serves string lists and enum lists.
- **Rationale:** The owner asked for "something prebuilt from a reputable library for better usability." The custom control existed only to provide type-to-filter and a clear button; it re-implemented opening, keyboard navigation, scrolling, focus and popup placement, and those are exactly the behaviours users expect to be *standard*. A built-in `ComboBox` is maintained by the GUI framework, themed by the app's resource dictionary, and behaves like every other desktop dropdown. The shared wrapper keeps the label/tooltip/help discipline the app already enforces (FR-UI-8, AGENTS §16.7) without re-implementing the control itself.
- **Deviation from the owner's pick (must be reported):** The owner selected **FluentAvalonia's ComboBox style**. `FluentAvalonia` 2.5.1+ requires Avalonia **11.3.12**, while the solution pins Avalonia **11.3.3**; 2.4.1 is the last release compatible with 11.3.3, and FluentAvalonia supplies an **app-wide theme** that would replace the existing `Theme.axaml` resource dictionary and restyle every control, not just dropdowns. Introducing it for one control is a large, late-phase visual change with a framework-version bump. The built-in `ComboBox` is the control FluentAvalonia merely *restyles*, so the usability gain the owner asked for (a prebuilt, familiar dropdown) is delivered without the dependency and version risk. If the owner still wants the FluentAvalonia look after seeing the built-in one, that is a separate, explicit theming decision (bump Avalonia to 11.3.12, adopt FluentAvalonia, re-verify every screenshot).
- **Implementation details:** `DropdownField.axaml` hosts a `<ComboBox ItemsSource="{Binding Items, RelativeSource=…}" SelectedItem="{Binding SelectedItem, RelativeSource=…, Mode=TwoWay}" PlaceholderText="{Binding Placeholder, …}"/>` inside the existing labelled-field chrome; open/move/commit/close are delegated entirely to the `ComboBox`. All 14 XAML usages, `TimeUnitSelector` (which wraps `DropdownField`), `CollapsibleSection`'s type check and the `ControlsDemo` sample were updated. `FR-UI-6` was rewritten as `[UPDATED]`: the type-to-filter, "×" clear and "no matches" clauses are dropped by owner request. The four `SearchableDropdown`-specific tests in `Phase8EFixTests` were replaced by three `ComboBox` tests; `Phase8EScreenshots`, `Phase8SScreenshots`, `ControlsSmokeTests` and the headless interaction helpers now find a `ComboBox` and set `IsDropDownOpen`/`SelectedItem`.
- **Impact:** (+) Standard, familiar, framework-maintained interaction; less custom code to defend in the viva. (+) Label, tooltip and "?" help are still uniform because they come from one wrapper. (−) No type-to-filter and no one-click clear; with six or fewer options per dropdown those were marginal, but it is a real reduction in FR-UI-6 and is recorded as such. (−) A future Avalonia upgrade re-verifies dropdown screenshots (already part of the routine).
- **Alternatives considered:** (a) *adopt FluentAvalonia 2.4.1 (last 11.3.3-compatible release)* — it ships the app-wide Fluent theme, so one dropdown would visually disagree with the rest of the app or force a whole-app re-theme. (b) *bump Avalonia to 11.3.12 and take FluentAvalonia 2.5.1* — the right move only when the owner wants a full re-theme; out of scope for a usability fix and not verifiable from a dead state within the deadline. (c) *keep `SearchableDropdown` and only restyle it* — does not satisfy "prebuilt". (d) *third-party dropdown package* — no reputable, actively maintained Avalonia-11 dropdown package exists that does not also bring its own theme.

---

## D-219 — The distribution-fitting unit selector moves to the Simulation tab's Model section (Phase 8X)

- **Date:** 2026-11-11
- **Decision:** The **Distribution fitting unit** dropdown is **moved** (not mirrored) out of the Input tab's Distribution-fit section and into the Simulation tab's **2 · Model** section, immediately after **Significance level (α)**. `InputTabViewModel.SelectedFittingUnit` remains the **single owner** of the value; `ConfigPanelViewModel` exposes `SelectedFittingUnitLabel` / `FittingUnitOptions` / `FittingUnitSetter`, and `MainViewModel` binds the setter to the Input tab's property. The Input tab only reports the fit; it no longer hosts the selector.
- **Rationale:** The owner asked to control the fitting unit from the Simulation control panel. The Model section is where the fit's *inputs* live (arrival family, spread, significance level), so placing the unit there groups every fit-shaping control in one place and leaves the Input tab as a pure reporting surface. Moving rather than mirroring avoids two selectors that could disagree and keeps a single source of truth.
- **Implementation details:** `ConfigPanel.axaml` gains a `controls:DropdownField` bound to `FittingUnitOptions` / `SelectedFittingUnitLabel` with `HelpAnchor="fitting-unit"`; `InputTab.axaml`'s old selector and `InputTabViewModel.FittingUnitOptions` are removed as orphans. `ConfigPanelViewModel.RefreshFittedUnitLabels` now also raises `OnPropertyChanged(nameof(SelectedFittingUnitLabel))` so the dropdown label follows a change made anywhere. Write-through is asserted by `Phase8XTests` (`Config_SettingTheFittingUnit_ReachesTheInputTab`), and `Phase8WScreenshots` drives the real dropdown to produce the hourly frame.
- **Impact:** (+) One place to shape a fit; the Input tab simplifies. (+) The unit still governs every Input-tab card and still redraws histograms/captions (verified in Phase 8W and re-verified here). (−) The user must switch tabs to change a setting that affects what they read on the Input tab; the Input-tab header now names the location so the hop is discoverable.
- **Alternatives considered:** keep it on the Input tab (rejected — the owner asked for the Simulation panel); mirror it on both tabs (rejected — two owners of one value, and a hidden synchronisation bug waiting to happen); move it without a cross-tab note (rejected — the Input tab would silently change with no visible cause).

---

## D-220 — The Start-blocked banner is silent until the user interacts with the configuration panel (Phase 8X)

- **Date:** 2026-11-11
- **Decision:** A fresh launch no longer shows the red "Cannot start: upload a usable data file…" banner. The banner appears only after the user's first **click or keystroke inside the configuration panel**. The Start button's completeness gate is unchanged: it is still disabled exactly as before, and the banner text is still computed by the same logic. `ConfigPanelViewModel.HasInteracted` gates a computed `StartBlockedBannerMessage` that returns empty until the flag is set; `ConfigPanel.axaml.cs` sets the flag from **tunnelled `PointerPressedEvent` and `KeyDownEvent`** handlers (real input).
- **Rationale:** FR-UI-9 requires an explainable disabled action, but a message the user has not earned yet reads as an error on a screen they just opened. The owner reported exactly that: the app greets them with a complaint. Deferring the *message* while keeping the *gate* separates "explain the disabled button" (still required, still there the moment they try to use it) from "accuse the user of a mistake they have not made". Tunnelled events with `Handled` checks are used so a click on a button or inside a control still counts; focus is deliberately **not** a trigger, because the window auto-focuses its first control on activation and that would defeat the whole change.
- **Implementation details:** `HasInteracted` is set once and never reset (except by launch); `StartBlockedBannerMessage` returns `string.Empty` while false and the full reason afterwards, re-raised on every relevant state change. `ErrorBanner` in the footer binds `StartBlockedBannerMessage`. `Phase8XTests.ConfigPanel_StartBlockedBanner_IsSilentUntilTheUserInteracts` asserts empty → non-empty across a simulated interaction, and `MainWindow_FreshLaunch_HidesTheBlockedBanner` asserts the banner control is not visible on a fresh window (it scopes the search to the `ConfigPanel`, because the Input tab hosts its own `ErrorBanner`).
- **Impact:** (+) A clean first impression; the explanation still appears the instant the user interacts. (+) The Start gate is untouched, so nothing can be run that could not be run before. (−) A user who only reads the screen and never clicks sees no reason for the disabled button until they click; the tooltip on Start (FR-UI-7) still explains it.
- **Alternatives considered:** remove the banner entirely (rejected — FR-UI-9 would be violated and a disabled button with no explanation is worse); show it only after a Start *click* (rejected — the button is disabled, so there is no click event to hook; the user would get no explanation at all); trigger on focus (rejected — auto-focus on window activation would re-introduce the launch complaint).

---

## D-221 — The placeholder Token Generator tab is removed; FR-TOKEN stays planned work (Phase 8X)

- **Date:** 2026-11-11
- **Decision:** The window's tab strip is now **Simulation | Input | Help** (three tabs). The Token Generator placeholder tab is deleted from `MainWindow.axaml`; Help moves to `TabIndex="2"`. `docs/PRD.md` §5.5 (`FR-TOKEN-1/2/3`) is **not** deleted: FR-TOKEN remains planned, and FR-TOKEN-3 now carries a note that the placeholder is gone and the tab will return as a real panel when the feature is built.
- **Rationale:** The owner asked to remove the tab. It held only a placeholder describing a feature that does not exist; an empty tab costs a click and reads as unfinished. Removing the shell surface while keeping the requirement on the books is the honest state: the feature is still wanted, the placeholder is not.
- **Implementation details:** `MainWindow.axaml` loses the tab header and its `PlaceholderContent`; the remaining three tabs are renumbered (`Simulation` 0, `Input` 1, `Help` 2). `MainWindow.axaml.cs`, `PlaceholderContent.axaml.cs` and the shell comments are updated. `Phase3ShellTests` and `Phase7DTests` assert the three-tab order. The compact and full manuals describe the three-tab shell and the deferred feature.
- **Impact:** (+) One fewer empty surface; the tab strip now matches what the app can do. (−) The viva deck must say the token feature is planned, not shipped — the requirement record and both manuals already do.
- **Alternatives considered:** keep the placeholder (rejected by the owner); delete FR-TOKEN from the PRD too (rejected — the feature is still wanted; deleting the requirement would lose the design intent).

---

## D-222 — The comprehensive manual lives in a new `docs/USER_MANUAL_FULL.md`; the compact manual points to it (Phase 8X)

- **Date:** 2026-11-11
- **Decision:** A new file `docs/USER_MANUAL_FULL.md` is the complete step-by-step guide: every workflow (manual entry, data file, multi-day, diagnostic trace, fitting unit, analytical validation, CLI), a control-by-control table for the Simulation panel, the results panel and the Input tab, a keyboard map, file locations, troubleshooting and a glossary. `docs/USER_MANUAL.md` stays as the compact reference and gains a top pointer to the full manual, a three-tab description, the moved fitting-unit location, a rewritten Token section and a Phase 8X changelog row.
- **Rationale:** The owner asked for "a manual file explaining all possible ways to use the simulator step by step and what each control controls." Rewriting the existing compact reference in place would either bloat it past its purpose or delete the quick-reference the owner already relies on. A separate full manual can be exhaustive without making the quick reference slow to scan, and each file has one canonical job.
- **Implementation details:** The full manual is organised by *workflow first* (A–G) and *control second* (per panel), so a reader can start from a goal or from a control. It deliberately does not document the preset save/load UI, which is specified in AGENTS §17.2 but not built in the GUI. Both files live in `docs/`, as the owner required on 2026-09-13.
- **Impact:** (+) One exhaustive guide plus one quick reference, each with a single purpose. (+) The full manual is the document to hand a new user or an evaluator. (−) Two files to keep in step when the UI changes; the compact file's changelog and the full file's version line are the drift markers.
- **Alternatives considered:** overwrite `USER_MANUAL.md` with the full text (rejected — loses the quick reference and makes the common case read a long document); put the full text in the PRD (rejected — a requirements document is not a user guide); generate the manual from the UI (rejected — over-engineering for the deadline and the prose needs judgement).

---

> **Retired decision IDs (2026-11-16, D-239).** These numbers were reserved by an
> earlier draft of the five-phase plan and were never written. The decisions they
> described now live in the 9P block. A gap with a pointer is honest; a reused or
> silently skipped number is not.
>
> - **D-226 — not used; see D-240.** (was: 9A's fitting-unit visibility; the
>   control no longer exists)
> - **D-227 — not used; see D-243.** (was: one topology previews ρ)
> - **D-228 — not used; see D-240 and D-242.** (was: the time-unit contract, split
>   into the converter and the μ conversion)
> - **D-230 — not used; see D-244.** (was: the Start gate derived from visible
>   invalid fields)
> - **D-234 — not used; see D-240.** (was: one unit axis)

## D-239 — Phase 9P runs first although its decision IDs are last; IDs follow authorship order (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** Phase 9P is the **first** of the five planned phases to be implemented, but it takes decision IDs **D-239 … D-245**, after the four phases that run later (D-223 … D-238). Execution order is 9P → 8Y → 8Z → 9A → 9C; decision IDs are assigned in the order the decisions were **authored**.
- **Rationale:** The five phases were planned on different days and the plan file records them in execution order, but the decision numbers had already been written into the later phases' sections, the ownership register and the TODO rows. Renumbering the later phases would invalidate every cross-reference in `docs/DECISIONS.md`, the plan and the requirement matrix, and the only benefit would be a cosmetic ordering. Taking the next free block keeps every existing citation valid. The mismatch between "runs first" and "numbered last" is visible and explained here so it cannot be mistaken for a mistake.
- **Implementation details:** The 9P block is D-239 … D-245. The five numbers the earlier draft reserved for work that 9P now owns — D-226, D-227, D-228, D-230, D-234 — are recorded as the retirement note above and are never reused.
- **Impact:** (+) No cross-reference churn; the log reads in the order the phases actually run because this entry opens the block. (+) A reader who wonders why 9P's numbers are high finds the answer at the top of the block. (−) The numbering is not self-explanatory without reading this entry; that is the cost of not rewriting history.
- **Alternatives considered:** renumber the later phases to start at D-223 and give 9P D-223…D-229 (rejected — invalidates every existing citation for cosmetic gain); number 9P D-223… and leave the later phases as authored with a gap (rejected — two interleaved blocks with no rule); write nothing and let the ordering look accidental (rejected — the viva will ask).

## D-240 — One unit axis: five members, two converters, one selector (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** `TimeUnit` becomes the **only** unit state in the app and gains `Days` and `Sessions` alongside `Minutes`, `Seconds` and `Hours`. Both converters — `ToPerMinute` (typed value → engine minutes) and `ToMinutes` (a duration in minutes → the display unit) — handle all five members, and are asserted to be mutual inverses for every member. The App-side mapping is read from `TimeUnits`, a thin helper over the Data layer's `FittingTimeUnits.MinutesPerUnit`, so the two enums cannot drift. The second selector (*Distribution fitting unit*) and its plumbing are **deleted**; `InputTabViewModel.SelectedFittingUnit` becomes a derived getter over the one `TimeUnit`.
- **Rationale:** Two selectors for one concept could disagree, and the fitting-unit one changed nothing about the run — a control that looked authoritative and was not. Deleting it closes seam S4 (9A would otherwise have built a visibility rule, four tests and a decision for a control 9C deletes) and makes the surviving selector meaningful with or without a file, because it now governs λ and every μ entry. The mutual-inverse rule is what would have caught seam S1: the old `ToPerMinute` ended in `throw new ArgumentOutOfRangeException`, so adding `Days`/`Sessions` to the enum alone would have produced a **crash from a property getter** the first time a user picked one — not a wrong number.
- **Implementation details:** `src/OpdSimulator.App/Models/TimeUnit.cs` gains `Days`/`Sessions` and the `TimeUnits` helper (`MinutesPerUnit`, `ToFitting`, `Label`, `RateUnit`), all delegating to `FittingTimeUnits`. `TimeUnitSelector.UnitLabels` is `Enum.GetNames<TimeUnit>()`, so a new member appears without editing a list. `ConfigPanelViewModel.ToPerMinute` is `value / TimeUnits.MinutesPerUnit(unit)` and `ToMinutes` is `value * TimeUnits.MinutesPerUnit(unit)`. The *Distribution fitting unit* `DropdownField` and its comment block are removed from `ConfigPanel.axaml`; `FittingUnitOptions`, `SelectedFittingUnitLabel`, `FittingUnitAccessor` and `FittingUnitSetter` are removed from the view model. `InputTabViewModel.SelectedFittingUnit` reads a `Func<TimeUnit>? TimeUnitAccessor`; `RefreshFittingUnit()` raises `FittingUnitChanged`, and `MainViewModel` wires the accessor to `Config.TimeUnit` and calls `RefreshFittingUnit()` when it changes. Fitted λ is described in **one** unit (`20/hour`). `FittingTimeUnit` still exists as the Data-layer type the fit reports are written in. What the selector governs is **λ, every typed μ (comma list and per-stage), and the service spread**: σ for Normal/Lognormal, the half-width for Uniform. Gamma's shape `k` is unitless and never converts; the **arrival spread stays in minutes** and is not part of this axis. Nothing is persisted (D-217 / FR-UI-21 still hold).
- **Impact:** (+) One state, one label, one conversion path; the preview and the run read the same unit by construction. (+) `Days`/`Sessions` are real on every input, not just the fit report. (+) A future sixth unit fails the inverse test instead of one converter silently throwing. (−) Five units make μ look strange in `Days`/`Sessions` (`0.0035/day`); that is consistent by construction and the default stays `Minutes`, so it is the user's choice. (−) `Days`/`Sessions` now mean the same thing in a λ field as in a fit caption, which is a real behavioural widening of the old three-member enum.
- **Alternatives considered:** keep both selectors and synchronise them (rejected — two owners of one value, and the exact disagreement this phase exists to remove); keep the fitting unit as display-only (rejected — a control that changes nothing is the defect); delete `FittingTimeUnit` too and move the mappings here (rejected — the Data layer still needs a unit type it does not share with the App, and `FittingTimeUnits` already owns the definitions); persist the unit (rejected — D-217 and FR-UI-21).

## D-241 — The authority doctrine: 9P converts and resolves, and every surface has one owner (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** The five phases divide authority by **verb**, and no phase takes another's verb: **9P converts and resolves**; **8Y owns the queue-length chart**; **8Z owns the waiting-time histogram and the one Core censoring change**; **9A labels and gates visibility**; **9C writes the data-derived value**. Where a phase's prose and this sentence disagree, the sentence is the contract and the prose is the bug. The ownership register below is binding on every phase's gate, which ends with `git diff --name-only main...HEAD` listing only that phase's files.
- **Rationale:** The four later phases were planned independently and each needed the same four things — a unit axis, a μ resolver, an extensible Start gate and a name for a fitted value. Leaving those in 9A and 9C made each the other's dependency, and the audit behind this plan found six concrete seams (a converter that would throw, an apply path that contradicted its own section, a sticky flag the label trusted, a visibility rule for a deleted control, a gate a later phase had to rewrite, and two checks that could not pass as written). Stating the split as verbs makes "who edits this" answerable without re-reading all five plans, and it is what lets the later phases be merged in any order after 9P.
- **Implementation details:** Register — 9P owns `Models/TimeUnit.cs`, both converters, the unit selector, `InputTabViewModel.SelectedFittingUnit`/`FittingUnitChanged`, `ResolveMu`, `MuProvenance`, `IsMuVisible`, the read-only effective-μ summary line, `RecomputeBlockingState`, `GatedFields`, `AllFieldErrors`, `IsAutoFitting`, `RecomputeRho`, `TryBuildPreviewTopology`, the routing indices on `SimulationParameters`, `StageRow.ApplyFittedShape` and `ApplyFittedSpec`, and the **one** unit section in `docs/USER_MANUAL.md`. 9A owns the field captions (`MuLabel`/`MuUnit`/`SpreadLabel`/`SpreadUnit`) and visibility; 9C owns the family, the spread, the fitted p_exit/p_bypass values and provenance writes on load. `Controls/StageRowControl.axaml` is the one deliberate split: 9A changes structure, 9C adds two disclosure lines, and both list it. Screenshots are owned per phase and never overwritten (D-166).
- **Impact:** (+) Each phase's gate can reject an out-of-scope edit by filename alone. (+) A later phase can add a gate reason or a caption without editing the converter or the resolver. (+) The viva answer to "why is this here?" is a verb, not a preference. (−) The split is only as good as the register; a surface not listed has no owner, and the next phase will name it in its own gate.
- **Alternatives considered:** one phase owns the whole foundation and the UI (rejected — the four plans were already written and the owner wants them reviewed separately); let the diff decide ownership (rejected — that is how two plans ended up editing the same chain); a shared "foundation" library project (rejected — the types are UI-facing view-model state, not a reusable package, and a new project would be over-engineering for the deadline).

## D-242 — One μ resolver, and `MuProvenance` replaces the sticky fitted flag (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** Every consumer of a stage's service rate goes through **one** private resolver, `(double? PerMinute, MuProvenance Source) ResolveMu(StageRow row, int index)`. `EffectiveMu`, `BuildParameters`, `BuildStageSpecs` and `TryBuildPreviewTopology` call it; nothing else walks the precedence chain. `MuProvenance` (`Default`, `Fitted`, `UserSet`) replaces `IsMuFittedLocally`, which was set once and never cleared. Precedence in fit mode is **`UserSet` μ → fitted μ → comma-list μ → blank**; in manual mode the per-stage field is the only source. Typed sources convert with `ToPerMinute(..., TimeUnit)` **inside** the resolver; the fitted rate is already per-minute and is not converted. The μ field is visible whenever it is enabled, in both modes, and its placeholder is the fitted value in the current parameter shape.
- **Rationale:** The chain was walked twice (once for the label, once for the run) and a typed μ was dead last, so a file-covered stage could not be overridden at all. The owner ruled on 2026-11-15 that **fitted wins by default**, but that a manual edit must still reach the run "for testing of the simulator purposes". The sticky flag is seam S3: after 9C's override the row would read "(fitted)" while the run used the typed number — a label describing a different value from the one that runs. Provenance, not non-emptiness, is what distinguishes "the fit filled this" from "the user deliberately typed this", and it is the only signal that survives a file reload.
- **Provenance rule (flagged to the owner as the one interpretive choice):** a value typed **before any fit exists** is `Default`, because the user was entering a number into an empty field, not overriding a fit they could see. `UserSet` is set only while `FittedRateFor(row.StageName)` is `> 0`, i.e. an edit made **against a visible fitted value**. On a new file load, `Fitted` returns to `Default` and `UserSet` is kept. If the owner wants "any typed value wins, whether or not a fit existed at the time", that is one condition to change in `StageRow.OnMuValueChanged`.
- **Implementation details:** `src/OpdSimulator.App/Models/MuProvenance.cs` is new. `StageRow.MuValue`'s setter sets `UserSet` for a non-blank value and `Default` for blank; `ApplyFittedSpec` writes `Fitted` **after** its own assignment so a fill is never mistaken for a typed value. `BuildServiceRateLabel` reads `ResolveMu`'s `Source`, not a flag. `IsMuVisible` is `true` whenever the field is enabled; `MuPlaceholder` shows the fitted value as `0.25` rate-wise or `4.00` mean-wise, so blank visibly means "use the data". The retired `IsManualMuEditable` property (orphaned when `row.IsMuVisible` became unconditionally true) and its assertion in `Phase7CTests` are removed.
- **Impact:** (+) The label, the ρ preview and the run read one number from one place. (+) Editing a μ on a covered stage now reaches `ManualServiceRates` — the owner's stated need. (+) A reload cannot strand a stale "(fitted)" label. (−) An override survives the default precedence, so a user who edits a stage and later reloads the same file keeps the typed value; the label says so, but the fit no longer silently wins. That is the owner's ruling, not an accident.
- **Alternatives considered:** typed μ always wins (rejected by the owner — the fit is the default and the override is for testing); fitted μ always wins and overrides are ignored (rejected — then the owner cannot test a changed μ at all); keep `IsMuFittedLocally` and clear it on edit (rejected — a second boolean to keep in step with the value, and it still cannot tell "typed before fit" from "typed after"); clear a typed μ on load (rejected — destroys the user's work).

## D-243 — The ρ preview and the run share one topology; the routing indices become named helpers (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** The per-stage ρ shown beside the configuration is computed from the **same** `NetworkTopology` the run builds, not from `λ / (c·μ)` per stage. `TryBuildPreviewTopology` reuses `ResolveMu` and `BuildSpec` and is the only preview path; `RecomputeRho` formats `NetworkTopology.RhoFor(i)` and renders `—` for a half-typed form, never `0.00`. The routing indices are named helpers on `SimulationParameters` — `ExitStageIndexFor`, `BypassStageIndexFor`, `BypassDestinationIndexFor` — and `SimulationCoordinator` calls them instead of its three inline `Count - 2` / `Count - 1` expressions (no behavioural change). The preview's p_exit and p_bypass resolvers mirror `TryBuildRunParameters` exactly, falling back to the binding's fitted value and then to the run's default.
- **Rationale:** Two formulas produced two numbers for one quantity: the preview ignored exits and bypasses while the run propagated mass, so a stage could read 2.50 in the summary and 1.50 in the results with no indication which was wrong. Seam S5 is the same defect in the plan's own terms: `TryBuildPreviewTopology` had to switch to the new resolver or the preview re-diverged. Naming the routing indices gives the preview, the coordinator and the tests one definition of "where the exit happens", so a topology change cannot fix the run and leave the preview stale. The deviation from the plan's **property** form to **static + instance** helpers is recorded below.
- **Deviation from the plan (must be reported):** §5.3 describes `ExitStageIndex` etc. as properties, but the preview knows only `stageCount` and a probability, and the probability it has is frequently the fitted one (not yet on a `SimulationParameters`). The plan's property form would have forced the preview to construct a throwaway `SimulationParameters` or to duplicate the formula — the second home the plan exists to prevent. The static helpers take `(stageCount, probability)`; the instance overloads delegate through `StageNames.Count`, so the coordinator's call site reads as the plan intended. `SimulationCoordinator` calls the three helpers; that six-line substitution is explicitly mandated by §5.3 and is the only coordinator edit in 9P.
- **Implementation details:** `SimulationParameters.cs` gains the static and instance helpers, with the index definitions derived from the stage count and the probability only. `TryBuildPreviewTopology` calls `ResolveMu`, `BuildSpec(row, mu, TimeUnit, reportErrors: false)`, catches `ArgumentException` and logs at `Debug` (a preview may be built from a half-typed form and must not throw), mirrors the daily-cap rate/cap-stage index, and passes `arrivalDistribution: null`. `RecomputeRho` subscribes to `PExit.ValueChanged` and `PBypass.ValueChanged` as well as λ and the comma list — **without those two subscriptions the summary ignored routing edits entirely**, a real user-facing bug found by the parity tests and fixed here. The parity tests (`RhoSummary_WithExit_MatchesTopologyRhoForEveryStage`, `..._WithBypass_...`) assert the number, not the string format; both were proven non-vacuous against pre-change code (see PROGRESS).
- **Impact:** (+) One ρ per stage, and it is the run's. (+) A routing edit updates the preview immediately. (+) The index definitions are testable without running the engine. (−) The preview now depends on more of the build path, so a future required parameter must be supplied to it too; `reportErrors: false` and the `Debug` log keep a half-typed form harmless.
- **Alternatives considered:** keep the simple formula and label it "indicative" (rejected — a wrong number with a disclaimer is still a wrong number, and the owner's complaint is exactly that the run is disconnected from the data); compute ρ from a finished run only (rejected — the preview must work before Start is pressed); duplicate the routing arithmetic in the preview (rejected — that is the second home); make the plan's properties work by constructing a temporary `SimulationParameters` (rejected — allocates and can disagree with the topology's own indices).

## D-244 — The Start gate is derived from visible, in-use fields, never blocks on a hidden error, and its banner is never empty (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** `RecomputeBlockingState` derives the gate from `GatedFields()` — the fields that are **currently visible and in use** (section on, run mode relevant, stage count allows) — instead of a hand-written error chain that also inspected hidden fields. A hidden field's stale error never disables Start. `AllFieldErrors()` gains `PBypass`, so an invalid bypass probability blocks and names itself. The blocked banner is **never empty** when Start is disabled: after the named reasons, a fallback names the section **and** the specific red fields (`"{sections} still has a field marked in red ({fields}) — fix it to enable Start"`). `IsAutoFitting` is added as a hook, stays `false` in 9P, and the gate treats a true value as one more reason ("Fitting the uploaded data…"); `OnIsAutoFittingChanged` re-evaluates the gate.
- **Rationale:** A checklist says "the user always knows why something is disabled" (AGENTS §16.1) and "every disabled control has a tooltip explaining why" (§16.4). The existing gate could disable Start because of a field the user could not see or fix — nothing on screen explains it, and the banner could be empty, which is the worst of both. Building the gate from the set of fields actually in play makes visibility the single input to relevance, so 9C can add a fit-in-flight reason by setting a flag rather than rewriting the chain, and 9A can change what is visible without editing the gate. The section-plus-field fallback exists because "fix the configuration" is not actionable; naming the field is.
- **Implementation details:** `GatedFields()` returns `(Section, FieldName, Field)` and is the only source of gated fields; `sectionsWithErrors` is derived from it. `RecomputeBlockingState` checks `sectionsWithErrors`, then `CollectManualModeGaps`/`CollectFitModeGaps` (only when there are no field errors, so a blank μ is not reported twice), then `IsAutoFitting`. `PBypass` is added to the error-collection path. `GatedFields` is consulted by `AllFieldErrors` too, so the two cannot use different field sets. The keyboard walkthrough in `Phase9PUnitAxisTests` covers the moved selector, not the gate; the gate repros are the five resolution tests.
- **Impact:** (+) A hidden or optional-off field can no longer trap Start. (+) Every disabled Start has a non-empty, specific reason. (+) 9C adds one reason without touching the chain. (−) The gate now depends on visibility flags being correct, so 9A's changes can close or open the gate; that is the contract, and the field-level fallback makes the cause visible rather than silent.
- **Alternatives considered:** keep the hand-written chain and delete the hidden-field checks one by one (rejected — the next hidden field re-introduces the bug and the chain stays the place 9C must edit); let a hidden error block but show it in the banner (rejected — the user cannot reach the field to fix it); omit the section/field fallback and rely on tooltips (rejected — a disabled button's tooltip is easy to miss and does not name the field); make `IsAutoFitting` block immediately in 9P (rejected — no fit runs yet, so the hook is inert by design).

## D-245 — The service fit never writes μ; only the explicit G/G/c path may fill a blank μ, and it is mode-aware (Phase 9P)

- **Date:** 2026-11-16
- **Decision:** `StageRow.ApplyFittedSpec` is split. `ApplyFittedShape(spec)` sets the **family and spread only** and never touches `MuValue`; `ApplyFittedSpec(spec)` keeps its μ fill for the **explicit G/G/c** path, becomes **mode-aware** (writes `spec.Mean` when mean-wise, `1.0 / spec.Mean` when rate-wise) and sets provenance `Fitted`. No load path calls `ApplyFittedSpec`; the load path calls `ApplyFittedShape` in both the service and the arrival direction.
- **Rationale:** 9C must put a fitted family and spread on the row for every load, but it must **not** create a second μ authority: μ already resolves through `ResolveMu` from the fitted rate (D-242). The write `ApplyFittedSpec` would perform is always `1.0 / spec.Mean`, which is a **rate**; in mean-wise mode the field holds a duration, so that write would put a rate into a duration field and make the row's `ServiceRate` and `Mean` disagree (seam S2). Splitting the method lets the load path take only the shape while the explicit path keeps the fill the user asked for, and the mode-aware write is what makes the explicit path correct in both parameter modes.
- **Implementation details:** `ApplyFittedShape` assigns `ServiceFamily`, `ServiceStdDev`, `ServiceSpread` and (for Gamma) `ServiceShape` — the same spread fields `BuildSpec` reads — and does not call `ApplyFittedSpec`. `ApplyFittedSpec` calls `ApplyFittedShape`, then fills `MuValue` only if it is blank, using the current `ParameterMode`, and sets `MuProvenance.Fitted`. The explicit `HandleAutoFitRequested` path is the only caller. 9C's gate greps for `ApplyFittedSpec` outside that path; 9P's gate confirms it appears only there and in tests.
- **Impact:** (+) One μ authority; the load path cannot overwrite a typed or fitted value. (+) Mean-wise mode gets the mean, not its inverse. (+) 9C can apply a fit on load without touching the resolver or the gate. (−) Two methods with a subtle contract; the XML docs and the grep gate are what keep a future caller from reaching for the wrong one.
- **Alternatives considered:** one method with a `writeMu` flag (rejected — a boolean parameter at every call site is easier to get wrong than a second name, and the two behaviours have different owners); make `ApplyFittedSpec` never write μ (rejected — the explicit G/G/c action needs to fill a blank field, or the user applies a fit and sees no μ); write μ in the load path only when blank (rejected — it still creates the second authority and still gets mean-wise wrong); compute μ from the spec at run time instead of writing it (rejected — that is a different, larger change to `ResolveMu`'s precedence and would erase the fitted-vs-typed distinction).

## D-246 — The Theory tab reuses Core's closed forms and labels G/G/1 honestly (Phase 9Q)

- **Date:** 2026-11-18
- **Decision:** Add a fourth shell tab, **Theory**, between Input and Help (`TabIndex=2`, Help moves to 3), with requirement ID **FR-UI-44**. The tab supports exactly three **single-server** models — M/M/1, M/G/1 and G/G/1 — in answer-key mode with worked substitutions and an expandable formula sheet. It accepts rate-wise or mean-wise input and one shared time unit, and service/arrival variability may be entered as CV, variance or second moment. All arithmetic goes through `OpdSimulator.Core.Analytics.AnalyticalModels.TryCompute`; the App adds no formula. G/G/1 is labelled an Allen–Cunneen / Kingman two-moment approximation, exact when `Ca² = 1`, never simply "exact for c = 1".
- **Rationale:** The user's textbook questions are single-server and the Core already implements Erlang-C, Pollaczek–Khinchine and Kingman behind one `TryCompute`, so a second formula implementation would create two answers to defend in the viva. Showing the substitution as well as the result makes the tab an answer key rather than a calculator. The existing "Kingman is exact for c = 1" wording conflicts with the two-moment literature: Kingman is a heavy-traffic approximation for general GI/G/1 and only recovers the exact M/G/1 result when arrivals are Poisson. The UI wording and the Core/CLI wording must agree.
- **Implementation details:** New App `TheoryTabViewModel`, `TheoryWorkedSolutionBuilder`, `TheoryTab.axaml(.cs)` and `MainViewModel.TheoryTab`; unit conversion delegates to `FittingTimeUnits.MinutesPerUnit`, the Data layer's existing single minute mapping, through a private helper in the Theory view model (see amendment). Variability is converted to `Cs²`/`Ca²` before building `AnalyticalModelInputs(..., servers: 1, ...)`. `P(wait)` is shown for M/M/1 and M/G/1 (PASTA) but omitted for G/G/1; `P₀ = 1 − ρ` is the single server's idle fraction. Core XML comments/`FormulaName` and the CLI note are corrected to "two-moment approximation; exact when Ca² = 1" with no arithmetic change.
- **Amendment 2026-11-18 (owner ruling — 9Q must not depend on uncommitted 9P):** the first draft called `TimeUnits.MinutesPerUnit`, a helper introduced by Phase 9P, so a 9Q-only tree failed with four `CS0103` errors. The owner chose **self-containment**: `TheoryTabViewModel` now has a private `MinutesPerUnit(TimeUnit)` that converts the enum **by name** (three members before 9P, five after) and calls `FittingTimeUnits.MinutesPerUnit`, which exists at HEAD and already owns all five minute constants. No minute constant is duplicated, no 9P file is staged, and the Theory tab builds and passes on a clean HEAD tree (**988 green**: Core 183 / Data 139 / Cli 45 / App 621). Alternatives put to the owner: stage the minimal 9P `TimeUnit.cs` (rejected — would collide with 9P's own later commit), commit all of 9P first (rejected — 9P stays owner-reviewable), stop and leave everything uncommitted (rejected).
- **Impact (+):** One arithmetic authority; textbook answers include derivations; the approximation's limit is visible on screen and in the CLI. **Impact (−):** A fourth tab changes every shell test that hardcodes `Simulation | Input | Help`; variability has three entry forms, so the conversion tests must pin all three.
- **Alternatives considered:** reimplement formulas in App so the tab is independent (rejected — two answers); put Theory after Help (rejected — Help belongs last); call Kingman exact for c = 1 (rejected — contradicts the approximation notice and the sources); re-use the Phase 9P `ConfigPanelViewModel` (rejected — that panel is an N-stage run configurator, not a textbook answer key).

---

## D-247 — Theory-tab answer key: explicit spread control, honest "min/h" label, and one formula per line (Phase 9Q review, 2026-11-18)
- **Date:** 2026-11-18
- **Decision:** Apply the owner's five review notes to FR-UI-44. (1) Delete the standalone "P(wait) = ρ by PASTA" caption under the worked table; keep the P(wait) row and the G/G/1 omission note. (2) Put every formula in the expandable sheet on its own line, and every step of a worked substitution on its own line. (3) Let the user control σ and the other spread variables directly: add "Standard deviation (σ)" and "Squared CV (C²)" to the five spread entry forms, and show a hint when Cs² = 1 explaining that M/G/1 coincides with M/M/1. (4) Relabel `60·Lq` as "Aggregate customer wait per hour" and explain that it is the total across all customers, not one customer's Wq. (5) Add a dedicated Name column carrying each metric's full name next to its abbreviation.
- **Rationale:** The identical M/G/1 and M/M/1 answers were *correct* — the default service CV is 1 (exponential), and Pollaczek–Khinchine reduces exactly to Erlang-C at Cs² = 1. The defect was that the tab gave no on-screen reason, so correct maths read as a bug. The 62.5 min/h figure was `60 × Lq`: aggregate customer-minutes of waiting per hour, which can exceed 60 when more than one customer waits on average; the old "Wait min/h" label made it look impossible. Showing the arithmetic step-by-step and naming each metric makes the answer key defensible in a viva.
- **Implementation details:** `TheoryWorkedRow` gains a `Name` field; the worked grid gains a Name column. `VariabilityMode` gains `StandardDeviation` (σ² = (σ/mean)²) and `SquaredCv` (C² = cv²), with matching conversions in `TryParseVariability` and `VariabilityText`. `SpreadHint` is computed from the resolved CV² and notified on recompute. No Core formula, test vector or engine behaviour changes.
- **Impact (+):** The user can enter the parameter the textbook states; the three models' equality is explained rather than hidden; the min/h row is unambiguous; substitutions can be read line by line. **Impact (−):** Two more entry forms to test; the worked table is wider, so the substitution column wraps more at the declared 1200×760.
- **Alternatives considered:** Change the default service CV to 0.5 (rejected — hides the real relationship and changes the verified answer); replace `60·Lq` with `60ρ` busy minutes (rejected by owner — aggregate wait is the requested metric); put the full name under the symbol instead of a column (rejected by owner — separate column requested); leave the PASTA caption because it is mathematically true (rejected — it duplicates the table row).

## D-248 — Pin patched versions of three vulnerable transitive packages (Phase 9Q.2, owner ruling 2026-11-18)

- **Date:** 2026-11-18
- **Decision:** Add minimal, explicit package references for `Tmds.DBus.Protocol 0.21.3`, `System.Net.Http 4.3.4` and `System.Text.RegularExpressions 4.3.1`: one in `OpdSimulator.App.csproj` for the D-Bus patch, and two in each of the four test projects for the legacy `NETStandard.Library 1.6.1` patches. The existing Avalonia 11.3.3 and xunit 2.4.2 versions stay unchanged.
- **Rationale:** The supply-chain audit found all 133 resolved packages hash-match the NuGet catalogue and carry signature metadata, so there is no evidence of package substitution. Three High-severity advisories remain: `Tmds.DBus.Protocol 0.21.2` (CVE-2026-39959, fixed in the 0.21.3 backport) arrives through `Avalonia.FreeDesktop 11.3.3`; `System.Net.Http 4.3.0` (CVE-2018-8292) and `System.Text.RegularExpressions 4.3.0` (CVE-2019-0820) arrive through `xunit.assert 2.4.2 → NETStandard.Library 1.6.1`. Upgrading the parents would be a larger compatibility change; a direct reference to a version the existing parent range already permits is the smallest change that makes the vulnerability gate honest.
- **Implementation details:** `Tmds.DBus.Protocol 0.21.3` is added to the App project because `Avalonia.FreeDesktop` declares `[0.21.2, )`, so NuGet may legally resolve the patch without an Avalonia change. The two legacy framework patches are added to Core.Tests, Data.Tests, Cli.Tests and App.Tests because each resolves the old packages independently. `dotnet list <absolute-solution-path> package --vulnerable --include-transitive` is the verification command; it must report no advisories before the task is complete. `docs/DEV_LAUNCH.md` is updated in the same change because AGENTS.md §10.2 requires it whenever a NuGet package is added.
- **Impact (+):** The vulnerability scan becomes clean without changing the UI framework or test runner; the patched versions remain within the parents' declared ranges. **Impact (−):** Three direct package references expand the audited surface and must be kept when Avalonia/xunit are eventually upgraded; the pins are temporary compensating controls, not a permanent dependency strategy.
- **Alternatives considered:** upgrade Avalonia and xunit to current majors (rejected by owner — larger regression risk); accept and document the advisories only (rejected by owner — patches exist); add a central transitive-pinning file (rejected — more infrastructure than four small projects need).

## D-249 — Theory comments are removed in full; false UI claims and blur validation are corrected first (Phase 9Q.2, owner ruling 2026-11-18)

- **Date:** 2026-11-18
- **Decision:** Remove **all** comments from the Phase 9Q Theory source and test files — XML documentation, inline `//` comments and XAML `<!-- -->` comments — exactly as the owner requested. This explicitly overrides AGENTS.md §3's XML-doc rule for these files only; the override is recorded here so the exception is visible rather than silent. Before removal, correct two false claims found in the audit: the user-facing Variability help, placeholder and tooltip still said "three" after D-247 added five entry forms; and the Theory view model's claim that numeric fields validate on blur was contradicted by `On*InputChanged` handlers that set inline errors on every value change.
- **Rationale:** A comment that describes behaviour the code does not have is worse than no comment: it becomes a green lie and an alibi during review. Removing all Theory comments also removes the place such claims can accumulate. The false UI text is not a comment and must be fixed. Validation is a behavioural requirement (FR-UI-17 and AGENTS.md §16.9), so the code is corrected rather than the comment merely deleted.
- **Implementation details:** Numeric input changes update parsed state and recompute the answer but no longer set `HasError`/`ErrorMessage`; the existing `ValidateField(key)` call from `TheoryTab.FieldLostFocus` owns inline error presentation. Public `ValidateField` remains the explicit validation entry point used by tests and headless callers. All `///`, `//` and `<!-- -->` blocks are deleted from `TheoryWorkedSolutionBuilder.cs`, `TheoryTabViewModel.cs`, `TheoryTab.axaml`, `TheoryTab.axaml.cs`, `Phase9QTheoryTests.cs` and `Phase9QScreenshots.cs`. No Core formula or engine behaviour changes.
- **Impact (+):** No stale or self-congratulatory narration remains in the Theory code; the UI names all five spread forms; inline errors appear at blur as the UI contract requires. **Impact (−):** The Theory public APIs lose IntelliSense documentation despite the general project rule; the exception is scoped to these files and recorded here. Programmatic property setters no longer surface inline errors until `ValidateField` is called, so existing VM tests that assert errors must call that entry point explicitly.
- **Alternatives considered:** remove only `//` and XAML comments and keep XML docs (rejected by owner); rewrite the misleading comments without changing behavior (rejected — the UI text and validation contract would still be false); leave validation on keystroke because tests rely on it (rejected — contradicts FR-UI-17 and the control's own documented contract).

## D-250 — Mean-wise Theory mode keeps Core's rate formulas and shows the inversion step (Phase 9Q.3, owner ruling 2026-11-18)

- **Date:** 2026-11-18
- **Decision:** The owner asked why the Theory UI does not switch formula by calculation mode. Ruling: there is **one** canonical formula set, from `AnalyticalModels.TryCompute` (D-246). Mean-wise mode is an input *convention*, not a different queueing model: the view model still inverts the typed mean into a per-minute rate and Core still computes from rates. What changes is presentation only — (a) each mean-wise worked substitution that uses λ or μ shows the reciprocal of the typed mean in place of the rate, followed by a line evaluating that reciprocal, e.g. `ρ = (1 / 2) / (1 / 1.25) = 0.5 / 0.8 = 0.625`; (b) the λ/μ fields become "Mean inter-arrival time 1/λ" and "Mean service time 1/μ", with mode-aware watermarks and unit `time`; (c) the formula sheet stays in canonical rate notation in both modes. Rate-wise substitutions, labels and output are byte-for-byte unchanged.
- **Rationale:** Displaying a second set of closed forms in `a = 1/λ`, `s = 1/μ` would duplicate D-246's arithmetic authority in the App and need equivalence tests to stop the sheets drifting; mathematically it cannot change the answer, because ρ = λ/μ and ρ = s/a are the same number. The real defect was that switching mode rewrote the left-hand numbers (`0.5 → 2`) while the right-hand substitutions still printed `0.5 / 0.8`, so a reader could not trace the worked answer back to what they typed — and the field labels still said "rate" with unit `/ time`. Showing the inversion makes the conversion visible without a second formula set, which is the smallest change that makes the answer key defensible in a viva.
- **Implementation details:** `TheoryWorkedSolutionBuilder.TryBuild` takes the mode and the two displayed means as trailing optional parameters, so all existing call sites keep working and rate-wise remains the default. The display means come from `TheoryTabViewModel` (`1 / (rate × minute factor)`), i.e. exactly the numbers `RewriteInputs()` writes into the input boxes, so unit changes are reflected in the inversion. `TheoryTabViewModel` adds mode-aware label/watermark/unit properties, notifies them on mode change, uses the visible label in validation errors, and passes the mode plus display means into the builder. No Core file, engine behaviour or formula string changes. D-249's comment-free rule continues to apply to the six Theory files.
- **Impact (+):** A mean-wise reader can reproduce every number on the right from the fields on the left; field wording and units match the convention in use; one formula set remains. **Impact (−):** Mean-wise substitution columns gain one evaluation line, making some cells taller at the declared 1200×760; the two re-rendered 9Q frames must be rechecked.
- **Alternatives considered:** full second mean-wise formula sheet (rejected — duplicates formula text and creates two things to defend); leave the display as-is (rejected — the owner's review identified the mismatch); invert the numbers only and change no labels (rejected — still says "rate" with unit `/ time` while showing a duration); duplicate Core's arithmetic in mean-wise form in the App (rejected — would break D-246's single arithmetic authority and the mode-parity test).

## D-251 — Land Phase 9P on its own branch off main; implement 8Y next and stop (owner ruling 2026-11-18)

- **Date:** 2026-11-18
- **Decision:** The owner resolved the drift between `TODO.md`'s claim that Phase 9P was "implemented and gate-verified on its own branch" and the reality that its 23 paths were uncommitted on `feat/theory-tab`: move the 9P work to a clean `feat/foundation-unit-and-authority` branch based on `main` (49c98cc), keep the already-pushed 9Q.3 commits isolated on `feat/theory-tab`, run the gates there, push the 9P branch, and reconcile the persistent docs to the real branch state. After 9P is landed, implement Phase 8Y (queue-length chart) only, gate it, push it, and stop for owner review before starting 8Z.
- **Rationale:** The phase-gate doctrine (D-241) requires `git diff --name-only main...HEAD` to list only one phase's files; committing 9P on top of 9Q.3 would put two phases in that diff and leave the TODO claim false. A branch based on `main` also lets the owner review the Theory work and the foundation work independently. Stopping after 8Y preserves the per-phase review protocol in `AGENTS.md` §11.5.
- **Implementation details:** carry the 9P code, tests and docs from the working tree onto the main-based branch; bring the 9P planning decisions D-239…D-245 and the one-unit manual wording with them, since those were recorded in 9Q commits rather than a 9P commit; re-run the dead-state Release and Debug gates on that branch; reconcile TODO/PRD/REQUIREMENTS to say "pushed, awaiting owner review". No 9Q file may be staged on the 9P branch.
- **Impact (+):** The branch graph matches the documented phase order, each phase has a reviewable diff, and the living documents stop asserting a branch that did not exist. **Impact (−):** the 9P docs must be reconstructed from two sources (working tree plus 9Q commits), so the landing takes longer than a single commit and needs a careful diff review.
- **Alternatives considered:** commit 9P on `feat/theory-tab` (rejected — mixes phases in one gate); discard and reimplement 9P from scratch (rejected — loses verified code/tests for no correctness gain); work straight through all four later phases (rejected by owner — review after 8Y).

## D-252 — Defer Phase 8Y; the mid-session AGENTS.md §19.6 edit is stale (owner ruling 2026-11-18)

- **Date:** 2026-11-18
- **Decision:** With 9P landed and pushed, the owner ruled (a) that the `AGENTS.md` §19.6 edit reverting the shell wording to "Simulation | Input | Token Generator | Help" is a **stale descriptive edit**, not a requirement — the app keeps the 8X/9Q shell "Simulation | Input | Theory | Help" and `AGENTS.md` is left as the owner wrote it; and (b) that **Phase 8Y is cancelled for now** — no branch, no code, no screenshot work.
- **Rationale:** No 8Y brief, acceptance criteria, requirement ID or authorship of D-223…D-228 exists in any file or branch; D-241 assigns only the verb "8Y owns the queue-length chart". Choosing a concrete chart change from that alone would be a silent assumption, which `AGENTS.md` §2 forbids. The owner chose deferral over both "paste the brief" and "propose a plan first".
- **Implementation details:** `TODO.md` gains a `[-] CANCELLED` row naming the missing brief as the reason; the 9P section's "8Y is next" line is corrected. No AGENTS.md, source, test or screenshot file is touched by this ruling. The 9P branch stays as the final delivered work of this session.
- **Impact (+):** No invented scope enters the repo; the 9P branch is a clean, reviewable endpoint. **Impact (−):** the queue-length chart work waits for a written brief; the stale `AGENTS.md` prose remains a known drift (recorded here rather than silently edited).
- **Alternatives considered:** implement 8Y from D-241 alone (rejected — would require inventing acceptance criteria); fix `AGENTS.md` to the real shell (owner declined — stale prose, not a requirement); reinstate the Token Generator tab (rejected — reverses D-221 and 9Q).


## D-253 — Phase 8Y is reopened: the brief is `planning.md`, not a missing file (owner ruling 2026-11-18)

- **Date:** 2026-11-18
- **Decision:** The owner directed me to find the planning file in the project folder and follow all phases in sequence from it. That file is the untracked `planning.md` at the repository root (164 KB): it contains complete briefs for 9P, 8Y (§504–825), 8Z (§827–1290), 9A (§1292–2310) and 9C (§2314–end), plus the D-223…D-245 ID register and the ownership doctrine. D-252's premise — "no 8Y brief exists" — was a search failure, not a fact. 8Y is reopened on `feat/queue-chart-operating-time` off `main`, per the plan's 8Y header.
- **Rationale:** Earlier searches used wrong filenames (`PLAN.md`, `docs/plan.md`) and never looked at the root file `planning.md`; the brief was present and untouched since 2026-11-15. The owner's ruling implements the authored acceptance criteria rather than inventing scope. The plan's sequence is 9P → 8Y → 8Z → 9A → 9C, one branch and one gate each.
- **Implementation details:** `TODO.md` gains an 8Y `[~]` row citing the plan section; 8Y owns `QueueLengthChartService`, `ChartControlBuilder.BuildQueueChart` and the queue slice of `ResultsPanelViewModel` only. No Core, control-panel, unit or fit-histogram file is touched. The old `phase-8t3-queue-session-selected.png` screenshot test is deleted before the gate (D-166). D-223, the §6 docs pass and the §7 gate are in the same commit.
- **Impact (+):** The four phases have their authored criteria; no scope is invented and each branch boundary stays checkable. **Impact (−):** D-252's cancellation is superseded, and `planning.md` remains an untracked owner file that this branch does not commit.
- **Alternatives considered:** wait for a pasted brief (rejected — the brief was already in the repo); implement all four phases in one branch (rejected — breaks D-241's one-phase gate); branch 8Y off the unmerged 9P branch (rejected — the boundary diff would contain two phases).

## D-223 — Queue chart: compress All sessions to operating time and show the selected session's drain tail (Phase 8Y)

- **Date:** 2026-11-18
- **Decision:** `QueueLengthChartService.Build` no longer plots the absolute simulation clock for `All sessions`: closed nights and closed days are removed by projecting every sample into a per-session slot with a 3-unit display gutter, and day boundaries get their own labels. A single selected session keeps samples past the 165-minute arrival close, with a dashed `arrivals close` marker at 165. Every open session keeps a slot even when its queue never rose above zero (owner-confirmed 2026-11-14). Plain-horizon runs are unchanged. D-203's absolute-clock clause is superseded on this one point.
- **Rationale:** The owner reported two defects: a multi-day graph whose useful shape is squeezed by long flat closures, and a selected session cut off at 165 while patients are still draining. `SimulationResult` already carries `Sessions`, `SessionLengthMinutes`, `DrainPerSession` and per-stage `DrainMinutesBySession`, so the fix is a chart coordinate change, not new data collection. Session attribution uses the same block rule as `CalendarGate.AdvanceTo`, so the chart and per-session tables agree; drain crossing midnight belongs to the next session and is documented rather than special-cased.
- **Implementation details:** pure `QueueAxisSegment` / `QueueTimeAxis` value objects own offsets, tick labels and tooltips; slot width is `max(L, last sample offset)` over all stages in that session; decimation runs per session with budget `max(2, MaxPoints / sessionCount)`; `NaN` seams plus `EnableNullSplitting` stop adjacent days being joined; `XAxisMaximum` and `TimeAxis.Maximum` have one source of truth. The builder sets axis limits/name/labeler, a per-series tooltip formatter and the dashed marker. The 8T3 screenshot test that asserts `MaxLimit == 165` is deleted before the gate, and two new frames are added (D-166).
- **Impact (+):** Closed time no longer dominates the axis, the drain is visible, and every stage stays aligned inside a session. **Impact (−):** the All-sessions x coordinate is display-only and must never be read as a minute count; a long drain widens one slot honestly and can distort the whole axis; the `RectangularSection` marker risks a blank legend entry, which the frame test must check.
- **Cross-reference:** D-203 created the session selector and the 0…165 pin; this decision supersedes **only** its absolute-clock clause for `All sessions` and its hard 165 ceiling for a selected session. The selector, closed-day exclusion and reset behaviour from D-203 are unchanged.
- **Amendment 2026-11-19 — D-166 violation during this phase:** the retired `Render_QueueSessionSelected_SavePhase8T3QueueSessionPng` frame test was executed once by a filtered `dotnet test` run *before* it was deleted, and it overwrote `logs/screenshots/phase-8t3-queue-session-selected.png` with the new 8Y rendering. The file is under gitignored `logs/`, so the old frame cannot be restored from git. This is a real, unrecoverable loss of the 8T.3 evidence picture; the correct order (delete the writer **before** any test run) was not followed. The writer is now deleted, the two new frames have distinct names, and B-012 records the incident. This is not a legal or academic issue — the work stays on a feature branch — but it is a gap in the viva evidence that must be stated honestly if asked.
- **Alternatives considered:** keep a wall-clock/operating-time toggle (rejected by owner); keep the absolute clock and only break the line at closures (rejected by owner); overlay all days on one axis (rejected — loses per-day identity); drop idle sessions (rejected — owner confirmed every open session keeps a slot).

## D-254 — Start Phase 8Z before 8Y is merged; branch from the 8Y tip, not `main` (owner ruling 2026-11-19)

- **Date:** 2026-11-19
- **Decision:** The owner said "Continue with 8Z for now, I will review and merge later." `planning.md` §8Z says the branch is `feat/wait-histogram-bins` off `main` *after 8Y is merged or rebased on it*. Since 8Y is not yet merged, this phase branches from `feat/queue-chart-operating-time` at `b7fc136` instead. The §8Z boundary check is therefore run against that base commit, not against `main`; a check against `main` would correctly list 8Y's files as well. PRD bumps v1.17.0 → v1.18.0, preserving 8Y's version.
- **Rationale:** 8Z is code-independent of 8Y (it owns Core's censoring list and the wait-histogram builder; 8Y owns the queue chart), so no 8Y code is needed. Branching from the 8Y tip avoids merge conflicts in the shared docs and in `Phase6c5Screenshot.cs`, which 8Z deletes and 8Y modified. The owner's instruction authorises proceeding before review; the review gate still stands.
- **Implementation details:** no new NuGet package, project, SDK, env var, config file or launch command. 8Z touches only `OpdSimulator.Core` censoring (`Queue.Snapshot`, `StageMetrics.UnfinishedWaitSamples`, engine wiring), `WaitHistogramService`, `ChartControlBuilder.BuildWaitHistogramChart`, the caption slice of `ResultsPanelViewModel`, and their tests/docs. It must not touch the queue chart, fit histogram, config panel or `TimeUnit`.
- **Impact (+):** Sequence continues without blocking on review; merge order 8Y → 8Z stays clean. **Impact (−):** the branch carries 8Y's commits, so `git diff main...HEAD` is not a one-phase boundary until 8Y is merged; the honest check is against the recorded base.
- **Alternatives considered:** branch off `main` as the plan literally says (rejected — conflicts with 8Y's docs and deleted test on merge); wait for owner merge (rejected — owner explicitly asked to continue).

## D-224 — Waiting-time histogram: readable bins, labelled axes, and censored waits kept separate (Phase 8Z)

- **Date:** 2026-11-19
- **Decision:** The histogram replaces D-123's 16 equal-width bins over `[min, max]` and its unlabelled log axis with: one bar for exact zeros; up to ten fixed-width positive bins chosen from the ladder `{0.5, 1, 2, 5, 10, 15, 30, 60}` minutes so the 95th percentile fits; and an overflow bar above `10 × width` emitted only when non-zero. X labels become short ranges (`0`, `>0–1`, `1–2`, `>10`) with no brackets; tooltips read `"{label} min · {count} patients ({pct:0.#}%)"`. Both axes are named, the linear Y uses integer ticks (`MinStep = 1`), and the log mode keeps its name and a caption note that empty bins are hidden. Unfinished waits are recorded in a **new separate** `StageMetrics.UnfinishedWaitSamples` list, included in the histogram counts but disclosed separately in the caption. D-123's one-stage-at-a-time selector, reset-to-first, and log toggle survive; only its binning and log-presentation clauses are superseded.
- **Rationale:** The owner saw four symptoms: unreadable three-decimal bracket labels, an unlabelled patient-count Y axis with fractional ticks, a mysterious log option, and a first bar that always dominated. The counts were verified correct — the tall first bar is a genuine point mass at wait = 0, and the shape was flattened by an outlier setting the bin width and by defaulting to the least-loaded stage. The plan's §3 also corrects an earlier claim: **GUI runs always drain, so unfinished waits are empty there**; `trace --patients N` (via `maxCompletedPatients`) is the only production caller that stops early. The engine change is a correctness guarantee for truncated runs and a guard against future stop modes, not the fix for the visible histogram.
- **Implementation details:** `Queue.Snapshot()` returns `_queue.ToArray()` so end-of-run inspection cannot mutate engine state. After the FEL loop and before the `stageMetrics` projection, each stage's still-queued patients get `new WaitSample(clock, clock - patient.ArrivalTime)` in `_stageUnfinishedWaitSamples`; patients in service are excluded because their wait already ended at service start. The censored list never enters `WaitingTimeSamples`, so completed waits and every average stay free of made-up censored values; note that on a truncated run completed wait samples (recorded at service start) can outnumber `PatientsServed` (counted at service end) by exactly the patients in service at the stop — that divergence is expected, not a defect. Bin width comes from p95, not the maximum; values at a boundary fall in the right-inclusive bin `ceil(v/width) - 1`; `regularCount = min(10, ceil(maxPositive/width))`. The caption states total waits, the zero count, the longest wait, the bin width, and the unfinished count when present.
- **Impact (+):** One glance explains the zero spike; one outlier cannot erase the shape; units are on the axes; truncated runs no longer lose their longest waits. **Impact (−):** the width ladder is discrete, so two similar loads can land in different bins; the overflow bar loses the exact tail shape; log mode still hides empty bins (named and captioned, not removed); the new list adds a small per-run allocation.
- **Cross-reference:** supersedes D-123's binning and log-axis clauses; D-201's stage selector stays in force.
- **Alternatives considered:** keep 16 equal bins and just add a zero bar (rejected — an outlier still flattens the shape); Freedman–Diaconis with overflow (rejected — data-dependent width makes two similar runs incomparable); percent-only Y axis (rejected — the owner asked for patient counts with a unit); remove log scale (rejected — owner asked to keep it but explain it).

## D-255 — Phase 9A branches from the 9P tip, not main; merges are deferred (2026-11-19)

- **Date:** 2026-11-19
- **Context:** The owner instructed "Continue Building and ill review later" after 8Z. `planning.md` orders 9P → 8Y → 8Z → 9A → 9C and says 9A branches from `main` *after 9P merges*. In reality nothing has merged: `origin/main` is four commits behind the 8Z tip, 9P sits on its own branch at `feeb362`, and owner review of every active branch is explicitly deferred.
- **Decision:** Create `feat/panel-relevance` from the **9P tip `feeb362`**, not from `main`. 9A consumes 9P's extended `TimeUnit`, converters, `MuProvenance`, `ResolveMu`, Start gate and `ApplyFittedShape`; branching from `main` would omit all of them and the phase could not compile. As with D-254 for 8Z, the **boundary check for this phase is `git diff --name-only feeb362...HEAD`**, not `main...HEAD` — the latter would list every 9P file and falsely fail the gate. The gate record must name the recorded base explicitly.
- **Rationale:** Keeping the phase on its own branch preserves the plan's ownership doctrine (D-241): 9A edits visibility and labels only, 9P owns the converters/resolver/gate, 9C owns the fitted values. Folding 9P into `main` locally to satisfy the plan's wording would be an owner-merge decision taken by the agent, which AGENTS §11.5 forbids. Branching from the 9P tip gives 9A exactly the foundation it needs and nothing it does not own.
- **Impact (+):** 9A is self-contained and reviewable as its own branch; no owner merge is required before work starts. **Impact (−):** 9A's docs are based on 9P's docs, which predate the 8Y/8Z documentation updates; the owner must merge in plan order (9P, then 9A; 8Y, then 8Z) and reconcile the shared docs files at merge time. The 8Y/8Z chart branches are file-disjoint from 9A, so no code conflict is expected.
- **Supersedes:** only the branch-base clause of `planning.md`'s 9A header for this execution; every other 9A rule stands.

## D-225 — Panel relevance: show only what the chosen data path can use, hide rather than dim (Phase 9A)

- **Date:** 2026-11-19
- **Status:** Ruled by the owner 2026-11-14; written before implementation.
- **Decision:** The configuration panel follows a four-rule relevance matrix (plan §3): **R1** a control that cannot change this run must not be shown as if it could — hide when the control has no meaning on this path, disable when it will regain meaning and the user benefits from seeing it; **R2** a hidden control must never affect anything (no error, no value reaching the engine); **R3** a visible control states its real unit and source; **R4** dimming is reserved for the optional-section bodies when toggled off, never used as a substitute for hiding. Concretely in this phase: the data-source status strip is hidden in *Enter manually* mode (G1), and both `p_exit` and `p_bypass` are hidden when the stage count drops below two (G3). The hidden-field gate (G4/G5) and the ρ preview (G8) are 9P's (D-244/D-243); this decision only supplies the visibility flags they consume.
- **Rationale:** Three different things were called "mode"; the panel conflated them. Choosing *Enter parameters manually* left a card saying "Entering parameters manually" with a **Manage input →** button pointing at a file that path never reads — the dropdown directly above already states the mode, so the strip was noise. Likewise, dropping to one stage hid `p_exit` but left `p_bypass`, even though the coordinator forces its probability to 0 for fewer than two stages. Both are controls that cannot do anything on the current path, so R1 says hide. Dimming would be wrong: it would imply the control is merely inactive rather than absent.
- **Implementation details:** rename `IsDataSectionVisible` → `IsDataSourceStripVisible` and bind it on the status-strip `Border`; rename the Phase 7C test and invert its manual-mode assertion while keeping the fit-mode control case. Add one `RaiseStageCountDependents()` that raises both `PExitVisible` and `PBypassVisible`, called from `OnStageCountEdited` and `EnsureStageCount`'s tail — the defect was two call sites each enumerating a subset, so a single raise point is required.
- **Impact (+):** No misleading affordance on either path; one raise point prevents the next stage-count-dependent property being forgotten. **Impact (−):** the manual path loses the strip's *Manage input →* shortcut — acceptable because the Input tab is top-level and still reachable; this must be checked in the keyboard walkthrough. Renaming a public property is a breaking change for any external consumer, but the property is App-only and has no external consumers.
- **Alternatives considered:** dim the strip and p_bypass instead of hiding (rejected — R4, dimming means "off, not absent"); leave them and add explanatory tooltips (rejected — R1, a control with no meaning should not be shown); disable them (rejected — they cannot regain meaning without a mode/stage-count change, and the dropdown already says the mode).

## D-229 — Arrival family is engine-wide; the per-stage arrival dropdown is removed and the inflow is derived (Phase 9A)

- **Date:** 2026-11-19
- **Status:** Ruled by the owner 2026-11-14 (second round); written before implementation.
- **Decision:** Keep the entity-flow engine — a patient served at reception is the same person who goes to screening — and make the UI tell the truth. Delete the inert per-stage `Arrival distribution` dropdown and the Stages section's `Default arrival family` control. Derive each row's Kendall first letter from the Model section's `InterArrivalDistribution` and push it onto the row, so a stage row can never claim an arrival family the engine does not use; changing the Model family re-bases every row's letter and rebuilds its model options. Replace the deleted control with a read-only `Inflow λᵢ … ρᵢ …` line formatted from **9P's** preview topology (`EffectiveArrivalRate(i)`, `RhoFor(i)`); 9A formats only and computes neither. `StageRow.ArrivalFamily` stays as a recorded value for the notation parser but is never presented as an independent arrival process.
- **Rationale:** The owner's requirement is patient continuity: no patient vanishes after reception and is replaced by a new random arrival at screening. The engine already works that way — one external stream at the front door, then entities move through the network, with routing mass propagated by `NetworkTopology.ComputeArrivalRate`. Only the *family and shape* of the external process is engine-wide; there is no meaningful second inter-arrival distribution, because stage *i*'s arrivals are stage *i−1*'s departures. The per-stage dropdown wrote `ArrivalFamily`, whose own doc comment admitted it was informational, and the Kendall shortcut let a user type `M/D/2` on the doctor row and believe the doctor's arrivals were Markovian. Independent per-stage streams (the rejected Option B) would double-count patients, change Core, and break the seed-42 regression.
- **Implementation details:** remove the control from `StageRowControl.axaml` and the `Default arrival family` field from `ConfigPanel.axaml`; add `ArrivalLetter` and `InflowLabel` observable properties on `StageRow`, pushed from `ConfigPanelViewModel.RefreshStageSourceLabels()` alongside the existing `IsMuVisible`/`IsRateSourceVisible`; rebuild `ModelOptions` when the letter changes; format `InflowLabel` from the preview topology's already-computed λᵢ and ρᵢ. Gate greps: `Arrival distribution` may appear only on the Model-section control; no test may reference a per-stage arrival dropdown.
- **Impact (+):** the panel shows the derived inflow the owner asked about, and the notation becomes honest. **Impact (−):** bounded test churn in `Phase7BTests`/`Phase8KTests`, which assert the removed control's visibility; users who typed `M/D/2` meaning an arrival letter see the letter re-based (the old letter was never honoured). The row's tooltips must state the Model family so the connection from Model to row is visible.
- **Alternatives considered:** independent per-stage arrival streams (rejected — breaks patient continuity and Core); keep the dropdown but relabel it "informational" (rejected — still shows a control that does nothing, R1); make the row's notation read-only text without a first letter (rejected — loses the familiar Kendall string the viva uses).

## D-256 — Phase 9A takes FR-UI-45–48; FR-UI-44 stays with Phase 9Q (2026-11-19)

- **Date:** 2026-11-19
- **Context:** Phase 9A adds four PRD requirements (data-source strip per path, stage-count routing overrides, unit-aware captions, derived notation/inflow). `feat/theory-tab` (Phase 9Q.3, D-246) already added **FR-UI-44** for the Theory tab and is pushed but unmerged, so it is outside this branch's boundary (D-255). The PRD header still said v1.16.3 while its changelog already held v1.16.4.
- **Decision:** Number the four new rows **FR-UI-45, FR-UI-46, FR-UI-47, FR-UI-48**, never reuse FR-UI-44 or renumber 9Q's row, and bump the PRD header to **v1.17.0** (dated 2026-11-19). `docs/REQUIREMENTS.md` gets exactly those four rows and no placeholder for FR-UI-44 (AGENTS §9.7 bidirectional rule). The changelog row records both the previous and new state of every affected UI behaviour.
- **Rationale:** Requirement IDs are cross-references in PRD, REQUIREMENTS, DECISIONS, TODO and tests. Reusing an ID owned by an unmerged branch would create two different requirements with the same number at merge time; renumbering 9Q would invalidate its committed references. A minor-version bump is required for new FR-UI rows and also clears the header/changelog drift.
- **Impact (+):** no ID collision on merge, and the version header agrees with the changelog. **Impact (−):** the requirement table has a gap at 44 on this branch alone; the PRD changelog deliberately names the gap so a reader does not "fix" it by copying 9Q's row.
- **Alternatives considered:** use FR-UI-44 for the first 9A row (rejected — collides with 9Q); keep v1.16.x (rejected — new functional requirements need a minor bump); add a placeholder FR-UI-44 row (rejected — AGENTS §9.7 forbids placeholder rows).

## D-257 — Phase 9C branches from the 9A tip; the boundary base is the 9A tip (2026-11-19)

- **Date:** 2026-11-19
- **Decision:** Create `feat/run-follows-data` from the 9A tip `2371c2b`, which already contains 9P (`feeb362`) plus 9A. Owner merges remain deferred (D-255), so the precondition "9P and 9A merged to main" is satisfied in the branch graph rather than on `main`. The 9C boundary check is `git diff --name-only 2371c2b...HEAD`, not `main...HEAD` — the latter would list both foundation phases and falsely fail the gate.
- **Rationale:** 9C consumes 9P's resolver/provenance/gate/shape-split and 9A's row labels; branching from `main` would omit them and could not compile. Folding the merges into `main` locally would be an owner decision the agent may not take (AGENTS §11.5).
- **Implementation details:** branch created at the 9A tip before any 9C file is written; record the base in TODO, PROGRESS and the gate evidence. No merge, force-push or PR is created.
- **Impact (+):** all four later phases stay independently reviewable. **Impact (−):** shared docs still need owner-side reconciliation at merge time, as recorded in D-255.
- **Alternatives considered:** branch from `main` and re-implement 9P members (rejected — duplicate authority and forbidden scope); merge 9P and 9A locally first (rejected — owner-only decision).

## D-231 — Auto-fit runs on load through one service and one background pass (Phase 9C)

- **Date:** 2026-11-19
- **Status:** Ruled by the owner 2026-11-15; recorded before implementation.
- **Decision:** A new pure service `AutoFitService.Fit(binding, alpha)` calls the existing `GeneralDistributionFitter.FitBest` once for the inter-arrival series and once per stage in `binding.StageNames` order, returning an `AutoFitReport`. It runs in the existing background analysis pass; the result is marshalled to the UI thread, applied by `ConfigPanelViewModel.ApplyAutoFit`, then `SyncInputAnalysis()` redraws the Input histogram. `IsAutoFitting` is raised from load until apply (including the refusal path) and cleared in a `finally`; 9P's gate reads it. A re-entrancy flag plus diff-only writes make the apply idempotent and bounded. No caching, no new fitting algorithm, no second gate reason.
- **Rationale:** The Input tab currently verifies families the user chose; the run ignores the verdict. The data must decide the family and spread on load, but the decision must be made by the algorithm that already exists (lowest AIC among survivors of FitBest) so there is no second selection rule to defend. Off-thread fitting keeps large files from freezing the UI; the flag prevents a run starting against the previous file's family; diff-only writes keep "same file twice" quiet.
- **Implementation details:** `ApplyFittedShape` (9P D-245) writes family + spread and never μ; the arrival mirror `ApplyFittedArrival` writes the family and its one spread field via `FittingTimeUnits.FromMinutes`. A refusal (fewer than 20 samples or all candidates rejected) writes nothing, keeps the current family, and discloses why — it does not block Start.
- **Impact (+):** the run's family and spread follow the uploaded data by default; the verdict on screen agrees with what executes. **Impact (−):** a regression whose sample winner is not Exponential will print different numbers; those are correct and must be updated with a comment naming D-231, not pinned to the old values.
- **Alternatives considered:** fit against the already-chosen families (rejected — cannot change the winner); write fits from the Input tab (rejected — makes a verification surface authoritative); fit on the UI thread (rejected — blocks on large files); cache by file hash (rejected — α changes the winner and a second load must refit).

## D-258 — Keep the owner's local brief out of version control (2026-11-19)

- **Date:** 2026-11-19
- **Decision:** Add `planning.md` to `.gitignore` and remove it from the local 9C commit (via `git rm --cached` + `--amend`, safe because the commit was unpushed). The brief remains on disk as the owner's untracked source document.
- **Rationale:** `git add -A` staged the brief with the first 9C commit. The brief is a local planning artefact, not a project deliverable; committing it would expose owner-only text and break the established rule that it stays untracked.
- **Implementation details:** one ignore rule with a comment; the working-tree file is untouched; the corrected commit is `c6f16e5` and the ignore commit is `cccffa6`.
- **Impact (+):** a later broad `git add` cannot repeat the mistake. **Impact (−):** a fresh clone will not contain the phase brief — intended, since the owner supplies it.
- **Alternatives considered:** leave the file unignored and rely on careful staging (rejected — the mistake already happened); commit it and mark it private (rejected — owner rule).

## D-232 — Fitted values are the default; an explicit edit is a disclosed override (Phase 9C)

- **Date:** 2026-11-19
- **Status:** Ruled by the owner 2026-11-15; recorded during implementation.
- **Decision:** Each data-derivable field carries `FieldProvenance { Default, AutoFitted, UserSet }` (arrival family, service family, routing probabilities). A load overwrites `Default` and `AutoFitted` but keeps `UserSet`, and the panel displays a ⚠ sentence naming the data's winner, the entered value and the consequence. `[Use the data fit]` restores the winner and resets provenance. For μ this **clarifies rather than reverses** D-128 ruling 5: the fitted μ still wins when the field was never edited, but a μ typed after a file is loaded is honoured through 9P's `ResolveMu` (R-μ-2) and warns. 9C never writes μ and never resolves it.
- **Rationale:** The owner wants the uploaded data to train the model, while the teacher must be able to change a value to test the simulator. Non-blank provenance was rejected: the explicit G/G/c path can write a fitted number into a field, and a value typed before a load is not an answer to that file.
- **Implementation details:** `StageRow.FamilyProvenance` and the panel's `_arrivalFamilyProvenance` move on user edits; 9P's `MuProvenance` is moved only on a new load (`Fitted`→`Default`, `UserSet` kept). Disclosure strings have one home each in the view models. Provenance is never persisted (FR-UI-21).
- **Impact (+):** the run follows the data unless a human knowingly leaves it; every departure is visible at the control. **Impact (−):** a second file will not replace a user's earlier override until they press `[Use the data fit]`, which is the intended consent boundary.
- **Alternatives considered:** fit always wins (rejected — prevents manual simulator testing); non-blank wins (rejected — cannot distinguish the app's own write); persist provenance in presets (rejected — FR-UI-21).

## D-259 — Re-seed a null Kendall notation instead of dereferencing it (2026-11-19)

- **Date:** 2026-11-19
- **Decision:** In `StageRow.RebaseModelNotation`, a null/empty `SelectedModel` is replaced with the first current `ModelOptions` entry instead of being split. Captured in the PRD change history as `[FIXED]`.
- **Rationale:** The Phase 9C headless walkthrough produced `NullReferenceException` at `StageRow.cs:631` through `ApplyFittedArrival` → `RefreshStageSourceLabels`. Root cause: the two-way `ComboBox.SelectedItem` binding writes null back when its `Items` are replaced by the family-derived `ModelOptions`; the non-UI unit tests never render the ComboBox, so they could not see it.
- **Implementation details:** one guard before `SelectedModel.Split('/')`; no change to family fitting, the gate, or the resolver.
- **Impact (+):** the load path no longer crashes in the real UI when the data winner is not Exponential. **Impact (−):** a transient null notation is replaced by a valid default rather than preserved; the user can still choose their notation afterwards.
- **Alternatives considered:** change the ComboBox binding to one-way (rejected — the user must be able to pick a notation); defer to a later phase (rejected — it blocks 9C's own load path).


## D-233 — Disclose the effective routing probabilities; fill the fields only when the channel is live (2026-11-19)

- **Date:** 2026-11-19
- **Decision:** `PExitFitText`/`PBypassFitText` always state the probability the run will use and which input supplied it (data fit vs owner's value vs documented default), and `PExitOverrideWarning`/`PBypassOverrideWarning` name the data fit when an owner value deviates. The override *fields* are auto-filled from the fit only while `ParametersSupplied` is true; otherwise the disclosure names the value the run uses without writing a field the run ignores. A `UserSet` value survives later loads and is re-warned.
- **Rationale:** The run already used fitted p_exit/p_bypass when the fields were blank, but the values were invisible and the auto-fill channel depended on an unrelated Parameters toggle. Writing a number the run would ignore is the exact dishonesty 9C removes.
- **Implementation details:** `RecomputeRoutingWarnings`/`RecomputeOneRouting` in `ConfigPanelViewModel` read the same preview resolvers as the ρ summary; `ApplyFittedRouting` guards writes with `_isRoutingAutoFill`; owner edits set `FieldProvenance.UserSet`; switching the Parameters channel on calls `ApplyFittedRouting`; `ResetToDefaults` clears both fields and provenance. Three intent tests in `Phase9CAutoFitTests`.
- **Impact (+):** the routing the run executes is always visible at the control, and a departure from the data is named. **Impact (−):** with the Parameters section off, the fit is disclosed but the fields stay blank by design — the disclosure, not the field, is the source of truth.
- **Alternatives considered:** always write the fit into the fields (rejected — the run ignores them when the channel is off); disclose only after a file load (rejected — a fresh user then sees nothing about the default).

## D-236 — Reconcile the stage list with the loaded data; count adoption deferred (2026-11-19)

- **Date:** 2026-11-19
- **Decision:** `StageListProvenance { Default, UserSet }` is set to `UserSet` by a count edit, a rename, or an explicit *Sync stages to data*. On load while `Default`, the file's stage names are adopted **in place** only when the file's stage count already equals the configured count; the stage count itself is **not** adopted. Rows the file does not cover carry a per-row `DataCoverageWarning`, and the existing mismatch banner + one-click Sync path remain.
- **Rationale:** The owner's brief asks the load to adopt `binding.StageNames` — same count, names and order. Full count adoption made a mismatch warning impossible on load and broke eleven established tests (`StageCount_DataHasFewerStages_ShowsWarning`, `InputTab_StageSync_ReplacesConfigStages`, `KeepCurrentStages_DismissesWarning_KeepsRows`, five screenshot frames and three more) that encode the warn-plus-explicit-Sync behaviour. Adopting names in place is the part that is load-bearing for "the run follows the data": `FittedRateFor` matches μ by stage name, so without it a renamed file leaves every stage without a fit. Clearing and rebuilding rows was rejected because it destroys the μ/family provenance the 9C.5 demotion and UserSet-kept rules live on.
- **Implementation details:** `AdoptStagesFromDataIfDefault` renames existing rows in place under `_isAdoptingStages`; count edits, renames and `SyncStagesToData` set `StageListProvenance.UserSet`; `RecomputeStagesMismatch` writes `DataCoverageWarning` per row; `ResetToDefaults` returns the list to `Default`.
- **Impact (+):** names follow the data where they can, μ-by-name lookup works, no owner configuration is deleted on load, and all 682 App tests stay green. **Impact (−):** this is a **partial implementation** of the brief — the "same count" clause is not implemented. B-014 records the open question for the owner.
- **Alternatives considered:** full count adoption with the eleven tests rewritten (rejected pending owner ruling — it silently discards an owner's stage count on every load); no adoption at all (rejected — μ-by-name lookup then fails for renamed stages); rebuild rows on adoption (rejected — destroys provenance).


## D-235 — The Input Analysis caption follows the run and names the fit on override (2026-11-19)

- **Date:** 2026-11-19
- **Decision:** The histogram overlay stays the family the run will execute (it already does, because `FitAll` fits against the configured families); the card caption gains one clause — `· data's best fit: Lognormal (AIC 412)` — only when that run family differs from the file's winner. The same rule applies to the inter-arrival card and every stage card. Winners are keyed by the file's stage names so a renamed configured row cannot mislabel a card.
- **Rationale:** Drawing the data's favourite while the run uses something else would make the verification surface lie in the other direction. One series with two named truths is honest and adds no widget. This is explicitly **not** the Results-tab waiting-time histogram (Phase 8Z, D-224).
- **Implementation details:** `DataFitCaption`/`DataFitCaptions` records in `InputAnalysisService`; `BuildHistogram(FitReport, DataFitCaption?)` with a null default so the Results-side and all existing callers are unchanged; `InputAnalysisViewModel.Prepare` matches fit labels to winners; `ConfigPanelViewModel.CurrentDataFitCaptions` builds the winners from the stored per-row/AIC fields; `MainViewModel.SyncInputAnalysis` threads them in. Three intent tests in `Phase9CAutoFitTests`.
- **Impact (+):** the caption never describes a family the run does not use, yet an override does not hide what the data said. **Impact (−):** a caption can now be long enough to wrap in a narrow card; the card already wraps its caption text.
- **Alternatives considered:** overlay both PDFs (rejected — two series contradict "one series, two truths" and touch chart code); keep the original caption (rejected — the override would silently hide the data winner); change the 8Z histogram (rejected — out of scope and owned by D-224).

## D-260 — Gamma reference in `FromSpec` uses MathNet's rate, not its scale (2026-12-15)

- **Date:** 2026-12-15
- **Decision:** `FittedDistribution.FromSpec` constructs Gamma as `new Gamma(shape, shape / mean)`. MathNet's `Gamma` constructor takes `(shape, rate)`; `GammaSampler` and `BuildSpec` already treat the derived value as a scale `θ = mean / shape`, converted to rate `1/θ = shape / mean`. The factory now performs the same conversion.
- **Rationale:** The factory feeds the output-side verification reference. The old call passed the scale where MathNet expected the rate, so the reference had mean `shape² / mean` while the engine sampled mean `mean`; a Gamma stage was compared with a different distribution. The existing test passed because its reference repeated the same wrong call — it asserted the bug against itself.
- **Implementation details:** one line in `FittedDistribution.FromSpec`; `FittingTests.FromSpec_Gamma_UsesShapeAsSpreadAndDerivesScaleFromTheMean` reference changed from `new Gamma(3.0, 2.0)` to `new Gamma(3.0, 0.5)` and now asserts `reference.Mean == 6.0` before comparing five CDF points; `Parameters["scale"]` stays `mean / shape`.
- **Impact (+):** the verification reference is the distribution the run actually samples, and the test would fail if the rate/scale conversion regressed. **Impact (−):** output-side chi-square p-values for Gamma stages change to the correct values; any recorded example that used the old numbers must be regenerated.
- **Alternatives considered:** switch `GammaSampler` to scale semantics (rejected — the run path is correct and `BuildSpec` documents scale); leave the factory and weaken the comment (rejected — this is executable behavior, not wording); delete the Gamma test (rejected — the defect would return silently).

## D-261 — `Patient.SystemTimeMinutes` measures the whole journey (2026-12-15)

- **Date:** 2026-12-15
- **Decision:** `SystemTimeMinutes` subtracts `SystemArrivalTime`, not `ArrivalTime`. `ArrivalTime` is the current stage's queue-entry time and is overwritten by `AdvanceToStage`, so it cannot represent "time in the system" for a routed patient.
- **Rationale:** The property's contract is total time in the system, queue included; the engine's `AverageSystemTimeMinutes` already accumulates `clock - patient.SystemArrivalTime`. The property and the engine metric must agree.
- **Implementation details:** one-line change in `Patient.cs`; `PatientTests` renamed to `WaitTimeReflectsCurrentStageVisit_SystemTimeReflectsWholeJourney`, routes the patient through two stages, and asserts wait 1.0, system time 11.0 and system arrival 1.0.
- **Impact (+):** the property now matches its XML doc and the engine's metric. **Impact (−):** no production caller reads it today, so no run output changes; any external/test consumer that assumed the old last-stage value would see a larger, correct number.
- **Alternatives considered:** rename it `CurrentStageTimeMinutes` and add a separate whole-journey property (rejected — the engine metric and the doc both mean whole journey; a second property would invite the same confusion); change only the doc (rejected — then no property exposes the whole-journey time the class already stores).

## D-262 — `IsCapLimited` requires the cap to actually bind (2026-12-15)

- **Date:** 2026-12-15
- **Decision:** `UnstableStage.IsCapLimited` is true only when `CapRate` and `OfferedArrivalRate` are both non-null **and** `OfferedArrivalRate > CapRate`.
- **Rationale:** `NetworkTopology.Validate` supplies both values whenever a cap is configured, even when the cap is above demand. The old predicate was therefore true for every capped unstable stage, and `BuildMessage` told the user the cap admitted a lower rate even when it never bound — pointing them at a setting that did not cause the refusal.
- **Implementation details:** one predicate in `UnstableSystemException.cs`; new `StabilityTests.CapConfiguredButNotBinding_RefusalDoesNotBlameTheCap` (cap 0.5, offered 0.2, μ 0.15) asserts the refusal message contains no "cap"; `UnstableStageTests` pins the property itself — false below the cap, false exactly at it (nothing was withheld), true above it, and false when no cap is configured — plus the message consequence on both sides of the boundary; the existing `Phase8RTests` binding case still asserts the cap wording and the cap rate.
- **Impact (+):** the refusal names the cause that actually applied. **Impact (−):** none; the message is the only consumer.
- **Alternatives considered:** test `ArrivalRate == CapRate` (rejected — floating-point equality); move the decision into `BuildMessage` (rejected — `IsCapLimited` is a public property and should carry the meaning); drop the cap clause entirely (rejected — D-190 requires it when the cap does bind).

## D-263 — `errors-.log` is Error-only (2026-12-15)

- **Date:** 2026-12-15
- **Decision:** The `errors-.log` sink filters `>= LogEventLevel.Error`; the `app-.log` and console sinks keep every level.
- **Rationale:** AGENTS §12.1 defines `logs/errors-YYYYMMDD.log` as an error-only file, but the sink filtered `>= Warning`, so warnings were duplicated into it and the code comment "error-only" was false. The level table in §12.2 keeps `Warning` distinct from `Error`.
- **Implementation details:** one filter change in `App/Program.cs`; the method summary now states that the app-log sink is shared and the error sink writes its own file. No sink-filter test exists; verification is the build plus reading the configuration.
- **Impact (+):** the error log matches its name and the documented level contract; a warning no longer masquerades as an error in triage. **Impact (−):** anyone who grepped only `errors-.log` for warnings must now use `app-.log`; the warning is still recorded there.
- **Alternatives considered:** relabel the sink "warnings and errors" (rejected — contradicts AGENTS §12.1); add a third warning-only sink (rejected — no requirement, more files to rotate).

## D-264 — Stage-count adoption ruled names-only; brief amended (2026-12-15)

- **Date:** 2026-12-15
- **Status:** Owner ruling 2026-12-15 (B-014).
- **Decision:** On load, while `StageListProvenance` is `Default`, the file's stage names are adopted in place only when the file's stage count already equals the configured count; the count is never adopted. A mismatch keeps the D-114 warning and the explicit *Sync stages to data* button. `planning.md` §8 was amended to match; 9C.7 is closed as narrowed.
- **Rationale:** Count adoption would delete a hand-built configuration and make the mismatch-warning + explicit-Sync contract unreachable on load. The full-count branch would have required replacing eleven established App tests and five screenshot frames. The owner chose to keep the tested contract and narrow the brief.
- **Implementation details:** no code change; D-236's implementation already matches. `planning.md` §8 amended, `docs/CONTEXT.md` assumption moved to `[VERIFIED]`, `docs/BLOCKERS.md` B-014 moved to Resolved, PRD v1.17.4 records the ruling.
- **Impact (+):** the configuration list is never silently shortened by a load; the warning and Sync path stay consistent with their tests. **Impact (−):** a file with more stages than the panel offers a warning and needs one explicit Sync click rather than being adopted automatically.
- **Alternatives considered:** adopt the count and replace the eleven tests + five frames (rejected by owner — destructive to configuration); append missing stages automatically (rejected — changes the list without consent, same ownership problem).

## D-265 — The GUI rebuild deleted the guide and preset code; the matrix is corrected (2026-12-15)

- **Date:** 2026-12-15
- **Decision:** FR-UI-18 and FR-UI-19 return to `[ ]` in `REQUIREMENTS.md`, and the M5 guide/preset checklist plus their deleted tests return to `[ ]` with a rebuild note. Phase 6 reimplements both in the current shell; the pre-rebuild files are not restored.
- **Rationale:** `2a7bd0b` (2026-09-15, "rebuild App foundation from scratch") deleted `GuidePanel`, `GuideViewModel`, `GuideMarkdown`, `PresetStore`, `Preset`, `PresetConfig`, `PresetNaming`, `PresetManagerDialog`, `GuideTests` and `PresetStoreTests`. The TODO and REQUIREMENTS rows kept `[x]` and dead source paths for three months. The report's "Help placeholder; no preset store" was the only accurate statement.
- **Implementation details:** docs only. REQUIREMENTS rows now carry `— removed by 2a7bd0b; Phase 6 rebuilds it`; TODO rows are `[ ]` with the same note; no code was restored. The old files target the pre-rebuild shell and reference types that no longer exist.
- **Impact (+):** the matrix no longer claims code that is absent; Phase 6 scope is explicit. **Impact (−):** two requirements visibly regress from `[x]` to `[ ]`; that is the truthful state, not a new defect.
- **Alternatives considered:** restore the 2026-09-14 files from history (rejected — they do not compile against the rebuilt shell); leave the matrix and rebuild silently (rejected — traceability would stay false); delete FR-UI-18/19 (rejected — both remain product requirements).

## D-266 — The in-program guide is rebuilt in the current shell, with a tested in-repo parser (2026-12-17)

- **Date:** 2026-12-17
- **Status:** Implemented; FR-UI-18 restored to `[x]`.
- **Decision:** Rebuild the guide as the **Help tab** of the existing shell: a searchable section list on the left, the selected section rendered on the right, F1 opens it and focuses the search box, Escape returns to the previous tab, and each config field's "?" icon deep-links to a mapped section. Keep the in-repo `GuideMarkdown` parser/renderer rather than adding Markdig.
- **Rationale:** `2a7bd0b` deleted the 2026-09-14 guide; the Help tab is the shell's established home for it (AGENTS §19.6), so the rebuild reuses the current tab rather than re-introducing an overlay. The manual is a closed, known subset — headings, paragraphs, lists, code fences, quotes, tables, bold and inline code — and the in-repo parser has no package, works offline, and is covered by tests. Adding Markdig would add a dependency and a second AST-to-Avalonia projection for no additional content coverage.
- **Implementation details:** `GuideMarkdown` parses `docs/USER_MANUAL.md`; `GuideViewModel` owns selection, search and anchor mapping; `GuidePanel` renders blocks (including tables and quotes) and highlights search matches; `InfoIcon` raises a bubbling `HelpRequested` event routed through `ConfigPanelViewModel.HelpRequested` to `MainWindow`, which selects the Help tab and calls `GuideViewModel.TryOpenAnchor`. Parser defects found while rebuilding were fixed: level-3 headings were treated as sections, ` ```bash ` fences were not recognised as openers and swallowed the rest of the document, table rows were paragraphs, numbered items lost their markers, and wrapped prose became one paragraph per line.
- **Impact (+):** the guide matches the shipped manual, works offline, and every config "?" opens a section that exists (guarded by a test over all `HelpAnchor` values). **Impact (−):** the parser supports the manual's current markdown subset only; a future construct (images, nested tables, footnotes) needs a parser change, not a package swap.
- **Alternatives considered:** Markdig + a custom Avalonia renderer (rejected for this manual — dependency and projection work without new content); restore the 2026-09-14 files verbatim (rejected — they target the deleted shell and still contain the parser defects above); leave the Help placeholder (rejected — FR-UI-18 is a product requirement).

## D-267 — The preset system is rebuilt in the current shell, stored under ApplicationData, with no seeded demo preset (2026-12-17)

- **Date:** 2026-12-17
- **Status:** Implemented; FR-UI-19 restored to `[x]` after the Release/Debug gate and the §18 headless walkthrough.
- **Decision:** Rebuild presets as a JSON store under `<ApplicationData>/OpdSimulator/presets/` (`PresetStore`), a versioned document (`schemaVersion` = 1, `Preset`/`PresetConfig`/`PresetStage`/`PresetView`), a pure panel↔document mapping (`PresetMapping`), and the Simulation-tab controls (**Preset** dropdown, **Save preset…**, **Manage presets…**). Names are sanitised and compared case-insensitively on every platform; saving a case variant overwrites the existing file under its existing casing; rename rewrites the stored `name` and writes the destination before deleting the source. A preset stores every config field, the data-file **path** (not contents), visible result widgets and collapsed section keys. A missing data file loads the rest of the config, clears the stale file binding, and shows the exact inline message *"The file referenced by this preset was not found. Please reselect it."* on both the config panel and the Input tab. Startup always selects `(none)`; a legacy `_lastSession.json` is neither read nor listed. **No demo preset is seeded.**
- **Rationale:** `2a7bd0b` deleted the 2026-09-14 preset implementation (`D-265`); the current shell's config panel is the single source of truth, so the rebuild adds a mapping layer rather than restoring files that referenced deleted types. ApplicationData is the only per-user writable location that is correct on both Linux and Windows. Case-insensitive comparison avoids two presets that differ only in case on Linux and overwrite surprises on Windows. The TODO's older phrase "shipped Demo-3stage" has no counterpart in `PRD.md` FR-UI-19 or FR-UI-21, and FR-UI-21 requires an empty startup and `(none)`; seeding a preset would make a clean install list a configuration the user never saved. The AGENTS §17.2 `Demo-3stage-UnstableDoctor` snippet is a JSON format example, not a requirement to seed.
- **Implementation details:** `src/OpdSimulator.App/Services/Preset.cs`, `PresetNaming.cs`, `PresetStore.cs`, `PresetMapping.cs`; `ViewModels/ConfigPanelViewModel.Presets.cs`; `Views/PresetManagerDialog.cs`; `Views/ConfigPanel.axaml(.cs)` (save prompt + overwrite confirmation, missing-file status, error classes); `Controls/ThemedDialog.axaml.cs` (`ShowPromptAsync` with visible label, placeholder, tooltip and accessible name); `MainWindow.axaml(.cs)` (`Ctrl+O` opens the manager per FR-UI-21); `ResultsPanelViewModel.ApplyVisibleWidgets` and `MainViewModel` wiring for widget/collapse preferences and the Input-tab status mirror. Tests: `PresetStoreTests` (round-trip, schema v99 both ways, sanitisation, collisions, case-insensitive save/rename/duplicate, rename updates stored name, ApplicationData path not CWD, export/import cycle, blocked-directory I/O wrapping, mapping round-trip) and `Phase6PresetsTests` (startup `(none)` with presets on disk, legacy `_lastSession.json` ignored, load/save, missing file exact message and stale binding cleared, no-data preset clears previous file, UI-pref capture/apply and disk persistence, save-button prompt walkthrough, `Ctrl+O` opens manager). Frame `logs/screenshots/phase-6-presets.png` (unreviewed, B-012).
- **Impact (+):** FR-19's scope is present again in the current shell; a preset cannot silently point at a missing file; UI preferences survive save/load; names behave identically on Linux and Windows. **Impact (−):** the app ships with no sample preset in the dropdown (a user or grader must create one with **Save preset…**); the preset schema duplicates current panel field names, so a future panel field must be added to `PresetConfig`/`PresetMapping` or it will not round-trip.
- **Alternatives considered:** restore the deleted 2026-09-14 implementation (rejected — targets the pre-rebuild shell, D-265); seed `Demo-3stage-UnstableDoctor.json` on first run (rejected — not in PRD, and a clean install must start `(none)`); store presets beside the executable or in the CWD (rejected — read-only Program Files on Windows; CWD depends on launch context); case-sensitive names on Linux only (rejected — cross-platform surprise); abort a load on a missing data file (rejected — PRD requires loading the preset and showing the inline message).

## D-268 — All delivered branches integrate on `main`; Help moves to tab index 3; archive branches preserve diverged history (integration, 2026-12-18)

- **Date:** 2026-12-18
- **Decision:** On the owner's direct instruction (overriding the review-first branch workflow), merge every delivered phase branch into `main`: `feat/foundation-unit-and-authority` (Phase 9P), `feat/panel-relevance` (9A), `feat/run-follows-data` (9C), `feat/phase-6-guide-presets` (Phase 6 guide and presets), `feat/wait-histogram-bins` (8Z, which carries the two 8Y commits from `feat/queue-chart-operating-time`), and `feat/theory-tab` (9Q). Import the reference material (`docs/PROJECT_DEEP_DIVE.md`, `docs/CALCULATIONS_AND_FLOW.md`, `docs/sample_run_reference.txt`, `docs/SUBMISSION_CLEANUP_PLAN.md`, `reference/*`, `report/PROJECT_REPORT.md`) and keep the diverged archive branches `docs/archive-deep-dive-2026-12-17`, `docs/reference-plan-2026-12-17`, and `archive/m6-charts-wip-2026-12-17` on the remote for the old deep-dive/plan and M6 WIP patch. The merged shell is the four-tab **Simulation | Input | Theory | Help**; Help is index 3 everywhere.
- **Rationale:** Seven phase branches were delivered but unmerged, so none of the work was on the default branch and the repository could not be downloaded and tested as one working app. Merging in dependency order (9P → 9A → 9C, 8Y/8Z, 9Q, Phase 6) and resolving the shared ledgers as unions preserves every phase and every historical entry. The archive branches preserve the older diverged work without forcing incompatible historical code onto the current GUI rebuild.
- **Implementation details:** Integration staged on `integration/2026-12-17`: fast-forwarded 9P, 9A, 9C and Phase 6; merged 8Y/8Z at `c8a9a7b` and 9Q at `736bcd2`; imported reference docs at `965a9bf` and `137db3f`. Conflict resolutions: ledgers (`PROGRESS`, `DECISIONS`, `PRD`, `REQUIREMENTS`, `TODO`, `USER_MANUAL`, `USER_MANUAL_FULL`, `DEV_LAUNCH`, `CONTEXT`, `BLOCKERS`) kept both sides in chronological/ID order; `PROGRESS.md` restored the 9P, 9A and 9Q handoff/implementation entries that the 9C branch had truncated; `BLOCKERS` B-012 was reconciled to 38 unreviewed frames and the obsolete "review and merge seven branches" action was marked resolved. The 9Q shell inserted Theory at index 2 and moved Help to 3, so `MainWindow.axaml.cs` now uses `HelpTabIndex = 3` and the Phase 6 guide tests/screenshot select index 3 instead of 2. `planning.md` remains untracked and gitignored. The reference docs from `docs/deep-dive-ch1-6` and `feat/calculations-flow-doc` are byte-identical to the copies in `main`, so those old branches were left as history rather than force-merged.
- **Impact (+):** `main` builds and tests as one complete application with every delivered phase, manual, guide, preset system, Theory tab and reference document; fresh clones and GitHub ZIP downloads are usable; the history keeps both sides of every merge. **Impact (−):** the old `docs/deep-dive-ch1-6`, `feat/calculations-flow-doc`, `feat/milestone-6-charts-and-token` and `archive/m6-charts-wip-2026-12-17` branches are not ancestors of `main` (their content is imported or preserved on archive branches); the owner still owes the unreviewed-frame (B-012), keyboard (B-007), Windows (B-006) and domain clarification checks.
- **Alternatives considered:** open one PR per branch and wait for review (rejected by the owner's direct instruction to merge to `main` now); merge `feat/queue-chart-operating-time` separately (rejected — `feat/wait-histogram-bins` already contains its two 8Y commits, so merging both would duplicate history); force-merge the old deep-dive/calculations/M6 branches (rejected — huge doc conflicts and incompatible pre-rebuild chart code, while the current docs already contain the deep-dive and calculations text); rewrite the Phase 6 guide tests to a three-tab shell (rejected — 9Q's four-tab shell is the delivered UI).



## D-269 — Preset lookup resolves the on-disk filename casing (2026-12-20)

- **Date:** 2026-12-20
- **Status:** Implemented; Windows issue #1 preset failure addressed.
- **Decision:** `PresetStore.FindExistingFile` enumerates `*.json` in the store directory and returns the actual directory entry path, preferring an exact ordinal stem match and falling back to a case-insensitive match. It no longer probes `File.Exists(PathFor(name))` first.
- **Rationale:** On Windows's case-insensitive file system, `File.Exists(PathFor("casey"))` succeeds against an on-disk `Casey.json` and returns the caller's path `casey.json`. `Save` then reads the canonical name from that path and rewrites the stored preset name to `casey`, failing `PresetStoreTests.Save_CaseVariantOverwritesTheExistingFile_WithoutDuplicatingIt` (issue #1). The directory listing reports the real on-disk entry name on both Linux and Windows, and an exact-match preference keeps Linux behavior when two case-variant files already exist.
- **Implementation details:** `src/OpdSimulator.App/Services/PresetStore.cs` (`FindExistingFile` only; returns null when the directory is absent); existing `PresetStoreTests` (21) and `PresetLifecycleTests` (11) pass. No new test was needed because the case-variant save/rename/duplicate cases already exist and exercise this path on Windows.
- **Impact (+):** saving a case variant preserves the existing filename/name casing and never duplicates a preset on Windows, matching Linux. **Impact (−):** each lookup enumerates the preset directory rather than a single path probe; the directory holds a handful of JSON files, so the cost is negligible.
- **Alternatives considered:** keep `File.Exists` first and fall back to the scan (rejected — the probe is exactly what loses the casing on Windows); compare exact case only (rejected — case-insensitive canonical names are required on Linux to avoid two presets differing only in case); use `DirectoryInfo.GetFiles` with a filter predicate (equivalent, no gain over the explicit exact-first ordering).

## D-270 — Golden service/inter-arrival byte hashes are asserted on Linux; the raw RNG stream is pinned everywhere (2026-12-20)

- **Date:** 2026-12-20
- **Status:** Implemented; Windows issue #1 hash failure addressed.
- **Decision:** `StageFamilyDispatchTests.Engine_ExponentialStage_StillByteIdenticalToLegacy` wraps the seeded source in a `RecordingRandomSource`, asserts the FNV-1a64 digest of every raw uniform draw (`FF26D08523584653`) on every platform, and asserts the four captured raw sample-byte digests only under `OperatingSystem.IsLinux()`. Add `DistributionSamplerTests.Exponential_MatchesInverseCdfTransform_ForBothSamplers` to assert both exponential samplers return `-Math.Log(u) / rate` for the running platform's `Math.Log`.
- **Rationale:** Exponential samples go through `Math.Log(u)`. Linux forwards to glibc and Windows to UCRT, whose correctly-rounded implementation can differ in the last bit; the FNV-1a64 byte digest of ~30,000 samples therefore differs on Windows even though the aggregate metrics match exactly. The uniform draw stream comes from `System.Random` and is platform-independent, so hashing it still locks the pre-8I draw count and order. The new sampler test pins the inverse-CDF transform itself using the platform's `Math.Log`, so the transform cannot drift on either OS.
- **Implementation details:** `tests/OpdSimulator.Core.Tests/StageFamilyDispatchTests.cs` (`RecordingRandomSource` nested `IRandomSource`, raw-draw digest, Linux guard with comment); `tests/OpdSimulator.Core.Tests/DistributionSamplerTests.cs` (`Exponential_MatchesInverseCdfTransform_ForBothSamplers`, reusing `ScriptedRandomSource`); comments in the test's class remarks updated. Existing exact aggregate/result assertions and explicit-vs-default equality remain unguarded on all platforms.
- **Impact (+):** the full suite can pass on Windows while the engine's draw order, sample count and transform stay locked there; Linux keeps the full raw-byte golden assertions. **Impact (−):** Windows does not compare the four captured sample-byte digests, because matching them would require replacing `Math.Log` with a custom cross-platform implementation.
- **Alternatives considered:** replace `Math.Log` in production samplers with a deterministic managed log (rejected — shifts simulated values, every recorded golden hash/trace and many baselines far beyond the issue); delete the sample hashes or loosen them to tolerances (rejected — loses the byte-level regression guard); record a second Windows-specific golden hash (rejected — no Windows host here to capture it, and it would pin UCRT version drift rather than the transform).


## D-271 Clinic workspace (2026-12-21)
Keep tab order and compact the rail to icons for more room. Reuse the existing topology instead of duplicating routing formulas. Compact mode needs tooltips, but keeps keyboard navigation. Preserve local edits and defer upstream integration per owner.

Use a bounded load bar beside the numerical stage reading. It makes capacity visible during entry, but saturates at 100%, so retain the exact warning and text instead of relying on colour alone.

2026-12-21 D-271 follow-up. Restore expanded setup groups within each wizard step so required values are immediately available. This adds scrolling compared with collapsed groups. Retain collapse controls and preset preferences.

2026-12-21 D-271 test setup. Navigate to Model or Run before checking its controls. Leaving tests on Data misses unmounted controls, while mounting all pages at once would change production layout. Keep behavioural assertions intact.

## D-272 Local Windows backport (2026-12-21)
Apply the three code and test changes from db6bf33 as a patch. This retains local UI work without merging the unrelated preset feature. The branch still needs reconciliation before publishing.

## D-273 Trace end position (2026-12-21)
Keep the scroll offset at the bottom when measured rows increase the estimated extent there. Observed extent 6374 to 6539 at offset 5740 in a 634px viewport. This preserves wrapped descriptions and virtualization instead of forcing equal row heights. Restrict the adjustment to an existing bottom position so reading earlier events is uninterrupted.

2026-12-21 D-271 Input analysis. The half-width histogram had overlapping intervals. Rotate them 45 degrees and add 90 px to preserve plot height, accepting more vertical scrolling instead of truncating bin boundaries.


## D-274 Results dashboard (2026-12-21)
Use the welcome palette for a summary card, equal-width totals and banded tables. Retain the one scrolling sequence and existing bindings instead of new navigation or duplicated metrics. Narrow cards may need wrapping.

2026-12-21 D-274 trace. The eight fixed columns consumed 566 pixels before Detail. Use proportional widths with wrapping for header and rows rather than introduce a second scrollbar. Long events can require taller rows.

## D-275 About and icons (2026-12-21)
Append About after Help to preserve tab indices and F1. Bind to Results.Welcome and CourseInfo so both views share credits. Use scalable line icons with selected-state contrast rather than a font dependency. This adds a fifth tab and requires checking compact navigation.


## D-276 Live server-count eligibility (2026-12-21)
Recheck Start on server edits even when the overload text stays empty. Blank and stable counts have identical capacity warnings but different completeness. Reuse the existing checks, accepting one form scan per edit rather than relying on focus changes or relaxing the threshold.

Evidence: logs/server-before.log, ScreeningServerEditsRecheckStartWithoutBlur: “Cannot start: Screening needs at least one server.” The load was already 0.7425. Removed the text-only early return in UpdateCapacityWarning, keeping one eligibility check for each preview refresh.

## D-277 — Network audit and 3-stage limit (2026-12-22)
The external FEL Arrival is the only generator; RouteTo reuses Patient and advances at clock. The enum ends at DoctorEnd, so four or five stages cannot complete. Reject counts before modifying saved configuration; keep originals on disk. Keep event timing and FIFO draw order. Alternatives: extend enum or silently truncate, both rejected because the owner requested at most three stages.

## D-278 — CSV sample (2026-12-22)
Embed the existing validated three-stage sample. Save through Avalonia storage provider, preserving the actual schema; optional priority validates each row. Avoid a second parser or arbitrary synthetic format.

## D-279 — Priority scheduling (2026-12-22)
Use existing FEL and patient objects. A completion is associated with its exact Event instance; discarded interrupted events cannot advance the clock. Strictly higher priority may interrupt the lowest-priority busy patient whose service is not due now; ties select server index deterministically. Resume stored remaining work, account each busy segment without incrementing served until completion. Equal-priority queues use original stage arrival order, including after interruption. Priority draws occur only when enabled; existing admission gate stays intact. Unlimited waiting queues remain the supported capacity model. CSV priorities supply an empirical class distribution for generated patients.

## D-280 — Calculation and PDF rendering (2026-12-22)
Use actual run snapshot and existing CalculationRow list for both outputs. PDF uses SkiaSharp already used by charts, vector text and shapes with A4 pagination; no new external dependency. Add explicit appendix option; retain separate calculations window with section selector. The report is generated only from already-recorded outcomes.

D-279 follow-up: equal priority after interruption retains original stage arrival sequence. Rejoining the tail would incorrectly let an equal-priority later arrival overtake a patient already served. Sequence is assigned from each stage’s observed arrival counter.

D-280 follow-up: report/UI now format only applicable distribution parameters and display actual topology routing rather than typed or inferred probabilities. This corrects one-stage summaries that previously displayed a default Screening exit probability despite no early exit route.

D-280 follow-up: existing CollectionTraceSink evicted events at 50,000 rows. Keep bounded UI rendering, but retain all structured events at the configured trace level for explicit full appendix export. This adds memory proportional to recorded events; Minimal retains none and report states count. A capacity-two test proves that the UI eviction does not remove report data.

D-280 follow-up: use bounded queues for UI trace buffers so eviction is O(1) and generate PDF on a background task after capturing the run snapshot. Full event retention is separate from the UI cap.

## D-281 — Live welcome network and clinic mark (2026-12-22)
Reuse ConfigPanelViewModel’s preview topology for effective routing. Show actual stage rows and counts even when inputs are incomplete; show pending routing instead of a misleading fixed bypass. Extract the owner-supplied square logo as PNG and multi-size ICO for Avalonia window and Windows executable. No new dependency.

D-281: an empty stage name is a normal intermediate editing state. The preview now rejects it before creating a StageSpec and displays pending routing; retyping the name restores the resolved preview.

### D-282 2026-12-22
Remove the duplicate static workflow strip in WelcomeCard instead of adding dead-end navigation before results exist. Quick Steps remains, with less visual clutter and no progress indicator.

### D-283 2026-12-22
Collect service spans in Engine to preserve interruption gaps independently of trace verbosity. Share record and chart projections across UI and PDF. Costs memory per service but avoids replay.

### D-284 2026-12-22
Use the requested diagnostic arrival window for long-run eligibility, retaining actual elapsed time for statistics. Calendar and legacy results retain existing checks. Keep fit requests separate from server edits and restore refused selections without executing another shortcut. Retain optional preset shape parameters instead of relying on rounded or inherited values. No changes to random draws or clinic admission rules.

### D-285 2026-12-22
Emit the transfer before dispatch. Predict queue size from server availability without extra draws. Share patient-relative timelines and absolute interval labels from stored service spans. Round display only. Use pages to limit visual density instead of scaling all patients onto a page.

### D-286 2026-12-23
Use full-width setup and results on narrow windows, keeping both controls alive to preserve edits. Limit banner height. Skip unused debug formatting and defer rendering instead of changing event scheduling. Tradeoff is one extra tap to switch panes on compact layouts.

### D-287 2026-12-23
Keep setup navigation in an auto-sized row above the scrolling fields. Reset the field offset on step changes. This reduces field height but keeps navigation and Start accessible. Clarify the Poisson guard without changing model eligibility.

### D-288 2026-12-23
Reuse patient chart rendering for server lanes grouped by stage and zero-based server ID. Use common 30-minute windows for direct comparison and preserve exact service bounds across page cuts. Tradeoff is additional report pages.

### D-289 2026-12-23
Use one horizontal viewport for headers and data while retaining vertical virtualization. Apply validation results together after background execution. Reveal the comparison or refusal inline instead of opening a second dialog.

D-289 follow-up 2026-12-23. Reuse Start eligibility because parameter construction alone allowed invalid manual input. Validation now shares setup restrictions and reports the blocking reason.
### D-290 2026-12-23
Use ignored logs/OPD-Delivery for self-contained win-x64 and viva PDF to keep generated files outside source control. Unlike tracked binaries they need separate sharing. Remove generated .log files only to preserve evidence.
### D-291 2026-12-23
Use actual Avalonia captures and local speech for a low-cost narrated walkthrough. Edited views omit idle time and native picker interactions. Keep media ignored.

### D-292 2026-12-23
Reuse setup notation from the saved topology to avoid stale labels after edits. Wrap the summary rather than adding fixed columns. Clarify that the first letter describes external input. Keep existing metric keys for formatting and icons.

D-292 refinement 2026-12-23. Use one label per system metric with the minute suffix preserved. Keep Wait (min) and place Wq in the stage key to fit narrow columns and avoid ambiguous table selection.

### D-293 2026-12-23
Use explicit input notifications and a run generation counter. Keep navigation separate from edits. Ignore superseded workers rather than changing engine cancellation rules. Old work may still consume CPU.

### D-294 2026-12-23
Use existing sample arrays and complete visit clocks for descriptive input measures. Separate these from simulated results. Retain virtualized preview rows and the existing Theory bindings. Lead Help with short workflows and preserve deep links to the reference.
### D-295 2026-12-23
Stage the single-file build separately, launch it in isolation, then replace the older executable. Keep the academic PDF distinct from the per-run export for clear attribution of case data.
### D-296 2026-12-23
Publish one verified archive on feat/standalone-release per request. This adds a 45 MiB binary to the branch while avoiding duplicate binaries, raw data and logs.
### D-297 2026-12-23
Use the reference for organization only. Retain FIFO and use seeds 42 to 51 to show run variation. Generate the PDF from the editable report for consistent pagination.
### D-298 2026-12-23
Use source-linked listings from the tested application revision and prior regression logs rather than illustrative code. Separate documented tests from recommended manual checks.
### D-299 2026-12-23
Use one Word source for the user and developer guide and export to PDF. Reuse verified study exhibits to keep documented numbers reproducible. Separate instructions from case-specific settings.
### D-300 2026-12-23
Distinguish edited prompt summaries from verbatim user excerpts to preserve accurate AI disclosure. Leave student identity for the presenter.

### D-301 2026-12-24
Decision: Use chi-square non-rejection for automatic selection. Prefer fewer fitted parameters, then higher p among equally complex candidates, with fixed candidate order for exact ties.
Rationale: Match the course workflow. A p-value is a rejection test, not proof of the true model.
Implementation: Filter candidates on valid chi-square results and alpha. Retain AIC and BIC as diagnostics for compatibility.
Impact: Simpler explanations and no automatic selection of rejected fits. Selection can differ from AIC and can have no winner.
Alternatives: Lowest AIC, or highest p alone.

### D-302 2026-12-24
Decision: Generate a separate synthetic CSV using seeded exponential inter-arrivals and service durations, FCFS servers and probabilistic screening exits.
Rationale: Provide a reproducible demonstration without changing collected observations.
Implementation: Seed 42, servers 1/2/3, mean gaps 1.25 min and mean services 0.65/1.2/2.4 min. Serialize clock times to seconds.
Impact: Logical example passes the existing exponential chi-square checks. Synthetic data cannot establish a real clinic distribution.
Alternative: Altering the collected data would misrepresent observations.

### D-303 2026-12-24
Decision: Display supported concrete notation after auto-fit and retain the fit badge. Keep the existing stability threshold.
Rationale: The sidebar should reflect configured families and explain why a run is refused.
Implementation: Refresh the shortcut without applying it to the engine. Display unrounded-load-based overload percentages and check-data guidance.
Impact: Clearer setup and refusal messages. General notation remains for unsupported shortcuts.
Alternatives: Retain G/G/c after every fit, which obscures the selected families.

### D-304 2026-12-24
Reapply the existing background fit on alpha edits to keep the run and chart consistent. Reuse generation checks and retain overrides. This adds fitting work per edit but avoids stale choices from chart-only refresh.

### D-305 2026-12-24
Remove per-member work descriptions from the program's UI and generated report. Drop the Team contributions section from View Calculations and the PDF report rather than leaving role text in either surface. Keep member names on the About page and welcome card.
Rationale: Owner requested removing claims about what work each member did wherever shown.
Implementation: Removed `RunVisuals.Credits`, the Team contributions panel and section-picker entry, the PDF section and its Contributor helper, and updated the Help manual text. Added a regression assertion that the calculations dialog no longer renders the section or role text.
Impact: Member attribution is limited to names. B-283 no longer blocks delivery.
Alternative: Keeping names-only contribution lists was rejected because the section existed solely to attribute work.

### D-306 2026-12-24
Publish standalone single-file executables separately per runtime identifier: `win-x64` for `OpdSimulator.App.exe` and `linux-x64` for the Linux `OpdSimulator.App`, both self-contained with `IncludeNativeLibrariesForSelfExtract=true`, debug symbols disabled and separate output folders under `Publish/`.
Rationale: A single `win-x64` publish produces only a Windows PE executable; Linux requires a Linux apphost/runtime pack. Disabling symbols leaves only one shareable file per platform, and separate folders prevent collisions.
Implementation: Ran both publish commands on Ubuntu 24.04 from `main` `32a5b99`; verified the Linux binary starts from an empty folder with only the executable present. Recorded exact commands in `docs/DEV_LAUNCH.md` §REL-306 and added `Publish/` to `.gitignore`.
Impact: Both platform deliverables are built from identical source; Windows runtime execution was not performed on this Linux host.
Alternatives: Framework-dependent publish requires .NET 8 installed on target machines and produces multiple files; single-file `win-x64` alone does not satisfy Linux.

### D-307 2026-12-24
Remove obsolete score fields and arithmetic instead of retaining unused diagnostics. Keep the independently reported log-likelihood and simplicity rule. CLI JSON consumers must stop reading the removed score key.
