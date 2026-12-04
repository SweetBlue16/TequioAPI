namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Platform-wide dashboard payload for administrators, structured for chart rendering.
    /// </summary>
    public class AdminDashboardResponseDto
    {
        /// <summary>
        /// Gets or sets the consolidated global KPI summary.
        /// </summary>
        public AdminKpiSummaryDto Summary { get; set; } = new();

        /// <summary>
        /// Gets or sets the global transactional and batch breakdown by period and category.
        /// </summary>
        public List<AdminMetricsBreakdownDto> Breakdown { get; set; } = new();

        /// <summary>
        /// Gets or sets the active and total user counts grouped by platform role.
        /// </summary>
        public List<RoleUserMetricsDto> UsersByRole { get; set; } = new();

        /// <summary>
        /// Gets or sets optional delivery point performance metrics when returned by the database.
        /// </summary>
        public List<DeliveryPointPerformanceDto> DeliveryPointPerformance { get; set; } = new();
    }

    /// <summary>
    /// Consolidated platform-wide KPI indicators for the administrator dashboard.
    /// </summary>
    public class AdminKpiSummaryDto
    {
        /// <summary>
        /// Gets or sets the total confirmed transaction volume across the platform.
        /// </summary>
        public decimal ConfirmedTransactionVolume { get; set; }

        /// <summary>
        /// Gets or sets the total number of orders.
        /// </summary>
        public int TotalOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the count of paid orders.
        /// </summary>
        public int PaidOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the count of orders with pending payment.
        /// </summary>
        public int PendingPaymentOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the count of cancelled, failed, or refunded orders.
        /// </summary>
        public int CancelledOrFailedPaymentOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the count of physically delivered orders.
        /// </summary>
        public int DeliveredOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the count of orders pending physical delivery.
        /// </summary>
        public int PendingDeliveryOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the total quantity of packages sold.
        /// </summary>
        public int SoldPackageCount { get; set; }

        /// <summary>
        /// Gets or sets the total number of batches.
        /// </summary>
        public int TotalBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of active batches.
        /// </summary>
        public int ActiveBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of confirmed batches.
        /// </summary>
        public int ConfirmedBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of cancelled batches.
        /// </summary>
        public int CancelledBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the count of verified buyer accounts.
        /// </summary>
        public int ActiveBuyerCount { get; set; }

        /// <summary>
        /// Gets or sets the count of verified producer accounts.
        /// </summary>
        public int ActiveProducerCount { get; set; }

        /// <summary>
        /// Gets or sets the count of verified administrator accounts.
        /// </summary>
        public int ActiveAdminCount { get; set; }

        /// <summary>
        /// Gets or sets the count of verified master administrator accounts.
        /// </summary>
        public int ActiveMasterAdminCount { get; set; }

        /// <summary>
        /// Gets or sets the total count of verified users across all roles.
        /// </summary>
        public int TotalActiveUserCount { get; set; }
    }

    /// <summary>
    /// Global metrics series entry grouped by period and product category.
    /// </summary>
    public class AdminMetricsBreakdownDto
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
        /// Gets or sets the confirmed transaction volume for this slice.
        /// </summary>
        public decimal ConfirmedTransactionVolume { get; set; }

        /// <summary>
        /// Gets or sets the total order count for this slice.
        /// </summary>
        public int TotalOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the paid order count for this slice.
        /// </summary>
        public int PaidOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the pending payment order count for this slice.
        /// </summary>
        public int PendingPaymentOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the cancelled or failed payment order count for this slice.
        /// </summary>
        public int CancelledOrFailedPaymentOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the delivered order count for this slice.
        /// </summary>
        public int DeliveredOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the pending delivery order count for this slice.
        /// </summary>
        public int PendingDeliveryOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the sold package quantity for this slice.
        /// </summary>
        public int SoldPackageCount { get; set; }

        /// <summary>
        /// Gets or sets the total batch count for this slice.
        /// </summary>
        public int TotalBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the active batch count for this slice.
        /// </summary>
        public int ActiveBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the confirmed batch count for this slice.
        /// </summary>
        public int ConfirmedBatchCount { get; set; }

        /// <summary>
        /// Gets or sets the cancelled batch count for this slice.
        /// </summary>
        public int CancelledBatchCount { get; set; }
    }

    /// <summary>
    /// User activity counts grouped by platform role.
    /// </summary>
    public class RoleUserMetricsDto
    {
        /// <summary>
        /// Gets or sets the role identifier.
        /// </summary>
        public int RoleId { get; set; }

        /// <summary>
        /// Gets or sets the role name.
        /// </summary>
        public string RoleName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the number of verified (active) users with this role.
        /// </summary>
        public int ActiveUserCount { get; set; }

        /// <summary>
        /// Gets or sets the total number of registered users with this role.
        /// </summary>
        public int TotalUserCount { get; set; }
    }

    /// <summary>
    /// Performance metrics for a delivery point.
    /// </summary>
    public class DeliveryPointPerformanceDto
    {
        /// <summary>
        /// Gets or sets the delivery point identifier.
        /// </summary>
        public int DeliveryPointId { get; set; }

        /// <summary>
        /// Gets or sets the delivery point name.
        /// </summary>
        public string DeliveryPointName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the total number of batches assigned to the delivery point.
        /// </summary>
        public int BatchCount { get; set; }

        /// <summary>
        /// Gets or sets the total number of delivered orders at the delivery point.
        /// </summary>
        public int DeliveredOrderCount { get; set; }

        /// <summary>
        /// Gets or sets the confirmed transaction volume handled at the delivery point.
        /// </summary>
        public decimal ConfirmedTransactionVolume { get; set; }
    }
}