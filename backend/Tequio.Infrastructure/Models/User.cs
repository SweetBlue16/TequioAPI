namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>User</c> table for buyers, producers,
/// administrators, and the master administrator.
/// </summary>
public partial class User
{
    /// <summary>
    /// Gets or sets the primary key identifier of the user.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the foreign key referencing the user's assigned <see cref="Role"/>.
    /// </summary>
    public int RoleId { get; set; }

    /// <summary>
    /// Gets or sets the unique registered email address of the user.
    /// </summary>
    public string Email { get; set; } = null!;

    /// <summary>
    /// Gets or sets the BCrypt hash of the user's password.
    /// </summary>
    public string PasswordHash { get; set; } = null!;

    /// <summary>
    /// Gets or sets the user's given name.
    /// </summary>
    public string FirstName { get; set; } = null!;

    /// <summary>
    /// Gets or sets the user's paternal last name.
    /// </summary>
    public string PaternalLastName { get; set; } = null!;

    /// <summary>
    /// Gets or sets the optional maternal last name of the user.
    /// </summary>
    public string? MaternalLastName { get; set; }

    /// <summary>
    /// Gets or sets the user's date of birth.
    /// </summary>
    public DateOnly BirthDate { get; set; }

    /// <summary>
    /// Gets or sets the optional contact phone number of the user.
    /// </summary>
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// Gets or sets the optional public HTTPS URL of the user's profile picture.
    /// </summary>
    public string? ProfilePictureUrl { get; set; }

    /// <summary>
    /// Gets or sets the optional locality or city where the user resides.
    /// </summary>
    public string? Locality { get; set; }

    /// <summary>
    /// Gets or sets the optional biographical description displayed on the user's profile.
    /// </summary>
    public string? Biography { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the user's email has been verified or admin account authorized.
    /// </summary>
    public bool IsVerified { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the account was registered.
    /// </summary>
    public DateTime RegistrationDate { get; set; }

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="BaseProduct"/> items owned by this producer.
    /// </summary>
    public virtual ICollection<BaseProduct> BaseProducts { get; set; } = new List<BaseProduct>();

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="Batch"/> campaigns published by this producer.
    /// </summary>
    public virtual ICollection<Batch> Batches { get; set; } = new List<Batch>();

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="Order"/> records placed by this buyer.
    /// </summary>
    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    /// <summary>
    /// Gets or sets the navigation reference to the user's <see cref="Role"/>.
    /// </summary>
    public virtual Role Role { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="VerificationCode"/> records issued for this user.
    /// </summary>
    public virtual ICollection<VerificationCode> VerificationCodes { get; set; } = new List<VerificationCode>();
}