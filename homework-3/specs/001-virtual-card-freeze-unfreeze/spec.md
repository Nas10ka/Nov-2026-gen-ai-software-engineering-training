# Virtual card freeze and unfreeze

**Status** Draft for planning · **Created** 2026-12-02 · **Feature branch** `homework-3-submission`

**Input** Homework 3, a documentation-only specification for cardholders, operations staff, and compliance reviewers.

## High-Level Objective

Give a cardholder control over new spending on a misplaced virtual card and give staff the evidence to explain exactly when that control took effect.

**Scope boundary** The feature covers a personal freeze on one existing virtual card, its effect on new online purchase authorizations, and case-scoped staff review, excluding physical cards, issuance, settlement changes, disputes, and staff overrides.

## Mid-Level Objectives

### O1 Control spending on one card

A holder can freeze and unfreeze the selected card. Every payment in the boundary scenarios receives its expected decision, including purchases on a second card.

### O2 Protect access and issuer restrictions

Only the current owner can change the personal freeze. The permission and restriction scenarios produce zero unauthorized changes or disclosures.

### O3 Resolve uncertain requests

Each accepted intent produces at most one change. Every uncertain result stays traceable to resolution or an open operations case, including after a lost reply.

### O4 Reconstruct a case

Operations can identify the next action on each exception. Compliance can reconstruct every effective change in the case fixtures, with zero prohibited fields in the evidence.

### O5 Meet service targets

Cardholders get timely feedback and staff see current, actionable records. Each of the five assumed service targets below has a separate pass threshold.

## User Scenarios & Testing

### User Story 1 – Freeze a misplaced card (Priority P1)

The holder wants to stop new purchases quickly and understand why an earlier purchase can still appear. Test independently with two active cards belonging to one holder.

1. **Given** both cards can pay, **when** the holder freezes the first and sees `Frozen`, **then** a new online purchase on it declines. The same purchase on the second card follows its ordinary decision.
2. **Given** a merchant obtained approval before the freeze, **when** it collects that payment afterward, **then** the earlier purchase can post. A refund can also post. The holder receives this explanation when choosing Freeze.

### User Story 2 – Resume spending safely (Priority P1)

A holder who finds their card can restore normal authorization checks. Test independently with a personally frozen card, a funded purchase, and a separate purchase above its existing limit.

1. **Given** an open card without an issuer hold, **when** its owner completes the unfreeze identity check and the issuer confirms the change, **then** the holder sees `Active`. The funded purchase can pass and the over-limit purchase still declines.
2. **Given** a card with both a personal freeze and an issuer hold, **when** the holder requests Unfreeze, **then** they see `Restricted` and a support route. The personal freeze stays set. Lifting the issuer hold reveals `Frozen`.

### User Story 3 – Trace a missing confirmation (Priority P2)

Operations needs to answer a holder who lost the response to a freeze. Test independently with an assigned case and an issuer record showing that the freeze took effect.

1. **Given** the request is pending locally, **when** the assigned operator opens its reference, **then** they see the requested action, last confirmed state, age, and next step. Reconciliation attaches the issuer decision to the original request. The holder sees the confirmed state after refresh.
2. **Given** the issuer still cannot confirm the outcome, **when** the request reaches the escalation threshold, **then** operations sees one open item with an owner. The holder keeps the same reference and sees that the result is pending.

### User Story 4 – Reconstruct a disputed sequence (Priority P2)

A compliance reviewer needs to explain a decline without seeing payment credentials. Seed an assigned case with a freeze, a retry, the issuer's redacted purchase decision, an unfreeze, and a denied staff lookup.

1. **Given** a freeze at issuer order 41, a purchase decline at 42, and an unfreeze at 43, **when** the reviewer reads the case, **then** they can show the freeze was effective at 42. The retry has no effective change of its own. The reviewer's lookup leaves an access record.
2. **Given** a reviewer assigned elsewhere, **when** they request the same history, **then** they receive the same response as for an unknown reference. The security record identifies the denied lookup.

### Edge Cases

