# Card Specification

## Purpose

Defines the shipped credit card and card cross-reference CRUD APIs, Redis caching, outbox event publishing, and local account projection consumer of `CardDemo.Card.Api` (legacy `COCRDLIC`, `COCRDSLC`, `COCRDUPC`).

## Requirements

### Requirement: Card, Xref, and Account Projection Persistence
`CardDemo.Card.Api` SHALL own `cards` (PK `card_num` varchar(16), indexed `acct_id`), `card_xref` (PK/FK `card_num` cascade delete from `cards`, indexed `cust_id` and `acct_id`), and `account_projection` (PK `acct_id`, `status`, `group_id`, `last_event_occurred_at`) alongside `outbox`/`inbox`, applying EF migrations on startup.

#### Scenario: Deleting a card cascades to card_xref
- **WHEN** a card is deleted from `cards`
- **THEN** any associated `card_xref` row for that `card_num` is also removed

### Requirement: Card Read and List API
`GET /api/cards` (`AuthenticatedUser`) SHALL return paginated cards (`page`, `pageSize` default 20/max 100) with optional `acctId` (1–11 digit non-zero), `cardNum` (16-digit non-zero), and `status` filters. `GET /api/cards/{cardNum}` SHALL validate 16-digit `cardNum` and read through Redis cache key `CacheKeys.Card(cardNum)` (`404` when missing).

#### Scenario: Reject invalid card number format
- **WHEN** a caller requests `GET /api/cards/{cardNum}` with a `cardNum` that is not a non-zero 16-digit number
- **THEN** the service returns `400 Bad Request` validation problem details

### Requirement: Card Write API and Event Publishing
`POST /api/cards` (`AuthenticatedUser`) SHALL reject duplicate `cardNum` (`409`), persist the card, enqueue `card.card.upserted`, optionally insert `card_xref` and enqueue `card.xref.upserted` when `custId` is provided, and evict cache keys. `PUT /api/cards/{cardNum}` SHALL update card attributes, enqueue `card.card.upserted`, and evict `card:{cardNum}`. `DELETE /api/cards/{cardNum}` (`AdminOnly`) SHALL remove card and xref and evict both cache keys.

#### Scenario: Create card with customer ID creates xref and enqueues both events
- **WHEN** an authenticated caller sends a valid `POST /api/cards` with `custId` provided
- **THEN** both `cards` and `card_xref` rows are inserted, `card.card.upserted` and `card.xref.upserted` are enqueued in the same transaction, and `201 Created` is returned

### Requirement: Card Cross-Reference and Account Projection Endpoints
`GET /api/cards/{cardNum}/xref` SHALL read via `CacheKeys.Xref(cardNum)` (`404` if missing). `PUT /api/cards/{cardNum}/xref` SHALL verify the card exists (`404`) and `request.AcctId == card.AcctId` (`400`), upsert `card_xref`, enqueue `card.xref.upserted`, and evict `xref:{cardNum}`. `GET /api/cards/accounts/{acctId:long}/projection` SHALL return `account_projection` (`404` if missing).

#### Scenario: Reject xref upsert when acctId disagrees with card
- **WHEN** a caller sends `PUT /api/cards/{cardNum}/xref` with an `acctId` different from the card's `acct_id`
- **THEN** the service returns `400 Bad Request` validation problem details without modifying `card_xref`

### Requirement: Account Projection Consumer
`CardDemo.Card.Api` SHALL register inbox-deduplicated `AccountUpsertedConsumer` (`account.account.upserted`) to upsert `account_projection` while ignoring out-of-order events whose `OccurredAt` is earlier than `last_event_occurred_at`.

#### Scenario: Ignore out-of-order account event
- **WHEN** `AccountUpsertedConsumer` receives an `account.account.upserted` event with `OccurredAt` earlier than the stored `last_event_occurred_at`
- **THEN** the inbox records the `EventId` and the newer projection state is preserved unchanged

### Requirement: Card Cache Invalidation Consumers
`CardDemo.Card.Api` SHALL register inbox-deduplicated `CardUpsertedCacheInvalidationConsumer` (`card.card.upserted`) and `CardXrefUpsertedCacheInvalidationConsumer` (`card.xref.upserted`) to evict `CacheKeys.Card(cardNum)` and `CacheKeys.Xref(cardNum)` from Redis.

#### Scenario: Evict card cache on card upsert event
- **WHEN** `CardUpsertedCacheInvalidationConsumer` receives a new `card.card.upserted` event
- **THEN** `card:{cardNum}` is evicted from Redis
