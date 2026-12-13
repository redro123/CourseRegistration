# Database Design (Production Target)

## Tables
- CourseOffering(OfferingId PK, CourseCode, Capacity, Version)
- Learner(LearnerId PK, Name)
- Registration(RegistrationId PK, OfferingId FK, LearnerId FK, Status, IsActive, WaitlistSequence NULL, CreatedAt, UpdatedAt, Version)

## Constraints and indexes (SQL Server-oriented)
- Capacity > 0.
- `IsActive` is true for Enrolled and Waitlisted, false for Dropped.
- Unique filtered index on (OfferingId, LearnerId) WHERE IsActive = 1. This prevents two active registrations across either active status.
- Unique filtered index on (OfferingId, WaitlistSequence) WHERE Status = 'Waitlisted'. This gives deterministic unique queue positions.
- Foreign keys from Registration to CourseOffering and Learner.
- Index (OfferingId, Status) for enrolled counts.

## Lifecycle
A dropped registration remains as history with IsActive = 0. A later enrollment creates a new registration row. The active-registration unique index prevents concurrent active duplicates.

## Transaction boundary
Enrollment's capacity check and insert run in one transaction while the offering row is locked (or protected by an equivalent concurrency strategy). Drop, marking the registration dropped, selecting the earliest eligible waiter and promoting that learner run in one transaction. Roll back on failure.
