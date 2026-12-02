# System Architecture — SupportDesk AI

This document describes the runtime architecture, component responsibilities, critical data flows, architectural trade-offs, and security/performance design of **SupportDesk AI** for Technical Leads and system maintainers.

---

## 1. High-Level Architecture

SupportDesk AI is structured as a decoupled two-tier web application:

- **Frontend SPA (`src/frontend/`)**: A React 19 + TypeScript + Tailwind CSS v4 single-page application bundled with Vite, managing client state via React Context + `useReducer` and communicating over HTTP/JSON and `multipart/form-data`.
- **Backend API (`src/backend/`)**: A stateless-transport `.NET 11` (`net11.0`) ASP.NET Core Web API hosting deterministic rule-based ticket classification, multi-format bulk ingestion (CSV, JSON, XML), request-level idempotency tracking, and thread-safe in-memory storage.

```mermaid
flowchart LR
    subgraph Client["Frontend SPA (React 19 + TypeScript + Tailwind + Vite)"]
        UI["UI Components\n(Header, FilterBar, StatsBar,\nTicketList, TicketDetailDrawer,\nTicketFormModal, BulkImportModal)"]
        CTX["State & Resilience\n(TicketContext + useReducer,\nToastContext, sessionStorage)"]
        VAL_FE["Client Validation & Keying\n(validateTicketForm,\ncomputeUploadIdempotencyKey)"]
        API_CLIENT["ticketsApi Client\n(fetchWithTimeout, ApiError mapping)"]

        UI --> CTX
        UI --> VAL_FE
        CTX --> API_CLIENT
    end

    PROXY["Vite Dev Proxy / Direct Origin\n(/tickets, /health -> :5050\nCORS: FrontendPolicy)"]
    API_CLIENT -->|"HTTP/JSON & multipart/form-data\nIdempotency-Key header"| PROXY

    subgraph Backend["Backend API (.NET 11 / ASP.NET Core)"]
        MW["ExceptionHandlingMiddleware\n(400 / 499 / 500 JSON + TraceId)"]
        CTRL["TicketsController\n(/health, /tickets, /tickets/import,\n/tickets/{id}/auto-classify)"]
        SVC["TicketService\n(Lifecycle, ResolvedAt, Override Audit)"]
        VAL_BE["TicketValidator\n(Field Bounds, Email, Enums, Tags)"]
        BULK["BulkImportService\n(Format Resolution, Stream Buffering)"]
        PARSERS["ITicketParser Implementations\n(CsvTicketParser, JsonTicketParser,\nXmlTicketParser)"]
        CLASSIFIER["AutoClassificationService\n(Weighted Regex Scoring + ILogger)"]
        IDEM["IImportIdempotencyStore\n(InMemoryImportIdempotencyStore)"]
        REPO["InMemoryTicketRepository\n(ConcurrentDictionary + Lock +\nSHA-256 Fingerprints)"]

        PROXY --> MW --> CTRL
        CTRL --> SVC
        CTRL --> BULK
        SVC --> VAL_BE
        SVC --> CLASSIFIER
        SVC --> REPO
        BULK --> IDEM
        BULK --> PARSERS
        BULK --> VAL_BE
        BULK --> CLASSIFIER
        BULK --> REPO
    end
```

---

## 2. Component Descriptions

### 2.1 Backend Architecture (`.NET 11`)

