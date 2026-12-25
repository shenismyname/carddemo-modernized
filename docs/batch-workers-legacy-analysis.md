# Legacy Batch Jobs Analysis (Phase 8: Batch Workers)

Reference repository (read-only): `shenismyname/aws-mainframe-modernization-carddemo`

This document records the legacy COBOL/JCL behavior analyzed for replacing mainframe batch jobs `POSTTRAN` (`CBTRN02C`), `INTCALC` (`CBACT04C`), and `CREASTMT` (`CBSTM03A` / `CBSTM03B`) with .NET background batch workers in `CardDemo.Transaction.Api` and `CardDemo.Reporting.Api`.

---

## 1. Daily Transaction Posting (`POSTTRAN` / `CBTRN02C`)

- **Sources**: `app/cbl/CBTRN02C.cbl`, `app/jcl/POSTTRAN.jcl`, copybooks `CVTRA06Y.cpy` (`DALYTRAN`), `CVTRA05Y.cpy` (`TRANFILE`), `CVACT03Y.cpy` (`XREFFILE`), `CVACT01Y.cpy` (`ACCTFILE`), `CVTRA01Y.cpy` (`TCATBALF`).
- **JCL DD Inputs/Outputs**:
  - `DALYTRAN` (input sequential): pending daily transactions.
  - `XREFFILE` (input KSDS): card-number to account/customer cross-reference (`card_num` key).
  - `ACCTFILE` (I-O KSDS): account master (`acct_id` key).
  - `TCATBALF` (I-O KSDS): transaction category balance (`acct_id`, `type_cd`, `cat_cd` composite key).
  - `TRANFILE` (output KSDS): posted transaction master (`tran_id` key).
  - `DALYREJS` (output sequential, `LRECL=430`): 350-byte original record + 80-byte validation trailer (`PIC 9(04)` reason code + `PIC X(76)` reason description).

### Validation Rules & Rejection Reasons (`1500-VALIDATE-TRAN`)

| Reason Code | Legacy Description | Condition | Modernized Mapping (`CardDemo.Transaction.Api`) |
|-------------|--------------------|-----------|-------------------------------------------------|
| `100` | `INVALID CARD NUMBER FOUND` | `DALYTRAN-CARD-NUM` not found in `XREFFILE` | `card_num` missing in local `card_projection` |
| `101` | `ACCOUNT RECORD NOT FOUND` | `XREF-ACCT-ID` not found in `ACCTFILE` | `acct_id` missing in local `account_projection` |
| `102` | `OVERLIMIT TRANSACTION` | `ACCT-CURR-CYC-CREDIT - ACCT-CURR-CYC-DEBIT + DALYTRAN-AMT > ACCT-CREDIT-LIMIT` | Positive charge causes `projected_curr_bal + amt > credit_limit` (tracks running batch total per account) |
| `103` | `TRANSACTION RECEIVED AFTER ACCT EXPIRATION` | `ACCT-EXPIRAION-DATE < DALYTRAN-ORIG-TS(1:10)` | Checked when account expiration date is present |
| `104` | `ACCOUNT IS NOT ACTIVE` | Modernization guardrail on `account_projection.status` | `account_projection.status != 'Y'` |
| `105` | `INVALID TRANSACTION TYPE OR CATEGORY` | Reference integrity against `tran_categories` | `(type_cd, cat_cd)` not found in `tran_categories` |
| `106` | `DUPLICATE TRANSACTION ID` | Key uniqueness on `TRANFILE` | `tran_id` already exists in `transactions` |

### Posting & `tran_cat_bal` Update Behavior (`2000-POST-TRANSACTION`, `2700-UPDATE-TCATBAL`)

1. Invalid transactions are written to `DALYREJS` (`rejected_transactions`) with reason code and description; processing continues for remaining records without aborting the batch. In legacy `CBTRN02C`, `RETURN-CODE` is set to `4` if `WS-REJECT-COUNT > 0`.
2. Valid transactions are persisted to `transactions` with `proc_ts` set to the processing timestamp.
3. `tran_cat_bal` is upserted atomically for `(acct_id, type_cd, cat_cd)`:
   - If no row exists (`2700-A-CREATE-TCATBAL-REC`), insert a new row with `balance = amt`.
   - If a row exists (`2700-B-UPDATE-TCATBAL-REC`), add `amt` to `balance` (rounded to 2 decimal places).
4. In legacy `CBTRN02C`, `2800-UPDATE-ACCOUNT-REC` directly rewrote `ACCTFILE`. In the modernized database-per-service architecture, `CardDemo.Transaction.Api` never writes to Account DB; instead it enqueues `transaction.posted` per accepted transaction and `batch.posting.completed` (`runDate`, `tranCount`, `rejectedCount`) via `outbox` in the same DB transaction so `CardDemo.Account.Api` and `CardDemo.Reporting.Api` update asynchronously.

---

## 2. Interest Calculation (`INTCALC` / `CBACT04C`)

- **Sources**: `app/cbl/CBACT04C.cbl`, `app/jcl/INTCALC.jcl`, copybook `CVTRA02Y.cpy` (`DISCGRP`), sample data `app/data/ASCII/discgrp.txt`.
- **JCL Parameters & Files**:
  - `PARM='YYYYMMDD00'` (`PARM-DATE`, 10 chars) used as prefix for generated transaction IDs (`PARM-DATE || WS-TRANID-SUFFIX`).
  - `TCATBALF` (input sequential, ordered by `acct_id`, `type_cd`, `cat_cd`), `ACCTFILE`, `XREFFILE` (alternate index by `acct_id`), `DISCGRP`, `TRANSACT` (output `SYSTRAN`).

