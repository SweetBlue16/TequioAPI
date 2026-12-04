using System.Globalization;
using System.Net;
using System.Text;
using Tequio.Domain.Dtos;

namespace Tequio.Domain.Email;

/// <summary>
/// Provides templates for security code emails and HTML order receipts.
/// </summary>
public sealed class EmailTemplateProvider : IEmailTemplateProvider
{
    private static readonly CultureInfo MexicanCulture = CultureInfo.GetCultureInfo("es-MX");

    /// <inheritdoc />
    public EmailContent CreateSecurityCodeEmail(SecurityCodeEmailRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return IsEnglish(request.LanguageCode)
            ? CreateEnglishContent(request)
            : CreateSpanishContent(request);
    }

    /// <inheritdoc />
    public EmailContent CreateOrderReceiptEmail(OrderReceiptEmailDto receiptData)
    {
        ArgumentNullException.ThrowIfNull(receiptData);

        string greeting = string.IsNullOrWhiteSpace(receiptData.BuyerName)
                ? "Hola:"
                : $"Hola, {receiptData.BuyerName.Trim()}:";

        string formattedTotal = FormatCurrency(receiptData.TotalAmount);
        string deliveryLocation = BuildDeliveryLocationText(
            receiptData.DeliveryPointName,
            receiptData.DeliveryPointAddress);

        string businessHours = string.IsNullOrWhiteSpace(receiptData.DeliveryPointBusinessHours)
            ? "Consulta el horario directamente en tu historial de compras."
            : receiptData.DeliveryPointBusinessHours.Trim();

        string subject = $"Tu comprobante de compra en Tequio ({receiptData.OrderFolio})";
        string plainTextBody = CreateOrderReceiptPlainTextBody(
            greeting,
            receiptData,
            deliveryLocation,
            businessHours,
            formattedTotal);

        string htmlBody = CreateOrderReceiptHtmlBody(
            greeting,
            receiptData,
            deliveryLocation,
            businessHours,
            formattedTotal);

        return new EmailContent
        {
            Subject = subject,
            PlainTextBody = plainTextBody,
            HtmlBody = htmlBody
        };
    }

    private static EmailContent CreateSpanishContent(SecurityCodeEmailRequest request)
    {
        var (subject, codeDescription) = request.Type switch
        {
            SecurityCodeEmailType.AccountVerification =>
                ("Tu código de verificación de Tequio", "código de verificación"),
            SecurityCodeEmailType.PasswordRecovery =>
                ("Tu código para recuperar tu cuenta de Tequio", "código para recuperar tu cuenta"),
            SecurityCodeEmailType.AdminAuthorization =>
                ("Tu código de autorización de Tequio", "código de autorización"),
            SecurityCodeEmailType.TwoFactorAuthentication =>
                ("Tu código de seguridad de Tequio", "código de seguridad"),
            _ => throw new ArgumentOutOfRangeException(nameof(request), "El tipo de correo no es válido.")
        };

        var greeting = string.IsNullOrWhiteSpace(request.RecipientName)
            ? "Hola:"
            : $"Hola, {request.RecipientName.Trim()}:";

        var plainTextBody = $"""
            {greeting}

            Tu {codeDescription} de Tequio es:

            {request.VerificationCode}

            Este código estará disponible durante {request.ExpirationMinutes} minutos.

            Si tú no solicitaste este código, puedes ignorar este correo.
            """;

        return new EmailContent
        {
            Subject = subject,
            PlainTextBody = plainTextBody,
            HtmlBody = CreateHtmlBody(
                "es",
                greeting,
                $"Tu {codeDescription} de Tequio es:",
                request.VerificationCode,
                $"Este código estará disponible durante {request.ExpirationMinutes} minutos.",
                "Si tú no solicitaste este código, puedes ignorar este correo.")
        };
    }

    private static EmailContent CreateEnglishContent(SecurityCodeEmailRequest request)
    {
        var (subject, codeDescription) = request.Type switch
        {
            SecurityCodeEmailType.AccountVerification =>
                ("Your Tequio verification code", "verification code"),
            SecurityCodeEmailType.PasswordRecovery =>
                ("Your code to recover your Tequio account", "account recovery code"),
            SecurityCodeEmailType.AdminAuthorization =>
                ("Your Tequio authorization code", "authorization code"),
            SecurityCodeEmailType.TwoFactorAuthentication =>
                ("Your Tequio security code", "security code"),
            _ => throw new ArgumentOutOfRangeException(nameof(request), "The email type is not valid.")
        };

        var greeting = string.IsNullOrWhiteSpace(request.RecipientName)
            ? "Hello:"
            : $"Hello, {request.RecipientName.Trim()}:";

        var plainTextBody = $"""
            {greeting}

            Your Tequio {codeDescription} is:

            {request.VerificationCode}

            This code will be available for {request.ExpirationMinutes} minutes.

            If you did not request this code, you can ignore this email.
            """;

        return new EmailContent
        {
            Subject = subject,
            PlainTextBody = plainTextBody,
            HtmlBody = CreateHtmlBody(
                "en",
                greeting,
                $"Your Tequio {codeDescription} is:",
                request.VerificationCode,
                $"This code will be available for {request.ExpirationMinutes} minutes.",
                "If you did not request this code, you can ignore this email.")
        };
    }

