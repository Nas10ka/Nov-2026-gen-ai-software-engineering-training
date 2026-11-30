# SupportDesk AI — Intelligent Customer Support System

Full-stack customer support ticket management system built for Homework 2: **.NET 11 ASP.NET Core Web API** backend with multi-format bulk import (CSV, JSON, XML), deterministic rule-based auto-classification, and two-layer duplicate-free upload recovery, paired with a responsive **React + TypeScript + Tailwind CSS + React Context** front-end dashboard.

![SupportDesk AI Live Dashboard](docs/screenshots/ui.png)

---

## Features

- **Multi-Format Ticket Import API (`.NET 11`)**: Create, list, filter, update, delete, and bulk-import support tickets from `.csv`, `.json`, and `.xml` files with strict field validation and per-row error reporting.
- **Deterministic Auto-Classification**: Automatically categorizes tickets across 6 categories (`account_access`, `technical_issue`, `billing_question`, `feature_request`, `bug_report`, `other`) and 4 priority levels (`urgent`, `high`, `medium`, `low`) with weighted subject/description keyword scoring, confidence score (`0.0–1.0`), human-readable reasoning, matched keywords, manual override tracking, and structured `ILogger` audit logs.
- **Duplicate-Free Upload & Connectivity Resilience**: Client-computed SHA-256 `Idempotency-Key` + server-side `IImportIdempotencyStore` and row-level SHA-256 content fingerprinting ensure interrupted uploads can be safely retried without creating duplicate tickets; UI preserves form inputs and selected files when offline or when the backend is unreachable.
- **Responsive Agent Dashboard**: Built with React 19, TypeScript, Tailwind CSS v4, and React Context (`TicketContext` + `ToastContext`) — live KPI summary bar, multi-criteria filtering, detail drawer with confidence meter, validated create/edit modal, and bulk import modal.
- **Comprehensive Test & Coverage Suite**: 100 backend xUnit tests (`91.64%` line coverage), 22 frontend Vitest + Testing Library + MSW tests (`96.07%` line coverage), and 6 Playwright live full-stack browser E2E tests.

---

## System Architecture

```mermaid
flowchart LR
    UI["React 19 + TypeScript UI\n(Tailwind CSS, React Context)"] -->|HTTP JSON / Multipart + Idempotency-Key| API[".NET 11 Web API\n(TicketsController)"]
    API --> VAL["TicketValidator\n(Bounds, Email, Enums)"]
    API --> IMP["BulkImportService\n(CSV / JSON / XML Parsers)"]
    API --> CLS["AutoClassificationService\n(Weighted Rules + Confidence)"]
    IMP --> IDEM["InMemoryImportIdempotencyStore\n(Replay & Conflict Guard)"]
    IMP --> VAL
    IMP --> CLS
    API --> REPO["InMemoryTicketRepository\n(ConcurrentDictionary + Fingerprints)"]
    CLS --> LOG["Structured Audit Logger\n(ILogger)"]
```

---

## Prerequisites

- **.NET SDK 11.0** (`/usr/local/share/dotnet/dotnet`, verified with `11.0.100`)
- **Node.js 20+** (verified with `v24.20.0`) and **npm** (verified with `12.2.3`)

---

## Installation & Running Locally

### 1. Start the .NET 11 Backend API

```bash
cd homework-2
dotnet restore SupportTickets.sln --disable-build-servers
dotnet run --project src/backend/SupportTickets.Api.csproj --disable-build-servers --urls http://127.0.0.1:5050
```

> **macOS PATH note:** If `dotnet` is not on your shell `PATH`, invoke `/usr/local/share/dotnet/dotnet`.

The API listens on `http://127.0.0.1:5050` with CORS enabled for `http://localhost:5173` and `http://127.0.0.1:5173`. Health endpoint: `GET http://127.0.0.1:5050/health`.

### 2. Start the React + TypeScript Frontend

In a second terminal:

```bash
cd homework-2/src/frontend
npm install
npm run dev
```