| Component | File | Responsibilities & Key Symbols |
|---|---|---|
| **Host & DI Container** | [`Program.cs`](../src/backend/Program.cs) | Configures `SnakeCaseLower` JSON property/dictionary naming and enum serialization (`JsonStringEnumConverter`), customizes `ApiBehaviorOptions.InvalidModelStateResponseFactory` to emit `ApiErrorResponse` on model binding errors, configures the `FrontendPolicy` CORS policy (`http://localhost:5173`, `http://127.0.0.1:5173`, exposing `X-Idempotent-Replay` and `Location`), wires `ExceptionHandlingMiddleware`, and registers all services, parsers, idempotency store, and repository as singletons. |
| **Error Boundary Middleware** | [`ExceptionHandlingMiddleware.cs`](../src/backend/Middleware/ExceptionHandlingMiddleware.cs) | Wraps the request pipeline to map `FormatException` and `BadHttpRequestException` to `400 Bad Request`, client-aborted `OperationCanceledException` (`context.RequestAborted.IsCancellationRequested`) to status `499`, and unhandled exceptions to `500 Internal Server Error` with structured `ApiErrorResponse` JSON (`error`, `trace_id`) and `ILogger` diagnostics. |
| **HTTP Controller** | [`TicketsController.cs`](../src/backend/Controllers/TicketsController.cs) | Exposes the REST surface: `Health` (`GET /health`), `Create` (`POST /tickets?auto_classify=...`), `Import` (`POST /tickets/import?format=...&auto_classify=...&allow_duplicates=...`), `GetAll` (`GET /tickets`), `GetById` (`GET /tickets/{id}`), `Update` (`PUT /tickets/{id}`), `Delete` (`DELETE /tickets/{id}`), and `AutoClassify` (`POST /tickets/{id}/auto-classify`). Handles `multipart/form-data` vs raw stream extraction, `Idempotency-Key` header reading, `409 Conflict` mapping, and `X-Idempotent-Replay: true` response header emission. |
| **Domain Models & Enums** | [`Ticket.cs`](../src/backend/Models/Ticket.cs), [`TicketDtos.cs`](../src/backend/Models/TicketDtos.cs), [`TicketEnums.cs`](../src/backend/Models/TicketEnums.cs), [`TicketMetadata.cs`](../src/backend/Models/TicketMetadata.cs), [`BulkImportResult.cs`](../src/backend/Models/BulkImportResult.cs), [`ClassificationResult.cs`](../src/backend/Models/ClassificationResult.cs) | Defines `Ticket` (with deep `Clone()`), `CreateTicketRequest`, `UpdateTicketRequest` (supporting `ClearAssignedTo`), `TicketFilterQuery`, `BulkImportResult` (`CloneAsReplay()`), `ClassificationResponse`, and `EnumParsing` (bidirectional `snake_case` / `PascalCase` parsing for `TicketCategory`, `TicketPriority`, `TicketStatus`, `TicketSource`, and `DeviceType`). |
| **Domain Validator** | [`TicketValidator.cs`](../src/backend/Validators/TicketValidator.cs) | Provides `ValidateCreate` and `ValidateUpdate` returning `TicketValidationResult`. Enforces required `customer_id` and `customer_name`, email validity via source-generated `[GeneratedRegex]` + `MailAddress.TryCreate`, trimmed length bounds (`subject` 1–200 chars, `description` 10–2000 chars), enum membership, metadata defaults (`Api`, `"Unknown"`, `Desktop`), and case-insensitive tag deduplication (`NormalizeTags`). |
| **Ticket Service** | [`TicketService.cs`](../src/backend/Services/TicketService.cs) | Implements `ITicketService`. Coordinates validation, optional create-time auto-classification, `ResolvedAt` lifecycle transitions (populates UTC timestamp on transition to `Resolved`; clears to `null` when reopened to `New`, `InProgress`, or `WaitingCustomer`), and manual override detection (`ClassificationOverridden = true` plus `LogManualOverride` audit log whenever `PUT` alters `Category` or `Priority`). |
| **Auto-Classification Engine** | [`AutoClassificationService.cs`](../src/backend/Services/AutoClassificationService.cs), [`IAutoClassificationService.cs`](../src/backend/Services/IAutoClassificationService.cs) | Implements deterministic weighted keyword scoring using pre-compiled boundary regexes (`KeywordRegexCache`). Evaluates five domain categories (`AccountAccess`, `BugReport`, `TechnicalIssue`, `BillingQuestion`, `FeatureRequest`, fallback `Other`), scores `subject` hits at `+2.0` and `description` hits at `+1.0`, computes bounded confidence (`0.55`–`0.98`, or `0.30` fallback), applies priority precedence (`Urgent` > `High` > `Low`, default `Medium`), generates human-readable `Reasoning`, and emits structured `ILogger` audit records. |
| **Bulk Ingestion & Parsers** | [`BulkImportService.cs`](../src/backend/Services/Importers/BulkImportService.cs), [`ITicketParser.cs`](../src/backend/Services/Importers/ITicketParser.cs), [`CsvTicketParser.cs`](../src/backend/Services/Importers/CsvTicketParser.cs), [`JsonTicketParser.cs`](../src/backend/Services/Importers/JsonTicketParser.cs), [`XmlTicketParser.cs`](../src/backend/Services/Importers/XmlTicketParser.cs) | `BulkImportService` resolves formats by precedence (`explicitFormat` -> filename extension -> `Content-Type`), coordinates `IImportIdempotencyStore`, buffers the full upload stream into memory prior to parsing/persistence, performs row-by-row validation with partial-success reporting (`ImportRowError` with 1-based `RecordIndex`), optionally runs `AutoClassificationService`, and persists via `ITicketRepository.TryAddUnique`. Parsers handle `CsvHelper` (v33.0.1, BOM + required headers + exact column count checks), `System.Text.Json` (array or `{ "tickets": [...] }` wrapper), and `XmlReader`/`XDocument` (`<tickets>/<ticket>` with DTDs prohibited). |
| **Idempotency Store** | [`InMemoryImportIdempotencyStore.cs`](../src/backend/Services/InMemoryImportIdempotencyStore.cs), [`IImportIdempotencyStore.cs`](../src/backend/Services/IImportIdempotencyStore.cs) | Tracks upload lifecycle states (`IdempotencyState.InProgress`, `IdempotencyState.Completed`) in a `Dictionary<string, ImportIdempotencyEntry>` synchronized by a `.NET` `Lock` (`_gate`). Exposes atomic `TryBegin`, `MarkCompleted`, and `Abandon` operations. |
| **Ticket Repository** | [`InMemoryTicketRepository.cs`](../src/backend/Repositories/InMemoryTicketRepository.cs), [`ITicketRepository.cs`](../src/backend/Repositories/ITicketRepository.cs) | Stores tickets in `ConcurrentDictionary<Guid, Ticket>` alongside a secondary `Dictionary<string, HashSet<Guid>>` (`_fingerprints`) indexed by SHA-256 of a JSON-encoded tuple of trimmed, lowercased email, subject, and description. All mutations (`Add`, `TryAddUnique`, `Update`, `Delete`) synchronize via `Lock _writeLock`; reads (`GetById`, `GetAll`) and writes defensively clone entities (`Ticket.Clone()`). |

