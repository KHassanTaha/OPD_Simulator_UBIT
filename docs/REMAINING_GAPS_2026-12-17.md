# Remaining Gaps & Requirements — 2026-12-17

**Date:** 2026-12-17
**Branch:** `feat/phase-6-guide-presets` (HEAD `946f733`, Phase 6 complete)
**Sources:** `docs/REQUIREMENTS.md` (synced with PRD v1.17.6), `docs/TODO.md`,
`docs/BLOCKERS.md`, `docs/DEV_LAUNCH.md`, `docs/USER_MANUAL.md`, `planning.md`.
**Scope:** every open (`[ ]` / `[~]`) row in the traceability matrix, plus the
smaller project gaps recorded in the TODO polish backlog and the docs/tooling
backlog. Delivered branches awaiting owner review are listed only as context.
This register does not change any requirement status.

Branch caveat: the matrix on this branch does not include `FR-UI-44` (owned by
`feat/theory-tab`) or any status changes made only on `feat/queue-chart-operating-time`
(8Y) and `feat/wait-histogram-bins` (8Z).

---

## At a glance

| Category | Count / state |
|---|---|
| Matrix `[~]` IN PROGRESS | 10 (FR-UI-2, 7, 15, 17, 22, 38; FR-SIM-10, 12; FR-STAT-2, 4) |
| Matrix `[ ]` TODO | 12 (FR-UI-13; FR-DATA-10; FR-VAL-5; FR-TOKEN-1/2/3; NFR-3/5/7/8/9/10) |
| Unbuilt features | 3 areas (Token Generator; Clear All confirmation + Undo; optional per-server columns) |
| Verification-only gaps | keyboard acceptance (B-007), §18 click-throughs, edge-case tests, live-region announcements |
| Docs / tooling gaps | Phase 8 docs pass; 2 manual sections; traceability script; GitHub Actions CI; polish/cleanup rows |
| Owner-blocked items | B-012 (32 unreviewed frames), B-007 (keyboard pass), B-006 (Windows dead state), B-001/2/3 (clinical assumptions), 7-branch review queue |

---

## 1. Open functional requirements (build work)

| ID | Status | What remains | Where recorded |
|---|---|---|---|
| **FR-UI-13** | `[ ]` | Clear All with confirmation dialog + Undo toast. Today Reset is instant + toast; confirmation and Undo were deferred (Phase 5c.4 added a confirming dialog for Reset — reconcile whether this row is now partly done). | REQUIREMENTS row; TODO "Layout" row 180 |
| **FR-UI-22** | `[~]` | Declarations + conversion are implemented (Phase 7A); results-panel captions that display a rate still do not show the user's chosen time unit. | REQUIREMENTS row; TODO "Phase 8D polish" row 122 |
| **FR-DATA-10** | `[ ]` | Optional per-server columns with graceful degradation — loader does not parse per-server IDs yet. | REQUIREMENTS row; TODO legacy row 297 "Loader: parse optional server-ID columns for historical validation only" |
| **FR-VAL-5** | `[ ]` | (Stretch) N replications + confidence intervals — not started. | REQUIREMENTS row |
| **FR-TOKEN-1** | `[ ]` | Designed for from day 1, built last; placeholder tab removed in Phase 8X (D-221), no UI surface. | REQUIREMENTS row; TODO "Implement token generator tab (LAST)" |
| **FR-TOKEN-2** | `[ ]` | Sequential token + estimated wait — not built. | REQUIREMENTS row |
| **FR-TOKEN-3** | `[ ]` | Separate Token Generator tab with UI flourish — tab returns when the feature is built. | REQUIREMENTS row; PRD v1.16.3 note |

> The Token Generator is the one major unbuilt feature; no implementation brief
> exists for it in `planning.md` yet. The remaining numbered phase briefs
> (9P, 8Y, 8Z, 9A, 9C) are all delivered on branches awaiting merge, and
> Phase 6 (guide + presets) is complete.

---

## 2. Verification and traceability gaps (behaviour exists or is partial)

