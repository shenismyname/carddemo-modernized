# Proposal

## Why

Phase 8 replaces the legacy mainframe JCL batch jobs (`POSTTRAN`/`CBTRN02C`, `INTCALC`/`CBACT04C`, and `CBSTM03A`/`CBSTM03B`) with .NET background batch workers that run against each service's own database and coordinate via RabbitMQ events per `docs/migration-plan.md` Sections 3 and 9.

## What Changes

- Implement daily transaction posting batch worker (`POSTTRAN`/`CBTRN02C`) in the Transaction domain, validating daily batch transactions, updating `transactions` and `tran_cat_bal`, and publishing `batch.posting.completed` via outbox.
- Implement interest calculation batch worker (`INTCALC`/`CBACT04C`) computing periodic interest charges from `tran_cat_bal` and account disclosure group rates, posting interest transactions/balance updates via events.
- Implement statement generation batch worker (`CBSTM03A`/`CBSTM03B`) in the Reporting domain, producing periodic statements in `statements` and publishing `batch.statement.generated` via outbox.
- Add unit and integration tests covering each batch worker's calculations, rejection handling, and idempotent re-runs.

## Capabilities

### New Capabilities
- `batch-workers`: Scheduled/triggerable .NET batch workers replacing legacy JCL `POSTTRAN`, `INTCALC`, and `CBSTM03A`/`CBSTM03B` with outbox event notifications.

### Modified Capabilities
<!-- None -->

## Impact

- `src/CardDemo.Transaction.Api/` (or dedicated worker project under `src/`) for `POSTTRAN` / `INTCALC`
- `src/CardDemo.Reporting.Api/` (or dedicated worker project under `src/`) for `CBSTM03A`/`CBSTM03B`
- Publishes `batch.posting.completed` and `batch.statement.generated` (already defined in `CardDemo.Contracts/Events/BatchEvents.cs`)
- Tests under `tests/`
