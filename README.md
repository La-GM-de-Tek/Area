# AREA

![Status](https://img.shields.io/badge/status-WIP-orange)
![Back-end](https://img.shields.io/badge/back--end-ASP.NET%20Core-512BD4)
![Mobile](https://img.shields.io/badge/mobile-Expo-000020)
![Web](https://img.shields.io/badge/web-React%20%2B%20Vite-61DAFB)
![Database](https://img.shields.io/badge/db-PostgreSQL-4169E1)

Automation platform in the spirit of IFTTT / Zapier: connect services (GitHub, Discord, Gmail, YouTube, Weather, Timer) and chain an **Action** to a **REAction**.
Example: _"when a PR is merged on GitHub, send a Discord message"_.

> [!WARNING]
> This is an **Epitech** project. Don't copy this code as is: it won't help you learn, and it will be flagged as cheating.

> [!NOTE]
> Work in progress. The back-end, web and mobile skeletons, the service catalog and the CI exist so far.

## How it works

- The server holds all the logic and exposes a REST API, specified in [docs/openapi.yaml](docs/openapi.yaml). The web and mobile clients only call it.
- `GET /about.json` lists the available services with their Actions and REActions.
- A user links services and builds workflows: one Action triggers one or more REActions. The workflow engine and the hooks are not implemented yet, see [ARCHITECTURE.md](ARCHITECTURE.md).

## Stack

| Part     | Tech                    | Folder    |
| -------- | ----------------------- | --------- |
| Back-end | ASP.NET Core (C#)       | `server/` |
| Mobile   | Expo (React Native, TS) | `mobile/` |
| Web      | React + Vite (TS)       | `web/`    |
| Database | PostgreSQL              | —         |

## Getting started

### Prerequisites

- [Node.js](https://nodejs.org/) 24
- [Expo Go](https://expo.dev/go) on an Android phone
- [.NET](https://dotnet.microsoft.com/) 10 and [Docker](https://www.docker.com/)

### Environment

```sh
cp .env.example .env # then fill in the values
```

### Docker

```sh
docker compose up --build # web on http://localhost:8081, server on http://localhost:8080, PostgreSQL on localhost:5432
```

| Endpoint               | What                                               |
| ---------------------- | -------------------------------------------------- |
| `GET /about.json`      | Service catalog (`docs/schemas/about.schema.json`) |
| `GET /health`          | `200` when the database is reachable               |
| `GET /openapi/v1.json` | OpenAPI document                                   |

### Back-end

See [server/README.md](server/README.md).

```sh
docker compose up -d db # only the database
cd server
set -a && . ../.env && set +a # same POSTGRES_* variables as docker compose
dotnet run --project Area.Server # http://localhost:8080
```

```sh
dotnet test                                                 # all tests: Integration starts Postgres in Docker, Live calls real APIs
dotnet test --filter "Category!=Integration&Category!=Live"  # offline, without Docker
dotnet format --verify-no-changes              # style, as in CI
```

### Web

See [web/README.md](web/README.md).

```sh
cd web
npm ci
npm run dev # http://localhost:8081
```

### Mobile

```sh
cd mobile
npm ci
npm start # scan the QR code with Expo Go
```

```sh
npm run lint      # ESLint
npm run typecheck # TypeScript
npm test          # Jest
```

## Documentation

- [ARCHITECTURE.md](ARCHITECTURE.md): architecture
- [docs/adr/ADR.md](docs/adr/ADR.md): architecture decision records
- [HOWTOCONTRIBUTE.md](HOWTOCONTRIBUTE.md): add a Service, an Action, a REAction or a workflow node

## Team

|                                                                                       | Member   | GitHub                                           |
| :-----------------------------------------------------------------------------------: | -------- | ------------------------------------------------ |
|    <img src="https://github.com/Ethanlsbr.png?size=96" width="48" alt="Ethanlsbr">    | Ethan    | [@Ethanlsbr](https://github.com/Ethanlsbr)       |
|  <img src="https://github.com/VivicatcHub.png?size=96" width="48" alt="VivicatcHub">  | Valentin | [@VivicatcHub](https://github.com/VivicatcHub)   |
| <img src="https://github.com/LeonardLeroy.png?size=96" width="48" alt="LeonardLeroy"> | Léo      | [@LeonardLeroy](https://github.com/LeonardLeroy) |
|    <img src="https://github.com/LORAY-guy.png?size=96" width="48" alt="LORAY-guy">    | Evan     | [@LORAY-guy](https://github.com/LORAY-guy)       |
