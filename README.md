# Orders Portal

A laboratory sample-accessioning and order management portal. Staff can create, verify, accession, cancel and archive lab orders, attach documents and issues, and hospital systems can submit orders electronically.

**Stack:** React (JavaScript, Vite) · .NET 10 Web API · PostgreSQL (EF Core) · Auth0 (OAuth 2.0 / OIDC)

---

## Table of contents

1. [Features](#features)
2. [Architecture](#architecture)
3. [Project structure](#project-structure)
4. [Prerequisites](#prerequisites)
5. [Getting started](#getting-started)
6. [Configuration](#configuration)
7. [Auth0 setup](#auth0-setup)
8. [Roles and permissions](#roles-and-permissions)
9. [Order workflow](#order-workflow)
10. [API reference](#api-reference)
11. [Data model](#data-model)
12. [Testing](#testing)
13. [Git workflow](#git-workflow)
14. [Known limitations](#known-limitations)
15. [Roadmap](#roadmap)

---

## Features

**Orders**
- Server-side paginated list with search (name, accession number, medical ref number)
- Pages: Manual, Digital, Verified, Accessioned, Archived, Cancelled
- Customize View (show/hide grid columns)
- Create and edit orders (tabs: Patient, Provider, Payment, Test, Documents)
- Order details page with full status history (audit trail)
- Flag orders, add notes (with author and timestamp)

**Workflow actions** (with status rules enforced in the backend)
- Verify, Accession (unique accession number), Cancel (reason required), Archive

**Issues and documents**
- Record issues (type/sub type/comments) on create or later; resolve them from the details page
- Upload, download and delete documents (PDF, PNG, JPG, max 10 MB)

**Digital orders**
- `POST /api/digital-orders` for hospital systems, with DTO validation and duplicate protection (`SourceSystem` + `ExternalOrderId`)

**Security**
- Auth0 login (Authorization Code + PKCE), JWT validation in the API
- Role-based authorization (Admin, Technician, Viewer, Integration)
- Optimistic concurrency (`Version`) on edits, soft delete, audit fields

---

## Architecture

```
Browser (React)  --Bearer token-->  .NET API  --EF Core-->  PostgreSQL
       ^                               |
       |                               +-- validates JWT (Auth0 public keys)
   Auth0 (login, roles in token)
```

- **Controllers** handle HTTP and authorization. **Services** hold business logic. **DbContext** maps entities to tables.
- Status rules are enforced by the update query itself (`WHERE status IN (...)`), so concurrent clicks cannot both succeed.
- Frontend uses React Query for fetching, caching and refetching after mutations.

---

## Project structure

```
Orders Portal/
├── Backend/
│   ├── Orders.Api/
│   │   ├── Controllers/      OrdersController, DocumentsController, DigitalOrdersController
│   │   ├── Services/         OrderService, DocumentService, DigitalOrderMapper
│   │   ├── Models/           Entities, enums, DigitalOrderRequest (DTO)
│   │   ├── Data/             OrdersDbContext
│   │   ├── Migrations/       EF Core migrations
│   │   └── Program.cs        DI, auth, CORS, policies
│   └── Orders.Api.Tests/     xUnit tests
└── Frontend/
    └── src/
        ├── api/              useApi (axios + token), useRoles
        ├── components/       Sidebar, Header
        ├── constants/        issueTypes
        └── pages/            OrdersPage, CreateOrderPage (create + edit), OrderDetailsPage
```

---

## Prerequisites

- .NET SDK 10
- Node.js 20+
- Docker Desktop (for PostgreSQL)
- An Auth0 account (free tier)
- Optional: pgAdmin, `dotnet-ef` (`dotnet tool install --global dotnet-ef --version 10.0.*`)

---

## Getting started

### 1. Start PostgreSQL

```bash
docker run -d --name orders-pg -p 5432:5432 \
  -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=OrdersDb \
  -v orders-pg-data:/var/lib/postgresql/data postgres:16
```

Later: `docker stop orders-pg` / `docker start orders-pg` (data persists in the volume).

### 2. Configure and run the backend

```bash
cd Backend/Orders.Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=OrdersDb;Username=postgres;Password=postgres"
dotnet user-secrets set "Auth0:Domain" "YOUR-TENANT.us.auth0.com"
dotnet user-secrets set "Auth0:Audience" "https://orders-api"

dotnet ef database update      # creates the tables
dotnet run                     # http://localhost:5081
```

### 3. Configure and run the frontend

```bash
cd Frontend
npm install
```

Create `Frontend/.env`:

```
VITE_AUTH0_DOMAIN=YOUR-TENANT.us.auth0.com
VITE_AUTH0_CLIENT_ID=<Client ID of the Orders Portal Web app>
VITE_AUTH0_AUDIENCE=https://orders-api
VITE_API_URL=http://localhost:5081
```

```bash
npm run dev                    # http://localhost:5173
```

### 4. Seed sample data (optional)

Create `seed.sql` with test orders, then:

```bash
docker cp seed.sql orders-pg:/seed.sql
docker exec orders-pg psql -U postgres -d OrdersDb -f /seed.sql
```

---

## Configuration

| Setting | Where | Notes |
|---|---|---|
| `ConnectionStrings:Postgres` | user-secrets / env var | Never commit |
| `Auth0:Domain`, `Auth0:Audience` | user-secrets / env var | Domain without `https://` |
| `Storage:Path`, `Storage:MaxFileMb` | `appsettings.json` | Default `uploads`, 10 MB |
| `VITE_*` | `Frontend/.env` | Git-ignored; keep a `.env.example` |

In production use environment variables with `__` as separator, e.g. `ConnectionStrings__Postgres`.

---

## Auth0 setup

1. Create a tenant.
2. **Application:** Single Page Web Application named `Orders Portal Web`. Set Allowed Callback URLs, Logout URLs and Web Origins to `http://localhost:5173`.
3. **API:** name `Orders API`, identifier `https://orders-api`, RS256.
4. **Authorize the app for the API:** Orders API, Application Access, set Orders Portal Web to authorized (otherwise you get "not authorized to access resource server").
5. **Roles:** create `Admin`, `Technician`, `Viewer`, `Integration` and assign them to users.
6. **Action (Login / Post Login)** to put roles in tokens, then add it to the post-login flow:

```js
exports.onExecutePostLogin = async (event, api) => {
  const ns = 'https://orders-api/roles';
  const roles = event.authorization?.roles ?? [];
  api.accessToken.setCustomClaim(ns, roles);
  api.idToken.setCustomClaim(ns, roles);
};
```

Log out and in again after changing roles.

---

## Roles and permissions

| Role | Can do |
|---|---|
| **Admin** | Everything: create/edit, verify, accession, cancel, archive, delete, ingest |
| **Technician** | Create, edit, verify, accession, flag, notes, issues, documents |
| **Viewer** | Read-only (view orders, details, download documents) |
| **Integration** | Submit digital orders only (system account) |

Policies: `CanEdit` (Admin, Technician), `AdminOnly` (Admin), `CanIngest` (Admin, Integration). The UI hides buttons by role, but the API policies are the real security (wrong role = 403, no token = 401).

---

## Order workflow

```
Pending --> Verified --> Accessioned --> Archived
   |            |
   +-----+------+--> Cancelled --> Archived
```

| Action | Allowed from | Role |
|---|---|---|
| Verify | Pending | Admin, Technician |
| Accession | Verified (needs unique accession number) | Admin, Technician |
| Cancel | Pending, Verified (reason required) | Admin |
| Archive | Accessioned, Cancelled | Admin |
| Edit | Pending, Verified | Admin, Technician |

Each change appends to the status history (who, when, reason).

---

## API reference

All endpoints require a Bearer token unless noted.

### Orders (`/api/orders`)

| Method | Path | Policy | Description |
|---|---|---|---|
| GET | `/api/orders?status&type&search&page&pageSize` | any user | Paged list (max 100 per page) |
| GET | `/api/orders/{id}` | any user | Full order |
| POST | `/api/orders` | CanEdit | Create (always starts Pending) |
| PUT | `/api/orders/{id}` | CanEdit | Edit allowed fields; send current `version` |
| DELETE | `/api/orders/{id}` | AdminOnly | Soft delete |
| POST | `/api/orders/{id}/verify` | CanEdit | Pending to Verified |
| POST | `/api/orders/{id}/accession` | CanEdit | Body `{ accessionNumber }` |
| POST | `/api/orders/{id}/cancel` | AdminOnly | Body `{ reason }` |
| POST | `/api/orders/{id}/archive` | AdminOnly | |
| POST | `/api/orders/{id}/flag` | CanEdit | Body `{ flagged, reason }` |
| POST | `/api/orders/{id}/notes` | CanEdit | Body `{ text }` |
| POST | `/api/orders/{id}/issues` | CanEdit | Body `{ type, subType, comments, ... }` |
| POST | `/api/orders/{id}/issues/{issueId}/resolve` | CanEdit | |

### Documents (`/api/orders/{orderId}/documents`)

| Method | Path | Policy |
|---|---|---|
| POST | `/` (multipart: `file`, `type`) | CanEdit |
| GET | `/{docId}` (download) | any user |
| DELETE | `/{docId}` | CanEdit |

Allowed types: PDF, PNG, JPEG. Files are stored on disk under a random name; only metadata is in the database.

### Digital orders

| Method | Path | Policy | Description |
|---|---|---|---|
| POST | `/api/digital-orders` | CanIngest | Hospital submits an order |

Example body:

```json
{
  "sourceSystem": "BMGL-EHR",
  "externalOrderId": "EXT-1001",
  "lastName": "Rao",
  "firstName": "Anil",
  "birthDate": "1991-04-02",
  "gender": "Male",
  "hospitalCode": "BMGL",
  "testCode": "1850",
  "sampleType": "Blood"
}
```

Responses: `201` created, `400` validation error, `409` duplicate external id, `401/403` auth.

Errors from the API return `{ "message": "..." }` or ASP.NET ProblemDetails.

---

## Data model

Fully relational PostgreSQL schema (EF Core migrations):

`patients`, `providers`, `orders`, `order_payments`, `order_tests`, `order_test_names`, `order_icd10_codes`, `order_consents`, `order_notes`, `order_status_history`, `order_issues`, `order_documents`

Key points:
- Enums stored as text; date-only values use `date` (`DateOnly`), timestamps are UTC.
- Unique index on `AccessionNumber` (multiple NULLs allowed) and on `(SourceSystem, ExternalOrderId)`.
- `Version` column for optimistic concurrency; global query filter hides soft-deleted orders.
- Providers are shared and reused by hospital code.

Migrations:

```bash
dotnet ef migrations add <Name>
dotnet ef database update
```

---

## Testing

```bash
cd Backend/Orders.Api.Tests
dotnet test
```

Current coverage: digital order mapper and validation, order creation rules (in-memory database).

Limitation: the EF in-memory provider does not enforce unique indexes or support `ExecuteUpdateAsync`, so status transitions and duplicate accession numbers need a real Postgres (Testcontainers) to be tested properly.

Environments planned: Dev, QA, UAT, Production. See the roadmap for the QA and UAT plan.

---

## Git workflow

- `main` stays stable; work happens on branches (`feat/...`, `fix/...`, `chore/...`, `test/...`, `docs/...`).
- Commit messages follow a short convention: `feat: add digital order endpoint`.
- Open a Pull Request, review the diff, then merge.
- Cherry-pick copies a single commit onto the current branch (useful for hotfixes); it only applies cleanly if the files it touches exist on the target branch.
- Check `git status` before switching branches. Do not commit `.env`, `bin/`, `obj/`, `node_modules/` or `uploads/`.
- Tip: keep the repo outside OneDrive to avoid file-lock problems.

---

## Known limitations

- Documents are stored on local disk (use a volume or blob storage in Docker or the cloud).
- No magic-byte file check or virus scanning yet.
- Edits to fields are not logged field-by-field (only version and status history).
- `UpdatedBy` and `ChangedBy` store the Auth0 user id, not a display name.
- Search is a contains match on four fields; full-name search is not supported.
- Edit does not update patient address or provider contact details (not in the forms yet).
- Old Mongo data was not migrated (test data was re-seeded).

---

## Roadmap

- [ ] Open-issues indicator in the grid; block accession while issues are open
- [ ] Full-name search and more search fields
- [ ] Integration tests with Testcontainers (status rules, duplicate accession)
- [ ] Frontend tests (Vitest, React Testing Library) and E2E (Playwright)
- [ ] CI pipeline (GitHub Actions: build and test on every push and PR)
- [ ] Docker Compose (API, React, PostgreSQL) for repeatable QA and UAT environments
- [ ] Test plan, manual test cases, UAT script and sign-off checklist
- [ ] Hardening: HTTPS redirection, rate limiting, input validation, logging and monitoring
- [ ] Field-level audit log and display names instead of user ids