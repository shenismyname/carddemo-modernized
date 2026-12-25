# Proposal

## Why

Phase 6 implements the bill-payment domain (`CardDemo.Payment.Api`), replacing legacy CICS program `COBIL00C` so users can pay off account balances asynchronously through the event-driven architecture defined in `docs/migration-plan.md` (Sections 2, 3, and 4).

## What Changes

- Implement `CardDemo.Payment.Api` with `payments` and `account_projection` tables plus `outbox`/`inbox` per `docs/migration-plan.md` Section 4 (Payment DB).
- Expose `POST /api/payments` (full/bill payment) and payment history listing endpoint (`GET /api/payments`) via YARP `/api/payments/*`.
- Register inbox-deduplicated MassTransit consumers for `account.account.upserted` and `transaction.posted` to maintain local `account_projection` (`curr_bal`, `status`).
- Enqueue `payment.billpaid` (per `docs/migration-plan.md` Section 3) via transactional outbox in the same database transaction as payment persistence.
- Add xUnit test suite in `tests/CardDemo.Payment.Api.Tests/`.

## Capabilities

### New Capabilities
- `payment`: Bill payment execution, payment history queries, local account balance projection, and `payment.billpaid` outbox publishing.

### Modified Capabilities
<!-- None -->

## Impact

- `src/CardDemo.Payment.Api/` (entities, `PaymentDbContext` + EF migrations, DTOs, endpoints, consumers)
- `tests/CardDemo.Payment.Api.Tests/` and `CardDemo.sln`
- Consumes `account.account.upserted` and `transaction.posted`; publishes `payment.billpaid` (already consumed by `CardDemo.Account.Api`)