| Condition | What the person sees | Evidence or recovery |
| --- | --- | --- |
| No virtual cards, or an unknown or foreign card reference | An empty own-card list offers no action. Direct lookups of unknown and foreign cards both say “Card unavailable.” | A denied lookup records the actor and safe request reference. It discloses no owner or card state. |
| Card closed, expired, or replaced | The owned card shows its lifecycle status and offers no change. A replacement has its own controls. | Record attempted action as ineligible. Targeting the old reference cannot affect the replacement. |
| Issuer hold arrives during unfreeze | Show the current restriction and a support route. Keep the reason for the investigation private. | Use issuer order. A hold effective first blocks unfreeze. A hold arriving second blocks spending even after a successful unfreeze. |
| Double tap, reused reference, or two devices with conflicting actions | An exact retry gets its receipt. Conflicting input gets a refresh instruction. A pending change remains visible. | Link attempts to the original. A stale view or delayed confirmation cannot undo a newer decision. |
| Processor refuses the change, or its reply is lost | A definitive refusal shows the last confirmed state and a failure. A lost reply shows `Pending` and the request reference. | Record the refusal reason category. For an unknown outcome, reconcile by reference and escalate under SLO-4. |
| Status cannot be refreshed, including after reopening the card | Show the last confirmed state and time as historical, or “Status unavailable” if none exists. | Require a current authoritative state before accepting a new change. Never infer `Active` from missing data. |
| Repeated failed unfreeze checks on a frozen card | The card stays frozen. The holder can use the existing identity recovery route. | Record each denial. Apply the assumed security alert rule below without exposing it in the holder response. |
| Audit capture fails before dispatch or after the issuer acts | Before dispatch, show “Request unavailable.” After dispatch, show a pending result until evidence is restored. | Before dispatch, withhold the instruction and alert operations. After dispatch, reconcile the recorded intent without sending it again. |

## Requirements

### Functional Requirements

