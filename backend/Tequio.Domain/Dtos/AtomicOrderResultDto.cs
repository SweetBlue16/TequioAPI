namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Represents the result returned by USP_CreateOrderAtomic after reserving stock.
    /// </summary>
    public class AtomicOrderResultDto
    {
        /// <summary>
        /// Unique identifier of the newly created order.
        /// </summary>
        public int OrderId { get; set; }

        /// <summary>
        /// Total amount calculated authoritatively on the database server.
        /// </summary>
        public decimal TotalPaid { get; set; }

        /// <summary>
        /// Collision-free delivery code generated for physical pickup validation.
        /// </summary>
        public string DeliveryCode { get; set; } = string.Empty;
    }
}