# Tasks

## 1. Daily Transaction Posting Worker (`POSTTRAN` / `CBTRN02C`)

- [ ] 1.1 Inspect legacy `app/cbl/CBTRN02C.cbl` and `app/jcl/POSTTRAN.jcl` in read-only `shenismyname/aws-mainframe-modernization-carddemo` for validation and rejection rules.
- [ ] 1.2 Implement daily posting batch job validating incoming transactions against `card_projection` and account status/limits, updating `transactions` and `tran_cat_bal`, and recording rejected items.
- [ ] 1.3 Enqueue `transaction.posted` per accepted transaction and `batch.posting.completed` (`runDate`, `tranCount`, `rejectedCount`) via outbox per `docs/migration-plan.md` Section 3.

## 2. Interest Calculation Worker (`INTCALC` / `CBACT04C`)

- [ ] 2.1 Inspect legacy `app/cbl/CBACT04C.cbl` and `app/jcl/INTCALC.jcl` for disclosure-group interest rate lookup and monthly interest formula.
- [ ] 2.2 Implement interest calculation worker computing category interest, posting interest transactions (`type_cd = '01'`, `cat_cd = 5`), and updating balances via events without cross-DB access.

## 3. Statement Generation Worker (`CBSTM03A` / `CBSTM03B`)

- [ ] 3.1 Inspect legacy `app/cbl/CBSTM03A.cbl`, `CBSTM03B.cbl`, and statement JCL for statement grouping and formatting rules.
- [ ] 3.2 Implement statement generation worker in Reporting that builds periodic statements from `dim_account`/`dim_customer`/`dim_card`/`fact_transactions`, persists `statements`, and enqueues `batch.statement.generated` via outbox.

## 4. Tests and Verification

- [ ] 4.1 Add xUnit tests covering posting acceptance/rejection counts, interest math, statement generation, and idempotent re-execution.
- [ ] 4.2 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln`.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase8-batch-workers`._
