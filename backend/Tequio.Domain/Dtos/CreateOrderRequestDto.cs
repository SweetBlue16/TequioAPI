using System.ComponentModel.DataAnnotations;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload for creating an atomic order during checkout.
    /// </summary>
    public class CreateOrderRequestDto
    {
        /// <summary>
        /// Identifier of the active batch being purchased.
        /// </summary>
        [Range(1, int.MaxValue, ErrorMessage = "Debes seleccionar un lote válido.")]
        public int BatchId { get; set; }

        /// <summary>
        /// Collection of closed packages and quantities requested by the buyer.
        /// </summary>
        [Required(ErrorMessage = "Debes seleccionar al menos un paquete para realizar tu compra.")]
        [MinLength(1, ErrorMessage = "Debes seleccionar al menos un paquete para realizar tu compra.")]
        public List<OrderPackageItemDto> Packages { get; set; } = new();

        /// <summary>
        /// Optional pre-generated payment reference token from Stripe Sandbox.
        /// </summary>
        [MaxLength(255, ErrorMessage = "La referencia de pago no puede exceder los 255 caracteres.")]
        public string? PaymentReference { get; set; }
    }
}