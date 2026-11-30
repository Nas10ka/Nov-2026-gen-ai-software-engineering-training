# SupportDesk AI — Support Agent User Guide

Welcome to **SupportDesk AI**, the intelligent customer support and auto-classification console. This guide walks through everything you need to manage customer tickets—from triaging your queue and running AI auto-classification to importing tickets in bulk and recovering safely from network interruptions.

---

## 1. Console Overview

SupportDesk AI uses a Jira Service Management layout with a sticky top bar, a left **Customer Support (`SUP`)** project sidebar, live queue metrics, and switchable **List view** and **Board view**:

### Left Sidebar (`Views` & `Queues`)
- **Views**: Switch between **List view** (Jira Issue Navigator table with `SUP-XXXX` issue keys, assignee avatars, and AI confidence scores) and **Board view** (5-column Kanban board: `New`, `In Progress`, `Waiting Customer`, `Resolved`, `Closed`, supporting drag-and-drop and inline status transition dropdowns).
- **Queues**: One-click preset filters (**All open & closed**, **New triage**, **In progress**, **Waiting on customer**, **Urgent priority**, **Resolved**).

### Header & API Status Indicator
At the top of the screen, the header provides quick actions (**Bulk Import** and **+ New Ticket**) alongside a live **API Status Indicator** pill next to the **SupportDesk AI** title:

| Status Pill | Meaning |
| --- | --- |
| **API Online** (green) | Connected to the backend ticket service; all actions sync normally. |
| **Server Down** (amber) | Your browser is online, but the backend API is unreachable or timed out. |
| **Offline** (red) | Your browser has lost its network connection. |

### KPI Stats Bar
Directly below the header, four summary cards update dynamically to reflect the tickets in your current view (including any active filters):

- **Total Tickets**: Total number of tickets matching the current view.
- **Urgent Priority**: Count of tickets marked **Urgent**.
- **Active Queue**: Tickets currently awaiting action (**New**, **In Progress**, or **Waiting Customer**).
- **Resolved / Closed**: Tickets marked **Resolved** or **Closed**.

### Responsive Ticket List (Desktop & Mobile)
The ticket queue adapts automatically to your screen size:

- **Desktop Table View** (medium and larger screens): Displays tickets in Jira Issue Navigator rows with columns for **Key** (`SUP-XXXX`), **Summary & Reporter** (clickable subject plus customer name and email), **Category**, **Priority** (directional priority icons), **Status** (uppercase status lozenges), **Assignee** (initials avatar), **AI Score** (confidence percentage and an **Override** pill when manually adjusted, or `Unclassified`), and **Actions** (**View**, **Classify**, **Edit**, **Delete**).
- **Mobile Card View** (smaller screens): Stacks each ticket into a compact card showing the subject, priority badge, customer name and email, category and status badges, and action buttons (**View**, **Classify**, **Edit**, **Delete**).

If no tickets match your current filters (or the queue is empty), the console displays an empty-state message prompting you to create a ticket, adjust your filters, or use **Bulk Import**. Confirmation and error notifications appear briefly in the bottom-right corner.

---

## 2. Searching and Filtering Tickets

Use the filter bar above the ticket list to narrow down your queue. All filters combine together and update the ticket list and KPI stats immediately.

- **Search**: Type any free-text term to search across ticket **subject**, **description**, **customer name**, **customer email**, **customer ID**, and **tags** (case-insensitive).
- **Category**: Filter by **All Categories**, **Account Access**, **Technical Issue**, **Billing Question**, **Feature Request**, **Bug Report**, or **Other**.
- **Priority**: Filter by **All Priorities**, **Urgent**, **High**, **Medium**, or **Low**.
- **Status**: Filter by **All Statuses**, **New**, **In Progress**, **Waiting Customer**, **Resolved**, or **Closed**.
- **Clearing Filters**: Whenever a search term or dropdown filter is active, a **Clear** button appears next to the **Status** dropdown. Click **Clear** to reset all filters and return to the full ticket queue.

