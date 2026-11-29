namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Summary projection of an active batch for catalog listing.
    /// </summary>
    public class BatchSummaryResponseDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int MinimumGoal { get; set; }
        public int SoldQuantity { get; set; }
        public decimal GoalPercentage { get; set; }
        public int TotalAvailableQuantity { get; set; }
        public int PackageCount { get; set; }
        public decimal? MinPackagePrice { get; set; }
        public DateTime Deadline { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime PublicationDate { get; set; }
        public int BaseProductId { get; set; }
        public string BaseProductName { get; set; } = string.Empty;
        public string BaseProductShortDescription { get; set; } = string.Empty;
        public string? BaseProductImageUrl { get; set; }
        public string MeasurementUnit { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int ProducerId { get; set; }
        public string ProducerName { get; set; } = string.Empty;
        public int DeliveryPointId { get; set; }
        public string DeliveryPointName { get; set; } = string.Empty;
        public string DeliveryPointCity { get; set; } = string.Empty;
        public string DeliveryPointNeighborhood { get; set; } = string.Empty;
    }

    /// <summary>
    /// Paginated response wrapper for active batch listings.
    /// </summary>
    public class BatchPageResponseDto
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public List<BatchSummaryResponseDto> Items { get; set; } = [];
    }
}