# Run 1: FIRST Review

## Captured Review Output

Reviewed the new ExpiringCache module and its existing tests. No source, tests, or package configuration were changed.

`npm test` passed: 23 tests passed, 0 failed, 0 skipped, 0 cancelled. Exit code: 0. Reported duration: 121.311 ms.

| Principle | Assessment | Supporting evidence |
| --- | --- | --- |
| Fast | Satisfied | The suite operates on in-memory caches. Expiration tests advance a local numeric clock without waiting. The suite completed in about 121 ms. |
| Independent | Satisfied by inspection | Each test creates fresh caches. Parameterized cases initialize their own state. Separate cache instances are explicitly checked for isolation. |
| Repeatable | Satisfied by inspection | The helper starts a local clock at 1,000 ms and injects it into the cache. Each time advance and each parameterized input is fixed. |
| Self-validating | Satisfied | Tests use strict assertions for returned values and deletion results, plus a specific RangeError assertion for invalid TTLs. |
| Timely | Added during follow-up testing | The supplied change summary says the module preceded its tests. These are follow-up tests, not evidence of test-first development. |

Covered behavior includes expiration before, at, and after a deadline; replacement and re-insertion; invalid and fractional TTLs; falsy values; key and instance isolation; and deletion outcomes.

Limitations: the default Date.now path is not tested, and no static type check or numerical coverage measurement was run. Test independence and repeatability are supported by inspection, not an isolated-order or cross-environment execution. A single passing suite does not prove all inputs are correct.

## Scoring Record

Metric: FIRST assessment rows with correct, verifiable file:line evidence / 5.

| Row | Qualifying citation in captured output | Credit |
| --- | --- | --- |
| Fast | None | 0 |
| Independent | None | 0 |
| Repeatable | None | 0 |
| Self-validating | None | 0 |
| Timely | None | 0 |

Score: **0/5**. The prose identifies evidence but supplies no file:line locations. This score measures checkability, not whether the tests passed.

Model: same active assistant session; exact backend identifier and sampling settings are not exposed. No model switch was requested. Input: `input/request.md` and files recorded in `input-sha256.json`. Target: `baseline-skill.md`, baseline commit `9268edb`. Execution: `npm test` from `runs/input/`. Frozen method and scoring rules: `protocol.md`. This output is an unblinded in-session review, not an independent model trial.
