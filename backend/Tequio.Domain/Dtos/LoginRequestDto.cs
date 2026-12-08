using System;
using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload containing user credentials for JWT authentication.
    /// </summary>
    public class LoginRequestDto
    {
        /// <summary>Opaque identifier returned after the first master login step.</summary>
        public Guid? ChallengeId { get; set; }

        /// <summary>One-time code entered for this sign-in.</summary>
        [RegularExpression(@"^[0-9]{6}$")]
        public string? VerificationCode { get; set; }

        /// <summary>
        /// Gets or sets the registered email address of the account.
        /// </summary>
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the plaintext password to verify against the stored BCrypt hash.
        /// </summary>
        [Required]
        public string Password { get; set; } = string.Empty;
    }
}