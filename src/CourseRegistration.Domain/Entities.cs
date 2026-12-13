namespace CourseRegistration.Domain;

public sealed record CourseOffering(long Id, string CourseCode, int Capacity)
{
    public void Validate()
    {
        if (Capacity <= 0) throw new ArgumentOutOfRangeException(nameof(Capacity), "Capacity must be greater than zero.");
    }
}

public sealed record Learner(long Id, string Name, bool HasPrerequisite);

public sealed class Registration
{
    public long Id { get; init; }
    public long OfferingId { get; init; }
    public long LearnerId { get; init; }
    public RegistrationStatus Status { get; private set; }
    public long? WaitlistSequence { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public Registration(long id, long offeringId, long learnerId, RegistrationStatus status,
        long? waitlistSequence, DateTimeOffset now)
    {
        Id = id; OfferingId = offeringId; LearnerId = learnerId; Status = status;
        WaitlistSequence = waitlistSequence; CreatedAt = now; UpdatedAt = now;
    }

    public void Promote(DateTimeOffset now)
    {
        if (Status != RegistrationStatus.Waitlisted) throw new InvalidOperationException("Only waitlisted registrations can be promoted.");
        Status = RegistrationStatus.Enrolled; WaitlistSequence = null; UpdatedAt = now;
    }

    public void Drop(DateTimeOffset now)
    {
        if (Status != RegistrationStatus.Enrolled) throw new InvalidOperationException("Only enrolled registrations can be dropped.");
        Status = RegistrationStatus.Dropped; UpdatedAt = now;
    }
}
