namespace CourseRegistration.Application.Exceptions;

/// <summary>The requested offering does not exist.</summary>
public sealed class OfferingNotFoundException(string message) : Exception(message) { }

/// <summary>The requested learner does not exist.</summary>
public sealed class LearnerNotFoundException(string message) : Exception(message) { }

/// <summary>The learner does not satisfy the offering prerequisites.</summary>
public sealed class PrerequisiteNotMetException(string message) : Exception(message) { }

/// <summary>The learner has no active registration to drop.</summary>
public sealed class ActiveRegistrationNotFoundException(string message) : Exception(message) { }

/// <summary>The requested operation is invalid for the registration's current state.</summary>
public sealed class InvalidRegistrationStateException(string message) : Exception(message) { }
