# AREA — Server

ASP.NET Core 10 (C#) application server: REST API and service catalog.

## How it works

| Project       | Role                                                                                                                                                                     |
| ------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `Area.Core`   | Business core: connector interfaces (`IConnector`, `ITrigger`, `IReaction`), `ConnectorRegistry`, workflow model, validation, templating and engine. Depends on nothing. |
| `Area.Server` | Web app: HTTP endpoints, connectors (`Connectors/`, one folder per service), hook scheduler (`Hooks/`), run worker (`Worker/`), PostgreSQL access (`Infra/`).            |
| `Area.Tests`  | xUnit tests.                                                                                                                                                             |

A service is registered in `Program.cs` with `AddConnector<T>()` and then appears in `GET /about.json`. How Actions trigger REActions, and how to add new ones: [docs/action-reaction.md](../docs/action-reaction.md).

| Endpoint | What |
| --- | --- |
| `GET /about.json` | Service catalog, format `docs/schemas/about.schema.json` |
| `GET, POST /workflows` | List or create workflows (AREA) |
| `GET, PUT, PATCH, DELETE /workflows/{id}` | Read, replace, enable/disable or delete a workflow |
| `GET /runs?workflowId=`, `GET /runs/{id}` | Workflow runs, with the outputs of each node |
| `GET /connections`, `DELETE /connections/{service}` | Services the user connected (OAuth2), disconnect one |
| `POST /connections/{service}/authorize`, `GET .../callback`, `POST .../complete` | Connect a service: consent URL, service callback, one-time code exchange (`Features/Connections/`) |
| `GET /health` | `200` when the database is reachable |
| `GET /openapi/v1.json` | OpenAPI document |
| `/auth/...` | Register, confirm, login, logout, current user, OpenID Connect login (`Features/Auth/`) |

Sessions are opaque bearer tokens: `Authorization: Bearer <token>`. Only their SHA-256 hash is stored. Protected routes use `.RequireAuthorization()` and read the user with `ClaimsPrincipal.UserId()`.

## Run

With Docker, from the repo root: see the [main README](../README.md#docker).

Locally, with the [.NET 10 SDK](https://dotnet.microsoft.com/):

```sh
docker compose up -d db              # from the repo root: PostgreSQL
cd server
set -a && . ../.env && set +a        # variables from .env
dotnet run --project Area.Server     # http://localhost:8080
```

The server reads `POSTGRES_HOST`, `POSTGRES_PORT` (default `5432`), `POSTGRES_DB`, `POSTGRES_USER` and `POSTGRES_PASSWORD`, `TOKEN_ENCRYPTION_KEY` (32 bytes in base64, encrypts the stored third-party tokens with AES-256-GCM, `Infra/Crypto/`), and optionally `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET` for the Google login and the Gmail service (see [.env.example](../.env.example)). Confirmation emails are sent through `SMTP_HOST` and `SMTP_PORT` (default Gmail, port `587`, STARTTLS) with `SMTP_USER` and `SMTP_PASSWORD` (see the [main README](../README.md#confirmation-emails)); with `SMTP_USER` empty, they are printed in the logs instead (`Infra/Email/LogEmailSender.cs`). The `Auth` section of `appsettings.json` holds the public URLs, the allow list of OpenID Connect redirect URIs and the lifetimes; `RateLimiting:Auth` holds the limits.

Migrations are applied at startup. To add one after changing an entity:

```sh
dotnet tool restore
POSTGRES_PASSWORD=unused ASPNETCORE_ENVIRONMENT=Development \
  dotnet ef migrations add <Name> --project Area.Server --output-dir Infra/Migrations
```

```sh
dotnet test                          # tests; the auth tests start PostgreSQL with Testcontainers (Docker needed)
```
