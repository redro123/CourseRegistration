using System.ComponentModel.DataAnnotations;
using CourseRegistration.Application.Exceptions;
using CourseRegistration.Application.Interfaces;
using CourseRegistration.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace CourseRegistration.Api.Controllers;

[ApiController]
[Produces("application/json")]
[Route("api/offerings/{offeringId:long}")]
public sealed class RegistrationsController : ControllerBase
{
    private readonly IRegistrationApplicationService _service;
    public RegistrationsController(IRegistrationApplicationService service) => _service = service;

    /// <summary>Enroll an eligible learner or add them to the FIFO waitlist.</summary>
    /// <remarks>If an active registration already exists, the existing registration is returned.</remarks>
    [HttpPost("registrations")]
    [ProducesResponseType(typeof(RegistrationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Enroll(long offeringId, [FromBody] EnrollmentRequest request, CancellationToken ct)
    {
        try
        {
            var result = await _service.EnrollAsync(offeringId, request.LearnerId, ct);
            return Ok(result);
        }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(new ApiError(ex.Message)); }
        catch (OfferingNotFoundException ex) { return NotFound(new ApiError(ex.Message)); }
        catch (LearnerNotFoundException ex) { return NotFound(new ApiError(ex.Message)); }
        catch (PrerequisiteNotMetException ex) { return UnprocessableEntity(new ApiError(ex.Message)); }
    }

    /// <summary>Drop an enrolled learner and promote the earliest eligible waitlisted learner.</summary>
    [HttpDelete("registrations/{learnerId:long}")]
    [ProducesResponseType(typeof(RegistrationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Drop(long offeringId, long learnerId, CancellationToken ct)
    {
        try { return Ok(await _service.DropAsync(offeringId, learnerId, ct)); }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(new ApiError(ex.Message)); }
        catch (OfferingNotFoundException ex) { return NotFound(new ApiError(ex.Message)); }
        catch (LearnerNotFoundException ex) { return NotFound(new ApiError(ex.Message)); }
        catch (ActiveRegistrationNotFoundException ex) { return Conflict(new ApiError(ex.Message)); }
        catch (InvalidRegistrationStateException ex) { return Conflict(new ApiError(ex.Message)); }
    }

    /// <summary>Get the current waitlist in FIFO order.</summary>
    [HttpGet("waitlist")]
    [ProducesResponseType(typeof(IReadOnlyList<RegistrationResult>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Waitlist(long offeringId, CancellationToken ct)
    {
        try { return Ok(await _service.GetWaitlistAsync(offeringId, ct)); }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(new ApiError(ex.Message)); }
        catch (OfferingNotFoundException ex) { return NotFound(new ApiError(ex.Message)); }
    }

    /// <summary>Get offering capacity, enrolled count, and available seats.</summary>
    [HttpGet("capacity")]
    [ProducesResponseType(typeof(CapacityResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Capacity(long offeringId, CancellationToken ct)
    {
        try { return Ok(await _service.GetCapacityAsync(offeringId, ct)); }
        catch (ArgumentOutOfRangeException ex) { return BadRequest(new ApiError(ex.Message)); }
        catch (OfferingNotFoundException ex) { return NotFound(new ApiError(ex.Message)); }
    }
}

public sealed record EnrollmentRequest([param: Range(1, long.MaxValue)] long LearnerId);

public sealed record ApiError(string Error);
