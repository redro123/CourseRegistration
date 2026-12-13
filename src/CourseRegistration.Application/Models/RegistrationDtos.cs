namespace CourseRegistration.Application.Models;

/// <summary>Application-level result models returned by registration use cases.</summary>
public sealed record RegistrationResult(long RegistrationId, long LearnerId, string Status,
    int? WaitlistPosition, string Message);

public sealed record CapacityResult(long OfferingId, int Capacity, int Enrolled, int Available);
