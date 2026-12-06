namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>VerificationCode</c> table for single-use
/// six-digit OTP security codes used in account verification, password recovery, and admin authorization.
/// </summary>
public partial class VerificationCode
{
    /// <summary>
    /// Gets or sets the primary key identifier of the verification code record.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the <see cref="User"/> who owns this code.
    /// </summary>
    public int UserId { get; set; }

    /// <summary>
    /// Gets or sets the six-digit security code string issued for validation.
    /// </summary>
    public string Code { get; set; } = null!;

    /// <summary>
    /// Gets or sets the workflow purpose of the code (for example, AccountVerification,
    /// PasswordRecovery, or AdminAuthorization).
    /// </summary>
    public string Type { get; set; } = null!;

    /// <summary>
    /// Gets or sets the UTC timestamp when the verification code was generated.
    /// </summary>
    public DateTime CreationDate { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp after which the verification code can no longer be redeemed.
    /// </summary>
    public DateTime ExpirationDate { get; set; }

    /// <summary>
    /// Gets or sets the number of validation attempts remaining before the code is locked.
    /// </summary>
    public int RemainingAttempts { get; set; }

    /// <summary>
    /// Gets or sets the navigation reference to the associated <see cref="User"/>.
    /// </summary>
    public virtual User User { get; set; } = null!;
}