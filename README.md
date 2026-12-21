# SLIC Life Events — Event Management System

A full-stack event management platform built with **ASP.NET Core Razor Pages (.NET 9)** and **Oracle Database**. It supports role-based access, capacity-aware registration and waitlisting, QR tickets, event-day check-in, notifications, and admin analytics.

## Features

- **Authentication & roles** — cookie-based Admin and Attendee access.
- **Event management** — create, edit, schedule and cancel events; cancellation preserves registration and attendance history.
- **Registration & waitlisting** — capacity-aware registration with serialized Oracle transactions and ordered waitlist promotion.
- **QR ticket wallet** — unique opaque GUID tokens with attendee ticket display.
- **Event-day check-in** — camera QR scanning and manual attendee lookup; confirmed registrations only; attendance records capture Scan or Manual.
- **Notifications** — in-app updates for registration, waitlisting, event changes, cancellations and waitlist promotions.
- **Admin analytics** — six-month registration trend, event-level capacity and attendance metrics, and overall check-in rate.
- **CSV reporting** — attendee export with spreadsheet-formula-injection protection.

## Technology

| Layer | Technology |
|---|---|
| Web application | ASP.NET Core Razor Pages (.NET 9) |
| Data access | Oracle Managed Data Access Core, ADO.NET |
| Database | Oracle Database / Autonomous Database |
| Authentication | ASP.NET Core cookie authentication |
| QR generation | qrcode.js |
| QR scanning | html5-qrcode |
| Container | Multi-stage .NET 9 Docker image |
| CI | GitHub Actions restore, build and test |

## Data model and preservation

The application uses the existing USERS, EVENTS, REGISTRATIONS, ATTENDANCE, and NOTIFICATIONS tables and existing sequences. Attendance is recorded separately from registration. QR tokens are opaque random GUID values; the token is only a lookup key and does not contain attendee data.

Event cancellation is a status change, not a physical delete. Existing registrations, QR tokens and attendance history are retained. Analytics are read-only queries over existing tables.

This repository does not currently include a database bootstrap or migration script. The application expects the existing Oracle tables and sequences to be provisioned separately. Obtain and verify the authoritative schema definition with the database owner before deploying. Do not create, rename, or alter production tables based on assumptions in application queries. Back up the database and use reviewed, versioned migrations for any future schema changes.

## Local development

### Prerequisites

- .NET 9 SDK
- Oracle database/schema reachable from the development machine

### Configure secrets

The application reads its database connection from the standard ASP.NET Core configuration key: ConnectionStrings__OracleTest.

For local development, use .NET User Secrets rather than committing credentials:

```bash
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:OracleTest" "User Id=<user>;Password=<password>;Data Source=<host>:<port>/<service_name>;"
```

Optional SMTP settings are configured through environment variables or user secrets:

- EmailSettings__SmtpHost
- EmailSettings__SmtpPort
- EmailSettings__SenderEmail
- EmailSettings__SenderPassword
- EmailSettings__SenderName

The checked-in appsettings.json contains placeholders only. Do not put real passwords, Oracle wallet contents, SMTP credentials, or production secrets in source control.

### Run

```bash
dotnet restore
dotnet build --configuration Release
dotnet run
```

Provision the required Oracle schema in a dedicated development database using the approved database-owner script. Register a user through /Account/Register, then assign the Admin role through a controlled database administration process.

## Docker deployment

Build and run the container:

```bash
docker build -t event-management-system .
docker run --rm -p 8080:8080 -e ConnectionStrings__OracleTest="<oracle-connection-string>" event-management-system
```

The container uses a multi-stage .NET 9 build, runs as the unprivileged .NET container user, listens on port 8080, and supports platform-provided environment variables for connection strings and SMTP settings.

For Autonomous Database wallet deployments, mount the following files read-only under /etc/secrets:

- tnsnames.ora
- sqlnet.ora
- cwallet.sso.b64 (base64-encoded wallet file)

Set ORACLE_WALLET_REQUIRED=true when a wallet is mandatory. Optional overrides: ORACLE_WALLET_SECRET_DIR (default /etc/secrets), ORACLE_WALLET_DIR (default /tmp/oracle-wallet), and ORACLE_WALLET_REQUIRED (default false).

Do not bake wallet files or credentials into the image. Use the hosting provider's secret-file/environment-variable facilities. Confirm the mounted files are readable by the non-root container user.

### Health probes

- GET /health/live — process liveness; does not contact Oracle.
- GET /health/ready — checks Oracle connectivity with a short timeout; returns HTTP 503 if the database is unavailable.

Configure hosting-platform liveness and readiness checks to use these paths where supported. Readiness checks open a database connection, so use a sensible probe interval.

## CI and tests

GitHub Actions runs:

```bash
dotnet restore EventManagementSystem.csproj
dotnet build EventManagementSystem.csproj --configuration Release --no-restore
dotnet test tests/EventManagementSystem.Tests/EventManagementSystem.Tests.csproj --configuration Release
```

Tests currently cover event validation, QR token format, and password hashing/migration. The CI workflow also builds the Docker image without publishing it. Oracle integration tests and end-to-end camera tests require a dedicated non-production environment and are not replaced by CI build checks.

## Project structure

```text
Data/              Oracle ADO.NET services and read-only analytics
Models/            Domain and reporting models
Pages/             Razor Pages for accounts, events, registrations and admin
wwwroot/            CSS and browser-side QR assets
tests/              Automated unit tests
Dockerfile          Multi-stage production container
entrypoint.sh       Optional Oracle wallet bootstrap
Database schema     Provisioned separately; no bootstrap script is included
```

## Deployment notes

The current hosting configuration may be retained while its environment variables, secret files, health-check paths and container build settings are updated. This branch does not deploy the application or alter a live database.

Before production rollout:
1. Back up the Oracle database and verify restore procedures.
2. Configure secrets in the hosting platform, not in Git.
3. Confirm wallet mount permissions and Oracle network access.
4. Configure /health/live and /health/ready.
5. Test login, event creation/edit/cancellation, registration, waitlist promotion, QR scan, manual check-in, and CSV export in staging.
6. Deploy only after a reviewed pull request and explicit approval.

## Project

Live deployment (existing): https://eventmanagementsystem-v8l8.onrender.com

**Author:** Dinith Tharusha  
[Portfolio](https://diniththarusha.netlify.app) · [GitHub](https://github.com/diniththarusha) · [LinkedIn](https://linkedin.com/in/diniththarusha)