---

## 3. Creating and Editing Tickets

Click **+ New Ticket** in the header to create a ticket, or click **Edit** on a ticket row/card (or **Edit Ticket** inside the detail drawer) to modify an existing one.

### Required Fields & Validation Rules
Required fields are marked with `*` and validated before submission:

- **Customer ID \***: Required (cannot be blank).
- **Customer Name \***: Required (cannot be blank).
- **Customer Email \***: Required; must be a valid email address (for example, `jane@example.com`).
- **Subject \***: Required; maximum **200 characters**. A live counter (`<count> / 200`) tracks the trimmed character length as you type.
- **Description \***: Required; must be between **10 and 2000 characters**. A live counter (`<count> / 2000`) tracks the trimmed character length.

Validation errors appear directly beneath the affected field and clear automatically as you update that field.

### Classification, Assignment, Tags & Metadata
- **Category**, **Priority**, and **Status**: Select values from the dropdowns. New tickets default to **Other**, **Medium**, and **New**.
- **Assigned Agent**: Optionally enter an agent ID (for example, `agent_sam`). When editing, clearing this field unassigns the ticket.
- **Tags**: Enter one or more tags separated by commas or semicolons (for example, `login, 2fa, urgent`). Extra whitespace and duplicate tags (case-insensitive) are automatically cleaned up on save.
- **Metadata**:
  - **Source**: **Web Form** (default), **Email**, **API**, **Chat**, or **Phone**.
  - **Device Type**: **Desktop** (default), **Mobile**, or **Tablet**.
  - **Browser**: Browser identifier (defaults to `Chrome 130` on new tickets, or `Unknown` if left blank).

### Auto-Classify on Create
When creating a new ticket, the **Run auto-classification on create (category, priority & confidence)** checkbox is enabled by default. Leaving it checked lets SupportDesk AI automatically set the ticket's category, priority, confidence score, reasoning, and matched keywords as soon as you click **Create Ticket**. Uncheck it if you want to keep the manually selected category and priority without running AI classification.

When editing an existing ticket, click **Save Changes** to apply your updates.

---

## 4. Viewing Ticket Details & Running Auto-Classification

Click any ticket's **subject** or **View** button to open the **Ticket Details** slide-over drawer.

### Inside the Detail Drawer
The drawer displays:
- **Header & Badges**: Ticket ID, subject, **Category**, **Priority**, **Status**, and the **Manual Override** badge (when applicable).
- **Description**: The full ticket message.
- **Auto-Classification Analysis Panel**:
  - **Confidence Score**: A percentage (e.g., `88%`) paired with a visual progress bar indicating how confident the classifier is in its result.
  - **Reasoning**: A concise explanation of why the AI chose that category and priority.
  - **Keywords**: Matched terms extracted from the ticket's subject and description, displayed as keyword pills.
  - If the ticket has not been analyzed yet, the panel prompts you to click **Run Auto-Classify**.
- **Customer & Assignment Details**: Customer Name, Customer Email, Customer ID, Assigned To (`Unassigned` if none), Source / Device / Browser, Resolved At, Created At, and Updated At.
- **Tags**: Displayed as `#tag` chips when present.

### Triggering Auto-Classification
You can run (or re-run) AI classification in two places:
1. Click **Run Auto-Classify** inside the **Auto-Classification Analysis** panel of the detail drawer.
2. Click **Classify** directly on a ticket row (desktop) or card (mobile) in the ticket list.

While analysis is running, the button displays **Classifying...**. Once complete, the ticket updates immediately with the new category, priority, confidence score, reasoning, and keywords, and a confirmation toast summarizes the result.

---

## 5. Manual Overrides & the `Manual Override` Badge

Sometimes AI classification needs human judgment. When you **Edit** a ticket and change its **Category** or **Priority** to a different value, SupportDesk AI records a manual override:

- **In the Ticket Details drawer**: An amber **`Manual Override`** badge appears alongside the Category, Priority, and Status badges.
- **In the Desktop Ticket Table**: An **`Override`** badge appears next to the confidence score in the **Confidence** column.

