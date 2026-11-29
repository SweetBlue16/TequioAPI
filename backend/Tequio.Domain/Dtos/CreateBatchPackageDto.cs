using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a closed package definition to be created within a batch.
    /// </summary>
    public class CreateBatchPackageDto
    {
        /// <summary>
        /// Gets or sets the unique package name within the batch.
        /// </summary>
        [Required(ErrorMessage = "El nombre del paquete es obligatorio.")]
        [StringLength(150, MinimumLength = 2, ErrorMessage = "El nombre del paquete debe tener entre 2 y 150 caracteres.")]
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the detailed content description of the closed package.
        /// </summary>
        [Required(ErrorMessage = "El contenido del paquete es obligatorio.")]
        public string Content { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the unit price of the package.
        /// </summary>
        [Range(0.01, 9999999.99, ErrorMessage = "El precio del paquete debe ser mayor a cero.")]
        public decimal Price { get; set; }

        /// <summary>
        /// Gets or sets the initial available quantity of the package.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "La cantidad disponible del paquete debe ser mayor a cero.")]
        public int AvailableQuantity { get; set; }
    }
}