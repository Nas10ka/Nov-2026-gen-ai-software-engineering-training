# Feature Specification: Customer Onboarding and KYC Screening

**Feature Branch**: `homework-2-submission` (workspace branch)

**Created**: 2026-11-30

**Status**: Draft

**Input**: User draft `SPECIFICATION-in-work.md`.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Register and Retrieve a Customer (Priority: P1)

As an onboarding operator, I can register an applicant and retrieve the same customer
record when I continue their onboarding.

**Why this priority**: A customer reference connects the documents, checks, and decisions
for one applicant.

**Independent Test**: Submit sample customer details, record the returned reference, and use
it to retrieve the customer as an authorized operator.

**Acceptance Scenarios**:

1. **Given** an authorized operator and valid onboarding data, **When** the operator submits
   the data, **Then** the service creates a customer record and returns a unique reference.
2. **Given** a missing or invalid required value, **When** the operator submits the data,
   **Then** the service identifies the field and problem without creating a record.
3. **Given** an authorized lookup, **When** the operator supplies an existing or unknown
   reference, **Then** the service returns the permitted fields for the existing customer or
   reports that there is no matching record, respectively.

---

### User Story 2 - Submit Customer Evidence (Priority: P1)

As an onboarding operator, I can attach identity and address documents to a customer's
record so those documents are available for verification.

**Why this priority**: Verification needs the right evidence for the right applicant.

**Independent Test**: Use a prepared customer record to submit one file of each supported
document type and one unsupported file.

**Acceptance Scenarios**:

1. **Given** an existing customer and a supported passport, driver's license, or utility bill,
   **When** the operator submits it, **Then** the service associates it with that customer and
   identifies the accepted document.
2. **Given** an unsupported document type, malformed submission, or unknown customer,
   **When** the operator submits a document, **Then** the service reports the reason and
   creates no evidence record.

---

### User Story 3 - Run KYC Checks and Read the Report (Priority: P1)

As an onboarding operator, I can request Know Your Customer (KYC) verification for a
customer. As a compliance reviewer, I can see which checks ran, what they found, and
why the case needs attention.

**Why this priority**: Reviewers need a defensible record of the checks before the bank can
make an onboarding decision.

**Independent Test**: Request verification for prepared customers with controlled document
and screening results, then retrieve the resulting reports as a reviewer.

**Acceptance Scenarios**:

1. **Given** all required evidence and completed checks with no review trigger, **When**
   verification finishes, **Then** the report shows **Checks passed** and gives the document,
   sanctions, politically exposed person (PEP), and anti-money laundering (AML) results.
2. **Given** completed checks with a document concern, a potential sanctions or PEP match, or a
   risk score that meets the review threshold, **When** verification finishes, **Then** the
   report shows **Review required** and identifies each trigger.
3. **Given** missing required evidence or a required check that could not be completed,
   **When** verification finishes, **Then** the report shows **Incomplete**, identifies what
   was unavailable, and retains any findings from completed checks.
4. **Given** identical customer data, evidence, screening inputs, policy, and evaluation date,
   **When** verification runs again, **Then** the new report has the same findings, risk score,
   and outcome and can be retrieved independently.
5. **Given** an unreadable, expired, or mismatched document, or a simulated authenticity concern,
   **When** the document check runs, **Then** the report identifies the concern and labels the
   result as simulated.
6. **Given** an unknown customer reference, **When** the operator requests verification,
   **Then** the service reports that the customer was not found and creates no verification run.

---

### User Story 4 - Audit Activity and Protect Customer Data (Priority: P2)

As an auditor, I can reconstruct who accessed or changed a case and what happened. As a
customer, I expect the bank to limit the use and retention of my personal data.

**Why this priority**: The audit review follows case activity. Access and privacy controls
apply from the first operation.

**Independent Test**: Exercise the service with each role and invalid credentials. Review
the audit trail and apply a sample retention policy to eligible and held records.

**Acceptance Scenarios**:

1. **Given** invalid or expired credentials, insufficient role permissions, or access outside
   the caller's permitted customer scope, **When** the caller attempts a protected operation,
   **Then** the service denies access, discloses no customer information, and records the denial.
2. **Given** an authorized role with a restricted view, **When** the user retrieves a customer,
   report, or audit history, **Then** the response contains only information that role may see.
3. **Given** case creation, lookup, document submission, verification, and report access,
   **When** an authorized auditor reviews the history, **Then** they can identify the actor,
   action, time, affected reference when known, and outcome of each event.
4. **Given** records eligible for disposal and records held under an approved policy, **When**
   the retention policy is applied, **Then** the service disposes of eligible records, preserves
   held records, and records each disposition.
5. **Given** a personal data field disallowed by policy, **When** an operator supplies it during
   intake, **Then** the service rejects the submission and stores none of its data.
6. **Given** a sample document in transit or storage, **When** a party without data access
   observes the protected copy, **Then** they cannot read the document contents.

### Edge Cases

- An unknown customer reference cannot create orphan evidence or start a verification.
- A utility bill alone satisfies only an address evidence requirement.
- An evidence check can return a concern even when a submission is structurally valid.
- A stale or unavailable required list cannot be recorded as a completed clear check.
- If a source is unavailable and another source finds a potential match, the outcome is
  **Incomplete** and the report still records the match.