This badge signals to other agents that the ticket's category or priority was intentionally adjusted by a support agent rather than left as the raw AI prediction.

> **Tip:** If you later click **Run Auto-Classify** (or **Classify**) on an overridden ticket, the AI classification will overwrite the category and priority with its new prediction and clear the `Manual Override` badge.

---

## 6. Bulk Importing Tickets (CSV, JSON & XML)

Use **Bulk Import** in the header to upload multiple tickets at once from a file.

### Preparing Your File
SupportDesk AI accepts **`.csv`**, **`.json`**, and **`.xml`** files. Selecting any other file type displays an error message.

- **CSV (`.csv`)**: Must include a header row with required columns `customer_id`, `customer_email`, `customer_name`, `subject`, and `description`. Optional columns include `category`, `priority`, `status`, `assigned_to`, `tags` (separated by `;` or `|`), `source`, `browser`, and `device_type`.
- **JSON (`.json`)**: Provide either a top-level array of ticket objects (`[...]`) or an object containing a `"tickets"` array (`{ "tickets": [...] }`) using snake_case field names.
- **XML (`.xml`)**: Use a `<tickets>` root element containing one or more `<ticket>` child elements (with optional `<tags><tag>...</tag></tags>` and `<metadata>` blocks).

### Running an Import
1. Click **Bulk Import** in the header.
2. Click the file drop area to browse and select your `.csv`, `.json`, or `.xml` file.
3. Keep **Auto-classify imported tickets (category, priority & confidence)** checked if you want each valid imported ticket to be classified automatically on import.
4. Click **Upload & Import**.

### Reading the Import Summary
Once the upload finishes, the **Import Summary** panel displays four metrics:

| Metric | What It Means |
| --- | --- |
| **Total** | Total number of ticket records parsed from your file. |
| **Successful** | Records that passed validation and were added to the ticket queue. |
| **Failed** | Records rejected due to validation errors (not imported). |
| **Duplicates Skipped** | Records matching an existing ticket's content fingerprint (same customer email, subject, and description) that were skipped so duplicates are not created. |

If **Failed** is greater than `0`, a **Row Validation Errors** section lists each failed record by number (for example, `Record #3:`) along with the specific validation errors so you can correct those rows and re-import them.

---

## 7. Handling Connectivity Drops & Server Downtime

SupportDesk AI is designed to protect your work when network connections drop or the backend server restarts.

### Connection Status Banner
When connectivity is interrupted, a warning banner appears directly beneath the header:

- **`Browser offline:`** Your device has lost network connectivity (header pill shows **Offline**). Once your device reconnects, the console automatically detects the restored connection and refreshes the ticket list.
- **`Backend server unreachable:`** Your browser is online, but the SupportDesk AI API is down or timed out (header pill shows **Server Down**).
- **`Retry Connection`**: Click this button in the banner to test the backend health endpoint and reload tickets.

### Preserved Form Inputs
If you click **Create Ticket** or **Save Changes** while the server is unreachable or offline:
- The ticket form **stays open**—none of your typed fields, tags, or metadata are lost.
- An alert inside the form informs you that saving failed and confirms your inputs are preserved.
- Wait until the connection recovers (or click **Retry Connection**), then submit the form again.

### Safely Retrying an Interrupted Bulk Upload
Bulk uploads use deterministic **idempotency keys** generated from your file's contents, name, size, and auto-classify setting:

1. If your connection drops or times out mid-upload, the modal keeps your selected file and idempotency key and displays an amber alert with a **`Retry Upload`** button.
2. If the server is still finishing the original upload when you retry, a message asks you to wait a moment and click **`Retry Upload`** again to retrieve the result.
3. Click **`Retry Upload`** once connectivity is restored. If the server already processed your batch, it returns the original import summary without creating duplicate tickets and displays the **`Recovered Safely (0 Duplicates)`** badge in the **Import Summary** header.
