# Spec Delta

## MODIFIED Requirements

### Requirement: Gateway Proxy and Standalone Angular Architecture
`src/web/` SHALL run on the latest supported Angular LTS major version (upgraded via `ng update` from Angular 19) using standalone components, signals, and reactive forms, with zero unresolved high/critical `npm audit` advisories, proxying `/api` requests to `http://localhost:5000` (`CardDemo.Gateway`) via `src/web/proxy.conf.json`.

#### Scenario: API calls route through gateway
- **WHEN** the Angular SPA issues HTTP requests to `/api/*` in local development
- **THEN** the dev proxy forwards them to `http://localhost:5000`

#### Scenario: Production build and unit tests pass on upgraded Angular LTS
- **WHEN** `npm run build` and `npx ng test --watch=false --browsers=ChromeHeadless` are executed in `src/web/`
- **THEN** both succeed with zero errors on the upgraded Angular LTS toolchain

#### Scenario: Dependency audit is clean
- **WHEN** `npm audit` is executed in `src/web/`
- **THEN** no unresolved high or critical advisories remain
