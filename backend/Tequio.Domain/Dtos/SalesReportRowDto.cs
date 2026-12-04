namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a single sales history row returned by USP_GetSalesReport.
    /// </summary>
    public class SalesReportRowDto
    {
        public int OrderId { get; set; }
        public string OrderFolio { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; }
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string BaseProductName { get; set; } = string.Empty;
        public int ProducerId { get; set; }
        public string ProducerFullName { get; set; } = string.Empty;
        public string BuyerFullName { get; set; } = string.Empty;
        public string DeliveryPointName { get; set; } = string.Empty;
        public int PackageCount { get; set; }
        public decimal TotalPaid { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public string DeliveryStatus { get; set; } = string.Empty;
    }
}