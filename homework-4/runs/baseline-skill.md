---
name: unit-tests-first
description: Generate or review unit tests for changed or new code using FIRST principles. Use when the Unit Test Generator agent writes tests or when asked to assess unit test quality.
---

# FIRST Unit Testing

Generate tests only for changed or new code within the requested scope. Use the project's existing test framework and conventions. Read the diff or change summary and affected code to identify observable behavior and relevant boundary and failure cases. If the change scope is unclear, clarify it before generating tests.

## FIRST Principles

- **Fast:** Keep unit tests small and in memory. Replace slow network, database, filesystem, and timer dependencies at their boundaries when needed. Avoid real sleeps.
- **Independent:** Give each test its own setup and cleanup. Tests must pass alone and in any order, without sharing mutable state or relying on another test's output.
- **Repeatable:** Control time, randomness, environment variables, and external services where they affect results. Use deterministic inputs and restore modified state after each test.
- **Self-validating:** Use executable assertions with clear pass/fail outcomes. Assert behavior, returned values, state changes, or expected errors; printed output and manual inspection are not validation.
- **Timely:** Write tests before or alongside the changed code when possible. For existing changes, add regression coverage as part of the same task; do not claim tests preceded implementation unless they did.

## Test Design

Use Arrange–Act–Assert with one behavior per test. Follow local naming conventions; otherwise use descriptive names such as `test_withdraw_rejects_insufficient_balance`. Use multiple assertions only when they explain the same behavior. Prefer exact expected values and specific exception types over truthiness or broad exception catches. Avoid assertions that merely duplicate implementation details.

For good and bad patterns, read [references/unit-tests-first-examples.md](references/unit-tests-first-examples.md) when choosing test patterns or explaining a FIRST violation. Adapt examples to the project's language and framework.

## Validation and Reporting

The Unit Test Generator agent must load this skill before generating tests and check every generated test against all five FIRST principles. Run the relevant test command and record the command, outcome, test counts when available, and any failures or execution blockers. Do not report unexecuted tests as passing.

Produce the test files and `test-report.md` in the requested output location, or the task's working directory if none is specified. Record the changed code covered, test file paths, FIRST assessment with supporting evidence, execution results, and remaining gaps. If tests fail, report the failure and its cause when known; do not weaken assertions to obtain a pass or edit production code unless authorized.
