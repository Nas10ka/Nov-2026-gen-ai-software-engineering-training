# Agent guidelines for virtual card controls

Run every chat with `/caveman`. Use plain professional language in repository documents.

## Workspace and conventions

- Use GitHub Flavored Markdown with relative links for this assignment. Treat the issuer, identity service, audit facility, and case queue as hypothetical existing systems. A future plan may choose the implementation stack.
- Use `TASKS.md` for grading requirements and `specification.md` for feature decisions. The example template supplies structure only. Keep the Spec Kit copy identical to the submission spec.
- Keep stable objective, requirement, success criterion, and task IDs. Give each changed task an observable acceptance criterion. Distinguish a proposed target from a measured result.
- For future implementation work, use explicit Freeze and Unfreeze actions, named outcomes, and opaque references. Keep issuer ordering and eligibility rules in one place. Match the host project's naming, formatting, and error conventions when a stack exists.

## Banking and data handling

- Check ownership or current case assignment before revealing a status, receipt, or history. Staff can review a case. A cardholder change can affect only that holder's personal freeze.
- Bind an intent to its card and observed revision. An exact retry must retain the original reference. An uncertain issuer response remains pending until request-specific evidence resolves it.
- Separate authorization from capture and refunds. An issuer hold overrides a personal control. Record the effective issuer order whenever timing decides an outcome.
- Use synthetic card and actor references in all examples. Keep PANs, CVVs, credentials, identity proofs, raw processor messages, and free-text case notes out of all records produced by the feature. The spec permits last four digits only in an authorized card view.
- Preserve audit evidence, approved retention deadlines, and preservation holds. Identify the policy owner for changes to retention or staff access.

## Verification

For each behavior change, update the applicable objective, scenario, and expected evidence together. Review a permitted action, a denied action, and a timing or dependency failure relevant to the change. Specify what the holder sees, what the issuer enforces, and what staff can establish afterward.

Use two cards for one holder and a second holder's card to catch scope errors. Compare issuer decision order, receipts, and case history after a retry or lost response. Count missing confirmations when calculating service targets. Report which document checks ran and which runtime measurements still require an implementation.
