namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Optional query parameters used to filter dashboard statistical queries.
    /// </summary>
    public class MetricsDateFilterDto
    {
        /// <summary>
        /// Gets or sets the inclusive start date for the metrics range.
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// Gets or sets the inclusive end date for the metrics range.
        /// </summary>
        public DateTime? EndDate { get; set; }

        /// <summary>
        /// Gets or sets the optional product category identifier (used by the admin dashboard).
        /// </summary>
        public int? CategoryId { get; set; }
    }
}