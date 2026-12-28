# Service Request Tracker

A full-stack internal service request tracking application with **ASP.NET Core Identity**, **JWT Bearer authentication**, and **role-based authorization** (`Admin` and `Employee`). Employees can submit and track their own requests, while Admins review all requests across employees and advance them through a strict sequential workflow persisted in **MySQL**.

## Features

### Authentication & Authorization
- **Two roles only**: `Employee` and `Admin`.
- **ASP.NET Core Identity** integrated with the existing EF Core 8 + MySQL database (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, etc.).
- **JWT Bearer authentication** with user ID (`sub` / `NameIdentifier`), `email`, `name`, and `role` claims.
- **Public registration** (`POST /api/auth/register`) always assigns the `Employee` role, ignoring any client-supplied `role` value.
- **Configurable Admin seeding** via environment variables or `dotnet user-secrets` (no hardcoded passwords or JWT signing keys).
- **Ownership enforcement** on the backend via `CreatedByUserId` foreign key populated from the authenticated user's JWT claim.
- **Session expiry & unauthorized handling** with clean `401` / `403` RFC 7807 `ProblemDetails` responses and automatic frontend redirect to `/login`.

### Core Service Request Features
- **Unique Human-Readable Ticket Numbers (`SR-YYYY-NNNN`)** generated atomically on the backend using a transactional per-year `ticket_sequences` counter.
- **Database-driven Request Categories** (`Hardware`, `Software`, `Network`, `Access and Permissions`, `Email and Communication`, `Other`) seeded idempotently on migration/startup.
- Create service requests with title, description, priority (`Low`, `Medium`, `High`), and required active category (`categoryId`).
- Server-controlled defaults (`Id`, `TicketNumber`, `Status = Open`, `CreatedByUserId`, UTC `CreatedAt`/`UpdatedAt`).
- Newest-first ordering (`CreatedAt DESC, Id DESC`).
- Server-side status filtering (`All`, `Open`, `InProgress`, `Resolved`), category filtering (`?categoryId={id}`), and unified case-insensitive partial/exact search (`?search=...` across role-permitted fields).
- Strict sequential status workflow enforced on the backend: `Open → InProgress → Resolved` (ticket numbers remain immutable).
- Role-scoped dashboard summary cards (`Total Requests`, `Open`, `In Progress`, `Resolved`).
- Strict string enum validation rejecting integer tokens (`2`), numeric strings (`"2"`), and undefined names.
- Separate **Employee** (`/employee`), **Admin** (`/admin`, `/admin/categories`), and **Request Details** (`/requests/:id`, with copy-to-clipboard ticket number) pages built with reusable components.

## Role Permissions

| Capability | Unauthenticated | Employee | Admin |
|---|---|---|---|
| Register (`POST /api/auth/register`) | Allowed (always `Employee`) | Allowed (always `Employee`) | Allowed (always `Employee`) |
| Login (`POST /api/auth/login`) | Allowed | Allowed | Allowed |
| View current user (`GET /api/auth/me`) | `401` | Allowed | Allowed |
| View active categories (`GET /api/categories`) | `401` | Allowed | Allowed |
| View all categories (`GET /api/categories/admin`) | `401` | `403` | Allowed |
| Get category by ID (`GET /api/categories/{id}`) | `401` | `403` | Allowed |
| Create / edit / toggle categories | `401` | `403` | Allowed |
| Create request (`POST /api/requests`) | `401` | Allowed (active category required; owner set server-side) | `403` |
| List/filter requests (`GET /api/requests`) | `401` | Own requests only (status & category filters) | All requests (with employee & category info) |
| View request by ID (`GET /api/requests/{id}`) | `401` | Own requests only (`403` otherwise) | Any request |
| Update status (`PATCH /api/requests/{id}/status`) | `401` | `403` | Allowed (`Open → InProgress → Resolved`) |

