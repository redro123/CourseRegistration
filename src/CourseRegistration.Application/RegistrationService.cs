using CourseRegistration.Application.Exceptions;
using CourseRegistration.Application.Interfaces;
using CourseRegistration.Application.Models;
using CourseRegistration.Domain;

namespace CourseRegistration.Application;

/// <summary>Coordinates the enrollment use cases. The gate makes each in-memory state transition
/// atomic within this single application process; it is not a distributed lock.</summary>
public sealed class RegistrationService : IRegistrationApplicationService
{
    private readonly IRegistrationRepository _repository;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeProvider _timeProvider;

    public RegistrationService(IRegistrationRepository repository, TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<RegistrationResult> EnrollAsync(long offeringId, long learnerId, CancellationToken ct)
    {
        ValidateIds(offeringId, learnerId);
        await _gate.WaitAsync(ct);
        try
        {
            var offering = _repository.GetOffering(offeringId)
                ?? throw new OfferingNotFoundException($"Offering {offeringId} was not found.");
            var learner = _repository.GetLearner(learnerId)
                ?? throw new LearnerNotFoundException($"Learner {learnerId} was not found.");

            // Idempotent behavior: an active enrollment or waitlist entry is returned unchanged.
            var existing = _repository.GetActiveRegistration(offeringId, learnerId);
            if (existing is not null)
                return ToResult(existing, offeringId, "An active registration already exists; existing status returned.");

            if (!learner.HasPrerequisite)
                throw new PrerequisiteNotMetException("Learner does not satisfy the prerequisite and cannot register.");

            var enrolledCount = _repository.GetRegistrations(offeringId)
                .Count(x => x.Status == RegistrationStatus.Enrolled);

            if (enrolledCount < offering.Capacity)
            {
                var created = _repository.AddRegistration(
                    offeringId, learnerId, RegistrationStatus.Enrolled, null, _timeProvider.GetUtcNow());
                return ToResult(created, offeringId, "Learner enrolled successfully.");
            }

            var sequence = _repository.NextWaitlistSequence(offeringId);
            var waiting = _repository.AddRegistration(
                offeringId, learnerId, RegistrationStatus.Waitlisted, sequence, _timeProvider.GetUtcNow());
            return ToResult(waiting, offeringId, "Course is full. Learner added to the waitlist.");
        }
        finally { _gate.Release(); }
    }

    public async Task<RegistrationResult> DropAsync(long offeringId, long learnerId, CancellationToken ct)
    {
        ValidateIds(offeringId, learnerId);
        await _gate.WaitAsync(ct);
        try
        {
            _ = _repository.GetOffering(offeringId)
                ?? throw new OfferingNotFoundException($"Offering {offeringId} was not found.");
            _ = _repository.GetLearner(learnerId)
                ?? throw new LearnerNotFoundException($"Learner {learnerId} was not found.");

            var current = _repository.GetActiveRegistration(offeringId, learnerId);
            if (current is null)
                throw new ActiveRegistrationNotFoundException(
                    "No active registration exists for this learner; the registration may already have been dropped.");
            if (current.Status != RegistrationStatus.Enrolled)
                throw new InvalidRegistrationStateException(
                    "Only an enrolled learner can drop; waitlisted registrations cannot be dropped through this operation.");

            // Select the candidate before mutating state. Ineligible entries are skipped but retained,
            // and are re-evaluated on a later promotion attempt.
            var candidate = _repository.GetRegistrations(offeringId)
                .Where(x => x.Status == RegistrationStatus.Waitlisted)
                .OrderBy(x => x.WaitlistSequence)
                .FirstOrDefault(x => _repository.GetLearner(x.LearnerId)?.HasPrerequisite == true);

            var now = _timeProvider.GetUtcNow();
            current.Drop(now);
            candidate?.Promote(now);

            return ToResult(current, offeringId,
                candidate is null
                    ? "Enrollment dropped; no eligible waitlisted learner was available, so the seat remains vacant."
                    : $"Enrollment dropped; waitlisted learner {candidate.LearnerId} was promoted.");
        }
        finally { _gate.Release(); }
    }

    public async Task<CapacityResult> GetCapacityAsync(long offeringId, CancellationToken ct)
    {
        if (offeringId <= 0) throw new ArgumentOutOfRangeException(nameof(offeringId), "Offering ID must be positive.");
        await _gate.WaitAsync(ct);
        try
        {
            var offering = _repository.GetOffering(offeringId)
                ?? throw new OfferingNotFoundException($"Offering {offeringId} was not found.");
            var enrolled = _repository.GetRegistrations(offeringId).Count(x => x.Status == RegistrationStatus.Enrolled);
            return new CapacityResult(offeringId, offering.Capacity, enrolled, offering.Capacity - enrolled);
        }
        finally { _gate.Release(); }
    }

    public async Task<IReadOnlyList<RegistrationResult>> GetWaitlistAsync(long offeringId, CancellationToken ct)
    {
        if (offeringId <= 0) throw new ArgumentOutOfRangeException(nameof(offeringId), "Offering ID must be positive.");
        await _gate.WaitAsync(ct);
        try
        {
            _ = _repository.GetOffering(offeringId)
                ?? throw new OfferingNotFoundException($"Offering {offeringId} was not found.");
            return _repository.GetRegistrations(offeringId)
                .Where(x => x.Status == RegistrationStatus.Waitlisted)
                .OrderBy(x => x.WaitlistSequence)
                .Select(x => ToResult(x, offeringId, "Waiting for a seat."))
                .ToList();
        }
        finally { _gate.Release(); }
    }

    private RegistrationResult ToResult(Registration registration, long offeringId, string message)
    {
        int? position = null;
        if (registration.Status == RegistrationStatus.Waitlisted)
        {
            var ordered = _repository.GetRegistrations(offeringId)
                .Where(x => x.Status == RegistrationStatus.Waitlisted)
                .OrderBy(x => x.WaitlistSequence).ToList();
            position = ordered.FindIndex(x => x.Id == registration.Id) + 1;
        }
        return new RegistrationResult(registration.Id, registration.LearnerId,
            registration.Status.ToString(), position, message);
    }

    private static void ValidateIds(long offeringId, long learnerId)
    {
        if (offeringId <= 0) throw new ArgumentOutOfRangeException(nameof(offeringId), "Offering ID must be positive.");
        if (learnerId <= 0) throw new ArgumentOutOfRangeException(nameof(learnerId), "Learner ID must be positive.");
    }
}
