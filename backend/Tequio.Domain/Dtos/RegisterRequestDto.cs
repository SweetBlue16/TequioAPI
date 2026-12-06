using System;
using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload for registering a new buyer, producer, or pending administrator account.
    /// </summary>
    public class RegisterRequestDto
    {
        /// <summary>
        /// Gets or sets the unique email address that will identify the new account.
        /// </summary>
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the account password (minimum 8 characters).
        /// </summary>
        [Required]
        [MinLength(8)]
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's given name.
        /// </summary>
        [Required]
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's paternal last name.
        /// </summary>
        [Required]
        public string PaternalLastName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional maternal last name of the user.
        /// </summary>
        public string? MaternalLastName { get; set; }

        /// <summary>
        /// Gets or sets the user's date of birth (must satisfy the 18+ age requirement).
        /// </summary>
        [Required]
        public DateTime BirthDate { get; set; }

        /// <summary>
        /// Gets or sets the optional contact phone number of the user.
        /// </summary>
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Gets or sets the requested role identifier (<c>1</c> for Buyer, <c>2</c> for Producer in public registration;
        /// overridden to <c>3</c> for Admin during master-admin provisioning).
        /// </summary>
        [Required]
        public int RoleId { get; set; }
    }
}