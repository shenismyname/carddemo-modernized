# Tasks

## 1. Legacy Analysis

- [x] 1.1 Inspect legacy `app/cbl/CBTRN02C.cbl` and `app/jcl/POSTTRAN.jcl` in read-only `shenismyname/aws-mainframe-modernization-carddemo` and document daily posting validation rules, rejection reasons, and `tran_cat_bal` update behavior.
- [x] 1.2 Inspect legacy `app/cbl/CBACT04C.cbl` and `app/jcl/INTCALC.jcl` in the read-only legacy repo and document disclosure-group interest rate lookup, eligible balance selection, and monthly interest formula.
- [x] 1.3 Inspect legacy `app/cbl/CBSTM03A.cbl`, `app/cbl/CBSTM03B.cbl`, and related statement JCL in the read-only legacy repo and document statement grouping, ordering, and formatting rules.

## 2. Shared Batch Infrastructure

- [x] 2.1 Set up the batch worker project/host structure (or hosted background services in the Transaction and Reporting domains) with DI, configuration, and single-service `DbContext` wiring (no cross-DB access).
- [x] 2.2 Implement scheduling and on-demand job triggering for `POSTTRAN`, `INTCALC`, and statement generation accepting explicit run-date or billing-period parameters.
- [x] 2.3 Add batch-run tracking entities, EF Core migrations, and idempotency keys (`jobName` + `runDate`/`period`) so repeated executions do not re-process completed runs.
- [x] 2.4 Add rejected-transaction persistence entity and EF Core migration to record failed daily posting items with rejection reasons without aborting the batch.
- [x] 2.5 Wire `IMessagingDbContext` outbox integration (`EnqueueOutbox` + `OutboxPublisherService`) so batch state changes and domain events commit atomically.

## 3. Daily Transaction Posting Worker (`POSTTRAN` / `CBTRN02C`)

- [x] 3.1 Implement daily batch input loading to read pending transaction records for a target `runDate`.
- [x] 3.2 Ensure local account projection data (`account_projection` populated via `account.account.upserted` consumer) is available alongside `card_projection` in `carddemo_transaction`, and implement transaction validation against `card_projection` and account status/limits.
- [x] 3.3 Persist accepted transactions into `transactions` and apply corresponding `tran_cat_bal` category balance updates within the database transaction.
- [x] 3.4 Persist rejected transaction records for invalid rows while allowing the remaining batch items to complete.
- [x] 3.5 Enqueue `transaction.posted` per accepted transaction and summary `batch.posting.completed` (`runDate`, `tranCount`, `rejectedCount`) via outbox per `docs/migration-plan.md` Section 3.

## 4. Interest Calculation Worker (`INTCALC` / `CBACT04C`)

- [x] 4.1 Implement disclosure-group interest rate lookup using local reference/projection data without cross-DB access.
- [x] 4.2 Implement eligible category balance selection from `tran_cat_bal` for accounts with positive interest-bearing balances.
- [x] 4.3 Implement the legacy `CBACT04C` monthly interest calculation formula with exact decimal rounding.
- [x] 4.4 Create and persist interest transactions (`type_cd = '01'`, `cat_cd = 5`) and update `tran_cat_bal` idempotently for the billing period.
- [x] 4.5 Enqueue `transaction.posted` events via outbox so downstream Account and Reporting projections update asynchronously.

## 5. Statement Generation Worker (`CBSTM03A` / `CBSTM03B`)

- [x] 5.1 Implement Reporting read-model query joining `dim_account`, `dim_customer`, `dim_card`, and `fact_transactions` for the target billing period.
- [x] 5.2 Implement statement grouping, summary totals, and formatting rules matching legacy `CBSTM03A` / `CBSTM03B`.
- [x] 5.3 Persist generated periodic statement records into `statements` in `carddemo_reporting` with idempotent `(acct_id, period)` handling.
- [x] 5.4 Enqueue `batch.statement.generated` (`acctId`, `period`, `statementUrl`) via outbox for each persisted statement.

## 6. Tests

- [x] 6.1 Add xUnit tests covering daily posting acceptance/rejection rules, `tran_cat_bal` updates, and rejected-row persistence.
- [x] 6.2 Add xUnit tests covering disclosure-group rate lookup, legacy interest formula math, and interest transaction creation (`type_cd = '01'`, `cat_cd = 5`).
- [x] 6.3 Add xUnit tests covering statement generation read-model queries, grouping/formatting, and `statements` persistence.
- [x] 6.4 Add xUnit tests verifying outbox message enqueueing and payload fields for `transaction.posted`, `batch.posting.completed`, and `batch.statement.generated`.
- [x] 6.5 Add xUnit tests verifying idempotent re-execution across posting, interest, and statement workers (no duplicate records or duplicate events).

## 7. Verification

- [x] 7.1 Run `dotnet build CardDemo.sln` and verify a clean build.
- [x] 7.2 Run `dotnet test CardDemo.sln` and verify all existing and new tests pass.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase8-batch-workers`._