    private static string CreateHtmlBody(
        string languageCode,
        string greeting,
        string introduction,
        string verificationCode,
        string expirationMessage,
        string ignoredRequestMessage)
    {
        return $"""
            <!doctype html>
            <html lang="{languageCode}">
            <body style="font-family: Arial, sans-serif; color: #18110A; line-height: 1.5;">
                <p>{WebUtility.HtmlEncode(greeting)}</p>
                <p>{WebUtility.HtmlEncode(introduction)}</p>
                <p style="font-size: 28px; font-weight: bold; letter-spacing: 6px;">
                    {WebUtility.HtmlEncode(verificationCode)}
                </p>
                <p>{WebUtility.HtmlEncode(expirationMessage)}</p>
                <p>{WebUtility.HtmlEncode(ignoredRequestMessage)}</p>
            </body>
            </html>
            """;
    }

    private static string CreateOrderReceiptPlainTextBody(
            string greeting,
            OrderReceiptEmailDto receiptData,
            string deliveryLocation,
            string businessHours,
            string formattedTotal)
    {
        var builder = new StringBuilder();
        builder.AppendLine(greeting);
        builder.AppendLine();
        builder.AppendLine("Gracias por tu compra en Tequio. Aquí tienes tu comprobante electrónico.");
        builder.AppendLine();
        builder.AppendLine($"Folio de la orden: {receiptData.OrderFolio}");
        builder.AppendLine($"Código de entrega: {receiptData.DeliveryCode}");
        builder.AppendLine();
        builder.AppendLine("Paquetes comprados:");

        foreach (OrderReceiptPackageItemDto package in receiptData.Packages)
        {
            string lineSubtotal = FormatCurrency(package.Subtotal);
            builder.AppendLine($"- {package.PackageName} (x{package.Quantity}): {lineSubtotal}");
        }

        builder.AppendLine();
        builder.AppendLine($"Total pagado: {formattedTotal}");
        builder.AppendLine();
        builder.AppendLine("Punto de entrega:");
        builder.AppendLine(deliveryLocation);
        builder.AppendLine($"Horario de atención: {businessHours}");
        builder.AppendLine();
        builder.AppendLine("Muestra tu código de entrega al productor cuando recojas tu pedido.");

        return builder.ToString();
    }

