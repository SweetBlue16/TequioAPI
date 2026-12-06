namespace Tequio.Infrastructure.Models;

/// <summary>
/// Entity Framework Core model representing the <c>Role</c> lookup table defining platform authorization roles.
/// </summary>
public partial class Role
{
    /// <summary>
    /// Gets or sets the primary key identifier of the role (<c>1</c> Buyer, <c>2</c> Producer,
    /// <c>3</c> Admin, <c>4</c> MasterAdmin).
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the display name of the platform role.
    /// </summary>
    public string Name { get; set; } = null!;

    /// <summary>
    /// Gets or sets the navigation collection of <see cref="User"/> accounts assigned to this role.
    /// </summary>
    public virtual ICollection<User> Users { get; set; } = new List<User>();
}