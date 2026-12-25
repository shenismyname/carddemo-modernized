# payment Specification

## Purpose

Defines the bill-payment execution, payment history, local account projection, and `payment.billpaid` outbox publishing behaviors of `CardDemo.Payment.Api` (legacy `COBIL00C`), referencing `docs/migration-plan.md` Sections 3 and 4.

## Requirements

### Requirement: Payment and Account Projection Persistence
`CardDemo.Payment.Api` SHALL own `payments` and `account_projection` tables plus `outbox`/`inbox` per `docs/migration-plan.md` Section 4 (Payment DB), applying EF Core migrations on startup.

#### Scenario: Payment database initializes on startup
- **WHEN** `CardDemo.Payment.Api` starts against a relational PostgreSQL database
- **THEN** EF migrations create `payments`, `account_projection`, `outbox`, and `inbox`

### Requirement: Bill Payment Execution and Outbox Event
`POST /api/payments` (`AuthenticatedUser`) SHALL validate the account against local `account_projection` (rejecting unknown accounts or non-positive balances, matching legacy `COBIL00C`), persist a `payments` record with a generated `payment_id` and `tran_id`, and enqueue `payment.billpaid` (per `docs/migration-plan.md` Section 3) in the same database transaction.

#### Scenario: Successful bill payment enqueues payment.billpaid
- **WHEN** an authenticated caller submits `POST /api/payments` for a projected account with a positive balance
- **THEN** a `payments` row is inserted, `payment.billpaid` is enqueued in `outbox`, and `201 Created` is returned

#### Scenario: Reject bill payment for zero or non-positive balance
- **WHEN** a caller submits `POST /api/payments` for an account whose projected `curr_bal` is `<= 0`
- **THEN** the service returns `400 Bad Request` without persisting a payment or enqueuing an event

### Requirement: Payment History Query
`GET /api/payments` (`AuthenticatedUser`) SHALL return paginated payment records ordered by `paid_ts` descending, with optional filtering by `acctId`.

#### Scenario: List payment history by account
- **WHEN** an authenticated caller requests `GET /api/payments?acctId={id}`
- **THEN** the service returns only payments recorded for that `acctId`

### Requirement: Account and Transaction Projection Consumers
`CardDemo.Payment.Api` SHALL register inbox-deduplicated MassTransit consumers for `account.account.upserted` and `transaction.posted` to keep local `account_projection` synchronized without synchronous calls to other services.

#### Scenario: Duplicate event is ignored by Payment consumers
- **WHEN** a Payment consumer receives an `account.account.upserted` or `transaction.posted` event already recorded in `inbox`
- **THEN** the consumer skips processing without altering `account_projection`
