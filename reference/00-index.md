# OPD Clinic Queue Simulator — Reference Documentation (Derived from Code)

Manifest and reading order. Every statement in this set is derived only from
files permitted by the input rules: source, project manifests, `project.assets.json`,
`global.json`, `appsettings.template.json`, and non-Markdown data files the code reads.
No `.md` file was used as a source. Where a fact is not present in code the set says
`UNDERIVED`.

## 1. Manifest

| File | Sections | Subject |
|---|---|---|
| `00-index.md` | — | This manifest, section map, coverage matrix link, resume block |
| `01-executive.md` | 1–2 | Executive summary; solution and project map |
| `02-packages.md` | 3 | Every direct package and every transitive package named in the graph (the 72-entry `NETStandard.Library` leaf set is described as a block), grouped, with import sites and edge citations |
| `03-entry-startup.md` | 4 | Entry points, startup sequences, CLI verbs, top-level windows |
| `04-user-journey.md` | 5 | Every user-visible flow with sequence and state diagrams |
| `05a-modules-core.md` | 6 (Core) | `OpdSimulator.Core` type-by-type walkthrough |
| `05b-modules-data.md` | 6 (Data) | `OpdSimulator.Data` type-by-type walkthrough |
| `05c-modules-cli.md` | 6 (CLI) | `OpdSimulator.Cli` type-by-type walkthrough |
| `05d-modules-app.md` | 6 (App) | `OpdSimulator.App` type-by-type walkthrough |
| `06-dataflow.md` | 7 | Primary data paths and persisted artifacts |
| `07-control-concurrency.md` | 8 | Async chains, background work, tokens, locks |
| `08-domain.md` | 9 | Domain types, invariants, schemas |
| `09-errors-observability.md` | 10 | Exceptions, catches, logging, error surfaces |
| `10-config-env.md` | 11 | Config files, env vars, flags, hardcoded defaults |
| `11-glossary.md` | 12 | Domain and code glossary |
| `12-decisions.md` | 13 | Technical decisions visible in code |
| `13-tests.md` | 14 | Test map and coverage gaps |
| `14-appendices.md` | 15 | Method, inventory, 204-type public index, `UNDERIVED` register, inconsistencies, self-assessment |
| `COVERAGE.md` | — | File × section matrix for all 291 tracked `.cs` files, plus section completeness and depth caveats |

## 2. Section map

Section 1 — Executive summary.
Section 2 — Solution and project map.
Section 3 — Package inventory.
Section 4 — Entry points and startup.
Section 5 — User journey.
Section 6 — Module-by-module code walkthrough.
Section 7 — Data flow.
Section 8 — Control flow and concurrency.
Section 9 — Domain model.
Section 10 — Error handling and observability.
Section 11 — Configuration and environment.
Section 12 — Glossary.
Section 13 — Technical decisions.
Section 14 — Test map.
Section 15 — Appendices.

## 3. Scope census (derived from `git ls-files`)

| Group | Files | Lines |
|---|---|---|
| `src/OpdSimulator.Core/**/*.cs` | 45 | 4,956 |
| `src/OpdSimulator.Data/**/*.cs` | 34 | 2,536 |
| `src/OpdSimulator.Cli/**/*.cs` | 10 | 1,967 |
| `src/OpdSimulator.App/**/*.cs` | 69 | 16,148 |
| `tests/**/*.cs` | 132 | 29,646 |
| `scripts/sample-data-generator/Program.cs` | 1 | 153 |
| **Total tracked `.cs`** | **291** | **55,406** |

Line counts from `wc -l` over `git ls-files '*.cs'` at the time of writing.
Production code (`src/` + `scripts/`) is 159 files and 25,760 lines; tests are
132 files and 29,646 lines.

## 4. RESUME FROM

Complete. All fifteen sections and `COVERAGE.md` are written; nothing in this
set is outstanding and no section is a stub.

Two things a returning reader should know before extending this set:

1. **Depth is uneven by design.** §6 documents every non-test file at
   declaration level and the engine/coordinator at method level, but the three
   largest App view models (`src/OpdSimulator.App/ViewModels/ConfigPanelViewModel.cs`, 3,570 lines;
   `src/OpdSimulator.App/ViewModels/ResultsPanelViewModel.cs`, 1,326; `src/OpdSimulator.App/ViewModels/StageRow.cs`, 990) are documented by
   public surface and driving flow rather than member by member. `COVERAGE.md`
   §"Depth caveats" states exactly where.
2. **§13 is a register of enforced decisions, not of intent.** 90 `D-`
   identifiers appear in the scanned C# and XAML (`src/` plus the C# script
   generator); 68 are expanded, 22 are named without a claimed rationale.
   Two Python-only identifiers (`D-152`, `D-156`) are noted but not expanded.
   Rationale lives outside the allowed sources.

If a future session must resume: re-read `COVERAGE.md` first — its matrix says
which section owns which file, and its summary says 159/159 non-test files and
204/204 public types are accounted for. Re-running the two census commands
(`git ls-files '*.cs' | wc -l`, `grep -rhcE '^\s*\[(Fact|Theory|AvaloniaFact|AvaloniaTheory)\]' tests`)
will show whether the counts have drifted.

## 5. Citation convention

`path:line` and `path:line-line` are relative to the repository root.
Paths are written with forward slashes. When a citation is to a project file the
extension is included (`src/OpdSimulator.App/OpdSimulator.App.csproj:18`).

Line numbers are 1-based physical lines. A file whose final line has no trailing
newline has one more physical line than `wc -l` reports, so a citation to that
final declaration can be `wc -l + 1` — for example
`src/OpdSimulator.Core/Calendar/ClinicSession.cs:31`, where `wc -l` returns 30.
The line counts in §15.A and `COVERAGE.md` are `wc -l`; the citations are
physical lines.

## 6. Verification environment (from code, not from docs)

- SDK pin: `global.json:3` — `8.0.100`, `rollForward: latestFeature` (`global.json:4`).
- All projects target `net8.0`:
  `src/OpdSimulator.Core/OpdSimulator.Core.csproj:4`,
  `src/OpdSimulator.Data/OpdSimulator.Data.csproj:4`,
  `src/OpdSimulator.App/OpdSimulator.App.csproj:5`,
  `src/OpdSimulator.Cli/OpdSimulator.Cli.csproj:5`,
  `tests/OpdSimulator.Core.Tests/OpdSimulator.Core.Tests.csproj:4`,
  `tests/OpdSimulator.Data.Tests/OpdSimulator.Data.Tests.csproj:4`,
  `tests/OpdSimulator.Cli.Tests/OpdSimulator.Cli.Tests.csproj:4`,
  `tests/OpdSimulator.App.Tests/OpdSimulator.App.Tests.csproj:4`.
- Nullable and implicit usings are on in every project (for example
  `src/OpdSimulator.Core/OpdSimulator.Core.csproj:5-6`).
- Build artifacts exist on disk (`src/OpdSimulator.App/obj/project.assets.json`,
  `src/OpdSimulator.App/bin/Debug/net8.0/Avalonia.dll`), so the package graph in §3
  is read from the actual restore output rather than reconstructed.
