namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Optional date range query parameters for filtering the downloadable PDF sales report.
    /// </summary>
    public class SalesReportFilterDto
    {
        /// <summary>
        /// Gets or sets the optional inclusive start date of the reporting period.
        /// </summary>
        public DateTime? StartDate { get; set; }

        /// <summary>
        /// Gets or sets the optional inclusive end date of the reporting period.
        /// </summary>
        public DateTime? EndDate { get; set; }
    }
}