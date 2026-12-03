using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload submitted by a producer to validate physical delivery.
    /// </summary>
    public class ValidateDeliveryRequestDto
    {
        /// <summary>
        /// Unique delivery code provided by the buyer at pickup.
        /// </summary>
        [Required(ErrorMessage = "El código de entrega es obligatorio.")]
        [StringLength(
            50,
            MinimumLength = 3,
            ErrorMessage = "El código de entrega debe tener entre 3 y 50 caracteres.")]
        public string DeliveryCode { get; set; } = string.Empty;
    }
}