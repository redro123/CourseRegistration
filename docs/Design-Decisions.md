# Design Decisions

| ADR | Decision | Rationale |
|---|---|---|
| 001 | Layered modular monolith | Clear boundaries without distributed complexity |
| 002 | In-memory repository for assessment | Explicitly permitted by assessment |
| 003 | Relational DB for production | ACID transactions, constraints and locking |
| 004 | Single Registration lifecycle entity | Retains history and simplifies active-state checks |
| 005 | Monotonic waitlist sequence | Deterministic FIFO |
| 006 | Atomic drop and promotion | Prevents partially completed workflow |
| 007 | SemaphoreSlim in prototype | Serializes state changes in one process |
| 008 | Consistency-first production writes | Avoids overbooking during database failure |


## Exception and HTTP error handling

Known business failures use explicit application exception types rather than `InvalidOperationException`: `PrerequisiteNotMetException`, `ActiveRegistrationNotFoundException`, and `InvalidRegistrationStateException`. Missing offering and learner records use `OfferingNotFoundException` and `LearnerNotFoundException`. The API maps these to 404, 422, or 409 as appropriate; invalid numeric identifiers map to 400. Unexpected exceptions are not caught by controllers and flow to the ASP.NET Core global exception handler (`AddProblemDetails` + `UseExceptionHandler`), which returns a generic server error rather than exposing implementation details. Cancellation is not translated into a business error.

A drop request distinguishes a nonexistent learner (404) from an existing learner with no active registration (409). Attempting to drop a waitlisted registration is also a 409. These distinctions make the API contract explicit without changing the enrollment, capacity, or FIFO business rules.
