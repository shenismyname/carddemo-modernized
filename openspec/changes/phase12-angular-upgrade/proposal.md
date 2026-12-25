# Proposal

## Why

`src/web/` currently runs on Angular 19 (`@angular/core ^19.2.0`). Phase 12 upgrades the SPA to the latest supported Angular LTS major version using `ng update` and resolves transitive `npm audit` advisories per `docs/migration-plan.md` Section 9.

**Sequencing note**: This change SHOULD land before `phase10-angular-screens` where feasible so all new Phase 10 screens are built directly on the upgraded Angular LTS major without needing a second migration pass.

## What Changes

- Run `ng update` step-by-step across major versions in `src/web/` from Angular 19 to the latest supported Angular LTS major version (along with compatible TypeScript, RxJS, and Angular CLI/build packages).
- Update any deprecated Angular APIs, builder configs, or test runner configs required by the target LTS major.
- Resolve high/moderate transitive `npm audit` advisories in `src/web/package-lock.json`.
- Verify `npm run build` and `npx ng test --watch=false --browsers=ChromeHeadless` pass cleanly in local and CI (`.github/workflows/ci.yml`).

## Capabilities

### New Capabilities
<!-- None -->

### Modified Capabilities
- `web`: Upgrade the Angular SPA runtime and toolchain in `src/web/` from Angular 19 to the latest supported Angular LTS major version with clean `npm audit` status.

## Impact

- `src/web/package.json`, `src/web/package-lock.json`, `src/web/angular.json`, `src/web/tsconfig*.json`
- `src/web/src/` (any automated `ng update` schematic migrations)
- `.github/workflows/ci.yml` (Node.js version if required by the target Angular LTS major)