| ID | Status | What remains |
|---|---|---|
| **FR-UI-2** | `[~]` | Validation edge-case test rows outstanding: empty required, out-of-range, malformed file, missing dropdown selection. |
| **FR-UI-7** | `[~]` | Start is a completeness gate with a naming banner (D-128); dimmed/tooltip audit of the remaining disabled controls is pending. |
| **FR-UI-15** | `[~]` | Full Tab navigation: focus order, Shift+Tab reversal, visible focus indicator, Escape focus return — §16.8 keyboard-only pass required (owner, **B-007**). |
| **FR-UI-17** | `[~]` | Live-region screen-reader announcements; `ValidatedField` itself has no test yet (the data-preview invalid-row treatment is covered by `DataPreviewInvalidRowTests`); focus moves to first invalid field on submit is still an unchecked TODO row. |
| **FR-UI-38** | `[~]` | Per-session totals table is implemented and tested (`Phase8T2SessionMetricsTests`), but the §18 click-through has not been recorded. |
| **FR-SIM-12** | `[~]` | Operating-session day count implemented and tested (`Phase8TTests`, `Phase8T1CaptionTests`); §18 click-through not recorded. |
| **FR-SIM-10** | `[~]` | Internal minutes + `FormatClock` exist; confirm the UI clock-time display and update the row (the trace table prints clocks). |
| **FR-STAT-2** | `[~]` | Matrix says user-selectable α is pending, but the Parameters section already has a significance-level selector (Phase 5d.2, D-113) — reconcile the row or finish the gap. |
| **FR-STAT-4** | `[~]` | Matrix says the O/E table is M5-pending, but Phase 6c.3 renders observed-vs-expected chi-square bars in the Input tab — reconcile the row. |
| **NFR-3** | `[ ]` | No recorded benchmark for "4,000 patients / 30 days in <3s". |
| **NFR-5** | `[ ]` | Stack requirement (.NET 8, Avalonia, MathNet, ClosedXML, CsvHelper) is met in code but the matrix row is unfilled. |
| **NFR-7** | `[ ]` | Accessibility baseline — keyboard (B-007), contrast audit, and reduced-motion handling (unchecked TODO row) are not signed off. |
| **NFR-8** | `[ ]` | Consistency via one theme file and reusable controls — implemented in practice, but the matrix row is unfilled. |
| **NFR-9** | `[ ]` | Preset portability across installs/platforms — FR-UI-19 now delivers ApplicationData storage and export/import; fill the matrix row or verify portability. |
| **NFR-10** | `[ ]` | Data preview performance (10k rows virtualised, sort <200 ms) — tests were recorded during M5-B/FR-UI-20; the matrix row is unfilled. |

---

## 3. UI polish and deferred backlog (TODO.md)

| Item | What remains |
|---|---|
| Welcome card fade-out | Fade-out on "Start Calculation" click (≤ 300 ms) deferred; card swaps instantly. |
| Welcome card keyboard dismissal | Tab + Enter dismissal not implemented. |
| "Clear All" confirmation + Undo | Reset is instant + toast; confirmation/Undo deferred (overlaps FR-UI-13; reconcile). |
| Focus to first invalid field on submit | Unchecked validation row. |
| Screen-reader live regions | Unchecked validation row (overlaps FR-17). |
| Shift+Tab / focus indicator / reduced motion | Unchecked accessibility rows (overlaps FR-UI-15 / NFR-7). |
| Global "Service distribution" dropdown | **Owner decision required**: the Model-section dropdown no longer affects the run (only the Input-tab charts). Options in TODO: remove it, relabel it as the default for new stages and write through to `DefaultStageServiceFamily`, or document it as chart-only. |
| Unify μ entry | Two μ entry surfaces still coexist (fit-mode comma list and per-stage fields, fitted-wins precedence); decide one canonical input path. |
| 5d.1 Start-contract retirement | Document the D-128 supersession wherever the coordinator's runtime μ refusal is next touched; the refusal is GUI-unreachable. |
| Deep-dive D-128 documentation | Deep-dive chapters 10, 15, 16 must record the 5d.1 supersession — owner will point at the deep-dive file. |
| Orphaned commands | Remove `SyncStagesRequested` / `KeepStageMismatchRequested` from `ConfigPanelViewModel` if nothing consumes them. |
| 8F.1 accent override | Accent pin lives in code (`App.PinSystemAccentToBrand`), not XAML; consider a startup assertion/log that the accent resolved to the brand green. |
| `Phase7DScreenshots` flake | Align its frame-capture harness with `HeadlessScreenshot.Capture` and re-run the suite twice. |
| Test-suite parallelisation | Revisit per-collection isolation if `App.Tests` grows past ~2 minutes. |
| Steady-state hint | Consider a hint in the Analytical validation widget naming the horizon that unlocks it — deferred. |
| Trace widget virtualization | Looks superseded by the virtualised event-trace table (FR-UI-39, 8T.4) — reconcile/close rather than implement. |

---

## 4. Documentation, tooling and process gaps

