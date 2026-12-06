namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a persisted base product belonging to a producer's catalog.
    /// </summary>
    public class ProductDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the base product.
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// Gets or sets the user identifier of the producer who owns the base product.
        /// </summary>
        public int ProducerId { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the category assigned to the base product.
        /// </summary>
        public int CategoryId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the base product.
        /// </summary>
        public string Name { get; set; } = null!;

        /// <summary>
        /// Gets or sets the short description of the base product.
        /// </summary>
        public string ShortDescription { get; set; } = null!;

        /// <summary>
        /// Gets or sets the optional public HTTPS URL of the base product image.
        /// </summary>
        public string? ImageUrl { get; set; }

        /// <summary>
        /// Gets or sets the measurement unit of the base product.
        /// </summary>
        public string MeasurementUnit { get; set; } = null!;

        /// <summary>
        /// Gets or sets a value indicating whether the base product is active and eligible for new batches.
        /// </summary>
        public bool IsActive { get; set; }
    }
}