- If a caller lacks permission to look up a case, the response reveals neither its details
  nor whether the record exists.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The service MUST validate customer data against the bank's onboarding policy
  before creating a record. It MUST identify invalid or missing required values and return
  a unique customer reference for each accepted record.
- **FR-002**: Authorized users MUST be able to look up a customer by reference and receive
  only the fields their role may view. An authorized lookup for an unknown reference MUST
  report that no customer was found.
- **FR-003**: The service MUST accept passports and driver's licenses as identity evidence
  and utility bills as address evidence. It MUST associate each accepted submission with
  the selected customer and reject unsupported, malformed, or orphaned submissions.
- **FR-004**: The service MUST simulate text extraction and authenticity checks on submitted
  evidence. It MUST identify unreadable content, expired documents where an expiry date
  applies, mismatched customer details, and flagged authenticity checks. It MUST label the
  findings as simulated.
- **FR-005**: Authorized users MUST be able to request verification for an existing customer
  using that customer's data and evidence. Verification requires a passport or driver's
  license and requires address evidence when the bank's policy calls for it.
- **FR-006**: Verification MUST screen against the configured OFAC, EU, and UN sanctions
  lists and the bank's PEP source. It MUST report each source's result and version or date
  when known, and whether a required source could not be checked at the freshness required
  by policy.
- **FR-007**: Verification MUST use the bank's AML risk policy to produce a score, a risk
  level, and the factors contributing to the result when it has the required inputs. It
  MUST identify an unassessed result when it lacks a required input.
- **FR-008**: Verification MUST show **Incomplete** when required evidence is missing or any
  required check cannot be completed. With all checks complete, it MUST show **Review
  required** for any document concern, potential sanctions or PEP match, or AML score at
  or above the review threshold. Otherwise it MUST show **Checks passed**. It MUST retain
  available findings for every outcome.
- **FR-009**: Each verification MUST produce a separately retrievable report for
  authorized reviewers. It MUST identify the customer and run, evaluation time, relevant
  evidence, check findings, risk result and rationale, policy version, and case outcome.
- **FR-010**: The service MUST authenticate callers and enforce role and customer access on
  every protected operation. Onboarding operators may register and look up customers,
  submit evidence, and request verification. Compliance reviewers may read reports.
  Auditors may read audit events. Denials MUST reveal no customer data or case existence
  to callers without access.
- **FR-011**: The service MUST audit customer creation and lookup, document submission,
  verification requests and results, report access, denied access, and privacy
  dispositions. It MUST record the actor or unauthenticated status, time, action,
  reference when known and permitted, and outcome. Auditors MUST have read-only access.
- **FR-012**: The service MUST limit collection and disclosure of personal data to fields
  allowed under bank policy. It MUST reject submissions that contain disallowed fields,
  protect personal data during transfer and storage, and exclude credentials and raw
  document content from audit entries and errors.
- **FR-013**: The service MUST apply the bank's approved retention and disposal policy to
  customer data, evidence, reports, and audit records. It MUST honor applicable holds and
  record each disposal or hold disposition with the policy reason.

### Key Entities *(include if feature involves data)*

- **Customer**: An individual applicant and their validated onboarding data, identified
  by a unique reference.
- **Document**: Identity or address evidence submitted for a customer, with a declared
  type and simulated check findings.
- **Verification report**: The record of one customer's verification run, with the
  evidence checked, screening and risk results, and outcome.
- **Screening source**: A sanctions or PEP list designated by the bank, with an identifiable
  date or version.
- **Onboarding policy**: Bank rules for intake fields, evidence, source freshness, AML
  thresholds, access, and personal data handling.
- **Audit event**: An attributable record of a case, access, or privacy action and its
  outcome.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Every valid intake fixture can be retrieved by its returned customer
  reference. Every invalid intake fixture is rejected with the relevant field identified
  and creates zero customer records.
- **SC-002**: Acceptance covers at least one supported fixture for each of the three
  document types. Every malformed or unsupported fixture creates zero evidence records.
  Every unreadable, expired, mismatched, or authenticity flag fixture produces the
  expected simulated finding.
- **SC-003**: Acceptance covers a clean case, a potential match from each sanctions source
  and the PEP source, a score at the review threshold, missing evidence, a stale source, and
  an unavailable source. Each case returns the expected outcome and the report identifies why.
- **SC-004**: For every repeated verification fixture with identical evaluation inputs,
  both reports present the same findings, risk score or unassessed state, and outcome.
- **SC-005**: Every unauthorized access case in the role and customer access tests reveals
  zero customer data. All required audit events in the acceptance run are attributable
  without exposing credentials or raw document contents in the history or error messages.
- **SC-006**: Every intake fixture with a disallowed field is rejected without storing
  that field. Every retention fixture eligible for disposal is removed, every held fixture
  is preserved, and every action has an auditable disposition.

## Assumptions

- This specification covers a standalone KYC service for individual applicants. The
  bank uses the verification report to make the final onboarding decision separately.
- The initial intake assumes legal name, date of birth, and residential address. The
  bank supplies the exact field rules and any additional fields it needs.
- A passport or driver's license is required for an identity check. A utility bill
  provides address evidence when the bank requires it.
- The bank supplies the sanctions list versions, PEP data, freshness rules, and AML
  scoring policy. Acceptance uses controlled datasets and simulated document checks.
- The bank supplies the role assignments and personal data policy, including rules for
  applicable GDPR and CCPA obligations, retention, and holds.
