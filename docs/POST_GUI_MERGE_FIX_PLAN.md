# Post-GUI-Merge Fix Plan — Remaining Gaps, Bugs and Inaccuracies

**Date:** 2026-12-22
**Status:** Plan; being applied on `fix/post-gui-gaps` after the GUI refresh merge (`321194e`, PR #2).
**Prepared from:** the four findings reported after testing, a review of
`CHI-SQUARE-CODE-SOLUTION.pdf` (proposed patch, not applied), and code
inspection of the merged tree.

**Prerequisite (met):** the GUI update branch is merged to `main` as
`321194e` ("Merge pull request #2 from KHassanTaha/feauture/ui-enhancement").
Work is on `fix/post-gui-gaps`, one short-lived branch, with a clean
baseline build and test run before changes.

---

## Summary

| ID | Item | State at plan time | Priority | Owner decision |
|----|------|--------------------|----------|----------------|
| **G1** | Chi-square binning / expected counts (PDF proposal) | Defect confirmed in code; committed sample does not trigger it | High | Open-tail representation chosen: keep `±∞` in `BinEdges` and fix consumers |
| **G2** | Exact simulation samples differ (golden hash test) | Passes on Linux; D-270 already reworked cross-platform hashing | Medium | None unless a real divergence is found |
| **G3** | Preset name capitalization | Already fixed by D-269 (`db6bf33`) | Low | None |
| **G4** | Negative service times with Normal + large spread | Code-level gap confirmed | High potential | Policy chosen: reject `σ ≥ μ/2`, redraw non-positive service draws as defence in depth |
| **G5** | Documentation inaccuracies | Concrete cases verified | Medium | `USER_MANUAL_FULL.md` kept as an optional expanded reference; `USER_MANUAL.md` remains the shipped guide |

---

## G1 — Chi-square binning and expected counts

### Finding

`BinSelector.EqualProbabilityEdges` used sample min/max as outer edges and
repaired non-increasing interior quantiles with `+1e-9`, creating
near-zero-width bins when the sample minimum sits above the first quantile.
`ChiSquareTest.Run` kept `E = n/k` for every bin, so collapsed bins carried
`n/k` expected observations with almost no probability mass → false
rejection.

### Applied fix

1. Tests first: ties regression (50 samples, 39 at 1.0), conservation,
   boundary integrity, invalid input, insufficient df, multi-seed
   calibration; tolerance fix for `Expected.Sum()`.
2. `EqualProbabilityEdges`: `-∞`/`+∞` outer edges, finite strictly
   increasing interior quantiles, no epsilon repair; XML docs updated.
3. `ChiSquareTest.Run`: `bins = min(BinCount(n), n/5)`; `df ≥ 1` checked
   before edges; `E[i] = n·(F(upper) − F(lower))` with tail mass included;
   `E ≥ 5` guard; stable p-value via
   `SpecialFunctions.GammaUpperRegularized(df/2, statistic/2)`.
4. Consumers: `InputAnalysisService.BuildHistogram` handles open tails with
   finite display bounds and open-tail labels; `BuildChiSquareChart` uses
   `Expected` directly; `FitCommand` serializes open tails as JSON `null`;
   `ChiSquareResult` docs updated.
5. Unavailable path: `FitsService` keeps the fit and records the chi-square
   reason instead of discarding the whole report.
6. Docs: D-040/D-044 amended, new decision for tails/p-value; calculations
   and flow updated; REQUIREMENTS FR-STAT-3/4; rounded-data caveat kept.

### Acceptance

- Ties case no longer manufactures epsilon bins or a false rejection.
- `samples/sample_patients.csv` stays at p = 0.103 / 0.258.
- `Sum(Observed) == n`, `Sum(Expected) ≈ n`, strictly increasing interior
  edges, no `Infinity` in UI or JSON.
- Multi-seed calibration recorded; full suite green.

---

## G2 — Exact simulation samples differ (golden hash test)

### Finding

`StageFamilyDispatchTests.Engine_ExponentialStage_StillByteIdenticalToLegacy`
passes on Linux at the plan baseline. `main` already contains D-270: the
uniform-draw digest is pinned everywhere, sample-byte digests only on Linux,
and the inverse-CDF transform is pinned separately.

### Applied action

- Re-ran the golden test and the M1 regression after G1/G4 changes.
- No re-baselining: the draw stream and exponential transform are untouched
  by these fixes (the G4 guard only adds draws for non-positive Normal
  samples, which the legacy exponential path never produces).
- Windows execution remains part of the existing B-006 gate; no Windows
  host was available here.

### Acceptance

- Test green on Linux; draw order and transform still locked; M1 values
  unchanged.

---

## G3 — Preset name capitalization

### Finding

Already fixed on `main` by D-269 (`db6bf33`): `PresetStore.FindExistingFile`
enumerates directory entries and prefers an exact ordinal match, so a
case-variant save keeps the on-disk filename and stored `Name` casing.
`PresetStoreTests` (21) pass.

### Applied action

- Re-ran the preset tests and the Casey/casey scenario on the merged tree.
- No code change required.

### Acceptance

- One `Casey.json`, stored `Name == "Casey"`, `List()` shows `Casey`, no
  duplicate.

---

## G4 — Negative service times (Normal, large spread)

### Finding

`NormalSampler.NextSample()` is unbounded; the engine guards arrivals
(`NextPositiveArrival`) but not service draws (`Engine.cs:773`), so a
negative service time schedules an end event before start. Validation only
required `σ > 0` for Normal, and the manual wrongly claimed the spread must
be smaller than the mean.

### Applied policy

- **Reject** Normal duration parameters when `σ ≥ μ/2` (arrival and service,
  manual and fitted paths), because beyond that the zero-truncation shifts
  the intended mean by more than a few percent.
- **Redraw** non-positive service samples as defence in depth, mirroring
  `NextPositiveArrival`, with a fail-loud 1,000-draw guard.
- Consistent enforcement in `DistributionSpecOperations.Create`,
  `DistributionSamplerFactory`, GUI `BuildSpec`, arrival validation and the
  Start gate.
- Tests: sampler/engine reproduction, all generated service samples > 0,
  end ≥ start, waits ≥ 0, monotonic clock, threshold boundaries, fitted
  Normal path, 1,000-draw guard.
- Docs: manual spread wording corrected; DECISIONS/CONTEXT/PROGRESS updated.

### Acceptance

- No negative duration reaches the scheduler from any family/configuration.
- UI explains the threshold; tests pin it.

---

## G5 — Documentation corrections

### Verified findings and fixes

| # | File | Problem | Correction |
|---|---|---|---|
| 1 | `USER_MANUAL.md` §6.2 | "Accept"/"Reject", hard-coded 0.05, implies proof | Exact "Reject"/"Fail to reject", configured α, "fail to reject ≠ accepted" |
| 2 | `USER_MANUAL_FULL.md` | "p ≥ α means the fit is accepted" | "fails to reject"; does not prove the family |
| 3 | `USER_MANUAL.md` §3 | CLI "supports the same experiments" | Explicit 8-command scope and GUI-only features |
| 4 | `USER_MANUAL_FULL.md` | Cross-ref to `USER_MANUAL.md` §3 for CLI | Point to §7.3–7.6 / DEV_LAUNCH §7 |
| 5 | `USER_MANUAL.md` arrival spread | Claims Normal spread must be < mean | Aligned with G4 rule |
| 6 | Controls across manuals | Old/ambiguous control references | Control-name audit against XAML; global Service distribution scope clarified |
| 7 | `USER_MANUAL_FULL.md` | Unshipped duplicate | Kept as optional expanded reference; `USER_MANUAL.md` remains canonical |
| 8 | `README.md` | Links and sample paths | Verified after merge |

### Acceptance

- No stale control names; CLI scope matches `Commands/`.
- Verdict wording matches `ChiSquareResult.Decision` and names α.
- Guide tests and doc links green.

---

## Execution order

1. Baseline build/test on the merged tree.
2. G3 verify; G2 re-run.
3. G5 concrete doc fixes + control audit.
4. G4 policy, guard, validation, tests, docs.
5. G1 chi-square implementation, consumers, tests, docs.
6. Full Linux gate from a dead state; update persistent docs; commit/push;
   note the Windows gate remains B-006.

## Out of scope

- Token Generator and unrelated polish backlog.
- Parametric bootstrap / grouped-likelihood modelling for rounded data.
- Re-baselining golden hashes without a confirmed behavioural reason.
