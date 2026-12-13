# AREA — Server

ASP.NET Core 10 (C#) application server: REST API and service catalog.

## How it works

| Project | Role |
| --- | --- |
| `Area.Core` | Business core: connector interfaces (`IConnector`, `ITrigger`, `IReaction`) and `ConnectorRegistry`. Depends on nothing. |
| `Area.Server` | Web app: HTTP endpoints, connectors (`Connectors/`, one folder per service), PostgreSQL access (`Infra/`). |
| `Area.Tests` | xUnit tests. |

A service is registered in `Program.cs` with `AddConnector<T>()` and then appears in `GET /about.json`.

| Endpoint | What |
| --- | --- |
| `GET /about.json` | Service catalog, format `docs/schemas/about.schema.json` |
| `GET /health` | `200` when the database is reachable |
| `GET /openapi/v1.json` | OpenAPI document |

## Run

With Docker, from the repo root: see the [main README](../README.md#docker).

Locally, with the [.NET 10 SDK](https://dotnet.microsoft.com/):

```sh
docker compose up -d db              # from the repo root: only PostgreSQL
cd server
set -a && . ../.env && set +a        # POSTGRES_* variables from .env
dotnet run --project Area.Server     # http://localhost:8080
```

The server reads `POSTGRES_HOST`, `POSTGRES_PORT` (default `5432`), `POSTGRES_DB`, `POSTGRES_USER` and `POSTGRES_PASSWORD` (see [.env.example](../.env.example)).

```sh
dotnet test                          # tests, no database needed
```
