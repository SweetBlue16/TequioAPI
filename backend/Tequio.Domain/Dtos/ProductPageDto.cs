namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Paginated response wrapper containing base products and pagination metadata.
    /// </summary>
    public class ProductPageDto
    {
        /// <summary>
        /// Gets or sets the zero-based page index returned by the underlying stored procedure.
        /// </summary>
        public int PageIndex { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of products included per page.
        /// </summary>
        public int PageSize { get; set; }

        /// <summary>
        /// Gets or sets the total count of products matching the query criteria.
        /// </summary>
        public int ItemCount { get; set; }

        /// <summary>
        /// Gets or sets the collection of base products in the current page.
        /// </summary>
        public required IEnumerable<ProductDto> Products { get; set; }
    }
}