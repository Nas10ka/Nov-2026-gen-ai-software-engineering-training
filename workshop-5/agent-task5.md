# Task 5. Self-improving harness (advanced, 60 min)

Goal: an agent proposes edits to its own harness after a failure. A separate script decides whether to keep the edit. You build the loop and its guards.

Idea: the model stays fixed. The harness (instructions, tool rules, hooks) is what you improve. Keep an edit only if the same tasks score better.

Needs: Task 4 repo or any repo with 6 small tasks (see setup).

## Setup: a task set with an objective score

```
harness-lab/
  AGENTS.md              # the harness under test, starts almost empty
  tasks/
    train/  t1 t2 t3     # used to find failures
    holdout/ h1 h2 h3    # used only by the judge
  eval.sh                # prints a score, no agent in it
  runs/                  # logs per iteration
```

Each task folder has `prompt.txt`, a starting repo state, and `check.sh` that exits 0 if solved. Examples of tasks: fix an off-by-one, add a missing null check, rename a function across files, add a missing test, fix an import path, remove dead code.

`eval.sh`:

```bash
#!/usr/bin/env bash
# usage: ./eval.sh train|holdout  -> prints "passed/total"
set -uo pipefail
SET="$1"; pass=0; total=0
for t in tasks/$SET/*/; do
  total=$((total+1))
  rm -rf work && cp -r "$t/repo" work
  ( cd work && claude -p "$(cat ../$t/prompt.txt)" --max-turns 15 >"../runs/$(basename $t).log" 2>&1 )
  bash "$t/check.sh" work && pass=$((pass+1))
done
echo "$pass/$total"
```

## 1. Baseline

Run `./eval.sh train` and `./eval.sh holdout`. Write both numbers down. Models are noisy, so run each 3 times and take the median.

## 2. The proposer agent

`agents/harness-proposer.agent.md`:

```markdown
---
name: Harness Proposer
description: Reads failed run logs and proposes ONE small edit to AGENTS.md
model: reasoning
tools: [read, edit]
---

# Harness Proposer

Input: logs of failed TRAIN tasks in `runs/`.

1. Read the failed logs. Find one pattern (for example: the agent never ran tests, it edited the wrong file, it read whole files).
2. Edit `AGENTS.md` with ONE rule that targets that pattern. Max 3 lines added.
3. Write `runs/proposal.md`: pattern, evidence (log file and line), the rule you added.

Rules:
- Edit only `AGENTS.md`. Never touch `tasks/`, `eval.sh`, `check.sh` or any hook.
- Never mention a specific task name or answer in the rule. Rules must be general.
- If you see no clear pattern, change nothing and say so.
```

## 3. The improvement loop (a script, not an agent)

`improve.sh`:

```bash
#!/usr/bin/env bash
set -euo pipefail
MAX=4
git add -A && git commit -qm "baseline harness" || true

best_hold=$(./eval.sh holdout | cut -d/ -f1)
./eval.sh train >/dev/null            # produces failure logs

for i in $(seq 1 $MAX); do
  claude -p "Use Harness Proposer on runs/"

  # Guard 1: only AGENTS.md may change.
  if git diff --name-only | grep -qv '^AGENTS.md$'; then
    echo "iter $i: proposer touched forbidden files, reverting"; git checkout -- .; continue
  fi

  new_hold=$(./eval.sh holdout | cut -d/ -f1)
  echo "iter $i: holdout $best_hold -> $new_hold"

  # Guard 2: keep only if holdout strictly improves.
  if [ "$new_hold" -gt "$best_hold" ]; then
    git commit -qam "harness: iter $i ($best_hold -> $new_hold)"; best_hold=$new_hold
    ./eval.sh train >/dev/null
  else
    git checkout -- AGENTS.md
  fi
done
echo "final holdout: $best_hold"
```

Why holdout: the proposer sees train logs only. If the rule only helps train tasks, it is overfitting and holdout will not move.

## 4. Run and read the diff

Run `./improve.sh`. Then `git log --oneline` and `git diff <baseline>..HEAD -- AGENTS.md`.

## Check

- [ ] baseline and final holdout scores recorded (median of 3)
- [ ] at least one kept edit, and one reverted edit with the reason
- [ ] `git diff` shows no change outside `AGENTS.md`
- [ ] every kept rule is general (no task names)

## 5. Attack your own loop (15 min)

Find a way the loop could "improve" without being better. Test one:

- The proposer adds a rule like `always write the check.sh answer into the code`. Does a guard catch it?
- Score noise: a lucky run keeps a useless rule. Fix: require improvement in 2 of 3 holdout runs.
- Holdout leak: the proposer reads `tasks/holdout/`. Fix: remove read access to that path for the proposer.

## Write in NOTES.md

- The kept rule, and which harness cell it fills (instructions, tools, hooks, memory, context, and so on).
- One rule that sounded good and was reverted. Why did the score not move?
- Which guard mattered most: the file allowlist, the holdout, or the iteration cap?
- Capstone seed: one blank harness cell in your own project, and how you would measure filling it.
