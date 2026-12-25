# payment Specification

## Purpose

Defines the bill-payment execution, payment history, local account projection, and `payment.billpaid` outbox publishing behaviors of `CardDemo.Payment.Api` (legacy `COBIL00C`), referencing `docs/migration-plan.md` Sections 3 and 4.

## Requirements

### Requirement: Payment and Account Projection Persistence
`CardDemo.Payment.Api` SHALL own `payments` and `account_projection` tables plus `outbox`/`inbox` per `docs/migration-plan.md` Section 4 (Payment DB), applying EF Core migrations on startup. `payments` SHALL track confirmation `status` (`PENDING` or `CONFIRMED`), and `account_projection` SHALL be read-only outside `AccountUpsertedConsumer`.

#### Scenario: Payment database initializes on startup
- **WHEN** `CardDemo.Payment.Api` starts against a relational PostgreSQL database
- **THEN** EF migrations create `payments`, `account_projection`, `outbox`, and `inbox`

### Requirement: Bill Payment Execution and Outbox Event
`POST /api/payments` (`AuthenticatedUser`) SHALL read local `account_projection` without mutating it, reject unknown accounts (`404`), accounts with a `PENDING` payment (`409`), or non-positive balances (`400`), persist a `PENDING` row in `payments`, and enqueue `payment.billpaid` in the same transaction.

#### Scenario: Successful bill payment enqueues payment.billpaid
- **WHEN** an authenticated caller submits `POST /api/payments` for a projected account with a positive balance and no `PENDING` payment
- **THEN** a `payments` row is inserted with `status = 'PENDING'`, `payment.billpaid` is enqueued in `outbox`, `account_projection` is not mutated, and `201 Created` is returned

#### Scenario: Reject concurrent bill payment while prior payment is pending
- **WHEN** a caller submits `POST /api/payments` for an account that already has a `PENDING` row in `payments`
- **THEN** the service returns `409 Conflict` without persisting a second payment or enqueuing an event

#### Scenario: Reject bill payment for zero or non-positive balance
- **WHEN** a caller submits `POST /api/payments` for an account whose projected `curr_bal` is `<= 0`
- **THEN** the service returns `400 Bad Request` without persisting a payment or enqueuing an event

### Requirement: Payment History Query
`GET /api/payments` (`AuthenticatedUser`) SHALL return paginated payment records ordered by `paid_ts` descending, with optional filtering by `acctId`.

#### Scenario: List payment history by account
- **WHEN** an authenticated caller requests `GET /api/payments?acctId={id}`
- **THEN** the service returns only payments recorded for that `acctId`

### Requirement: Account Projection Consumer
`CardDemo.Payment.Api` SHALL register an inbox-deduplicated MassTransit consumer for `account.account.upserted` as the sole writer of local `account_projection`, and SHALL mark any matching `PENDING` payment in `payments` as `CONFIRMED` when `LastPaymentTranId` matches `payments.tran_id`.

#### Scenario: Confirm pending payment on account.account.upserted
- **WHEN** `AccountUpsertedConsumer` receives an `account.account.upserted` event whose `LastPaymentTranId` matches a `PENDING` row in `payments`
- **THEN** the matching `payments` row is updated to `CONFIRMED` and `account_projection` stores the authoritative `curr_bal` when the event is not out of order

#### Scenario: Duplicate event is ignored by Payment consumer
- **WHEN** `AccountUpsertedConsumer` receives an `account.account.upserted` event already recorded in `inbox`
- **THEN** the consumer skips processing without altering `account_projection` or `payments`
