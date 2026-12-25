# Tasks

## 1. Version Research

- [ ] 1.1 Identify the latest supported Angular LTS major version and determine the exact major-version upgrade sequence from Angular 19 (`@angular/core ^19.2.0`).
- [ ] 1.2 Document required Node.js, TypeScript, and RxJS version ranges for each major step and the target Angular LTS major against `src/web/package.json` and `.github/workflows/ci.yml`.

## 2. Pre-Upgrade Checks

- [ ] 2.1 Run `npm audit` and `npm outdated` in `src/web/` to capture the baseline dependency advisory and package state.
- [ ] 2.2 Verify CI Node.js version (`.github/workflows/ci.yml`) and local Node.js runtime compatibility with the target Angular LTS major.
- [ ] 2.3 Scan `src/web/src/` and `src/web/angular.json` for deprecated Angular APIs, builders, or configuration options affected by the upgrade.

## 3. Incremental `ng update`

- [ ] 3.1 Upgrade `src/web/` from Angular 19 to Angular 20 via `npx ng update @angular/core@20 @angular/cli@20`, verifying build and headless tests pass before the next major step.
- [ ] 3.2 If the target Angular LTS major is 21 or higher, upgrade `src/web/` one major version at a time (`npx ng update @angular/core@<next-major> @angular/cli@<next-major>`), committing each clean major-version hop and verifying build and headless tests after every step until the target LTS major is reached.

## 4. Tooling Updates

- [ ] 4.1 Update `typescript` and `rxjs` in `src/web/package.json` to versions required by the target Angular LTS major.
- [ ] 4.2 Update Angular CLI and build packages (`@angular/cli`, `@angular-devkit/build-angular` / `@angular/build`, `@angular/compiler-cli`) and align `src/web/angular.json` builder configs.
- [ ] 4.3 Update Karma and Jasmine test tooling (`karma*`, `jasmine-core`, `@types/jasmine`) for compatibility with the upgraded Angular and Node.js versions.

## 5. Code Migrations

- [ ] 5.1 Apply all `ng update` schematics cleanly and review generated changes across `src/web/src/` and `src/web/tsconfig*.json`.
- [ ] 5.2 Resolve any remaining deprecated Angular APIs, strict template/compiler errors, or configuration warnings introduced by the target LTS major.

## 6. Security Remediation

- [ ] 6.1 Run `npm audit` in `src/web/` and resolve all high and critical advisories via compatible dependency upgrades or lockfile refreshes.
- [ ] 6.2 Remediate moderate advisories where compatible upgrades exist, and document any unavoidable accepted moderate findings with rationale if they cannot be resolved without breaking the LTS toolchain.

## 7. CI and Documentation Updates

- [ ] 7.1 Update the Node.js version in `.github/workflows/ci.yml` if required by the upgraded Angular LTS toolchain.
- [ ] 7.2 Update Angular, Node.js, and toolchain version references in `README.md` and `docs/migration-plan.md` if requirements changed.

## 8. Verification

- [ ] 8.1 Run `(cd src/web && npm run build)` and verify the production build passes with zero errors.
- [ ] 8.2 Run `(cd src/web && npx ng test --watch=false --browsers=ChromeHeadless)` and verify all unit tests pass.
- [ ] 8.3 Run `(cd src/web && npm audit)` and verify zero unresolved high or critical advisories remain.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase12-angular-upgrade`._
