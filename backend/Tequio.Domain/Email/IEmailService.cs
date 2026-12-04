using Tequio.Domain.Dtos;

namespace Tequio.Domain.Email;

/// <summary>
/// Defines asynchronous delivery of transactional and security emails.
/// </summary>
public interface IEmailService
{
    /// <summary>
    /// Sends an existing six-digit security code to the requested recipient.
    /// </summary>
    /// <param name="request">The recipient, code, purpose, language, and validity information.</param>
    /// <param name="cancellationToken">A token that can cancel the delivery operation.</param>
    Task SendSecurityCodeAsync(
        SecurityCodeEmailRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an HTML order receipt email to the buyer after a confirmed purchase.
    /// </summary>
    /// <param name="receiptData">The order receipt details, packages, delivery point, and validation code.</param>
    /// <param name="cancellationToken">A token that can cancel the delivery operation.</param>
    Task SendOrderReceiptEmailAsync(
        OrderReceiptEmailDto receiptData,
        CancellationToken cancellationToken = default);
}
