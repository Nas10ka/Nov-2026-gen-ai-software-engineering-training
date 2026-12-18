# Decision

Metric fixed before Run 1: FIRST assessment rows with verified file:line evidence / 5.

Run 1: 0/5. Run 2: 5/5. Keep the candidate because the observed score strictly increased.

Baseline commit: `9268edb`. Candidate commit: `117f7ad`. Each commit changes only `homework-4/skills/unit-tests-FIRST.md`. The candidate adds exactly one instruction line and deletes no lines; the maximum is three changed lines. The rationale is that Run 1 supplied descriptive evidence without locations a reviewer could check directly. The candidate requires locations and explicit unknowns when evidence is absent.

Saved candidate diff: `skill-edit.diff`. Captured outputs: `run-1.md` and `run-2.md`. The five counted Run 2 citations are listed in its scoring table. Frozen input hashes: `input-sha256.json`. Both test executions passed all 23 tests, with no skipped or cancelled tests.

The same active model session performed both reviews. This was not a blind experiment: the second pass had the first output and the metric in context. The exact backend model identifier and sampling settings were not exposed. The observed increase establishes that the second report has more checkable evidence; it does not establish an isolated causal effect of the instruction or a reliable improvement across future tasks.

The original source, tests, package configuration, and test-report.md were not changed. Unrelated staged changes were excluded from both commits. Experiment artifacts remain uncommitted for review.
