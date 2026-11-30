# Support Ticket System — API Reference

This reference documents the HTTP API exposed by the Support Ticket System backend (`SupportTickets.Api`). All endpoints accept and return JSON unless otherwise noted (such as bulk import uploads in CSV or XML).

---

## 1. Base URL & Transport Conventions

### Base URLs

| Environment | Base URL | Notes |
| --- | --- | --- |
| Backend API (direct) | `http://localhost:5050` | Direct Kestrel HTTP endpoint. |
| Frontend Dev Proxy (Vite) | `http://localhost:5173` | Vite proxies `/tickets` and `/health` to `http://127.0.0.1:5050` (configurable via `VITE_API_PROXY_TARGET`). |

All examples in this document target `http://localhost:5050`. No authentication headers or API tokens are required.

### JSON Conventions

- **Property Naming:** All JSON request and response fields use `snake_case` (`JsonNamingPolicy.SnakeCaseLower`), as do dictionary keys (for example, validation error keys in `details`).
- **Case-Insensitive Input:** JSON property names are matched case-insensitively on deserialization, though `snake_case` is canonical.
- **Enum Serialization:** Enums serialize to lowercase `snake_case` strings (for example, `account_access`, `in_progress`, `web_form`). On input, enum parsing is case-insensitive and accepts both `snake_case` and concatenated forms without underscores (for example, `account_access` or `accountaccess`).
- **Timestamps:** All timestamps (`created_at`, `updated_at`, `resolved_at`, `classified_at`, `timestamp`) are UTC `DateTime` values serialized in ISO 8601 format.

### CORS & Exposed Headers

CORS is configured via the `FrontendPolicy` policy for origins `http://localhost:5173` and `http://127.0.0.1:5173`, allowing any HTTP method and any request header.

The following custom/navigation response headers are explicitly exposed to browser clients:

- `Location` — Returned by `POST /tickets` (`201 Created`) with the URL of the newly created ticket.
- `X-Idempotent-Replay` — Returned with value `"true"` by `POST /tickets/import` when an `Idempotency-Key` matches a previously completed import.

---

## 2. Endpoint Summary

| Method | Path | Description | Success Status |
| --- | --- | --- | --- |
| `GET` | `/health` | Health check returning service status and UTC timestamp | `200 OK` |
| `POST` | `/tickets` | Create a single support ticket (with optional auto-classification) | `201 Created` |
| `POST` | `/tickets/import` | Bulk import tickets from CSV, JSON, or XML with idempotency & deduplication | `200 OK` |
| `GET` | `/tickets` | List tickets with optional filtering and full-text search | `200 OK` |
| `GET` | `/tickets/{id}` | Retrieve a single ticket by GUID | `200 OK` |
| `PUT` | `/tickets/{id}` | Partially or fully update an existing ticket | `200 OK` |
| `DELETE` | `/tickets/{id}` | Delete a ticket by GUID | `204 No Content` |
| `POST` | `/tickets/{id}/auto-classify` | Run rule-based auto-classification on an existing ticket | `200 OK` |

---

## 3. Detailed Endpoint Reference

### `GET /health`

Checks whether the API process is running and responsive.

- **Query Parameters:** None
- **Request Body:** None
- **Response (`200 OK`):**

```json
{
  "status": "ok",
  "timestamp": "2026-11-27T12:30:00.0000000Z"
}
```

#### Example

```bash
curl -s http://localhost:5050/health
```

---

### `POST /tickets`

Creates a new support ticket.

- **Query Parameters:**
  - `auto_classify` (`boolean`, optional, default: `false`) — If `true`, runs the auto-classifier after validation and overwrites `category` and `priority` with the predicted values, populating `classification_confidence`, `classification_reasoning`, and `classification_keywords` and setting `classification_overridden` to `false`.
