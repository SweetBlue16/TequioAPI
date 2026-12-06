using System.ComponentModel.DataAnnotations;
using Tequio.Domain.Constants;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload used by the master administrator to approve a pending standard administrator account.
    /// </summary>
    public class AuthorizeAdminRequestDto
    {
        /// <summary>
        /// Gets or sets the email address of the pending standard administrator account being authorized.
        /// </summary>
        [Required(ErrorMessage = ErrorMessages.MasterAdminEmailRequired)]
        [EmailAddress(ErrorMessage = ErrorMessages.InvalidEmail)]
        public string NewAdminEmail { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the six-digit authorization OTP code delivered to the master administrator's email.
        /// </summary>
        [Required(ErrorMessage = ErrorMessages.OtpRequired)]
        public string VerificationCode { get; set; } = string.Empty;
    }
}