Open `http://localhost:5173` in your browser. Vite proxies `/tickets` and `/health` requests automatically to `http://127.0.0.1:5050` (override target via `VITE_API_PROXY_TARGET` or `VITE_API_BASE_URL`).

---

## How to Run Tests

### Backend Unit, Integration, and Performance Tests (xUnit + Coverlet)

```bash
cd homework-2
dotnet test SupportTickets.sln --disable-build-servers --collect:"XPlat Code Coverage" --results-directory ./TestResults --verbosity normal
```

Result: **100 / 100 passed**, **91.64% line coverage** (`81.61%` branch coverage).

### Frontend Type-Check, Unit/Flow Tests (Vitest + MSW), and Build

```bash
cd homework-2/src/frontend
npm run typecheck
npm run test:coverage
npm run build
```

Result: **22 / 22 passed**, **96.07% line/statement coverage** (`91.20%` functions, `86.79%` branches).

### Full-Stack Browser E2E Tests (Playwright)

```bash
cd homework-2/src/frontend
npx playwright install chromium   # first time only
npm run test:e2e
```

Result: **6 / 6 passed** against live `.NET 11` API and Vite frontend (including server-down recovery and mid-upload connection drop without duplicates).

![Test Coverage Report](docs/screenshots/test_coverage.png)

---

## Project Structure

```text
homework-2/
├── SupportTickets.sln
├── README.md                              # Developer documentation
├── TASKS.md                               # Homework specification
├── docs/
│   ├── API_REFERENCE.md                   # API consumers: endpoints, schemas, cURL
│   ├── ARCHITECTURE.md                    # Technical leads: diagrams, trade-offs, security
│   ├── TESTING_GUIDE.md                   # QA engineers: test pyramid, fixtures, benchmarks
│   ├── USER_GUIDE.md                      # Support agents: dashboard & resilience workflows
│   └── screenshots/
│       ├── test_coverage.png              # Coverage summary screenshot
│       └── ui.png                         # Live UI screenshot with imported tickets
├── src/
│   ├── backend/                           # .NET 11 ASP.NET Core Web API
│   │   ├── Controllers/TicketsController.cs
│   │   ├── Middleware/ExceptionHandlingMiddleware.cs
│   │   ├── Models/                        # Ticket, enums, DTOs, import & classification models
│   │   ├── Repositories/                  # ITicketRepository, InMemoryTicketRepository
│   │   ├── Services/                      # TicketService, AutoClassificationService, IdempotencyStore
│   │   │   └── Importers/                 # CsvTicketParser, JsonTicketParser, XmlTicketParser, BulkImportService
│   │   └── Validators/TicketValidator.cs
│   └── frontend/                          # React 19 + TypeScript + Vite + Tailwind CSS v4
│       ├── playwright.config.ts
│       └── src/
│           ├── api/ticketsApi.ts
│           ├── components/                # Header, StatsBar, FilterBar, TicketList, Drawers & Modals
│           ├── context/                   # TicketContext (useReducer), ToastContext
│           ├── types/ticket.ts
│           ├── utils/validation.ts
│           └── __tests__/                 # 8 Vitest + Testing Library + MSW suites
└── tests/
    ├── SupportTickets.Tests.csproj        # 8 xUnit test suites (100 tests)
    ├── e2e/support-desk.spec.ts           # 6 Playwright browser E2E scenarios
    └── fixtures/                          # 50 CSV, 20 JSON, 30 XML + 6 negative test files
```

---

## Multi-Level Documentation & AI Models Used

| Document | Target Audience | AI Model Used |
|---|---|---|
| [README.md](README.md) | Developers | Gemini 4 Neon (High) |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Technical Leads | Pro subagent (`Model: pro`) |
| [docs/API_REFERENCE.md](docs/API_REFERENCE.md) | API Consumers | Flash subagent (`Model: flash`) |
| [docs/TESTING_GUIDE.md](docs/TESTING_GUIDE.md) | QA Engineers | Gemini 4 Neon (High) |
| [docs/USER_GUIDE.md](docs/USER_GUIDE.md) | Support Agents | Flash subagent (`Model: flash`) |