---

### 2.2 Frontend Architecture (`React + TypeScript + Tailwind + Context`)

| Component | File | Responsibilities & Key Symbols |
|---|---|---|
| **Application Root** | [`main.tsx`](../src/frontend/src/main.tsx), [`App.tsx`](../src/frontend/src/App.tsx) | Mounts `ToastProvider` wrapping `TicketProvider` wrapping `SupportDashboard`, keeping modal/drawer UI state local to `SupportDashboard` (`formOpen`, `editingTicket`, `importOpen`, `classifyingId`) and domain/API state centralized in context. |
| **Domain State Context** | [`TicketContext.tsx`](../src/frontend/src/context/TicketContext.tsx) | Manages `TicketState` (`tickets`, `selectedTicket`, `filters`, `loading`, `error`, `serverStatus`) via `useReducer(ticketReducer, initialState)`. Hooks browser `online`/`offline` events, classifies connectivity failures (`classifyConnectivityStatus`), triggers automatic re-fetches on filter/connectivity changes, and exposes memoized actions (`fetchTickets`, `createTicket`, `updateTicket`, `deleteTicket`, `autoClassifyTicket`, `importTickets`, `retryConnection`). |
| **Notification Context** | [`ToastContext.tsx`](../src/frontend/src/context/ToastContext.tsx), [`ToastContainer.tsx`](../src/frontend/src/components/ToastContainer.tsx) | Provides non-blocking `success`, `error`, `info`, and `warning` toast notifications with `5000 ms` auto-dismissal and cleanup on unmount. |
| **Typed HTTP Client** | [`ticketsApi.ts`](../src/frontend/src/api/ticketsApi.ts), [`ticket.ts`](../src/frontend/src/types/ticket.ts) | Wraps `fetch` with `fetchWithTimeout` (`AbortController` + `Promise.race` compatibility fallback), maps HTTP statuses (`400` -> `VALIDATION`, `404` -> `NOT_FOUND`, `409` -> `CONFLICT`, `502/503/504` -> `NETWORK_UNREACHABLE`, abort -> `TIMEOUT`) into typed `ApiError` instances, and targets either `VITE_API_BASE_URL` or the Vite dev proxy (`/tickets`, `/health` -> `http://127.0.0.1:5050` in [`vite.config.ts`](../src/frontend/vite.config.ts)). |
| **Validation & Keying** | [`validation.ts`](../src/frontend/src/utils/validation.ts) | Mirrors backend validation constraints (`validateTicketForm`, `parseTags`, `toCreatePayload`, `isSupportedImportFile`) and implements `computeUploadIdempotencyKey` (SHA-256 over `fileBytes + :fileName:fileSize:autoClassify` via `crypto.subtle.digest`, with a deterministic FNV-1a 64-bit fallback). |
| **Dashboard & Workspace UI** | [`Header.tsx`](../src/frontend/src/components/Header.tsx), [`ConnectionBanner.tsx`](../src/frontend/src/components/ConnectionBanner.tsx), [`StatsBar.tsx`](../src/frontend/src/components/StatsBar.tsx), [`FilterBar.tsx`](../src/frontend/src/components/FilterBar.tsx), [`TicketList.tsx`](../src/frontend/src/components/TicketList.tsx), [`ClassificationBadge.tsx`](../src/frontend/src/components/ClassificationBadge.tsx) | Renders live API connectivity status (`API Online`, `Offline`, `Server Down`), interactive `Retry Connection` banner, live queue summary cards, multi-criteria filtering, and a responsive desktop table (`md:block`) / mobile card list (`md:hidden`). |
| **Detail & Mutation Modals** | [`TicketDetailDrawer.tsx`](../src/frontend/src/components/TicketDetailDrawer.tsx), [`TicketFormModal.tsx`](../src/frontend/src/components/TicketFormModal.tsx), [`BulkImportModal.tsx`](../src/frontend/src/components/BulkImportModal.tsx) | `TicketDetailDrawer` surfaces description, confidence bar, reasoning, matched keywords, `Manual Override` badge, metadata, and `Run Auto-Classify`. `TicketFormModal` handles create/edit workflows while preserving unsaved inputs across server outages and mapping `ApiError.details` to fields. `BulkImportModal` manages `.csv`/`.json`/`.xml` selection, `sessionStorage` idempotency persistence, mid-upload recovery, and per-row import error summaries. |

