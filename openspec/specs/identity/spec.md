# Identity Specification

## Purpose

Defines the shipped authentication, token lifecycle, lockout protection, role menu, and administrator user-management behaviors of `CardDemo.Identity.Api` (legacy `COSGN00C`, `COADM01`, `COMEN01`, `COUSR00C`–`COUSR03C`).

## Requirements

### Requirement: User and Refresh Token Persistence
`CardDemo.Identity.Api` SHALL persist users in `users` (`user_id` varchar(8) PK, `first_name` varchar(20), `last_name` varchar(20), `password_hash` varchar(256), `user_type` char(1), lockout fields) and SHA-256 hashed tokens in `refresh_tokens` (`id`, `user_id` FK cascade, unique `token_hash`, `revoked_at` concurrency token, `replaced_by_token_hash`), applying EF migrations on startup.

#### Scenario: Migrations run on startup
- **WHEN** `IdentityDbInitializer.InitializeAsync` executes against a relational database
- **THEN** pending EF migrations are applied before serving requests

### Requirement: Bootstrap Admin Seeding
On startup, when `Identity:BootstrapAdmin:UserId` (<= 8 ASCII alphanumeric/`_`/`-`) and `Password` are configured and no admin (`user_type = 'A'`) exists, `IdentityDbInitializer` SHALL seed an admin user (default name `"System" "Admin"`) and enqueue `identity.user.created`.

#### Scenario: Seed bootstrap admin on empty database
- **WHEN** the service starts with valid bootstrap admin config and no admin user exists in `users`
- **THEN** an admin user (`user_type = 'A'`) is inserted and `identity.user.created` is enqueued to `outbox`

#### Scenario: Skip bootstrap admin when an admin exists
- **WHEN** the service starts and at least one `user_type = 'A'` user already exists
- **THEN** no duplicate bootstrap admin is created

### Requirement: Sign-In and Login Rate Limiting
`POST /api/auth/login` (anonymous, per-IP fixed-window rate limit policy `"login"`, default 30 requests / 60s) SHALL authenticate `userId` (trimmed, uppercased) and `password` via `IPasswordHasher<User>`, reset lockout state on success, and return a short-lived HMAC-SHA256 JWT (default 15m), a 32-byte URL-safe refresh token (default 7d), and `UserProfileDto`.

#### Scenario: Successful sign-in
- **WHEN** a client sends `POST /api/auth/login` with valid credentials for an unlocked user
- **THEN** the service returns `200 OK` with `accessToken`, `refreshToken`, expiration timestamps, and `user` profile with role `Admin` (`'A'`) or `User` (`'U'`)

#### Scenario: Per-IP login rate limit exceeded
- **WHEN** a client IP exceeds `Identity:LoginRateLimit:PermitLimit` within `WindowSeconds` on `POST /api/auth/login`
- **THEN** the service returns `429 Too Many Requests` with a JSON error message

### Requirement: Refresh Token Rotation and Logout
`POST /api/auth/refresh` SHALL rotate active refresh tokens atomically (setting `revoked_at` and `replaced_by_token_hash`) and reject missing, expired, revoked, or concurrently rotated tokens with `401 Unauthorized`. `POST /api/auth/logout` SHALL revoke the supplied refresh token if active and return `204 No Content`.

#### Scenario: Refresh token rotation
- **WHEN** a client sends `POST /api/auth/refresh` with an active refresh token
- **THEN** the previous refresh token is revoked with `replaced_by_token_hash` and a new access/refresh token pair is returned

### Requirement: Progressive Backoff, Permanent Lockout, and Sole-Admin Safeguard
On failed password verification, `LoginLockoutPolicy` SHALL allow 3 failures (`401`), then enforce temporary backoff stages of `1h`, `3h`, and `6h` (`429` with `Retry-After`). A failure after the 6h stage SHALL permanently lock the user (`423 Locked`) and revoke active refresh and Redis access tokens, except for the last remaining unlocked admin who stays capped at 6h backoff (`429`).

#### Scenario: Progressive backoff after 3 failures
- **WHEN** a user submits a 4th consecutive invalid password
- **THEN** `lockout_stage` becomes 1, `lockout_until` is set to `now + 1h`, and `429 Too Many Requests` with `Retry-After` is returned

#### Scenario: Permanent lockout after 6-hour stage
- **WHEN** a non-sole-admin user fails sign-in after `lockout_stage` reached 3
- **THEN** `is_locked` becomes `true`, active refresh tokens and Redis access tokens are revoked, and `423 Locked` is returned

#### Scenario: Sole-admin safeguard prevents permanent lockout
- **WHEN** the last remaining unlocked admin (`user_type = 'A'`) fails sign-in after the 6-hour stage
- **THEN** `is_locked` remains `false`, `lockout_until` is set to `now + 6h`, and `429 Too Many Requests` is returned

### Requirement: Authenticated Profile and Role Menus
`GET /api/auth/me` (`AuthenticatedUser`) SHALL return the current user's profile (`404` if missing). `GET /api/auth/menu` (`AuthenticatedUser`, optional `?role=Admin|User`) SHALL return the role menu (`COADM01` or `COMEN01`) cached under `CacheKeys.Menu(role)` for 1 hour, and MUST return `403 Forbidden` when a non-admin requests `role=Admin`.

#### Scenario: Non-admin requests admin menu
- **WHEN** a `User`-role caller requests `GET /api/auth/menu?role=Admin`
- **THEN** the service responds with `403 Forbidden`

#### Scenario: Admin requests default menu
- **WHEN** an `Admin`-role caller requests `GET /api/auth/menu` without a `role` query parameter
- **THEN** the service returns `200 OK` with the `COADM01` admin menu

### Requirement: Admin User Read and Create API
`/api/users` (`AdminOnly`) SHALL support `GET /api/users` (paginated `page`/`pageSize` default 10, max 100, optional case-insensitive `search`), `GET /api/users/{userId}` (`404` if missing), and `POST /api/users` validating `userId` (<= 8 chars, unique or `409`), `password` (1–64), names (1–20), and `userType` (`'A'`/`'U'`), enqueuing `identity.user.created`.

#### Scenario: Create user enqueues outbox event
- **WHEN** an admin submits a valid `POST /api/users` request for a new `userId`
- **THEN** the user is saved with a hashed password, `identity.user.created` is enqueued in the same transaction, and `201 Created` is returned

### Requirement: Admin User Update, Unlock, and Delete API
`PUT /api/users/{userId}` (`AdminOnly`) SHALL update profile/role/optional password (clearing lockout on password change), block demoting the last admin (`400`), revoke refresh and Redis tokens on role/password change, and enqueue `identity.user.updated`. `POST /api/users/{userId}/unlock` SHALL reset lockout (`204`). `DELETE /api/users/{userId}` SHALL block deleting the last admin (`400`), revoke tokens, and enqueue `identity.user.deleted`.

#### Scenario: Prevent demoting or deleting last admin
- **WHEN** an admin attempts to demote or delete the only `'A'` user
- **THEN** the service rejects the request with `400 Bad Request`

#### Scenario: Role or password change revokes tokens
- **WHEN** an admin updates a user's `userType` or `password` via `PUT /api/users/{userId}`
- **THEN** active refresh tokens are revoked in PostgreSQL and `auth:revoked:{userId}` is written in Redis
