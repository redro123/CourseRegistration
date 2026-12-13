using CourseRegistration.Api.Controllers;
using CourseRegistration.Application.Exceptions;
using CourseRegistration.Application.Interfaces;
using CourseRegistration.Application.Models;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CourseRegistration.Tests;

public sealed class ControllerExceptionMappingTests
{
    [Fact]
    public async Task Enroll_PrerequisiteFailure_Returns422()
    {
        var controller = new RegistrationsController(new StubRegistrationService(
            enroll: (_, _, _) => Task.FromException<RegistrationResult>(
                new PrerequisiteNotMetException("Prerequisite not met."))));

        var result = await controller.Enroll(1, new EnrollmentRequest(101), CancellationToken.None);

        Assert.IsType<UnprocessableEntityObjectResult>(result);
    }


    [Fact]
    public async Task Enroll_InvalidIdentifier_Returns400()
    {
        var controller = new RegistrationsController(new StubRegistrationService(
            enroll: (_, _, _) => Task.FromException<RegistrationResult>(
                new ArgumentOutOfRangeException("learnerId", "Learner ID must be positive."))));

        var result = await controller.Enroll(1, new EnrollmentRequest(0), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task Enroll_UnknownLearner_Returns404()
    {
        var controller = new RegistrationsController(new StubRegistrationService(
            enroll: (_, _, _) => Task.FromException<RegistrationResult>(
                new LearnerNotFoundException("Learner not found."))));

        var result = await controller.Enroll(1, new EnrollmentRequest(999), CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Drop_NoActiveRegistration_Returns409()
    {
        var controller = new RegistrationsController(new StubRegistrationService(
            drop: (_, _, _) => Task.FromException<RegistrationResult>(
                new ActiveRegistrationNotFoundException("No active registration."))));

        var result = await controller.Drop(1, 101, CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task UnexpectedException_IsNotConvertedToBusinessResponse()
    {
        var controller = new RegistrationsController(new StubRegistrationService(
            enroll: (_, _, _) => Task.FromException<RegistrationResult>(
                new Exception("Unexpected failure."))));

        await Assert.ThrowsAsync<Exception>(() =>
            controller.Enroll(1, new EnrollmentRequest(101), CancellationToken.None));
    }

    private sealed class StubRegistrationService(
        Func<long, long, CancellationToken, Task<RegistrationResult>>? enroll = null,
        Func<long, long, CancellationToken, Task<RegistrationResult>>? drop = null)
        : IRegistrationApplicationService
    {
        public Task<RegistrationResult> EnrollAsync(long offeringId, long learnerId, CancellationToken ct) =>
            enroll?.Invoke(offeringId, learnerId, ct) ?? Task.FromResult(new RegistrationResult(1, learnerId, "Enrolled", null, "OK"));

        public Task<RegistrationResult> DropAsync(long offeringId, long learnerId, CancellationToken ct) =>
            drop?.Invoke(offeringId, learnerId, ct) ?? Task.FromResult(new RegistrationResult(1, learnerId, "Dropped", null, "OK"));

        public Task<CapacityResult> GetCapacityAsync(long offeringId, CancellationToken ct) =>
            Task.FromResult(new CapacityResult(offeringId, 2, 0, 2));

        public Task<IReadOnlyList<RegistrationResult>> GetWaitlistAsync(long offeringId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RegistrationResult>>(Array.Empty<RegistrationResult>());
    }
}
