namespace Tequio.Domain.Services;

/// <summary>
/// Exception thrown when a user exceeds the cooldown or rolling window limit for generating
/// verification or authorization OTP codes. Translated to HTTP <c>429 Too Many Requests</c>.
/// </summary>
/// <param name="message">Localized Spanish error message explaining the active rate-limit rule.</param>
/// <param name="retryAfterSeconds">Remaining seconds the client must wait before requesting a new code.</param>
public sealed class VerificationCodeRateLimitException(string message, int retryAfterSeconds) : Exception(message)
{
    /// <summary>
    /// Gets the number of seconds remaining before the caller is allowed to request another security code,
    /// exposed in the HTTP <c>Retry-After</c> response header.
    /// </summary>
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}