using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload containing editable personal, contact, and biographic fields for a user's profile.
    /// </summary>
    public class UpdateUserProfileDto
    {
        /// <summary>
        /// Gets or sets the user's given name (maximum 100 characters).
        /// </summary>
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(100, ErrorMessage = "El nombre no puede exceder los 100 caracteres.")]
        public string FirstName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user's paternal last name (maximum 100 characters).
        /// </summary>
        [Required(ErrorMessage = "El apellido paterno es obligatorio.")]
        [StringLength(100, ErrorMessage = "El apellido paterno no puede exceder los 100 caracteres.")]
        public string PaternalLastName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional maternal last name (maximum 100 characters).
        /// </summary>
        [StringLength(100, ErrorMessage = "El apellido materno no puede exceder los 100 caracteres.")]
        public string? MaternalLastName { get; set; }

        /// <summary>
        /// Gets or sets the user's date of birth.
        /// </summary>
        [Required(ErrorMessage = "La fecha de nacimiento es obligatoria.")]
        public DateTime BirthDate { get; set; }

        /// <summary>
        /// Gets or sets the optional contact phone number (maximum 20 characters).
        /// </summary>
        [StringLength(20, ErrorMessage = "El número de teléfono no puede exceder los 20 caracteres.")]
        [Phone(ErrorMessage = "Ingresa un número de teléfono válido.")]
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Gets or sets the optional city or locality of residence (maximum 100 characters).
        /// </summary>
        [StringLength(100, ErrorMessage = "La localidad no puede exceder los 100 caracteres.")]
        public string? Locality { get; set; }

        /// <summary>
        /// Gets or sets the optional biographic summary for the user or producer profile.
        /// </summary>
        public string? Biography { get; set; }
    }
}