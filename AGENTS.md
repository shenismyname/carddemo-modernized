# CardDemo Modernized — Agent & Contributor Rules

Use `openspec/specs/` as the source of truth for current shipped behavior, `openspec/changes/` for scoped in-progress/planned changes, and `docs/migration-plan.md` as the target architecture and migration plan reference.

## 1. Architecture Guardrails
- **Event-only inter-service communication**: Microservices communicate exclusively through RabbitMQ + MassTransit events defined in `src/CardDemo.Contracts/Events/`. Never add synchronous HTTP or gRPC calls between microservices.
- **Database-per-service**: Each service connects only to its own PostgreSQL database (`carddemo_<service>`). Any data owned by another service must be stored in local projection tables updated by event consumers.
- **Read-only projections (single-owner writes)**: Each domain may only mutate its own entities. Local projection tables (`*_projection`, `*Projection` entities) are strictly read-only outside their owning `*.upserted` event consumer(s) — never mutate projection entities in HTTP endpoints or non-`*.upserted` consumers. Projection entities MUST have non-public property setters and expose explicit `Apply(...)` methods called only by `*UpsertedConsumer` classes (enforced by CI architecture tests).
- **Outbox & Inbox required**:
  - Publish domain events by calling `dbContext.EnqueueOutbox(@event)` inside the same database transaction as the state change (implemented via `IMessagingDbContext` + `OutboxPublisherService<TDbContext>`).
  - Deduplicate every event consumer with `IInboxStore.TryRecordAsync(@event.EventId)` so redeliveries are idempotent.
- **Local infrastructure**: Use `deploy/docker-compose.yml` for PostgreSQL, RabbitMQ, and Redis. Do **not** introduce `.NET Aspire`.
- **Gateway & Auth**: `CardDemo.Gateway` (YARP) is the single entry point for the Angular SPA. Every service validates JWTs locally via `AddCardDemoJwtAuth` with no runtime auth calls to `CardDemo.Identity.Api`.

## 2. Project Structure & Naming
- **Monorepo layout**:
  - `src/CardDemo.<Service>.Api/` — microservice APIs (`Identity`, `Account`, `Card`, `Transaction`, `Payment`, `Reporting`) and `CardDemo.Gateway`
  - `src/CardDemo.Contracts/` — dependency-free shared event DTOs (`IEvent`/`EventBase` + `[EventType("...")]`) and role/policy constants
  - `src/CardDemo.BuildingBlocks/` — shared Outbox, Inbox, MassTransit/RabbitMQ, Redis cache-aside, and JWT auth plumbing
  - `src/web/` — Angular 19 SPA (standalone components, signals, reactive forms)
  - `tests/` — xUnit test projects
  - `migration/seed/` — opt-in idempotent seed-data CLI
- **Per-service folder structure** inside each `src/CardDemo.<Service>.Api/`:
  - `Entities/` — EF Core DB entities mapped to `snake_case` tables/columns
  - `Data/` — `<Service>DbContext` (implementing `IMessagingDbContext`) and EF migrations
  - `Dtos/` — HTTP request/response `record`s (never expose EF entities directly)
  - `Endpoints/` — Minimal API route groups
  - `Consumers/` — MassTransit event consumers
- **Naming conventions**:
  - PostgreSQL DBs, tables, columns: `snake_case` matching `docs/migration-plan.md` (e.g. `tran_categories`, `type_cd`, `cat_cd`)
  - C# types & properties: `PascalCase`; mark concrete classes/records `sealed`; use `record` for immutable DTOs and events
  - JSON payloads (HTTP & events): `camelCase` (`JsonSerializerDefaults.Web`)
  - Event names: `<domain>.<entity>.<past-tense>` via `[EventType]` (e.g. `transaction.posted`, `account.account.upserted`)
  - Redis cache keys: always build via `CardDemo.BuildingBlocks.Caching.CacheKeys` (never hand-assemble key strings)
  - REST routes through Gateway: `/api/<plural-resource>` (lowercase)
- **Central package & build config**:
  - Pin all NuGet package versions in `Directory.Packages.props`; never put `Version="..."` attributes in `.csproj` files.
  - Keep shared compiler settings in `Directory.Build.props` and formatting rules in `.editorconfig`.

## 3. Legacy Reference & Security Rules
- **Legacy repo is strictly read-only**: Never commit, push, or open PRs in `shenismyname/aws-mainframe-modernization-carddemo`. Use it only to inspect COBOL programs, copybooks, BMS screens, JCL, and sample data.
- **COBOL type mapping**: Follow copybook field widths and `PIC S9(x)V99` → `decimal`, `PIC X(n)` → `varchar(n)`, `PIC 9(n)` → `bigint`/`int`.
- **No secrets in git**: Never commit passwords, tokens, signing keys, or `deploy/.env`. Document new environment variables in `deploy/.env.example` and `README.md`, and keep Compose ports bound to `127.0.0.1`.

## 4. Session & PR Workflow
- Work on a dedicated feature branch per phase and open a PR against `main`.
- Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln` before pushing; validate `docker compose -f deploy/docker-compose.yml --env-file deploy/.env.example config --quiet` when touching Compose files.
- **PR ruleset enforcement (`Checks before merge`)**: Because this repository is private on GitHub Free, GitHub does not automatically enforce branch rulesets. Before marking any PR ready to merge (or merging), verify that the branch is up to date with `main` and all CI checks in `.github/workflows/ci.yml` pass (`.NET 9 Build & Test`, `Angular Build & Test`, `Docker Compose Validation`). Do not merge a PR with failing or pending checks.
- When completing an execution phase, archive the change folder to `openspec/changes/archive/` and merge its deltas into `openspec/specs/` in the same PR (via `npx @fission-ai/openspec archive <change-name>`).

## 5. Spec Workflow (OpenSpec)
This repository uses OpenSpec (`openspec/config.yaml`, agent skills in `.agents/skills/openspec*`) for spec-driven development:
- **Scoped work**: Agents MUST work only within their assigned `openspec/changes/<name>/` scope (`proposal.md`, `tasks.md`, and `specs/` deltas). Do not pull unrelated phases into the same branch or PR.
- **Task tracking**: Mark items complete (`[x]`) in `openspec/changes/<name>/tasks.md` as implementation progresses.
- **Current state vs. target architecture**:
  - `openspec/specs/` MUST reflect only current shipped behavior — update it exclusively by archiving completed changes (`openspec archive <name>`), never by pasting unbuilt target features.
  - `docs/migration-plan.md` is the target architecture and migration plan reference (DDL, event catalog, UI routes) that change proposals cite; it is not the source of truth for current shipped behavior.
- **Validation**: Run `npx @fission-ai/openspec validate --all --strict --no-interactive` whenever adding or editing specs or changes.

## 6. Traceability & No-Hallucination Rule
- **Traceability required (no hallucination)**: Every entity, field, endpoint, event type, business rule, calculation, or spec item an agent adds MUST reference an existing source in the repo — e.g., a file/line in `src/`, `openspec/specs/`, `openspec/changes/`, `docs/migration-plan.md`, or a COBOL program/copybook in `shenismyname/aws-mainframe-modernization-carddemo`. If no source exists, the agent must flag it as an assumption/open question in the proposal or PR description instead of inventing behavior. Do not fabricate field names, PIC mappings, event names, or rules that cannot be traced back.
