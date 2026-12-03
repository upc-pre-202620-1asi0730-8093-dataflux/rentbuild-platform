# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Cortex.Mediator publishes domain events to their handlers inside the command transaction.
- PostgreSQL as an optional database provider (`Database__Provider=Postgres`).

### Changed
- Local development and the Render blueprint use PostgreSQL instead of SQLite.
- The OpenAPI document declares the status codes of each endpoint and uses the scheme forwarded by the hosting proxy.
- Repository listings are ordered by identifier on every database provider.

### Removed
- Swagger UI. Scalar at `/scalar/v1` is the interactive API reference.

## [1.0.0]

### Added
- Shared bounded context: aggregate roots with domain events, a global exception handler with RFC 9457 problem details, the current actor from the JWT, and EF Core persistence with SQLite for development and MySQL for containers.
- IAM bounded context: sign-up for rental and construction companies, sign-in with JWT, current user, password recovery and reset, and optional email verification.
- Profiles bounded context: company profiles created at sign-up, with private reading and updating by their owner.
- Inventory bounded context: equipment registration, listing, update and deletion, categories, availability for a period, reservations and operational status.
- Rentals bounded context: rental requests, rescheduling of pending requests, approval and rejection, rentals created by approval, deliveries, returns and a location lookup for rental participants.
- Maintenance bounded context: scheduled and registered maintenance, incidents that can block rentals, controlled reactivation and the equipment history.
- Subscriptions bounded context: plans, subscriptions, plan changes, cancellation and a Stripe test checkout.
- Notifications from the six contexts with private inboxes, localized messages and read acknowledgements, plus optional email delivery through SMTP or SendGrid.
- API documentation with OpenAPI, Swagger UI and Scalar.
- Unit, architecture and integration tests with xUnit.
- Docker image and Compose files with MySQL, and a Render blueprint.
