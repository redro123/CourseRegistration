using CourseRegistration.Domain;

namespace CourseRegistration.Application.Interfaces;

/// <summary>Persistence abstraction required by the application use cases. Infrastructure implements it.</summary>
public interface IRegistrationRepository
{
    CourseOffering? GetOffering(long offeringId);
    Learner? GetLearner(long learnerId);
    IReadOnlyList<Registration> GetRegistrations(long offeringId);
    Registration? GetActiveRegistration(long offeringId, long learnerId);
    Registration AddRegistration(long offeringId, long learnerId, RegistrationStatus status,
        long? sequence, DateTimeOffset createdAt);
    long NextWaitlistSequence(long offeringId);
}
