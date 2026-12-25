# Tasks

## 1. Legacy Inventory

- [ ] 1.1 Enumerate all required COBOL copybooks (`CVEXPORT*`, `CUSTREC.cpy`, `CVACT01Y.cpy`–`CVACT03Y.cpy`, `CVTRA01Y.cpy`, `CVTRA05Y.cpy`, `CSUSR01Y.cpy`, and reference-table copybooks) in read-only `shenismyname/aws-mainframe-modernization-carddemo/app/cpy/`.
- [ ] 1.2 Enumerate all sample data files in read-only `shenismyname/aws-mainframe-modernization-carddemo/app/data/` and map each dataset to its copybook and owning microservice database.

## 2. Copybook Mapping Documentation

- [ ] 2.1 Document exact byte offsets, field lengths, and target PostgreSQL columns for each copybook in `migration/etl/`.
- [ ] 2.2 Document signed zoned-decimal (`PIC S9(x)V99`) overpunch decoding, unsigned integer (`PIC 9(n)`), and space-padded string (`PIC X(n)`) conversion rules per `docs/migration-plan.md` Section 4.
- [ ] 2.3 Document date/timestamp parsing formats and `CBEXPORT` record discriminator values in `migration/etl/`.

## 3. Parser Framework

- [ ] 3.1 Scaffold the `migration/etl/` loader project/CLI and implement a streaming fixed-width record reader with byte/character offset slicing.
- [ ] 3.2 Implement reusable COBOL `PIC` conversion helpers (signed zoned decimal, integer/bigint, trimmed strings, dates/timestamps).
- [ ] 3.3 Implement record validation and structured parse error reporting (source file, line number, field name, raw slice).

## 4. Entity Parsers

- [ ] 4.1 Implement fixed-width parser for customers (`CUSTREC.cpy` / `CVEXPORT*`).
- [ ] 4.2 Implement fixed-width parser for accounts (`CVACT01Y.cpy` / `CVEXPORT*`).
- [ ] 4.3 Implement fixed-width parser for cards (`CVACT02Y.cpy` / `CVEXPORT*`).
- [ ] 4.4 Implement fixed-width parser for card cross-references (`CVACT03Y.cpy` / `CVEXPORT*`).
- [ ] 4.5 Implement fixed-width parser for transactions (`CVTRA05Y.cpy` / `CVEXPORT*`).
- [ ] 4.6 Implement fixed-width parser for transaction category balances (`CVTRA01Y.cpy`).
- [ ] 4.7 Implement fixed-width parsers for reference tables (transaction types, transaction categories, and disclosure groups).
- [ ] 4.8 Implement fixed-width parser for security users (`CSUSR01Y.cpy`).

## 5. Per-Service Loaders

- [ ] 5.1 Implement Identity DB loader targeting `carddemo_identity` (`users` table with compliant password hashing/bootstrap handling).
- [ ] 5.2 Implement Account DB loader targeting `carddemo_account` (`customers` and `accounts` tables).
- [ ] 5.3 Implement Card DB loader targeting `carddemo_card` (`cards` and `card_xref` tables).
- [ ] 5.4 Implement Transaction DB loader targeting `carddemo_transaction` (`transactions`, `tran_cat_bal`, `tran_types`, and `tran_categories` tables).
- [ ] 5.5 Implement Payment DB loader targeting `carddemo_payment` (account projection/reference data if applicable).
- [ ] 5.6 Implement Reporting DB loader targeting `carddemo_reporting` (`dim_customer`, `dim_account`, `dim_card`, `dim_user`, and `fact_transactions` read models).

## 6. Projection Synchronization

- [ ] 6.1 Choose and document the projection synchronization strategy in `migration/etl/README.md` (either outbox/domain-event replay or direct projection population consistent with `CardDemo.Contracts` event contracts).
- [ ] 6.2 Implement the selected projection synchronization path so service projections (`card_projection`, `account_projection`, and Reporting read models) stay consistent with owning-service data and event contracts.

## 7. Idempotency

- [ ] 7.1 Implement `ON CONFLICT` upsert semantics in every per-service loader so re-running against the same input updates cleanly without duplicate-key failures.
- [ ] 7.2 Implement PostgreSQL sequence synchronization (`setval`) after each load so subsequent API inserts do not collide with migrated IDs.
- [ ] 7.3 Implement rerun safety verification (transactional load boundaries and post-load row-count checks) confirming repeated runs are idempotent.

## 8. Tests

- [ ] 8.1 Add unit tests with copybook fixtures validating field offsets, trimming, dates/timestamps, and `CBEXPORT` record discriminators across all entity parsers.
- [ ] 8.2 Add unit tests covering positive, zero, and negative signed zoned-decimal (`PIC S9(x)V99`) decoding edge cases.
- [ ] 8.3 Add integration tests loading sample `app/data/` datasets from the read-only legacy repo into target service databases.
- [ ] 8.4 Add integration tests executing the ETL loader twice against identical inputs to verify duplicate prevention and sequence synchronization.

## 9. Verification

- [ ] 9.1 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln` and verify all tests pass.
- [ ] 9.2 Verify via `git status` in `shenismyname/aws-mainframe-modernization-carddemo` that zero writes or modifications occurred in the legacy repo.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase9-etl`._
