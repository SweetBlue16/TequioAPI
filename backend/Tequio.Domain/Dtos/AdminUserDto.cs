namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Data Transfer Object representing an administrator account in the management table.
    /// </summary>
    public class AdminUserDto
    {
        public int Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string PaternalLastName { get; set; } = string.Empty;
        public string? MaternalLastName { get; set; }
        public string? PhoneNumber { get; set; }
        public bool IsVerified { get; set; }
        public DateTime RegistrationDate { get; set; }
    }
}