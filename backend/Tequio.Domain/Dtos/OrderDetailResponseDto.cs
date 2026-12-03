namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents a single package line inside a buyer order receipt.
    /// </summary>
    public class OrderDetailResponseDto
    {
        /// <summary>
        /// Unique identifier of the order detail record.
        /// </summary>
        public int OrderDetailId { get; set; }

        /// <summary>
        /// Parent order identifier.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Purchased package identifier.
        /// </summary>
        public int PackageId { get; set; }

        /// <summary>
        /// Display name of the purchased package.
        /// </summary>
        public string PackageName { get; set; } = string.Empty;

        /// <summary>
        /// Quantity of packages purchased.
        /// </summary>
        public int Quantity { get; set; }

        /// <summary>
        /// Unit price applied at the time of purchase.
        /// </summary>
        public decimal UnitPrice { get; set; }

        /// <summary>
        /// Calculated line subtotal.
        /// </summary>
        public decimal Subtotal { get; set; }
    }
}