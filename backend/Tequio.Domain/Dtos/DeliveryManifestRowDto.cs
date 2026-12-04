namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a single delivery manifest row returned by USP_GetDeliveryManifest.
    /// </summary>
    public class DeliveryManifestRowDto
    {
        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;
        public string BatchStatus { get; set; } = string.Empty;
        public DateTime BatchDeadline { get; set; }
        public int BatchMinimumGoal { get; set; }
        public string BaseProductName { get; set; } = string.Empty;
        public string MeasurementUnit { get; set; } = string.Empty;
        public int DeliveryPointId { get; set; }
        public string DeliveryPointName { get; set; } = string.Empty;
        public string DeliveryPointAddress { get; set; } = string.Empty;
        public string DeliveryPointCity { get; set; } = string.Empty;
        public string? DeliveryPointBusinessHours { get; set; }
        public int ProducerId { get; set; }
        public string ProducerFullName { get; set; } = string.Empty;
        public string ProducerEmail { get; set; } = string.Empty;
        public string? ProducerPhoneNumber { get; set; }
        public int OrderId { get; set; }
        public string OrderFolio { get; set; } = string.Empty;
        public int BuyerId { get; set; }
        public string BuyerFullName { get; set; } = string.Empty;
        public string BuyerEmail { get; set; } = string.Empty;
        public string? BuyerPhoneNumber { get; set; }
        public DateTime TransactionDate { get; set; }
        public int OrderDetailId { get; set; }
        public int PackageId { get; set; }
        public string PackageName { get; set; } = string.Empty;
        public decimal PackageContent { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineSubtotal { get; set; }
        public decimal OrderTotalPaid { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public string DeliveryStatus { get; set; } = string.Empty;
        public string? DeliveryCode { get; set; }
        public DateTime? DeliveryValidationDate { get; set; }
    }
}