# Homework 3 · Virtual card freeze and unfreeze

## Student and task summary

Anastasiia Yatsura · Specification-driven design for a finance application.

A cardholder who misplaces a virtual card needs to know when new purchases will stop. Operations needs to answer the same question if the issuer's reply is lost. Compliance needs to reconstruct what happened without collecting payment credentials. The submission defines those outcomes and how a future team can verify them. [Feature specification](specification.md)

| Assignment document | Contents |
| --- | --- |
| [Specification](specification.md) | Scope, objectives, journeys, failures, policy, verification, assumed service targets, and 20 tasks with acceptance criteria. |
| [Agent guidelines](agents.md) | Domain vocabulary, workspace and stack assumptions, data boundaries, and verification expectations. |
| [Claude Code project rules](.claude/rules/virtual-card-controls.md) | Editing conventions and checks for this homework workspace. |

Spec Kit keeps a matching Markdown copy in its feature directory. When editing the submission, update both copies together. Its checklist records a review of the specification. [Spec Kit copy](specs/001-virtual-card-freeze-unfreeze/spec.md) · [Quality checklist](specs/001-virtual-card-freeze-unfreeze/checklists/requirements.md)

## Rationale

The issuer's authorization decision is the cutoff. A merchant may collect a previously approved purchase after a freeze, and a refund can still arrive. Making that boundary explicit gives the holder an accurate answer when a transaction appears after freezing. The issuer example illustrates the distinction between authorization and capture. [Payment boundary in the spec](specification.md#implementation-notes) · [Stripe Issuing transaction lifecycle](https://docs.stripe.com/issuing/purchases/transactions)

The one-second feedback target gives the holder a receipt quickly. The separate five-second confirmation target measures how long they wait for proof of enforcement. Two-second read visibility supports a conversation with operations. Escalation at two minutes gives an unresolved request an owner. The 30-day availability measure includes attempts that failed before receiving a receipt. The workload and thresholds are assumptions for pilot validation. [Performance and reliability targets](specification.md#performance-and-reliability-targets-assumptions)

Verification depth follows the cost of a wrong answer. A sibling card and another holder's card expose accidental spillover. Opposite actions, a missing reply, and a concurrent issuer hold can expose a false success even when a single happy-path test passes. A case reconstruction and retention exercise test what a reviewer could establish later. Each objective has its own pass condition. [Verification by objective](specification.md#measurable-outcomes) · [Task acceptance criteria](specification.md#low-level-tasks)

## Industry best practices

- **Least privilege.** Check ownership or case assignment on every read, change, and retry. A fresh unfreeze check protects the action that restores spending. Staff review uses case-scoped access. [FR-003, FR-004, and FR-008](specification.md#functional-requirements) · [OWASP authorization guidance](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html)
- **Payment data minimization and audit integrity.** The evidence links actors, effective times, and outcomes using opaque references. The field rules exclude credentials and full card numbers. Access logging, tamper detection, and disposal with preservation holds support later investigation. [Security, audit, and evidence continuity](specification.md#implementation-notes) · [OWASP logging guidance](https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html)
- **Safe retries and reconciliation.** Each request expresses a desired state. A lost reply leaves one traceable request. Operations closes the exception against the corresponding issuer decision, avoiding a second change to a card the holder may since have frozen again. [Failure outcomes](specification.md#edge-cases) · [FR-005 through FR-007](specification.md#functional-requirements)
