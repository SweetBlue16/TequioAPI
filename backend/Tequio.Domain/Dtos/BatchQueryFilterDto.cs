using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Query filter and pagination parameters for listing active batches.
    /// </summary>
    public class BatchQueryFilterDto
    {
        /// <summary>
        /// Gets or sets the optional free-text search term.
        /// </summary>
        [StringLength(150, ErrorMessage = "El texto de búsqueda no puede exceder los 150 caracteres.")]
        public string? Search { get; set; }

        /// <summary>
        /// Gets or sets the optional product category or parent category filter.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "La categoría indicada no es válida.")]
        public int? CategoryId { get; set; }

        /// <summary>
        /// Gets or sets the optional delivery point filter.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "El punto de entrega indicado no es válido.")]
        public int? DeliveryPointId { get; set; }

        /// <summary>
        /// Gets or sets the 1-based page number.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "El número de página debe ser mayor o igual a 1.")]
        public int Page { get; set; } = 1;

        /// <summary>
        /// Gets or sets the number of items per page.
        /// </summary>
        [Range(1, 100, ErrorMessage = "El tamaño de página debe estar entre 1 y 100.")]
        public int PageSize { get; set; } = 10;
    }
}