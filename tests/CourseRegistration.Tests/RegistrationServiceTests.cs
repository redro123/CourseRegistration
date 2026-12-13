using CourseRegistration.Application;
using CourseRegistration.Application.Exceptions;
using CourseRegistration.Domain;
using CourseRegistration.Infrastructure;
using Xunit;

namespace CourseRegistration.Tests;

public sealed class RegistrationServiceTests
{
    private static RegistrationService CreateService() =>
        new(new InMemoryRegistrationRepository(), TimeProvider.System);

    [Fact]
    public async Task Enroll_WhenCapacityAvailable_EnrolsLearner()
    {
        var service = CreateService();
        var result = await service.EnrollAsync(1, 101, CancellationToken.None);
        Assert.Equal("Enrolled", result.Status);
        Assert.Null(result.WaitlistPosition);
        var capacity = await service.GetCapacityAsync(1, CancellationToken.None);
        Assert.Equal((2, 1, 1), (capacity.Capacity, capacity.Enrolled, capacity.Available));
    }

    [Fact]
    public async Task Enroll_WhenFull_AddsEligibleLearnerToWaitlist()
    {
        var service = CreateService();
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        var result = await service.EnrollAsync(1, 103, CancellationToken.None);
        Assert.Equal("Waitlisted", result.Status);
        Assert.Equal(1, result.WaitlistPosition);
        Assert.Equal(2, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Fact]
    public async Task DuplicateEnrollmentRequest_ReturnsExistingActiveRegistration()
    {
        var service = CreateService();
        var first = await service.EnrollAsync(1, 101, CancellationToken.None);
        var second = await service.EnrollAsync(1, 101, CancellationToken.None);
        Assert.Equal(first.RegistrationId, second.RegistrationId);
        Assert.Equal(1, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Fact]
    public async Task DuplicateWaitlistRequest_DoesNotCreateSecondQueueEntry()
    {
        var service = CreateService();
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        var first = await service.EnrollAsync(1, 103, CancellationToken.None);
        var second = await service.EnrollAsync(1, 103, CancellationToken.None);
        Assert.Equal(first.RegistrationId, second.RegistrationId);
        var waitlist = await service.GetWaitlistAsync(1, CancellationToken.None);
        Assert.Single(waitlist);
        Assert.Equal(103, waitlist[0].LearnerId);
        Assert.Equal(1, waitlist[0].WaitlistPosition);
    }

    [Fact]
    public async Task Enroll_IneligibleLearner_IsRejectedWithoutChangingState()
    {
        var service = CreateService();
        await Assert.ThrowsAsync<PrerequisiteNotMetException>(() => service.EnrollAsync(1, 104, CancellationToken.None));
        Assert.Equal(0, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
        Assert.Empty(await service.GetWaitlistAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Drop_PromotesEarliestEligibleLearnerInFifoOrder()
    {
        var service = CreateService();
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None); // first in queue
        await service.EnrollAsync(1, 105, CancellationToken.None); // second in queue

        await service.DropAsync(1, 101, CancellationToken.None);

        var waitlist = await service.GetWaitlistAsync(1, CancellationToken.None);
        Assert.Single(waitlist);
        Assert.Equal(105, waitlist[0].LearnerId);
        Assert.Equal(1, waitlist[0].WaitlistPosition);
        var capacity = await service.GetCapacityAsync(1, CancellationToken.None);
        Assert.Equal(2, capacity.Enrolled);
        Assert.Equal(0, capacity.Available);
    }

    [Fact]
    public async Task Promotion_SkipsIneligibleLearnerButRetainsThemInWaitlist()
    {
        var repository = new InMemoryRegistrationRepository();
        var service = new RegistrationService(repository, TimeProvider.System);
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        await service.EnrollAsync(1, 105, CancellationToken.None);
        repository.SetPrerequisite(103, false); // eligibility changed after queue entry

        await service.DropAsync(1, 101, CancellationToken.None);

        var remaining = await service.GetWaitlistAsync(1, CancellationToken.None);
        Assert.Single(remaining);
        Assert.Equal(103, remaining[0].LearnerId);
        Assert.Equal(1, remaining[0].WaitlistPosition);
        Assert.Equal(2, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Fact]
    public async Task Drop_WhenAllWaitlistedLearnersAreIneligible_LeavesSeatVacant()
    {
        var repository = new InMemoryRegistrationRepository();
        var service = new RegistrationService(repository, TimeProvider.System);
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        await service.EnrollAsync(1, 105, CancellationToken.None);
        repository.SetPrerequisite(103, false);
        repository.SetPrerequisite(105, false);

        var drop = await service.DropAsync(1, 101, CancellationToken.None);

        Assert.Contains("seat remains vacant", drop.Message);
        var capacity = await service.GetCapacityAsync(1, CancellationToken.None);
        Assert.Equal(1, capacity.Enrolled);
        Assert.Equal(1, capacity.Available);
        Assert.Equal(new long[] { 103, 105 }, (await service.GetWaitlistAsync(1, CancellationToken.None)).Select(x => x.LearnerId));
    }

    [Fact]
    public async Task RetainedIneligibleLearner_IsReevaluatedOnLaterPromotionAttempt()
    {
        var repository = new InMemoryRegistrationRepository();
        var service = new RegistrationService(repository, TimeProvider.System);
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        repository.SetPrerequisite(103, false);
        await service.DropAsync(1, 101, CancellationToken.None); // remains waiting; seat vacant

        repository.SetPrerequisite(103, true);
        await service.EnrollAsync(1, 105, CancellationToken.None); // takes vacant seat
        await service.DropAsync(1, 102, CancellationToken.None);

        Assert.Empty(await service.GetWaitlistAsync(1, CancellationToken.None));
        Assert.Equal(2, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Fact]
    public async Task Drop_UnknownOrAlreadyDroppedRegistration_IsRejectedWithoutStateChange()
    {
        var service = CreateService();
        await Assert.ThrowsAsync<ActiveRegistrationNotFoundException>(() => service.DropAsync(1, 101, CancellationToken.None));
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        await service.DropAsync(1, 101, CancellationToken.None); // promotes 103
        var capacityAfterFirstDrop = await service.GetCapacityAsync(1, CancellationToken.None);
        var waitlistAfterFirstDrop = await service.GetWaitlistAsync(1, CancellationToken.None);

        await Assert.ThrowsAsync<ActiveRegistrationNotFoundException>(() => service.DropAsync(1, 101, CancellationToken.None));

        var capacityAfterSecondDrop = await service.GetCapacityAsync(1, CancellationToken.None);
        var waitlistAfterSecondDrop = await service.GetWaitlistAsync(1, CancellationToken.None);
        Assert.Equal(capacityAfterFirstDrop, capacityAfterSecondDrop);
        Assert.Equal(waitlistAfterFirstDrop, waitlistAfterSecondDrop);
        Assert.Equal(2, capacityAfterSecondDrop.Enrolled);
    }

    [Fact]
    public async Task Drop_UnknownLearnerDoesNotChangeWaitlistOrCapacity()
    {
        var service = CreateService();
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        var capacityBefore = await service.GetCapacityAsync(1, CancellationToken.None);
        var waitlistBefore = await service.GetWaitlistAsync(1, CancellationToken.None);

        await Assert.ThrowsAsync<LearnerNotFoundException>(() => service.DropAsync(1, 999, CancellationToken.None));

        Assert.Equal(capacityBefore, await service.GetCapacityAsync(1, CancellationToken.None));
        Assert.Equal(waitlistBefore, await service.GetWaitlistAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Drop_WaitlistedLearnerIsRejectedWithoutRemovingQueueEntry()
    {
        var service = CreateService();
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidRegistrationStateException>(() => service.DropAsync(1, 103, CancellationToken.None));
        Assert.Single(await service.GetWaitlistAsync(1, CancellationToken.None));
        Assert.Equal(2, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Theory]
    [InlineData(0, 101)]
    [InlineData(1, 0)]
    [InlineData(-1, 101)]
    [InlineData(1, -1)]
    public async Task Enroll_InvalidIdentifiersAreRejected(long offeringId, long learnerId)
    {
        var service = CreateService();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.EnrollAsync(offeringId, learnerId, CancellationToken.None));
    }

    [Theory]
    [InlineData(0, 101)]
    [InlineData(1, 0)]
    [InlineData(-1, 101)]
    [InlineData(1, -1)]
    public async Task Drop_InvalidIdentifiersAreRejected(long offeringId, long learnerId)
    {
        var service = CreateService();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.DropAsync(offeringId, learnerId, CancellationToken.None));
        Assert.Equal(0, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Fact]
    public async Task Enroll_UnknownOfferingOrLearnerReturnsNotFound()
    {
        var service = CreateService();
        await Assert.ThrowsAsync<OfferingNotFoundException>(() => service.EnrollAsync(999, 101, CancellationToken.None));
        await Assert.ThrowsAsync<LearnerNotFoundException>(() => service.EnrollAsync(1, 999, CancellationToken.None));
    }

    [Fact]
    public async Task ReenrollAfterDrop_CreatesNewActiveRegistration()
    {
        var service = CreateService();
        var first = await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.DropAsync(1, 101, CancellationToken.None);
        var second = await service.EnrollAsync(1, 101, CancellationToken.None);
        Assert.NotEqual(first.RegistrationId, second.RegistrationId);
        Assert.Equal("Enrolled", second.Status);
        Assert.Equal(1, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }

    [Fact]
    public async Task ConcurrentDifferentLearners_NeverExceedCapacity()
    {
        var service = CreateService();
        var tasks = new[] { 101L, 102L, 103L, 105L }
            .Select(id => Task.Run(() => service.EnrollAsync(1, id, CancellationToken.None)));
        await Task.WhenAll(tasks);
        var capacity = await service.GetCapacityAsync(1, CancellationToken.None);
        Assert.Equal(2, capacity.Enrolled);
        Assert.Equal(capacity.Capacity - capacity.Enrolled, capacity.Available);
        Assert.True(capacity.Enrolled <= capacity.Capacity);
        Assert.Equal(2, (await service.GetWaitlistAsync(1, CancellationToken.None)).Count);
    }

    [Fact]
    public async Task ConcurrentDrops_PromoteDistinctWaitlistedLearnersWithoutOverbooking()
    {
        var service = CreateService();
        await service.EnrollAsync(1, 101, CancellationToken.None);
        await service.EnrollAsync(1, 102, CancellationToken.None);
        await service.EnrollAsync(1, 103, CancellationToken.None);
        await service.EnrollAsync(1, 105, CancellationToken.None);

        await Task.WhenAll(
            Task.Run(() => service.DropAsync(1, 101, CancellationToken.None)),
            Task.Run(() => service.DropAsync(1, 102, CancellationToken.None)));

        var capacity = await service.GetCapacityAsync(1, CancellationToken.None);
        Assert.Equal(2, capacity.Enrolled);
        Assert.Equal(0, capacity.Available);
        Assert.Empty(await service.GetWaitlistAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task ConcurrentDuplicateRequests_CreateOnlyOneActiveRegistration()
    {
        var service = CreateService();
        var results = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => Task.Run(() => service.EnrollAsync(1, 101, CancellationToken.None))));
        Assert.Single(results.Select(x => x.RegistrationId).Distinct());
        Assert.Equal(1, (await service.GetCapacityAsync(1, CancellationToken.None)).Enrolled);
    }
}
