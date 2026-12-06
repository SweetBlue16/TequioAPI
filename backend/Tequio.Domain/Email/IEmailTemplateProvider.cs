using Tequio.Domain.Dtos;

namespace Tequio.Domain.Email;

/// <summary>
/// Renders localized plain-text and branded HTML email content for security codes and order receipts
/// independently from SMTP transport.
/// </summary>
public interface IEmailTemplateProvider
{
    /// <summary>
    /// Creates the subject, plain-text body, and HTML body for a security code email.
    /// </summary>
    /// <param name="request">The dynamic values and language requested for the email.</param>
    /// <returns>Localized email content.</returns>
    EmailContent CreateSecurityCodeEmail(SecurityCodeEmailRequest request);

    /// <summary>
    /// Creates the subject, plain-text body, and responsive HTML body for an order receipt email.
    /// </summary>
    /// <param name="receiptData">The confirmed order details to render in the receipt.</param>
    /// <returns>Formatted Spanish order receipt email content.</returns>
    EmailContent CreateOrderReceiptEmail(OrderReceiptEmailDto receiptData);
}