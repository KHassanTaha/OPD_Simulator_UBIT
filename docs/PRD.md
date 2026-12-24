# Product Requirements Document – OPD Clinic Queue Simulator

**Version:** v1.19.0
**Date:** 2026-12-22
**Author:** Taha Hassan
**Course:** Simulation & Modelling
**Master document:** Yes. `REQUIREMENTS.md` is derived from this file.
**Change History:** See §10.

---

## 1. Overview

A desktop application simulating patient flow through an OPD clinic with a
3-stage serial queueing network. The user configures the model, uploads
historical data, runs a discrete-event simulation, and views validation
results — all through a modern cross-platform UI.

**Goal:** A transparent, data-driven, statistically validated simulator
that the author can fully explain in a viva.

---

## 2. Problem Statement

Simulate the following process:

1. **Reception** – 1 server, single FIFO queue (token issuance).
2. **Screening** – 2 servers, single FIFO queue.
3. **Doctor Consultation** – 3 servers, single FIFO queue (only for
   patients not exited after Screening).

After Screening, a patient exits with probability `p_exit` (empirically
estimated) or proceeds to Doctor consultation.

**The simulator must:**
- Load real patient data (Excel) and fit distributions.
- Accept user-configurable server counts and distributions.
- Run discrete-event simulation over user-chosen time horizons.
- Report per-stage performance metrics.
- Perform chi-square goodness-of-fit and validate against analytical M/M/c.
- Show every calculation step in a traceable event log.
- Refuse to run unstable configurations.
- Support both "rate-wise" and "mean-wise" parameter input.
- Show fitted vs. manually entered λ for comparison.
- Provide a token generator (built last, but designed for from day 1).

---

## 3. Goals & Objectives

- Model a multi-stage queueing network correctly.
- Implement data-driven input modelling (MLE fitting + chi-square).
- Learn and demonstrate DES internals (FEL, event handling, routing).
- Produce a UI usable by a non-programmer.
- Pass viva with complete understanding of every component.

---

## 4. Scope

### 4.1 In Scope

**Process:**
- 3-stage serial network: Reception (1) → Screening (2) → Doctor (3).
- Probabilistic exit after Screening (via `p_exit`).

**Data:**
- Upload `.xlsx` (primary) or `.csv` (fallback).
- Columns: `arrival_time`, per-stage `<stage>_start` / `<stage>_end`,
  and `departure_stage`.
- One row per patient.
- Rate-wise **or** mean-wise parameter interpretation (user-selected via toggle).

**Model Configuration:**
- Per-stage server count (defaults: 1, 2, 3).
- Per-stage service distribution (initially shared; per-stage enabled as new data arrives).
- Inter-arrival distribution selection.
- Manual λ override (with fitted distribution shown alongside).

**Time:**
- t = 0 anchored to arrival generation start (currently 8:15 AM).
- UI displays real clock time.
- Single-day **or** multi-day run modes (user-selectable).
- The requested number of days counts **operating sessions**: closed days (Fri, Sun) are skipped instantly and are **not** counted, so `Days = 4` from a Saturday start covers Sat, Mon, Tue, Wed. _(Owner ruling 2026-10-04, D-199.)_
- A day ends when all patients within the cap are served.

**Statistics:**
- Chi-square goodness-of-fit (default α = 5%, user-selectable).
- Auto bin count.
- p-value displayed.
- Automatic comparison against analytical M/M/c results (where applicable).
- Simulated per-server utilisation + stage-level mean (stage-level = mean of per-server); imbalance flag when max − min > 0.15 (historical included when server-ID columns present).
- Charts (LiveCharts2): histogram + fitted PDF, chi-square observed/expected bars, per-server utilisation bars (P2: queue length over time, waiting-time histogram).

**UI:**
- Left panel: configuration.
- Right panel: results (metrics table, chi-square output, event log).
- Separate tab: token generator (built last).

**Validation:**
- Refuse to run if ρ ≥ 1 at any stage.
- Hard assertion: 0 ≤ utilisation ≤ 1.
- Reproducibility via random seed (default 42, user-editable).

### 4.2 Out of Scope

- Priority queues (all FIFO).
- Staff breaks or shift changes.
- Dynamic routing based on patient characteristics.
- Balking, reneging, patient abandonment (may be added if course requires).
- Erlang and Weibull distributions (not covered by professor).
- Deep learning or ML components.

### 4.3 Modelled Implicitly (Real-World Observations)

- Patient cap of ~80–100/day — observed average, not enforced as a hard
  constraint unless the user configures it. Default: configurable, blank = no cap.

---

## 5. Functional Requirements

### 5.1 User Interface

**FR-UI-1 (Layout)**
- Left panel:
  - Parameter input mode toggle: **Rate-wise** / **Mean-wise**
  - Dropdown: inter-arrival distribution
  - Dropdown: service distribution
  - Numeric inputs: servers per stage (Reception, Screening, Doctor)
  - Numeric input: manual λ (optional; if entered, disables auto-fit for λ but fitting still runs for comparison)
  - Button: Upload Data (`.xlsx`, `.csv`)
  - Dropdown: time horizon (15 min, 1 hour, 1 day, 1 week, 1 month, custom days)
  - Dropdown: run mode (**Single day** / **Multi-day**)
  - _Semantics ([VERIFIED] — owner clarification, 2026-09-13): run mode = **structure**, horizon = **span**. Single-day → horizon trims how much of that day runs (15 min / 1 hour / full day). Multi-day → horizon selects 1 week / 1 month / custom days; closed days (Fri, Sun) are skipped; the daily cap resets each day._
  - Numeric input: Random seed (default 42)
  - Numeric input: daily patient cap (default blank = uncapped)
  - Button: Run Simulation
- Right panel:
  - Performance metrics table (per stage)
  - Chi-square results (fitted + manual side-by-side if applicable)
  - Scrollable event log
- Tabs: Simulation | Input | Theory | Help | About *(the Token Generator placeholder tab was removed in Phase 8X, D-221; FR-TOKEN remains planned work. Theory was added between Input and Help in Phase 9Q, D-246)*

**FR-UI-2 (Input Validation)**
- Positive integers for servers, cap, seed.
- File upload accepts `.xlsx` and `.csv`.
- Data type mismatch (rate vs. mean) triggers a warning with option to reinterpret or reupload.
- Clear error messages for invalid input.

**FR-UI-3 (Responsiveness)**
- Simulation runs on a background thread.
- Progress bar / status message during run.
- UI remains interactive.

**FR-UI-4 (Charts / Visual Output)** _(Phase 8Z [UPDATED], D-224 — waiting-time histogram only)_
The results panel SHALL display the following charts using LiveCharts2:
- Histogram of inter-arrival times with fitted PDF overlaid.
- Histogram of service times per stage with fitted PDF overlaid.
- Chi-square observed vs expected frequencies (bar chart).
- Per-server utilisation bar chart per stage.
- (P2) Queue length over time (line chart).
- (P2) Waiting time distribution histogram. The waiting-time histogram SHALL render one selected stage at a time with: a dedicated bar labelled `0` for exact-zero waits; up to ten fixed-width positive bins chosen from the ladder `{0.5, 1, 2, 5, 10, 15, 30, 60}` minutes so the 95th percentile fits; and a final overflow bar (`> N`) emitted only when non-zero. No wait sample may be dropped from the counts. Both axes SHALL be named (`Waiting time (minutes)` / `Patients per bin`), the linear Y SHALL use integer ticks, and the log mode SHALL name its axis and state in the caption that empty bins are hidden. Waits still in progress when a run stops early (censored waits) SHALL be included in the bars but disclosed separately from completed waits in the caption; every GUI run drains fully, so this note only appears for early-stopped runs (D-224).

Charts are rendered after a simulation run and updated when the user re-runs with different parameters. Charts are a presentation layer only — they must not be required for the simulation engine to produce metrics.

**FR-UI-5 (Welcome / Landing Panel)**
On first launch, the right-hand results panel SHALL display a welcome card containing:
- University of Karachi logo (green variant)
- Department of Computer Science (UBIT) logo
- Course name and course code
- Group member names
- Professor name: Dr. Shaista Rais

The welcome card SHALL remain visible until the user clicks the "Start Calculation" button on the left configuration panel. On click, the card fades out (≤ 300 ms) and is replaced by the metrics/results view. The card is not shown again during the same session unless the app is restarted.

The card is defined in `Views/WelcomeCard.axaml` with its view model in `ViewModels/WelcomeCardViewModel.cs`. Course info, member names, and professor name come from a single `CourseInfo.cs` constants file so they can be updated in one place.

**FR-UI-6 (Labelled Dropdowns)** `[UPDATED 2026-11-11 — Phase 8X, D-218. Previous state: every dropdown was a custom-built "SearchableDropdown" with type-to-filter, a "×" clear button, and a "no matches" empty state (v1.9, D-080). New state: every dropdown is the standard prebuilt ComboBox (Avalonia built-in, wrapped in `Controls/DropdownField.axaml`), opened by click or Alt+Down, navigated with Up/Down, committed with Enter, closed with Escape — the interaction every desktop user already knows. The type-to-filter, "×" clear, and "no matches" clauses were **dropped by owner request** ("use something prebuilt from a reputable library for better usability"); they were the reason the control had to be custom in the first place, and a standard ComboBox is the more familiar, more maintainable control. Every dropdown keeps its persistent label, placeholder, tooltip, and "?" help anchor.]`
Every dropdown SHALL:
- Be a prebuilt, platform-standard ComboBox (not a custom control)
- Open on click or keyboard, navigate with Up/Down, commit with Enter/Space, close with Escape
- Carry a persistent visible label, a format-demonstrating placeholder, a hover tooltip (FR-UI-8), and a "?" help anchor where the concept needs explanation

Applies to: distribution selectors, time horizon, run mode, start day, trace level, fitting unit, session selector, and any future dropdown.

**FR-UI-7 (Disabled Field Treatment)**
Disabled inputs SHALL be visually dimmed (reduced opacity, muted text colour, disabled cursor). Each disabled field SHALL have a tooltip explaining WHY it is disabled and WHAT the user must do to enable it. Never leave a disabled field without an explanation.

**FR-UI-8 (Hover Tooltips)**
Every interactive control (buttons, dropdowns, numeric inputs, checkboxes, tabs) SHALL have a hover tooltip that states what it does in ≤ 120 characters. Tooltips appear after a 500 ms hover delay. Longer explanations (rationale, constraints) live in a separate "?" info icon next to the control.

