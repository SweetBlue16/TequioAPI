namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Full detail projection of a crowd-buying batch, including product metadata, producer info,
    /// physical delivery point address/coordinates, and its closed packages.
    /// </summary>
    public class BatchDetailResponseDto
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
        /// Gets or sets the detailed description of the batch provided by the producer.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the minimum number of package units required to confirm the batch.
        /// </summary>
        public int MinimumGoal { get; set; }

        /// <summary>
        /// Gets or sets the total number of package units currently reserved or sold.
        /// </summary>
        public int SoldQuantity { get; set; }

        /// <summary>
        /// Gets or sets the completion percentage of <see cref="SoldQuantity"/> relative to <see cref="MinimumGoal"/>.
        /// </summary>
        public decimal GoalPercentage { get; set; }

        /// <summary>
        /// Gets or sets the total remaining available units summed across all packages in the batch.
        /// </summary>
        public int TotalAvailableQuantity { get; set; }

        /// <summary>
        /// Gets or sets the UTC date and time when the batch closes for new reservations.
        /// </summary>
        public DateTime Deadline { get; set; }

        /// <summary>
        /// Gets or sets the current lifecycle status of the batch.
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the UTC timestamp when the batch was published.
        /// </summary>
        public DateTime PublicationDate { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the underlying base product.
        /// </summary>
        public int BaseProductId { get; set; }

        /// <summary>
        /// Gets or sets the name of the underlying base product.
        /// </summary>
        public string BaseProductName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the short description of the underlying base product.
        /// </summary>
        public string BaseProductShortDescription { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional public HTTPS URL of the base product photograph.
        /// </summary>
        public string? BaseProductImageUrl { get; set; }

        /// <summary>
        /// Gets or sets the measurement unit of the base product.
        /// </summary>
        public string MeasurementUnit { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the identifier of the product category.
        /// </summary>
        public int CategoryId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the product category.
        /// </summary>
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the user identifier of the producer who owns the batch.
        /// </summary>
        public int ProducerId { get; set; }

        /// <summary>
        /// Gets or sets the full display name of the producer.
        /// </summary>
        public string ProducerName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the optional locality or hometown of the producer.
        /// </summary>
        public string? ProducerLocality { get; set; }

        /// <summary>
        /// Gets or sets the identifier of the assigned physical delivery point.
        /// </summary>
        public int DeliveryPointId { get; set; }

        /// <summary>
        /// Gets or sets the name of the assigned physical delivery point.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the street name of the delivery point address.
        /// </summary>
        public string DeliveryPointStreet { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the exterior street number of the delivery point address.
        /// </summary>
        public string DeliveryPointNumber { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the neighborhood of the delivery point address.
        /// </summary>
        public string DeliveryPointNeighborhood { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the city or municipality of the delivery point address.
        /// </summary>
        public string DeliveryPointCity { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the postal code of the delivery point address.
        /// </summary>
        public string DeliveryPointZipCode { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets optional location landmarks or pickup instructions for the delivery point.
        /// </summary>
        public string? DeliveryPointReferences { get; set; }

        /// <summary>
        /// Gets or sets the operating schedule during which buyers can pick up orders at the delivery point.
        /// </summary>
        public string DeliveryPointBusinessHours { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the geographic latitude of the delivery point for map rendering.
        /// </summary>
        public decimal DeliveryPointLatitude { get; set; }

        /// <summary>
        /// Gets or sets the geographic longitude of the delivery point for map rendering.
        /// </summary>
        public decimal DeliveryPointLongitude { get; set; }

        /// <summary>
        /// Gets or sets the list of closed packages available for purchase within this batch.
        /// </summary>
        public List<BatchPackageResponseDto> Packages { get; set; } = [];
    }

    /// <summary>
    /// Represents the outcome of evaluating whether an active batch has met automatic closing conditions
    /// (deadline reached or stock exhausted, transitioning to confirmed or failed depending on minimum goal attainment).
    /// </summary>
    public class BatchClosingResponseDto
    {
        /// <summary>
        /// Gets or sets the unique identifier of the evaluated batch.
        /// </summary>
        public int BatchId { get; set; }

        /// <summary>
        /// Gets or sets the title of the evaluated batch.
        /// </summary>
        public string BatchName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the batch status prior to closing evaluation.
        /// </summary>
        public string PreviousStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the resulting batch status after evaluation.
        /// </summary>
        public string NewStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the minimum unit goal configured for the batch.
        /// </summary>
        public int MinimumGoal { get; set; }

        /// <summary>
        /// Gets or sets the total number of units sold at evaluation time.
        /// </summary>
        public int SoldQuantity { get; set; }

        /// <summary>
        /// Gets or sets the remaining available stock across all packages at evaluation time.
        /// </summary>
        public int TotalAvailableQuantity { get; set; }

        /// <summary>
        /// Gets or sets the UTC timestamp when the closing evaluation was executed.
        /// </summary>
        public DateTime EvaluatedAtUtc { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the evaluation triggered a status transition.
        /// </summary>
        public bool StatusChanged { get; set; }
    }
}