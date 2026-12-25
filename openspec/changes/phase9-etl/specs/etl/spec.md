# Spec Delta

## Purpose

Defines the `migration/etl/` CBEXPORT and flat-file parsers and idempotent per-service PostgreSQL loaders migrating legacy CardDemo datasets into modernized databases, referencing `docs/migration-plan.md` Sections 4, 8, and 9.

## ADDED Requirements

### Requirement: Legacy Copybook Flat-File Parsing
`migration/etl/` SHALL parse legacy `CBEXPORT` and `app/data/` flat files using exact field widths and COBOL `PIC` mappings defined in `docs/migration-plan.md` Section 4 (`PIC S9(x)V99` to `decimal`, `PIC X(n)` to `varchar(n)`, `PIC 9(n)` to `bigint`/`int`), reading from `shenismyname/aws-mainframe-modernization-carddemo` strictly read-only.

#### Scenario: Parse signed COBOL decimal and fixed-width fields
- **WHEN** the ETL parser reads a legacy flat-file record containing zoned-decimal signed amounts and space-padded character fields
- **THEN** it decodes exact `decimal` values and trimmed strings matching the target PostgreSQL column types

### Requirement: Idempotent Per-Service Database Loading
`migration/etl/` SHALL load each entity exclusively into its owning PostgreSQL database (`carddemo_identity`, `carddemo_account`, `carddemo_card`, `carddemo_transaction`) using idempotent upsert operations and synchronize PostgreSQL ID sequences after load so subsequent API creates do not collide.

#### Scenario: Re-running ETL loader produces no duplicates
- **WHEN** the ETL loader is executed twice against the same input flat files
- **THEN** row counts remain unchanged and no duplicate primary-key errors occur