**FR-UI-9 (Accessibility Feedback)** `[UPDATED 2026-11-11 — Phase 8X, D-220. Previous state: the summary banner was always rendered, so a fresh launch showed "Cannot start: upload a usable data file…" before the user had interacted. New state: the banner is silent on launch and appears only after the user's first click or keystroke inside the configuration panel. The Start button remains gated exactly as before; only the unsolicited message is deferred. Detection uses tunnelled pointer/key events (real input) rather than focus, so auto-focus on window activation still counts as "untouched".]**
When an action cannot be performed, the UI SHALL:
- Highlight every offending field per FR-UI-17.
- Show a summary banner near the action button, e.g.: "Cannot start: 3 fields need attention." — shown once the user has interacted with the configuration panel, not before.
- Each inline error message states cause and remedy.
- Never fail silently, never only log to file.

**FR-UI-10 (Themed Dialogs and Toasts)**
All toasts, error dialogs, confirmation popups, and progress notifications SHALL use the application's visual theme (colours, fonts, corner radii, icons). No platform-native dialogs. Consistent placement, animation, and dismissal behaviour across all notifications.

**FR-UI-11 (Scrollable Configuration Panel)**
The left configuration panel SHALL be scrollable when content exceeds the viewport height. Scrollbar appears only when needed. The "Start Calculation" / "Run Simulation" action button SHALL remain pinned to the bottom of the panel and always visible, regardless of scroll position.

**FR-UI-12 (Collapsible Configuration Sections)**
When the configuration panel contains more than 4 logical sections, sections SHALL be collapsible. Collapsed state persists within a session. Section headers show a chevron and are keyboard-activatable (Space/Enter). A "Collapse All" / "Expand All" control is available at the top of the panel.

**FR-UI-13 (Clear All Selections)**
A "Clear All" button SHALL reset every configuration field to its default value in one action. Before clearing, show a confirmation dialog. The action is undoable within the current session via a subsequent "Undo" toast.

**FR-UI-14 (User-Selectable Results Panel Content)**
The user SHALL be able to choose which information appears in the right-hand results panel. Options include (at minimum):
- Metrics table (per-stage)
- Chi-square / goodness-of-fit results
- Data preview table (FR-UI-20)
- Charts (M6 output)
- Token generator output
- Export controls

Selection is via a settings icon or a "Customise View" button. Selections persist across sessions (stored in local app settings). Default view after first calculation: metrics table + chi-square results. The event trace is **not** one of these options: it is always shown (FR-UI-35).

**FR-UI-15 (Full Tab Navigation)**
Every interactive control SHALL be reachable and operable using only the keyboard.
- Tab moves focus forward through the UI in a logical reading order (left-to-right, top-to-bottom within a section; sections in configuration order).
- Shift+Tab moves focus backward.
- The tab order follows the visual layout — no "focus traps" and no controls skipped.
- Focus indicator is always visible on the currently focused control, with a minimum contrast ratio of 3:1 against its background.
- Enter or Space activates buttons and toggles.
- Up/Down arrows navigate within dropdowns and lists.
- Escape closes dropdowns, modals, and popups, returning focus to the element that opened them.
- After a modal closes, focus returns to the control that triggered it.
- The welcome card (FR-UI-5) is dismissible via keyboard — Tab to "Start Calculation", Enter to activate.
- No functionality is mouse-only.

**FR-UI-16 (Labels and Placeholder Text)**
Every input field SHALL have:
- A visible, persistent label (not placeholder-as-label) placed adjacent to the field, describing what the field is for.
- Placeholder text inside the field that demonstrates the expected format or a realistic example, distinct from the label.
- Both label and placeholder meet contrast requirements.
- Numeric fields show units in the label or a suffix (e.g., "Arrival rate λ (per minute)").
- When a field has a default value, the default is visibly marked (e.g., "(default: 42)").
- If a field is required, the label carries a visible required marker and an accessible name that states the field is required.
- If a field is optional, the label says "(optional)".

Placeholders must not be the only source of the field's meaning. Screen readers and low-vision users must be able to identify a field's purpose from the label alone.

**FR-UI-17 (Invalid Field Highlighting)**
When the user attempts to start a calculation but one or more fields are missing, empty, or invalid, the UI SHALL:
- Highlight every offending field with a red border (≥ 2 px, minimum 3:1 contrast against adjacent background).
- Show an inline error message directly beneath or beside each offending field, stating what is wrong and what is expected.
- Move keyboard focus to the first offending field in tab order.
- Announce the error to screen readers via live-region semantics.
- Keep the error visible until the user corrects the field, at which point the red border clears immediately.
- Not start the calculation until every error is resolved.

Error highlighting MUST NOT rely on colour alone. Every red field also carries:
- A visible error icon (e.g., ⚠) inside or beside the field.
- The inline error message text.
- An accessible name update including the word "invalid".

This satisfies WCAG 1.4.1 (Use of Colour): colour is a redundant cue, not the only cue.

The same rule applies to dropdowns, numeric fields, file uploads, and any control that participates in validation.

Real-time behaviour: fields validate on blur (focus leaving the field) and on submit. Validating on every keystroke is discouraged for numeric fields because it produces false errors while the user is still typing. Dropdowns and file pickers validate on selection.

**FR-UI-18 (In-Program Guide)**
The application SHALL include an in-program guide accessible from a persistent "Help" or "?" control in the top bar and via the F1 key. The guide:
- Opens as a themed, resizable panel (side panel or overlay, not a separate window).
- Contains at minimum: Getting Started, Configuration Reference, Running a Simulation, Reading the Results, Presets, Common Errors, Glossary.
- Is searchable — type-to-filter across section titles and body text, with matches highlighted.
- Supports keyboard navigation (Tab between sections, Enter to expand, Escape to close, focus returns to opener).
- Loads content from an embedded resource file so the app is self-contained and works offline.
- Uses the same Theme.axaml colours and fonts as the rest of the UI — no separate visual style.
- Contains contextual deep links: a "?" icon next to any configuration field opens the guide directly at the relevant section.
- Is included in the packaged app (single-file publish).

The in-program guide renders the same source markdown as `USER_MANUAL.md` so the two cannot drift.

**FR-UI-19 (Preset Save / Load)**
The application SHALL allow users to save their current configuration as a named preset and reload it later — both from disk and from an in-program list.

Scope of a preset:
- All configuration fields: parameter mode, distributions, server counts, manual λ, time horizon, run mode, start day, daily cap, random seed, p_exit override, trace level.
- Path reference to the data file used (not the file's contents).
- UI preferences: which result widgets are visible, collapsed/expanded section state.

Preset storage:
- In-program preset list stored under the user's application data directory (Windows: `%APPDATA%\OpdSimulator\presets\`, Linux: `~/.config/OpdSimulator/presets/`), resolved via `Environment.GetFolderPath(SpecialFolder.ApplicationData)`.
- Each preset is a JSON file with a `schemaVersion` field.
- Preset name is user-supplied; must be unique; filename is sanitised.

Operations:
- Save current config as new preset (prompts for name).
- Overwrite existing preset (with confirmation).
- Load preset from in-program list (dropdown or manager dialog).
- Import preset from an arbitrary `.json` file on disk.
- Export preset to an arbitrary `.json` file on disk.
- Rename preset.
- Delete preset (with confirmation).
- Duplicate preset.

Startup behaviour:
- On launch, the application starts with empty fields and no preset loaded (see FR-UI-21).
- The user explicitly selects a preset to load its configuration.
- The Presets dropdown reflects the currently loaded preset, or `(none)` if none is loaded.

Handling file paths on load:
- If the referenced data file does not exist at the stored path, the preset loads but the data field is shown as empty with an inline message: "The file referenced by this preset was not found. Please reselect it." (FR-UI-9 + FR-UI-17.)
- Never silently fail to load.

**FR-UI-20 (Selected Data Preview Table)**
After the user uploads a data file, the application SHALL display a preview table of the loaded data so the user can verify the file was read correctly before running a simulation.

Required columns shown (at minimum):
- `arrival_time`
- One or more `<stage>_start` / `<stage>_end` pairs (as present)
- `departure_stage`

The table is a **verification surface, not a spreadsheet editor**. It intentionally supports a limited feature set:
- Column headers with the actual names from the file.
- Scrollable vertically and horizontally.
- Fixed header row while scrolling.
- Row numbers aligned with the source file's row numbering (1-based; header is row 0).
- Sortable by clicking a column header (ascending / descending / original order toggle).
- Cell text is selectable (Ctrl+C copies a cell or a range).
- Values formatted using the validator's display rules:
  - Times as parsed (HH:MM:SS if sub-minute precision present, else HH:MM).
  - `departure_stage` shown as its canonical value.
  - Empty cells shown as a dimmed em-dash (—).
- Rows flagged as invalid by the validator are highlighted per FR-UI-17 (red border + icon + tooltip with the specific reason).
- Pagination or virtualisation: only render what's visible. Must handle 10,000+ rows without lag (NFR-10).

**Explicitly NOT supported (out of scope for the preview):**
- Editing cells.
- Adding or deleting rows or columns.
- Formula evaluation.
- Multiple-sheet selection (only the first sheet is previewed).
- Charts or aggregates within the preview.
- Exporting the preview.

The preview lives in the results panel as a selectable widget (FR-UI-14) and appears automatically after a successful upload. It is not shown before a file is loaded.

When the file fails validation entirely (FR-DATA-7), the preview is replaced with the error summary, listing every problem per FR-UI-9.

**FR-UI-21 (Empty Startup; Explicit Preset Selection)**
On application launch, the configuration panel SHALL start with **empty/default fields**. No preset is auto-loaded, even if the user ran a simulation in a previous session.

Startup behaviour:
- Every input field, dropdown, and selector starts empty or at its factory default (e.g., random seed = 42).
- The Presets dropdown shows `(none)` as the current selection.
- The results panel shows the welcome card (FR-UI-5) until the user clicks "Start Calculation".
- No `_lastSession.json` auto-restore. The user chooses what to load.

To load a previously saved configuration, the user explicitly:
1. Opens the Presets dropdown, or
2. Uses Preset → Manage… (FR-UI-19), or
3. Uses Ctrl+O, or
4. Selects a preset from the Manage dialog.

Once loaded, the fields populate from the preset. The Presets dropdown then shows the loaded preset name.

**FR-UI-22 (Time Unit Selector)**
The Parameters section SHALL provide a searchable dropdown for the user to declare whether entered rates (λ, μ) or means (1/λ, 1/μ) are expressed per minute, per second, or per hour. The engine SHALL convert all values to minutes internally at parameter-build time. The chosen unit SHALL appear in any results-panel captions that display a rate.

**FR-UI-23 (Parameter Mode Relocation)**
The rate-wise / mean-wise parameter-mode selector SHALL live at the top of the Parameters section, adjacent to the time-unit selector and the manual λ/μ entries, so the user declares the interpretation and the unit together.

**FR-UI-24 (Horizon Duration, diagnostic mode only)** _(updated Phase 8O, D-174)_
The former time-span preset selector is **removed**. A calendar run's length SHALL come only from the Horizon **Days** field (`RunMode.GeneratorDays`) — and that field counts **operating sessions**, not calendar days (FR-SIM-12): `Days = 4` from a Saturday start simulates Sat, Mon, Tue and Wed, and the intervening Sunday is skipped rather than counted as one of the four (owner ruling 2026-10-04, D-199). The field's label SHALL say so. A diagnostic trace's arrival window SHALL come only from a new **Duration** dropdown, **visible in diagnostic-trace mode alone**. The Duration options SHALL be, in order: `1 hour` (**default**), `15 minutes`, `Custom minutes…`. A free-text field SHALL back only the `Custom minutes…` option, SHALL validate on blur, and a calendar run SHALL NOT read or be blocked by it. The earlier behaviour — one dropdown driving both the minutes horizon and a generator-day count, with `1 week` meaning 6 open days and `1 month` meaning 26 — is withdrawn; it ran a five-day clinic for six days.

**FR-UI-27 (Stage-Identical Chart Colour)**
Every chart that plots a stage SHALL take that stage's colour from one shared palette keyed by **stage index**, so a stage is the same colour in the queue-length chart, the waiting-time histogram, the per-server utilisation chart and the stage legend. The palette SHALL be defined by theme resources and SHALL wrap (by hue shift) for runs with more stages than the palette defines, rather than repeating a colour. A stage index SHALL be the only input to the lookup, so a chart that reorders its series for legibility SHALL NOT change the colours.

**FR-UI-28 (Per-Server Utilisation Readability)**
The per-server utilisation widget SHALL satisfy all of:
- A **step** line chart wherever a quantity is piecewise constant (queue length over time), so no value is drawn that the engine did not record.
- A **fixed** vertical scale derived from the configuration (server counts), not from the values in the current run, so two runs are comparable and no bar is clipped.
- A **textual account of the imbalance**, in addition to the colour: a per-server detail list and a fixed caption naming the benchmark and the deviation rule.
- A **dynamic stage legend**, generated from the stages actually present in the result — never a hardcoded stage list.
- A **label on every category** of a categorical axis, verified against the rendered chart rather than the data behind it.

**FR-UI-30 (Observation Window and Dual Arrival-Rate Estimates)** _(new Phase 8O, D-172, D-173)_
The Input tab SHALL, whenever a data file is loaded:
- Derive an **observation window** from the file's optional `session_date` column: the count of **distinct** session dates falling on a clinic-open day, valued at **165 operating minutes** each (the clinic runs 08:15–11:00, Mon–Thu and Sat). A file with no `session_date` column SHALL be a single session. A file whose every session date falls on a closed day SHALL report no operating window and SHALL state that no operating sessions were detected.
- Offer a window preset selector: `Auto (from file)`, `1 day`, `3 days`, `1 week`, `2 weeks`, `1 month`, `Custom…`, resolving to 1, 3, 5, 10 and 20 **operating** sessions respectively. `Custom…` SHALL accept operating **hours** and SHALL report its window in hours and minutes.
- Show **both** arrival-rate estimates with their divisors named: **MLE λ** = `1 ÷ mean(within-session inter-arrival gaps)` and **window λ** = `total arrivals ÷ the selected window's operating minutes`. Neither SHALL be presented as a correction of the other, and the percentage divergence between them SHALL be stated with its direction.
- Let the user choose which estimate drives the run, defaulting to **MLE**, and SHALL apply that choice to the simulation. The window the user selects SHALL change the divisor the run uses; a calendar run SHALL NOT be blocked by an invalid diagnostic duration.
- The custom-hours input SHALL satisfy FR-UI-17 (inline cause-and-remedy message, error state, accessible name) via the shared `ValidatedField` control.

**FR-UI-31 (Recorded Server Count per Stage)** _(new Phase 8Q.1, D-178)_
The Input tab SHALL, whenever a data file is loaded, present one **server-count field per stage the file's own columns imply**, discovered by the existing `StagePairDetector` and ordered by `ClinicStageOrder.Flow`. The count SHALL default to **1**, SHALL be user-editable, SHALL satisfy FR-UI-16/FR-UI-17 through the shared `ValidatedField` control, and SHALL carry a unit. The field SHALL be labelled as **recorded during data collection** — it is an input the user supplies, not a value the file contains — and the UI SHALL state that no server-ID columns are present, so the count describes assumed simultaneous capacity rather than a measurement. Each field SHALL accept a value the section can compute a historical figure from.

**FR-UI-32 (Historical Stage Utilisation on the Input tab)** _(new Phase 8Q.1, D-178)_
The Input tab SHALL show, for each stage, the historical utilisation implied by the loaded file and the recorded server count: `sum(observed service minutes) ÷ (servers × operating minutes)`. Requirements:
- The divisor SHALL be the **observed** window (`operating sessions × 165` minutes) when the file carries a `session_date` column, and the **spanned** window (last service completion − first arrival) otherwise. The basis SHALL **always** be named on screen, never left to the reader to infer.
- Each row SHALL print the **division that produced the figure** — busy minutes, server count, and operating minutes as literal text beside the percentage — so the number is reproducible from the row alone.
- A figure **above 100 %** SHALL be shown **unclamped**, accompanied by a warning naming the remedy (raise the server count) or otherwise identifying the stage as inconsistent with its recorded capacity. Clamping to 100 % is forbidden.
- A figure at or below 100 % SHALL carry no warning.
- The section SHALL state that historical utilisation describes the **collection period** and is distinct from the utilisation a simulation run produces.

**FR-UI-33 (Use for simulation — one-time seeding)** _(new Phase 8Q.1, D-178)_
The Input tab's "Use for simulation" action SHALL copy the recorded server counts into the Stages configuration **once**, at the moment of the action. After that, edits on the Input tab SHALL NOT rewrite the Stages configuration, and the action's label SHALL state that it overwrites the Stages counts. The two SHALL remain separately displayed: the Input tab's counts describe the collection period, the Stages counts describe the run. *(Direction of travel is one-way by design — see D-178 ruling 6, which records the D-176 mirror defect this prevents.)*

**FR-UI-34 (Performance Measures section and stability bands)** _(new Phase 8Q.3, D-183; bands merged in Phase 8Q.4)_
The Results panel's per-stage performance group SHALL be headed **Performance Measures**, which names the measurement it contains. The group SHALL present, as one system-totals subsection and one per-stage table: **stage number (a `#` column, numbered from 1 in stage order)**, stage name, arrivals served, average wait, average queue length, utilisation, and **ρ (λ ÷ cμ)**. A stability subsection SHALL additionally state each stage's ρ with a plain-language verdict, under a single caption naming the **bottleneck stage** — the stage with the **highest ρ**, ties resolving to the earliest stage. The verdict SHALL be rendered as text, never as colour alone.

A stage's stability verdict SHALL be **green** when `ρ < 0.9`, **amber** ("near capacity") when `0.9 <= ρ < 1`, and **red** ("unstable") when `ρ >= 1`. The bands SHALL be half-open on the upper side, and the decision SHALL be produced by a single pure function with no UI dependency so every surface applies the identical rule. The verdict text SHALL be the primary signal and the colour a secondary one (AGENTS §16.9: red is never the only cue). The red band is a **defensive** state: the engine refuses an unstable network and the GUI gates Start (D-128), so the GUI cannot currently produce it.

**FR-UI-35 (Always-present event trace)** _(new Phase 8Q.4, D-184; **pinning clause withdrawn Phase 8T, D-200**)_
The Results panel's event trace SHALL be present after a run and SHALL NOT be offered as a toggleable widget in the Customise-results selector. A persisted preferences file written before this requirement that lists the trace among the selectable widgets SHALL continue to load, and the stale entry SHALL be ignored: it SHALL NOT restore a hidden trace and SHALL NOT reappear as a selectable widget.

**The trace is no longer pinned below the scrolling widget body.** D-184 placed it in its own grid row so that "scrolling to any widget can never push the trace off screen". The owner reversed that on 2026-10-04 after D-195 measured what the pinned rows cost: at a 420 px window the two pinned `Auto` rows left the scrolling middle **101 px**, so the row added to guarantee the trace's presence was the row that made the widgets unreadable. The trace now sits at the end of the single inline results sequence (FR-UI-37), and this requirement keeps only what survives the reversal: the trace is always in the flow, is never switchable off, and a stale preferences entry cannot hide it. The former maximum-height and internal-scroll clauses are withdrawn with the pinned row (a table with its own virtualisation replaces them — FR-UI-39).

**FR-UI-37 (One inline results sequence — nothing pinned above or below the widgets)** _(new Phase 8T.5, D-200)_
The Results panel SHALL present the run header, the result widgets and the event trace as **one vertical sequence inside a single scroll region**, in that order: header → widgets → trace. No results row SHALL be pinned outside it. Requirements:
- The run header (run summary, exit/bypass provenance) and the Customise-results control become the first item of the sequence, not a fixed band above it.
- The event trace is the **last** item of the sequence, which is what makes FR-UI-37 the precondition for FR-UI-35's de-pinning.
- There SHALL be exactly **one** scrollbar for the whole results body; a widget, the header and the trace SHALL NOT scroll independently of each other.
- A window too short for the sequence SHALL scroll the entire panel rather than crushing one region, and the sequence SHALL end with a bottom buffer so the trace's last row is never flush against the panel edge (FR-UI-35's `ResultsBottomBuffer` precedent, D-198).
- The *configuration* panel's pinned action bar is **out of scope** and unchanged: FR-UI-11 pins Start Calculation for the reason FR-UI-35 no longer applies to results — the user must always be able to start a run, but has no action to reach at the bottom of a results list.

