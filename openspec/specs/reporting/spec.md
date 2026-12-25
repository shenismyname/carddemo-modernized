# reporting Specification

## Purpose

Defines the denormalized read models, full event-catalog consumers, and date-range transaction reporting API of `CardDemo.Reporting.Api` (legacy `CORPT00C`), referencing `docs/migration-plan.md` Sections 3 and 4.

## Requirements

### Requirement: Denormalized Reporting Read Models
`CardDemo.Reporting.Api` SHALL persist `fact_transactions`, `dim_account`, `dim_customer`, `dim_card`, and `statements` tables alongside `outbox`/`inbox` per `docs/migration-plan.md` Section 4 (Reporting DB), applying EF Core migrations on startup.

#### Scenario: Reporting schema initializes on startup
- **WHEN** `CardDemo.Reporting.Api` starts against a relational PostgreSQL database
- **THEN** EF migrations create all five read-model tables plus `outbox` and `inbox`

### Requirement: Full Event Catalog Consumers with Inbox Deduplication
`CardDemo.Reporting.Api` SHALL consume all domain events defined in `docs/migration-plan.md` Section 3 (`identity.user.*`, `account.*`, `card.*`, `transaction.posted`, `payment.billpaid`, `batch.posting.completed`), deduplicating every consumer with `IInboxStore.TryRecordAsync` before upserting dimension or fact tables.

#### Scenario: Transaction posted populates fact_transactions
- **WHEN** `CardDemo.Reporting.Api` consumes a new `transaction.posted` event
- **THEN** the event ID is recorded in `inbox` and a denormalized row is inserted into `fact_transactions`

#### Scenario: Duplicate event delivery is ignored
- **WHEN** a Reporting consumer receives an event whose `EventId` is already in `inbox`
- **THEN** the consumer skips the event without duplicating rows in `fact_transactions` or dimension tables

### Requirement: Date-Range Transaction Report Endpoint
`GET /api/reports/transactions` (`AuthenticatedUser`) SHALL query `fact_transactions` joined with dimension metadata over a requested date range (`from` and `to`, matching legacy `CORPT00C` monthly, yearly, and custom report ranges) and return matching transactions with aggregate totals.

#### Scenario: Generate custom date-range transaction report
- **WHEN** an authenticated caller sends `GET /api/reports/transactions?from={start}&to={end}`
- **THEN** the service returns `200 OK` with transactions within the inclusive range and computed summary totals

#### Scenario: Reject inverted date range
- **WHEN** a caller sends `GET /api/reports/transactions` with `from > to`
- **THEN** the service returns `400 Bad Request` validation problem details