- **Request Body (`application/json`):** `CreateTicketRequest`
  - Can also include `"auto_classify": true` in the JSON body; auto-classification runs if **either** the query parameter `auto_classify=true` **or** the body field `auto_classify: true` is set.
  - Required fields: `customer_id`, `customer_email`, `customer_name`, `subject`, `description`.
  - Optional defaults when omitted:
    - `category`: `"other"`
    - `priority`: `"medium"`
    - `status`: `"new"`
    - `assigned_to`: `null`
    - `tags`: `[]`
    - `metadata`: `{ "source": "api", "browser": "Unknown", "device_type": "desktop" }`
  - If `status` is set to `"resolved"` on creation, `resolved_at` is set to the creation timestamp; otherwise `resolved_at` is `null`.
- **Response (`201 Created`):**
  - Header: `Location: http://localhost:5050/tickets/{id}`
  - Body: The created `Ticket` object.
- **Error Responses:**
  - `400 Bad Request` — Missing/malformed JSON body or field validation failures (see [Error Responses](#5-error-responses)).

#### Example

```bash
curl -i -X POST "http://localhost:5050/tickets?auto_classify=true" \
  -H "Content-Type: application/json" \
  -d '{
    "customer_id": "CUST-1001",
    "customer_email": "alice@example.com",
    "customer_name": "Alice Smith",
    "subject": "Cannot sign in after password reset",
    "description": "I reset my password twice today and still cannot access my account with 2FA.",
    "tags": ["auth", "2fa"],
    "metadata": {
      "source": "web_form",
      "browser": "Chrome 130",
      "device_type": "desktop"
    }
  }'
```

---

### `POST /tickets/import`

Bulk-imports tickets from CSV, JSON, or XML payloads. Supports both `multipart/form-data` file uploads and raw request bodies, per-record validation (valid records are committed even if other records fail), duplicate detection, and idempotent retries.

#### Query Parameters

| Parameter | Type | Default | Description |
| --- | --- | --- | --- |
| `format` | `string` | `null` | Explicit format override: `csv`, `json`, or `xml` (leading `.` is stripped, case-insensitive). |
| `auto_classify` | `boolean` | `false` | When `true`, runs auto-classification on each valid ticket before saving. |
| `allow_duplicates` | `boolean` | `false` | When `false`, skips tickets whose normalized SHA-256 fingerprint (JSON-encoded tuple of customer email, subject, and description, each trimmed and lowercased) already exists in the store. |

#### Headers

- **Request Header:**
  - `Idempotency-Key` (`string`, optional) — Unique client-generated key for safe retries. Whitespace is trimmed.
    - If the same key is sent while a previous import with that key is still executing, the server returns `409 Conflict`.
    - If the same key and identical bytes, resolved format, `auto_classify`, and `allow_duplicates` options are sent after a previous import succeeded, the server returns `200 OK` with the cached `BulkImportResult` (`idempotent_replay: true`) and sets response header `X-Idempotent-Replay: true` without re-importing records.
    - If an import fails (for example, malformed file or empty body), the key is abandoned so the client can fix the payload and retry with the same key.
- **Response Header (on replay):**
  - `X-Idempotent-Replay: true`

#### Format Detection Order

When `format` is omitted, the backend resolves the format in the following order:
1. File extension from the uploaded filename (for `multipart/form-data`, e.g., `.csv`, `.json`, `.xml`).
2. `Content-Type` media type:
   - `text/csv`, `application/csv` → `csv`
   - `application/json`, `text/json` → `json`
   - `application/xml`, `text/xml` → `xml`

If no supported format can be resolved, the endpoint returns `400 Bad Request`.

#### Upload Modes

1. **`multipart/form-data`:** Reads the form field named `file` (or the first uploaded file if named differently). Returns `400 Bad Request` if no file is present.
2. **Raw Request Body:** Reads `Request.Body` directly. Typically paired with `?format=csv|json|xml` or an appropriate `Content-Type` header.

#### Supported Import File Formats

- **CSV (`csv`):**
  - Header row required. Required columns: `customer_id`, `customer_email`, `customer_name`, `subject`, `description`.
  - Optional columns: `category`, `priority`, `status`, `assigned_to`, `tags` (semicolon `;` or pipe `|` delimited), `source`, `browser`, `device_type`.
  - Every data row must match the header column count; at least one data row is required.
- **JSON (`json`):**
  - Either a top-level JSON array of `CreateTicketRequest` objects (`[...]`) or an object with a `tickets` array (`{ "tickets": [...] }`). Must contain at least one record.
- **XML (`xml`):**
  - Root element `<tickets>` containing one or more `<ticket>` elements. DTD processing is disabled for security.
  - Child elements map to `snake_case` ticket fields (`<customer_id>`, `<customer_email>`, `<customer_name>`, `<subject>`, `<description>`, `<category>`, `<priority>`, `<status>`, `<assigned_to>`).
  - Tags use `<tags><tag>...</tag></tags>`. Metadata uses `<metadata><source>...</source><browser>...</browser><device_type>...</device_type></metadata>`.

#### Response (`200 OK`)

Returns a `BulkImportResult` object summarizing `total_records`, `successful`, `failed`, `skipped_duplicates`, `idempotent_replay`, `imported_ticket_ids`, and row-level `errors`.

#### Error Responses

- `400 Bad Request` — Empty body/file, missing multipart file, unsupported format, or malformed CSV/JSON/XML syntax.
- `409 Conflict` — Another import with the same `Idempotency-Key` is currently in progress.

#### Examples

**CSV via `multipart/form-data`:**

```bash
cat <<'EOF' > /tmp/tickets.csv
customer_id,customer_email,customer_name,subject,description,category,priority,tags,source,device_type
CUST-201,bob@example.com,Bob Jones,Billing double charge,I was charged twice on my monthly invoice for November.,billing_question,high,billing;refund,email,desktop
CUST-202,carol@example.com,Carol Lee,App crashes on export,Clicking export CSV causes the application to freeze and crash.,technical_issue,urgent,crash|export,web_form,mobile
EOF

curl -i -X POST "http://localhost:5050/tickets/import?auto_classify=true&allow_duplicates=false" \
  -H "Idempotency-Key: import-batch-20261127-01" \
  -F "file=@/tmp/tickets.csv;type=text/csv"
```

**Idempotency retry (replays cached result with `X-Idempotent-Replay: true`):**

```bash
curl -i -X POST "http://localhost:5050/tickets/import?auto_classify=true&allow_duplicates=false" \
  -H "Idempotency-Key: import-batch-20261127-01" \
  -F "file=@/tmp/tickets.csv;type=text/csv"
```

**JSON via raw body:**

```bash
curl -X POST "http://localhost:5050/tickets/import?format=json&auto_classify=true" \
  -H "Content-Type: application/json" \
  -d '{
    "tickets": [
      {
        "customer_id": "CUST-301",
        "customer_email": "dan@example.com",
        "customer_name": "Dan Miller",
        "subject": "Dark mode request",
        "description": "Please add a dark mode theme option in user settings.",
        "tags": ["ui", "enhancement"]
      }
    ]
  }'
```

**XML via raw body:**

```bash
curl -X POST "http://localhost:5050/tickets/import?format=xml" \
  -H "Content-Type: application/xml" \
  -d '<tickets>
  <ticket>
    <customer_id>CUST-401</customer_id>
    <customer_email>eve@example.com</customer_email>
    <customer_name>Eve Adams</customer_name>
    <subject>Regression in search filter</subject>
    <description>Steps to reproduce: open dashboard, type query, expected behavior fails.</description>
    <priority>high</priority>
    <tags>
      <tag>search</tag>
      <tag>regression</tag>
    </tags>
    <metadata>
      <source>api</source>
      <browser>Firefox 132</browser>
      <device_type>desktop</device_type>
    </metadata>
  </ticket>
</tickets>'
```

---

### `GET /tickets`

Lists all tickets, optionally filtered by enum fields, assignee, and search query. Results are sorted by `created_at` descending, then by `id` ascending.

#### Query Parameters

| Parameter | Type | Description |
| --- | --- | --- |
| `category` | `string` | Filter by exact `TicketCategory` (e.g., `account_access`, `technical_issue`). |
| `priority` | `string` | Filter by exact `TicketPriority` (`urgent`, `high`, `medium`, `low`). |
| `status` | `string` | Filter by exact `TicketStatus` (`new`, `in_progress`, `waiting_customer`, `resolved`, `closed`). |
| `assigned_to` | `string` | Case-insensitive exact match against `assigned_to` (trimmed). |
| `search` | `string` | Case-insensitive substring match across `subject`, `description`, `customer_name`, `customer_email`, `customer_id`, and `tags`. |

- **Response (`200 OK`):** JSON array of `Ticket` objects (`[]` when no tickets match).
- **Error Responses:**
  - `400 Bad Request` — Invalid `category`, `priority`, or `status` filter value.

#### Example

```bash
curl -s "http://localhost:5050/tickets?status=new&priority=urgent&search=password"
```

---

### `GET /tickets/{id}`

Retrieves a single ticket by its UUID (`Guid`).

- **Path Parameters:**
  - `id` (`uuid`, required) — Ticket ID.
- **Response (`200 OK`):** `Ticket` object.
- **Error Responses:**
  - `400 Bad Request` — `id` is not a valid GUID.
  - `404 Not Found` — No ticket exists with the specified `id`.

#### Example

```bash
curl -s http://localhost:5050/tickets/3fa85f64-5717-4562-b3fc-2c963f66afa6
```

---

### `PUT /tickets/{id}`

Updates an existing ticket. Only fields provided as non-null in `UpdateTicketRequest` are modified, making both partial and full updates possible.

- **Path Parameters:**
  - `id` (`uuid`, required) — Ticket ID.
- **Request Body (`application/json`):** `UpdateTicketRequest`
  - **Assignee clearing:** Set `"clear_assigned_to": true` to explicitly clear `assigned_to` to `null` (takes precedence over `assigned_to`). Sending `"assigned_to": ""` (whitespace) also clears `assigned_to` to `null`.
  - **Metadata merging:** Providing `metadata` updates only the non-null subfields (`source`, `browser`, `device_type`); omitted subfields retain their existing values. Passing blank `metadata.browser` resets it to `"Unknown"`.
  - **Tags replacement:** Providing `tags` replaces the entire tag list (trimmed and case-insensitively deduplicated). Omitting `tags` preserves existing tags.
- **Server-Side Side Effects:**
  - `updated_at` is always updated to the current UTC timestamp.
  - **`resolved_at` lifecycle:**
    - Transitioning from any non-`resolved` status to `resolved` sets `resolved_at` to the current UTC timestamp.
    - Transitioning from `resolved` to `new`, `in_progress`, or `waiting_customer` clears `resolved_at` back to `null`.
    - Transitioning from `resolved` to `closed` (or updating a `resolved` ticket while keeping it `resolved`) preserves the existing `resolved_at` value.
  - **Manual classification override:** If the request provides `category` or `priority` and the resulting value differs from the ticket's existing `category` or `priority`, `classification_overridden` is set to `true` and the override is logged.
- **Response (`200 OK`):** Updated `Ticket` object.
- **Error Responses:**
  - `400 Bad Request` — Invalid `id` format, missing body, or validation errors.
  - `404 Not Found` — Ticket does not exist.

#### Example

```bash
curl -X PUT http://localhost:5050/tickets/3fa85f64-5717-4562-b3fc-2c963f66afa6 \
  -H "Content-Type: application/json" \
  -d '{
    "status": "resolved",
    "priority": "high",
    "assigned_to": "agent-maria",
    "tags": ["auth", "resolved-by-tier2"]
  }'
```

---

### `DELETE /tickets/{id}`

Deletes a ticket and removes its ID from the fingerprint ownership set. The fingerprint remains indexed while any matching ticket survives.

- **Path Parameters:**
  - `id` (`uuid`, required) — Ticket ID.
- **Response (`204 No Content`):** Empty response body.
- **Error Responses:**
  - `400 Bad Request` — `id` is not a valid GUID.
  - `404 Not Found` — Ticket does not exist.

#### Example

```bash
curl -i -X DELETE http://localhost:5050/tickets/3fa85f64-5717-4562-b3fc-2c963f66afa6
```

---

### `POST /tickets/{id}/auto-classify`

Runs the rule-based keyword classifier against an existing ticket's `subject` and `description`.

- **Path Parameters:**
  - `id` (`uuid`, required) — Ticket ID.
- **Request Body:** None
- **Side Effects on Ticket:**
  - Updates `category`, `priority`, `classification_confidence`, `classification_reasoning`, and `classification_keywords`.
  - Resets `classification_overridden` to `false`.
  - Updates `updated_at` to the current UTC timestamp.
- **Response (`200 OK`):** `ClassificationResponse` object.
- **Error Responses:**
  - `400 Bad Request` — `id` is not a valid GUID.
  - `404 Not Found` — Ticket does not exist.

#### Example

```bash
curl -X POST http://localhost:5050/tickets/3fa85f64-5717-4562-b3fc-2c963f66afa6/auto-classify
```

---

## 4. Data Models, Constraints & Enums

### `Ticket`

| Field | JSON Type | Constraints / Notes |
| --- | --- | --- |
| `id` | `string` (UUID) | Server-generated `Guid`. |
| `customer_id` | `string` | Required, non-whitespace, trimmed. |
| `customer_email` | `string` | Required, trimmed; must match `^[^@\s]+@[^@\s]+\.[^@\s]{2,}$` and parse cleanly via `MailAddress.TryCreate`. |
| `customer_name` | `string` | Required, non-whitespace, trimmed. |
| `subject` | `string` | Required; **1–200 characters** after trimming. |
| `description` | `string` | Required; **10–2000 characters** after trimming. |
| `category` | `string` (`TicketCategory`) | Defaults to `"other"`. |
| `priority` | `string` (`TicketPriority`) | Defaults to `"medium"`. |
| `status` | `string` (`TicketStatus`) | Defaults to `"new"`. |
| `created_at` | `string` (ISO 8601 UTC) | Server-generated on creation. |
| `updated_at` | `string` (ISO 8601 UTC) | Server-updated on create, update, and auto-classify. |
| `resolved_at` | `string \| null` (ISO 8601 UTC) | Managed automatically based on `status` transitions. |
| `assigned_to` | `string \| null` | Optional; trimmed (whitespace-only becomes `null`). |
| `tags` | `string[]` | Defaults to `[]`. Items are trimmed, empty items dropped, case-insensitively deduplicated. |
| `metadata` | `TicketMetadata` | Nested metadata object. |
| `classification_confidence` | `number \| null` | `0.30` when no category keywords match; `0.55`–`0.98` when classified by keywords; `null` if never auto-classified. |
| `classification_reasoning` | `string \| null` | Human-readable explanation of matched keywords, or `null` if never auto-classified. |
| `classification_keywords` | `string[]` | Matched category and priority keywords; defaults to `[]`. |
| `classification_overridden` | `boolean` | `false` initially or after auto-classification; `true` if `category` or `priority` is manually changed via `PUT /tickets/{id}`. |

### `TicketMetadata`

| Field | JSON Type | Default | Constraints / Notes |
| --- | --- | --- | --- |
| `source` | `string` (`TicketSource`) | `"api"` | Must be a valid `TicketSource` value. |
| `browser` | `string` | `"Unknown"` | Trimmed string; blank values default/reset to `"Unknown"`. |
| `device_type` | `string` (`DeviceType`) | `"desktop"` | Must be a valid `DeviceType` value. |

### `CreateTicketRequest` & `UpdateTicketRequest`

- **`CreateTicketRequest`:** Accepts `customer_id`, `customer_email`, `customer_name`, `subject`, `description`, `category`, `priority`, `status`, `assigned_to`, `tags`, `metadata` (`{ source, browser, device_type }`), and `auto_classify` (`boolean`, default `false`).
- **`UpdateTicketRequest`:** Accepts the same ticket fields (all optional/nullable for partial updates) plus `clear_assigned_to` (`boolean`, default `false`), and omits `auto_classify`. Non-null `customer_id` and `customer_name` cannot be empty/whitespace.

### `BulkImportResult`

| Field | JSON Type | Description |
| --- | --- | --- |
| `total_records` | `integer` | Total parsed records in the uploaded payload. |
| `successful` | `integer` | Number of valid, non-duplicate records created. |
| `failed` | `integer` | Number of records that failed validation. |
| `skipped_duplicates` | `integer` | Number of valid records skipped because an identical fingerprint (normalized email, subject, description tuple) already existed (when `allow_duplicates=false`). |
| `idempotent_replay` | `boolean` | `true` if served from the idempotency cache; otherwise `false`. |
| `imported_ticket_ids` | `string[]` (UUID[]) | IDs of newly created tickets in this import. |
| `errors` | `ImportRowError[]` | Validation failures per record (`{ "record_index": 1, "errors": ["..."] }`, 1-based index). |

### `ClassificationResponse`

| Field | JSON Type | Description |
| --- | --- | --- |
| `ticket_id` | `string` (UUID) | ID of the classified ticket. |
| `category` | `string` (`TicketCategory`) | Predicted category. |
| `priority` | `string` (`TicketPriority`) | Predicted priority (`medium` if no priority keywords match). |
| `confidence` | `number` | Confidence score (`0.30` fallback or `0.55`–`0.98`). |
| `reasoning` | `string` | Explanation citing matched keywords or fallback notice. |
| `keywords_found` | `string[]` | Distinct matched category and priority keywords. |
| `classified_at` | `string` (ISO 8601 UTC) | Timestamp when classification ran. |

### `ApiErrorResponse`

| Field | JSON Type | Description |
| --- | --- | --- |
| `error` | `string` | Human-readable summary of the error. |
| `details` | `object \| null` | Optional map of `snake_case` field names to `string[]` error messages (present on validation and model-binding errors). |
| `trace_id` | `string \| null` | Request trace identifier (populated by exception-handling middleware on unhandled/format/bad-HTTP errors). |

### Allowed Enum Values

All enum outputs use canonical `snake_case`. Input parsing is case-insensitive and also accepts the no-underscore alias where applicable.

| Enum | Canonical Values (`snake_case`) | Accepted Input Aliases |
| --- | --- | --- |
| `TicketCategory` | `account_access`, `technical_issue`, `billing_question`, `feature_request`, `bug_report`, `other` | `accountaccess`, `technicalissue`, `billingquestion`, `featurerequest`, `bugreport` |
| `TicketPriority` | `urgent`, `high`, `medium`, `low` | — |
| `TicketStatus` | `new`, `in_progress`, `waiting_customer`, `resolved`, `closed` | `inprogress`, `waitingcustomer` |
| `TicketSource` | `web_form`, `email`, `api`, `chat`, `phone` | `webform` |
| `DeviceType` | `desktop`, `mobile`, `tablet` | — |

---

## 5. Error Responses

### `400 Bad Request`

Returned for validation errors, invalid enum filters, invalid GUID path parameters, malformed JSON payloads, or invalid/empty bulk-import files.

**Field validation error (`POST /tickets`, `PUT /tickets/{id}`, `GET /tickets`):**

```json
{
  "error": "Validation failed.",
  "details": {
    "customer_email": [
      "Invalid email address 'not-an-email'."
    ],
    "description": [
      "Description must be between 10 and 2000 characters (received 5)."
    ]
  },
  "trace_id": null
}
```

*(For invalid query filters on `GET /tickets`, `error` is `"Invalid filter parameters."`. For malformed JSON model binding, `error` is `"Invalid request payload."`.)*

**Invalid GUID or missing body (no `details`):**

```json
{
  "error": "Invalid ticket ID format 'not-a-guid'.",
  "details": null,
  "trace_id": null
}
```

**Malformed bulk import or bad HTTP request (from exception middleware):**

```json
{
  "error": "CSV is missing required header(s): subject.",
  "details": null,
  "trace_id": "0HN8K2L1P0ABC:00000001"
}
```

### `404 Not Found`

Returned by `GET /tickets/{id}`, `PUT /tickets/{id}`, `DELETE /tickets/{id}`, and `POST /tickets/{id}/auto-classify` when the GUID does not match an existing ticket.

```json
{
  "error": "Ticket '3fa85f64-5717-4562-b3fc-2c963f66afa6' was not found.",
  "details": null,
  "trace_id": null
}
```

### `409 Conflict`

Returned by `POST /tickets/import` when a request arrives with an `Idempotency-Key` that is currently in progress from another active import request.

```json
{
  "error": "An import with this Idempotency-Key is currently in progress.",
  "details": null,
  "trace_id": null
}
```

### `500 Internal Server Error`

Returned by `ExceptionHandlingMiddleware` when an unhandled server exception occurs.

```json
{
  "error": "An unexpected internal error occurred.",
  "details": null,
  "trace_id": "0HN8K2L1P0ABC:00000002"
}
```

## Import limits, conflicts, and persistence

The default payload limit is **5,242,880 bytes** and the default record limit is **5,000**.
Set `ImportLimits__MaxUploadBytes` and `ImportLimits__MaxRecords` to positive values to override them.
An oversized payload or record set returns `400` with an `error` describing the limit, before ticket writes.
Hosting servers may impose a lower body limit and return `413`.

A reused `Idempotency-Key` with different bytes or resolved import options returns `409`:

```json
{"error":"Idempotency-Key was already used with different content or import options."}
```

An identical request while its owner is processing returns `409` with “currently in progress”.
An exact completed retry returns the original IDs and summary, `idempotent_replay: true`, and `X-Idempotent-Replay: true`.
The original response has no replay header. Filenames and MIME types matter only when resolving the parser format.

Completed recovery entries expire **24 hours after completion**. Capacity defaults to **1,000 entries**.
Configure `ImportIdempotency__Retention` (TimeSpan, e.g. `01:00:00`) and `ImportIdempotency__Capacity`.
Pending entries never expire or get evicted. A full store returns `503` with “Import recovery capacity reached. Retry later.”
A process restart loses both tickets and recovery state. After completed-entry expiry, `allow_duplicates=true` can insert duplicates again.

JSON arrays and `{ "tickets": [...] }` wrappers support null rows as validation failures.
`[null]` returns `200`, `total_records: 1`, `successful: 0`, `failed: 1`, and a one-based row error:

```json
{"record_index":1,"errors":["Ticket record must be an object, not null."]}
```

Valid object rows persist even when other object/null rows fail validation.
Malformed documents or incompatible JSON value types return `400` before any row writes.
CSV header lookup trims whitespace and ignores case; quoted multiline fields preserve internal newlines.
Uploads finish buffering before parsing or writing. Buffering is not a database transaction or a crash-safe commit across stores.
Unexpected failures during row processing may leave previously inserted rows; default content deduplication protects retries within the surviving process.
