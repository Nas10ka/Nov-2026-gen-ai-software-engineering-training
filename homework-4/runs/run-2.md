# Run 2: FIRST Review

## Captured Review Output

Reviewed the new ExpiringCache module and its existing tests. No source, tests, or package configuration were changed.

`npm test` passed: 23 tests passed, 0 failed, 0 skipped, 0 cancelled. Exit code: 0. Reported duration: 128.43 ms. Full test output: `run-2-test-output.txt`.

| Principle | Assessment | Supporting evidence |
| --- | --- | --- |
| Fast | Satisfied | `input/tests/expiring-cache.test.mts:34` advances the numeric test clock directly instead of waiting for expiration; `input/tests/expiring-cache.test.mts:10` shows that advancing time is an in-memory addition. The observed suite duration was about 128 ms. |
| Independent | Satisfied by inspection | `input/tests/expiring-cache.test.mts:6` creates a new local clock on each helper call; `input/tests/expiring-cache.test.mts:8` creates a new cache. `input/tests/expiring-cache.test.mts:84` also initializes state inside each parameterized test. No shared mutable fixture is present. |
| Repeatable | Satisfied by inspection | `input/tests/expiring-cache.test.mts:6` fixes the starting time at 1,000 ms; `input/tests/expiring-cache.test.mts:8` injects that local clock. `input/tests/expiring-cache.test.mts:82` enumerates fixed TTL inputs. |
| Self-validating | Satisfied | `input/tests/expiring-cache.test.mts:36` asserts the exact expiration result, and `input/tests/expiring-cache.test.mts:87` asserts the specific RangeError type. Assertions determine pass/fail without manual inspection. |
| Timely | Follow-up coverage; test-first validation unknown | `input/change-summary.md:3` records that the module preceded its tests and that no red-before-green result was recorded. The available evidence supports follow-up testing; it does not establish pre-implementation validation. |

Covered behavior includes expiration before, at, and after a deadline; replacement and re-insertion; invalid and fractional TTLs; falsy values; key and instance isolation; and deletion outcomes.

Limitations: the default Date.now path is not tested, and no static type check or numerical coverage measurement was run. Test independence and repeatability are supported by inspection, not an isolated-order or cross-environment execution. A single passing suite does not prove all inputs are correct.

## Scoring Record

Metric: FIRST assessment rows with correct, verifiable file:line evidence / 5.

| Row | Counted citation | Why it supports the row | Credit |
| --- | --- | --- | --- |
| Fast | `input/tests/expiring-cache.test.mts:10` | Time advances through numeric addition, without sleeping. | 1 |
| Independent | `input/tests/expiring-cache.test.mts:84` | Each parameterized test creates its own cache and clock. | 1 |
| Repeatable | `input/tests/expiring-cache.test.mts:6` | The helper initializes a fixed local clock. | 1 |
| Self-validating | `input/tests/expiring-cache.test.mts:87` | A strict assertion requires the specific RangeError type. | 1 |
| Timely | `input/change-summary.md:3` | The frozen history explicitly limits the evidence to follow-up testing. | 1 |

Score: **5/5**. The Timely row identifies a limit in the evidence; credit is for a supported assessment, not a claim that test-first development occurred.

Model: same active assistant session as Run 1; exact backend identifier and sampling settings are not exposed. No model switch was requested. Input: `input/request.md` and files recorded in `input-sha256.json`. Candidate commit: `117f7ad`. Execution: `npm test` from `runs/input/`. Frozen method and scoring rules: `protocol.md`. This output is an unblinded in-session review, not an independent model trial.