### Category Activation & Deactivation Rules
- Category names are trimmed, required, and unique (case-insensitive; duplicates return `409 Conflict`).
- Categories are never permanently deleted.
- New service requests must reference an existing **active** category (`400 Bad Request` otherwise).
- Deactivated categories disappear from `GET /api/categories` and the new-request dropdown.
- Existing requests linked to an inactive category retain their `categoryId` and `categoryName`, remain accessible and filterable, and continue through the normal status workflow.
- Existing pre-category rows in `service_requests` are safely backfilled to **`Other`** during migration.

> **Legacy rows**: Any pre-authentication rows in `service_requests` have `CreatedByUserId = NULL` so existing data is preserved without destructive migrations. Those legacy rows are visible only to `Admin` users (labeled *Legacy record*) and never exposed to `Employee` accounts.

## Technology Stack

### Frontend
- React 18 with Vite 5
- React Router v6 (protected role-based routes)
- JavaScript (ES Modules)
- Redux Toolkit (`authSlice` + `requestsSlice`)
- Axios (shared client with JWT Bearer interceptor & `401` expiry handler)
- Tailwind CSS v3
- Lucide React

### Backend
- ASP.NET Core 8 Web API (C#)
- ASP.NET Core Identity + JWT Bearer Authentication
- Entity Framework Core 8 (`8.0.31`)
- `Pomelo.EntityFrameworkCore.MySql` (`8.0.3`)
- MySQL 8.0
- Swagger / OpenAPI with Bearer JWT security scheme (`Swashbuckle.AspNetCore` `6.6.2`)
- xUnit + `Microsoft.AspNetCore.Mvc.Testing` + `Microsoft.EntityFrameworkCore.Sqlite`

## Authentication Architecture

```text
React + React Router + Redux Toolkit (localhost:5173)
        │  Axios interceptor attaches Authorization: Bearer <JWT>
        ▼
ASP.NET Core 8 Web API (localhost:5050)
  ├── /api/auth (register, login, me)
  │     └── UserManager<ApplicationUser> + JwtTokenService (HMAC-SHA256)
  └── /api/requests ([Authorize])
        ├── Role & ownership checks (Admin vs Employee)
        └── ServiceRequestService (strict Open → InProgress → Resolved rules)
        ▼
ApplicationDbContext : IdentityDbContext<ApplicationUser>
        ▼
MySQL 8.0 (service_request_tracker)
```

### Key Technical Decisions
- **Separate Primary Key (`Id`) vs. Business Identifier (`TicketNumber`)**: `ServiceRequest.Id` remains an immutable auto-increment integer primary key for fast foreign-key joins, stable routing (`/api/requests/{id}`), and internal indexing, while `TicketNumber` (`SR-YYYY-NNNN`) serves as the immutable, human-readable business reference with a unique index. Keeping them separate prevents year rollovers, formatting changes, or sequence gaps from breaking relational integrity or URLs.
- **Database-Backed Atomic Sequence Allocation (`TicketSequence`)**: Instead of `COUNT(*) + 1`, `MAX(Id) + 1`, or in-memory counters, `TicketNumberService` uses a dedicated `ticket_sequences` table (`Year` PK, `LastNumber`) inside the same database transaction as `ServiceRequest` creation (`INSERT ... ON DUPLICATE KEY UPDATE LastNumber = LAST_INSERT_ID(LastNumber + 1); SELECT LAST_INSERT_ID();` on MySQL, with `TimeProvider` UTC year resolution and bounded deadlock retries). Sequence allocation and request creation succeed or roll back together.
- **Lightweight Controller–Service Architecture with Direct EF Core**: Clean separation of HTTP handling, business logic, and data access without generic repository/CQRS overhead.
- **Strict String Enum Converter (`StrictStringEnumConverterFactory`)**: Rejects both unquoted integers and quoted numeric strings (which `System.Text.Json`'s built-in `JsonStringEnumConverter` otherwise accepts).
- **Nullable `CreatedByUserId` Foreign Key for Non-Destructive Migration**: Keeps existing pre-auth rows intact while always populating `CreatedByUserId` from the JWT claim on every newly created request.
- **No Hardcoded Secrets**: `Jwt:SigningKey`, `SeedAdmin:Email`, and `SeedAdmin:Password` are loaded exclusively from environment variables or `dotnet user-secrets`.

## Search Functionality & Permissions

The unified search bar (`SearchBar` + `GET /api/requests?search=...`) supports case-insensitive exact and partial matching, trims whitespace, ignores blank searches, rejects queries over 150 characters (`400 Bad Request`), and combines with `status` and `categoryId` filters using `AND` semantics.

| Role | Scope | Searchable Fields (`OR`) |
|---|---|---|
| **Employee** | Own requests only | `TicketNumber`, `Title`, `Description` |
| **Admin** | All requests | `TicketNumber`, `Title`, `Description`, `CreatedByUser.FullName`, `CreatedByUser.Email` |

### Database Search & Debounce Decisions
- **SQL-Side Execution (`EF.Functions.Like`)**: Search predicates are composed on `IQueryable<ServiceRequest>` (`AsNoTracking()`) using `EF.Functions.Like(..., pattern, "!")` before sorting, projection, and `ToListAsync()`. Wildcard characters (`%`, `_`, `!`) are escaped so user input cannot act as SQL wildcards.
- **No N+1 Queries**: `CreatedByUser` and `Category` are projected in a single SQL `LEFT JOIN` / `INNER JOIN` query.
- **Index & Performance Note**: Existing B-tree indexes (`TicketNumber`, `CreatedByUserId`, `Status`, `CategoryId`, `CreatedAt`, `NormalizedEmail`) cover ownership, filtering, sorting, and unique lookups. Because leading-wildcard substring searches (`%term%`) cannot use standard MySQL B-tree indexes, no extra B-tree indexes were added on `Title` or `FullName`; at higher scale, MySQL `FULLTEXT` indexes or dedicated search indexing can be introduced if needed.
- **Frontend Debounce & Stale Request Cancellation**: `useRequestSearch` debounces typing by **400 ms**, triggers immediate search on **Enter**, cancels in-flight Axios requests via `AbortController` (`thunkAPI.signal`), and discards out-of-order responses using `activeFetchRequestId` in `requestsSlice`.

## Ticket Number Generation & Concurrency

- **Format**: `SR-YYYY-NNNN` (e.g., `SR-2026-0001`, `SR-2027-0001`, `SR-2026-10000` without truncation above 9,999).
- **Annual Sequence Reset**: Sequences start at `0001` for each UTC calendar year (`Year` primary key in `ticket_sequences`).
- **Immutability & Non-Reuse**: Ticket numbers are generated exclusively by the server on creation, never accepted from client input, never modified on updates, and never reused.
- **Concurrency Safety**: Sequence increment and `ServiceRequest` insertion execute inside one transaction using MySQL's atomic `INSERT ... ON DUPLICATE KEY UPDATE` + connection-scoped `LAST_INSERT_ID()`. Transient InnoDB deadlocks/lock waits (e.g., concurrent initialization of a new year's sequence) are handled with a bounded retry loop (up to 5 attempts).

## Project Folder Structure

```text
service-request-tracker/
├── backend/
│   ├── ServiceRequestTracker.Api/
│   │   ├── Constants/Roles.cs
│   │   ├── Controllers/
│   │   │   ├── AuthController.cs
│   │   │   ├── CategoriesController.cs
│   │   │   └── ServiceRequestsController.cs
│   │   ├── Data/
│   │   │   ├── ApplicationDbContext.cs
│   │   │   └── DatabaseSeeder.cs
│   │   ├── DTOs/
│   │   │   ├── AuthDtos.cs
│   │   │   ├── CategoryDtos.cs
│   │   │   ├── CreateServiceRequestDto.cs
│   │   │   ├── ServiceRequestQueryDto.cs
│   │   │   ├── ServiceRequestResponseDto.cs
│   │   │   └── UpdateRequestStatusDto.cs
│   │   ├── Enums/
│   │   │   ├── RequestPriority.cs
│   │   │   └── RequestStatus.cs
│   │   ├── Json/StrictStringEnumConverterFactory.cs
│   │   ├── Migrations/
│   │   │   ├── 20261222054351_InitialCreate.cs
│   │   │   ├── 20261222073322_AddIdentityAndRequestOwnership.cs
│   │   │   ├── 20261223055048_AddRequestCategories.cs
│   │   │   └── 20261223060440_AddTicketNumbersAndSequences.cs
│   │   ├── Models/
│   │   │   ├── ApplicationUser.cs
│   │   │   ├── RequestCategory.cs
│   │   │   ├── ServiceRequest.cs
│   │   │   └── TicketSequence.cs
│   │   ├── Options/
│   │   │   ├── JwtOptions.cs
│   │   │   └── SeedAdminOptions.cs
│   │   ├── Services/
│   │   │   ├── CategoryService.cs
│   │   │   ├── ICategoryService.cs
│   │   │   ├── IJwtTokenService.cs
│   │   │   ├── IServiceRequestService.cs
│   │   │   ├── ITicketNumberService.cs
│   │   │   ├── JwtTokenService.cs
│   │   │   ├── ServiceRequestService.cs
│   │   │   └── TicketNumberService.cs
│   │   ├── appsettings.json
│   │   └── Program.cs
│   ├── ServiceRequestTracker.Tests/
│   │   ├── AuthAndAuthorizationTests.cs
│   │   ├── CategoryManagementTests.cs
│   │   ├── CustomWebApplicationFactory.cs
│   │   ├── MySqlSearchTests.cs
│   │   ├── MySqlTicketNumberTests.cs
│   │   ├── SearchTests.cs
│   │   ├── ServiceRequestsApiTests.cs
│   │   └── TicketNumberTests.cs
│   └── ServiceRequestTracker.sln
├── frontend/
│   ├── src/
│   │   ├── app/store.js
│   │   ├── components/
│   │   │   ├── CategoryFormModal.jsx
│   │   │   ├── ConfirmDialog.jsx
│   │   │   ├── ErrorMessage.jsx
│   │   │   ├── Header.jsx
│   │   │   ├── PriorityBadge.jsx
│   │   │   ├── ProtectedRoute.jsx
│   │   │   ├── RequestFilters.jsx
│   │   │   ├── RequestForm.jsx
│   │   │   ├── RequestTable.jsx
│   │   │   ├── SearchBar.jsx
│   │   │   ├── StatusBadge.jsx
│   │   │   └── SummaryCards.jsx
│   │   ├── features/
│   │   │   ├── auth/authSlice.js
│   │   │   ├── categories/categoriesSlice.js
│   │   │   └── requests/requestsSlice.js
│   │   ├── hooks/
│   │   │   └── useRequestSearch.js
│   │   ├── pages/
│   │   │   ├── AdminCategoriesPage.jsx
│   │   │   ├── AdminDashboard.jsx
│   │   │   ├── EmployeeDashboard.jsx
│   │   │   ├── LoginPage.jsx
│   │   │   ├── RegisterPage.jsx
│   │   │   ├── RequestDetailsPage.jsx
│   │   │   └── UnauthorizedPage.jsx
│   │   ├── services/
│   │   │   ├── apiClient.js
│   │   │   ├── authApi.js
│   │   │   ├── categoryApi.js
│   │   │   └── requestApi.js
│   │   ├── App.jsx
│   │   └── main.jsx
│   ├── .env.example
│   ├── package.json
│   └── package-lock.json
├── .gitignore
└── README.md
```

## Prerequisites

- **.NET 8 SDK**
- **Node.js 18+ (20 LTS recommended)** and **npm**
- **MySQL 8.0** running locally on port `3306`
- **EF Core CLI** (`dotnet tool install --global dotnet-ef` if not installed)

## Database & Secrets Configuration

### 1. Create the MySQL database

```sql
CREATE DATABASE IF NOT EXISTS service_request_tracker
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;
```

### 2. Configure Secrets (Required)

`appsettings.json` contains no real credentials or signing keys. Configure them with **.NET user secrets** (recommended for local dev) or environment variables:

```bash
# Database connection string
dotnet user-secrets set "ConnectionStrings:DefaultConnection" \
  "Server=localhost;Port=3306;Database=service_request_tracker;User=YOUR_DB_USER;Password=YOUR_DB_PASSWORD;" \
  --project backend/ServiceRequestTracker.Api

# JWT signing key (must be at least 32 characters)
dotnet user-secrets set "Jwt:SigningKey" \
  "$(openssl rand -base64 48)" \
  --project backend/ServiceRequestTracker.Api

# Initial Admin account (seeded automatically on startup if absent)
dotnet user-secrets set "SeedAdmin:FullName" "System Administrator" --project backend/ServiceRequestTracker.Api
dotnet user-secrets set "SeedAdmin:Email" "admin@example.com" --project backend/ServiceRequestTracker.Api
dotnet user-secrets set "SeedAdmin:Password" "YOUR_STRONG_ADMIN_PASSWORD" --project backend/ServiceRequestTracker.Api
```

Equivalent environment variables:
- `ConnectionStrings__DefaultConnection`
- `Jwt__SigningKey`
- `SeedAdmin__FullName`
- `SeedAdmin__Email`
- `SeedAdmin__Password`

## EF Core Migrations

Apply all migrations to MySQL (safe and non-destructive):

```bash
dotnet ef database update \
  --project backend/ServiceRequestTracker.Api \
  --startup-project backend/ServiceRequestTracker.Api
```

Included migrations:
1. `20261222054351_InitialCreate` — creates `service_requests` table and indexes.
2. `20261222073322_AddIdentityAndRequestOwnership` — creates ASP.NET Core Identity tables and adds nullable `CreatedByUserId` FK + index on `service_requests`.
3. `20261223055048_AddRequestCategories` — creates `request_categories` (unique `Name`, `IsActive` index), seeds the 6 default categories, adds `CategoryId` as nullable first, backfills existing rows to `Other`, then enforces `NOT NULL` + `Restrict` FK constraint.
4. `20261223060440_AddTicketNumbersAndSequences` — creates `ticket_sequences` (`Year` PK, `LastNumber`), adds `TicketNumber` (`varchar(30)`) as nullable first, backfills existing rows chronologically (`CreatedAt ASC, Id ASC`) per UTC year (preserving any valid existing ticket numbers), seeds `ticket_sequences` with each year's max sequence, then enforces `NOT NULL` + unique index `IX_service_requests_TicketNumber`.

> **Maintenance note**: Run `dotnet ef database update` during a brief maintenance window (stopping active API writers) so legacy ticket backfill and sequence initialization complete before new requests are inserted.

## Running the Application

### 1. Start the Backend API

```bash
dotnet run --project backend/ServiceRequestTracker.Api --launch-profile http
```

- **API Base URL**: `http://localhost:5050/api`
- **Swagger UI**: `http://localhost:5050/swagger` *(click **Authorize** and paste your JWT token to test protected endpoints)*

### 2. Start the Frontend

```bash
cd frontend
cp .env.example .env   # Optional; defaults to http://localhost:5050/api
npm install
npm run dev
```

- **Frontend URL**: `http://localhost:5173`
- Routes: `/login`, `/register`, `/employee`, `/admin`, `/admin/categories`, `/requests/:id`, `/unauthorized`

To build the frontend for production:

```bash
cd frontend
npm run build
```

## API Endpoints & `curl` Examples

### Auth Endpoints

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/auth/register` | Public | Register a new **Employee** account (`201`, `400`, `409`) |
| `POST` | `/api/auth/login` | Public | Authenticate as Employee or Admin (`200`, `401`) |
| `GET` | `/api/auth/me` | Bearer JWT | Return current user ID, name, email, and role (`200`, `401`) |

Register an employee (any `role` field sent is ignored):

```bash
curl -X POST http://localhost:5050/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "fullName": "Priya Sharma",
    "email": "priya@example.com",
    "password": "Password123"
  }'