    private static string CreateOrderReceiptHtmlBody(
            string greeting,
            OrderReceiptEmailDto receiptData,
            string deliveryLocation,
            string businessHours,
            string formattedTotal)
    {
        var packageRows = new StringBuilder();

        foreach (OrderReceiptPackageItemDto package in receiptData.Packages)
        {
            string encodedName = WebUtility.HtmlEncode(package.PackageName);
            string encodedQuantity = WebUtility.HtmlEncode(
                package.Quantity.ToString(CultureInfo.InvariantCulture));
            string encodedSubtotal = WebUtility.HtmlEncode(FormatCurrency(package.Subtotal));

            packageRows.AppendLine(
                "<tr>" +
                "<td style=\"padding: 12px 8px; border-bottom: 1px solid #EFE7DC; " +
                "font-size: 16px; color: #18110A;\">" + encodedName + "</td>" +
                "<td style=\"padding: 12px 8px; border-bottom: 1px solid #EFE7DC; " +
                "font-size: 16px; color: #18110A; text-align: center;\">" + encodedQuantity + "</td>" +
                "<td style=\"padding: 12px 8px; border-bottom: 1px solid #EFE7DC; " +
                "font-size: 16px; color: #18110A; text-align: right; white-space: nowrap;\">" +
                encodedSubtotal + "</td>" +
                "</tr>");
        }

        string encodedGreeting = WebUtility.HtmlEncode(greeting);
        string encodedFolio = WebUtility.HtmlEncode(receiptData.OrderFolio);
        string encodedDeliveryCode = WebUtility.HtmlEncode(receiptData.DeliveryCode);
        string encodedTotal = WebUtility.HtmlEncode(formattedTotal);
        string encodedLocation = WebUtility.HtmlEncode(deliveryLocation);
        string encodedHours = WebUtility.HtmlEncode(businessHours);

        return $"""
                <!doctype html>
                <html lang="es">
                <head>
                    <meta charset="utf-8" />
                    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                    <title>Comprobante de compra Tequio</title>
                </head>
                <body style="margin: 0; padding: 0; background-color: #FFFDF9; color: #18110A; font-family: 'Plus Jakarta Sans', Arial, sans-serif; font-size: 16px; line-height: 1.6;">
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; padding: 24px 12px;">
                        <tr>
                            <td align="center">
                                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width: 600px; background-color: #FFFFFF; border-radius: 12px; border: 1px solid #EFE7DC; overflow: hidden;">
                                    <tr>
                                        <td style="background-color: #D9481E; padding: 24px 28px; color: #FFFFFF;">
                                            <h1 style="margin: 0; font-family: 'Plus Jakarta Sans', Arial, sans-serif; font-size: 24px; font-weight: 700; color: #FFFFFF;">
                                                Tequio
                                            </h1>
                                            <p style="margin: 6px 0 0 0; font-size: 16px; color: #FFFFFF;">
                                                Comprobante electrónico de tu compra
                                            </p>
                                        </td>
                                    </tr>
                                    <tr>
                                        <td style="padding: 28px;">
                                            <p style="margin: 0 0 12px 0; font-size: 16px; color: #18110A;">
                                                {encodedGreeting}
                                            </p>
                                            <p style="margin: 0 0 20px 0; font-size: 16px; color: #18110A;">
                                                Registramos tu compra correctamente. Guarda este correo y muestra tu código cuando recojas tu pedido.
                                            </p>
                                            <p style="margin: 0 0 20px 0; font-size: 16px; color: #18110A;">
                                                <strong style="color: #D9481E;">Folio de la orden:</strong> {encodedFolio}
                                            </p>
                                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #1E6F43; border-radius: 10px; margin-bottom: 24px;">
                                                <tr>
                                                    <td style="padding: 20px; text-align: center; color: #FFFFFF;">
                                                        <p style="margin: 0 0 6px 0; font-size: 16px; font-weight: 600; color: #FFFFFF;">
                                                            Código único de entrega física
                                                        </p>
                                                        <p style="margin: 0; font-size: 26px; font-weight: 700; letter-spacing: 3px; color: #FFFFFF;">
                                                            {encodedDeliveryCode}
                                                        </p>
                                                    </td>
                                                </tr>
                                            </table>
                                            <h2 style="margin: 0 0 12px 0; font-size: 18px; font-weight: 700; color: #D9481E;">
                                                Paquetes comprados
                                            </h2>
                                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border-collapse: collapse; margin-bottom: 16px;">
                                                <thead>
                                                    <tr>
                                                        <th align="left" style="padding: 10px 8px; border-bottom: 2px solid #D9481E; font-size: 16px; color: #18110A;">Paquete</th>
                                                        <th align="center" style="padding: 10px 8px; border-bottom: 2px solid #D9481E; font-size: 16px; color: #18110A;">Cantidad</th>
                                                        <th align="right" style="padding: 10px 8px; border-bottom: 2px solid #D9481E; font-size: 16px; color: #18110A;">Subtotal</th>
                                                    </tr>
                                                </thead>
                                                <tbody>
                                                    {packageRows}
                                                </tbody>
                                            </table>
                                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="margin-bottom: 24px;">
                                                <tr>
                                                    <td style="padding: 10px 8px; font-size: 18px; font-weight: 700; color: #18110A;">
                                                        Total pagado
                                                    </td>
                                                    <td align="right" style="padding: 10px 8px; font-size: 18px; font-weight: 700; color: #1E6F43; white-space: nowrap;">
                                                        {encodedTotal}
                                                    </td>
                                                </tr>
                                            </table>
                                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; border: 1px solid #EFE7DC; border-radius: 10px;">
                                                <tr>
                                                    <td style="padding: 18px;">
                                                        <h2 style="margin: 0 0 8px 0; font-size: 18px; font-weight: 700; color: #D9481E;">
                                                            Punto de entrega
                                                        </h2>
                                                        <p style="margin: 0 0 8px 0; font-size: 16px; color: #18110A;">
                                                            <strong>Dirección:</strong> {encodedLocation}
                                                        </p>
                                                        <p style="margin: 0; font-size: 16px; color: #18110A;">
                                                            <strong>Horario:</strong> {encodedHours}
                                                        </p>
                                                    </td>
                                                </tr>
                                            </table>
                                            <p style="margin: 24px 0 0 0; font-size: 16px; color: #18110A;">
                                                Gracias por apoyar directamente a los productores locales en Tequio.
                                            </p>
                                        </td>
                                    </tr>
                                </table>
                            </td>
                        </tr>
                    </table>
                </body>
                </html>
                """;
    }

    private static string FormatCurrency(decimal amount)
    {
        return $"{amount.ToString("C2", MexicanCulture)} MXN";
    }

    private static string BuildDeliveryLocationText(string name, string address)
    {
        bool hasName = !string.IsNullOrWhiteSpace(name);
        bool hasAddress = !string.IsNullOrWhiteSpace(address);

        if (hasName && hasAddress)
        {
            return $"{name.Trim()} — {address.Trim()}";
        }

        if (hasAddress)
        {
            return address.Trim();
        }

        if (hasName)
        {
            return name.Trim();
        }

        return "Consulta la dirección en tu historial de compras.";
    }

    private static bool IsEnglish(string? languageCode)
    {
        if (string.IsNullOrWhiteSpace(languageCode))
        {
            return false;
        }

        var primaryLanguage = languageCode.Split(['-', '_'], 2)[0];
        return primaryLanguage.Equals("en", StringComparison.OrdinalIgnoreCase);
    }
}
