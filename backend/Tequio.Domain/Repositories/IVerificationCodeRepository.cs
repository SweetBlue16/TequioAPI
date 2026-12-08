using Tequio.Domain.Email;

namespace Tequio.Domain.Repositories;

/// <summary>
/// Data access contract for stored procedures that issue, invalidate, and validate single-use OTP security codes.
/// </summary>
public interface IVerificationCodeRepository
{
    /// <summary>
    /// Invalidates any active verification codes of the same purpose for the user and persists a newly generated code.
    /// </summary>
    /// <param name="userId">Unique identifier of the user associated with the code.</param>
    /// <param name="verificationCode">Six-digit security code to store.</param>
    /// <param name="type">Workflow purpose of the code (account verification, password recovery, or admin authorization).</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous persistence operation.</returns>
    Task SaveAsync(
        int userId,
        string verificationCode,
        SecurityCodeEmailType type,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the latest active security code for the specified user and purpose, marking it as consumed on success.
    /// </summary>
    /// <param name="userId">Unique identifier of the user submitting the code.</param>
    /// <param name="verificationCode">Six-digit security code to verify.</param>
    /// <param name="type">Expected workflow purpose of the code.</param>
    /// <param name="cancellationToken">Token used to cancel the asynchronous operation.</param>
    /// <returns>Task representing the asynchronous validation operation.</returns>
    Task ValidateAsync(
        int userId,
        string verificationCode,
        SecurityCodeEmailType type,
        CancellationToken cancellationToken = default);

    /// <summary>Creates a rate-limited challenge after verifying master administrator credentials.</summary>
    Task SaveMasterChallengeAsync(int userId, string code, Guid challengeId, CancellationToken cancellationToken);

    /// <summary>Consumes one attempt against the challenge bound to this sign-in.</summary>
    Task ValidateMasterChallengeAsync(int userId, string code, Guid challengeId, CancellationToken cancellationToken);
}