---

## 3. Core Sequence Flows

### 3.1 Duplicate-Free Idempotent Bulk Upload & Mid-Upload Network Drop Recovery

Bulk ingestion prevents duplicate retries within the current process and retained key lifetime. Recovery identity binds bytes and import options; row fingerprints track every surviving owner. `allow_duplicates=true` bypasses row deduplication but still honors an identical retained idempotency key.

```mermaid
sequenceDiagram
    actor User
    participant Modal as BulkImportModal
    participant Bulk as BulkImportService
    participant Idem as IImportIdempotencyStore
    participant Parser as ITicketParser
    participant Repo as ITicketRepository
    User->>Modal: Select file and options
    Modal->>Modal: Hash bytes and options inside try/finally
    Modal->>Modal: Content-bound sessionStorage lookup
    Modal->>Bulk: Upload with Idempotency-Key
    Bulk->>Bulk: Read complete upload with byte limit
    Note over Bulk,Repo: Interrupted transfer: zero ticket writes, no key ownership acquired
    Bulk->>Bulk: Hash bytes, resolved format, classify and duplicate options
    Bulk->>Idem: TryBegin(key, identity)
    alt Different identity
        Idem-->>Bulk: Existing identity
        Bulk-->>Modal: 409 key mismatch
    else Identical pending request
        Bulk-->>Modal: 409 in progress
    else Identical completed request
        Bulk-->>Modal: 200 cached summary + replay header
    else New owner
        Bulk->>Parser: Parse complete buffer
        Bulk->>Bulk: Enforce record limit
        loop Each record
            Bulk->>Bulk: Validate object or null row
            Bulk->>Repo: TryAddUnique for valid row
            Repo->>Repo: Lock one insertion and owner-set update
        end
        Bulk->>Idem: MarkCompleted with defensive summary copy
        Bulk-->>Modal: 200 summary
        Note over Bulk,Idem: Parse failures abandon pending key; no database transaction spans stores
    end
```

