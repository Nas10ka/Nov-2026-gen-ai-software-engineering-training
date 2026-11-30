<!--
Sync Impact Report
Version change: unratified scaffold to 1.0.0 (initial ratification)
Modified principles: none
Added principles:
- I. Preserve Existing Behavior
- II. Require Automated Tests
- III. Follow the Current Architecture
Added sections: Project Architecture, Verification and Review
Removed sections: none
Follow-up TODOs: none
-->

# SupportDesk AI Constitution

## Core Principles

### I. Preserve Existing Behavior
Existing ticket workflows and public API contracts MUST stay compatible unless the feature
specification explicitly changes them. Preserve supported inputs, response formats, status codes,
and defaults. Preserve deterministic classification and duplicate prevention during supported
import retries, including recovery from interrupted uploads.

### II. Require Automated Tests
New or changed behavior MUST have automated tests that exercise it through the affected entry
point. A bug fix MUST have a regression test that fails on the original behavior. Cover failure
and retry paths when they change. Relevant existing tests MUST pass.

### III. Follow the Current Architecture
Changes MUST follow the boundaries in Project Architecture and reuse the component that owns the
behavior. A feature plan that changes a boundary MUST explain why and identify the callers it
affects.

## Project Architecture

- In `src/backend/`, keep HTTP handling in ASP.NET Core controllers, ticket workflows and
  classification in services, domain validation in validators, and storage behind the repository
  interface. Extend bulk imports through the existing service and parsers.
- In `src/frontend/`, use React, TypeScript, and Tailwind CSS. Keep shared ticket state in React
  Context and send ticket requests through the typed API client.

See the [architecture guide](../../docs/ARCHITECTURE.md) for component responsibilities.

## Verification and Review

Use xUnit for backend tests, Vitest for frontend tests, MSW for mocked HTTP, and Playwright for
affected browser flows that span the UI and API. The [testing guide](../../docs/TESTING_GUIDE.md)
describes the suites.

Application changes MUST pass `./run-all.sh verify` from the repository root before merge. Backend
and frontend aggregate line coverage MUST each exceed 85%.

## Governance

Propose amendments through project review. Each proposal MUST describe the rule change, the
reason for it, and how affected specs, plans, or tests will be updated. On approval, retain the
original ratification date and update the constitution version and amendment date.

Use MAJOR for incompatible rule changes or removals, MINOR for new principles or substantive
additions, and PATCH for clarifications that leave requirements intact.

Reviews MUST verify that changes comply with the applicable principles and that required tests
passed.

**Version**: 1.0.0 | **Ratified**: 2026-11-30 | **Last Amended**: 2026-11-30