```

Login (Employee or seeded Admin):

```bash
curl -X POST http://localhost:5050/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{
    "email": "priya@example.com",
    "password": "Password123"
  }'
```

Get current user:

```bash
curl http://localhost:5050/api/auth/me \
  -H "Authorization: Bearer YOUR_JWT_TOKEN"
```

### Category Endpoints

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `GET` | `/api/categories` | Authenticated | Active categories only (`200`, `401`) |
| `GET` | `/api/categories/admin` | `Admin` | All categories, active and inactive (`200`, `401`, `403`) |
| `GET` | `/api/categories/{id}` | `Admin` | Single category (`200`, `401`, `403`, `404`) |
| `POST` | `/api/categories` | `Admin` | Create category (`201`, `400`, `401`, `403`, `409`) |
| `PUT` | `/api/categories/{id}` | `Admin` | Update name/description (`200`, `400`, `401`, `403`, `404`, `409`) |
| `PATCH` | `/api/categories/{id}/status` | `Admin` | Activate or deactivate (`200`, `400`, `401`, `403`, `404`) |

Create a category (Admin):

```bash
curl -X POST http://localhost:5050/api/categories \
  -H "Authorization: Bearer ADMIN_JWT" \
  -H "Content-Type: application/json" \
  -d '{
    "name": "Facilities",
    "description": "Office air conditioning, lighting, and desk issues."
  }'