---

### 3.2 Auto-Classification & Manual Override Flow

Auto-classification runs synchronously in-process and logs every classification decision. Any subsequent edit to `category` or `priority` via `PUT /tickets/{id}` sets `classification_overridden = true` and records an explicit override audit entry.

```mermaid
sequenceDiagram
    autonumber
    actor Agent
    participant UI as TicketDetailDrawer / TicketFormModal
    participant Ctx as TicketContext
    participant API as ticketsApi
    participant Ctrl as TicketsController
    participant Svc as TicketService
    participant Cls as AutoClassificationService
    participant Log as ILogger
    participant Repo as InMemoryTicketRepository

    rect rgb(238, 242, 255)
        Note over Agent,Repo: Part 1: On-Demand Auto-Classification
        Agent->>UI: Click Run Auto-Classify
        UI->>Ctx: autoClassifyTicket(id)
        Ctx->>API: POST /tickets/{id}/auto-classify
        API->>Ctrl: AutoClassify(id)
        Ctrl->>Svc: AutoClassify(ticketId)
        Svc->>Repo: Update(ticketId, synchronous classification transform)
        Repo-->>Svc: Current ticket clone inside write lock
        Svc->>Cls: Classify(ticket)
        Cls->>Cls: Score CategoryRules via KeywordRegexCache (subject +2.0, desc +1.0)
        Cls->>Cls: Compute confidence (0.55-0.98 or 0.30 fallback) & PriorityRules
        Cls->>Log: LogInformation("Auto-classification decision for Ticket {TicketId}: ...")
        Cls-->>Svc: ClassificationResponse
        Svc->>Svc: Apply category, priority, confidence, reasoning & set ClassificationOverridden = false
        Svc->>Repo: Commit classified clone before releasing write lock
        Repo-->>Svc: Updated Ticket clone
        Svc-->>Ctrl: ClassificationResponse
        Ctrl-->>API: 200 OK (ClassificationResponse)
        API-->>Ctx: ClassificationResponse
        Ctx->>API: GET /tickets/{id}
        API->>Ctrl: GetById(id)
        Ctrl-->>API: 200 OK (full Ticket)
        Ctx->>Ctx: Filter UPSERT_TICKET, refresh current query, then success toast
        Ctx-->>UI: Render confidence bar, reasoning & keywords
    end

    rect rgb(254, 243, 199)
        Note over Agent,Repo: Part 2: Manual Classification Override
        Agent->>UI: Edit Ticket -> change Category/Priority -> Save
        UI->>Ctx: updateTicket(id, UpdateTicketPayload)
        Ctx->>API: PUT /tickets/{id}
        API->>Ctrl: Update(id, request)
        Ctrl->>Svc: Update(ticketId, request)
        Svc->>Repo: Update(ticketId, synchronous patch transform)
        Repo-->>Svc: Current ticket clone inside write lock
        Svc->>Svc: TicketValidator.ValidateUpdate(request, existing, out updated)
        Svc->>Svc: Update UpdatedAt & ResolvedAt lifecycle
        alt request.Category changed OR request.Priority changed
            Svc->>Svc: updated.ClassificationOverridden = true
            Svc->>Cls: LogManualOverride(id, prevCat, newCat, prevPrio, newPrio)
            Cls->>Log: LogInformation("Manual classification override for Ticket {TicketId}: ...")
        end
        Svc->>Repo: Commit patch and fingerprint owners before releasing write lock
        Repo-->>Svc: Saved Ticket clone
        Svc-->>Ctrl: Updated Ticket
        Ctrl-->>API: 200 OK (Ticket with classification_overridden = true)
        API-->>Ctx: Ticket
        Ctx->>Ctx: Filter UPSERT_TICKET, refresh current query, then success toast
        Ctx-->>UI: Display Manual Override badge
    end
```

