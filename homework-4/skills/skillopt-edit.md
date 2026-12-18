---
name: skillopt-edit
description: Evaluate a small skill edit with two scored runs on identical input and the same model. Use when asked to optimize a skill through a measured comparison with a maximum three-line candidate change.
---

# SkillOpt Measured Edit

Improve the checkability of a user-selected skill through one baseline run, one candidate edit, and one comparison run. Do not optimize unrelated skills or perform additional iterations without a new request.

## Freeze the Comparison

Identify the target skill file, fixed input, model, and output directory before running. Prefer the requested `SKILL.md`; if the user selects a differently named skill file, edit that file directly.

Save the complete fixed input, including any referenced artifacts, under `runs/input/`, or record immutable versions if copying is impractical. Record the model identifier and available execution settings in each run artifact. Use identical input, model, tools, and settings for both runs; the candidate skill edit is the only intended difference. Use isolated equivalent workspaces when the skill mutates its input. If the model cannot be held constant or inputs cannot be restored, report the blocker before claiming a comparison.

Choose one recountable metric before Run 1. Define its numerator, denominator, direction of improvement, and scoring rule. Prefer a fixed denominator based on the input, so omitting difficult cases cannot improve the score. If using findings with `file:line` divided by total findings, count only citations that resolve to evidence, show both counts, and define how zero findings are handled. Do not change the metric after seeing outputs.

## Run 1 and Candidate

1. Invoke the unmodified skill on the fixed input. Save the actual output in `runs/run-1.md`, followed by the metric, counted evidence, model identifier, and input reference. Do not invent or improve the captured output.
2. Identify a narrow instruction change supported by the baseline result. Change at most three lines of the target skill. Count replaced lines once and added or deleted lines once; do not reflow the file or compress unrelated changes into one line.
3. Inspect the diff and save it as `runs/skill-edit.diff`. Record the exact line count and rationale. The diff must affect only the target skill.
4. Commit the candidate skill diff alone before Run 2. Exclude run artifacts and unrelated files. Inspect the staged diff first; do not reset, stash, or commit the user's unrelated changes. If existing changes prevent a clean candidate-only commit, stop and explain the blocker. Record the candidate commit identifier in the run evidence.

## Run 2 and Decision

Invoke the candidate skill on the same fixed input with the same model and settings. Save the actual output in `runs/run-2.md` with the same evidence fields as Run 1. Score both outputs using the frozen rule and expose enough counted items for a reviewer to reproduce each score.

Keep the edit only if Run 2 strictly improves the metric. A tie is not an improvement. For a non-improvement, use `git revert` on the recorded candidate commit without discarding other work. If the revert conflicts, report it and preserve the conflict for resolution; do not use a destructive reset. If either run fails or the comparison conditions differ, report an inconclusive result and revert the candidate when safe. Do not fabricate a score or rerun selectively to obtain a win.

## Deliverables

Verify that `runs/run-1.md`, `runs/run-2.md`, and `runs/skill-edit.diff` exist for a completed comparison. Preserve the input and scoring evidence even when the edit is reverted. Update the relevant README without replacing unrelated content, using a two-line verdict with actual results:

```text
Metric: findings with verified file:line / total findings
Run 1: 0/10 · Run 2: 8/10 (2 unknown) · Kept
```

Use `Reverted` for a completed comparison without improvement. For a blocked or failed comparison, state `Inconclusive` and the reason instead of claiming completion. Report the artifact paths, scores, and final disposition briefly.
