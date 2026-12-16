# Submission Cleanup and Hardening Plan

> **INTERNAL WORKING DOCUMENT — NOT PART OF THE SUBMISSION.**
> This file is for the executing agent and the project owner only. It must never be
> copied into the submission folder, the fresh submission repository, or any archive
> handed to the grader. The submission itself must contain no process documents.

- **Status:** planning complete; execution intentionally pending feature freeze.
- **Planning date:** 2026-12-17.
- **Project:** OPD Clinic Queue Simulator, CS-577 Simulation & Modelling.
- **Execution trigger:** the owner confirms that all other agents have finished their
  bug fixes and requirement work, everything is merged into the chosen integration
  commit, and no further feature work will land until this cleanup is complete.
- **Deadline:** at most five days from the start of execution.
- **Platforms:** Linux and Windows are both available. The presentation platform is
  not yet decided, so both must be verified at the final gate.

This document is the single source of instructions for the executing agent. Read it
in full before doing anything. If anything here conflicts with the repository's
`AGENTS.md`, this document wins for the duration of the cleanup. Do not update
`TODO.md`, `PROGRESS.md`, `DECISIONS.md`, `CONTEXT.md`, `BLOCKERS.md`, or any other
process document as part of this work; those documents are not shipped and updating
them reintroduces exactly the evidence this cleanup exists to remove.

---

## 0. Table of contents

1. Locked decisions
2. Current state snapshot
3. Definition of done
4. Preconditions and safety net
5. Phase plan
6. Detailed rules
7. Prompt pack: layout, master rules, and batch prompts
8. Five-day schedule and priority cuts
9. Risk register and stop conditions
10. Confirmed assumptions
11. Execution checklist

---

## 1. Locked decisions

These decisions were confirmed by the owner and are not open for reinterpretation.

1. **The grader will see only a clean submission folder/repo.**
   The final submission is a folder containing the code, a short README, the user
   manual, and the printed project report (the report may be supplied separately as a
   print/PDF rather than living in the code folder). The grader must not receive the
   old repository with its elaborate history, process documents, planning notes, logs,
   screenshots, or agent transcripts.

2. **The fresh GitHub repository is created only after explicit instruction.**
   The current repository and its history remain local/private as a backup. Do not
   create, initialize, push, or publish the new repository until the owner explicitly
   says GO after the final gate. "After the work is done" is not the same as "after the
   owner says GO."

3. **The submission folder contains no process documents.**
   Excluded from the submission: `AGENTS.md`, `planning.md`, `docs/PRD.md`,
   `docs/REQUIREMENTS.md`, `docs/DECISIONS.md`, `docs/PROGRESS.md`, `docs/TODO.md`,
   `docs/BLOCKERS.md`, `docs/CONTEXT.md`, `docs/DEV_LAUNCH.md`,
   `docs/DEFINITION_OF_DONE.md`, `docs/M5_FAILURES.md`, `docs/M5_UI_SPEC.md`,
   `docs/HOW_IT_WORKS.md`, `docs/VIVA_ANSWERS.md`, `VIVA_ANSWERS.md`,
   `docs/USER_MANUAL_FULL.md`, `docs/agent-prompts/`, `docs/RESULTS_PANEL_STRUCTURE.md`,
   `docs/WORKFLOW_DIAGRAM.md`, `reference/`, `logs/`, and any similar working artifact.
   The only file expected under `docs/` in the submission is `docs/USER_MANUAL.md`,
   because the App build embeds it and the guide drift test reads it.

4. **The user manual is not rewritten yet.**
   Features are still being finalized. The current manual must remain present and
   buildable because `src/OpdSimulator.App/OpdSimulator.App.csproj` embeds
   `..\..\docs\USER_MANUAL.md`. The full manual rewrite happens in the final
   documentation phase after feature freeze.

5. **Code-comment scrub removes process metadata but keeps useful engineering prose.**
   Remove `D-###`, `B-###`, `FR-*`, `NFR-*`, `Phase N`, owner/ruling/brief/agent/session
   language, dated journal entries, and references to internal documents. Keep concise
   XML documentation on public APIs and genuine "why" comments written as normal
   engineering explanations. Do not strip all comments; do not leave essays either.

6. **The test audit is a full audit with rewrite permission.**
   Tests may be renamed, regrouped, rewritten, added, or deleted when justified. The
   audit must verify requirements and behavior, not implementation details. It runs
   only after all other agents are finished, because their changes will otherwise
   invalidate the audit and reintroduce phase-named tests and process comments.

7. **Defects and stale claims are fixed only with owner approval, item by item.**
   Cleanup commits are behavior-preserving by default. Findings are collected into a
   defect/decision queue, presented to the owner, and fixed in separate commits after
   approval. Each fix starts with a failing requirement test.

8. **Dead code means unused by production, with public APIs reviewed before deletion.**
   Private/internal dead code, unused files, unused packages, commented-out code, dead
   branches, and test-only production APIs are candidates. Public types/members are
   deleted only after the owner reviews the candidate list and the invisible-reference
   risk (XAML bindings, serialization, reflection, scripts, public API contract).

9. **Up to five days of execution time; both Linux and Windows available.**
   Prioritize correctness of the simulation, statistics, data pipeline, and CLI over
   cosmetic App test consolidation if time runs short. The final gate must run on both
   operating systems.

10. **No new AI/process evidence is created during cleanup.**
    Work notes, inventories, prompt outputs, and traceability matrices live outside the
    repository (for example `~/opd-cleanup/state/`). No cleanup reports, audit logs,
    screenshots, or tool manifests are committed to the project.

---

## 2. Current state snapshot

These numbers are from the planning pass on 2026-12-17. They are useful for sizing,
but **they will drift** because other agents are still working. Re-run the inventory
at execution start; do not trust these counts as final.

### Repository

- Branch at planning time: `feat/phase-6-guide-presets`.
- The branch is 20 commits ahead of `main`; `main` is not the integration point yet.
- 203 commits total at planning time.
- Two commits are authored by `Coding Agent <agent@opencode.local>`; the rest by the
  owner. This is one reason the submission uses a fresh repository.
- `reference/` is untracked and appears to contain generated code-reference documents.
- `planning.md` and `logs/` are ignored by git.
- There are no committed GitHub Actions workflows.
- `.gitignore` excludes `bin/`, `obj/`, logs, local config, most sample data, and
  `planning.md`; it permits selected sample CSV/XLSX files.

### Code and tests

