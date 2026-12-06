namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a closed purchase package configured within a crowd-buying batch.
    /// </summary>
    public class BatchPackageResponseDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the package.
        /// </summary>
        public int PackageId { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the batch to which this package belongs.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the closed package (for example, "Caja familiar 2 kg").
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the description of the exact contents and presentation included in the package.
        /// </summary>
        public string Content { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the unit price of the package in Mexican pesos (MXN).
        /// </summary>
        public decimal Price { get; set; }

        /// <summary>
        /// Gets or sets the remaining quantity of this package currently available for reservation.
        /// </summary>
        public int AvailableQuantity { get; set; }
    }
}