**FR-UI-38 (Per-session totals, including served and wait)** _(new Phase 8T.2, D-201)_
The Results panel SHALL carry a **Per-session totals** section that reports one row per operating session (FR-SIM-12) **per stage**, in session order and then stage order. Each row SHALL name its own session and stage — `Day 1 (Sat)`, `Stage: Screening` — so a row is self-describing when cited, and SHALL carry:
- **arrivals served** at that stage in that session (FR-STAT-9),
- **mean queue wait** in minutes at that stage in that session (FR-STAT-9),
- mean queue length, backlog at close and drain minutes (existing per-session series, D-191/D-193),

subject to FR-UI-36 (contiguous `#` serial, numeric columns right-aligned). The section's caption SHALL name the operating sessions simulated, the session length in minutes, and the session start weekday, so "Day 3" is never ambiguous. The section SHALL appear before the event trace in the sequence (FR-UI-37) and SHALL render nothing before a run has produced sessions. A closed day SHALL NOT produce a row.

**FR-UI-39 (Event trace as a virtualised table)** _(new Phase 8T.4, D-202)_
The Results panel's event trace SHALL render as a **virtualised table of structured trace events**, one row per event, replacing the single `SelectableTextBlock` of pre-formatted text. Requirements:
- Each row SHALL carry, where the event has them: simulation time (minutes) **and** real clock time, event type, patient id, stage, server id, queue length, and the detail text the existing formatter already produces.
- The rows SHALL come from the engine's structured `TraceEvent` records, NOT from parsing the formatted text back apart: the formatted string is a rendering, and a table built by splitting it would inherit every formatting change as a parsing break.
- The table SHALL be virtualised (NFR-11) and SHALL NOT render one control per event for a long run.
- The table SHALL be keyboard-scrollable and each row's text SHALL be selectable, so the viva behaviour (read a row, quote it) survives the change of control.
- The **formatted text trace is retained in the model** — the CLI `trace` command, the trace file and the existing tests keep it; only the on-screen rendering changes. Providing a copy-trace-text control is **explicitly out of scope** for this phase and recorded as such rather than silently dropped.
- Beside the table, a single **subtle side note** SHALL report the run's total not-admitted arrivals (FR-STAT-10), naming that they were generated and then rejected for being outside the opening window or over the session cap. It SHALL be one muted caption, not a metrics row: it describes the generator, not the clinic, and in a typical multi-day run it outnumbers the admitted arrivals several times over.

**FR-UI-40 (Queue-length chart per operating session)** _(new Phase 8T.3, D-203; [UPDATED] Phase 8Y, D-223)_
The queue-length-over-time widget SHALL offer a **session selector** so a reader can look at one operating session rather than a week of lines in one plot. Requirements:
- The selector SHALL be a `DropdownField` (FR-UI-6) listing `All sessions` followed by one entry per operating session, labelled `Day n (Weekday)` from FR-SIM-12's session metadata. **A closed day SHALL NOT appear as an option.**
- Selecting a session SHALL filter the plotted series to that session's minutes and label the horizontal axis in **minutes from the session opening**, starting at 0. The axis SHALL extend past 165 whenever that session's queue is still draining after arrivals close, so the tail is visible; a **dashed `arrivals close` marker at 165** and the widget caption distinguish drain from the arrival window (D-223). A session with no sample past 165 keeps its 0…165 axis and no marker.
- `All sessions` SHALL remove closed nights and closed days from the horizontal axis: every open session gets a slot of its own (including one whose queue never rose above zero), separated by a display-only gutter, with `Day n` / `Day n +m` tick labels and weekday-aware tooltips. Adjacent sessions SHALL NOT be joined by a line across a closure. The absolute-clock axis of D-203 is superseded on this point (D-223); the ≤ 2000-point decimation of FR-UI-4/D-122 is now applied **per session** so a busy day cannot thin a quiet one.
- The selection SHALL persist across widget-visibility toggles within a session and SHALL reset to `All sessions` on a new run, since session ordinals belong to the run that produced them.
- Before a run the widget SHALL keep its current empty state naming the action required.

**FR-UI-41 (One time unit for every entered value)** _(new Phase 9P, D-240)_
The Simulation panel SHALL expose exactly **one** time-unit selector, and it SHALL govern every value the user types that carries a time dimension: the arrival rate λ, the comma-list μ, each stage's μ, and the **service spread** (σ for Normal/Lognormal, the half-width for Uniform). The five units SHALL be **minutes** (the default), **seconds**, **hours**, **days** (1 day = 1,440 minutes) and **sessions** (1 session = 165 operating minutes). The mapping SHALL be shared with the Data layer's fitting unit so the two cannot drift, and the two conversions (entered value → per-minute engine value, and minutes → the display unit) SHALL be mutual inverses for every unit. Requirements:
- In **rate-wise** mode a rate field SHALL show a rate unit (`per hour`, `per session`, …); in **mean-wise** mode the same field SHALL show a duration unit (`hours`, `sessions`, …). FR-UI-41's arithmetic is identical in both modes; only the shape of the number changes (R-UNIT-2).
- A unitless parameter SHALL NOT convert. The Gamma shape `k` is unitless and SHALL stay exactly as typed.
- The **arrival spread** SHALL remain in minutes and is explicitly **not** part of this axis; only the service spread converts.
- The fitting figures the Input tab reports SHALL be expressed in this same unit, so a fitted μ and the μ field beside it can be compared without conversion.
- The choice SHALL NOT persist across launches and SHALL NOT be stored in presets (D-217 / FR-UI-21).

**FR-UI-42 (Per-stage μ: the fit is the default, an explicit edit reaches the run)** _(new Phase 9P, D-242; owner ruling 2026-11-15)_
For a stage the loaded data covers, the **fitted** service rate SHALL be the default the run uses. A μ the user has **explicitly edited** SHALL reach the run and override the fit, so a changed μ can be tested without editing the data file. Requirements:
- The per-stage μ field SHALL be visible whenever it is enabled, in both source modes, and its placeholder SHALL show the fitted value in the shape the current parameter mode expects (`0.25` rate-wise, `4.00` mean-wise), so a blank field visibly means "use the data".
- The row's effective-μ label SHALL state where the value came from — fitted from the data, typed by the user, or no source — and SHALL be derived from the same resolver that builds the run, never from a flag that can outlive the value it described.
- A value typed **before any fit exists** SHALL be treated as the row's starting value, not as an override; a value typed **while a fitted rate is present** SHALL be treated as an explicit override. On a new file load, an override SHALL be kept and the fitted default SHALL be restored for rows the user has not overridden.
- Precedence in fit mode SHALL be: explicit override → fitted rate → comma-list μ → blank (run refused, stage named). In manual mode the stage's own field SHALL be the only source.

**FR-UI-43 (Honest Start gate: only visible, in-use fields block, and the reason is never empty)** _(new Phase 9P, D-244)_
The Start button's completeness gate SHALL be derived from the fields that are **currently visible and in use** — section enabled, run mode relevant, stage count allows — so a field the user cannot see or reach SHALL never disable Start. Requirements:
- An invalid `p_bypass` SHALL block Start and SHALL name itself, as `p_exit` already does.
- When Start is disabled, the explanation SHALL never be empty: after the specific reasons, it SHALL name the section that still needs attention **and** the field(s) marked in red in that section.
- The gate SHALL expose one extensible reason for a fit in progress (`IsAutoFitting`), worded so the user knows the app is working; Phase 9P adds the hook and leaves it off, and a later phase sets it.
- A field that is hidden because its section is optional-off, or because it does not apply to the chosen run mode, SHALL have its stale error cleared when it is disabled and SHALL NOT contribute to the gate.