| Item | What remains |
|---|---|
| **Phase 8 — final docs pass** (TODO line 110) | DEV_LAUNCH fully re-verified from a dead state, USER_MANUAL rewrite, REQUIREMENTS re-derived, VIVA_ANSWERS, DECISIONS. |
| USER_MANUAL sections | Add "Verifying Your Uploaded Data" and "Starting from Empty" (TODO Docs rows 259–260). |
| `scripts/verify-traceability.sh` | Orphan check (`[x]` matrix rows without Source/Test) referenced by REQUIREMENTS Update Protocol — not created. |
| GitHub Actions CI | No `.github/` directory exists: create `.github/workflows/ci.yml` (ubuntu-latest + windows-latest: restore → build `--no-restore -c Release` → test `--no-build -c Release`), add README badge once green (AGENTS §11.8). |
| README / USER_MANUAL polish | Final README + manual polish row still unchecked. |
| Demo checklist | `docs/DEV_LAUNCH.md` §10 already contains a "Demo-Day Checklist" with subsections; reconcile the old TODO row and rename if a literal `DEMO_CHECKLIST` section is required. |

### Stale tracker rows to reconcile (not new work)

These unchecked legacy rows appear delivered already and should be closed or
re-scoped during the docs pass rather than implemented again:

- TODO rows 272, 273, 290, 291, 292, 295, 296, 298, 299, 309, 311, 313, 315,
  317, 319: statistics collector, per-stage ρ display, parameter-mode toggle,
  3-stage network, clinic calendar, per-stage utilisation/imbalance, UI build,
  `validation_report.txt`, CI, logging sinks (the error-only sink exists in
  `Program.cs`), log-level discipline. Each needs verification and a status
  change, not a rebuild.
- **TODO line 17:** Phase 8Y still reads `[-] CANCELLED` (D-252), but D-253
  reversed that and 8Y is delivered on `feat/queue-chart-operating-time`.
- **REQUIREMENTS FR-SIM-8:** its status text still says the "not-counted half
  is `[ ]` — FR-SIM-12" while FR-SIM-12 is implemented/tested and `[~]` only
  for the missing §18 record.
- **REQUIREMENTS coverage block:** counts are 102 rows / 80 `[x]` / 10 `[~]` /
  12 `[ ]`, but rows owned only by other branches (`FR-UI-44`) are excluded
  by design.

---

## 5. Owner-blocked items (cannot be closed by the agent)

| Blocker | What is needed |
|---|---|
| **B-012** | Visual review of **32** unreviewed headless frames in `logs/screenshots/`, starting with the two new Phase 6 frames: `phase-6-guide.png`, `phase-6-presets.png`. This host has no image input (D-089). |
| **B-007** | Keyboard-only acceptance pass in the live app (AGENTS §16.8), plus the welcome-card keyboard dismissal. Also gates Phase 2 and Phase 7 acceptance rows. |
| **B-006** | Windows dead-state build + run verification, or a ruling that green `windows-latest` CI is sufficient. |
| **B-001 / B-002 / B-003** | Confirm the daily patient cap with clinic management; confirm the 08:15 arrival start with real data; confirm "first distribution" = inter-arrival with the professor. |
| **Seven-branch review queue** | Owner review/merge (no PRs/merges by the agent): `feat/foundation-unit-and-authority` (9P), `feat/wait-histogram-bins` (8Z), `feat/queue-chart-operating-time` (8Y), `feat/theory-tab` (9Q), `feat/panel-relevance` (9A), `feat/run-follows-data` (9C), `feat/phase-6-guide-presets` (Phase 6). |

---

## 6. Context: delivered, not removed from the backlog

The following phases are already implemented on branches awaiting review and
are **not** remaining implementation work:

- **9P** — one unit axis, one μ resolver, one ρ topology, one honest Start gate.
- **8Y** — queue-length chart operating-time axis + session drain tail.
- **8Z** — waiting-time histogram bins, axes, censored/unfinished waits.
- **9Q** — Theory tab (including FR-UI-44 mean-wise display).
- **9A** — configuration-panel relevance (FR-UI-45…48).
- **9C** — run follows uploaded data with disclosed overrides (FR-UI-49).
- **Phase 6** — in-program guide (FR-UI-18, D-266) and preset system (FR-UI-19,
  D-267), committed `946f733` on `feat/phase-6-guide-presets`.

No further named implementation-phase brief exists in `planning.md` after
these; the next build work is owner-directed (Token Generator or the selected
polish items above).
