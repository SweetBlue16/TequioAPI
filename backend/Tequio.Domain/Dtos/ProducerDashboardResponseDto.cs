namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Aggregated dashboard payload for the authenticated producer, structured for chart rendering.
    /// </summary>
    public class ProducerDashboardResponseDto
    {
        /// <summary>
        /// Gets or sets the authenticated producer identifier.
        /// </summary>
        public int ProducerId { get; set; }

        /// <summary>
        /// Gets or sets the consolidated KPI summary for the producer.
        /// </summary>
        public ProducerKpiSummaryDto Summary { get; set; } = new();

        /// <summary>
        /// Gets or sets the period, category, and batch status breakdown series.
        /// </summary>
        public List<ProducerMetricsBreakdownDto> Breakdown { get; set; } = new();
    }

    /// <summary>
    /// Consolidated KPI totals for a producer dashboard.
    /// </summary>
    public class ProducerKpiSummaryDto
    {
        /// <summary>
        /// Gets or sets the total confirmed revenue from paid orders.
        /// </summary>
        public decimal ConfirmedRevenue { get; set; }

        /// <summary>
        /// Gets or sets the total count of paid orders.
        /// </summary>
        public int PaidOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the total quantity of packages sold.
        /// </summary>
        public int SoldPackageCount { get; set; }

        /// <summary>
        /// Gets or sets the total count of batches published by the producer.
        /// </summary>
        public int TotalBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of active batches.
        /// </summary>
        public int ActiveBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of confirmed (closed successfully) batches.
        /// </summary>
        public int ConfirmedBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of cancelled batches.
        /// </summary>
        public int CancelledBatchCount { get; set; }
    }

    /// <summary>
    /// Detailed metrics series entry grouped by period, category, and batch status.
    /// </summary>
    public class ProducerMetricsBreakdownDto
    {
        /// <summary>
        /// Gets or sets the calendar year of the period.
        /// </summary>
        public int PeriodYear { get; set; }

        /// <summary>
        /// Gets or sets the calendar month of the period.
        /// </summary>
        public int PeriodMonth { get; set; }

        /// <summary>
        /// Gets or sets the first day of the period for chart axes.
        /// </summary>
        public DateTime PeriodStartDate { get; set; }

        /// <summary>
        /// Gets or sets the product category identifier.
        /// </summary>
        public int CategoryId { get; set; }

        /// <summary>
        /// Gets or sets the product category display name.
        /// </summary>
        public string CategoryName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the batch lifecycle status.
        /// </summary>
        public string BatchStatus { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the confirmed revenue for this breakdown slice.
        /// </summary>
        public decimal ConfirmedRevenue { get; set; }

        /// <summary>
        /// Gets or sets the paid order count for this breakdown slice.
        /// </summary>
        public int PaidOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the sold package quantity for this breakdown slice.
        /// </summary>
        public int SoldPackageCount { get; set; }

        /// <summary>
        /// Gets or sets the total batch count for this breakdown slice.
        /// </summary>
        public int TotalBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the active batch count for this breakdown slice.
        /// </summary>
        public int ActiveBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the confirmed batch count for this breakdown slice.
        /// </summary>
        public int ConfirmedBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the cancelled batch count for this breakdown slice.
        /// </summary>
        public int CancelledBatchCount { get; set; }
    }
}