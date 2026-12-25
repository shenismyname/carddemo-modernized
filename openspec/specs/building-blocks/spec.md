# Building Blocks Specification

## Purpose

Defines the shared infrastructure conventions in `CardDemo.BuildingBlocks` and `CardDemo.Contracts` used by all CardDemo microservices for transactional outbox publishing, idempotent inbox deduplication, RabbitMQ/MassTransit messaging, Redis cache-aside access, and local JWT validation with token revocation.

## Requirements

### Requirement: Event Envelope and Registry
All domain events in `CardDemo.Contracts` SHALL implement `IEvent` (via `EventBase`) with `EventId` (GUID), `OccurredAt` (UTC timestamp), and `Version` (int defaulting to `1`), and MUST declare `[EventType("<domain>.<entity>.<past-tense>")]` so `EventTypeRegistry` maps between CLR types and wire names.

#### Scenario: Resolve registered event type
- **WHEN** `EventTypeRegistry.GetEventTypeName(type)` or `EventTypeRegistry.Resolve(eventTypeName)` is called for an `IEvent` decorated with `[EventType]`
- **THEN** the registry returns the exact wire event name or CLR type

#### Scenario: Reject unregistered event type
- **WHEN** `EventTypeRegistry.GetEventTypeName(type)` is called for a type without `[EventType]` or `Resolve` is called with an unknown name
- **THEN** an `InvalidOperationException` is thrown

### Requirement: Transactional Outbox Pattern
Each service `DbContext` implementing `IMessagingDbContext` SHALL configure the `outbox` table (`id`, `event_type`, `payload` as `jsonb` on PostgreSQL, `occurred_at`, `published_at` indexed) via `ConfigureOutboxAndInbox`, enqueue events via `dbContext.EnqueueOutbox(@event)` in the same DB transaction as state writes, and publish pending rows via `OutboxPublisherService<TDbContext>`.

#### Scenario: Enqueue and publish outbox batch
- **WHEN** a service enqueues an event via `EnqueueOutbox`, commits `SaveChangesAsync`, and `OutboxPublisherService` polls pending rows (`published_at IS NULL`, ordered by `occurred_at`, default `BatchSize` 50, `PollInterval` 2s)
- **THEN** each row is deserialized via `EventTypeRegistry.Resolve` using `JsonSerializerDefaults.Web`, published to `IPublishEndpoint`, and stamped with `published_at`

### Requirement: Idempotent Inbox Deduplication
Each service `DbContext` implementing `IMessagingDbContext` SHALL configure the `inbox` table (`event_id` PK, `processed_at`) and deduplicate incoming events via `IInboxStore.TryRecordAsync(eventId)` (`EfInboxStore<TDbContext>`).

#### Scenario: First delivery of an event
- **WHEN** `TryRecordAsync(eventId)` is called for an `eventId` not yet in `inbox`
- **THEN** a row is inserted with `processed_at = UtcNow` and `TryRecordAsync` returns `true`

#### Scenario: Duplicate or concurrent redelivery
- **WHEN** `TryRecordAsync(eventId)` is called for an `eventId` already in `inbox` or hitting a PK `DbUpdateException` race
- **THEN** `TryRecordAsync` returns `false` so the consumer skips reprocessing

### Requirement: MassTransit and RabbitMQ Transport Conventions
`AddCardDemoMessaging` SHALL configure MassTransit over RabbitMQ (`RabbitMq` config section) with kebab-case endpoint names, `EventEntityNameFormatter` naming exchanges from `[EventType]`, and exponential message retry (5 retries, 200ms–10s, 500ms delta).

#### Scenario: Format exchange name for domain event
- **WHEN** a concrete `IEvent` type is published or consumed through MassTransit
- **THEN** its RabbitMQ exchange name is formatted using `EventTypeRegistry.GetEventTypeName`

### Requirement: Redis Cache-Aside and Standardized Cache Keys
`AddCardDemoRedisCache` SHALL register `StackExchangeRedisCache` with instance prefix `carddemo:` and `ICacheService` (`RedisCacheService`, default TTL 15 minutes, `JsonSerializerDefaults.Web`). Services MUST build cache keys exclusively via `CacheKeys`.

#### Scenario: Cache-aside read and write
- **WHEN** `ICacheService.GetOrSetAsync` is called with a `CacheKeys` key
- **THEN** it returns the cached value on hit, or invokes the factory on miss and caches non-null results

#### Scenario: Standard cache key formats
- **WHEN** callers construct keys using `CacheKeys`
- **THEN** keys follow `trantype:{typeCd}`, `trancat:{typeCd}:{catCd}`, `acct:{acctId}`, `card:{cardNum}`, `xref:{cardNum}`, `menu:{role}`, and `auth:revoked:{USERID}`

### Requirement: Local JWT Validation and Authorization Policies
`AddCardDemoJwtAuth` SHALL validate HMAC-SHA256 JWT bearer tokens locally (requiring `Jwt:SigningKey` >= 32 chars, validating issuer, audience, signing key, and lifetime with 30s skew) and register `AdminOnly` and `AuthenticatedUser` policies.

#### Scenario: Reject short or missing signing key
- **WHEN** `AddCardDemoJwtAuth` is invoked with `Jwt:SigningKey` shorter than 32 characters
- **THEN** startup fails with `InvalidOperationException`

### Requirement: Redis Access-Token Revocation
`AddCardDemoJwtAuth` SHALL check `ITokenRevocationStore` (`RedisTokenRevocationStore`, TTL `AccessTokenMinutes + 2` minutes) in `OnTokenValidated` and reject tokens whose `iat_ms` (or `iat`) is at or before the stored `auth:revoked:{userId}` timestamp.

#### Scenario: Reject revoked access token
- **WHEN** a valid JWT is presented for a user whose `auth:revoked:{userId}` timestamp in Redis is `>=` the token's issued-at timestamp
- **THEN** `OnTokenValidated` fails authentication with `"Token has been revoked."`