```

Deactivate a category (Admin):

```bash
curl -X PATCH http://localhost:5050/api/categories/7/status \
  -H "Authorization: Bearer ADMIN_JWT" \
  -H "Content-Type: application/json" \
  -d '{"isActive": false}'
```

### Service Request Endpoints

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/requests` | `Employee` | Create request with required active `categoryId` (`201`, `400`, `401`, `403`) |
| `GET` | `/api/requests` | `Employee` / `Admin` | List own requests (Employee) or all requests (Admin) |
| `GET` | `/api/requests?categoryId={id}&status={status}` | `Employee` / `Admin` | Filter by category and/or status (`Open`, `InProgress`, `Resolved`) |
| `GET` | `/api/requests/{id}` | `Employee` (owner) / `Admin` | Get single request (`200`, `401`, `403`, `404`) |
| `PATCH` | `/api/requests/{id}/status` | `Admin` | Advance status `Open → InProgress → Resolved` (`200`, `400`, `401`, `403`, `404`) |

Create a request (as Employee):

```bash
curl -X POST http://localhost:5050/api/requests \
  -H "Authorization: Bearer EMPLOYEE_JWT" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Laptop display not working",
    "description": "The laptop screen remains blank after startup.",
    "priority": "High",
    "categoryId": 1
  }'
```

