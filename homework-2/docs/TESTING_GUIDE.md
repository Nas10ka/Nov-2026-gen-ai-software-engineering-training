# Testing Guide — SupportDesk AI (QA Engineers)

This guide covers the automated test pyramid, execution commands, sample fixture inventory, manual QA verification checklist, and recorded coverage and performance benchmarks.

---

## Test Pyramid

```mermaid
flowchart TB
    E2E["Playwright Browser E2E (6 specs)\nLive .NET 11 API + Vite UI, Offline & Mid-Upload Drop Recovery, Mobile Viewport"]
    INT["Integration & API Tests (xUnit WebApplicationFactory + Vitest/MSW)\nFull REST Contracts, 25 Concurrent Ops, Idempotent Replay, UI Component Flows"]
    UNIT["Unit & Benchmark Tests (xUnit + Vitest)\nTicketValidator Boundaries, CSV/JSON/XML Parsers, Classification Rules, Benchmarks"]
    E2E --> INT --> UNIT
```

---

## Running the Test Suites

### 1. Backend Test Suite & Code Coverage (xUnit + Coverlet)

```bash
cd homework-2
/usr/local/share/dotnet/dotnet test SupportTickets.sln \
  --disable-build-servers \
  --collect:"XPlat Code Coverage" \
  --results-directory ./TestResults \
  --verbosity normal
```

Run performance benchmarks specifically with detailed console output:

```bash
/usr/local/share/dotnet/dotnet test tests/SupportTickets.Tests.csproj \
  --no-restore --disable-build-servers \
  --filter PerformanceTests \
  --logger "console;verbosity=detailed"
```

### 2. Frontend Type-Check, Unit/Flow Suite & Coverage (Vitest + MSW)

```bash
cd homework-2/src/frontend
npm run typecheck
npm run test:coverage
npm run build
```

### 3. Full-Stack Browser E2E Suite (Playwright)

```bash
cd homework-2/src/frontend
npm run test:e2e
```

`playwright.config.ts` automatically boots the `.NET 11` API on `http://127.0.0.1:5050` and the Vite dev server on `http://127.0.0.1:5173`.

---

## Test Suites & Coverage Summary

### Recorded Coverage (Target: >85%)

| Layer | Runner | Tests Passed | Line Coverage | Branch / Func Coverage |
|---|---|---|---|---|
| Backend (`.NET 11`) | xUnit + Coverlet | **100 / 100** | **91.64%** (`1338 / 1460`) | **81.61%** branches |
| Frontend (`React + TS`) | Vitest + V8 + MSW | **22 / 22** | **96.07%** (stmts & lines) | **86.79%** branches / **91.20%** functions |
| Full-Stack E2E | Playwright Chromium | **6 / 6** | Live UI + API verified | Desktop (`1440x900`) & Mobile (`390x844`) |

Coverage report screenshot: [docs/screenshots/test_coverage.png](screenshots/test_coverage.png)

### Backend Test Files (`tests/`)

| File | Spec Mapping | Count | Scope |
|---|---|---|---|
| `tests/TicketApiTests.cs` | `test_ticket_api` | 12+ | `POST`, `GET`, `PUT`, `DELETE`, `/health`, `/auto-classify`, filtering, CORS, 201/200/204/400/404 |
| `tests/TicketModelTests.cs` | `test_ticket_model` | 20+ | Email validation, subject (1–200), description (10–2000), all enum variants, tags, metadata |
| `tests/ImportCsvTests.cs` | `test_import_csv` | 6+ | 50-row CSV import, partial errors, malformed/empty/missing-header CSV, UTF-8 BOM, raw body |
| `tests/ImportJsonTests.cs` | `test_import_json` | 8+ | 20-row JSON import, partial errors, malformed/empty/non-array JSON, `{ "tickets": [...] }` wrapper |
| `tests/ImportXmlTests.cs` | `test_import_xml` | 8+ | 30-row XML import, partial errors, malformed XML, XXE DTD rejection, XML entities/CDATA |
| `tests/CategorizationTests.cs` | `test_categorization` | 16+ | All 6 categories, all 4 priorities & precedence, word boundaries, confidence, `FakeLogger` audit |
| `tests/IntegrationTests.cs` | `test_integration` | 8 | Full lifecycle, 100-ticket 3-format import, 25 concurrent ops, idempotent replay, mid-stream abort, row dedup |
| `tests/PerformanceTests.cs` | `test_performance` | 5 | Latency & throughput benchmarks |

