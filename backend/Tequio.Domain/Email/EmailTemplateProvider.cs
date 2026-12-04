using System.Drawing;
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
    /// <summary>
    /// Content-ID used to reference the inline Tequio brand logo in HTML emails.
    /// </summary>
    public const string BrandLogoContentId = "tequio-logo";

    private const string FontFamilyStack =
        "'Plus Jakarta Sans', system-ui, -apple-system, BlinkMacSystemFont, 'Segoe UI', Arial, sans-serif";
    private const string GoogleFontsUrl =
            "https://fonts.googleapis.com/css2?family=Plus+Jakarta+Sans:wght@400;500;700;800&display=swap";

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

        string producerName = string.IsNullOrWhiteSpace(receiptData.ProducerName)
            ? "Productor local de Tequio"
            : receiptData.ProducerName.Trim();

        DateTime effectiveDate = receiptData.PurchaseDate == default
            ? DateTime.UtcNow
            : receiptData.PurchaseDate;

        string formattedDate = FormatSpanishDate(effectiveDate);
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
            producerName,
            formattedDate,
            deliveryLocation,
            businessHours,
            formattedTotal);

        string htmlBody = CreateOrderReceiptHtmlBody(
            greeting,
            receiptData,
            producerName,
            formattedDate,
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
        var (subject, badgeText, codeDescription) = request.Type switch
        {
            SecurityCodeEmailType.AccountVerification =>
                ("Tu código de verificación de Tequio", "Verificación de cuenta", "código de verificación"),
            SecurityCodeEmailType.PasswordRecovery =>
                ("Tu código para recuperar tu cuenta de Tequio", "Recuperación de cuenta", "código para recuperar tu cuenta"),
            SecurityCodeEmailType.AdminAuthorization =>
                ("Tu código de autorización de Tequio", "Autorización administrativa", "código de autorización"),
            SecurityCodeEmailType.TwoFactorAuthentication =>
                ("Tu código de seguridad de Tequio", "Código de seguridad", "código de seguridad"),
            _ => throw new ArgumentOutOfRangeException(nameof(request), "El tipo de correo no es válido.")
        };

        string greeting = string.IsNullOrWhiteSpace(request.RecipientName)
            ? "Hola:"
            : $"Hola, {request.RecipientName.Trim()}:";

        string plainTextBody = $"""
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
            HtmlBody = CreateSecurityCodeHtmlBody(
                "es",
                subject,
                badgeText,
                greeting,
                $"Tu {codeDescription} de Tequio es:",
                "Código de seguridad",
                request.VerificationCode,
                $"Vigencia: este código estará disponible durante {request.ExpirationMinutes} minutos.",
                "Si tú no solicitaste este código, puedes ignorar este correo con tranquilidad.",
                "Tequio · Comercio directo con productores locales")
        };
    }

    private static EmailContent CreateEnglishContent(SecurityCodeEmailRequest request)
    {
        var (subject, badgeText, codeDescription) = request.Type switch
        {
            SecurityCodeEmailType.AccountVerification =>
                ("Your Tequio verification code", "Account verification", "verification code"),
            SecurityCodeEmailType.PasswordRecovery =>
                ("Your code to recover your Tequio account", "Account recovery", "account recovery code"),
            SecurityCodeEmailType.AdminAuthorization =>
                ("Your Tequio authorization code", "Admin authorization", "authorization code"),
            SecurityCodeEmailType.TwoFactorAuthentication =>
                ("Your Tequio security code", "Security code", "security code"),
            _ => throw new ArgumentOutOfRangeException(nameof(request), "The email type is not valid.")
        };

        string greeting = string.IsNullOrWhiteSpace(request.RecipientName)
            ? "Hello:"
            : $"Hello, {request.RecipientName.Trim()}:";

        string plainTextBody = $"""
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
            HtmlBody = CreateSecurityCodeHtmlBody(
                "en",
                subject,
                badgeText,
                greeting,
                $"Your Tequio {codeDescription} is:",
                "Security code",
                request.VerificationCode,
                $"Expiration: this code will be available for {request.ExpirationMinutes} minutes.",
                "If you did not request this code, you can safely ignore this email.",
                "Tequio · Direct commerce with local producers")
        };
    }

    private static string CreateSecurityCodeHtmlBody(
            string languageCode,
            string title,
            string badgeText,
            string greeting,
            string introduction,
            string codeLabel,
            string verificationCode,
            string expirationMessage,
            string ignoredRequestMessage,
            string footerText)
    {
        string encodedTitle = WebUtility.HtmlEncode(title);
        string encodedBadge = WebUtility.HtmlEncode(badgeText);
        string encodedGreeting = WebUtility.HtmlEncode(greeting);
        string encodedIntroduction = WebUtility.HtmlEncode(introduction);
        string encodedCodeLabel = WebUtility.HtmlEncode(codeLabel);
        string encodedCode = WebUtility.HtmlEncode(verificationCode);
        string encodedExpiration = WebUtility.HtmlEncode(expirationMessage);
        string encodedIgnored = WebUtility.HtmlEncode(ignoredRequestMessage);
        string encodedFooter = WebUtility.HtmlEncode(footerText);

        string bodyContent = $"""
                <tr>
                    <td style="padding: 24px 24px 20px 24px; border-bottom: 1px solid #F0ECE4; background-color: #FFFFFF; background-image: linear-gradient(#FFFFFF, #FFFFFF);">
                        <div style="margin: 0 0 14px 0;">
                            {BuildBrandLogoHtml()}
                        </div>
                        <div>
                            <span style="display: inline-block; padding: 6px 14px; background-color: #FFF4EE; background-image: linear-gradient(#FFF4EE, #FFF4EE); border: 1px solid #D9481E; border-radius: 9999px; font-size: 14px; font-weight: 700; line-height: 1.2; color: #D9481E; white-space: nowrap;">
                                {encodedBadge}
                            </span>
                        </div>
                    </td>
                </tr>
                <tr>
                    <td style="padding: 24px; background-color: #FFFFFF; background-image: linear-gradient(#FFFFFF, #FFFFFF);">
                        <p style="margin: 0 0 10px 0; font-size: 18px; font-weight: 700; line-height: 1.35; color: #18110A;">
                            {encodedGreeting}
                        </p>
                        <p style="margin: 0 0 22px 0; font-size: 16px; font-weight: 400; line-height: 1.5; color: #63584F;">
                            {encodedIntroduction}
                        </p>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); border: 2px solid #D9481E; border-radius: 14px; margin-bottom: 20px;">
                            <tr>
                                <td style="padding: 22px 16px; text-align: center;">
                                    <p style="margin: 0 0 8px 0; font-size: 14px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.8px; color: #63584F;">
                                        {encodedCodeLabel}
                                    </p>
                                    <p style="margin: 0; font-size: 32px; font-weight: 800; letter-spacing: 8px; line-height: 1.2; color: #18110A;">
                                        {encodedCode}
                                    </p>
                                </td>
                            </tr>
                        </table>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFF9E6; background-image: linear-gradient(#FFF9E6, #FFF9E6); border: 1px solid #FFB703; border-left: 4px solid #FFB703; border-radius: 14px; margin-bottom: 20px;">
                            <tr>
                                <td style="padding: 14px 16px; font-size: 15px; font-weight: 500; line-height: 1.5; color: #18110A;">
                                    {encodedExpiration}
                                </td>
                            </tr>
                        </table>
                        <p style="margin: 0; font-size: 14px; font-weight: 400; line-height: 1.5; color: #63584F;">
                            {encodedIgnored}
                        </p>
                    </td>
                </tr>
                """;

        return BuildBrandedEmailShell(languageCode, encodedTitle, bodyContent, encodedFooter);
    }

    private static string CreateOrderReceiptPlainTextBody(
            string greeting,
            OrderReceiptEmailDto receiptData,
            string producerName,
            string formattedDate,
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
        builder.AppendLine($"Fecha de compra: {formattedDate}");
        builder.AppendLine($"Productor: {producerName}");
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
            string producerName,
            string formattedDate,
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
                "<td style=\"padding: 14px 10px; border-bottom: 1px solid #F0ECE4; " +
                "font-size: 16px; font-weight: 500; color: #18110A;\">" + encodedName + "</td>" +
                "<td style=\"padding: 14px 10px; border-bottom: 1px solid #F0ECE4; " +
                "font-size: 16px; font-weight: 500; color: #63584F; text-align: center;\">" +
                encodedQuantity + "</td>" +
                "<td style=\"padding: 14px 10px; border-bottom: 1px solid #F0ECE4; " +
                "font-size: 16px; font-weight: 700; color: #18110A; text-align: right; " +
                "white-space: nowrap;\">" + encodedSubtotal + "</td>" +
                "</tr>");
        }

        string encodedGreeting = WebUtility.HtmlEncode(greeting);
        string encodedFolio = WebUtility.HtmlEncode(receiptData.OrderFolio);
        string encodedProducer = WebUtility.HtmlEncode(producerName);
        string encodedDate = WebUtility.HtmlEncode(formattedDate);
        string encodedDeliveryCode = WebUtility.HtmlEncode(receiptData.DeliveryCode);
        string encodedTotal = WebUtility.HtmlEncode(formattedTotal);
        string encodedLocation = WebUtility.HtmlEncode(deliveryLocation);
        string encodedHours = WebUtility.HtmlEncode(businessHours);
        string encodedFooter = WebUtility.HtmlEncode(
            "Tequio · Gracias por apoyar directamente a los productores locales");

        string bodyContent = $"""
                <tr>
                    <td style="padding: 24px 24px 20px 24px; border-bottom: 1px solid #F0ECE4; background-color: #FFFFFF; background-image: linear-gradient(#FFFFFF, #FFFFFF);">
                        <div style="margin: 0 0 14px 0;">
                            {BuildBrandLogoHtml()}
                        </div>
                        <div style="margin: 0 0 16px 0;">
                            <span style="display: inline-block; padding: 6px 14px; background-color: #EEF6F1; background-image: linear-gradient(#EEF6F1, #EEF6F1); border: 1px solid #1E6F43; border-radius: 9999px; font-size: 14px; font-weight: 700; line-height: 1.2; color: #1E6F43; white-space: nowrap;">
                                Compra confirmada
                            </span>
                        </div>
                        <h1 style="margin: 0 0 14px 0; font-size: 26px; font-weight: 800; line-height: 1.25; color: #18110A;">
                            Tu comprobante de compra
                        </h1>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); border: 1px solid #F0ECE4; border-radius: 14px;">
                            <tr>
                                <td style="padding: 14px 18px;">
                                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0">
                                        <tr>
                                            <td style="padding: 4px 0; font-size: 15px; font-weight: 500; color: #63584F;">
                                                Folio de la orden:
                                            </td>
                                            <td align="right" style="padding: 4px 0; font-size: 15px; font-weight: 800; color: #D9481E;">
                                                {encodedFolio}
                                            </td>
                                        </tr>
                                        <tr>
                                            <td style="padding: 4px 0; font-size: 15px; font-weight: 500; color: #63584F;">
                                                Fecha de compra:
                                            </td>
                                            <td align="right" style="padding: 4px 0; font-size: 15px; font-weight: 700; color: #18110A;">
                                                {encodedDate}
                                            </td>
                                        </tr>
                                        <tr>
                                            <td style="padding: 4px 0; font-size: 15px; font-weight: 500; color: #63584F;">
                                                Productor:
                                            </td>
                                            <td align="right" style="padding: 4px 0; font-size: 15px; font-weight: 700; color: #18110A;">
                                                {encodedProducer}
                                            </td>
                                        </tr>
                                    </table>
                                </td>
                            </tr>
                        </table>
                    </td>
                </tr>
                <tr>
                    <td style="padding: 24px; background-color: #FFFFFF; background-image: linear-gradient(#FFFFFF, #FFFFFF);">
                        <p style="margin: 0 0 8px 0; font-size: 18px; font-weight: 700; line-height: 1.35; color: #18110A;">
                            {encodedGreeting}
                        </p>
                        <p style="margin: 0 0 24px 0; font-size: 16px; font-weight: 400; line-height: 1.5; color: #63584F;">
                            Registramos tu compra correctamente. Guarda este correo y muestra tu código al productor cuando recojas tu pedido.
                        </p>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #1E6F43; background-image: linear-gradient(#1E6F43, #1E6F43); border-radius: 14px; margin-bottom: 28px;">
                            <tr>
                                <td style="padding: 22px 20px; text-align: center; color: #FFFFFF;">
                                    <p style="margin: 0 0 8px 0; font-size: 14px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.8px; color: #FFFFFF;">
                                        Código único de entrega física
                                    </p>
                                    <p style="margin: 0 0 8px 0; font-size: 28px; font-weight: 800; letter-spacing: 3px; line-height: 1.2; color: #FFFFFF;">
                                        {encodedDeliveryCode}
                                    </p>
                                    <p style="margin: 0; font-size: 14px; font-weight: 500; color: #EAF5EE;">
                                        Compártelo únicamente al recibir tus productos en el punto de entrega.
                                    </p>
                                </td>
                            </tr>
                        </table>
                        <h2 style="margin: 0 0 12px 0; font-size: 20px; font-weight: 800; line-height: 1.25; color: #18110A;">
                            Paquetes comprados
                        </h2>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border-collapse: collapse; margin-bottom: 12px;">
                            <thead>
                                <tr>
                                    <th align="left" style="padding: 10px 10px; border-bottom: 2px solid #F0ECE4; font-size: 14px; font-weight: 700; color: #63584F; text-transform: uppercase; letter-spacing: 0.4px;">
                                        Paquete
                                    </th>
                                    <th align="center" style="padding: 10px 10px; border-bottom: 2px solid #F0ECE4; font-size: 14px; font-weight: 700; color: #63584F; text-transform: uppercase; letter-spacing: 0.4px;">
                                        Cantidad
                                    </th>
                                    <th align="right" style="padding: 10px 10px; border-bottom: 2px solid #F0ECE4; font-size: 14px; font-weight: 700; color: #63584F; text-transform: uppercase; letter-spacing: 0.4px;">
                                        Subtotal
                                    </th>
                                </tr>
                            </thead>
                            <tbody>
                                {packageRows}
                            </tbody>
                        </table>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); border: 1px solid #F0ECE4; border-radius: 14px; margin-bottom: 28px;">
                            <tr>
                                <td style="padding: 16px 18px; font-size: 18px; font-weight: 800; color: #18110A;">
                                    Total pagado
                                </td>
                                <td align="right" style="padding: 16px 18px; font-size: 20px; font-weight: 800; color: #D9481E; white-space: nowrap;">
                                    {encodedTotal}
                                </td>
                            </tr>
                        </table>
                        <h2 style="margin: 0 0 12px 0; font-size: 20px; font-weight: 800; line-height: 1.25; color: #18110A;">
                            Punto de entrega
                        </h2>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); border: 1px solid #F0ECE4; border-radius: 14px; margin-bottom: 14px;">
                            <tr>
                                <td style="padding: 18px;">
                                    <p style="margin: 0 0 4px 0; font-size: 14px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.4px; color: #63584F;">
                                        Dirección
                                    </p>
                                    <p style="margin: 0; font-size: 16px; font-weight: 500; line-height: 1.5; color: #18110A;">
                                        {encodedLocation}
                                    </p>
                                </td>
                            </tr>
                        </table>
                        <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFF9E6; background-image: linear-gradient(#FFF9E6, #FFF9E6); border: 1px solid #FFB703; border-left: 4px solid #FFB703; border-radius: 14px;">
                            <tr>
                                <td style="padding: 16px 18px;">
                                    <p style="margin: 0 0 4px 0; font-size: 14px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.4px; color: #63584F;">
                                        Horario de atención
                                    </p>
                                    <p style="margin: 0; font-size: 16px; font-weight: 700; line-height: 1.5; color: #18110A;">
                                        {encodedHours}
                                    </p>
                                </td>
                            </tr>
                        </table>
                    </td>
                </tr>
                """;

        return BuildBrandedEmailShell("es", "Comprobante de compra Tequio", bodyContent, encodedFooter);
    }

    private static string BuildBrandLogoHtml()
    {
        return "<span style=\"display: inline-block; padding: 6px 12px; background-color: #FFFFFF; " +
            "background-image: linear-gradient(#FFFFFF, #FFFFFF); border-radius: 12px;\">" +
            $"<img src=\"cid:{BrandLogoContentId}\" alt=\"Tequio\" height=\"34\" " +
            "style=\"display: block; height: 34px; width: auto; max-width: 160px; border: 0; " +
            "font-size: 24px; font-weight: 800; color: #18110A;\" />" +
            "</span>";
    }

    private static string BuildBrandedEmailShell(
            string languageCode,
            string encodedTitle,
            string bodyContent,
            string encodedFooter)
    {
        return $$"""
                <!doctype html>
                <html lang="{{languageCode}}">
                <head>
                    <meta charset="utf-8" />
                    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                    <meta name="color-scheme" content="light only" />
                    <meta name="supported-color-schemes" content="light only" />
                    <title>{{encodedTitle}}</title>
                    <link href="{{GoogleFontsUrl}}" rel="stylesheet" />
                    <style>
                        :root {
                            color-scheme: light only;
                            supported-color-schemes: light only;
                        }
                    </style>
                </head>
                <body style="margin: 0; padding: 0; background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); color: #18110A; font-family: {{FontFamilyStack}}; font-size: 16px; line-height: 1.5; -webkit-font-smoothing: antialiased;">
                    <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); padding: 20px 12px;">
                        <tr>
                            <td align="center">
                                <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="max-width: 600px; background-color: #FFFFFF; background-image: linear-gradient(#FFFFFF, #FFFFFF); border-radius: 18px; border: 1px solid #F0ECE4; box-shadow: 0 6px 16px rgba(24, 17, 10, 0.04); overflow: hidden;">
                                    <tr>
                                        <td style="padding: 0; line-height: 0; font-size: 0;">
                                            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="border-collapse: collapse;">
                                                <tr>
                                                    <td width="16.66%" height="8" style="background-color: #FFB703; background-image: linear-gradient(#FFB703, #FFB703); height: 8px; font-size: 0; line-height: 0;">&nbsp;</td>
                                                    <td width="16.66%" height="8" style="background-color: #D81B60; background-image: linear-gradient(#D81B60, #D81B60); height: 8px; font-size: 0; line-height: 0;">&nbsp;</td>
                                                    <td width="16.66%" height="8" style="background-color: #00BFA5; background-image: linear-gradient(#00BFA5, #00BFA5); height: 8px; font-size: 0; line-height: 0;">&nbsp;</td>
                                                    <td width="16.66%" height="8" style="background-color: #FF6D00; background-image: linear-gradient(#FF6D00, #FF6D00); height: 8px; font-size: 0; line-height: 0;">&nbsp;</td>
                                                    <td width="16.66%" height="8" style="background-color: #D9481E; background-image: linear-gradient(#D9481E, #D9481E); height: 8px; font-size: 0; line-height: 0;">&nbsp;</td>
                                                    <td width="16.70%" height="8" style="background-color: #1E6F43; background-image: linear-gradient(#1E6F43, #1E6F43); height: 8px; font-size: 0; line-height: 0;">&nbsp;</td>
                                                </tr>
                                            </table>
                                        </td>
                                    </tr>
                                    {{bodyContent}}
                                    <tr>
                                        <td style="padding: 18px 24px; background-color: #FFFDF9; background-image: linear-gradient(#FFFDF9, #FFFDF9); border-top: 1px solid #F0ECE4; text-align: center;">
                                            <p style="margin: 0; font-size: 14px; font-weight: 500; line-height: 1.5; color: #63584F;">
                                                {{encodedFooter}}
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

    private static string FormatCurrency(decimal amount)
    {
        return $"{amount.ToString("C2", MexicanCulture)} MXN";
    }

    private static string FormatSpanishDate(DateTime purchaseDate)
    {
        return purchaseDate.ToString("d 'de' MMMM 'de' yyyy", MexicanCulture);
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