Search by ticket number, request title, description, or (Admin only) employee name/email, and combine with filters:

```bash
curl "http://localhost:5050/api/requests?search=laptop" \
  -H "Authorization: Bearer EMPLOYEE_JWT"

curl "http://localhost:5050/api/requests?search=SR-2026-0001" \
  -H "Authorization: Bearer EMPLOYEE_JWT"

curl "http://localhost:5050/api/requests?search=Kumar" \
  -H "Authorization: Bearer ADMIN_JWT"

curl "http://localhost:5050/api/requests?search=laptop&categoryId=1&status=Open" \
  -H "Authorization: Bearer ADMIN_JWT"
```

Update request status (as Admin):

```bash
curl -X PATCH http://localhost:5050/api/requests/1/status \
  -H "Authorization: Bearer ADMIN_JWT" \
  -H "Content-Type: application/json" \
  -d '{"status": "InProgress"}'
```

## Status Transition Rules

```text
Open ──► InProgress ──► Resolved
```

- `Open → InProgress`: Allowed (Admin only)
- `InProgress → Resolved`: Allowed (Admin only)
- `Open → Resolved`: Rejected (`400 Bad Request`)
- `InProgress → Open`: Rejected (`400 Bad Request`)
- `Resolved → *`: Rejected (`400 Bad Request`)
- Same-status update: Rejected (`400 Bad Request`)

