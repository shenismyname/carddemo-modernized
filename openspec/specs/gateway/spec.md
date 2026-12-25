# Gateway Specification

## Purpose

Defines the shipped YARP reverse-proxy routing, health check, and local JWT/Redis authentication configuration of `CardDemo.Gateway` as the single HTTP entry point for the Angular SPA.

## Requirements

### Requirement: YARP Reverse Proxy Routing
`CardDemo.Gateway` SHALL listen on `http://localhost:5000` (configurable via `Urls`), expose `GET /health`, and load YARP `ReverseProxy` routes and clusters forwarding `/api/auth/*` and `/api/users/*` to `identity` (`:5001`), `/api/accounts/*` and `/api/customers/*` to `account` (`:5002`), `/api/cards/*` to `card` (`:5003`), `/api/transactions/*` to `transaction` (`:5004`), `/api/payments/*` to `payment` (`:5005`), and `/api/reports/*` and `/api/statements/*` to `reporting` (`:5006`).

#### Scenario: Forward API request to matching microservice cluster
- **WHEN** a client sends a request to `/api/accounts/123` through `CardDemo.Gateway`
- **THEN** YARP proxies the request to the `account` cluster destination (`http://localhost:5002`)

#### Scenario: Health check endpoint responds
- **WHEN** a client sends `GET /health` to `CardDemo.Gateway`
- **THEN** the gateway responds with `200 OK`

### Requirement: Local JWT Validation and Redis Revocation Support
When `ConnectionStrings:Redis` is configured, `CardDemo.Gateway` SHALL register `AddCardDemoRedisCache`. When `Jwt:SigningKey` is configured, `CardDemo.Gateway` SHALL register `AddCardDemoJwtAuth` and enable authentication and authorization middleware to validate JWT signatures and Redis revocation (`auth:revoked:{userId}`) locally without synchronous calls to `CardDemo.Identity.Api`.

#### Scenario: Gateway starts with JWT and Redis configured
- **WHEN** `CardDemo.Gateway` starts with `Jwt:SigningKey` (>= 32 chars) and `ConnectionStrings:Redis`
- **THEN** authentication and authorization middleware are active and validate bearer tokens locally with Redis revocation checks
