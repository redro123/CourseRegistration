using CourseRegistration.Application.Interfaces;
using CourseRegistration.Domain;

namespace CourseRegistration.Infrastructure;

public sealed class InMemoryRegistrationRepository : IRegistrationRepository
{
    private readonly Dictionary<long, CourseOffering> _offerings = new();
    private readonly Dictionary<long, Learner> _learners = new();
    private readonly List<Registration> _registrations = new();
    private long _nextRegistrationId = 1;
    private readonly Dictionary<long, long> _waitlistSequences = new();

    public InMemoryRegistrationRepository()
    {
        var offering = new CourseOffering(1, "CS101", 2);
        offering.Validate();
        _offerings.Add(offering.Id, offering);
        _learners.Add(101, new Learner(101, "Asha", true));
        _learners.Add(102, new Learner(102, "Bala", true));
        _learners.Add(103, new Learner(103, "Charan", true));
        _learners.Add(104, new Learner(104, "Divya", false));
        _learners.Add(105, new Learner(105, "Eshan", true));
    }

    public CourseOffering? GetOffering(long offeringId) => _offerings.GetValueOrDefault(offeringId);
    public Learner? GetLearner(long learnerId) => _learners.GetValueOrDefault(learnerId);
    public IReadOnlyList<Registration> GetRegistrations(long offeringId) =>
        _registrations.Where(x => x.OfferingId == offeringId).ToList();
    public Registration? GetActiveRegistration(long offeringId, long learnerId) =>
        _registrations.SingleOrDefault(x => x.OfferingId == offeringId && x.LearnerId == learnerId &&
            x.Status is RegistrationStatus.Enrolled or RegistrationStatus.Waitlisted);

    public Registration AddRegistration(long offeringId, long learnerId, RegistrationStatus status, long? sequence, DateTimeOffset createdAt)
    {
        if (GetActiveRegistration(offeringId, learnerId) is not null)
            throw new InvalidOperationException("An active registration already exists.");
        var item = new Registration(_nextRegistrationId++, offeringId, learnerId, status, sequence, createdAt);
        _registrations.Add(item);
        return item;
    }

    public void SetPrerequisite(long learnerId, bool satisfied)
    {
        if (!_learners.TryGetValue(learnerId, out var learner)) throw new KeyNotFoundException("Learner not found.");
        _learners[learnerId] = learner with { HasPrerequisite = satisfied };
    }

    public long NextWaitlistSequence(long offeringId)
    {
        var next = _waitlistSequences.GetValueOrDefault(offeringId) + 1;
        _waitlistSequences[offeringId] = next;
        return next;
    }
}
