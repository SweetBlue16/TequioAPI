namespace Tequio.Domain.Models;

/// <summary>
/// Represents the minimal account metadata required by verification and recovery OTP workflows.
/// </summary>
/// <param name="UserId">Unique numeric identifier of the user.</param>
/// <param name="FirstName">First name rendered in personalized email greetings.</param>
/// <param name="IsVerified">Indicates whether the user account has already completed email verification.</param>
/// <param name="RoleId">Numeric role identifier assigned to the user (defaults to 1 for standard buyers).</param>
public sealed record UserVerificationData(int UserId, string FirstName, bool IsVerified, int RoleId = 1);