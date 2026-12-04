namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Query filter parameters for generating the PDF sales report.
    /// </summary>
    public class SalesReportFilterDto
    {
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
    }
}