## Automated Tests

Run the full xUnit integration test suite (isolated relational SQLite in-memory database; does not touch MySQL):

```bash
dotnet test backend/ServiceRequestTracker.sln
```

**86 backend integration tests** (SQLite in-memory + real MySQL `service_request_tracker_test`) and **4 frontend Vitest tests** (`cd frontend && npm test`) cover:
- Unified search across exact/partial ticket numbers, request titles, descriptions, and Admin-only employee name/email; Employee isolation from other users' requests and from Employee-role name/email matching; wildcard escaping (`%`, `_`, `\`), empty/whitespace handling, >150 character rejection (`400`), combined `?search=&status=&categoryId=`, and MySQL 8.0 CI collation verification.
- Frontend 400ms debounce, Enter immediate submit, clear search preserving filters, and stale response cancellation (`AbortController`).
- Automatic `SR-YYYY-NNNN` ticket generation, sequential numbering, >9999 formatting (`SR-2026-10000`), UTC calendar-year sequence resets via injectable `TimeProvider`, immutability across updates.
- Real MySQL concurrency (20 simultaneous `POST /api/requests` calls), restart persistence, and chronological migration backfill (`AddTicketNumbersAndSequences`).
- Default category seeding & idempotency, active vs. admin listings, CRUD, case-insensitive duplicate rejection (`409`), empty name rejection (`400`), deactivation/reactivation, and RBAC (`401`/`403`).
- Request creation requiring a valid active category, blocking inactive categories for new requests, preserving historical category names on existing requests, and combined `?categoryId=&status=` filtering.
- Employee registration, duplicate email rejection (`409`), and login (`200` / `401`).
- Public registration ignoring client-supplied `role: "Admin"` and always assigning `Employee`.
- `GET /api/auth/me` claims & profile verification for both roles.
- Unauthenticated (`401`) and expired JWT token (`401`) handling.
- Ownership isolation (`Employee` cannot list or view another employee's request → `403`).
- Role enforcement (`Employee` cannot update status → `403`; `Admin` cannot create employee requests → `403`).
- Admin access to all requests (with creator info) and sequential status transitions.
- All original core validation, enum strictness, filtering, ordering, and `404` tests.

## Known Limitations

- No token refresh endpoint (users sign in again after the JWT expires; default lifetime is 60 minutes).
- No password recovery, email verification, request assignment, or additional roles (kept intentionally out of scope).
- No pagination on the request table; substring search (`%term%`) performs a table/index scan in MySQL rather than B-tree prefix lookup.
- Summary card counts trigger an extra unfiltered `GET /api/requests` request when a status, category, or search filter is active.
- Interactive browser UI click-through verification was not automated in this session because the browser MCP server was unavailable; frontend unit/integration tests (Vitest), API/role workflows, and production builds were verified directly.

## Future Improvements

- Add JWT refresh tokens or HttpOnly cookie storage for hardened session handling.
- Add pagination, MySQL `FULLTEXT` indexing for large request volumes, and a dedicated summary counts endpoint.
- Add request comments and status change audit history (recording which Admin updated each request).
