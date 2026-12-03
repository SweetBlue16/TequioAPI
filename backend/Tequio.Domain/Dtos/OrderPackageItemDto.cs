using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a package and quantity selected by the buyer during checkout.
    /// </summary>
    public class OrderPackageItemDto
    {
        /// <summary>
        /// Identifier of the closed package to purchase.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "El identificador del paquete debe ser mayor a cero.")]
        public int PackageId { get; set; }

        /// <summary>
        /// Quantity of units requested for the package.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "La cantidad solicitada debe ser mayor a cero.")]
        public int Quantity { get; set; }
    }
}