# Tasks

## 1. Persistence and Migrations

- [ ] 1.1 Add `Payment` and `AccountProjection` entities and `PaymentDbContext` (implementing `IMessagingDbContext`) matching `docs/migration-plan.md` Section 4 (Payment DB).
- [ ] 1.2 Generate initial EF Core migration for `carddemo_payment` and wire startup migration execution in `src/CardDemo.Payment.Api/Program.cs`.

## 2. Consumers and Projections

- [ ] 2.1 Implement inbox-deduplicated consumer for `account.account.upserted` to upsert `account_projection` (`acct_id`, `status`, `curr_bal`).
- [ ] 2.2 Implement inbox-deduplicated consumer for `transaction.posted` to reflect posted transactions in `account_projection`.
- [ ] 2.3 Register MassTransit consumers, `EfInboxStore<PaymentDbContext>`, Redis cache, JWT auth, and `OutboxPublisherService<PaymentDbContext>` in `Program.cs`.

## 3. Payment Endpoints

- [ ] 3.1 Implement `POST /api/payments` (`AuthenticatedUser`) validating account projection and positive balance (legacy `COBIL00C`), persisting `payments`, and enqueuing `payment.billpaid` via outbox in one transaction.
- [ ] 3.2 Implement `GET /api/payments` (`AuthenticatedUser`) paginated payment history endpoint with optional `acctId` filter.

## 4. Tests and Verification

- [ ] 4.1 Create `tests/CardDemo.Payment.Api.Tests/` covering endpoint validation, payment persistence, outbox `payment.billpaid` emission, and consumer idempotency; add project to `CardDemo.sln`.
- [ ] 4.2 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln`.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase6-payment`._
