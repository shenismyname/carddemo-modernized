# Proposal

## Why

Phase 7 implements `CardDemo.Reporting.Api`, replacing legacy `CORPT00C` transaction reporting with denormalized read models fed asynchronously by the full CardDemo event catalog defined in `docs/migration-plan.md` (Sections 2, 3, and 4).

## What Changes

- Implement `ReportingDbContext` with denormalized read models (`fact_transactions`, `dim_account`, `dim_customer`, `dim_card`, `statements`) plus `outbox`/`inbox` per `docs/migration-plan.md` Section 4 (Reporting DB).
- Implement inbox-deduplicated MassTransit consumers for the full event catalog (`identity.user.*`, `account.customer.upserted`, `account.account.upserted`, `card.card.upserted`, `card.xref.upserted`, `transaction.posted`, `payment.billpaid`, `batch.posting.completed`).
- Expose `GET /api/reports/transactions` date-range transaction report endpoint (legacy `CORPT00C`, supporting monthly, yearly, and custom date ranges) and statement query endpoints under `/api/statements`.
- Add xUnit test suite in `tests/CardDemo.Reporting.Api.Tests/`.

## Capabilities

### New Capabilities
- `reporting`: Denormalized reporting read models, full event-catalog consumers with inbox deduplication, and date-range transaction report / statement query APIs.

### Modified Capabilities
<!-- None -->

## Impact

- `src/CardDemo.Reporting.Api/` (entities, `ReportingDbContext` + EF migrations, DTOs, endpoints, consumers)
- `tests/CardDemo.Reporting.Api.Tests/` and `CardDemo.sln`
- Subscribes to all domain events in `CardDemo.Contracts`
