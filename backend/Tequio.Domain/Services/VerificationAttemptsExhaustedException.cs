namespace Tequio.Domain.Services;

/// <summary>Indicates that the final attempt consumed the current challenge.</summary>
public sealed class VerificationAttemptsExhaustedException(string message) : Exception(message);
