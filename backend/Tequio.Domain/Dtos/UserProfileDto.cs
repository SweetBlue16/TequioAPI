namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents the full profile details of an authenticated user returned by <c>GET /api/v1/users/me</c>.
    /// </summary>
    public class UserProfileDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the user.
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the registered email address of the user.
        /// </summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's given name.
        /// </summary>
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's paternal last name.
        /// </summary>
        public string PaternalLastName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional maternal last name of the user.
        /// </summary>
        public string? MaternalLastName { get; set; }

        /// <summary>
        /// Gets or sets the user's date of birth.
        /// </summary>
        public DateTime BirthDate { get; set; }

        /// <summary>
        /// Gets or sets the optional contact phone number of the user.
        /// </summary>
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Gets or sets the optional city or community where the user resides.
        /// </summary>
        public string? Locality { get; set; }

        /// <summary>
        /// Gets or sets the optional biographical description shown on producer or user profiles.
        /// </summary>
        public string? Biography { get; set; }

        /// <summary>
        /// Gets or sets the optional public HTTPS URL of the user's profile picture.
        /// </summary>
        public string? ProfilePictureUrl { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the account has completed email verification or admin authorization.
        /// </summary>
        public bool IsVerified { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when the account was registered.
        /// </summary>
        public DateTime RegistrationDate { get; set; }
    }
}