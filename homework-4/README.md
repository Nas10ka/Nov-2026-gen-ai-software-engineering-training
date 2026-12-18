# FIRST Skill Measured Edit

Metric: FIRST assessments with verified file:line evidence / 5  
Run 1: 0/5 · Run 2: 5/5 · Kept

The [one-line candidate](runs/skill-edit.diff) adds evidence locations to FIRST reports. Both runs passed all 23 existing tests. See [Run 1](runs/run-1.md), [Run 2](runs/run-2.md), the [frozen protocol](runs/protocol.md), and the [decision](runs/decision.md).

This was a sequential, unblinded comparison in the same assistant session. It demonstrates a more checkable second report; context effects were not isolated, and exact backend model settings were unavailable.

Run the unit tests with Node.js 24 or later:

```sh
npm test
```
