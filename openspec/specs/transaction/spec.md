# Transaction Specification

## Purpose

Defines the shipped transaction listing, viewing, posting, category-balance tracking, reference-data management, card projection consumers, and `transaction.posted` outbox publishing of `CardDemo.Transaction.Api` (legacy `COTRN00C`–`COTRN02C`, `CBTRN01C`).

## Requirements

### Requirement: Transaction Schema and Reference Data Seeding
`CardDemo.Transaction.Api` SHALL own `transactions` (PK `tran_id` varchar(16), sequence `transactions_tran_id_seq` zero-padded to 16 digits), `tran_cat_bal` (PK `(acct_id, type_cd, cat_cd)`), `tran_types`, `tran_categories` (FK to `tran_types`), and `card_projection` (PK `card_num`, indexed `acct_id`) plus `outbox`/`inbox`. Startup SHALL run migrations and idempotently seed 7 default types (`01`–`07`) and 18 categories.

#### Scenario: Startup seeds default types and categories idempotently
- **WHEN** `TransactionDbInitializer.InitializeAsync` runs against a newly migrated or already seeded database
- **THEN** all 7 default `tran_types` and 18 `tran_categories` exist without duplicating existing rows

### Requirement: Transaction Listing, Viewing, and Category Balances
`GET /api/transactions` (`AuthenticatedUser`) SHALL return paginated transactions (`page`, `pageSize` default 20/max 100) filtered by `tranId` prefix, `cardNum`, `acctId` (via `card_projection`), `typeCd`, `catCd`, and `from`/`to` (`orig_ts`), ordered by `tran_id`. `GET /api/transactions/{tranId}` SHALL enrich with projected `acctId` and cached descriptions. `GET /api/transactions/category-balances` SHALL filter `tran_cat_bal` by `acctId`, `typeCd`, and `catCd`.

#### Scenario: Filter transactions by account ID via local projection
- **WHEN** a caller requests `GET /api/transactions?acctId={id}`
- **THEN** the service resolves card numbers from local `card_projection` and returns matching transactions or an empty page if no cards match

### Requirement: Transaction Posting and Outbox Event
`POST /api/transactions` (`AuthenticatedUser`) SHALL validate input, resolve `(cardNum, acctId)` exclusively from `card_projection`, verify `typeCd` and `(typeCd, catCd)` via cached reference lookup, allocate a 16-digit `tranId` if omitted (`409` on duplicate), and in one DB transaction insert `transactions`, atomically upsert `tran_cat_bal`, and enqueue `transaction.posted`.

#### Scenario: Post valid transaction updates category balance and enqueues event
- **WHEN** an authenticated caller sends a valid `POST /api/transactions` for a card present in `card_projection`
- **THEN** the transaction is inserted, `tran_cat_bal` is atomically incremented by `amt`, `transaction.posted` is enqueued in `outbox`, and `201 Created` is returned

#### Scenario: Reject unknown card or mismatched account
- **WHEN** a caller posts a transaction referencing a `cardNum` absent from `card_projection` or an `acctId` that disagrees with the projected card
- **THEN** the service returns `400 Bad Request` validation problem details

### Requirement: Transaction Reference Data API and Caching
`CardDemo.Transaction.Api` SHALL expose `/api/transactions/types`, `/api/transactions/types/{typeCd}`, `/api/transactions/categories`, `/api/transactions/types/{typeCd}/categories`, and `/api/transactions/types/{typeCd}/categories/{catCd:int}` for `AuthenticatedUser` reads (1-hour Redis cache under `CacheKeys.TranType`/`TranCat`), and `AdminOnly` `PUT` upserts that evict the cache key.

#### Scenario: Admin upserts transaction category and invalidates cache
- **WHEN** an admin sends `PUT /api/transactions/types/{typeCd}/categories/{catCd}` for an existing `typeCd`
- **THEN** the category is inserted (`201`) or updated (`200`) and `trancat:{typeCd}:{catCd}` is evicted from Redis

### Requirement: Card Projection Consumers
`CardDemo.Transaction.Api` SHALL register inbox-deduplicated `CardUpsertedConsumer` (`card.card.upserted`) and `CardXrefUpsertedConsumer` (`card.xref.upserted`) to maintain `card_projection` (`card_num`, `acct_id`, `cust_id`).

#### Scenario: Card xref enriches existing card projection
- **WHEN** `CardUpsertedConsumer` creates a `card_projection` row and `CardXrefUpsertedConsumer` later consumes `card.xref.upserted` for the same `cardNum`
- **THEN** `card_projection.cust_id` and `acct_id` are updated in place while skipping duplicate `EventId` deliveries
