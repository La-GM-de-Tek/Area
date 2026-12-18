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
> Work in progress. The back-end, web and mobile skeletons, the service catalog, the CI and the web login (password or Google) exist so far.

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
cp .env.example .env # then fill in the values, with TOKEN_ENCRYPTION_KEY from: openssl rand -base64 32
```

The team's shared Google and SMTP credentials are stored encrypted in the repository: see [docs/secrets-sharing.md](docs/secrets-sharing.md) (in French) to get access.

### Docker

```sh
docker compose up --build # web on http://localhost:8081, server on http://localhost:8080, PostgreSQL on localhost:5432
```

The first build also compiles the Android APK in the `client_mobile` image (several minutes); the web serves it on http://localhost:8081/client.apk.

| Endpoint               | What                                                           |
| ---------------------- | -------------------------------------------------------------- |
| `GET /about.json`      | Service catalog (`docs/schemas/about.schema.json`)             |
| `GET /health`          | `200` when the database is reachable                           |
| `GET /openapi/v1.json` | OpenAPI document                                               |
| `/auth/...`            | Accounts and login, see [docs/openapi.yaml](docs/openapi.yaml) |

### Confirmation emails

Password accounts are confirmed by a link sent by email. When `SMTP_USER` is empty (the default in `.env.example`), the server does not send the mail: it prints it, link included, in its logs. Open that link to confirm the account:

```sh
docker compose logs server | grep -A6 'mail to'
```

To send real mails, the server needs an SMTP account. With Gmail:

1. Use a Google account for the project and turn on [2-Step Verification](https://myaccount.google.com/security).
2. Create an [app password](https://myaccount.google.com/apppasswords). School and work accounts may not allow it.
3. In `.env`, set `SMTP_USER` to the Gmail address and `SMTP_PASSWORD` to the 16 characters without spaces. Leave `SMTP_HOST` (the mail server's name, `smtp.gmail.com`, not your address) and `SMTP_PORT` as they are. Then run `docker compose up -d --force-recreate server web`.

Another provider works too: set `SMTP_HOST` and `SMTP_PORT` (STARTTLS), and use an email address as `SMTP_USER`, as it is also the sender. The link points to the web client on `localhost`, so open it on the computer running the app.

### Google login

Off until `GOOGLE_CLIENT_ID` is set: the "Continue with Google" button then gets a 404. To turn it on:

1. In the [Google Cloud console](https://console.cloud.google.com/), create a project.
2. **Google Auth Platform → Branding**: app name and support email. **Audience**: _External_. While the app is in _Testing_, only the accounts listed under **Test users** can log in: add the team's.
3. **Clients → Create client**, type **Web application**, with this **Authorized redirect URI** (exactly):
   `http://localhost:8080/auth/oidc/google/callback`
4. Put the client ID and secret in `.env` (`GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET`), then run `docker compose up -d --force-recreate server web`.

Only the `openid email profile` scopes are asked: no Google verification needed. How a Google account is matched to a local account: [ADR 4](docs/adr/ADR.md#4--external-identities-linked-to-local-accounts-by-verified-email).

### Gmail service

Uses the same Google client as the login. On the **Services** page, **Connect gmail** asks the user for read and send access to their mailbox; the tokens are stored encrypted with `TOKEN_ENCRYPTION_KEY` (generate one with `openssl rand -base64 32`). On the same Google project:

1. **APIs & Services → Library**: enable the **Gmail API**.
2. **Clients → your client**: add a second **Authorized redirect URI** (exactly):
   `http://localhost:8080/connections/gmail/callback`
3. **Google Auth Platform → Data access → Add or remove scopes**: add `.../auth/gmail.readonly` and `.../auth/gmail.send`.

These are restricted scopes: while the app is in _Testing_ they work for the test users without Google verification, and Google shows them an "unverified app" warning. A refresh token in _Testing_ expires after 7 days: connect Gmail again then.

### Back-end

See [server/README.md](server/README.md).

```sh
docker compose up -d db # only the database
cd server
set -a && . ../.env && set +a # same variables as docker compose
dotnet run --project Area.Server # http://localhost:8080
```

```sh
dotnet test                         # unit + endpoint tests (auth tests start PostgreSQL in Docker)
dotnet format --verify-no-changes   # style, as in CI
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