- 164 source `.cs` files, approximately 26,745 lines.
- 186 test `.cs` files, approximately 30,342 lines.
- 27 `.axaml` files.
- 747 `[Fact]`/`[Theory]` methods; 1,058 test cases at the last recorded gate.
- 79 test files are named `Phase*.cs`.
- 69 test files use Avalonia headless; 39 test files write screenshots.
- 3 test files use reflection on production internals.
- 55 test files inspect template/visual-tree/geometry internals.
- `InternalsVisibleTo` is declared for `OpdSimulator.App.Tests`.

### AI/process residue in code

- Approximately 507 `D-###` references in 71 source files.
- Approximately 79 test files contain `D-###` references.
- Approximately 146 source/test files mention `Phase N`.
- Approximately 96 references from code to internal docs (`PRD`, `CONTEXT`,
  `DECISIONS`, `AGENTS`, `DEV_LAUNCH`, `USER_MANUAL`).
- Approximately 755 source comment lines and 365 test comment lines contain process
  markers.
- 14,598 comment lines out of approximately 57,076 total source/test lines.

### Process documents

- `docs/DECISIONS.md`: approximately 600 KB.
- `docs/PROGRESS.md`: approximately 348 KB.
- `docs/TODO.md`: approximately 208 KB.
- `docs/DEV_LAUNCH.md`: approximately 136 KB.
- `AGENTS.md`: approximately 60 KB.
- `docs/PRD.md`: approximately 108 KB.
- `docs/REQUIREMENTS.md`: approximately 92 KB.
- `docs/USER_MANUAL.md`: approximately 92 KB.
- `docs/USER_MANUAL_FULL.md` duplicates/extends the manual and is not shipped.
- `docs/VIVA_ANSWERS.md` and root `VIVA_ANSWERS.md` both exist and differ.
- `report/PROJECT_REPORT.md`: approximately 92 KB, marked preliminary, contains
  `[[TBD: semester]]`, `[[TBD: date]]`, process references, and stale claims.

### Known cleanup and correctness items already recorded in TODO

- Orphaned `SyncStagesRequested` / `KeepStageMismatchRequested` events and commands;
  the panel no longer raises them, but tests subscribe to them.
- `LowestIdSelection` is production code that is constructed only by an engine test;
  it exists as a historical test seam.
- The global "Service distribution" dropdown in the Model section no longer affects
  the run; only the Input tab charts read it. This is a correctness/UX issue requiring
  an owner decision, not a blind deletion.
- Legacy `Engine.Run()` overloads and `ExponentialSampler` remain; verify production
  usage before treating them as dead.
- `Phase7DScreenshots` flaked once under full-suite load; stabilize or fix before using
  the suite as a gate.
- The report claims the token generator is not built and the in-program manual is a
  placeholder; verify against the final code and correct the report.
- Root `VIVA_ANSWERS.md` and `docs/VIVA_ANSWERS.md` are duplicates/near-duplicates.
- `USER_MANUAL_FULL.md` and the manual are duplicates/near-duplicates.
- `reference/` is an untracked generated reference set; not shipped.
- The report has other `[[TBD]]`/owner-decision markers in Appendix D.

### Rough dead-code scan

A planning-time scan found 12 type names not referenced in another source file. These
are **candidates for review, not deletion orders**. Several are used through type
inference, serialization, or nested implementation details. Examples:

- `AnalyticalStageMetrics` (App service)
- `ComparisonOutcome` (App view model)
- `ModeValidator` (Data)
- `ModelAutoFitRequestedEventArgs` (App)
- `PresetView` (App)
- `QueueChartPoint`, `QueueStageSeries` (App service)
- `StageAutoFit` (App service)
- `StageColumnSet` (Data preprocessor)
- `ThemeBrush` (App control model)
- `UnitConverter` (App control)
- `UtilisationStageReference` (App service)

The executing agent must verify each against XAML, JSON, reflection, tests, scripts,
and public API expectations before deleting anything.

---

## 3. Definition of done

The cleanup is complete only when all of the following are true.

1. **No dead code remainders.**
   No unused private/internal members, orphan events/commands, test-only production
   APIs, unused packages, unreachable branches, commented-out code, unused files/assets,
   or dead XAML resources remain, except items explicitly retained with an owner-approved
   reason.

2. **No AI/process residue in any shipped file.**
   Code, tests, XAML, project files, solution file, scripts, samples, `.gitignore`,
   README, user manual, report, and `validation_report.txt` contain none of the
   forbidden markers. A scanner over the entire submission-scope folder returns zero
   hits, with false positives manually reviewed and documented.

3. **Every shipped test verifies a stated behavior or requirement.**
   Expected values are derived independently, assertions are behavioral, tests would
   fail if the requirement were broken, and no test was retuned merely to match current
   output. The requirement matrix covers every P0/P1 requirement or records an approved
   limitation.

4. **No behavior changed unintentionally.**
   Cleanup commits preserve behavior. Approved defect fixes are separate, tested, and
   documented in the defect queue.

5. **Final gate passes from a dead state on Linux and Windows.**
   Clean copy, no `bin/`/`obj/`, restore, Release and Debug builds with zero warnings and
   zero errors, full test suite green, App and CLI smoke tests pass, no forbidden files.

6. **Documentation matches reality.**
   The short README contains verified build/run/test commands. The user manual matches
   the final UI. The report has no `[[TBD]]` placeholders, no stale claims, no process
   language, and final test/validation numbers.

7. **Submission folder contains only the agreed files.**
   No process docs, logs, screenshots, reference docs, planning notes, build artifacts,
   local config, secrets, or real patient data. The fresh GitHub repo is created only
   after explicit GO.

---

## 4. Preconditions and safety net

### 4.1 Feature freeze

Do not begin cleanup edits until:

- all other agents have finished their bug fixes and requirement work;
- everything intended for the submission is merged into the chosen integration commit;
- no agent will push to that commit or its branch during cleanup;
- the owner confirms the freeze in writing.

Cleanup is the last pass. Any later feature commit can reintroduce phase names,
`D-###` references, weak tests, and dead code, invalidating the audit.

### 4.2 Backup

Before the first edit:

1. Create a bundle of all branches outside the repo:
   `git bundle create ~/opd-backups/pre-cleanup-YYYY-MM-DD.bundle --all`
2. Create a plain archive of the working tree, including untracked files that matter
   to the owner (but not `.git`):
   `tar -czf ~/opd-backups/pre-cleanup-YYYY-MM-DD.tar.gz --exclude=.git .`