---

## 4. Design Decisions & Trade-Offs

### 4.1 Frontend State: React Context + `useReducer` vs. Zustand

- **Decision**: Implemented domain state with React's built-in `TicketContext` + `useReducer` alongside `ToastContext`.
- **Rationale**:
  - **Zero runtime overhead**: `package.json` depends only on `react` and `react-dom` at runtime, minimizing bundle size and dependency surface.
  - **Predictable transitions**: A discriminated `TicketAction` union (`FETCH_START`, `FETCH_SUCCESS`, `FETCH_ERROR`, `SET_FILTERS`, `SELECT_TICKET`, `UPSERT_TICKET`, `REMOVE_TICKET`, `SET_SERVER_STATUS`) keeps async API transitions deterministic and colocated with browser `online`/`offline` listeners.
  - **Test ergonomics**: Vitest + MSW component/flow tests wrap components in `<ToastProvider><TicketProvider>` without requiring global singleton store resets between test cases.
- **Trade-offs & Evolution Path**: Because `TicketContext` provides a single context value object, any dispatch re-renders all `useTickets()` consumers. For the current dashboard scale, re-renders are negligible; if the UI grows to thousands of live-streaming rows or multi-page routes requiring granular subscriptions and normalized cache invalidation, migrating to Zustand selectors or TanStack Query can be done behind `useTickets()`.

### 4.2 Persistence: Thread-Safe `InMemoryTicketRepository` (`ConcurrentDictionary` + `Lock`) vs. SQLite / EF Core

- **Decision**: Built `InMemoryTicketRepository` using `ConcurrentDictionary<Guid, Ticket>` (`_tickets`), `Dictionary<string, HashSet<Guid>>` (`_fingerprints`), and a `.NET` `System.Threading.Lock` (`_writeLock`), abstracted behind `ITicketRepository`.
- **Rationale**:
  - **Zero operational friction**: Runs immediately without local database files, EF Core migrations, or connection pool warm-up.
  - **Sub-millisecond performance**: Direct in-memory lookups and cloning yield `1.06 ms` average `POST /tickets` latency and `2.00 ms` filtered `GET /tickets` across 500 records (see `tests/PerformanceTests.cs`).
  - **Atomic multi-index invariants**: `_writeLock` ensures `_tickets` and `_fingerprints` stay strictly synchronized during `Add`, `TryAddUnique`, `Update` (including fingerprint re-keying), and `Delete`, while `Ticket.Clone()` enforces snapshot isolation so callers cannot mutate repository-held objects.
- **Trade-offs & Evolution Path**: State is ephemeral across process restarts, memory grows linearly with ticket volume, filtering relies on LINQ scans rather than B-tree/full-text indexes, and horizontal scaling across multiple backend instances is not supported. Migrating to SQLite, PostgreSQL, or EF Core requires replacing only `ITicketRepository` and `IImportIdempotencyStore`, backing `_fingerprints` with a `UNIQUE` constraint and `ImportIdempotencyEntry` with a TTL-indexed table.

### 4.3 Classification: Deterministic Weighted Keyword Scoring vs. External LLM Inference

- **Decision**: Implemented `AutoClassificationService` as an in-process deterministic weighted keyword engine using compiled regular expressions (`KeywordRegexCache`).
- **Rationale**:
  - **Predictability & auditability**: Identical inputs always yield identical categories, priorities, confidence scores, and keyword evidence—critical for repeatable regression tests, compliance auditing (`ILogger`), and explainable UI badges (`ClassificationConfidence`, `ClassificationReasoning`, `ClassificationKeywords`).
  - **Latency & availability**: Executes locally with zero network hops, zero API token cost, and zero external rate-limit or outage risk (see fresh in-process measurements in `TESTING_GUIDE.md`).
