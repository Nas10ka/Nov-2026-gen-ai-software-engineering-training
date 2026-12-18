# FIRST Unit Test Report

## Scope

Applied [the FIRST skill](skills/unit-tests-FIRST.md) to the newly added [ExpiringCache module](src/expiring-cache.ts), the only source module in this task. Production code was unchanged.

Tests: [tests/expiring-cache.test.mts](tests/expiring-cache.test.mts).

Added a dependency-free Node test command in [package.json](package.json). Node runs the TypeScript files directly; no package installation is required.

## Execution Results

- Command: `npm test`
- Runtime: Node.js `v24.20.0`
- Outcome: **PASS**, exit code `0`
- Tests: **23 passed**, **0 failed**, **0 skipped**, **0 cancelled**
- Reported duration: **123.947417 ms**

## Behavior Covered

- Missing keys and retrieval before expiration.
- Expiration exactly at and after the deadline; removal on expired reads.
- Replacement of an existing value with a new deadline and reuse after expiration.
- Rejection of zero, negative, NaN, and infinite TTLs with `RangeError`, preserving the original value and deadline.
- Acceptance of a finite, positive fractional TTL.
- Preservation of falsy values: `0`, `false`, empty string, and `null`.
- Separate expiration for different keys and separate state for different cache instances.
- Deletion of existing, missing, and unread expired entries; repeated deletion and preservation of other keys.

## FIRST Assessment

| Principle | Assessment | Evidence |
| --- | --- | --- |
| Fast | Satisfied | All tests use in-memory state and synchronous assertions. No network, filesystem operations, or sleeps occur in test bodies. The complete run took about 124 ms. |
| Independent | Satisfied by design | Every test creates fresh cache instances and a local clock. Parameterized cases also create their own state. No shared mutable fixtures or global patches exist. |
| Repeatable | Satisfied by design | Every cache receives a controlled clock starting at 1,000 ms. Inputs and time advances are fixed. Tests use no real time, randomness, or external services. |
| Self-validating | Satisfied | Node strict assertions check exact values, deletion results, and the specific `RangeError` type. The test runner returns a failing exit code on assertion failure. |
| Timely | Satisfied for this follow-up task | Tests were added immediately after the sample module, during the requested testing task. They were written after implementation; no test-first or pre-fix failure claim is made. |

## Limitations

The default `Date.now` clock path is not exercised; all behavioral tests inject a deterministic clock. Independence and repeatability were assessed from test structure, not separate randomized-order or cross-environment runs. This run executes TypeScript through Node's type stripping and does not perform static type checking. No numerical coverage measurement was collected.
