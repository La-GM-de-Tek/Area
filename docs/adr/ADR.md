# Architecture Decision Records

Each record keeps the reason behind an important architecture choice. A record is never rewritten: a new one replaces it, and the old one gets the status `Superseded by N` with a link.

| # | Decision | Status | Date |
| --- | --- | --- | --- |
| [1](#1--modular-monolith-split-by-feature) | Modular monolith split by feature | Accepted | 2026-12-04 |
| [2](#2--workflow-engine-linear-chain-and-one-condition) | Workflow engine: linear chain and one condition | Accepted | 2026-12-04 |
| [3](#3--hooks-by-polling-with-deduplication-run-queue-in-the-database) | Hooks by polling with deduplication, run queue in the database | Accepted | 2026-12-04 |

## 1 — Modular monolith split by feature

- Date: 2026-12-04
- Status: Accepted

**Why a record.** The architecture style decides where every line of code lives, how the team splits the work and how the product is deployed. Changing it later means moving everything.

**Context.** 4 people, 6 weeks. The product must build and run with `docker compose`. Services (GitHub, Discord, Gmail, YouTube, Weather, Timer) must be addable without touching the rest. The workflow engine must be testable on its own.

**Alternatives.**

| Option | Why rejected here |
| --- | --- |
| MVC | Sorts code by technical type: one service ends up spread everywhere, and the server has no views. |
| Classic layers | Same problem as MVC. |
| Hexagonal everywhere | Too much ceremony for this project: kept only for connectors, encryption and the clock. |
| Microservices | Too heavy for 4 people and 6 weeks. |

**Decision.** One ASP.NET Core server (`Area.Server`) split by feature, one folder per connector in `Connectors/`. A separate business core (`Area.Core`) with no dependency on ASP.NET, EF Core or any third-party SDK.

**Consequences.** One deployment and one server image. Adding a service is a folder in `Connectors/` and one `AddConnector<T>()` line. `Area.Core` is tested without a server. Accepted: API, hooks and worker run in the same process, so a server crash stops all three.

## 2 — Workflow engine: linear chain and one condition

- Date: 2026-12-04
- Status: Accepted

**Why a record.** The workflow model decides the database schema, the API format, the web builder and the engine. Changing it once workflows are saved needs a data migration.

**Context.** The subject sets the limits: one trigger, a linear main chain, at most one non-nested condition sending the run into one of two branches, branches that end the workflow and never join, at least four reactions possible without four being a maximum, data passed between nodes by references (`{{ trigger.subject }}`) checked on save, never evaluating user code.

**Alternatives.**

| Option | Why rejected here |
| --- | --- |
| Generic graph (nodes + edges) | Cycles, merges and nested conditions are forbidden by the subject: we would have to detect them to refuse them. |
| Evaluated expressions in templating | Runs user-supplied code, which the subject forbids. |

**Decision.** A workflow is `trigger`, then `main` (0..n reactions), then an optional `condition`, then `then` (0..n) or `else` (0..n), as the `Workflow` schema of `docs/openapi.yaml`. Stored in a `nodes` table with a `branch` (`main|then|else`) and an integer `position`, so there is no maximum. Checked on save: one trigger, at most one condition, at least one reaction, every `{{ x.key }}` points to an earlier node that declares `key`. Conditions are `{ left, op, right }` with fixed operators `equals`, `contains`, `gt`, `lt`, `exists`. Templating is plain text replacement.

**Consequences.** Cycles, merges and nested conditions are impossible by construction. Accepted: no loop, no second condition, no joining branches. Adding them needs a new record replacing this one.

## 3 — Hooks by polling with deduplication, run queue in the database

- Date: 2026-12-04
- Status: Accepted

**Why a record.** How Actions are detected and runs are carried decides which components are deployed, and guarantees that one event does not trigger a workflow twice.

**Context.** Hooks must detect Actions with no client open. The same occurrence must not be treated as a new event forever. The product runs locally with `docker compose`, without a public URL.

**Alternatives.**

| Option | Why rejected here |
| --- | --- |
| Webhooks | Need a public URL reachable by every service, which we do not have locally. |
| Message broker for the run queue | One more component to deploy, while PostgreSQL is already there. |

**Decision.** A `HookScheduler` polls each trigger (`ITrigger.PollAsync`) with a cursor and gets the new events and the next cursor. A unique constraint on `(workflow_id, external_event_id)` with `ON CONFLICT DO NOTHING` drops events already seen. A new event creates a `pending` run. A `RunWorker` takes runs with `SELECT ... FOR UPDATE SKIP LOCKED`, so several workers never take the same run.

**Consequences.** No public URL and no broker to deploy. Deduplication is guaranteed by the database. Accepted: an event is seen at best on the next poll, and every poll calls the service API.
