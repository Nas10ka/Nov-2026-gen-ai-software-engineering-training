# Task · SkillOpt-style measured edit (new)

**Input:** the skill you built in the Build block.

The idea, borrowed from skill-optimization research: change a few lines, run again on the same input, keep the edit only if the output is more checkable.

## Steps

1. **Run 1.** Invoke the skill on a fixed input. Save the output as `runs/run-1.md`.
2. **Score it** with one number a reviewer can recount. Examples:
   - findings that cite `file:line`, out of total findings;
   - placeholders refused, out of placeholders planted;
   - checks marked `unknown` instead of guessed.
3. **Edit at most three lines** of `SKILL.md`. Commit the diff alone.
4. **Run 2.** Same input, same model. Save `runs/run-2.md`. Score it the same way.
5. **Decide.** Keep if run 2 scores higher. Otherwise `git revert`.

## Done when

- `runs/run-1.md`, `runs/run-2.md`, the three-line diff, and a two-line verdict in the README:

  ```text
  Metric: findings with file:line / total
  Run 1: 0/10 · Run 2: 8/10 (2 unknown) · Kept
  ```

## Rules

- Same input and model for both runs, or the comparison means nothing.
- No more than three lines changed. The constraint is the exercise.
