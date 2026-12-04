using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a closed package within a batch update request.
    /// </summary>
    public class SaveBatchPackageDto
    {
        /// <summary>
        /// Gets or sets the existing package identifier, or null when adding a new package.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "El identificador del paquete no es válido.")]
        public int? PackageId { get; set; }

        /// <summary>
        /// Gets or sets the package display name.
        /// </summary>
        [Required(ErrorMessage = "El nombre del paquete es obligatorio.")]
        [StringLength(150, ErrorMessage = "El nombre del paquete no puede exceder los 150 caracteres.")]
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the description of what the package contains.
        /// </summary>
        [Required(ErrorMessage = "El contenido del paquete es obligatorio.")]
        public string Content { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the unit price of the package.
        /// </summary>
        [Range(0.01, double.MaxValue, ErrorMessage = "El precio del paquete debe ser mayor a cero.")]
        public decimal Price { get; set; }

        /// <summary>
        /// Gets or sets the available stock quantity for the package.
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "La cantidad disponible del paquete no puede ser negativa.")]
        public int AvailableQuantity { get; set; }
    }
}