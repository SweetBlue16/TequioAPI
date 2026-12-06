namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Summary projection of a crowd-buying batch displayed in public catalog and producer listings.
    /// </summary>
    public class BatchSummaryResponseDto
    {
        /// <summary>
        /// Gets or sets the unique numeric identifier of the batch.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Gets or sets the public title of the batch campaign.
        /// </summary>
        public string BatchName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the producer's description of the batch offering.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the minimum number of package units required for the batch to be confirmed.
        /// </summary>
        public int MinimumGoal { get; set; }

        /// <summary>
        /// Gets or sets the total number of package units currently reserved or sold in this batch.
        /// </summary>
        public int SoldQuantity { get; set; }

        /// <summary>
        /// Gets or sets the completion percentage of <see cref="SoldQuantity"/> relative to <see cref="MinimumGoal"/>.
        /// </summary>
        public decimal GoalPercentage { get; set; }

        /// <summary>
        /// Gets or sets the sum of remaining available units across all packages in the batch.
        /// </summary>
        public int TotalAvailableQuantity { get; set; }

        /// <summary>
        /// Gets or sets the total number of distinct closed packages configured for the batch.
        /// </summary>
        public int PackageCount { get; set; }

        /// <summary>
        /// Gets or sets the lowest package price available in the batch, or <see langword="null"/> if none exist.
        /// </summary>
        public decimal? MinPackagePrice { get; set; }

        /// <summary>
        /// Gets or sets the UTC date and time when the batch stops accepting new orders.
        /// </summary>
        public DateTime Deadline { get; set; }

        /// <summary>
        /// Gets or sets the current lifecycle status of the batch (for example, Active, Confirmed, Failed, or Cancelled).
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the UTC timestamp when the batch was published.
        /// </summary>
        public DateTime PublicationDate { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the associated base product.
        /// </summary>
        public int BaseProductId { get; set; }

        /// <summary>
        /// Gets or sets the name of the associated base product.
        /// </summary>
        public string BaseProductName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the short description of the associated base product.
        /// </summary>
        public string BaseProductShortDescription { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional public HTTPS URL of the base product image.
        /// </summary>
        public string? BaseProductImageUrl { get; set; }

        /// <summary>
        /// Gets or sets the measurement unit of the base product (for example, kg, liter, or piece).
        /// </summary>
        public string MeasurementUnit { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the identifier of the base product's category.
        /// </summary>
        public int CategoryId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the base product's category.
        /// </summary>
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user identifier of the producer who published the batch.
        /// </summary>
        public int ProducerId { get; set; }

        /// <summary>
        /// Gets or sets the full display name of the producer who published the batch.
        /// </summary>
        public string ProducerName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the identifier of the physical delivery point assigned to the batch.
        /// </summary>
        public int DeliveryPointId { get; set; }

        /// <summary>
        /// Gets or sets the name of the physical delivery point assigned to the batch.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the city or municipality where the delivery point is located.
        /// </summary>
        public string DeliveryPointCity { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the neighborhood where the delivery point is located.
        /// </summary>
        public string DeliveryPointNeighborhood { get; set; } = string.Empty;
    }

    /// <summary>
    /// Paginated response wrapper containing a slice of batch summaries and total matching record count.
    /// </summary>
    public class BatchPageResponseDto
    {
        /// <summary>
        /// Gets or sets the one-based page number returned.
        /// </summary>
        public int Page { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of items requested per page.
        /// </summary>
        public int PageSize { get; set; }

        /// <summary>
        /// Gets or sets the total number of batches matching the applied query criteria.
        /// </summary>
        public int TotalCount { get; set; }

        /// <summary>
        /// Gets or sets the batch summaries included in the current page.
        /// </summary>
        public List<BatchSummaryResponseDto> Items { get; set; } = [];
    }
}