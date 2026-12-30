# ArenaX — Esports Tournament Management System

An original, AI-assisted full-stack portfolio project for running esports tournaments. The supplied games, teams and rosters are fictional; ArenaX is not associated with a real league or game publisher.

![ArenaX dashboard](docs/dashboard.png)

## Features

- Public dashboard, tournaments, match schedules, roster directory and cross-tournament rankings.
- Local JWT authentication with administrator and captain roles; password hashing and login rate limiting.
- Captains can register accounts, create teams, edit unlocked rosters and enter or withdraw their own teams.
- Administrators can create 4-, 8- or 16-team single-elimination tournaments, register teams, start a full tournament and report best-of-three results.
- A seeded bracket balances first-round opponents. Winners automatically advance; a final result records the champion.
- Server-Sent Events (SSE) signal changes to connected browsers; the client refreshes data without a manual reload.
- SQLite persistence by default; optional PostgreSQL connection.
- Responsive React interface with filters and a management dashboard.
- Read-only public Docker demo: viewers can explore without credentials.

![Tournament bracket](docs/bracket.png)

## Quick start on Windows

Prerequisites: **.NET 10 SDK** and **Node.js 24** (with npm).

1. Extract the ZIP completely.
2. Open the ArenaX directory and double-click **run-windows.cmd**.
3. Wait until the terminal says Now listening on: http://localhost:5092.
4. Visit **http://localhost:5092**. Keep the terminal open.

The launcher builds the client and serves the UI and API together. Alternatively run **start-api.cmd** and **start-client.cmd** in separate terminals for development, then open http://localhost:5174.

Click **Sign in**, then **Admin demo** or **Captain demo**. Local demonstration credentials:

| Role | Email | Password |
|---|---|---|
| Administrator | admin@arenax.test | ArenaDemo123! |
| Captain | captain@arenax.test | ArenaDemo123! |

These are intentionally shared local demonstration accounts, not actual credentials. Do not expose local mode to the network or store actual personal information.

### Run manually

In one terminal:

    cd server
    dotnet run

In another terminal:

    cd client
    npm ci
    npm run dev

The local SQLite database is created on startup. To reset the demo, stop the backend and delete only the generated server/arenax.db and associated -wal / -shm files if present. This deletes local changes.

## Show the project to an employer

The Docker image builds the client and API in one container, defaults to Production and **read-only spectator mode** and uses a temporary SQLite database.

    docker compose up --build

Then visit http://localhost:8080. On a Docker-compatible host, choose the repository root Dockerfile and supply a port binding to 8080 (or override ASPNETCORE_URLS to the provider's port). Use health path /api/health. The Docker image intentionally disables login and mutation operations in hosted mode. No live public deployment is included in this archive. A manager can explore the dashboard and bracket on a deployed read-only demo; use local mode to demonstrate interactive administration.

For local PostgreSQL, set ConnectionStrings__Postgres to your PostgreSQL connection string before starting the API. Store it outside source control. The demo schema is created automatically; no migration workflow is provided. Never commit credentials.

## Technology and architecture

| Layer | Technology |
|---|---|
| UI | React, TypeScript, Vite, CSS, Lucide |
| API | C#, ASP.NET Core minimal API |
| Data | EF Core, SQLite / Npgsql PostgreSQL |
| Identity | JWT bearer authentication, ASP.NET Identity password hashing |
| Live updates | SSE + snapshot refresh |
| Testing | xUnit, Node API integration tests, Playwright browser smoke tests |
| Packaging | Docker, Compose, GitHub Actions CI workflow |

React sends REST requests with JWT to the ASP.NET Core API, which uses EF Core for SQLite/PostgreSQL. The API sends SSE changes to the client.

The data model consists of accounts, teams, tournaments, entries and matches. A team stores up to eight distinct nicknames. Entries preserve seeding order. A match references its teams and winner. Score reporting validates best-of-three results and locks final results to avoid corrupting later rounds. A process-level gate serializes writes in the single-instance demo.

## Run tests

    dotnet test ArenaX.sln
    cd client
    npm ci
    npm run build
    npx playwright install chromium

Use a **fresh local demo database** and start the API as above. Build/copy the client into server/wwwroot or use the Windows combined launcher. With the API running on port 5092, run:

    cd client
    node ui-smoke.mjs
    cd ..
    node tests/api-smoke.mjs

The smoke tests create test data; use a fresh disposable database, not your own tournament data. The optional BASE_URL variable points tests to a different URL. The browser test writes screenshots into docs. The CI workflow runs these steps on GitHub.

## Documentation

- [Start guide in Norwegian](docs/START_HER_NO.md)
- [API reference](docs/API.md)
- [Verification report](docs/TEST_RESULTS.md)
- [Administration screenshot](docs/admin.png)
- [Mobile screenshot](docs/mobile.png)

## Portfolio note

This project was generated with AI assistance. Review the source, learn the authentication and bracket flows, run the tests yourself and add your own contribution before describing your experience to employers. The existing implementation is a demonstration, not a production esports service. It does not implement payments, public account enrollment, real game integrations, double elimination, multi-instance write coordination, media uploads or production moderation. The schema uses EnsureCreated rather than migrations. Match results cannot be amended after publication. Dates are displayed in the viewer's local time.
