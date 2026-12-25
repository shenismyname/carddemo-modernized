# Proposal

## Why

Phase 11 validates the full event-driven CardDemo system end-to-end against real PostgreSQL, RabbitMQ, and Redis containers from `deploy/docker-compose.yml` (without `.NET Aspire`), verifying asynchronous projections, outbox/inbox delivery, balance updates, bill payments, and reporting per `docs/migration-plan.md` Section 9.

## What Changes

- Add automated E2E integration tests (under `tests/`) exercising the full cross-service flow through `CardDemo.Gateway`: authenticate → create customer & account → create card & xref → verify `account_projection` and `card_projection` → post transaction → verify Account balance update → submit bill payment → verify balance reduction and Reporting `GET /api/reports/transactions` output.
- Add reproducible `curl` smoke-test scripts (e.g. under `scripts/` or `deploy/`) that run against local `docker-compose` infrastructure and running services.
- Document how to run the E2E suite locally and in CI.

## Capabilities

### New Capabilities
- `e2e`: End-to-end docker-compose verification suite (integration tests and curl scripts) validating the full event-driven lifecycle across all services and the YARP gateway.

### Modified Capabilities
<!-- None -->

## Impact

- `tests/` (new E2E test project or suite)
- `scripts/` or `deploy/` (reproducible curl verification scripts)
- `deploy/docker-compose.yml` (if service profiles or healthchecks are extended)
