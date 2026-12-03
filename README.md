# RentBuild Platform — DataFlux

REST API for construction equipment rentals. Built with .NET 10, ASP.NET Core, Entity Framework Core, PostgreSQL for local development and the Render deployment, MySQL for the container stack and SQLite for the automated tests. Domain, application, infrastructure and REST interfaces are organized into IAM, Profiles, Inventory, Rentals, Maintenance and Subscriptions.

## Included workflows

- Registration, JWT sign-in, account/profile management and password recovery/reset.
- Equipment catalog, availability, reservations and rental lifecycle with ownership and subscription checks.
- Maintenance, incidents, equipment history and controlled reactivation.
- Plans, subscriptions, changes and cancellations.
- Persistent notifications from six contexts, private inboxes, localized messages and idempotent read acknowledgements.
- Optional SendGrid or local SMTP delivery for rental email, verification and recovery. Stripe test checkout and participant-scoped geographic address lookup.

Notification projections commit inside the originating business transaction. External SMTP delivery happens after commit. Checkout reserves a durable idempotency reference, retrieves the provider's session and validates price, currency, test mode and ownership before activating a plan. Browser claims do not authorize payment.

## Run locally

Prerequisites: .NET SDK 10, Docker for the local PostgreSQL and Node 24 for the accompanying frontends.

```powershell
docker compose -f compose.postgres.yml up -d --wait
dotnet restore --locked-mode
dotnet build
$env:ASPNETCORE_ENVIRONMENT='Development'
dotnet run --project RentBuild.Platform --no-launch-profile --urls http://127.0.0.1:5080
```

Health: http://127.0.0.1:5080/health.

API documentation (also published in production unless `Documentation__Enabled=false`):

- Swagger UI: http://127.0.0.1:5080/swagger
- OpenAPI document: http://127.0.0.1:5080/openapi/v1.json
- Scalar: http://127.0.0.1:5080/scalar/v1

Development creates its tables in the PostgreSQL from `compose.postgres.yml` (127.0.0.1:5435), whose data is kept in a Docker volume. Data from an earlier local SQLite file is not migrated. No users or demonstration passwords are supplied. Register from RentBuild Webapp. Production requires an explicit JWT signing key and database configuration.

## Tests

`RentBuild.Platform.Tests` contains unit and integration tests with xUnit:

- `Architecture`: each bounded context keeps its layers and does not depend on other contexts.
- `Domain`: business rules for prices, calendar, reservations, subscriptions, requests and maintenance.
- `Integration`: API flows over an in-memory test server with SQLite, including the rental lifecycle contract (approvals, deliveries, returns and availability).

```powershell
dotnet test
```

## Deploy to Render

`render.yaml` defines the API as a Docker web service. In Render choose New > Blueprint and select this repository. Render builds the Dockerfile, generates `Jwt__Key` and allows the deployed webapp origin. The blueprint uses PostgreSQL: create the database first and enter `ConnectionStrings__DefaultConnection` in the dashboard. PostgreSQL uses the .NET format, not a `postgresql://` URL: `Host=HOST;Database=DB;Username=USER;Password=PASSWORD;SSL Mode=Require`. Start with an empty database and `Database__InitializeSchema=true`; existing SQLite data is not migrated. After deploying, point the webapp's `VITE_API_BASE_URL` to `https://<service>.onrender.com/api/v1` with `VITE_USE_FAKE_API=false`.

## Containers and external configuration

See [DEPLOYMENT.md](DEPLOYMENT.md) for the multi-stage Docker build for the API, MySQL setup, frontend connection and feature switches.

From this repository, with Docker running:

```powershell
./scripts/Start-Containers.ps1
```

The script creates a local ignored environment file and starts the API and MySQL. The webapp and landing run separately. Verification, Stripe and Maps are configured through backend environment variables. Stripe supports test payments only.

## Team and provenance

See [CONTRIBUTORS.md](CONTRIBUTORS.md). This local integration adapts behavior from user-supplied MaquiGest Java/Angular archives into RentBuild's existing .NET/Vue stack. The supplied Learning Center Docker files guide container structure. The separate RentBuild report remains untouched. No commits or remote updates were created for this delivery.
