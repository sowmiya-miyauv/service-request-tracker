# Service Request Tracker

A full-stack internal service request tracking application allowing employees to submit, view, filter, and track requests (such as broken laptops, hardware issues, and software access requests) through a strict sequential workflow persisted in **MySQL**.

## Features

- **Create service requests** with title, description, and priority (`Low`, `Medium`, `High`).
- **Server-controlled defaults** — new requests always start with status `Open`, a generated unique ID, and UTC timestamps; client-supplied `id`, `status`, or timestamp fields are ignored.
- **View all requests** ordered newest first (`CreatedAt DESC, Id DESC`) with ID, title, description, priority, status, created timestamp, updated timestamp, and available actions.
- **Server-side status filtering** (`All`, `Open`, `InProgress`, `Resolved`) with strict query validation.
- **Sequential status workflow** enforced on the backend: `Open → InProgress → Resolved`. Skipping steps, backward transitions, and same-status updates are rejected with clear `400 Bad Request` errors.
- **Summary dashboard cards** showing `Total Requests`, `Open`, `In Progress`, and `Resolved` counts across all requests regardless of the active filter.
- **Validation & error handling** — client-side and server-side validation using RFC 7807 `ProblemDetails` / `ValidationProblemDetails`, trimming inputs, rejecting numeric enum values (both unquoted integers like `2` and numeric strings like `"2"`), and handling backend failures gracefully without exposing stack traces.
- **Automated integration tests** using xUnit, `WebApplicationFactory`, and an isolated relational SQLite in-memory database.

## Technology Stack

### Frontend
- React 18 with Vite 5
- JavaScript (ES Modules)
- Redux Toolkit (`createSlice`, `createAsyncThunk`)
- Axios
- Tailwind CSS v3
- Lucide React

