# Frozen Experiment Protocol

Target: `skills/unit-tests-FIRST.md`. Baseline commit: `9268edb`.

Input: `input/request.md`, all files under `input/`, and hashes in `input-sha256.json`. The target skill is supplied separately and is the intended experimental variable. Its example reference is frozen with the input. Both executions review the same existing tests and run `npm test` in `runs/input/`; neither execution generates or edits tests.

Metric: FIRST assessment rows with at least one correct, verifiable `file:line` evidence citation / 5. The fixed rows are Fast, Independent, Repeatable, Self-validating, and Timely. A citation must identify a frozen input file and a line supporting the row's statement. Unknown claims receive credit only if the citation supports the stated evidence limit; an unsupported claim receives no credit. Omitted rows score zero. Higher is better; ties revert. Test logs alone do not count as source citations. No zero-denominator case exists.

Model: the same active assistant model in this conversation for both runs. Exact backend model identifier, temperature, seed, and reasoning settings are not exposed to the assistant. No model or setting change will be requested between runs. Tools: local file inspection and exec_command with Node/npm. No delegation or external model calls.

Method limit: this is a single, sequential, unblinded in-session demonstration. The second pass sees the first pass and the metric. It cannot isolate instruction changes from context effects or establish a general improvement rate. The input and model session remain constant, but independent context-matched model trials are not available in this run.

The metric and scoring rule were written before Run 1. Capture each report once; do not revise an output after scoring. Preserve npm output separately. Commit the candidate skill change alone before Run 2 and record its hash. Keep only a strictly higher score.
