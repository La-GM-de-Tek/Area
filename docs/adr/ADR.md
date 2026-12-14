# Architecture Decision Records

Each record keeps the reason behind an important architecture choice. A record is never rewritten: a new one replaces it, and the old one gets the status `Superseded by N` with a link.

| # | Decision | Status | Date |
| --- | --- | --- | --- |
| [1](#1--modular-monolith-split-by-feature) | Modular monolith split by feature | Accepted | 2026-12-04 |
| [2](#2--workflow-engine-linear-chain-and-one-condition) | Workflow engine: linear chain and one condition | Accepted | 2026-12-04 |
| [3](#3--hooks-by-polling-with-deduplication-run-queue-in-the-database) | Hooks by polling with deduplication, run queue in the database | [Superseded by 5](#5--deduplication-and-run-queue-through-ef-core-without-hand-written-sql) | 2026-12-04 |
| [5](#5--deduplication-and-run-queue-through-ef-core-without-hand-written-sql) | Deduplication and run queue through EF Core, without hand-written SQL | Accepted | 2026-12-14 |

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
- Status: [Superseded by 5](#5--deduplication-and-run-queue-through-ef-core-without-hand-written-sql)

**Why a record.** How Actions are detected and runs are carried decides which components are deployed, and guarantees that one event does not trigger a workflow twice.

**Context.** Hooks must detect Actions with no client open. The same occurrence must not be treated as a new event forever. The product runs locally with `docker compose`, without a public URL.

**Alternatives.**

| Option | Why rejected here |
| --- | --- |
| Webhooks | Need a public URL reachable by every service, which we do not have locally. |
| Message broker for the run queue | One more component to deploy, while PostgreSQL is already there. |

**Decision.** A `HookScheduler` polls each trigger (`ITrigger.PollAsync`) with a cursor and gets the new events and the next cursor. A unique constraint on `(workflow_id, external_event_id)` with `ON CONFLICT DO NOTHING` drops events already seen. A new event creates a `pending` run. A `RunWorker` takes runs with `SELECT ... FOR UPDATE SKIP LOCKED`, so several workers never take the same run.

**Consequences.** No public URL and no broker to deploy. Deduplication is guaranteed by the database. Accepted: an event is seen at best on the next poll, and every poll calls the service API.

## 5 — Deduplication and run queue through EF Core, without hand-written SQL

- Date: 2026-12-14
- Status: Accepted
- Supersedes: [3](#3--hooks-by-polling-with-deduplication-run-queue-in-the-database)

**Why a record.** Record 3 names two PostgreSQL statements, `ON CONFLICT DO NOTHING` and `SELECT ... FOR UPDATE SKIP LOCKED`, that EF Core cannot write. Using them means SQL strings in the code, outside the model: renaming a column or a table does not update them and nothing catches it before run time. The team chose to go through the ORM only. The guarantees of record 3 must stay: an event never triggers a workflow twice, and a run is never executed by two workers.

**Context.** EF Core 10 with Npgsql. LINQ has no "insert or ignore" and no row-locking operator. Several servers may share one database: today `docker compose` starts one, but nothing forbids starting more.

**Alternatives.**

| Option | Why rejected here |
| --- | --- |
| Keep the SQL of record 3 (`ExecuteSqlAsync`, `SqlQuery`) | SQL strings escape the model: column and table names are checked only at run time. |
| Command interceptor adding `FOR UPDATE SKIP LOCKED` to a LINQ query | Hand-written SQL in disguise, harder to read than the SQL itself. |
| Third-party extension (bulk insert / upsert library) | One more dependency for two queries. |
| Optimistic concurrency token (`xmin`) on `runs` | Same guarantee as the conditional update below, but the loser only learns it on `SaveChanges`, after loading and tracking the run. |

**Decision.** Everything goes through LINQ and `DbSet`. The rest of record 3 stays: polling with a cursor, no webhook, `trigger_events` with a unique constraint on `(workflow_id, external_id)`, `runs` as the queue, no broker.

1. Deduplication. In one transaction, the `HookScheduler` reads which `external_id` of the poll are already in `trigger_events`, adds only the new ones with their `pending` run, then saves the cursor. The unique constraint stays the final guarantee: if another server inserted the same event in between, `SaveChanges` fails with `23505`, the whole transaction is rolled back (events, runs and cursor) and the event is found again as already known on the next poll.
2. Run queue. The `RunWorker` reads the ids of the 10 oldest `pending` runs, then for each one runs `ExecuteUpdate` setting `running` with `WHERE id = @id AND status = 'pending'`. One updated row means the run is claimed. Zero means another worker took it: try the next one. PostgreSQL runs each update atomically, so two workers never claim the same run.

**Consequences.** No SQL string left in the server code outside migrations: every query follows the model and renames are caught at build time. Guarantees of record 3 kept and checked with two servers on one database (20 events, 20 runs, 20 executions, no duplicate). Accepted: with several servers, a deduplication race costs a rollback and the event is delayed by one poll interval, and EF Core logs the `23505` as `fail` before the scheduler handles it. Accepted: under heavy contention workers collide on the same first runs instead of skipping locked ones as `SKIP LOCKED` would: each collision costs one more `UPDATE`, never a double execution. Going back to `SKIP LOCKED` if many workers are needed requires a new record replacing this one.