### Backend
- ASP.NET Core 8 Web API (C#)
- Entity Framework Core 8 (`8.0.31`)
- `Pomelo.EntityFrameworkCore.MySql` (`8.0.3`)
- MySQL 8.0
- Swagger / OpenAPI (`Swashbuckle.AspNetCore` `6.6.2`)
- xUnit + `Microsoft.AspNetCore.Mvc.Testing` + `Microsoft.EntityFrameworkCore.Sqlite`

## Architecture Overview

```text
React + Redux Toolkit (localhost:5173)
        │  Axios REST / JSON
        ▼
ServiceRequestsController (ASP.NET Core 8, localhost:5050)
        │  HTTP contract, model validation, ProblemDetails
        ▼
ServiceRequestService
        │  Business rules & strict status transition validation
        ▼
ApplicationDbContext (EF Core 8 + Pomelo)
        │
        ▼
MySQL 8.0 (service_request_tracker.service_requests)
```

### Technical Decisions & Rationale

1. **Lightweight Controller–Service Architecture with Direct EF Core**
   The application uses a layered controller–service structure with `ApplicationDbContext` injected directly into `ServiceRequestService`. This cleanly separates HTTP concerns from business logic and workflow rules without adding generic repository, CQRS, or MediatR abstractions that would add boilerplate without proportional value for a focused application.

2. **Strict String Enum Handling (`StrictStringEnumConverterFactory`)**
   By default, `System.Text.Json`'s `JsonStringEnumConverter` still accepts quoted numeric strings (such as `"2"`) even when `allowIntegerValues` is `false`. A custom `StrictStringEnumConverterFactory` enforces letter-only enum names (case-insensitive exact match) on JSON inputs while rejecting integer tokens, numeric strings, and undefined values, and always serializes canonical PascalCase strings (`Low`, `Medium`, `High`, `Open`, `InProgress`, `Resolved`). The `?status=` query parameter uses matching strict validation in `ServiceRequestsController`.

3. **Non-Throwing Service Results**
   Expected business failures (missing ID, invalid status transition) return a typed `ServiceResult<T>` rather than throwing exceptions. The controller maps outcomes directly to `200`, `201`, `400`, or `404` RFC 7807 responses.

4. **UTC Timestamp Consistency**
   EF Core applies a `ValueConverter<DateTime, DateTime>` so timestamps read from MySQL (or SQLite during tests) always retain `DateTimeKind.Utc` and serialize with a trailing `Z`.

## Project Folder Structure

```text
service-request-tracker/
├── backend/
│   ├── ServiceRequestTracker.Api/
│   │   ├── Controllers/
│   │   │   └── ServiceRequestsController.cs
│   │   ├── Data/
│   │   │   └── ApplicationDbContext.cs
│   │   ├── DTOs/
│   │   │   ├── CreateServiceRequestDto.cs
│   │   │   ├── ServiceRequestResponseDto.cs
│   │   │   └── UpdateRequestStatusDto.cs
│   │   ├── Enums/
│   │   │   ├── RequestPriority.cs
│   │   │   └── RequestStatus.cs
│   │   ├── Json/
│   │   │   └── StrictStringEnumConverterFactory.cs
│   │   ├── Migrations/
│   │   │   ├── 20261222054351_InitialCreate.cs
│   │   │   ├── 20261222054351_InitialCreate.Designer.cs
│   │   │   └── ApplicationDbContextModelSnapshot.cs
│   │   ├── Models/
│   │   │   └── ServiceRequest.cs
│   │   ├── Properties/
│   │   │   └── launchSettings.json
│   │   ├── Services/
│   │   │   ├── IServiceRequestService.cs
│   │   │   └── ServiceRequestService.cs
│   │   ├── appsettings.json
│   │   ├── appsettings.Development.json
│   │   ├── Program.cs
│   │   └── ServiceRequestTracker.Api.csproj
│   ├── ServiceRequestTracker.Tests/
│   │   ├── CustomWebApplicationFactory.cs
│   │   ├── ServiceRequestsApiTests.cs
│   │   └── ServiceRequestTracker.Tests.csproj
│   └── ServiceRequestTracker.sln
├── frontend/
│   ├── src/
│   │   ├── app/
│   │   │   └── store.js
│   │   ├── components/
│   │   │   ├── ErrorMessage.jsx
│   │   │   ├── Header.jsx
│   │   │   ├── PriorityBadge.jsx
│   │   │   ├── RequestFilters.jsx
│   │   │   ├── RequestForm.jsx
│   │   │   ├── RequestTable.jsx
│   │   │   ├── StatusBadge.jsx
│   │   │   └── SummaryCards.jsx
│   │   ├── features/
│   │   │   └── requests/
│   │   │       └── requestsSlice.js
│   │   ├── pages/
│   │   │   └── Dashboard.jsx
│   │   ├── services/
│   │   │   └── requestApi.js
│   │   ├── App.jsx
│   │   ├── index.css
│   │   └── main.jsx
│   ├── .env.example
│   ├── index.html
│   ├── package.json
│   ├── package-lock.json
│   ├── postcss.config.js
│   ├── tailwind.config.js
│   └── vite.config.js
├── .gitignore
└── README.md
```

## Prerequisites

- **.NET 8 SDK** (`dotnet --list-sdks` shows `8.0.x`)
- **Node.js 18+ (20 LTS recommended)** and **npm**
- **MySQL 8.0** server running locally on port `3306`
- **EF Core CLI** (`dotnet tool install --global dotnet-ef` if not already installed)

## MySQL Database Setup

Create the database in MySQL:

```sql
CREATE DATABASE IF NOT EXISTS service_request_tracker
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;
```

## Database Connection Configuration

`backend/ServiceRequestTracker.Api/appsettings.json` contains only placeholder values—never commit real credentials.

### Option A: .NET User Secrets (recommended for local development)

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Server=localhost;Port=3306;Database=service_request_tracker;User=YOUR_DB_USER;Password=YOUR_DB_PASSWORD;" \
  --project backend/ServiceRequestTracker.Api
```

### Option B: Environment Variable

```bash
export ConnectionStrings__DefaultConnection="Server=localhost;Port=3306;Database=service_request_tracker;User=YOUR_DB_USER;Password=YOUR_DB_PASSWORD;"
```

## EF Core Migrations

Apply existing migrations to MySQL:

```bash
dotnet ef database update \
  --project backend/ServiceRequestTracker.Api \
  --startup-project backend/ServiceRequestTracker.Api
```

Create a new migration after model changes:

```bash
dotnet ef migrations add <MigrationName> \
  --project backend/ServiceRequestTracker.Api \
  --startup-project backend/ServiceRequestTracker.Api
```

## Running the Application

### 1. Start the Backend API

```bash
dotnet run --project backend/ServiceRequestTracker.Api --launch-profile http
```

- **API Base URL**: `http://localhost:5050/api`
- **Swagger UI**: `http://localhost:5050/swagger`

### 2. Start the Frontend

```bash
cd frontend
cp .env.example .env   # Optional; defaults to http://localhost:5050/api
npm install
npm run dev
```

- **Frontend URL**: `http://localhost:5173`

To build the frontend for production:

```bash
cd frontend
npm run build
```

## Status Transition Rules

```text
Open ──► InProgress ──► Resolved
```

| Current Status | Requested Status | Allowed | Behavior |
|---|---|---|---|
| `Open` | `InProgress` | Yes | Updates status and `UpdatedAt` (UTC) |
| `InProgress` | `Resolved` | Yes | Updates status and `UpdatedAt` (UTC) |
| `Open` | `Resolved` | No | `400 Bad Request` — cannot skip `InProgress` |
| `InProgress` | `Open` | No | `400 Bad Request` — backward transition rejected |
| `Resolved` | `Open` / `InProgress` | No | `400 Bad Request` — `Resolved` is final |
| Any | Same status | No | `400 Bad Request` — request is already in that status |

## API Endpoints

| Method | Endpoint | Description | Responses |
|---|---|---|---|
| `POST` | `/api/requests` | Create a new request (always `Open`) | `201 Created`, `400 Bad Request` |
| `GET` | `/api/requests` | List all requests (newest first) | `200 OK` |
| `GET` | `/api/requests?status={status}` | Filter by `Open`, `InProgress`, or `Resolved` | `200 OK`, `400 Bad Request` |
| `GET` | `/api/requests/{id}` | Get a single request by ID | `200 OK`, `404 Not Found` |
| `PATCH` | `/api/requests/{id}/status` | Transition status sequentially | `200 OK`, `400 Bad Request`, `404 Not Found` |

### Example `curl` Commands

Create a request:

```bash
curl -i -X POST http://localhost:5050/api/requests \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Laptop not working",
    "description": "The laptop is not turning on.",
    "priority": "High"
  }'
```

List all requests:

```bash
curl http://localhost:5050/api/requests
```

Filter by status:

```bash
curl "http://localhost:5050/api/requests?status=Open"
curl "http://localhost:5050/api/requests?status=InProgress"
curl "http://localhost:5050/api/requests?status=Resolved"
```

Get a single request:

```bash
curl http://localhost:5050/api/requests/1
```

Advance status:

```bash
curl -X PATCH http://localhost:5050/api/requests/1/status \
  -H "Content-Type: application/json" \
  -d '{"status": "InProgress"}'

curl -X PATCH http://localhost:5050/api/requests/1/status \
  -H "Content-Type: application/json" \
  -d '{"status": "Resolved"}'
```

Verify invalid transition returns `400 Bad Request`:

```bash
curl -i -X PATCH http://localhost:5050/api/requests/1/status \
  -H "Content-Type: application/json" \
  -d '{"status": "Open"}'
```

## Automated Tests

Run all xUnit integration tests (uses an isolated relational SQLite in-memory database; does not touch MySQL):

```bash
dotnet test backend/ServiceRequestTracker.sln
```

Tests cover:
- Empty list returns `[]`
- Valid creation (`201 Created`, `Location` header, trimmed text, UTC timestamps, string enums)
- Server ignores client-supplied `id`, `status`, and timestamps during creation
- Validation of missing, empty, whitespace-only, and over-length title/description
- Rejection of missing, invalid, integer, and numeric-string priority/status inputs
- Malformed JSON returns `400` without stack traces
- Valid transitions (`Open → InProgress`, `InProgress → Resolved`) and `UpdatedAt` updates
- Rejection of skipping (`Open → Resolved`), backward transitions, and same-status transitions
- `404 Not Found` for nonexistent IDs on `GET` and `PATCH`
- Status filtering and newest-first ordering
- Rejection of unsupported/numeric/empty `?status=` query parameters

## Known Limitations

- No authentication or role-based access control (out of scope for this assignment).
- No pagination or search box on the request list.
- No edit or delete actions for existing requests (only status progression is supported).
- Frontend summary card counts issue an extra unfiltered `GET /api/requests` call whenever a status-specific filter is active.

## Future Improvements

- Add pagination and keyword search on `GET /api/requests` plus a dedicated lightweight summary counts endpoint.
- Add authentication/authorization with employee and IT support agent roles.
- Add request comments/audit history to record who changed status and when.
- Add frontend component/integration tests (Vitest + React Testing Library).
