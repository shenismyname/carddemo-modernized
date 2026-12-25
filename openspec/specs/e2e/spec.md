# e2e Specification

## Purpose

Defines the end-to-end docker-compose verification suite (integration tests and curl scripts) validating the asynchronous event-driven flow across all CardDemo microservices and `CardDemo.Gateway`, referencing `docs/migration-plan.md` Sections 3 and 9.

## Requirements

### Requirement: End-to-End Event-Driven Lifecycle Verification
The E2E verification suite SHALL execute against live `deploy/docker-compose.yml` infrastructure (PostgreSQL, RabbitMQ, Redis) and `CardDemo.Gateway`, verifying the full chain: sign-in → create account → create card/xref → async projection sync → post transaction → async balance update → bill payment → async balance reduction → transaction report query.

#### Scenario: Full lifecycle propagates asynchronously across all services
- **WHEN** the E2E suite creates an account, issues a card with xref, posts a transaction, and pays the bill through `CardDemo.Gateway`
- **THEN** RabbitMQ outbox/inbox delivery updates projections, `Account.curr_bal`, and `Reporting` read models within bounded polling timeouts

### Requirement: Reproducible Curl Smoke Script
The repository SHALL include a reproducible `curl` smoke-test script targeting `CardDemo.Gateway` (`http://localhost:5000`) that exits non-zero if any HTTP status or eventual-consistency assertion fails, without embedding hardcoded secrets.

#### Scenario: Curl script validates live gateway flow
- **WHEN** a developer runs the E2E `curl` script against running local services with credentials from environment variables
- **THEN** every step succeeds and the script exits with code `0`