### Disclosure-Group Rate Lookup (`1200-GET-INTEREST-RATE`, `1200-A-GET-DEFAULT-INT-RATE`)

- Key: `(acct_group_id varchar(10), type_cd char(2), cat_cd int)`.
- Rate field: `DIS-INT-RATE PIC S9(04)V99` → `decimal(6,2)` (annual percentage rate, e.g., `15.00` = 15% APR, `25.00` = 25% APR, `0.00` = 0% APR).
- Lookup order:
  1. Look up `(account.group_id, tran_cat_bal.type_cd, tran_cat_bal.cat_cd)` in local `disclosure_groups`.
  2. If not found (legacy VSAM status `'23'`), fall back to `('DEFAULT', tran_cat_bal.type_cd, tran_cat_bal.cat_cd)`.
- Seeded groups from `app/data/ASCII/discgrp.txt`: `A000000000`, `DEFAULT`, and `ZEROAPR` (types `01`–`07`).

### Eligible Balance Selection & Monthly Interest Formula (`1300-COMPUTE-INTEREST`)

- Eligible rows: `tran_cat_bal` rows with `balance > 0`, associated with an active account (`account_projection.status = 'Y'`) and an associated card in `card_projection`, where the resolved disclosure-group `interest_rate > 0` (excluding interest category `01/5` itself).
- Formula:
  ```
  WS-MONTHLY-INT = (TRAN-CAT-BAL * DIS-INT-RATE) / 1200
  ```
  Rounded to 2 decimal places using exact decimal arithmetic (`Math.Round((balance * annualRate) / 1200m, 2, MidpointRounding.AwayFromZero)`).
  *(Note: COBOL `COMPUTE` without `ROUNDED` truncates beyond 2 decimals; the modernized worker uses standard 2-decimal `MidpointRounding.AwayFromZero` per Phase 8 exact decimal rounding requirements.)*
- `1400-COMPUTE-FEES` is a no-op stub in legacy `CBACT04C`.

### Interest Transaction Creation (`1300-B-WRITE-TX`)

- `type_cd = "01"`, `cat_cd = 5` (`Interest Amount`).
- `source = "System"`.
- `description = "Int. for a/c {acctId}"`.
- `amt = monthlyInt`, `merchant_id = 0`, `card_num = card_projection.card_num`.
- Updates `tran_cat_bal` for `(acct_id, "01", 5)` and enqueues `transaction.posted` via `outbox` atomically, so `CardDemo.Account.Api` applies the interest charge to `accounts.curr_bal` and `CardDemo.Reporting.Api` ingests `fact_transactions` asynchronously.

---

## 3. Statement Generation (`CREASTMT` / `CBSTM03A` & `CBSTM03B`)

- **Sources**: `app/cbl/CBSTM03A.CBL`, `app/cbl/CBSTM03B.CBL`, `app/jcl/CREASTMT.JCL`, copybook `COSTM01.cpy`.
- **JCL Pipeline (`CREASTMT.JCL`)**:
  - `STEP010` (`SORT`): Sorts `TRANSACT` by `(CARD-NUM ASC, TRAN-ID ASC)` (`SORT FIELDS=(263,16,CH,A,1,16,CH,A)`) into `TRXFL`.
  - `STEP040` (`CBSTM03A`): Delegates file reads to subroutine `CBSTM03B` (`TRNXFILE`, `XREFFILE`, `CUSTFILE`, `ACCTFILE`) and writes two outputs: `STMTFILE` (80-column plain text) and `HTMLFILE` (HTML table).

### Grouping, Ordering & Summary Rules

- Iterates accounts/cards from `dim_account` joined with `dim_card` and `dim_customer` (Reporting read models in `carddemo_reporting`).
- Transactions for the target billing period (`YYYY-MM`, UTC range `[periodStart, nextPeriodStart)`) are grouped by `acct_id` and ordered by `card_num ASC, tran_id ASC` matching `CREASTMT.JCL` `SORT`.
- Summary totals:
  - `total_debits`: sum of positive transaction amounts (`amt > 0`).
  - `total_credits`: sum of absolute values of negative transaction amounts (`amt < 0`).
  - `closing_bal`: `dim_account.curr_bal`.
  - `opening_bal`: `closing_bal - total_debits + total_credits`.
  - `tran_count`: number of transactions in the billing period.
  - Legacy `Total EXP:` line: net sum of transactions in the period (`WS-TOTAL-AMT`).

### Formatting Rules (`5000-CREATE-STATEMENT`, `5100-WRITE-HTML-HEADER`, `5200-WRITE-HTML-NMADBS`, `6000-WRITE-TRANS`)

- **Plain Text (`STMTFILE`, 80-char width)**:
  - Header banner: `*******************************START OF STATEMENT*******************************`
  - Customer full name (`First Middle Last`) and 3-line address (`Addr1`, `Addr2`, `Addr3 State Country Zip`).
  - `Basic Details` section: `Account ID`, `Current Balance`, `FICO Score`.
  - `TRANSACTION SUMMARY` table: `Tran ID`, `Tran Details`, `Tran Amount`, followed by `Total EXP:` and `********************************END OF STATEMENT********************************`.
- **HTML (`HTMLFILE`)**:
  - HTML document with centered table (`Bank of XYZ`, `410 Terry Ave N`, `Seattle WA 99999`), `Statement for Account Number: {acctId}`, customer name/address block, `Basic Details`, `Transaction Summary` (`Tran ID`, `Tran Details`, `Amount`), and `End of Statement`.
- Persisted into `statements` in `carddemo_reporting` with unique key `(acct_id, period)` and `batch.statement.generated` (`acctId`, `period`, `statementUrl`) enqueued via `outbox` per persisted statement.