- **Trade-offs & Evolution Path**: Rule-based matching cannot infer intent from novel phrasing, sarcasm, or languages outside the configured keyword tables (`CategoryRules`, `PriorityRules`), and confidence values (`0.55`–`0.98`, fallback `0.30`) are heuristic rather than calibrated probabilities. Because `TicketService` and `BulkImportService` depend only on `IAutoClassificationService`, a hybrid strategy (fast deterministic pass first, delegating low-confidence `"other"` tickets to an asynchronous LLM classifier) can be introduced without controller or UI changes.

### 4.4 Two-Layer Upload Deduplication (`Idempotency-Key` + SHA-256 Content Fingerprint)

- **Decision**: Combined request-level idempotency keys (`IImportIdempotencyStore`) with record-level SHA-256 content fingerprinting (`InMemoryTicketRepository.ComputeFingerprint`).
- **Rationale**: Each layer protects against a distinct failure mode:
  1. **Layer 1 — Transport Idempotency (`Idempotency-Key`)**: Computes `SHA-256(fileBytes + :name:size:autoClassify)` on the client and tracks `InProgress`/`Completed` state on the server. Prevents duplicate processing when a user retries an interrupted upload, returns the cached `BulkImportResult` (`X-Idempotent-Replay: true`) without re-parsing, returns `409 Conflict` if the original request is still running, and releases the key via `Abandon()` if the upload stream drops mid-flight.
  2. **Layer 2 — Content Fingerprint (`customer_email|subject|description`)**: Computes a normalized lowercase SHA-256 digest per ticket row inside `TryAddUnique`. Prevents duplicate tickets even across *separate* uploads without matching `Idempotency-Key` headers (for example, overlapping rows across CSV, JSON, and XML batches or re-selecting the same file later), unless explicitly bypassed with `allow_duplicates=true`.
- **Trade-offs**: `InMemoryImportIdempotencyStore` retains completed entries for a configurable fixed retention period (24 hours by default), caps entries at 1,000 by default, and never expires pending ownership, and content fingerprinting assumes identical `(customer_email, subject, description)` triples represent duplicates unless `allow_duplicates=true` is specified.

---

## 5. Security & Performance Considerations

### 5.1 Security Controls

- **XXE & DTD Attack Prevention (`XmlTicketParser`)**: `XmlTicketParser.Parse` configures `XmlReaderSettings` with `DtdProcessing = DtdProcessing.Prohibit` and `XmlResolver = null`. Any XML document containing `<!DOCTYPE>` or external entity declarations throws `XmlException`, which is converted into a `FormatException` and returned as a sanitized `400 Bad Request` (`"Malformed or unsafe XML file: ..."`).
- **Strict Input & Format Validation**:
  - `TicketValidator` enforces explicit bounds (`subject` 1–200, `description` 10–2000), RFC-compatible email structure (`[GeneratedRegex]` + `MailAddress.TryCreate` exact address check), and strict enum allowlists via `EnumParsing`.
  - `CsvTicketParser` enforces required headers and exact per-row column counts, rejecting malformed quoting (`BadDataFound`) or ragged rows.
  - `ExceptionHandlingMiddleware` prevents stack-trace or internal detail leakage on unhandled exceptions (`500` returns `"An unexpected internal error occurred."` plus `TraceId`).
- **Restricted CORS Policy**: `Program.cs` registers `"FrontendPolicy"` permitting only `http://localhost:5173` and `http://127.0.0.1:5173` rather than wildcard origins, and explicitly exposes only `X-Idempotent-Replay` and `Location`.
- **Upload Buffering Consideration**: `BulkImportService` buffers the entire upload into a `MemoryStream` before parsing so aborted transfers commit zero records. In multi-tenant production environments, enforce explicit Kestrel/MVC limits (`RequestSizeLimit` and `FormOptions.MultipartBodyLengthLimit`) to bound per-request memory allocation.
- **Client-Side Safety**: React JSX escaping mitigates XSS across all ticket text fields; `ticketsApi.ts` URL-encodes route parameters (`encodeURIComponent(id)`); `BulkImportModal` stores idempotency keys in tab-scoped `sessionStorage` and clears them upon completion or non-recoverable failure.