**FR-UI-44 (Single-server textbook Theory tab)** _(new Phase 9Q, D-246)_
A fourth tab, **Theory**, SHALL sit between Input and Help and SHALL answer textbook queueing questions for exactly three single-server models: M/M/1, M/G/1 and G/G/1. Requirements:
- Inputs SHALL accept λ and μ rate-wise or mean-wise (`1/λ`, `1/μ`) under one shared time-unit selector; unit conversion SHALL use the same minute mapping as the rest of the app, and the engine's arithmetic SHALL stay per minute.
- M/M/1 SHALL use exact Erlang-C. M/G/1 SHALL use Pollaczek–Khinchine and accept service variability as CV, variance, second moment, **standard deviation σ, or squared CV (C²)**. G/G/1 SHALL use the Allen–Cunneen / Kingman two-moment approximation and accept the same forms for both arrival and service variability. `[UPDATED] 2026-11-18 — owner asked to manage σ and the other spread variables directly; previously three forms, now five.`
- The answer key SHALL report ρ, Lq, Wq, L, W, server busy/idle fractions and aggregate waiting minutes per hour, P₀, and P(wait) where defined. P(wait) SHALL be omitted for G/G/1 because arrival-epoch probabilities are not given by the two moments; P₀ SHALL be the single server's idle fraction `1 − ρ`. `[UPDATED] 2026-11-18 — the 60·Lq row is labelled "Aggregate customer wait per hour" so it cannot be mistaken for one customer's Wq; previously "Wait min/h".`
- Every metric SHALL show its **full name alongside its abbreviation** in a dedicated Name column, its formula and substituted numbers before its value; **each step of a substitution and each formula in the sheet SHALL occupy its own line**. An expandable, per-model formula sheet SHALL state the stability condition `ρ < 1` and all symbols. `[UPDATED] 2026-11-18 — owner review: previously the symbol alone was shown and several formulas shared a line.`
- G/G/1 SHALL show a prominent notice that the result is a two-moment approximation, exact when `Ca² = 1` (Poisson arrivals), not an exact general G/G/1 solution. Invalid or unstable inputs SHALL be refused with a named cause and remedy; a blank result SHALL be explained rather than filled with zero.
- **A standalone "P(wait) = ρ by PASTA" sentence SHALL NOT be printed under the table** — the P(wait) row already states the formula and value. `[REMOVED] 2026-11-18 — owner called it unnecessary; previously a duplicate caption sat below the worked rows.` The G/G/1 note explaining *why* P(wait) is omitted SHALL remain.
- When Cs² = 1 the tab SHALL say that M/G/1 (and, with Ca² = 1, G/G/1) coincides exactly with M/M/1, because exponential service makes Pollaczek–Khinchine reduce to Erlang-C. `[NEW] 2026-11-18 — owner reported identical answers as a suspected bug; it is correct maths that needed an on-screen explanation.`
- In **mean-wise** mode the worked substitutions SHALL show the reciprocal of each typed mean in place of λ/μ followed by a line evaluating that reciprocal — for example `ρ = (1 / 2) / (1 / 1.25) = 0.5 / 0.8 = 0.625` — and the λ/μ fields SHALL be relabelled "Mean inter-arrival time 1/λ" and "Mean service time 1/μ" with unit `time` and mean-example watermarks. The formula sheet SHALL stay in canonical rate notation in both modes, and the computed answer SHALL remain identical to rate-wise for the same physical inputs; there SHALL NOT be a second mean-wise formula set. `[UPDATED] 2026-11-18 — owner asked why the formula did not switch by mode; ruling D-250 kept one canonical set and made the inversion visible.`

**FR-UI-45 (Configuration relevance — the data-source strip follows the path)** _(new Phase 9A, D-225)_
The Simulation panel SHALL show the data-source status strip only when the configuration path is **Fit from data**. On **Enter manually** the strip SHALL leave the visible set — not merely be dimmed — because no uploaded file exists to manage there. The Input tab remains a top-level tab on both paths, so removing the strip SHALL NOT remove the way to reach data upload.

**FR-UI-46 (Routing overrides follow the stage count, and hidden means non-blocking)** _(new Phase 9A, D-225)_
The per-run routing overrides `p_exit` and `p_bypass` SHALL be visible only when the configured stage count is at least two: a one-stage network has no downstream stage to route to. While hidden they SHALL NOT block Start — the stage-count case of FR-UI-43 — and SHALL NOT be reachable in the keyboard tab order. An optional section whose toggle is off SHALL keep its body muted at 50 % opacity (R4); this changes neither the dimming rule nor the gate.

**FR-UI-47 (Captions name the active unit and interpretation)** _(new Phase 9A, D-225; presentation half of FR-UI-41)_
Every input caption and unit badge SHALL be composed from the single unit source (`FittingTimeUnits`) for the selected time unit — never from a hard-coded unit literal. Rate-wise λ and μ SHALL read as rates with a rate denominator; mean-wise the same fields SHALL read as means with a duration unit. Because a stage row cannot see the panel's unit, its μ and spread captions SHALL be pushed onto it from that same source. A unit or mode change SHALL re-announce every affected caption immediately. This requirement owns only the words on the field; FR-UI-41 owns the unit state and the arithmetic.

**FR-UI-48 (Honest Kendall notation and derived per-stage inflow)** _(new Phase 9A, D-229)_
A stage row SHALL NOT offer a per-stage arrival-family control: one arrival process is chosen in the Model section for the whole run, and a patient reaching stage *i* is the same entity stage *i*−1 released. The row's Kendall notation SHALL derive its first letter from that Model-section choice and SHALL offer only service-side notations consistent with it; the G/G/c auto-fit notations SHALL stay available on every row because G names no family. Changing the Model-section family SHALL re-base every row's notation, but a row already carrying a G/G/c auto-fit request SHALL NOT be rewritten by an unrelated later refresh. In place of the removed control the row SHALL show a read-only inflow line whose numbers come from the run's preview topology (`EffectiveArrivalRate(i)` and `RhoFor(i)`) — this phase formats them and computes neither.
**FR-UI-36 (Serial numbers and column alignment)** _(new Phase 8Q.5, D-187)_
Every **listing table** in the Results panel SHALL carry a serial-number column numbered from 1 in display order, contiguous and gap-free, so a row can be cited unambiguously in the viva ("stage 2", "verdict 3") without the reader counting rows. Numeric columns SHALL be **right-aligned** and text columns **left-aligned**, in the header as well as the body, so decimal points line up within a column and no text column inherits the numeric rule by accident.

A **listing table** is one with a header row and a shared column set across its rows. A **label:value list** — no header row, no shared columns, each row an independent pair — is NOT a listing table and SHALL NOT carry a serial number, because there is no fixed column set for the numbers to refer to; the alignment rule still applies to it. The Results panel's overview "System totals" listing and the calculations dialog are label:value lists.

The per-server detail listing SHALL be a listing table rather than pre-formatted text: each server's own utilisation, its contribution, and its stage utilisation SHALL occupy separate columns so the D-171 arithmetic (divide one by the server count, get the other) is checkable on screen rather than reconstructed from a sentence.

**FR-UI-29 (View Calculations)**
The Results panel SHALL offer a **View calculations** action that opens a themed dialog listing, as plain text, the derivations behind the run: run configuration and parameter provenance, the arrival process, the per-stage service processes (c, μ, capacity, mean service, family), utilisation and each server's **derived** busy time, flow balance (served, throughput, mean wait, mean queue, p_exit), and the per-stage result. The text SHALL be produced by a pure, unit-tested function of the result and its parameters, SHALL contain no per-network hardcoding, and SHALL be copyable to the clipboard. The dialog SHALL be a **dedicated resizable window** that declares its own sizing in its own XAML, with the footer outside the scrolling body — *superseding the earlier clause requiring reuse of the themed confirmation dialog, which D-165 reversed and D-169 further bounded: a 440-pixel message dialog cannot host a two-column layout, and a `StackPanel` root cannot keep a footer on screen.* Where the run was driven by a data file, the arrival block SHALL additionally report **which arrival-rate estimate the run used**, the value of both estimates, the observation window the file itself covers, the window the run actually used where that differs, and **the division that produces the window λ** (arrivals ÷ operating minutes) so the printed numbers are verifiable against each other on screen.

**FR-UI-49 (The run follows the uploaded data, with disclosed overrides)** _(new Phase 9C, D-231/D-232/D-233/D-235/D-236)_

When a usable data file is loaded the simulator SHALL fit the inter-arrival family and each covered stage's service family from that file once, off the UI thread, and the run SHALL use those winners by default. Automatic selection SHALL use chi-square non-rejection, preferring fewer fitted parameters, then higher p-values for equal complexity. If no candidate passes, retain the current selection and disclose the refusal. Each auto-filled field SHALL disclose the selected family and chi-square p-value; an explicit edit SHALL be treated as an override, SHALL be honoured by the run, and SHALL display a warning naming the data's winner, the entered value and the consequence. `[Use the data fit]` SHALL restore the winner and retire the warning. The effective `p_exit` and `p_bypass` SHALL be disclosed always — the value the run uses and which input supplied it — and the override fields SHALL be written from the fit only while the Parameters channel is live. The Input Analysis histogram SHALL overlay the run's family; when it differs from the data's best fit the card caption SHALL name both, run family first. A stage with too few samples SHALL keep its previous family and say why. All provenance SHALL be in-memory only and SHALL NOT be persisted across launches (FR-UI-21). Stage-list reconciliation (D-236, D-264): on load while the list is untouched, the file's stage names replace the configured names in place only when the counts already match; the stage count itself is never adopted on load, and a mismatch keeps the warning and the explicit *Sync stages to data* button.

### 5.2 Data Handling

**FR-DATA-1:** Accept `.xlsx` (primary) or `.csv` (fallback).
**FR-DATA-2:** Required columns: `arrival_time`, `<stage>_start`, `<stage>_end`, `departure_stage`.
**FR-DATA-3:** Compute inter-arrival times from consecutive `arrival_time` values.
**FR-DATA-4:** Compute per-stage waiting and service times from the column triplets.
**FR-DATA-5:** Fit selected distributions via MLE.
**FR-DATA-6:** Compute `p_exit` from `departure_stage` column, over the **screened** population only. Rows with `departure_stage = Reception` trigger a **warning** and are **excluded** from the `p_exit` numerator and denominator (leaving at Reception = reneging; out of scope), and rows that reached a doctor **without a screening record** (direct-to-doctor, FR-DATA-14) are likewise excluded from the denominator — they never reached the screening exit decision. The denominator SHALL be reported as `ScreenedPatients`, never as "candidates". A file with no screened patients SHALL be rejected as `DataValidationException` rather than reported as `0/0`. _(Owner clarification, 2026-09-13; denominator amended 2026-10-03, D-179)_
**FR-DATA-7:** Reject dirty data (missing, non-numeric, unsorted, duplicate, inconsistent stage pairs). Report specific problems and request cleaned data.
**FR-DATA-8:** Validate that the uploaded data matches the declared mode (rate-wise vs. mean-wise). Warn on mismatch; do not silently reinterpret.
**FR-DATA-9:** Refactor plan: current format supports 1 stage. All logic is N-stage generic; adding columns later is a config change.
**FR-DATA-10 (Optional per-server columns for historical validation):** The uploaded file MAY include per-stage server-identity columns (`reception_server`, `screening_server`, `doctor_server`).
- If present → historical per-server utilisation is computed and validated.
- If absent → historical validation falls back to stage-level only.
- Missing columns do NOT trigger file rejection.

Note: This FR affects HISTORICAL validation only. SIMULATED per-server utilisation is always available (see FR-STAT-7). The imbalance flag (max−min > 0.15, FR-STAT-7) applies to historical per-server utilisation too when the columns are present.

**FR-DATA-12 (Optional `session_date` column):** The uploaded file MAY include a `session_date` column declaring which operating session each row belongs to. When present it SHALL be parsed in ISO date (`YYYY-MM-DD`), ISO datetime with a space or `T`, or `DD/MM/YYYY` form; an unparseable value SHALL be reported as a validation issue rather than guessed. Arrival-order validation SHALL reset at each session change. Rows dated on a clinic-closed day SHALL NOT be rejected — the file is historical and a Friday session is data, not an error — but SHALL be excluded from the observation window (FR-UI-30). The column SHALL be optional: a file without it SHALL behave exactly as it did before Phase 8O. _(new Phase 8O, D-172)_

**FR-DATA-13 (Two arrival-rate estimates):** The system SHALL compute and expose both the MLE arrival rate and the observation-window arrival rate as separate values on the data binding, and SHALL exclude cross-session gaps from the MLE sample. The MLE sample and the reported inter-arrival sample SHALL be the same set, so the fitted rate and the Input tab's chi-square verdict describe the same data. `SessionDates` SHALL hold **distinct** dates in first-appearance order, never one entry per row. The estimation and the window choice SHALL be recorded as a **choice** (`LambdaSource`), not as a number placed in the manual-λ field, so that a fitted value is never reported as a user-typed one. _(new Phase 8O, D-173)_

**FR-DATA-14 (Direct-to-doctor detection and the blank-cell rules it implies):** The system SHALL detect a direct-to-doctor visit as a row that reaches a doctor **without a screening record** — a blank `screening_start` on a row with `departure_stage = Doctor` — and SHALL expose `p_bypass = bypass rows ÷ all arrivals` on the data binding alongside the existing fitted parameters. Detection SHALL be gated on the `screening_start` **column** being present: a missing cell in a file that has the column means "not screened", while a missing column means a pre-bypass schema that cannot answer the question, and the legacy `p_exit` denominator SHALL be retained for such files. Validation SHALL forgive exactly three blank-stage patterns and no others (D-180): **Reception is never forgivable** (a row with no reception record never entered the clinic); a blank `doctor_*` cell on a Doctor departure **is** forgivable (incomplete `doctor_end` stamps lose nothing, the patient has already left); a blank `screening_*` cell on a Doctor departure is forgivable **only when a doctor record is present**. A row with neither a screening nor a doctor record on a Doctor departure SHALL still be rejected, so an incomplete capture cannot pass as real routing. A blank `screening_end` on a **Screening** departure SHALL still be rejected, because that timestamp is the service sample the stage's fitted μ is computed from. _(new Phase 8Q.2, D-179, D-180)_

### 5.3 Simulation Model

**FR-SIM-1:** Model as a 3-stage serial network (defaults: 1, 2, 3 servers). The engine is **N-stage generic from day one** — the 3-stage network is a configuration, not a hard-coded structure. _(Owner clarification, 2026-09-13)_
**FR-SIM-2:** DES with FEL. Events: Arrival, Reception End, Screening End, Doctor End.
**FR-SIM-3:** Inter-arrival times from selected distribution; service times per stage from selected distribution (shared initially; per-stage enabled later). `[UPDATED 2026-11-07 — previous state: the Model dropdown named the inter-arrival family, but the engine always sampled exponential inter-arrivals, so selecting Gamma/Lognormal/Uniform changed nothing about the run. New state: a non-exponential selection is sampled by the engine, its family-appropriate spread parameter is validated at the form, and the topology refuses a spec whose mean disagrees with λ. The exponential selection keeps the legacy sampler, so existing runs are bit-identical. D-211.]`
**FR-SIM-4:** `p_exit` applied after Screening. Estimated from data if available; otherwise user-configurable (default 0.5).
**FR-SIM-5:** Arrival generation window: 8:15 AM onward (configurable), until daily cap reached or 11:00 AM, whichever first — 165 operating minutes per session. _(Clock corrected 2026-09-29, D-172; was documented as 9:00 AM.)_
**FR-SIM-6:** Services in progress at close time continue to completion.
**FR-SIM-7:** Day ends when all capped patients are served.
**FR-SIM-8:** Closed days (Fri, Sun) skipped — and **not counted**: a requested day count is a count of operating sessions, so a closed day inside the horizon consumes clock but not a session (FR-SIM-12, D-199).
**FR-SIM-9:** Single-day and multi-day modes user-selectable.
**FR-SIM-10:** Internal clock in minutes (t=0 = arrival start); UI displays real clock time.

**FR-SIM-11 (Direct-to-doctor routing):** The network SHALL carry a `BypassProbability` in `[0, 1)` plus a bypass source stage and destination stage, both constructor-validated; a destination that is not strictly after its source SHALL be rejected, and a bypass source equal to the exit stage SHALL be rejected because two coin tosses on one completion leave the destination dependent on which was consulted first. When `BypassProbability == 0` both indices SHALL normalise to −1, the bypass SHALL be disabled, and **no additional random draw SHALL be consumed**, so that every pre-existing run is bit-identical. On a service completion the exit decision SHALL be taken first and the bypass decision second; the bypass SHALL apply only when the patient did not exit, and the `EndService` trace row SHALL be emitted **after** both decisions so the recorded destination is the one that occurred. Each stage's effective arrival rate SHALL be the **sum of the routed probability mass reaching that stage**, so a stage receives arrivals both from patients that passed through it and from those that skipped it; with bypass disabled this reduces to the original single-exit product (D-007 amended). A network with fewer than three stages SHALL run with the bypass normalised to zero, and the reported effective bypass probability SHALL then be zero rather than the configured value (D-182). _(new Phase 8Q.2, D-179, D-182)_

**FR-SIM-12 (Operating sessions as the unit of the horizon)** _(new Phase 8T.1, D-199)_
The day count of a calendar run SHALL count **operating sessions**. `Days = 4` from a Saturday start SHALL simulate Saturday, Monday, Tuesday and Wednesday; the intervening Sunday SHALL be skipped and SHALL NOT consume one of the four. Requirements:
- The engine SHALL enumerate the N open days from the run's start weekday and the calendar's open-day set, and SHALL generate **enough 1440-minute blocks to cover the Nth open day**. Closed days between sessions still occupy clock blocks — the internal clock is wall-clock based (FR-SIM-10) and the trace has to read in real time — so this is a change to the **gate and the projections**, not to the clock's arithmetic.
- `StopTime` SHALL be the end of the last **open** block. A trailing closed day SHALL NOT extend the run, SHALL NOT create an empty session, and SHALL NOT dilute any average.
- Every per-session statistic SHALL be indexed by **session ordinal** `1..N` (N = open days simulated), not by calendar-block index. A closed day SHALL produce no backlog figure, no drain figure, no served figure and no UI row. The existing per-session series — `BacklogAtCloseBySession`, `DrainMinutesBySession` (D-193) — SHALL be re-indexed onto session ordinals, keeping their current meaning (final session for the scalars, one entry per session for the series).
- The result SHALL expose the session count and each session's ordinal, weekday and block index, so every surface can label a row `Day 1 (Sat)` from run data instead of re-deriving the calendar (FR-UI-38, FR-UI-40).
- The daily cap SHALL reset at the start of each **operating** session, so a cap of 85 admits at most 85 per session and never 85 per calendar block. The cap-derived arrival rate SHALL continue to divide by the session length (D-190), which is unchanged.
- The run SHALL simulate exactly N sessions whatever weekdays they fall on; a horizon that happens to end mid-week SHALL NOT be silently rounded down to fewer sessions, and the UI SHALL state the resolved session count and its weekday span.
- Existing behaviour that is **unchanged**: `RunMode.ClinicDay` still runs one session; `RunMode.DiagnosticTrace` has no calendar and is untouched; `StartDayOfWeek` still decides which weekday the first session falls on.

### 5.4 Statistics & Validation

**FR-STAT-1:** Chi-square goodness-of-fit on inter-arrival and service fits.
**FR-STAT-2:** Default α = 0.05; user-selectable.
**FR-STAT-3:** Automatic bin count based on sample size.
**FR-STAT-4:** Display: observed, expected, χ², df, p-value, decision.
**FR-STAT-5:** Automatic comparison against closed-form analytical results, with a **model selector**: M/M/c (Erlang-C, exact), M/G/c (Allen–Cunneen; Pollaczek–Khinchine at c = 1) and G/G/c (Allen–Cunneen; Kingman at c = 1). Each model SHALL state and enforce its own applicability: M/M/c requires exponential arrivals **and** exponential service, M/G/c requires exponential arrivals, G/G/c accepts any arrival and service variability. Ca² SHALL be read from the configured arrival distribution and Cs² from each stage's configured service spec, never assumed or refit. A model that does not apply SHALL leave the table empty and name the reason plus an applicable alternative. The widget SHALL offer a **Run steady-state validation (100,000 min)** action that runs the current configuration for the steady-state horizon without replacing the results panel's run. `[UPDATED 2026-11-07 — previous state: the selector existed but M/M/c refused any non-exponential service family and Ca² was hard-coded to 1, so G/G/c and M/G/c always agreed; the widget stayed empty on every clinic-day run with no way to produce a comparable run from inside it. New state: applicability is per model, Ca² is real, and the dedicated run closes the D-137 dead end. D-208 amended by D-212/D-214; D-209 superseded by D-211.]`
**FR-STAT-6 (Per-Stage ρ Display):** Display the traffic intensity ρᵢ = λᵢ / (cᵢ · μᵢ) for every stage i in the results panel, so the bottleneck stage is visible at a glance. Referenced from FR-VAL-1, which refuses to run if any ρᵢ ≥ 1.
**FR-STAT-7 (Simulated per-server utilisation):** The simulation engine SHALL track and report utilisation for EACH individual server at every stage, regardless of input columns, because the engine assigns patients to servers during simulation.
- Report per-server utilisation AND stage-level utilisation.
- Stage-level = mean of per-server utilisation values.
- Flag imbalance if max(server_util) − min(server_util) > 0.15.
- Server-assignment policy: random among idle servers (see DECISIONS.md).
- Operating time (denominator) = time from the day's first arrival to its last service end — identical for historical and simulated values.
- The imbalance flag applies to both simulated and historical per-server utilisation.
- **Rendering (Phase 8M, D-160).** The per-server utilisation widget draws each server's **contribution** to its stage's utilisation — `busy ÷ (server count × operating time)` — so the bars of a stage sum to exactly the stage utilisation reported alongside them. The widget SHALL draw one column series per stage (not per server), mark a deviating server with an amber marker on the same bar, draw a dashed **equal-share** reference line at `stage utilisation ÷ server count`, and fix the vertical axis at `1 ÷ (smallest server count in the run)`. Amber SHALL mean `|server utilisation − stage utilisation| > 0.15` and SHALL be accompanied by a textual cue, never colour alone.
**FR-STAT-8 (Visual Output for Fits):** For each fitted distribution (inter-arrival, per-stage service), the simulator SHALL render a histogram of the observed data with the fitted PDF (or PMF) overlaid on the same axes. Bin count for the histogram matches the chi-square bin count (FR-STAT-3) to keep the visual and the test consistent.

**FR-STAT-9 (Per-session served counts and timestamped wait samples)** _(new Phase 8T.2, D-201)_
The engine SHALL report, **per operating session** (FR-SIM-12) and per stage, the figures FR-UI-38 needs, so the per-session table is a projection of collected data rather than a re-read of the run trace:
- **arrivals served** at that stage in that session, as a count;
- **mean queue wait** in minutes at that stage in that session;
- **mean queue length** at that stage in that session.

Two consequences of the existing collector have to be accepted for this, and both are stated here so they are decisions rather than surprises:
- `StageMetrics.WaitingTimeSamples` SHALL carry the **simulation time at which each wait was observed** alongside the wait itself. It is currently `IReadOnlyList<double>`, so a session cannot be attributed to a sample today and the only correct inference — sample order — breaks the moment a session admits nobody. The consumers of that list (the waiting-time histogram FR-UI-4/D-123, the simulation-verification widget D-136, the output-side chi-square) SHALL read the wait value unchanged, so the histogram bins are **byte-identical** before and after the change.
- `PatientsServed` is currently a **whole-run** count. It SHALL remain exactly that — the overview figure does not change — and a per-session count SHALL be added beside it rather than redefining it.

Per-session means SHALL be taken over the sessions that **have** samples. A session with no arrivals at a stage SHALL report 0 served and **no** wait or queue-length mean (absent, not 0.0), because a mean over an empty set has no value and printing 0.0 would read as "patients waited no time".

**FR-STAT-10 (Not-admitted arrivals)** _(new Phase 8T.4, D-202)_
The engine SHALL count arrival events it generated and then refused, and the result SHALL carry that count. Two reasons produce it and they SHALL both be named wherever the count is shown: the arrival fell outside the session's opening window, or the session's screening cap was already met. The count SHALL be reported as one total; splitting it into two sub-counts is **out of scope** for this phase and recorded as such. It SHALL be a run-level figure, not a per-session one, because the generator rejects across the whole 1440-minute block, not per session. On a typical multi-day run this count exceeds the number of admitted arrivals by a wide margin, so a UI that shows it without its reason reads as a defect rather than as the opening-window gate working (FR-UI-39).
**FR-STAT-11 (Selectable fitting unit)** _(new Phase 8W, D-217; selector relocated to the Simulation tab in Phase 8X, D-219; superseded as the **selector** by FR-UI-41 in Phase 9P, D-240 — the fit still reports in the one unit, but the app no longer has a second selector)_
Every distribution fit on the Input tab SHALL be computed on the loaded samples expressed in one user-selected time unit: **minutes** (the default), **seconds**, **hours**, **days** (1 day = 1,440 minutes) or **sessions** (1 session = 165 operating minutes). One shared selector SHALL govern the inter-arrival fit and every stage's service fit; the selector itself SHALL live in the Simulation tab's **2 · Model** section (Phase 8X) while the fits it governs are reported on the Input tab. The selector is a **scale** choice, not aggregation and not a time-of-day filter: the same minute samples are divided by the unit's minute count before fitting, so the fitted parameters, histogram bin edges, axis labels and captions are expressed in the chosen unit while the chi-square statistic, p-value and verdict stay unchanged (MLE and Pearson chi-square are scale-equivariant). Fitted lambda readouts SHALL state the chosen unit, and a converted readout SHALL say "converted from minutes"; the value the engine consumes SHALL remain per minute. A fitted mu shown in the Parameters section SHALL state the fit unit and the manual-unit equivalent when either differs from minutes (e.g. `20/hour = 0.33/min (from data)`). The unit SHALL NOT persist across launches and SHALL NOT be stored in presets. The CLI `fit` and `simulate-data` SHALL accept `--fit-unit minutes|seconds|hours|days|sessions`; an unrecognised unit is a usage error (exit 2). Run outputs (waits, queue charts, backlog and drain, trace clock) SHALL remain in minutes: this requirement governs the fit, not the run.
**FR-STAT-12 (Per-stage ρ preview matches the run)** _(new Phase 9P, D-243)_
The per-stage ρ shown beside the configuration SHALL be computed from the **same network topology the run builds**, not from an independent `λ / (c·μ)` per stage. The preview SHALL use the same μ resolver (FR-UI-42), the same routing probabilities and the same stage count as the run, so an edit to `p_exit`, `p_bypass`, λ or μ updates the figure immediately. Requirements:
- The displayed value for every stage SHALL equal the run topology's ρ for that stage for the same configuration.
- A configuration that cannot yet produce a number (a half-typed form, a missing μ, a zero server count) SHALL render an em dash (`—`), never `0.00`.
- The stage's routed inflow, not the front-door λ, SHALL be the numerator; a downstream stage reached by a fraction of arrivals SHALL show the reduced ρ.

**FR-VAL-1 (Per-Stage Stability Check):** Before running, compute ρᵢ = λᵢ / (cᵢ · μᵢ) for every stage i, where λᵢ is derived from the external arrival rate λ₀ and the routing probabilities. If any ρᵢ ≥ 1, refuse to run and report ALL unstable stages with their λᵢ, cᵢ, μᵢ, and ρᵢ. Display the computed values as per FR-STAT-6.
**FR-VAL-2:** Hard assertion: 0 ≤ utilisation ≤ 1 per server. Failure crashes the run with diagnostic.
**FR-VAL-3:** Random seed input (default 42). Logged with every run.
**FR-VAL-4:** Event log records every event with time, type, patient ID, queue lengths, server status, and RNG draws.
**FR-VAL-5:** (Stretch) N replications with confidence intervals.
**FR-VAL-6:** A headless `validate` command SHALL write `validation_report.txt`: the simulated-vs-analytical comparison for one stage (FIFO), naming the model, its formula, λ, μ, c, Ca², Cs², the family each was sampled from, seed, horizon, Δ% on Wq and Lq, and a PASS/FAIL against the 5% gate. `--ca2` and `--cs2` SHALL drive the simulation, not merely the reference: a non-unit C² SHALL be sampled from a Gamma with shape `1/C²`, and C² = 0 from a Deterministic distribution. M/M/c and M/G/c SHALL refuse an invocation whose arrival Ca² is not 1, naming G/G/c as the model that accepts it. A transient horizon SHALL be refused with a named reason rather than reported. `[UPDATED 2026-11-07 — previous state: the run always sampled exponential arrivals and service, so `--cs2` ≠ 1 produced a "sensitivity analysis" with no verdict. New state: both distributions are sampled as requested, and every row is a validation. D-213 supersedes the sensitivity rule in D-210.]`

### 5.5 Token Generator (Extra Feature)

**FR-TOKEN-1:** Design for from day 1 (reserve UI tab, engine hook), but implement last.
**FR-TOKEN-2:** For each arrival, generate a token with:
- Sequential token number
- Estimated waiting time based on current queue state
**FR-TOKEN-3:** Token displayed on a separate tab with UI flourish. *(Phase 8X, D-221, 2026-11-11: the empty placeholder tab was removed from the window at owner request; the requirement stays active and the tab will return when the feature is built as a real panel, not a placeholder.)*

---

## 6. Non-Functional Requirements

**NFR-1 (Modularity):** Separate projects for Core, Data, App, CLI, Tests.
**NFR-2 (Documentation):** XML doc comments on all public APIs.
**NFR-3 (Performance):** Simulate 4,000 patients over 30 days (~134/day) in under 3 seconds on a mid-range laptop (excluding UI).
**NFR-4 (Reproducibility):** Deterministic given seed; logged with each run.
**NFR-5 (Technology):**
- Language: C# on .NET 8 LTS
- UI: Avalonia UI (MVVM)
- Statistics: MathNet.Numerics
- Data: ClosedXML (.xlsx) + CsvHelper (.csv)
- Platform: Cross-platform (Linux dev, Windows deploy)
- Build: `dotnet publish` single-file per OS

**NFR-6 (Chart Rendering Performance):**
Charts SHALL render in under 500 ms for datasets up to 10,000 points, using downsampling if necessary. Chart rendering SHALL NOT block the UI thread.

**NFR-7 (Accessibility Baseline):**
The UI SHALL meet these accessibility baselines:
- Full keyboard navigation (Tab order, focus indicators, Escape to close modals, Enter/Space to activate)
- Minimum contrast ratio of 4.5:1 for normal text, 3:1 for large text (WCAG AA)
- All icons paired with text labels or accessible names
- Screen-reader-compatible automation properties on every control
- Respect user's OS-level reduced-motion preference

**NFR-8 (Consistency):**
A single theme resource file SHALL define all colours, fonts, spacing, and corner radii. No hardcoded style values anywhere in the UI code. Reusable controls (searchable dropdown, themed toast, collapsible section, validated field) SHALL be built once and used everywhere.

**NFR-9 (Preset Portability):**
A preset exported from one installation SHALL load on another installation of the same app version, on either Windows or Linux. Paths that do not resolve on the target machine produce a clear inline error (FR-UI-9), not a crash. The JSON schema carries a version field so future changes remain backward-compatible or produce a clear "incompatible preset" message.

**NFR-10 (Data Preview Performance):**
The data preview table SHALL remain responsive (scroll, sort, selection) with datasets up to 10,000 rows. Rendering must use virtualisation so only visible rows are materialised. Sorting 10,000 rows completes in under 200 ms. No UI thread block longer than 100 ms during any preview interaction.

**NFR-11 (Event Trace Table Performance):**
The event trace table (FR-UI-39) SHALL render a multi-day run's trace — tens of thousands of events — without the cost FR-UI-35's pinned text block used to impose. It SHALL use virtualisation so only visible rows are realised; first paint SHALL complete within 1 s; scrolling SHALL never block the UI thread for more than 100 ms; and no UI thread block longer than 100 ms may occur while a trace is being populated. This is the FR-UI-20/NFR-10 contract applied to the trace, and it exists because the trace is the one widget whose row count is **not** bounded by the number of patients (FR-STAT-10: rejected arrivals inflate it).

---

## 7. Success Criteria

- Uploads data and runs without errors on both Linux and Windows.
- Chi-square correctly evaluates fits and displays p-value.
- Event log traces a full simulation end-to-end.
- Unstable configurations (ρ ≥ 1) are refused with clear messaging.
- Utilisation is always within [0, 1]; assertion enforces this.
- Simulator matches analytical M/M/c within acceptable tolerance for validation cases.
- Charts correctly visualise the fitted distributions and utilisation, and match the numerical results shown in the tables.
- Token generator produces a plausible estimate.
- Every line of code is explainable in the viva.

---

## 8. Assumptions

| # | Assumption | Status |
|---|---|---|
| 1 | t=0 anchored to 8:15 AM arrival start | [UNVERIFIED] |
| 2 | Data uploaded as `.xlsx` exported from Google Sheets | [VERIFIED] |
| 3 | One row = one patient, per-stage start/end columns | [VERIFIED] |
| 4 | Daily cap ~80–100 (implicit, configurable) | [UNVERIFIED] |
| 5 | `p_exit` derived from `departure_stage` column | [VERIFIED] |
| 6 | Manual λ override applies to λ only (professor instruction) | [VERIFIED] |
| 7 | SPSS used externally, not integrated | [VERIFIED] |
| 8 | Rate-wise and mean-wise both supported | [VERIFIED] |
| 9 | `departure_stage = Reception` rows are excluded from `p_exit` (reneging, warn only) | [VERIFIED] |
| 10 | Run mode = structure; time horizon = span (single-day vs multi-day semantics) | [VERIFIED] |
| 11 | ρᵢ computed per stage (ρᵢ = λᵢ/(cᵢ·μᵢ)); λᵢ derived from external λ₀ and routing probabilities; all unstable stages reported | [VERIFIED] |
| 12 | Engine is N-stage generic from day one; 3 stages are a configuration | [VERIFIED] |
| 13 | The requested day count is a count of **operating sessions**; a closed day is skipped and does not consume one of the requested days | [VERIFIED] — owner ruling 2026-10-04, D-199 |
| 14 | Results-panel content is one inline scrolling sequence; nothing is pinned above or below the widgets (the event trace included) | [VERIFIED] — owner ruling 2026-10-04, D-200 |

---

## 9. Open Questions (to resolve with professor)

- OQ-1: Confirm daily cap value and whether it is a hard constraint.
- OQ-2: Confirm 8:15 AM arrival window or adjust based on incoming data.
- OQ-3: Confirm that "first distribution" = inter-arrival and "second" = service.
- OQ-4: Confirm exit probability should be per-stage or global.

---

## 10. Change History

| Version | Date | Change | Sections Impacted |
|---|---|---|---|
| v1.18.1 | 2026-12-20 | **[FIXED] Two Windows-only test failures (issue #1).** Preset saves resolve existing files from the directory listing so a case-variant save keeps the on-disk casing on Windows (D-269); the exponential golden-hash test pins the raw uniform stream on every platform and keeps raw sample-byte hashes on Linux, with a sampler inverse-CDF test on the running platform's `Math.Log` (D-270). No requirement status changed. | §10 |
| v1.17.6 | 2026-12-17 | **FR-19 `[FIXED]` — the preset system is rebuilt (D-267).** Previous state: presets shipped in M5, were deleted by the GUI rebuild (`2a7bd0b`), and the matrix still claimed them done (D-265). New state: the Simulation tab carries **Preset**, **Save preset…** (with overwrite confirmation) and **Manage presets…** (load, rename, duplicate, delete, export, import; **Ctrl+O**); presets are `schemaVersion` JSON files under `<ApplicationData>/OpdSimulator/presets/`, store every config field plus the data-file path, visible result widgets and collapsed sections, compare names case-insensitively, and sanitise file names. A missing data file loads the rest of the preset, clears the file field and shows the exact inline message *"The file referenced by this preset was not found. Please reselect it."* Startup remains `(none)`; a legacy `_lastSession.json` is ignored and not listed; no demo preset is seeded (D-267). | §5.1 (FR-UI-19, FR-UI-21), §10 |
| v1.17.5 | 2026-12-17 | **FR-UI-18 `[FIXED]` — the in-program guide is rebuilt (D-266).** Previous state: the guide shipped in M5, was deleted by the GUI rebuild (`2a7bd0b`), and the matrix still claimed it done (D-265). New state: the Help tab renders the embedded `docs/USER_MANUAL.md` with a searchable section list, highlighted matches, F1/Escape keyboard behaviour, and "?" deep links from every config field. Parser defects found during the rebuild (level-3 headings treated as sections, tagged code fences swallowing the document, tables, numbered markers, wrapped prose) are fixed and tested. | §5.1 (FR-UI-18), §10 |
| v1.17.4 | 2026-12-15 | **B-014 ruled — a load adopts stage names only, never the count (FR-UI-49 `[UPDATED]`).** Previous state: 9C shipped names-only adoption as a partial implementation of the brief, with the count question open in B-014. New state: the owner ruled the narrowed behaviour correct on 2026-12-15 (D-264). A load while `StageListProvenance.Default` adopts the file's names in place only when the counts already match; a mismatch keeps the D-114 warning and the explicit *Sync stages to data* button, the only path that changes the count. No code or test changed. | §5.1 (FR-UI-49), §10 |
| v1.17.3 | 2026-12-15 | **[FIXED] Four review defects and one help omission; no requirement status changed.** (1) A Gamma spec's fitted-PDF/expected-χ² reference was built with MathNet's **rate** argument set to the scale `mean/shape`, so mean 6 / shape 3 was compared against a mean-1.5 curve; `FittedDistribution.FromSpec` now passes `shape/mean`, matching `GammaSampler` (FR-STAT-8, D-260). (2) `Patient.SystemTimeMinutes` subtracted the current stage's arrival, so a routed patient's system time covered only the last visit; it now uses `SystemArrivalTime`, matching the engine's `AverageSystemTimeMinutes` (D-261). (3) `UnstableStage.IsCapLimited` was true whenever a cap was configured; it now requires `OfferedArrivalRate > CapRate`, so the FR-VAL-1 refusal blames the daily cap only when the cap withheld demand (FR-VAL-1, D-262). (4) `errors-*.log` included Warning events; it is Error/Fatal only again per AGENTS §12.1 (D-263). (5) CLI help now lists `validate` and aligns `trace`. **Gate:** dead-state 2026-12-15, Release and Debug 0 warnings / 0 errors, **1,058/1,058 green in each** (Core 189 / Data 139 / Cli 45 / App 685); app launch logged `Application started. Main window created.` at 05:52:14. | §5.4 (FR-STAT-8, FR-VAL-1), §10 |
| v1.17.0 | 2026-11-19 | **Phase 9A built — relevance and honesty in the configuration panel (FR-UI-45 `[NEW]`, FR-UI-46 `[NEW]`, FR-UI-47 `[NEW]`, FR-UI-48 `[NEW]`).** Previous state: the data-source strip stayed visible on the manual path with no file to manage; `p_exit`/`p_bypass` stayed on screen for a one-stage network that cannot route anywhere; λ/μ/spread captions were fixed strings that could name the wrong unit after a unit or mode change; and each row carried an `Arrival distribution` dropdown plus a `Default arrival family` that claimed a per-stage arrival process the engine never samples. New state: **(1)** the strip is bound to `IsDataSourceStripVisible` on its parent `Border` and leaves the visible set in manual mode while the Input tab stays reachable as a top tab; **(2)** both routing overrides follow the stage count together and a hidden override never gates; **(3)** every caption and unit badge is composed from `FittingTimeUnits` for the active unit/mode, including the per-row μ and spread pushed from the panel; **(4)** both arrival controls are deleted, the row's Kendall first letter and option list are derived from the Model section (G/G/c retained because G names no family), and the removed control's place is taken by a read-only inflow line formatted from 9P's topology — 9A computes neither number. **Gate:** full App suite **661/661 green** at time of writing; Release/Debug and dead-state verification recorded in `docs/PROGRESS.md`; §18 evidence `phase-9a-fit-mode.png`, `phase-9a-manual-mode.png`. **Numbering note:** FR-UI-44 is reserved by Phase 9Q on `feat/theory-tab` and is deliberately not reused here; the header was also v1.16.3 while the changelog already held v1.16.4, so this bump corrects that drift. | §5.1 (FR-UI-45, FR-UI-46, FR-UI-47, FR-UI-48), §10 |
| v1.16.4 | 2026-11-16 | **Phase 9P built — one unit axis, one μ resolver, one ρ topology, one honest Start gate (FR-UI-41 `[NEW]`, FR-UI-42 `[NEW]`, FR-UI-43 `[NEW]`, FR-STAT-12 `[NEW]`, FR-STAT-11 note).** Previous state: two independent unit selectors could disagree — the *Distribution fitting unit* changed only the fit report while the *Time unit* drove λ, and neither governed σ; a typed per-stage μ was dead last in the precedence chain, so a stage the data covered could not be overridden, and the row's "(fitted)" badge was a sticky flag that could outlive an override; the ρ beside the configuration used `λ / (c·μ)` and ignored exits and bypasses while the run propagated mass, so the same stage could read two different ρ; the Start gate inspected hidden fields and could disable Start with an empty explanation. New state: **(1)** `TimeUnit` is the only unit state and has five members (`minutes`, `seconds`, `hours`, `days`, `sessions`); both converters handle all five and are mutual inverses; the second selector and its plumbing are deleted; one selector governs λ, both μ entries and the service spread, with the Gamma shape `k` unitless and the arrival spread still in minutes. **(2)** `ResolveMu` is the only precedence chain; fitted wins by default and an explicit edit (typed against a visible fitted value) reaches `ManualServiceRates`; `MuProvenance` replaces the sticky flag; the μ field is always visible with the fitted value as its placeholder. **(3)** the preview builds the run's `NetworkTopology` and reports `RhoFor(i)`, with `—` for a half-typed form; routing edits recompute it; the routing indices are named helpers shared with the coordinator. **(4)** the gate is built from visible/in-use fields only, `p_bypass` blocks and names itself, the banner names the section and the red fields, and an `IsAutoFitting` reason is reserved for the data-load phase. **Gate:** Release **and** Debug `--no-incremental` 0 errors / 0 warnings, full suite **992/992 green in both** (Core 183 / Data 139 / Cli 45 / App 625); dead-state restore/build/test/launch verified; §18 evidence `phase-9p-time-unit-selector.png`, `phase-9p-time-unit-hours.png`. | §5.1 (FR-UI-41, FR-UI-42, FR-UI-43), §5.3 (FR-STAT-11, FR-STAT-12), §10 |
| v1.18.0 | 2026-11-19 | **Phase 8Z built — the waiting-time histogram becomes readable and censored waits are no longer lost (FR-UI-4 `[UPDATED]`, D-224; branched from the 8Y tip before merge, D-254).** Previous state: 16 equal-width bins over `[min, max]` meant one long outlier flattened the 13% non-zero waits into stubs, labels were three-decimal brackets, the Y axis was unnamed with fractional ticks, and the log option was unexplained; a first bar that always dominated read as a mystery. New state: a dedicated `0` bar, up to ten fixed-width positive bins from the ladder `{0.5, 1, 2, 5, 10, 15, 30, 60}` chosen from the 95th percentile, and a `> N` overflow bar only when non-zero; short range labels, named axes (`Waiting time (minutes)` / `Patients per bin`), integer Y ticks, a named log axis with a "hides empty bins" caption note, and a caption that explains the zero mass and any censored waits. `StageMetrics.UnfinishedWaitSamples` records wait-so-far for patients still queued when a run stops early, kept separate from `WaitingTimeSamples` so averages are untouched; every GUI run drains, so the note only appears on early-stopped (`maxCompletedPatients` / `trace --patients`) runs. **Gate:** Release and Debug `--no-incremental` 0 errors / 0 warnings, full suite **993/993 green in both** (Core 186 / Data 139 / Cli 45 / App 623); §18 evidence `phase-8z-wait-histogram-linear.png` and `phase-8z-wait-histogram-log.png`. | §5.1 (FR-UI-4), §10 |
| v1.17.0 | 2026-11-19 | **Phase 8Y built — the queue chart drops closed time and shows the drain tail (FR-UI-40 `[UPDATED]`, D-223).** Previous state: `All sessions` plotted the absolute simulation clock, so closed nights and Fridays/Sundays squeezed the useful shape into a fraction of the axis; selecting one session pinned the axis to 0…165 and clipped patients still draining after the arrival window. New state: `All sessions` projects each sample into a per-session slot with a 3-unit display gutter and `Day n` / `Day n +m` labels, keeps an empty slot for every open session, and breaks the line at each seam; a selected session keeps samples past 165 up to its last drain sample and draws a dashed `arrivals close` marker at 165. Plain-horizon runs are unchanged. The axis is display-only on the compressed view and must never be read as a minute count. **Gate:** Release and Debug `--no-incremental` 0 errors / 0 warnings, full suite **975/975 green in both** (Core 183 / Data 139 / Cli 45 / App 608); §18 evidence `phase-8y-queue-operating-axis.png` and `phase-8y-queue-session-drain.png`. | §5.1 (FR-UI-40), §10 |
| v1.16.9 | 2026-11-18 | **Phase 9Q.3 — mean-wise Theory display `[UPDATED]` (FR-UI-44, D-250).** Previous state: switching to Mean-wise rewrote the left-hand λ/μ boxes to the typed means (`0.5 → 2`, `0.8 → 1.25`) but the right-hand worked substitutions still printed the old rate numbers (`0.5 / 0.8`), and the fields were still labelled "Arrival/Service rate" with unit `/ time`, so a reader could not trace the answer back to what they typed. New state: each mean-wise substitution shows the reciprocal of the typed mean followed by its evaluation (`ρ = (1 / 2) / (1 / 1.25) = 0.5 / 0.8 = 0.625`; same inversion on Wq, Lq, W, L), and the fields switch to "Mean inter-arrival time 1/λ" / "Mean service time 1/μ" with unit `time` and mean watermarks; validation errors name the visible label. Core's `AnalyticalModels.TryCompute` stays the single arithmetic authority and the formula sheet stays in rate notation — no second formula set. Rate-wise output is byte-for-byte unchanged and the mode-parity test still passes. **Gate:** dead-state Release **and** Debug 0 errors / 0 warnings; full suite **1032 green in each** (Core 183 / Data 139 / Cli 45 / App 665), Phase9Q filter **38/38 in both**; two §18 frames re-rendered at 1200×760. | §4 (FR-UI-44), §10 |
| v1.16.8 | 2026-11-18 | **Phase 9Q.2 — owner audit `[FIXED]` / `[REMOVED]` (D-248, D-249).** Previous state: package provenance was recorded piecemeal, three advisories were open through transitive packages, and Theory-tab comments had never been checked for false success claims or alibis. New state: every direct/transitive package and every source import was inventoried against the single registered NuGet source (133 resolved packages, hash-matched with signature metadata; no suspicious import); `Tmds.DBus.Protocol 0.21.3`, `System.Net.Http 4.3.4` and `System.Text.RegularExpressions 4.3.1` were pinned without upgrading parent frameworks and `--vulnerable --include-transitive` is clean; all Theory comments (XML docs, inline `//`, XAML `<!-- -->`) were removed, overriding the general XML-doc rule for those six files only. **Two defects the comments concealed were fixed, not reworded:** the Variability caption now names all five entry forms for every model, and a blur-created inline error clears immediately when the field becomes valid (FR-UI-17). No functional requirement changed; FR-UI-44's evidence gained three tests. **Gate:** dead-state Release and Debug 0 errors / 0 warnings, full suite **1025 green in each** (Core 183 / Data 139 / Cli 45 / App 658), Phase9Q filter **31/31 in each**, two §18 frames re-rendered at 1200×760. | §10 |
| v1.16.7 | 2026-11-18 | **Owner audit request `[NEW]` — dependency supply-chain review and Theory-comment truthfulness review.** Previous state: package provenance had been recorded only piecemeal in decisions (notably D-116 for LiveCharts2 and D-151/D-144 for MathNet), and Theory-tab comments had not been examined for false success claims, apparent success reporting, or alibi wording. New state requested: inventory all direct and transitive packages plus all source imports; verify every direct package against its authoritative upstream and the active NuGet source, then audit, rectify and remove all comments in the Phase 9Q Theory work. No functional requirement changes; any real defect found by the comment audit must be fixed rather than merely reworded. | §10 |
| v1.16.6 | 2026-11-18 | **Phase 9Q.1 — FR-UI-44 `[UPDATED]` / `[REMOVED]` / `[NEW]`, D-247.** Owner review of the running Theory tab. Previous state: three spread entry forms (CV, variance, second moment); several formulas shared a line in the sheet; the worked table showed only the symbol and packed substitution steps together; the `60·Lq` row was labelled "Wait min/h" (read as one customer's impossible 62.5-minute wait); a redundant standalone "P(wait) = ρ by PASTA" caption sat under the table; identical M/M/1 and M/G/1 answers were reported as a suspected bug. New state: five spread forms adding **standard deviation σ** and **squared CV (C²)**; an amber **exponential-spread hint** explaining why the models coincide (correct maths — Pollaczek–Khinchine reduces to Erlang-C at Cs² = 1); a dedicated **full-name column** beside each abbreviation; **one arithmetic step per substitution line** and **one formula per sheet line**; the row relabelled **"Aggregate customer wait per hour"** with "total across all customers"; the PASTA caption **removed**. No Core formula, engine or test vector changed. **Gate:** dead-state Release **and** Debug 0 errors / 0 warnings; full suite **1022 green in each** (Core 183 / Data 139 / Cli 45 / App 655); Phase9Q filter **28/28**; §18 frames re-rendered at the declared 1200×760; app relaunched for owner verification. | §4 (FR-UI-44), §10 |
| v1.16.5 | 2026-11-18 | **Phase 9Q built — FR-UI-44 `[NEW]`.** Previous state: the shell had three tabs (Simulation | Input | Help) and textbook-theory questions were worked on paper; the only analytic code was the Results panel's steady-state comparison widget. New state: a **Theory** tab between Input and Help for exactly M/M/1, M/G/1 and G/G/1, single server only, with rate-wise/mean-wise input, CV/variance/second-moment variability, worked substitutions, an expandable formula sheet, and a prominent G/G/1 approximation notice that omits P(wait). Arithmetic reuses Core `AnalyticalModels.TryCompute`; Core/CLI wording changes to "two-moment approximation; exact when Ca² = 1" without changing any formula. **Owner ruling:** the tab must not depend on the uncommitted 9P unit helper — a private `TimeUnit`→`FittingTimeUnit` name bridge delegates to `FittingTimeUnits.MinutesPerUnit`, so the 9Q-only tree builds at HEAD. **Gate:** dead-state Release and Debug 0 errors / 0 warnings; full suite **1015 green with 9P present** and **988 green on a clean 9Q-only tree**; §18 evidence `phase-9q-theory-mm1.png`, `phase-9q-theory-gg1.png`. Decision D-246 (incl. self-containment amendment). |
| v1.16.3 | 2026-11-11 | **Phase 8X built — four usability changes requested by the owner (FR-UI-6 `[UPDATED]`, FR-UI-9 `[UPDATED]`, FR-UI-40 `[UPDATED]`, FR-TOKEN-3 note).** Previous state: all dropdowns were the custom `SearchableDropdown` (type-to-filter, × clear); a fresh launch greeted the user with a red "Cannot start: upload a usable data file…" banner before they had touched anything; the distribution fitting unit lived on the Input tab; and a placeholder **Token Generator** tab padded the shell to four tabs. New state: **(1)** every dropdown is now the platform-standard ComboBox wrapped in `Controls/DropdownField.axaml` — prebuilt, keyboard-familiar, no filter box; the custom control and its 4 tests are gone (D-218). The owner asked for FluentAvalonia's ComboBox, but FluentAvalonia 2.5.1+ requires Avalonia 11.3.12 while the project pins 11.3.3, and its theme replaces the app-wide theme — the built-in ComboBox that FluentAvalonia merely restyles was chosen instead (deviation explained in D-218). **(2)** the Start-blocked banner is silent until the user's first click or keystroke **inside the configuration panel**; the Start *gate* is unchanged — detection uses tunnelled pointer/key events, so passive focus on window activation still starts clean (D-220, FR-UI-9 `[UPDATED]`). **(3)** the fitting-unit dropdown moved (not mirrored) from the Input tab's Distribution-fit section to the Simulation tab's **2 · Model** section after Significance level; `InputTabViewModel` remains the single owner and the Input-tab cards keep redrawing on change (D-219, FR-STAT-11 unchanged). **(4)** the placeholder Token Generator tab was deleted; the shell is **Simulation \| Input \| Help**, Help is `TabIndex=2`, and FR-TOKEN stays planned work (D-221). A comprehensive step-by-step manual was added at `docs/USER_MANUAL_FULL.md`, with the compact `docs/USER_MANUAL.md` pointing to it (D-222). Histogram redraw on unit change was re-verified end-to-end (Phase 8W work, unchanged). **Gate:** Release **and** Debug `--no-incremental` 0 errors / 0 warnings, full suite **966/966 green in both** (Core 183 / Data 139 / Cli 45 / App 599); §18 evidence `phase-8x-dropdown-open.png`, `phase-8x-fitting-unit-selector.png`, `phase-8x-fitting-unit-hours.png`. | §5.1 (FR-UI-6, FR-UI-9, FR-UI-40), §5.3 (FR-STAT-11), §5.5 (FR-TOKEN-3), §10 |
| v1.16.2 | 2026-11-11 | **Phase 8W built — the Input tab fits and reports in a selectable time unit (FR-STAT-11 `[NEW]`).** Previous state: every fit was minutes-only; the Parameters section had a **Time unit** selector for *typed* lambda/mu, but there was no way to fit or read a fitted distribution in hours, days or sessions, and the histograms had no unit selector, so reporting per hour meant converting every number by hand. New state: one **Fitting unit** dropdown governs the inter-arrival fit and every stage's service fit; the same minute samples are rescaled before fitting, so fitted parameters, bins, axis labels and captions move to the chosen unit while the chi-square statistic, p-value and verdict stay identical by construction. Fitted lambda readouts state the unit and say "converted from minutes"; a fitted mu in the Parameters section states the fit unit and the manual-unit equivalent. The engine, run outputs and trace clock stay per minute, the unit is never persisted and never stored in a preset, and the CLI `fit`/`simulate-data` gain `--fit-unit`. **Gate:** Release **and** Debug `--no-incremental` 0 errors / 0 warnings, full suite **965/965 green in both** (Core 183 / Data 139 / Cli 45 / App 598); §18 evidence `phase-8w-fitting-unit-hours.png`. | §5.3 (FR-STAT-11), §10 |
| v1.16.1 | 2026-11-09 | **Phase 8T.3–8T.5 built — the queue chart selects a session, the trace becomes a table, and the results panel becomes one sequence (FR-UI-37 `[NEW]`, FR-UI-39 `[NEW]`, FR-UI-40 `[NEW]`, FR-STAT-10 `[NEW]`, NFR-11 `[NEW]`, FR-UI-35 `[UPDATED]`).** Previous state: the queue-length chart plotted every session on one absolute-clock axis; the event trace was a single `SelectableTextBlock` of pre-formatted text (12,371 lines in a four-day run, 3,201 of them rejected arrivals); the run header and the trace were pinned `Auto` rows around a `*` widget row, which D-195 measured at 101 px of a 420 px window. New state: **8T.3** adds an `Operating session` `SearchableDropdown` (`All sessions` + `Day n (Weekday)` from run metadata, closed days never offered); selecting one filters the samples, rebases the x-axis to minutes-from-open, pins 0…165, applies decimation per selection, and resets to `All sessions` on a new run. **8T.4** carries `TraceEvent` records through `RunOutcome`, projects them onto a virtualised nine-column table (serial, minutes, clock, type, patient, stage, server, queue, detail) and adds one muted note naming both rejected-arrival reasons and the run total; the engine counts every arrival the calendar refused. **8T.5** collapses the results panel to one `ResultsScroller`: header + Customise first, widgets, trace last, bottom buffer kept. The trace virtualises inside that one scroller via `ItemsControl` + `VirtualizingStackPanel` rather than a nested `ListBox` or a new `ItemsRepeater` package (D-215). The pinned-row tests were **replaced, not repaired**. **[FIXED]** the 8T.3 axis work changed a categorical `Labeler` assignment to `??=`, and LiveCharts2's non-null default printed bare indices; the labeler is now assigned unconditionally (D-216). **Gate:** Release **and** Debug `--no-incremental` 0 errors / 0 warnings, full suite **951/951 green in both** (Core 183 / Data 134 / Cli 42 / App 592); §18 evidence `phase-8t3-queue-session-selected.png`, `phase-8t4-event-trace-table.png`, `phase-8t5-results-one-sequence.png`. | §5.1 (FR-UI-35, FR-UI-37, FR-UI-39, FR-UI-40), §5.3 (FR-STAT-10), §6 (NFR-11), §10 |
| v1.16.0 | 2026-11-07 | **True general-arrival simulation (FR-SIM-3 `[UPDATED]`, FR-STAT-5 `[UPDATED]`, FR-VAL-6 `[UPDATED]`).** Previous state: the arrival dropdown was fitted and displayed but the engine always sampled exponential inter-arrivals; the analytical widget therefore hard-coded Ca² = 1 and G/G/c always equalled M/G/c; the CLI labelled `--cs2 ≠ 1` a sensitivity analysis because it could not sample a non-exponential service time; and the D-137 steady-state gate left the widget permanently empty on a clinic day. New state: `NetworkTopology.ArrivalDistribution` selects the engine's inter-arrival sampler (null keeps the legacy Poisson path, so D-054 is bit-identical); the form exposes every family with its spread parameter and relocates the spec onto the resolved λ with `WithMean` (Ca² preserved); `TryCompare` enforces per-model applicability (M/M/c: exponential arrivals + service; M/G/c: exponential arrivals; G/G/c: any) with named, actionable refusals; the widget offers a dedicated 100,000-minute validation run that leaves the results panel untouched; `validate --ca2/--cs2` samples Gamma/Deterministic distributions and every report row is now a real validation. `validation_report.txt` regenerated: M/M/c 2.69 % PASS, M/G/c 1.70 % PASS, G/G/c 0.66 % PASS at seed 42. Tests 912 → 936. | §5.1 (FR-SIM-3), §5.4 (FR-STAT-5, FR-VAL-6) |
| v1.15.0 | 2026-11-04 | **Analytical model battery + validation report (FR-STAT-5 `[UPDATED]`, FR-VAL-6 `[NEW]`).** Previous state: the analytical widget computed M/M/c only and refused any run with a non-exponential service stage, so a Normal/Gamma/Lognormal/Uniform run had no analytical reference at all; `validation_report.txt` did not exist. New state: `AnalyticalModels` (Core) computes M/M/c exactly and M/G/c, G/G/c by Allen–Cunneen, reading Cs² from the configured per-stage `DistributionSpec` (never a refit, D-157); the widget gains a model selector; the CLI gains `validate`, which writes `validation_report.txt` with the model, formula, inputs, Δ% and the 5% verdict, and refuses a transient horizon instead of reporting one. | §5.4 (FR-STAT-5, FR-VAL-6) |
| v1.14.1 | 2026-10-04 | **Phase 8T.1 built — the horizon counts operating sessions (FR-SIM-12).** **[NEW]** `ClinicSession` + `ClinicCalendar.EnumerateSessions` resolve `Days = N` to the Nth **open** day; `CalendarGate` derives `StopTime` from the last open block, sizes every per-session array from the session list, and resets the admission cap per operating session; `SimulationResult.Sessions` exposes ordinal, weekday and block index. Previous state: `Days` counted calendar blocks, so `Days = 4` from Saturday ran Sat/**Sun**/Mon/Tue, the Sunday produced a `0` backlog and `0.0` drain in every average, and arrivals stopped at `3×1440+165 = 4 485` minutes instead of `4×1440+165 = 5 925`. New state: Sat/Mon/Tue/Wed, no closed-day entry anywhere. **[UPDATED]** the Config field is labelled **Operating days** with a tooltip naming the closed days, and the validation message, calculations receipt, CLI `--days`/`--cap` help and `USER_MANUAL` use operating-session wording. **[NEW]** the results header names the resolved sessions (`4 operating sessions: Day 1 (Sat) · Day 2 (Mon) · …`), and the CLI prints them under `Sessions`. `SimulationResult.AdmittedPerDay` / `ScreeningAdmittedPerDay` / `BacklogPerDay` / `DrainPerDay` were **renamed** to `*PerSession` (D-199); `GeneratorDays` keeps its name on both `SimulationParameters` and `SimulationResult` but now carries a session count. **[FIXED] CLI `--start-day` was silently ignored** (D-205): the flag was parsed, validated and echoed while the engine was handed a Monday calendar, so `--start-day Saturday` simulated Mon/Tue/Wed/Thu beneath a receipt that said Saturday — the same shape of defect as D-176, and invisible to a test that exercised the flag only at its default. **[FIXED] pinned trace ceiling 208 px → 200 px** (D-204): the new header line made the three pinned rows 426 px in a 420 px window and Avalonia's Grid resolved the overflow by shrinking the *header*, overlapping the widgets; the 8S middle-row floor is preserved and the pinned box gives up 8 px instead. **[FIXED]** four documentation defects (`FR-STAT-10` named a nonexistent `App/Models/RunOutcome.cs`; the coverage denominator "grew by ten" not eight; D-199 said "8 sites" over nine and gave a 4 944-minute span where the window closes at 5 925; a stray blank line split the FR-UI matrix so a scripted count read 89 rows instead of 92). **Gate:** Release **and** Debug `--no-incremental` 0 errors / 0 warnings, full suite **879/879 green in both**; `FR-SIM-12` is `[~]` not `[x]` — §18 requires an executed click sequence and this host has no image input (D-089). 8T.2-8T.5 unchanged and still planned. | §5 (FR-SIM-12, FR-UI-24, FR-SIM-8), §10 |
| v1.14.0 | 2026-10-04 | **Phase 8T planned — six owner requests recorded before any of it is built.** (1) **FR-SIM-12 added** — the day count is a count of **operating sessions**; closed days are skipped and not counted, `StopTime` comes from the last **open** block, every per-session figure is indexed by session ordinal so a closed day produces no row, and the result carries session count + ordinal + weekday so the UI can label `Day 1 (Sat)`. FR-SIM-8 and FR-UI-24 amended to match; the clock stays block-indexed, so the change is to the gate and the projections, not the arithmetic. (2) **FR-STAT-9 added** — per-session served counts and per-session mean wait/queue length; `WaitingTimeSamples` becomes timestamped, which the histogram and output-side chi-square consumers read unchanged. (3) **FR-UI-38 added** — Per-session totals, one row per session per stage. (4) **FR-UI-40 added** — queue-length chart gains an operating-session selector with a minute-of-session axis. (5) **FR-UI-39 + FR-STAT-10 + NFR-11 added** — the trace renders as a virtualised table of the engine's structured `TraceEvent` records, with a subtle side note for not-admitted arrivals. (6) **FR-UI-35 amended, FR-UI-37 added** — the trace's **pinning is withdrawn**: the run header and the trace join the widgets in one inline sequence with one scrollbar, because D-195 measured the pinned rows costing the scrolling middle 101 px of a 420 px window. FR-UI-35 keeps only what survives — always in the flow, never toggleable, a stale preferences entry cannot hide it. FR-UI-11's pinned Start button is explicitly untouched. Decisions D-199..D-203. Recorded **before** implementation, so no requirement here describes code that does not exist. | §4.1, §5.1, §5.3, §5.4, §6, §8, §10 |
| v1.13.1 | 2026-10-03 | **Phase 8R.1 accepted; three owner rulings recorded, no functional change.** (1) The index-based bypass reformulation is **verified empirically**, not argued: a worktree at 8Q.2 (`da5511c`) and the 8R tree given the same harness, differing only in the skip index, produced **bit-identical** FNV-1a64 hashes (interarrival `A99F0EA406FFBDD8`, Reception `32A2B933FC2C53A2`, Screening `AB7C172BE91850F1`, Doctor `090539E170F904DE`), identical served counts (85/58/59) and identical doubles. The earlier claim rested on a green suite whose FNV-1a64 literals ran on a topology with **no bypass**, so it could not detect a moved draw; the correction is recorded in D-189 and stands. (2) The results table now averages **each stage's own** per-session series — the earlier system-wide average repeated on every row made two stages with different backlogs identical on a clinic week. `StageMetrics.BacklogAtClose` and `DrainMinutes` are **unchanged in meaning** (the final session); `BacklogAtCloseBySession` / `DrainMinutesBySession` carry the per-session detail, and both figures are labelled wherever they co-occur. (3) The total-drain summary is ruled to **remain on the final-session scalars**, `max()` and never a sum. Phase 8R.1, D-193. | §5.1 |
| 2026-10-03 | **Phase 8R — cap field, effective λ, index-based bypass, backlog & drain** (`fix/phase-8r`, Core + App + docs): D-189 bypass is derived from the stage COUNT (`S = n − 2`, `D = n − 1`) and drawn at arrival when `S = 0` or on completion of `S − 1` otherwise, with no stage-name comparison in the engine; a two-stage file runs instead of being refused. D-190 adds the `DailyCap` field (default 85, both calendar modes, session-length-derived rate) applied only to Screening-bound admissions, leaving the bypass stream unthrottled, with the stability refusal reporting both the fitted and the cap-derived λ. D-191 adds per-stage `BacklogAtClose`/`DrainMinutes` and a per-session series shown as a Performance Measures table. D-192 records why the capture-gated assertions return early instead of faking (D-178). Tests +35 (789 → 825). Evidence `logs/screenshots/phase-8r-{cap-field,backlog-drain,2stage-bypass}.png`. **Launch steps unchanged.** | Simulation, results, UI |
| v1.0.0 | 2026-09-13 | Initial complete draft | All |
| v1.0.1 | 2026-09-13 | Owner clarifications applied (2026-09-13): `departure_stage = Reception` warn + excluded from `p_exit`; run-mode/horizon semantics defined; ρ guard uses effective per-stage arrival rate; engine N-stage generic from day one; demo (2026-09-16) scoped to load→fit→chi-square→run via CLI. OQ-1..4 remain open. | §4, §5, §8, §10 |
| v1.1.0 | 2026-09-13 | Per-stage stability model: FR-VAL-1 rewritten (ρᵢ = λᵢ/(cᵢ·μᵢ), λᵢ derived from external λ₀ and routing probabilities, refusal reports ALL unstable stages); new FR-STAT-6 (per-stage ρ display in results panel); CONTEXT §2.3 extended with per-stage ρ + routing explanation; decision D-015. | §4, §5, §8, §10 |
| v1.2.0 | 2026-09-13 | Per-server utilisation: new FR-DATA-10 (optional server-ID columns → historical per-server validation, never rejects); new FR-STAT-7 (simulated per-server utilisation always available, stage-level = mean of per-server, imbalance flag when max−min > 0.15 on both sources, random-among-idle assignment); operating time defined as first-arrival → last-service-end per day; CONTEXT §5.7; decisions D-016..D-018. | §4, §5, §10 |
| v1.3.0 | 2026-09-13 | Charts: new FR-UI-4 (LiveCharts2 charts in results panel: histogram + fitted PDF, chi-square bars, per-server utilisation bars, P2 queue-over-time + waiting-time histogram; presentation layer only); new FR-STAT-8 (visual output for fits, histogram bin count = chi-square bin count); new NFR-6 (chart render < 500 ms / 10k points, downsampling, non-blocking); success criteria + §4.1 bullets; CONTEXT §6 Visual Output Analysis added, later CONTEXT sections renumbered (SPSS→§7, Validation→§8, Glossary→§9, References→§10); decision D-019. Charts belong to M5, with M1 statistics collector and M2 fitting exposing the binned/PDF/series data. | §4, §5, §6, §7, §10 |
| v1.4.0 | 2026-09-14 | New M5 UI/UX requirements: FR-UI-5..21 (welcome panel, searchable dropdowns, disabled-field treatment, tooltips, accessibility feedback, themed dialogs/toasts, scrollable+collapsible config panel, clear-all, customisable results panel, full tab navigation, labels+placeholders, invalid-field highlighting, in-program guide, presets, data preview table, empty startup) and NFR-7..10 (accessibility baseline, consistency, preset portability, preview performance). Decisions D-060..D-076. | §5.1, §6, §8 |
| v1.5.0 | 2026-09-18 | New FR-UI-22/23/24 for time unit, parameter mode, and time-span presets (Phase 7A). FR-UI-22 marked `[~]` pending results-caption unit display. | §5.1, §6 |
| v1.11.1 | 2026-10-03 | **[FIXED] FR-UI-17 in the data preview** — `PreviewRow` has computed `RowBackground`, `RowBorderBrush` and `RowBorderThickness` since D-080, but the `DataPreviewTable` `DataTemplate` bound none of them, so a row the validator rejected rendered identically to a good one: **no red border, no icon, no reason**. Previous state: the computed values were discarded at render time and FR-UI-20's "invalid rows inherit the FR-UI-17 error treatment" promise was unmet while FR-UI-20 nonetheless read `[x]`. New state: the three values are bound on the row's `Border`, an inline issue icon appears in a fixed-width leading gutter and carries the validator's specific reason as its tooltip and accessible name, and the row itself is hoverable for the same reason. Three rendering tests (`DataPreviewInvalidRowTests`) assert the treatment on the realised elements, and each fails against the pre-fix template. **Serial header unified** — the three tables added in 8Q.5 read `No.` while the 8Q.3 per-stage table read `#`; owner ruling 2026-10-03 is `#` everywhere. Phase 8Q.6, D-188. | §5.1 |
| v1.11.0 | 2026-10-03 | **FR-UI-36 added** — every listing table in the Results panel carries a contiguous serial-number column; numeric columns are right-aligned and text columns left-aligned, in headers and bodies alike; a label:value list is explicitly *not* a listing table and carries no serial number; the per-server detail listing becomes a real table with separate utilisation, contribution and stage-utilisation columns instead of pre-formatted monospace strings. Phase 8Q.5, D-187. | §5.1 |
| v1.10.0 | 2026-10-03 | **FR-UI-35 added** — the event trace is permanently visible after a run, pinned below the scrolling widget body rather than placed inside it, scrolls internally within a fixed maximum height, is absent from the Customise-results selector, and a pre-existing preferences file that lists it loads with the stale entry ignored. **FR-UI-34 amended** — the Stability bands text, previously numbered FR-UI-35, is merged into FR-UI-34 verbatim; the number is reused for the trace so the two related performance requirements stay together. **FR-UI-14 amended** — "Event trace (M4 output)" removed from the toggleable options list, because FR-UI-35 makes it permanently visible; the default-view sentence corrected with it. Phase 8Q.4, D-184. | §5.1 |
| v1.9.0 | 2026-10-03 | **FR-UI-34 added** — Performance Measures section: system totals, per-stage table with a `#` serial column, and a stability subsection with the bottleneck named. **FR-UI-35 added** — stability bands green `< 0.9` / amber `[0.9, 1)` / red `>= 1`, decided by one pure Core function. Phase 8Q.3, D-183. The always-visible trace (referred to as FR-UI-34 in `TODO.md` prose but **never given a PRD requirement**, so this number is free) is **deferred to 8Q.4** and deliberately NOT recorded here, so no requirement describes behaviour the code does not yet have. | §5.1 |
| v1.8.0 | 2026-10-03 | **FR-DATA-14 added** — direct-to-doctor detection, `p_bypass = bypass rows ÷ all arrivals`, and the three blank-cell forgiveness rules it implies. **FR-SIM-11 added** — direct-to-doctor routing: `BypassProbability` + validated stage indices, exit draw before bypass draw, no RNG draw when disabled, `EndService` emitted after both decisions, and per-stage inflow as a sum over routes. **FR-DATA-6 amended** — the `p_exit` denominator is the screened population, reported as `ScreenedPatients`; a file with no screened patients is rejected. Phase 8Q.2, D-179, D-180, D-181, D-182. | §5.2, §5.3 |
| v1.7.0 | 2026-10-03 | **FR-UI-31 added** — per-stage recorded server count on the Input tab. **FR-UI-32 added** — historical stage utilisation with a named observed/spanned divisor, a printed division, and an unclamped above-100 % warning. **FR-UI-33 added** — one-time "Use for simulation" seeding of the Stages counts. Phase 8Q.1, D-178. FR-DATA-6 (p_exit) and the bypass/denominator rulings are **deferred to 8Q.2** and are deliberately NOT recorded here, so no requirement describes behaviour the code does not yet have. | §5.1 |
| v1.6.0 | 2026-09-29 | **FR-UI-24 rewritten** — time-span presets removed, diagnostic-only Duration dropdown (D-174). **FR-UI-30 added** — observation window and dual λ estimates (D-172, D-173). **FR-DATA-12 added** — optional `session_date` column. **FR-DATA-13 added** — two arrival-rate estimates. **FR-SIM-5 clock corrected** to 8:15 AM. **FR-DATA-11 removed** — never implemented and superseded by FR-DATA-12/13. | §5.1, §5.2, §5.3 | **FR-UI-29 corrected** — the clause requiring reuse of the themed confirmation dialog had been superseded by D-165 (dedicated resizable window) and D-169, and was never updated here, so the source of truth contradicted both the code and the decision log; the arrival block now also requires the run's own estimate and a checkable division (D-176).| v1.17.2 | 2026-11-19 | **Phase 9C built — the run follows the uploaded data (FR-UI-49 `[NEW]`).** Previous state: a loaded file supplied fitted lambda/mu and routing probabilities to the engine, but the distribution families were whatever the panel happened to show, the fitted values and their sources were invisible, and an override was indistinguishable from an auto-fill. New state: **one** off-thread `AutoFitService` pass per load writes the winning families and spreads (never mu — the 9P resolver owns it); every auto-filled field discloses its chi-square p-value and every explicit edit warns with the data winner and the chosen value, with a one-click `[Use the data fit]` reset; `p_exit`/`p_bypass` disclose the effective value always and auto-fill the fields only while the Parameters channel is live; the Input Analysis caption names the data winner second when the run family was overridden. All provenance is in-memory. **Partial:** stage-list reconciliation adopts names in place when counts match but not the count itself — D-236/B-014 records the conflict with the established mismatch-warning requirement. **[FIXED]** the load path no longer dereferences a null Kendall notation when Avalonia's ComboBox pushes a null `SelectedItem` (D-259, v1.17.1). **Gate:** App Debug build 0 warnings / 0 errors; `Phase9CAutoFitTests` 21/21 and full App suite 685/685 green at time of writing; headless section 18 frame `phase-9c-disclosures.png`. | section 5.1 (FR-UI-49), section 10 |
| v1.17.1 | 2026-11-19 | **[FIXED] Null Kendall notation on the 9C auto-fit load path.** Previous state: when the fitted arrival family replaced the stage's `ModelOptions`, Avalonia's two-way ComboBox pushed a null `SelectedItem` into `StageRow.SelectedModel`, and `RebaseModelNotation()` dereferenced it — `NullReferenceException` on every file load that fitted a non-M arrival family. New state: the rebase re-seeds a valid notation from the current options when the field is null/empty (Phase 9C, D-232). Verified by the headless `Phase9CScreenshots` walkthrough, which failed with the stack trace before the fix and passes after. No requirement ID changed. | §5.1 |


### FR-UI-WS [UPDATED] 2026-12-21
Previously fixed navigation, stacked input analysis and run-time refusal. Provide collapsible navigation, top input actions, right-side analysis, styled Help and parameter fields, and live FR-VAL-1 feedback without changing the threshold.

[FIXED] 2026-12-21 FR-UI-WS. Cap and diagnostic-mode edits could leave old loads on screen. Recalculate on either edit. Angle histogram labels for the narrower analysis pane.

[FIXED] 2026-12-21 Local backport of db6bf33. Preserve existing preset filename case and verify the exponential RNG stream portably while retaining Linux sample digests. Previously Windows reported two platform-dependent failures.

[UPDATED] 2026-12-21 FR-UI-37. The virtualized trace could grow after reaching the bottom. Keep the final row reachable on one scroll to the end.


[UPDATED] 2026-12-21 FR-UI-34. Replace the plain run summary and uneven totals with a dashboard matching the startup screen. Preserve metrics, widget choices, calculations and trace.

[NEW] 2026-12-21 FR-UI-ABOUT. Previously credits were limited to the welcome screen and the rail ended with Help. Add About after Help with group and teacher details, use the full name Syed Zayan Ali and improve navigation and dashboard icons.


[FIXED] 2026-12-21 FR-UI-9 / FR-VAL-1. Clearing and retyping a valid server count could retain the missing-server refusal. Refresh eligibility on each edit while preserving all per-stage stability checks.

[NEW] 2026-12-22 FR-NET-VERIFY — Connected network audit and observed stage inflow. Previous behavior: absent or partial. New behavior follows owner request.

[NEW] 2026-12-22 FR-STAGE-LIMIT — One to three stages with non-destructive rejection. Previous behavior: absent or partial. New behavior follows owner request.

[NEW] 2026-12-22 FR-CSV-SAMPLE — Downloadable parser-compatible CSV samples. Previous behavior: absent or partial. New behavior follows owner request.

[NEW] 2026-12-22 FR-PRIORITY — FIFO, non-preemptive and preemptive priority with per-class statistics. Previous behavior: absent or partial. New behavior follows owner request.

[NEW] 2026-12-22 FR-CALC-WORKSPACE — Run-bound calculation workspace. Previous behavior: absent or partial. New behavior follows owner request.

[NEW] 2026-12-22 FR-PDF-REPORT — Run-bound selectable PDF report and optional appendix. Previous behavior: absent or partial. New behavior follows owner request.

### Priority branch acceptance details (2026-12-22)
- FR-NET-VERIFY: external generator only, instantaneous routes preserving patient identity, actual stage admissions over operating time distinct from offered and cap-adjusted expected rates. Steady-state comparison refuses priority queues and downstream non-Poisson inflow where not mathematically justified.
- FR-STAGE-LIMIT: one, two or three stages only, including preset and CSV validation; no silent truncation of saved data.
- FR-CSV-SAMPLE: embedded priority clinic CSV reimports through the existing parser. Optional priority column 1–10; class frequencies used for generated patients.
- FR-PRIORITY: disabled default preserves FIFO RNG behavior; priority weights normalized at sampling; stage discipline selectable; interrupted work resumes without re-sampling; equal priority uses original stage arrival order. Waiting queues remain unlimited and the existing calendar/admission cap accounts for blocked demand.
- FR-CALC-WORKSPACE: separate calculation window with section navigation and run-bound observed and analytical inputs; no rerun.
- FR-PDF-REPORT: A4 selectable vector report with shared calculations, actual topology, patient-level records, charts, optional complete recorded event appendix. UI trace remains capped; appendix retention respects the run's trace level.

[UPDATED] 2026-12-22 FR-UI-5. Static three-stage welcome diagram and generic executable icon replaced by live configuration preview and the owner-supplied clinic mark. FR-PRIORITY wording clarifies patient-level assignment and stage-level service discipline.

[UPDATED] UI-282 2026-12-22 Remove misleading welcome workflow tabs. Retain Quick Steps.

[UPDATED] UI-283 2026-12-22 Replace aggregate-only records and relative percentage bars with per-stage waits, fixed percent scales, annotated charts, Gantt, bordered tables and contributor sections.

[UPDATED] QA-284 2026-12-22 Keep setup, model, servers and results consistent, validate requested long runs, clarify diagnostic cap and constant data and preserve preset precision.

[UPDATED] UI-285 2026-12-22 Replace server-only view with patient Gantt on Results and PDF, route before destination service with arrow detail, whole minutes, HH:mm, labelled chart axes and paginated tables.

[UPDATED] UI-286 2026-12-23 Replace oversized desktop minimum with adaptive navigation and reachable Start action. Avoid discarded diagnostics and eager charts. Preserve simulation outputs.

[UPDATED] UI-287 2026-12-23 Keep the setup title and steps fixed while fields scroll. Explain analytical validation.

[NEW] UI-288 2026-12-23 Add server timelines beside patient journeys in Results and PDF.

[UPDATED] UI-289 2026-12-23 Provide horizontal preview scrolling, clear formula notation and visible outcomes for every validation attempt.
[NEW] REL-290 2026-12-23 Replace scattered local release outputs for sharing with one ignored delivery directory containing the Windows EXE and viva PDF. Clear disposable logs.
[NEW] VID-291 2026-12-23 Add a local narrated 5-7 minute demonstration of CSV import through export with 1/2/3 servers.

[UPDATED] UI-292 2026-12-23 Show model and discipline in the results header and add notation to plain metric labels.

[UPDATED] UI-293 2026-12-23 Replace retained results with a cleared dashboard on input edits or reruns. Ignore obsolete background completions.

[UPDATED] UI-294 2026-12-23 Add task-first help, historical performance, worked input calculations and clearer fit, preview and theory views.
[UPDATED] REL-295 2026-12-23 Refresh the standalone executable from 37d4709 and provide a separate project report alongside prior viva materials.
[UPDATED] REL-296 2026-12-23 Publish the verified standalone package on a dedicated branch.
[NEW] REP-297 2026-12-23 Study collected data for 1/2/3 servers, 130 cap. Deliver editable Word and matching PDF.
[NEW] VIVA-298 2026-12-23 Prepare a frontend and QA oral defence guide with project code and test evidence.
[NEW] DOC-299 2026-12-23 Consolidate operating procedures, model, project source, validation and troubleshooting in an editable manual and PDF.
[NEW] DOC-300 2026-12-23 Document initial frontend prompts and subsequent refinements in a simple PDF.

[UPDATED] FIT-301 2026-12-24 Previous: auto-select by likelihood-based score. New: select among chi-square non-rejected fits, preferring fewer parameters; report no automatic fit when none pass.

[NEW] DATA-302 2026-12-24 Provide a separately labelled synthetic 120-patient example with logical FCFS journeys and exponential timing for demonstration. Preserve collected data.

[UPDATED] UI-303 2026-12-24 Previous: fitted rows retain G/G/c and overload messages show rho. New: display concrete supported notation after fitting, and identify overloaded stages with percentage and a check-data prompt. Preserve the rho >= 1 refusal.

[UPDATED] FIT-304 2026-12-24 Replace chart-only alpha refresh with full automatic refitting. Verify imported data and publish a standalone EXE.

[UPDATED] FIT-307 2026-12-24 Remove remaining legacy score diagnostics from fit results and CLI output including JSON. Preserve chi-square selection.
[UPDATED] REL-308 2026-12-24 Refresh REL-306 standalone builds after FIT-307.

[UPDATED] DOC-309 2026-12-24 Replace obsolete scoring references in documentation and release materials with the current chi-square rule.
