namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Detailed view of an active batch including delivery point details and closed packages.
    /// </summary>
    public class BatchDetailResponseDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int MinimumGoal { get; set; }
        public int SoldQuantity { get; set; }
        public decimal GoalPercentage { get; set; }
        public int TotalAvailableQuantity { get; set; }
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
        public string? ProducerLocality { get; set; }
        public int DeliveryPointId { get; set; }
        public string DeliveryPointName { get; set; } = string.Empty;
        public string DeliveryPointStreet { get; set; } = string.Empty;
        public string DeliveryPointNumber { get; set; } = string.Empty;
        public string DeliveryPointNeighborhood { get; set; } = string.Empty;
        public string DeliveryPointCity { get; set; } = string.Empty;
        public string DeliveryPointZipCode { get; set; } = string.Empty;
        public string? DeliveryPointReferences { get; set; }
        public string DeliveryPointBusinessHours { get; set; } = string.Empty;
        public decimal DeliveryPointLatitude { get; set; }
        public decimal DeliveryPointLongitude { get; set; }
        public List<BatchPackageResponseDto> Packages { get; set; } = [];
    }

    /// <summary>
    /// Represents the outcome of evaluating a batch for automatic closing (RN-04).
    /// </summary>
    public class BatchClosingResponseDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string PreviousStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public int MinimumGoal { get; set; }
        public int SoldQuantity { get; set; }
        public int TotalAvailableQuantity { get; set; }
        public DateTime EvaluatedAtUtc { get; set; }
        public bool StatusChanged { get; set; }
    }
}