# Architecture

## Style
Layered modular monolith: API, Application, Domain and Infrastructure projects.

## Project structure
```text
CourseRegistration.Application/
├── Interfaces/
│   ├── IRegistrationApplicationService.cs
│   └── IRegistrationRepository.cs
├── Models/
│   └── RegistrationDtos.cs
└── RegistrationService.cs
```

## Responsibilities
- API: HTTP contracts and response mapping; depends on `IRegistrationApplicationService`, not the concrete service.
- Application: use cases and transaction orchestration; owns inbound application-service and outbound repository interfaces.
- Domain: registration lifecycle and business invariants.
- Infrastructure: in-memory implementation of the application-owned `IRegistrationRepository`.

## Concurrency
The assessment uses a singleton RegistrationService with a SemaphoreSlim protecting state-changing use cases and reads. The same gate covers drop plus waitlist promotion. This serializes operations inside one process; it is not a durable database transaction and does not coordinate multiple instances. A process crash loses the in-memory state.

## Production evolution
Use SQL Server or PostgreSQL. Execute enrollment and drop/promotion in database transactions. Protect capacity decisions with an offering-row lock or an equivalent concurrency strategy. Add unique filtered indexes for active registrations and waitlist sequence.

## CAP
CAP trade-offs apply to distributed systems under network partition. The single-process prototype has no distributed partition scenario. In production, prioritize consistency for enrollment: reject writes when the authoritative database is unavailable rather than risk overbooking.

## Dependency direction
The API calls `IRegistrationApplicationService`; `RegistrationService` implements that interface. The application layer defines `IRegistrationRepository`, and Infrastructure implements it. Domain contains business entities and lifecycle behavior without depending on outer layers. This keeps controllers thin and makes application use cases easier to unit test or replace.


## HTTP contract
The API contract is documented in `docs/openapi.yaml` (OpenAPI 3.0.3). The API controller's `ProducesResponseType` attributes mirror the documented response codes and schemas. Keep the YAML and controller metadata aligned when endpoints or response behavior change.