3. Tag the baseline commit locally, for example `pre-cleanup-baseline`.
4. Record `git rev-parse HEAD`, branch name, `dotnet --info`, OS version, and current
   test counts in `~/opd-cleanup/state/baseline.md`.

### 4.3 Branch

Create a dedicated cleanup branch from the frozen commit:

```bash
git checkout <frozen-commit-or-branch>
git checkout -b chore/submission-ready
```

Do not work directly on `main`, on a feature branch owned by another agent, or on a
branch that has already been pushed and may receive more commits. Do not force-push
anything. The original branches remain untouched.

### 4.4 Baseline gate

Run from a clean state (delete `bin/` and `obj/` first):

```bash
dotnet restore OpdSimulator.sln
dotnet build OpdSimulator.sln -c Release
dotnet build OpdSimulator.sln -c Debug
dotnet test OpdSimulator.sln -c Release
dotnet test OpdSimulator.sln -c Debug
```

Record:

- exact warning and error counts;
- exact test pass/fail/skip counts;
- the full test list (for later diffing);
- any test that fails or flakes.

Run the full suite twice. The TODO records that `Phase7DScreenshots` flaked once under
load. A flaky suite is not a valid gate; fix or isolate the flake before cleanup.

### 4.5 Conflict with repository `AGENTS.md`

`AGENTS.md` requires agents to update `TODO.md`, `PROGRESS.md`, `DECISIONS.md`,
`REQUIREMENTS.md`, `CONTEXT.md`, and `BLOCKERS.md` for every change. Those files are
not shipped. During cleanup, **ignore that workflow**. Do not add entries to them, do
not update them, and do not create new process documents. If a process document must
be preserved for the owner's records, keep it in the old repository/backup only.

### 4.6 Work notes

Create `~/opd-cleanup/` outside the repository:

```text
~/opd-cleanup/
  00-master-rules.md
  01-baseline-inventory.md
  02-dead-code-<module>.md
  03-comment-scrub-<module>.md
  04-test-audit-<domain>.md
  05-defect-fix.md
  06-final-docs.md
  07-final-gate-package.md
  state/
    baseline.md
    dead-code-candidates.md
    test-classification.md
    mutation-matrix.md
    defects-queue.md
    forbidden-scan.txt
    requirement-catalog.md
```

Nothing from this directory goes into the repo or submission.

---

## 5. Phase plan

### Phase 0 — Inventory and rule setup (read-only)

**Goal:** know exactly what will be deleted, renamed, or rewritten before touching code.

**Steps:**

1. Re-run the baseline gate from Section 4.4 and record exact results.
2. Produce a **dead-code candidate inventory**:
   - compiler/analyzer findings for unused private members, fields, constants, usings,
     unreachable code, unread assignments;
   - rough semantic scan for types/members with no production references;
   - manual checks for invisible references: Avalonia XAML bindings, compiled bindings,
     JSON serialization property names, reflection, `nameof`, logger templates, test
     `InternalsVisibleTo`, scripts, sample files;
   - package usage per project;
   - XAML resource/control/style usage;
   - file/asset usage.
3. Produce an **AI/process marker inventory**:
   - counts and file lists for every forbidden pattern in Section 6.2;
   - include comments, XML docs, test names, class names, file names, strings, project
     files, scripts, README, report, manual, and validation report.
4. Produce a **requirement catalog** from the final PRD/REQUIREMENTS/report after the
   feature freeze. Each row: requirement ID, statement, observable behavior, priority
   (P0 correctness, P1 core workflow, P2 cosmetic/evidence), current tests, gaps.
   This catalog is internal only.
5. Produce a **test inventory and classification draft**:
   - list every test file, class, method, and trait;
   - map to requirement or classify as implementation detail, screenshot, duplicate,
     phase history, or missing requirement.
6. Produce a **known defects/stale claims queue** from TODO, the report, and inspection.

**Outputs:** inventory files in `~/opd-cleanup/state/`.

**Gate:** owner has seen the inventory and approved the deletion/rewrite scope. No code
changes yet.

---

### Phase 1 — Dead code removal

**Goal:** remove code that production does not use, without changing behavior.

**Order:** Core → Data → CLI → App → scripts/assets. One module per batch/commit.

**Method per batch:**

1. List every candidate with symbol, file, visibility, evidence, and invisible-use risk.
2. For public types/members, send the owner an approval table:
   - symbol and location;
   - why it is unused by production;
   - what test or script currently uses it;
   - XAML/serialization/reflection check;
   - proposed action (delete, keep with reason, or defer to test audit).
3. Delete only approved items. Keep behavior-preserving. Do not combine with comment
   scrub or test rewrites.
4. After every commit: Release + Debug build, full test suite, App/CLI smoke if the
   module is UI/CLI.
5. Remove tests that exist only for deleted code only after confirming the requirement
   is obsolete or covered elsewhere. Record the reason.
6. When a candidate is a test seam (for example `LowestIdSelection`), either keep it with
   a clear production justification or replace the test with a requirement-level test
   that does not need the seam. Do not silently delete the seam while leaving a test
   that depends on it.

**What to remove:**

- unused types, members, fields, constants, usings;
- unreachable code and dead branches;
- commented-out code;
- orphan events/commands and their XAML bindings;
- unused packages;
- unused files, assets, XAML resources, styles, controls;
- legacy overloads/adapters used only by tests;
- obsolete scripts/samples only if no requirement, test, or demo uses them;
- duplicate helper implementations;
- dead configuration properties that no code reads.

**What not to remove without approval:**

- public API surface;
- anything possibly reached by XAML binding, JSON serialization, reflection, scripts,
  or external use;
- code retained as an explicit course/viva demonstration;
- code whose removal would change user-visible behavior;
- test seams still needed by the current test suite.

**Known candidates to review (not automatic deletions):**