### Frontend Test Files (`src/frontend/src/__tests__/`)

- `validation.test.ts` — Field boundaries, enums, tag normalization, extension guard, SHA-256 idempotency key determinism
- `ticketsApi.test.ts` — Health check, filter query params, 204 handling, 400/404/409/503/network error mapping
- `ToastContext.test.tsx` — Toast lifecycle, manual dismiss, auto-dismiss cleanup
- `TicketContext.test.tsx` — Initial load, filter/reset, unreachable recovery
- `TicketDetailDrawer.test.tsx` — Metadata, confidence bar, keywords, override badge, actions
- `TicketFormModal.test.tsx` — Validation errors, server 400 mapping, input preservation when server is down
- `BulkImportModal.test.tsx` — Unsupported files, mid-upload network drop + identical `Idempotency-Key` retry, 409 conflict, row error table
- `AppFlows.test.tsx` — Full UI CRUD + classify + override + filter + offline/online events

---

## Sample Test Data Locations (`tests/fixtures/`)

| File | Records / Purpose |
|---|---|
| `tests/fixtures/sample_tickets.csv` | **50** valid tickets covering all categories, priorities, statuses, sources, devices, quoted commas |
| `tests/fixtures/sample_tickets.json` | **20** valid JSON tickets matching snake_case schema |
| `tests/fixtures/sample_tickets.xml` | **30** valid XML tickets with `<tags>` and `<metadata>` |
| `tests/fixtures/invalid_tickets.csv` | **5** rows (2 valid + 3 invalid: bad email, short description, invalid enum) |
| `tests/fixtures/malformed.csv` | Corrupt CSV with unclosed quote |
| `tests/fixtures/invalid_tickets.json` | **4** items (1 valid + 3 invalid: empty name, 201-char subject, invalid priority) |
| `tests/fixtures/malformed.json` | Truncated invalid JSON |
| `tests/fixtures/invalid_tickets.xml` | **4** records (1 valid + 3 invalid: bad email, short description, invalid `device_type`) |
| `tests/fixtures/malformed.xml` | Unclosed `<ticket>` element |

---

## Performance Benchmarks

Measured via `dotnet test --filter PerformanceTests` on `.NET 11.0.100`:

| Benchmark | Target SLA | Measured Result | Status |
|---|---|---|---|
| Single `POST /tickets` average latency (50 calls) | `< 50.00 ms` | **0.26 ms** (`13.13 ms` total) | Pass |
| Bulk CSV import (`50` tickets + auto-classify) | `< 500.00 ms` | **9.85 ms** | Pass |
| Combined multi-format import (`100` CSV+JSON+XML + auto-classify) | `< 1000.00 ms` | **72.13 ms** | Pass |
| Filtered `GET /tickets` over `500` seeded tickets | `< 100.00 ms` | **11.32 ms** | Pass |
| `100` consecutive `AutoClassificationService.Classify` calls | `< 200.00 ms` | **1.13 ms** | Pass |

---

## Manual QA Checklist

1. **Create & Validation**: Submit empty form and verify inline field errors block submission; create a valid ticket with `Auto-classify` enabled and confirm toast + table entry.
2. **Detail & Classification**: Click a ticket row to open the detail drawer; verify confidence bar, reasoning, matched keywords, and metadata; click `Run Auto-Classify` and confirm updated output.
3. **Manual Override**: Click `Edit Ticket`, change category or priority, save, and verify the `Manual Override` badge appears and `resolved_at` populates when status becomes `resolved`.
4. **Bulk Import**: Import `sample_tickets.csv`, `sample_tickets.json`, and `sample_tickets.xml` (`100` total); import `invalid_tickets.csv` and verify partial summary (`2` succeeded, `3` failed with row error list); upload `malformed.xml` and verify clear error feedback.
5. **Duplicate Protection**: Re-upload `sample_tickets.csv` and verify `50` duplicates skipped (`0` duplicates added).
6. **Server-Down Resilience**: Stop the backend server, attempt a filter or ticket creation, confirm the `Backend server unreachable` banner appears while form inputs stay intact, restart the backend, and click `Retry Connection`.
7. **Responsive Layout**: Resize browser to mobile width (`390px`), verify card layout replaces the table with zero horizontal overflow.