### 5.2 Performance Characteristics & Lock Granularity

- **Lock Granularity**:
  - **Repository (`InMemoryTicketRepository`)**: Uses `Lock _writeLock` exclusively on mutations (`Add`, `TryAddUnique`, `Update`, `Delete`) to maintain atomic consistency between `_tickets` and `_fingerprints`. Concurrent reads (`GetById`, `GetAll`) traverse `ConcurrentDictionary` lock-free and clone returned `Ticket` instances, avoiding read-side lock contention while preventing shared-state corruption. During bulk imports, `BulkImportService` invokes `TryAddUnique` per valid row so lock scopes cover one row rather than blocking concurrent requests for an entire batch.
  - **Idempotency Store (`InMemoryImportIdempotencyStore`)**: `Lock _gate` wraps dictionary lookups, state copies, and a bounded O(capacity) completed-expiry scan (`TryBegin`, `MarkCompleted`, `Abandon`), never remaining held across `Stream.CopyToAsync`, parsing, or repository operations.
- **Sub-Millisecond Classification**: `AutoClassificationService` builds `KeywordRegexCache` once at type initialization with `RegexOptions.IgnoreCase | RegexOptions.Compiled`, eliminating runtime regex compilation and matching all category and priority rules in microseconds per ticket.
- **Client Timeout & Resilience Budgets**: `ticketsApi.ts` enforces tiered request timeouts (`5000 ms` for `/health`, `15000 ms` default CRUD/listing, `60000 ms` for `/tickets/import`) to fail fast on network stalls and preserve unsaved modal inputs.
- **Measured Benchmarks** (`.NET 11.0.100`, [`PerformanceTests.cs`](../tests/PerformanceTests.cs) & [`TESTING_GUIDE.md`](TESTING_GUIDE.md)):
  - Single `POST /tickets` average latency (50 calls): **1.06 ms** (target `< 50.00 ms`)
  - Bulk CSV import (`50` tickets + auto-classify): **6.31 ms** (target `< 500.00 ms`)
  - Combined multi-format import (`100` CSV + JSON + XML + auto-classify): **38.86 ms** (target `< 1000.00 ms`)
  - Filtered `GET /tickets` over `500` seeded records: **2.00 ms** (target `< 100.00 ms`)
  - `100` consecutive `AutoClassificationService.Classify` calls: **2.05 ms** (target `< 200.00 ms`)

## Audited concurrency and bounded storage

`ITicketRepository.Update(id, transform)` serializes the synchronous read, validation, patch, lifecycle changes, and commit under the repository write lock.
Independent field patches use the latest committed ticket; overlapping fields follow lock acquisition order (last writer wins).
Classification uses the same boundary and returns not found when deletion wins. No lock spans an `await`.
Transforms must remain local and synchronous; the built-in classifier performs regex matching and structured logging there.
Reads return deep copies. List enumeration is a concurrent snapshot of values, not a multi-request transaction.
The idempotency store copies supplied summaries and returned entries, including nested error lists and IDs.

The byte limit is 5 MiB and the record limit is 5,000 by default; see API reference for configuration.
These limits bound individual imports, not total ticket storage or total concurrent upload memory.
The parser extension point remains `ITicketParser.Format` plus DI registration.
Remaining allowlists are `BulkImportService.ResolveFormat` MIME/extension inference, its supported-format error text, the UI extension validator, and the file input's `accept` attribute.
Explicit `format` selection is resolved against registered parsers.

Pagination is deferred to preserve the existing array response and client list/statistics behavior.
Concrete follow-up: add optional `limit`/cursor parameters with stable `(created_at,id)` ordering and an opt-in page envelope; update list, board, counts, and filters together.
Current listing scans O(n), sorts matching rows O(m log m), clones O(m), and grows memory with all tickets and owner sets.
Add indexed storage and durable, coordinated import recovery before multi-instance deployment.
Buffering protects incomplete transfers only. It provides neither rollback for unexpected row-processing failures nor crash-safe cross-store completion.
Frontend request generations suppress obsolete successes and failures. Mutations filter their response immediately and refresh the current server query.
