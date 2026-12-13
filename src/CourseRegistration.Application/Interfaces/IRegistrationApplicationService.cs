using CourseRegistration.Application.Models;

namespace CourseRegistration.Application.Interfaces;

/// <summary>Application boundary exposed to inbound adapters such as the HTTP API.
/// </summary>
public interface IRegistrationApplicationService
{
    Task<RegistrationResult> EnrollAsync(long offeringId, long learnerId, CancellationToken ct);
    Task<RegistrationResult> DropAsync(long offeringId, long learnerId, CancellationToken ct);
    Task<CapacityResult> GetCapacityAsync(long offeringId, CancellationToken ct);
    Task<IReadOnlyList<RegistrationResult>> GetWaitlistAsync(long offeringId, CancellationToken ct);
}
