namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a standard administrator account summary displayed in the master administrator management view.
    /// </summary>
    public class AdminUserDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the administrator account.
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the email address associated with the administrator account.
        /// </summary>
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the administrator's given name.
        /// </summary>
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the administrator's paternal last name.
        /// </summary>
        public string PaternalLastName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional maternal last name of the administrator.
        /// </summary>
        public string? MaternalLastName { get; set; }

        /// <summary>
        /// Gets or sets the optional contact phone number of the administrator.
        /// </summary>
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the master administrator has authorized this account.
        /// </summary>
        public bool IsVerified { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when the administrator account was created.
        /// </summary>
        public DateTime RegistrationDate { get; set; }
    }
}