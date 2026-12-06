using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload for publishing a new active batch.
    /// </summary>
    public class CreateBatchRequestDto
    {
        /// <summary>
        /// Gets or sets the base product identifier owned by the producer.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "Debes seleccionar un producto base válido.")]
        public int BaseProductId { get; set; }

        /// <summary>
        /// Gets or sets the active delivery point identifier.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "Debes seleccionar un punto de entrega válido.")]
        public int DeliveryPointId { get; set; }

        /// <summary>
        /// Gets or sets the display name of the batch.
        /// </summary>
        [Required(ErrorMessage = "El nombre del lote es obligatorio.")]
        [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre del lote debe tener entre 3 y 150 caracteres.")]
        public string BatchName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the campaign description for the batch.
        /// </summary>
        [Required(ErrorMessage = "La descripción del lote es obligatoria.")]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the minimum package goal required to confirm the batch.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "La meta mínima del lote debe ser al menos 1.")]
        public int MinimumGoal { get; set; }

        /// <summary>
        /// Gets or sets the UTC expiration date and time of the batch.
        /// </summary>
        [Required(ErrorMessage = "La fecha límite del lote es obligatoria.")]
        public DateTime Deadline { get; set; }

        /// <summary>
        /// Gets or sets the list of closed packages included in the batch.
        /// At least one package with a unique name is required, and the combined available stock
        /// across all packages must cover <see cref="MinimumGoal"/>.
        /// </summary>
        [Required(ErrorMessage = "Debes agregar al menos un paquete cerrado al lote.")]
        [MinLength(1, ErrorMessage = "El lote debe incluir al menos un paquete cerrado válido.")]
        public List<CreateBatchPackageDto> Packages { get; set; } = [];
    }
}