| ID | Objective | Required behavior |
| --- | --- | --- |
| FR-001 | [O1](#o1-control-spending-on-one-card) | Apply the freeze to new online purchase decisions on the selected virtual card, including recurring and wallet-token purchases routed to the issuer for a fresh decision. Unfreeze restores ordinary authorization checks. |
| FR-002 | [O1](#o1-control-spending-on-one-card) | Show the selected card, current effective status, and any pending action. Explain the purchase boundary before freezing and distinguish pending, confirmed, unchanged, and failed outcomes. |
| FR-003 | [O2](#o2-protect-access-and-issuer-restrictions) | Check session, ownership or assigned staff access, and permitted action on every request, including reads and retries. Freeze needs a valid owner session. Each new unfreeze intent requires fresh identity verification bound to that card and intent. |
| FR-004 | [O2](#o2-protect-access-and-issuer-restrictions) | Decline both new actions on a terminal or issuer-restricted card. Preserve any personal freeze. Recheck eligibility when the issuer applies a change. Only the separate issuer process can lift its hold. |
| FR-005 | [O3](#o3-resolve-uncertain-requests) | An exact retry retrieves the same receipt with its latest disposition and the current card status. On an eligible card with a fresh revision and no pending change, requesting the current state returns `Unchanged`. Neither causes another transition. |
| FR-006 | [O3](#o3-resolve-uncertain-requests) | Admit at most one unresolved change per card. After access checks, reject a stale revision on a new request reference. At the current revision, a matching pending action returns its reference and an opposing action requires a refresh. Older updates cannot replace current state. |
| FR-007 | [O3](#o3-resolve-uncertain-requests) | Preserve the original reference through a timeout or restart. Resolve the outcome from issuer evidence for that intent. Keep unresolved work pending and assign overdue items to operations. |
| FR-008 | [O4](#o4-reconstruct-a-case) | Within an assigned case, operations can inspect status and track an exception. Compliance can read the ordered evidence and access history. Both roles have read-only card access. Bulk search and export are outside this feature. |
| FR-009 | [O4](#o4-reconstruct-a-case) | Capture a durable attempt before dispatching a change or disclosing staff history. Link decisions, replays, denials, staff lookups, and reconciliation to their attempts. Keep corrections as new linked records. |
| FR-010 | [O4](#o4-reconstruct-a-case) | Minimize and protect evidence across holder messages, staff views, diagnostics, and audit. Enforce the approved retention schedule and preservation holds. Detect unauthorized changes to evidence. |
| FR-011 | [O5](#o5-meet-service-targets) | Measure feedback, confirmation, visibility, overdue case handling, and availability against SLO-1 through SLO-5. Include timeouts and missing outcomes in the relevant denominators. |

### Key Entities

- **Virtual card.** An opaque card reference belongs to one holder. The issuer supplies lifecycle status, external restrictions, personal freeze state, and the order of effective changes.
- **Control request.** One holder intent identifies the card, desired personal state, observed card revision, and opaque request reference. Its receipt tracks progress even if the holder disconnects.
- **Case and audit event.** A case grants a named staff member access to a defined card and purpose. Events link actor, request, card, and case where known. Several attempts may refer to one effective change.

### Implementation Notes

**Payment boundary.** The issuer's order at the authorization decision determines whether a purchase precedes or follows a freeze. A purchase submitted earlier but decided after the freeze declines. An earlier approval can still be captured. Refunds and reversals follow existing processing. Offline or network stand-in decisions made without contacting the issuer are outside the guarantee. The feature creates no monetary posting.

**State and receipts.** Display precedence is terminal lifecycle status, then `Restricted`, then personally `Frozen`, then `Active`. Display any pending request separately. For a pending freeze, tell the holder that purchases may still succeed. For a pending unfreeze, ask them to check again before relying on the card. Confirm success only when the issuer has enforced the requested state and durable evidence ties it to the request.

**Ordering and recovery.** Bind the reference to the actor, card, desired state, and observed revision. Check access before returning a receipt. Reusing a reference with different input is a conflict. An exact retry after a later change shows the historical receipt alongside current status. On timeout, restart, or restoration of issuer access, look up the decision for that request. A matching card state alone cannot establish the outcome. A definitive refusal closes the request as failed. Missing evidence keeps it pending. Close the ops item only after recording a definitive outcome.

**Security and audit.** Staff access requires multifactor verification, the correct role, and a current case assignment. While audit capture is available, record every change attempt and staff lookup, including denials, with UTC time, action, outcome, and safe reason category. Include opaque actor, card, case, and request references where known, plus the actor's role. Mark an unauthenticated actor as unknown. For effective changes, also record prior and resulting state, issuer order, and effective time. Record the lookup purpose for staff reads. Denied actors receive no internal reason or case details.

Encrypt evidence in transit and at rest. Restrict access to authorized roles and keep append-only, tamper-evident history. Exclude full card numbers (PANs), security codes (CVVs), credentials, identity proofs, raw processor messages, and free-text case notes from feature outputs and telemetry. Use opaque references in diagnostics. The only card-number fragment permitted for recognition is the last four digits in an authorized card view.

**Evidence continuity.** If durable capture is unavailable, block new changes and staff disclosures. An independent health alert accounts for the interval in which individual attempts could not be recorded. Recover already accepted requests from their durable intent and issuer evidence. At scheduled disposal, remove expired evidence unless a preservation hold is active. Record the disposal date, policy reference, and count. Releasing a hold makes expired records eligible at the next disposal run.

## Success Criteria

### Measurable Outcomes

These are verification procedures for a future implementation. Use synthetic records and compare outcomes with the issuer's ordered decisions.

| ID | Objective | Verification and pass condition |
| --- | --- | --- |
| SC-001 | [O1](#o1-control-spending-on-one-card) | Walk through a freeze and an unfreeze. Compare ordinary, recurring, wallet, earlier approval, refund, reversal, and sibling-card fixtures with their expected decisions. All match. In a five-person walkthrough, at least four holders complete both actions unaided and explain why an earlier purchase can post (assumed usability target). |
| SC-002 | [O2](#o2-protect-access-and-issuer-restrictions) | Exercise owner, other holder, expired session, both staff roles inside and outside case scope, failed verification, and issuer and terminal restrictions. Every permitted action succeeds under its stated preconditions. Forbidden actions cause zero changes and reveal zero protected fields. Check both orderings of hold and unfreeze. |
| SC-003 | [O3](#o3-resolve-uncertain-requests) | Replay identical and altered requests, race opposite actions, lose a confirmation, and restart with an unresolved intent. Each resolved issuer instruction has one matching decision and at most one change. Replays and rejected conflicts add zero changes. An unknown result keeps one pending reference and enters the ops queue by SLO-4. |
| SC-004 | [O4](#o4-reconstruct-a-case) | Give operations a pending case and compliance a resolved case. Operations identifies the owner and next step. Compliance reconstructs both effective changes and distinguishes the retry using only case evidence. Match all changes and staff lookups to evidence, find zero prohibited fields, and pass the tamper, outage, expiry, and hold examples in the tasks. |
| SC-005 | [O5](#o5-meet-service-targets) | Run the assumed load profile, a lost-confirmation exercise, and a rolling availability tally. Report numerator and denominator, or timed sample count and percentile, separately for each applicable action and view. All five targets must pass. |

### Performance and Reliability Targets (Assumptions)

All numbers below are proposed planning targets. For SLO-1 through SLO-3, assume 20 eligible changes and 80 status reads per second for 30 minutes. Split changes evenly between Freeze and Unfreeze and reads evenly between holders and operations. Four reads per change model repeated checks during a pilot peak. Start the clock at submission after any required identity challenge. Count eligible submissions at the holder's point of submission, including attempts with no receipt. Count missing observations as misses.

| ID | Assumed target and measurement boundary | Reason |
| --- | --- | --- |
| SLO-1 | At least 95% of submissions show a durable pending receipt or confirmed result within 1 second of submission. | Prompt feedback gives a worried holder a reason to stop tapping Freeze. |
| SLO-2 | For each action, at least 99% of eligible submissions show the holder a receipt confirming issuer enforcement within 5 seconds of submission. A pending receipt misses this target. | Limits the period when a holder cannot tell whether new spending is blocked. |
| SLO-3 | For at least 99% of effective changes, a fresh holder read and a fresh operations read can each show that revision or a newer one within 2 seconds of issuer enforcement. | A holder and an operator discussing the card need consistent answers. |
| SLO-4 | For 100% of requests still pending at age 60 seconds, exactly one owned operations item exists by age 120 seconds from durable intake. Mark it resolved if definitive evidence arrives meanwhile. | Gives brief delays time to clear and sets a deadline for human follow-up. |
| SLO-5 | In each rolling 30-day window, at least 99.9% of unique, eligible submissions for each action show a receipt confirming issuer enforcement within 60 seconds. Count dependency failures, maintenance, and missing receipts. Exclude duplicates, no-ops, and independently verified policy denials. | Measures the holder's ability to finish a change during service disruptions. |

## Assumptions

- The issuer can enforce a personal freeze separately from its own holds and report a decision and effective time for each request. It supplies one per-card order for control changes and online purchase decisions. The issuer owns authorization, lifecycle, and settlement. Product and issuer operations must validate these dependencies before delivery.
- Identity services support an existing session for Freeze and a fresh single-intent challenge for Unfreeze. As an assumed security policy, the third failed unfreeze challenge for one holder within 10 minutes raises one risk alert. Suppress repeat alerts for that holder for the next 10 minutes. Each failure preserves the prior card state.
- Staff assignments, multifactor authentication, an operations queue, and an independent health alert channel already exist. Compliance supplies the applicable retention deadline and preservation holds. The load, latency, and usability targets need pilot evidence before adoption.

## Context

### Beginning Context

The workspace starts with `TASKS.md`, `specification-TEMPLATE-example.md`, and Spec Kit templates. The issuer, identity service, case assignments, and audit facility are hypothetical dependencies. For review, seed holder A with active cards A1 and A2, holder B with B1, and staff with separate A and B cases. Prepare variants of A1 that are frozen, restricted, expired, replaced, and closed. Baseline purchases pass ordinary checks unless a fixture specifies a separate decline reason.

### Ending Context

The homework delivers `specification.md`, `agents.md`, `.claude/rules/virtual-card-controls.md`, and `README.md`, plus the Spec Kit copy and quality checklist. The expected product state for review is a confirmed freeze and unfreeze on A1, an unaffected A2 and B1, an explainable decision on each purchase, and a case trail for any missing confirmation. Runtime verification belongs to a later implementation.

## Low-Level Tasks

Each row defines one future work item and the evidence required to accept it. Use the beginning-context fixtures throughout.

| Task | Objective and requirement | Acceptance criteria |
| --- | --- | --- |
| T01 Define which purchases a freeze blocks | [O1](#o1-control-spending-on-one-card) · FR-001 | After freezing A1, ordinary, recurring, and wallet purchases requiring fresh decisions all decline on A1. Identical eligible purchases on A2 and B1 follow their baseline decisions. |
| T02 Specify the authorization cutoff | [O1](#o1-control-spending-on-one-card) · FR-001 | A purchase approved before freeze can post afterward. A purchase submitted before freeze but decided afterward declines. A refund and a reversal follow their baseline outcomes. |
| T03 Specify the holder's controls and receipts | [O1](#o1-control-spending-on-one-card) · FR-002 | The walkthrough distinguishes pending from confirmed, shows the purchase boundary, and meets SC-001's usability target. The empty card list offers no action. |
| T04 Restore ordinary checks on unfreeze | [O1](#o1-control-spending-on-one-card) · FR-001 | With A1 frozen, proper verification and issuer confirmation restore eligibility. A funded purchase passes and an otherwise identical over-limit purchase declines. |
| T05 Enforce actor and case scope | [O2](#o2-protect-access-and-issuer-restrictions) · FR-003 | A foreign card and a missing reference yield indistinguishable public responses. An expired session, a staff write, and an out-of-case lookup disclose no protected state and cause zero changes. |
| T06 Require fresh proof to unfreeze | [O2](#o2-protect-access-and-issuer-restrictions) · FR-003 | A failed, reused, or other-card proof authorizes zero new unfreezes. Three failures in the assumed window produce one alert. An authenticated owner can freeze an eligible active card without a new challenge. |
| T07 Preserve issuer and lifecycle restrictions | [O2](#o2-protect-access-and-issuer-restrictions) · FR-004 | Test both orderings of hold and unfreeze. The effective hold always blocks spending. Removing a hold preserves any personal freeze still set. Closed, expired, and replaced cards refuse changes. |
| T08 Define repeat-request outcomes | [O3](#o3-resolve-uncertain-requests) · FR-005 | Ten identical submissions have one receipt reference and at most one change. Changed input with that reference conflicts. A fresh request for the current state produces one unchanged receipt and zero transitions. |
| T09 Order competing requests | [O3](#o3-resolve-uncertain-requests) · FR-006 | Start a freeze on A1. A second Freeze during processing returns the pending reference. An opposing Unfreeze from the old revision requires a refresh. After a later valid unfreeze, retrying the original Freeze shows its historical receipt alongside `Active`. |
| T10 Recover a lost issuer decision | [O3](#o3-resolve-uncertain-requests) · FR-007 | Disconnect before the issuer decides, then repeat with a lost reply after enforcement. After restart, each request resolves once from matching evidence or stays pending with its original reference. Recovery causes zero duplicate instructions. |
| T11 Handle an audit outage | [O3](#o3-resolve-uncertain-requests), [O4](#o4-reconstruct-a-case) · FR-007, FR-009 | Before dispatch, loss of durable capture yields an outage alert, zero instructions, and zero staff disclosures. After dispatch, recovery links the issuer outcome to the existing intent before confirming it. |
| T12 Give operations a case-scoped status view | [O4](#o4-reconstruct-a-case) · FR-008 | An assigned operator locates A1 by case and request, identifies pending age, owner, and next action, and cannot perform a card change. A reviewer assigned only to B cannot retrieve A's case. |
| T13 Reconstruct a case from audit evidence | [O4](#o4-reconstruct-a-case) · FR-009 | Given freeze, retry, unfreeze, and a denied lookup, the reviewer identifies both effective orders, actors, times, prior and resulting states. The retry has zero transitions. The review itself has an access record. |
| T14 Minimize payment data in evidence | [O4](#o4-reconstruct-a-case) · FR-010 | Seed synthetic markers for each prohibited field. Inspect holder and staff outputs, diagnostics, and audit records. Zero markers appear. Only an authorized card view may show the last four digits. |
| T15 Protect evidence integrity | [O4](#o4-reconstruct-a-case) · FR-010 | Verify encryption in transit and at rest. A reviewer cannot edit an event. An altered test record is detected and a correction preserves its predecessor. |
| T16 Apply retention and preservation holds | [O4](#o4-reconstruct-a-case) · FR-010 | At disposal, keep an unexpired record and an expired held record. Remove the expired unheld record. Release the hold and verify disposal on the next run, with a date, policy reference, and count. |
| T17 Measure user feedback and enforcement | [O5](#o5-meet-service-targets) · FR-011 | Under the assumed load, record submission, first receipt, and visible confirmation times separately for each action. The resulting distributions meet SLO-1 and SLO-2 with missing responses counted. |
| T18 Measure status propagation | [O5](#o5-meet-service-targets) · FR-011 | After each confirmed change, compare the issuer revision with fresh owner and ops reads. Report each view separately and meet SLO-3. A failed refresh labels any prior observation as historical. |
| T19 Exercise overdue request handling | [O5](#o5-meet-service-targets) · FR-011 | Withhold issuer evidence past 60 seconds. SLO-4 passes when exactly one owned item appears by 120 seconds. It stays open until matching evidence resolves the request. |
| T20 Calculate end-to-end availability | [O5](#o5-meet-service-targets) · FR-011 | For each action, use a 30-day fixture of 10,000 eligible submissions. With 9,990 confirmations within 60 seconds, SLO-5 passes. With 9,989, it fails. An outage before receipt still contributes to the denominator. |
