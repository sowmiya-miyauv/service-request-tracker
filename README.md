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
- Create service requests with title, description, and priority (`Low`, `Medium`, `High`).
- Server-controlled defaults (`Id`, `Status = Open`, `CreatedByUserId`, UTC `CreatedAt`/`UpdatedAt`).
- Newest-first ordering (`CreatedAt DESC, Id DESC`).
- Server-side status filtering (`All`, `Open`, `InProgress`, `Resolved`) with strict query validation.
- Strict sequential status workflow enforced on the backend: `Open → InProgress → Resolved`.
- Role-scoped dashboard summary cards (`Total Requests`, `Open`, `In Progress`, `Resolved`).
- Strict string enum validation rejecting integer tokens (`2`), numeric strings (`"2"`), and undefined names.
- Separate **Employee** (`/employee`) and **Admin** (`/admin`) dashboards built with reusable components.

## Role Permissions

| Capability | Unauthenticated | Employee | Admin |
|---|---|---|---|
| Register (`POST /api/auth/register`) | Allowed (always `Employee`) | Allowed (always `Employee`) | Allowed (always `Employee`) |
| Login (`POST /api/auth/login`) | Allowed | Allowed | Allowed |
| View current user (`GET /api/auth/me`) | `401` | Allowed | Allowed |
| Create request (`POST /api/requests`) | `401` | Allowed (owner set server-side) | `403` |
| List/filter requests (`GET /api/requests`) | `401` | Own requests only | All requests (with employee info) |
| View request by ID (`GET /api/requests/{id}`) | `401` | Own requests only (`403` otherwise) | Any request |
| Update status (`PATCH /api/requests/{id}/status`) | `401` | `403` | Allowed (`Open → InProgress → Resolved`) |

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
- **Lightweight Controller–Service Architecture with Direct EF Core**: Clean separation of HTTP handling, business logic, and data access without generic repository/CQRS overhead.
- **Strict String Enum Converter (`StrictStringEnumConverterFactory`)**: Rejects both unquoted integers and quoted numeric strings (which `System.Text.Json`'s built-in `JsonStringEnumConverter` otherwise accepts).
- **Nullable `CreatedByUserId` Foreign Key for Non-Destructive Migration**: Keeps existing pre-auth rows intact while always populating `CreatedByUserId` from the JWT claim on every newly created request.
- **No Hardcoded Secrets**: `Jwt:SigningKey`, `SeedAdmin:Email`, and `SeedAdmin:Password` are loaded exclusively from environment variables or `dotnet user-secrets`.

## Project Folder Structure

```text
service-request-tracker/
├── backend/
│   ├── ServiceRequestTracker.Api/
│   │   ├── Constants/Roles.cs
│   │   ├── Controllers/
│   │   │   ├── AuthController.cs
│   │   │   └── ServiceRequestsController.cs
│   │   ├── Data/
│   │   │   ├── ApplicationDbContext.cs
│   │   │   └── DatabaseSeeder.cs
│   │   ├── DTOs/
│   │   │   ├── AuthDtos.cs
│   │   │   ├── CreateServiceRequestDto.cs
│   │   │   ├── ServiceRequestResponseDto.cs
│   │   │   └── UpdateRequestStatusDto.cs
│   │   ├── Enums/
│   │   │   ├── RequestPriority.cs
│   │   │   └── RequestStatus.cs
│   │   ├── Json/StrictStringEnumConverterFactory.cs
│   │   ├── Migrations/
│   │   │   ├── 20261222054351_InitialCreate.cs
│   │   │   └── 20261222073322_AddIdentityAndRequestOwnership.cs
│   │   ├── Models/
│   │   │   ├── ApplicationUser.cs
│   │   │   └── ServiceRequest.cs
│   │   ├── Options/
│   │   │   ├── JwtOptions.cs
│   │   │   └── SeedAdminOptions.cs
│   │   ├── Services/
│   │   │   ├── IJwtTokenService.cs
│   │   │   ├── JwtTokenService.cs
│   │   │   ├── IServiceRequestService.cs
│   │   │   └── ServiceRequestService.cs
│   │   ├── appsettings.json
│   │   └── Program.cs
│   ├── ServiceRequestTracker.Tests/
│   │   ├── AuthAndAuthorizationTests.cs
│   │   ├── CustomWebApplicationFactory.cs
│   │   └── ServiceRequestsApiTests.cs
│   └── ServiceRequestTracker.sln
├── frontend/
│   ├── src/
│   │   ├── app/store.js
│   │   ├── components/
│   │   │   ├── ErrorMessage.jsx
│   │   │   ├── Header.jsx
│   │   │   ├── PriorityBadge.jsx
│   │   │   ├── ProtectedRoute.jsx
│   │   │   ├── RequestFilters.jsx
│   │   │   ├── RequestForm.jsx
│   │   │   ├── RequestTable.jsx
│   │   │   ├── StatusBadge.jsx
│   │   │   └── SummaryCards.jsx
│   │   ├── features/
│   │   │   ├── auth/authSlice.js
│   │   │   └── requests/requestsSlice.js
│   │   ├── pages/
│   │   │   ├── AdminDashboard.jsx
│   │   │   ├── EmployeeDashboard.jsx
│   │   │   ├── LoginPage.jsx
│   │   │   ├── RegisterPage.jsx
│   │   │   └── UnauthorizedPage.jsx
│   │   ├── services/
│   │   │   ├── apiClient.js
│   │   │   ├── authApi.js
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
- Routes: `/login`, `/register`, `/employee`, `/admin`, `/unauthorized`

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

### Service Request Endpoints

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/requests` | `Employee` | Create request (`201`, `400`, `401`, `403`) |
| `GET` | `/api/requests` | `Employee` / `Admin` | List own requests (Employee) or all requests (Admin) |
| `GET` | `/api/requests?status={status}` | `Employee` / `Admin` | Filter by `Open`, `InProgress`, or `Resolved` |
| `GET` | `/api/requests/{id}` | `Employee` (owner) / `Admin` | Get single request (`200`, `401`, `403`, `404`) |
| `PATCH` | `/api/requests/{id}/status` | `Admin` | Advance status `Open → InProgress → Resolved` (`200`, `400`, `401`, `403`, `404`) |

Create a request (as Employee):

```bash
curl -X POST http://localhost:5050/api/requests \
  -H "Authorization: Bearer EMPLOYEE_JWT" \
  -H "Content-Type: application/json" \
  -d '{
    "title": "Laptop not working",
    "description": "The laptop is not turning on.",
    "priority": "High"
  }'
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

**45 integration tests** cover:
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
- No pagination or search box on the request table.
- Summary card counts trigger an extra unfiltered `GET /api/requests` request when a status-specific filter is active.
- Interactive browser UI click-through verification was not automated in this session because the browser MCP server was unavailable; all API/role workflows and production builds were verified directly.

## Future Improvements

- Add JWT refresh tokens or HttpOnly cookie storage for hardened session handling.
- Add pagination, search, and a dedicated summary counts endpoint.
- Add request comments and status change audit history (recording which Admin updated each request).
- Add frontend unit/integration tests (Vitest + React Testing Library).
