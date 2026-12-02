# Patchbay

Equipment sign-out for the Radio NITRoz studio. It records who has which microphone, mixer
or cable, when it is due back, and refuses a booking that clashes with an existing one.
It started as `loadout-api` (ASP.NET Core API plus a single HTML page); this version adds a
React client, SQL Server support and a Docker stack. The old page is in `legacy/`.

## Rules the service enforces

1. An item cannot be booked for overlapping windows. A booking that ends exactly when the
   next one starts is allowed.
2. Active checkouts per person are capped by role: Member 2, ShowHost 4,
   SeniorCoordinator 6, EditorInChief 10.

All checkout writes go through `CheckoutService`.

## Run

```bash
docker compose up --build         # site http://localhost:8081, Swagger http://localhost:5080/swagger
cd src/PatchbayApi && dotnet run  # API alone on SQLite, http://localhost:5080
cd web && npm install && npm run dev
dotnet test                       # service tests + HTTP tests, SQLite
RUN_SQLSERVER_TESTS=1 dotnet test # also the SQL Server tests (needs Docker)
cd web && npm test
```

PowerShell: `$env:RUN_SQLSERVER_TESTS = "1"`.

## Settings

| Setting | Values | Default |
|---|---|---|
| `Database:Provider` (`Database__Provider`) | `Sqlite`, `SqlServer` | `Sqlite` |
| `ConnectionStrings:Default` (`ConnectionStrings__Default`) | connection string | `Data Source=patchbay.db` |
| `Seed:DataDirectory` (`Seed__DataDirectory`) | folder with `equipment.csv` and `members.csv` | built-in sample rows |

To load the real gear list, copy the `.example` files in `data/`, drop the suffix and edit.

## API

`GET /api/equipment`, `GET /api/equipment/availability?fromUtc&toUtc`, `POST /api/equipment`,
`GET /api/members`, `GET /api/checkouts`, `GET /api/checkouts/overdue`, `POST /api/checkouts`,
`POST /api/checkouts/{id}/return`.

## Layout

```
src/PatchbayApi/        Controllers, Services, Data (EF Core), Models, Dtos
tests/PatchbayApi.Tests service tests, HTTP tests, opt-in SQL Server tests
web/                    React + TypeScript client, Vitest tests, nginx config
data/                   CSV import for the real gear list
legacy/index.html       the first single-page version
```

## What has and has not been run

| Part | Status |
|---|---|
| React build and the 6 React tests | Run and passing |
| All C# (API, service tests, HTTP tests, SQL Server tests) | Not compiled or run: no .NET SDK or NuGet access where it was written |
| Dockerfiles, compose file, SQL Server connection | Not run |
| Migrations | Not included; the schema is created with `EnsureCreated` |

Run `dotnet build`, `dotnet test`, `RUN_SQLSERVER_TESTS=1 dotnet test` and
`docker compose up --build` before quoting any of it, and fix what fails.
