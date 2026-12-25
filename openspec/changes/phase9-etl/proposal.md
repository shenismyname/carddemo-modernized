# Proposal

## Why

Phase 9 builds the `migration/etl/` loaders to migrate legacy AWS CardDemo flat-file datasets (`CBEXPORT` exports and ASCII sample files) from the read-only reference repo `shenismyname/aws-mainframe-modernization-carddemo` (`app/cpy/CVEXPORT*`, `app/data/`) into each microservice's PostgreSQL database per `docs/migration-plan.md` Sections 4, 8, and 9.

## What Changes

- Implement `migration/etl/` flat-file parsers matching legacy COBOL copybook layouts (`CVEXPORT*`, `CUSTREC.cpy`, `CVACT01Y.cpy`–`CVACT03Y.cpy`, `CVTRA01Y.cpy`, `CVTRA05Y.cpy`, `CSUSR01Y.cpy`) with COBOL `PIC` type conversions per `docs/migration-plan.md` Section 4.
- Load parsed records idempotently into each service's own PostgreSQL database (`carddemo_identity`, `carddemo_account`, `carddemo_card`, `carddemo_transaction`, `carddemo_payment`, `carddemo_reporting`), respecting database-per-service ownership and seeding/replaying projections cleanly.
- Add automated ETL parser and loader tests using sample data from the read-only legacy repo (without modifying the legacy repo).

## Capabilities

### New Capabilities
- `etl`: Fixed-width COBOL copybook flat-file parsers and idempotent per-service PostgreSQL loaders under `migration/etl/`.

### Modified Capabilities
<!-- None -->

## Impact

- `migration/etl/` (new loader project/scripts and README)
- `tests/` (ETL parser and idempotent load tests)
- Read-only reference to `shenismyname/aws-mainframe-modernization-carddemo` (`app/cpy/`, `app/data/`)
