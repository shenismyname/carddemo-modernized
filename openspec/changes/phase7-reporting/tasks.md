# Tasks

## 1. Read-Model Schema and Migrations

- [ ] 1.1 Define EF Core entities and `ReportingDbContext` (`IMessagingDbContext`) for `fact_transactions`, `dim_account`, `dim_customer`, `dim_card`, `statements`, `outbox`, and `inbox` per `docs/migration-plan.md` Section 4 (Reporting DB).
- [ ] 1.2 Generate initial EF Core migration for `carddemo_reporting` and run migrations on startup in `src/CardDemo.Reporting.Api/Program.cs`.

## 2. Event Catalog Consumers

- [ ] 2.1 Implement inbox-deduplicated consumers for `identity.user.created`, `identity.user.updated`, and `identity.user.deleted`.
- [ ] 2.2 Implement inbox-deduplicated consumers for `account.customer.upserted`, `account.account.upserted`, `card.card.upserted`, and `card.xref.upserted` updating `dim_customer`, `dim_account`, and `dim_card`.
- [ ] 2.3 Implement inbox-deduplicated consumers for `transaction.posted`, `payment.billpaid`, and `batch.posting.completed` populating `fact_transactions`.
- [ ] 2.4 Wire MassTransit consumers, `EfInboxStore<ReportingDbContext>`, Redis cache, JWT auth, and outbox publisher in `Program.cs`.

## 3. Report and Statement Endpoints

- [ ] 3.1 Implement `GET /api/reports/transactions` (`AuthenticatedUser`) supporting date-range filtering (`from`/`to`, monthly/yearly/custom presets matching legacy `CORPT00C`), grouping/totals, and pagination.
- [ ] 3.2 Implement `GET /api/statements` (`AuthenticatedUser`) to query generated statements by `acctId` and `period`.

## 4. Tests and Verification

- [ ] 4.1 Create `tests/CardDemo.Reporting.Api.Tests/` covering all event consumers, inbox deduplication, and `GET /api/reports/transactions` queries; add to `CardDemo.sln`.
- [ ] 4.2 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln`.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase7-reporting`._
