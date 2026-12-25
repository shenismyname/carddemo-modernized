# Tasks

## 1. Angular Major Upgrade

- [ ] 1.1 Check the latest supported Angular LTS major version and Node.js compatibility matrix against `.github/workflows/ci.yml`.
- [ ] 1.2 Run `npx ng update @angular/core @angular/cli` major-by-major in `src/web/` from Angular 19 to the target LTS major, committing clean schematic migrations.
- [ ] 1.3 Update `src/web/` TypeScript, Karma/test tooling, and any deprecated Angular APIs flagged by the upgrade.

## 2. Security Audit and Verification

- [ ] 2.1 Run `npm audit` in `src/web/` and resolve high/moderate advisories via compatible upgrades or lockfile refreshes.
- [ ] 2.2 Verify `(cd src/web && npm run build && npx ng test --watch=false --browsers=ChromeHeadless)` passes with zero errors.
- [ ] 2.3 Update Node.js version in `.github/workflows/ci.yml` and `docs/migration-plan.md` / `README.md` if needed.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase12-angular-upgrade`._