- `SyncStagesRequested` / `KeepStageMismatchRequested` events and their commands;
- `LowestIdSelection`;
- legacy `Engine.Run()` overloads;
- legacy `ExponentialSampler` path (still used by the engine's legacy arrival path);
- global "Service distribution" dropdown (behavior decision first);
- duplicate `VIVA_ANSWERS.md` and `USER_MANUAL_FULL.md` (not shipped anyway);
- unused packages, if any;
- 12 rough-scan type candidates listed in Section 2.

**Gate:** all builds/tests green after each module; public deletion list closed; no
behavior changes.

---

### Phase 2 — Comment scrub and renames

**Goal:** remove all AI/process evidence from shipped text and make the code read like
a careful student project.

#### 2.1 Comment rules

Allowed:

- XML docs on public types/members: one to three lines, contract-focused, with
  `<param>`, `<returns>`, `<exception>` where required by course standards.
- Short "why" comments for non-obvious formulas, ordering, numerical stability, UI
  layout constraints, or domain rules.
- Units and invariants in comments when they help a reader.

Forbidden:

- `D-###`, `B-###`, `FR-*`, `NFR-*`, `Phase N`, `8K`, `9P`, and similar internal IDs.
- "owner", "ruling", "brief", "agent", "handoff", "resume", "session", "this pass".
- Dated journal entries, "as of YYYY-MM-DD", "verified on", "superseded by".
- References to `CONTEXT`, `PRD`, `DECISIONS`, `AGENTS`, `TODO`, `PROGRESS`,
  `BLOCKERS`, `REQUIREMENTS`, `DEV_LAUNCH`, or other non-shipped documents.
- Meta-narrative: "the model was never wrong", "lessons learned", "the real lesson",
  "this test exists because", historical bug stories.
- Restating the code line by line.
- Excessively long XML `<remarks>` essays.

Rewrite examples:

Bad:

```csharp
// D-172: 8:15–11:00 (Phase 8T, owner ruling). The window is 165 minutes.
```

Good:

```csharp
// The clinic admits patients from 08:15 to 11:00, a 165-minute operating window.
```

Bad:

```csharp
/// <remarks>
/// Phase 8Q.6 fixed this after the owner found that the template ignored the model.
/// D-188 records the full investigation.
/// </remarks>
```

Good:

```csharp
/// <summary>
/// Renders an invalid row with a red border and an accessible reason.
/// </summary>
```

#### 2.2 Renames

- Rename every `Phase*` test file and test class to a domain name:
  `EngineRoutingTests`, `CalendarTests`, `ChiSquareTests`, `FittingTests`,
  `ConfigPanelValidationTests`, `PresetStoreTests`, `GuideTests`, etc.
- Rename phase-numbered helper classes, screenshot harnesses, and fixtures similarly.
- Keep renames in separate commits from content edits. Use `git mv` and update class
  names; do not change assertions in the rename commit.
- Scrub comments in `.axaml`, `.csproj`, `.sln`, `.json`, `.sh`, `.ps1`, `.py`,
  `.gitignore`, README, user manual, report, and `validation_report.txt`.

#### 2.3 Verification

Run a word-boundary scanner over the submission-scope folder for every pattern in
Section 6.2. Expected: zero hits. Review false positives manually; do not weaken the
scanner to hide real hits.

Build and test after each batch. Renames must not change logic.

**Gate:** scanner clean, build/tests green, diff reviewed for accidental logic changes.

---

### Phase 3 — Test audit and rewrite

**Goal:** every shipped test verifies a requirement or behavior with an independent
oracle, and would fail if the behavior were broken.

This is the highest-value phase. Do it after dead code and renames so effort is not
spent on tests of deleted code.

#### 3.1 Classification

For every test file/method, assign exactly one class:

| Class | Meaning | Action |
|---|---|---|
| Keep | Tests a stated requirement/behavior through a public or user-visible surface, with an independent expectation | Keep; scrub names/comments |
| Rename/regroup | Good behavior test with phase naming or poor grouping | Rename/regroup |
| Rewrite | Tests behavior but coupled to internals, weak assertion, tautological oracle, or asserts implementation detail | Rewrite against the requirement |
| Delete | Duplicate, obsolete requirement, private wiring with no requirement, or code removed | Delete with justification |
| Add | Requirement has no meaningful behavior test | Add |

Record the full table in `~/opd-cleanup/state/test-classification.md`. Every deletion
or changed expectation needs a one-line reason citing the requirement or theory.

#### 3.2 What counts as a requirement-level test

Acceptable:

- Public/behavioral surface: engine results, metrics, calendar, routing, validation
  issues, fitted parameters, chi-square results, CLI output, user-visible UI state and
  commands.
- Expected values derived independently: closed-form formulas (M/M/c, M/G/c, G/G/c),
  hand-computed small examples, fixtures with mathematically known properties, seeded
  statistical tests with tolerance tied to standard error.
- Failure messages that identify the broken requirement.
- Statistical tests that justify sample size and tolerance from distribution variance,
  not from tuning until green.
- UI tests that drive the same controls/commands a user does and assert observable
  outcomes: text, enabled/disabled state, error message, resulting state, rendered
  position/brush where visual behavior is the requirement.

Not acceptable:

- Expected value computed by calling the same production helper/formula under test.
- A screenshot treated as proof of behavior; screenshots are smoke/layout regression
  only.
- Reflection on property existence, private methods, internal members, or exact
  visual-tree/type assertions unless the requirement itself is an API/accessibility
  contract.
- "Property was set" when the requirement is "the user sees/gets X".
- Changing an expected value to match current output without checking the requirement.
- Golden numbers copied from a run with no independent derivation.

Concrete smells already spotted; verify and rework as appropriate:

- `Phase7DTests` asserts `typeof(ResultsPanelViewModel).GetProperty("ShowDataPreview")`
  is null — pure implementation-history assertion.
- `Phase8JTests` reflects on `SimulationParameters.ServiceDistribution`.
- `Phase9PUnitAxisTests` reflects over public/non-public members.
- `Phase8MChartTests` reflects to invoke a chart builder and asserts concrete
  LiveCharts series types.
- 55 test files inspect template/visual-tree/geometry internals; some are legitimate
  layout requirements, many are implementation-coupled.
- `InternalsVisibleTo` gives App tests access to internal members; remove where it
  masks behavior.

The test for each case: *if this internal detail changed while user-visible behavior
stayed correct, should the test fail?* If no, rewrite or delete.

#### 3.3 Non-vacuity / mutation checks

Use a targeted manual mutation matrix (recommended) or Stryker.NET where feasible.
Note: current Stryker.NET 5 requires the .NET 10 runtime; this machine has .NET 8 SDK
at planning time. Either install .NET 10 runtime separately (do not change the project
target) or use manual mutants. Do not commit tool configuration or output.

Minimum matrix:

- **Engine/routing:** remove stability refusal; change p_exit routing; wrong next-stage
  order; ignore seed; wrong exit/drain behavior; wrong calendar weekday mask or window
  endpoints; off-by-one horizon.
- **Statistics:** wrong Erlang-C/Wq formula; wrong chi-square df or bin clamping; wrong
  MLE formulas; wrong p_exit denominator; wrong bin edges.
- **Data validation/preprocess:** accept an invalid row; wrong inter-arrival/service
  time calculation; wrong dirty-row handling; wrong session-date ordering.
- **Config/UI:** Start enabled with missing/invalid field; fitted-vs-manual μ precedence
  broken; validation error not clearing; Clear All not resetting; preset auto-load on
  launch; widget preference not persisted; guide search/F1/Esc broken.

For each mutant:

1. Introduce the fault temporarily.
2. Run the targeted tests.
3. Confirm at least one requirement test fails.
4. Restore the code.
5. Confirm green again.
6. Record the result.

If no test fails, that is a coverage gap. Add or fix a test before moving on.

#### 3.4 App/GUI test strategy

Split App tests into:

1. **Behavior/workflow tests** (keep and strengthen): two configuration paths, start
   gating, validation/error banner, file upload/preview/validation, stage mismatch/sync,
   run flow, metrics/results, presets CRUD/import/export/no auto-restore, Help
   guide/search/F1/Esc, welcome/reset, widget customization/persistence, keyboard and
   accessibility where testable headlessly.
2. **Layout/accessibility contracts** (keep focused): scroll bounds, clipping, focus
   order/positions, contrast tokens, geometry only where the requirement is visual or
   accessible behavior.
3. **Screenshot tests** (39 files): reduce to a small smoke set, or keep a handful that
   assert render-without-crash and key geometry. They must not be evidence of
   correctness. Ensure they work in a fresh clone without a pre-existing `logs/` and do
   not write into shipped files. Do not keep dozens of duplicate phase screenshot
   harnesses.

Also check:

- test isolation: fresh headless session per collection, no static state pollution;
- no dependency on machine culture, timezone, fonts, or display;
- full suite twice on Linux, later Windows;
- final test counts taken from actual `dotnet test` output, not old docs.

#### 3.5 When a new test fails

Do not bend the test to the implementation. Decide:

- Requirement says X, code does Y → defect; log it with evidence and proposed fix; put
  it in the approval queue; do not fix inside the test batch.
- Requirement is ambiguous → ask.
- Test expectation was derived wrong → fix the test with a requirement citation.

**Gate:** requirement matrix covers every P0/P1 requirement or records an approved
limitation; every rewritten/deleted test justified; mutation matrix passed; full suite
green twice.

---

### Phase 4 — Approved defect and stale-claim fixes

**Goal:** fix real problems without contaminating cleanup commits.

1. Collect the defect queue from Phases 1–3. Known items include the inert global
   Service-distribution dropdown, stale report claims, and anything found during the
   audit.
2. Present a compact table to the owner: defect, evidence, proposed behavior fix, test
   that will prove it, risk.
3. After approval, one commit per defect:
   - add a failing requirement test first and show the failure;
   - fix the production defect;
   - confirm the test passes and the full gate is green.
4. Do not mix fixes with comment scrub or dead-code commits.

**Gate:** every approved defect fixed and covered; no unapproved behavior changes.

---

### Phase 5 — Documentation, manual, and report

**Goal:** the shipped documents are accurate, clean, and self-contained.

Only these documents ship:

1. **Short README.md** (fresh):
   - prerequisites (.NET 8 SDK, OS notes);
   - restore/build/test commands verified on Linux and Windows;
   - run App and CLI examples;
   - sample data location;
   - project structure;
   - no links to `AGENTS.md`, `PRD.md`, `DECISIONS.md`, or other internal docs.
2. **User manual** (rewrite only after feature freeze):
   - remove phase/D/FR/owner/agent references;
   - make every UI element and step match the final app;
   - verify `docs/USER_MANUAL.md` still compiles as the embedded resource and the
     drift-guard test passes.
3. **Printed report** (`report/PROJECT_REPORT.md`):
   - resolve `[[TBD: semester]]`, `[[TBD: date]]`, and owner-decision markers;
   - remove stale claims (token generator, manual placeholder, old test counts, old
     verification snapshot);
   - scrub process language and internal IDs; rewrite decision references as plain
     design rationale or report sections;
   - update all numbers from the final runs;
   - do not claim Windows, keyboard-only, or performance verification unless actually
     performed.
4. **`validation_report.txt`**:
   - verify it matches the final validation run;
   - remove process markers;
   - keep it only if still accurate and useful.

Internal docs stay out of the submission. Do not link to them from shipped documents.

**Gate:** README commands verified on both OS; user manual matches the app and passes
the drift test; report has no TBDs/stale claims/process markers; validation report
accurate.

---

### Phase 6 — Final gate and packaging

#### 6.1 Gate A: source branch

- Dead state: delete `bin/`, `obj/`, logs, test results, generated screenshots.
- Restore and build Release and Debug: zero warnings, zero errors.
- Full test suite Release and Debug: green twice; record exact counts.
- App smoke test on Linux and Windows: fresh launch, load sample, run both configuration
  paths, presets, guide.
- CLI smoke test.
- Secret/patient-data scan: no secrets, no real patient data, no local `appsettings.json`.
- Forbidden-marker scanner: zero hits over submission-scope files.
- File inventory review: only intended files.

#### 6.2 Gate B: submission folder assembly

Proposed layout (confirm before assembly):

```text
opd-simulator/
  README.md                    (fresh, short)
  OpdSimulator.sln
  global.json
  appsettings.template.json
  .gitignore
  src/                         (all four projects)
  tests/                       (all four test projects)
  samples/                     (sample CSV/XLSX used by docs/demo)
  scripts/                     (only scripts still needed)
  docs/USER_MANUAL.md          (required by embedded resource and guide)
  validation_report.txt        (if accurate)
  report/                      (only if the printed report is also supplied as source)
```

- No `AGENTS.md`, process docs, logs, `reference/`, `planning.md`, `bin/`, or `obj/`.
- `OpdSimulator.App.csproj` embeds `..\..\docs\USER_MANUAL.md`. Keep that file at that
  exact path in the submission folder or deliberately update the csproj and the drift
  test. The recommended path is to keep it.
- Copy the folder to a fresh location and verify dead-state build on Linux **and**
  Windows from that copy.
- **Only after explicit GO:** initialize a fresh git repo inside the clean folder, set
  the owner's author identity, make clean initial commit(s), push to the new GitHub
  repository, clone from GitHub, and run the dead-state gate again. Never push the old
  history.

---

## 6. Detailed rules

### 6.1 Dead-code rules

1. A candidate is not dead until checked against:
   - production references (app/CLI entry points);
   - tests (test-only is a candidate, not automatically dead);
   - XAML bindings and compiled bindings;
   - JSON serialization property names;
   - reflection and `nameof`;
   - scripts, sample generators, and docs;
   - public API expectations.
2. Public API deletion requires an owner-approved list.
3. Delete in small commits. After each commit, build and test.
4. Do not delete tests of deleted code until the requirement is confirmed obsolete or
   covered by a new requirement-level test.
5. Do not remove code merely because it has a process comment; clean the comment first.
6. If deletion changes behavior, stop and put it in the defect queue.
7. Remove unused packages only after confirming no code or test uses them.
8. Keep the solution buildable and the test suite green after every commit.

### 6.2 AI/process marker rules and scanner

Forbidden markers in shipped files:

- `D-###`, `B-###`;
- `FR-*`, `NFR-*` IDs;
- `Phase N`, `Phase 8K`, `9P`, etc.;
- owner, ruling, brief, agent, handoff, resume, session;
- Claude, ChatGPT, Codex, LLM, GPT, AI (word-boundary only);
- `CONTEXT`, `PRD`, `DECISIONS`, `AGENTS`, `TODO`, `PROGRESS`, `BLOCKERS`,
  `REQUIREMENTS`, `DEV_LAUNCH`, and similar internal doc names;
- dated journal entries (`20xx-xx-xx`) in comments;
- "verified on", "as of", "superseded by", "this session", "lessons learned";
- `§` references to internal docs;
- phase-numbered test file/class names.

Suggested scanner regexes (case-insensitive, word boundaries where noted):

```text
\bD-[0-9]{3}\b
\bB-[0-9]{3}\b
\b(?:FR|NFR)-[A-Z]+-[0-9]+\b
\bPhase\s+[0-9]+[A-Z]?\b
\b(?:owner|ruling|brief|agent|handoff|resume)\b
\b(?:Claude|ChatGPT|Codex|LLM|GPT)\b
\bAI\b
\b(?:CONTEXT|PRD|DECISIONS|AGENTS|TODO|PROGRESS|BLOCKERS|REQUIREMENTS|DEV_LAUNCH)\b
\b20[0-9]{2}-[0-9]{2}-[0-9]{2}\b
verified on|as of|superseded by|this session|lessons? learned
```

Do not use a naive `AI` substring match; it hits words like "wait" and "detail".
Use word boundaries and manually review every hit. The scanner must cover `.cs`,
`.axaml`, `.csproj`, `.sln`, `.json`, `.sh`, `.ps1`, `.py`, `.md`, `.txt`,
`.gitignore`, and test names.

### 6.3 Test-quality rules

1. Tests must be written from the requirement, not from the current implementation.
2. Expected values must be independent: formulas, hand calculations, known fixtures,
   or documented theoretical results. Never use the production helper under test to
   compute the expected value.
3. Statistical tolerances must be justified by variance/standard error and sample size,
   not tuned until the test passes.
4. UI tests must drive user-visible controls and assert user-observable outcomes.
5. Reflection, private access, and exact internal type assertions are allowed only when
   the requirement itself is an internal API/accessibility contract, and must be
   justified in the classification table.
6. Screenshot tests are smoke/layout regression, not correctness evidence.
7. Every changed expected value needs a requirement citation.
8. Every deleted test needs a reason: duplicate, obsolete requirement, code deleted, or
   replaced by a stronger test.
9. Run the suite twice; treat flakiness as a defect.
10. Mutation-check critical behavior before declaring the audit complete.

### 6.4 Defect handling

- Keep a queue in `~/opd-cleanup/state/defects-queue.md`.
- Each item: ID, file/line, observed behavior, requirement, proposed fix, test that will
  fail first, risk, approval status.
- Ask the owner once per batch, with a compact table. Do not fix unapproved items.
- Fix test-first in a separate commit. Confirm the test fails before the fix and passes
  after.
- Do not mix fixes with cleanup.

### 6.5 Git and commit rules

- One logical change per commit.
- Separate rename-only commits from comment/content commits.
- Conventional commit messages in plain language: `refactor: remove unused stage-sync
  events`, `docs: correct report verification numbers`, `test: rewrite engine routing
  tests around exit probability`.
- No `Phase`, `D-`, `owner`, `agent`, or session language in commit messages.
- Do not amend pushed commits, force-push, or rewrite history.
- Do not touch `.git` directly.
- Author must be the owner, not `Coding Agent`.
- Commit only when the full gate is green.

### 6.6 Documentation rules

- Shipped docs: README, user manual, report, validation report only.
- No internal doc links.
- No process language.
- All commands must be actually executed and verified; never write "should work".
- Report numbers must match the final gate.
- User manual must match the final UI.
- The embedded manual path must remain valid.

### 6.7 Packaging rules

- Build the submission folder from a clean export, not by copying the working repo
  wholesale.
- Exclude every process document, log, screenshot, reference doc, and build artifact.
- Include `docs/USER_MANUAL.md` because the build embeds it.
- Verify the folder on Linux and Windows before creating the fresh repo.
- Fresh repo only after explicit GO.
- After pushing, clone from the new repo and repeat the dead-state gate.

---

## 7. Prompt pack: layout, master rules, and batch prompts

Store all prompt files outside the repository. The executing agent should receive one
batch at a time, with a fresh context and the relevant state files. Do not use a single
giant prompt for the whole cleanup; it loses constraints and encourages unsafe test
rewrites.

### 7.1 Directory layout

```text
~/opd-cleanup/
  00-master-rules.md
  01-baseline-inventory.md
  02-dead-code-<module>.md
  03-comment-scrub-<module>.md
  04-test-audit-<domain>.md
  05-defect-fix.md
  06-final-docs.md
  07-final-gate-package.md
  state/
    baseline.md
    dead-code-candidates.md
    test-classification.md
    mutation-matrix.md
    defects-queue.md
    forbidden-scan.txt
    requirement-catalog.md
```

### 7.2 Master rules (paste at the top of every agent session)

```markdown
# Submission Cleanup — Master Rules (authoritative over repo AGENTS.md)

## Goal
Make the final submission look and behave like a polished student project:
no dead code, no AI/process residue, tests that verify requirements.

## Non-negotiable rules
1. BEHAVIOR FREEZE. Do not change production behavior. If a fix is needed,
   record it in state/defects-queue.md and ask. Never fix inside a cleanup commit.
2. TEST INTEGRITY. Never weaken, delete, or retune a test just to make it pass.
   Never copy current program output into an expected value. Every changed or
   removed test must cite the requirement or theory that justifies it.
3. ONE LOGICAL CHANGE PER COMMIT. Separate rename-only commits from content
   commits. Plain conventional commit messages. No Phase/D/owner/agent wording.
4. GATE EVERY BATCH:
   dotnet build -c Release  -> 0 warnings / 0 errors
   dotnet build -c Debug    -> 0 warnings / 0 errors
   dotnet test -c Release   -> all pass (report exact counts)
   dotnet test -c Debug     -> all pass
   Smoke-launch App/CLI when touched. Report exact results; do not claim
   success you did not observe.
5. NO NEW ARTIFACTS IN REPO. No notes, no reports, no screenshots, no logs,
   no bin/obj, no tool manifests committed. Work notes live in ~/opd-cleanup/state.
   Never modify anything inside .git.
6. IGNORE repo AGENTS.md process workflow (TODO/PROGRESS/DECISIONS updates).
   Do not edit internal process docs.
7. SCOPE LOCK. Touch only files listed in this batch. Do not refactor or
   reformat adjacent code. Record out-of-scope findings and stop there.
8. STOP AND ASK when:
   - baseline is not green;
   - deletion candidate may be used by XAML binding, JSON serialization,
     reflection, scripts, or public API;
   - behavior change or requirement ambiguity appears;
   - a test conflicts with a requirement;
   - scope would exceed the listed files.
9. OUTPUT: files changed; classification table; tests added/renamed/rewritten/
   deleted with reasons; gate output; findings awaiting approval; next batch.
```

### 7.3 Reusable batch prompt template

```markdown
You are executing batch <ID> of the OPD submission cleanup.

Read first:
- ~/opd-cleanup/00-master-rules.md
- ~/opd-cleanup/state/baseline.md
- <batch-specific input files>

Repository / branch: <path> / <branch>
Precondition: working tree clean; baseline gate green.
Scope (only these files/directories): <list>

Objective:
<one paragraph describing exactly what this batch does and does not do>

Method:
<numbered steps specific to dead code / comment scrub / test audit>

Verification:
- <scanner command / expected zero hits>
- <build/test commands>
- <smoke test>

Stop and ask if:
- <batch-specific risk conditions>

Return:
- summary table of files changed
- tests affected + reason per test
- exact gate results (warnings/errors/pass counts)
- findings for user approval
- proposed next batch
```

### 7.4 Batch-specific prompt rules

**Baseline/inventory prompt (read-only):**
May run builds/tests but no edits. Returns counts, existing failures/flakes, dead-code
candidates, forbidden-marker inventory, test file list, requirement catalog draft.

**Dead-code batch prompt:**
Requires candidate list → risk check (XAML/serialization/reflection/public API) → owner
approval for public items → delete → commit → gate. Explicitly: “Do not delete public
APIs without an approved list; do not delete a test just because its code was deleted
without confirming the requirement is obsolete or covered elsewhere.”

**Comment-scrub batch prompt:**
“Change comments, XML docs, and specified test class/file names only. Do not touch code
logic, strings, identifiers (except the renames specified), or formatting. Run the
forbidden-marker scanner and report zero hits. Do not update internal docs.”

**Test-audit batch prompt:**
“First produce a classification table (Keep/Rename/Regroup/Rewrite/Delete/Add) for the
scoped test files. Do not write rewrites until the classification is reviewed. Expected
values must come from the requirement catalogue, closed-form formulas, or hand-derived
examples — never from production helpers.” For each rewrite: cite the requirement, show
old vs new assertion rationale, and mutation-check at least one representative fault
for the module.

**Defect-fix prompt:**
“Only defects explicitly approved. Write the failing requirement test first, show the
failure output, then fix, show the pass, run the full gate, separate commit.”

**Final docs prompt:**
“User-manual rewrite only if feature freeze is confirmed. Build the App after editing
the manual to verify the embedded resource and drift test. Report numbers must be
copied from the latest actual gate output.”

**Final gate/packaging prompt:**
“Read-only verification except building the clean folder; do not create the fresh GitHub
repo until the owner explicitly says GO.”

### 7.5 Batching and parallelism

- One batch is roughly one module/domain (Core engine, Data fitting, Data
  loader/validation, CLI, App config, App input/results, App guide/presets, App tests)
  and at most about 15–20 files for edit batches.
- Read-only inventories may run in parallel (dead-code scan, test classification,
  marker scan). Edit batches should run sequentially or in disjoint worktrees merged
  one at a time with full gates. Do not let two agents edit the same project
  simultaneously.
- Use fresh context per batch and pass the inventory files as the handoff.

---

## 8. Five-day schedule and priority cuts

Assuming feature freeze happens before Day 1:

| Day | Work |
|---|---|
| Day 1 | Baseline gate (Release/Debug, double run, record flakes), backup/tag/branch, full inventory, requirement catalog. Dead-code removal: Core + Data + CLI. |
| Day 2 | Dead-code removal: App (with owner approval list). Comment scrub + `Phase*` file/class renames across all projects (rename commit then content commit). Scanner zero hits. |
| Day 3 | Test audit: Core, Data, CLI. Classification table → rewrite weak/tautological/implementation-coupled tests → mutation matrix for engine/stats/data. Start App behavior-test audit. |
| Day 4 | Finish App test audit (behavior workflows + reduce screenshot set); review defect queue with owner; fix approved defects test-first; final docs: short README, report update, user manual rewrite if final, validation report. |
| Day 5 | Full dead-state gate on Linux and Windows, double test run, App/CLI smoke, forbidden-marker scan, report numbers sync, assemble submission folder, verify from clean copy. Create fresh repo only on explicit GO. Buffer. |

If time slips, priority order:

- **P0 (must ship):** no AI/process markers in submitted files; safe dead-code removal;
  Core/Data/CLI tests genuinely requirement-based; approved correctness fixes; accurate
  report; Linux + Windows dead-state gate green.
- **P1:** App behavior-test rewrite; mutation matrix for critical paths; screenshot test
  reduction; README/manual final polish.
- **P2:** exhaustive mutation score, cosmetic test consolidation, optional extra docs.

Core/Data/CLI correctness matters more for the viva than perfect App test
consolidation. Do not sacrifice the final gate for cosmetic cleanup.

---

## 9. Risk register and stop conditions

| Risk | Mitigation | Stop condition |
|---|---|---|
| Other agents still working | Wait for feature freeze; cleanup last | Any active branch/agent can still push |
| Baseline red/flaky | Fix or isolate flake before editing | Full suite not green twice |
| Dead code used via XAML/serialization/reflection | Manual risk check + approval list | Candidate has invisible-use risk |
| Test rewritten to match bug | Requirement oracle + mutation checks; never tune to output | Expected value changed without citation |
| Behavior changed accidentally | Behavior freeze; separate defect commits; full gate | Any test/behavior difference unexplained |
| AI evidence reintroduced | Master rules; scanner; no process docs | Scanner finds forbidden marker |
| Manual rewrite before feature freeze | Defer manual; only final phase | Features not frozen |
| Fresh repo created too early | Explicit GO gate | No owner GO |
| Submission folder includes process docs | Explicit inventory + clean export | Any excluded file present |
| Report claims stale/false | Recompute from final gate; owner review | TBD or unverified claim remains |
| Embedded manual breaks build | Keep `docs/USER_MANUAL.md` path; run drift test | App build/test fails |
| Time overrun | P0/P1/P2 cuts; daily checkpoint | Day 5 gate at risk |

Additional stop conditions:

- A cleanup change would require changing production behavior.
- A test failure reveals a requirement conflict.
- A public API deletion has unclear external use.
- A file is generated, ignored, or outside the submission scope.
- The full suite cannot be made green without weakening tests.

When stopped, record the issue, the evidence, and the proposed options; ask the owner;
do not proceed on assumption.

---

## 10. Confirmed assumptions

These were confirmed by the owner and are restated here so the executing agent does not
re-litigate them:

1. The submission folder contains only code, tests, samples, needed scripts, the short
   README, `docs/USER_MANUAL.md`, and the printed report separately (report source
   optional). No other docs.
2. All other agents are finished, merged, and stopped before cleanup edits begin.
3. The user manual rewrite waits until features are frozen; the current manual remains
   buildable meanwhile.
4. The fresh GitHub repository is created only after explicit owner instruction and
   after both-OS dead-state verification.
5. The old repository, docs, branches, and history remain local/private as backup and
   are never pushed to the new repository.
6. Both Linux and Windows are available for final verification; the presentation OS is
   not fixed.
7. Up to five days are available; Core/Data/CLI correctness and the final gate take
   priority over App test cosmetics.
8. `AGENTS.md` process rules are suspended during cleanup; no process docs are updated
   or created in the repo.

---

## 11. Execution checklist

Use this as the day-by-day control sheet. Every item must be explicitly checked and
evidenced; do not mark an item done because it "should" work.

### Before starting

- [ ] Owner confirms feature freeze and integration commit.
- [ ] No other agent is working on the repo.
- [ ] Backup bundle and tar archive created outside the repo.
- [ ] Baseline commit tagged.
- [ ] Cleanup branch created from the frozen commit.
- [ ] Baseline Release + Debug build and tests run twice; results recorded.
- [ ] Existing flakes identified and fixed/isolated.
- [ ] `~/opd-cleanup/` prompt/state directory created.
- [ ] Owner has seen the inventory and approved the scope.

### Phase 1 — Dead code

- [ ] Candidate inventory complete with invisible-use risk checks.
- [ ] Public API approval list reviewed by owner.
- [ ] Core dead code removed; gate green.
- [ ] Data dead code removed; gate green.
- [ ] CLI dead code removed; gate green.
- [ ] App dead code removed; gate green.
- [ ] Scripts/assets reviewed; gate green.
- [ ] No behavior changes; defects queued.

### Phase 2 — Comments and renames

- [ ] All `Phase*` test files/classes renamed in separate commits.
- [ ] Comments/XML docs scrubbed in src.
- [ ] Comments scrubbed in tests.
- [ ] Comments scrubbed in XAML/csproj/sln/scripts/.gitignore.
- [ ] README/report/manual/validation report scanned.
- [ ] Forbidden-marker scanner zero hits.
- [ ] Build/tests green.

### Phase 3 — Tests

- [ ] Requirement catalog complete with priorities.
- [ ] Test classification table complete.
- [ ] Core tests rewritten/added; mutation matrix passed.
- [ ] Data tests rewritten/added; mutation matrix passed.
- [ ] CLI tests rewritten/added; mutation matrix passed.
- [ ] App behavior tests rewritten/added.
- [ ] Screenshot tests reduced/stabilized.
- [ ] No test tuned to implementation; every changed expectation justified.
- [ ] Full suite green twice.

### Phase 4 — Defects

- [ ] Defect queue reviewed with owner.
- [ ] Approved defects fixed test-first in separate commits.
- [ ] Full gate green after each fix.
- [ ] No unapproved behavior changes.

### Phase 5 — Docs

- [ ] Short README written and commands verified on Linux and Windows.
- [ ] User manual rewritten after feature freeze.
- [ ] Embedded manual resource builds; drift test passes.
- [ ] Report TBDs resolved; stale claims corrected; numbers updated.
- [ ] Report scrubbed of process language.
- [ ] Validation report accurate and clean.
- [ ] No links to internal docs from shipped docs.

### Phase 6 — Final gate

- [ ] `bin/`/`obj/`/logs/test results removed.
- [ ] Release build: 0 warnings, 0 errors.
- [ ] Debug build: 0 warnings, 0 errors.
- [ ] Release tests: all pass, exact count recorded.
- [ ] Debug tests: all pass, exact count recorded.
- [ ] App smoke test on Linux.
- [ ] App smoke test on Windows.
- [ ] CLI smoke test.
- [ ] Secret/patient-data scan clean.
- [ ] Forbidden-marker scan zero hits.
- [ ] Submission folder assembled and inventoried.
- [ ] Fresh-copy dead-state build on Linux and Windows.
- [ ] Fresh GitHub repo created only after explicit GO.
- [ ] Clone from new repo passes dead-state gate again.
- [ ] Owner has final evidence package.

---

## 12. Final note to the executing agent

The goal is not to make the project look smaller or to erase the owner's work. The goal
is to remove the scaffolding that helped build it, so what remains is the project
itself: readable code, honest tests, accurate documentation, and a build that works from
a clean machine. When in doubt, stop and ask. A green gate that was achieved by
weakening a test is worse than a red gate that tells the truth.
