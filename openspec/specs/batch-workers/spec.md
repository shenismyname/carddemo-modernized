# batch-workers Specification

## Purpose

Defines the .NET batch workers replacing legacy mainframe JCL jobs `POSTTRAN` (`CBTRN02C`), `INTCALC` (`CBACT04C`), and `CBSTM03A`/`CBSTM03B`, referencing `docs/migration-plan.md` Sections 3 and 9.

## Requirements

### Requirement: Daily Transaction Posting Batch Worker
The `POSTTRAN` (`CBTRN02C`) batch worker SHALL validate pending daily transactions against local projections, persist accepted transactions and `tran_cat_bal` updates, record rejected transactions without aborting the batch, and enqueue `transaction.posted` plus a summary `batch.posting.completed` event (`runDate`, `tranCount`, `rejectedCount`) via outbox.

#### Scenario: Batch posting completes with accepted and rejected counts
- **WHEN** the daily posting worker processes a batch containing both valid and invalid transactions
- **THEN** valid transactions are persisted with `transaction.posted` events, invalid rows are rejected, and `batch.posting.completed` is enqueued with accurate counts

### Requirement: Interest Calculation Batch Worker
The `INTCALC` (`CBACT04C`) batch worker SHALL compute periodic interest from `tran_cat_bal` balances and disclosure-group rates matching legacy `CBACT04C` rules, and emit interest transaction events (`type_cd = '01'`, `cat_cd = 5`) using only event-driven cross-service communication.

#### Scenario: Calculate interest for account with positive category balance
- **WHEN** the interest worker runs for an account with a positive interest-bearing category balance
- **THEN** the computed interest charge is posted as a transaction (`01`/`5`) and propagated via `transaction.posted`

### Requirement: Statement Generation Batch Worker
The `CBSTM03A`/`CBSTM03B` statement worker SHALL generate periodic account statements from Reporting read models (`dim_account`, `dim_customer`, `dim_card`, `fact_transactions`), store each record in `statements`, and enqueue `batch.statement.generated` (`acctId`, `period`, `statementUrl`) via outbox.

#### Scenario: Generate monthly statements for active accounts
- **WHEN** the statement generation worker runs for a billing period
- **THEN** a statement record is persisted in `statements` per eligible account and `batch.statement.generated` is enqueued in `outbox`
