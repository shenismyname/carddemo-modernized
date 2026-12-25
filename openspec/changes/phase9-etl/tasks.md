# Tasks

## 1. Copybook Layout Analysis

- [ ] 1.1 Inspect `app/cpy/CVEXPORT*`, `CUSTREC.cpy`, `CVACT01Y.cpy`–`CVACT03Y.cpy`, `CVTRA01Y.cpy`, `CVTRA05Y.cpy`, `CSUSR01Y.cpy`, and `app/data/` in read-only `shenismyname/aws-mainframe-modernization-carddemo`.
- [ ] 1.2 Document exact field offsets, signed zoned-decimal (`PIC S9(x)V99`) decoding, and date/timestamp parsing rules in `migration/etl/`.

## 2. Parsers and Per-Service Loaders

- [ ] 2.1 Implement fixed-width record parsers for customers, accounts, cards, card cross-references, transactions, category balances, reference tables, and users.
- [ ] 2.2 Implement idempotent PostgreSQL loaders targeting each owning service database (`carddemo_identity`, `carddemo_account`, `carddemo_card`, `carddemo_transaction`) with upsert semantics and sequence synchronization (`setval`).
- [ ] 2.3 Support projection synchronization (either by emitting domain events via outbox or populating projection tables consistently with event contracts).

## 3. Tests and Verification

- [ ] 3.1 Add unit and integration tests validating copybook parsing (including negative zoned decimals) and idempotent re-runs against sample `app/data/` files.
- [ ] 3.2 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln` and verify zero changes to the legacy repo.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase9-etl`._
