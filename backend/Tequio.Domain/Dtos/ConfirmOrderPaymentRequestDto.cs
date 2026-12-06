using System.ComponentModel.DataAnnotations;
using Tequio.Domain.Constants;

namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Request payload used to confirm an order payment after Stripe Sandbox succeeds.
    /// </summary>
    public sealed class ConfirmOrderPaymentRequestDto
    {
        /// <summary>
        /// Stripe Sandbox payment intent identifier.
        /// </summary>
        [Required(ErrorMessage = ErrorMessages.PaymentIntentIdRequired)]
        [MaxLength(255)]
        public string PaymentIntentId { get; set; } = string.Empty;
    }
}