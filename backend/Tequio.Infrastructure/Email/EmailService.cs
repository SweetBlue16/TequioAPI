using System.Net.Sockets;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;

namespace Tequio.Infrastructure.Email;

/// <summary>
/// Delivers security code and order receipt emails through an authenticated SMTP connection.
/// </summary>
public sealed class EmailService : IEmailService
{
    private const string DeliveryErrorMessage = "No fue posible enviar el correo en este momento.";
    private const string BrandLogoResourceName = "Tequio.Infrastructure.Email.Assets.tequioLogoTexto.png";

    private readonly EmailOptions _options;
    private readonly IEmailTemplateProvider _templateProvider;
    private readonly ISmtpClientFactory _smtpClientFactory;
    private readonly ILogger<EmailService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="EmailService"/> class.
    /// </summary>
    /// <param name="options">The typed SMTP configuration.</param>
    /// <param name="templateProvider">The localized email content provider.</param>
    /// <param name="smtpClientFactory">The SMTP client factory.</param>
    /// <param name="logger">The technical logger.</param>
    public EmailService(
        IOptions<EmailOptions> options,
        IEmailTemplateProvider templateProvider,
        ISmtpClientFactory smtpClientFactory,
        ILogger<EmailService> logger)
    {
        _options = options.Value;
        _templateProvider = templateProvider;
        _smtpClientFactory = smtpClientFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task SendSecurityCodeAsync(
        SecurityCodeEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        ValidateSecurityCodeRequest(request);

        EmailContent content = _templateProvider.CreateSecurityCodeEmail(request);
        MimeMessage message = CreateMessage(request.RecipientName, request.RecipientEmail, content);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Solicitud de envío de correo de código de seguridad para {EmailType}.",
                request.Type);
        }

        await SendMimeMessageAsync(message, cancellationToken);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Código de seguridad enviado para {EmailType}.",
                request.Type);
        }
    }

    /// <inheritdoc />
    public async Task SendOrderReceiptEmailAsync(
        OrderReceiptEmailDto receiptData,
        CancellationToken cancellationToken = default)
    {
        ValidateOrderReceiptData(receiptData);

        EmailContent content = _templateProvider.CreateOrderReceiptEmail(receiptData);
        MimeMessage message = CreateMessage(receiptData.BuyerName, receiptData.BuyerEmail, content);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Solicitud de envío de comprobante electrónico para la orden {OrderFolio}.",
                receiptData.OrderFolio);
        }

        await SendMimeMessageAsync(message, cancellationToken);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation(
                "Comprobante electrónico enviado correctamente para la orden {OrderFolio}.",
                receiptData.OrderFolio);
        }
    }

    private async Task SendMimeMessageAsync(
            MimeMessage message,
            CancellationToken cancellationToken)
    {
        SecureSocketOptions securityOption = _options.UseStartTls
            ? SecureSocketOptions.StartTls
            : SecureSocketOptions.None;

        using var smtpClient = _smtpClientFactory.Create();

        try
        {
            await smtpClient.ConnectAsync(
                _options.Host,
                _options.Port,
                securityOption,
                cancellationToken);
            await smtpClient.AuthenticateAsync(
                _options.Username,
                _options.Password,
                cancellationToken);
            await smtpClient.SendAsync(message, cancellationToken);
            await smtpClient.DisconnectAsync(true, cancellationToken);
        }
        catch (AuthenticationException exception)
        {
            throw CreateDeliveryException("La autenticación SMTP falló.", exception);
        }
        catch (System.Security.Authentication.AuthenticationException exception)
        {
            throw CreateDeliveryException("La autenticación SMTP TLS falló.", exception);
        }
        catch (SmtpCommandException exception)
        {
            throw CreateDeliveryException("El servidor SMTP rechazó un comando.", exception);
        }
        catch (SmtpProtocolException exception)
        {
            throw CreateDeliveryException("El intercambio de protocolo SMTP falló.", exception);
        }
        catch (SocketException exception)
        {
            throw CreateDeliveryException("El servidor SMTP no pudo ser alcanzado.", exception);
        }
        catch (IOException exception)
        {
            throw CreateDeliveryException("La conexión SMTP falló.", exception);
        }
    }

    private static void ValidateSecurityCodeRequest(SecurityCodeEmailRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateRecipientEmail(request.RecipientEmail, nameof(request));

        if (string.IsNullOrWhiteSpace(request.VerificationCode) ||
            request.VerificationCode.Length != 6 ||
            request.VerificationCode.Any(character => !char.IsAsciiDigit(character)))
        {
            throw new ArgumentException("El código de seguridad debe tener 6 dígitos.", nameof(request));
        }

        if (!Enum.IsDefined(request.Type))
        {
            throw new ArgumentException("El tipo de correo no es válido.", nameof(request));
        }

        if (request.ExpirationMinutes <= 0)
        {
            throw new ArgumentException("La vigencia del código debe ser mayor que cero.", nameof(request));
        }
    }

    private static void ValidateOrderReceiptData(OrderReceiptEmailDto receiptData)
    {
        ArgumentNullException.ThrowIfNull(receiptData);

        ValidateRecipientEmail(receiptData.BuyerEmail, nameof(receiptData));

        if (string.IsNullOrWhiteSpace(receiptData.OrderFolio))
        {
            throw new ArgumentException("El folio de la orden es obligatorio.", nameof(receiptData));
        }

        if (string.IsNullOrWhiteSpace(receiptData.DeliveryCode))
        {
            throw new ArgumentException("El código de entrega es obligatorio.", nameof(receiptData));
        }

        if (receiptData.Packages is null || receiptData.Packages.Count == 0)
        {
            throw new ArgumentException(
                "El comprobante debe incluir al menos un paquete comprado.",
                nameof(receiptData));
        }

        if (receiptData.TotalAmount <= 0)
        {
            throw new ArgumentException("El monto total de la orden debe ser mayor que cero.", nameof(receiptData));
        }
    }

    private static void ValidateRecipientEmail(string recipientEmail, string paramName)
    {
        if (string.IsNullOrWhiteSpace(recipientEmail) ||
            !recipientEmail.Contains('@', StringComparison.Ordinal) ||
            !MailboxAddress.TryParse(recipientEmail, out _))
        {
            throw new ArgumentException("El correo electrónico del destinatario no es válido.", paramName);
        }
    }

    private MimeMessage CreateMessage(string? recipientName, string recipientEmail, EmailContent content)
    {
        var bodyBuilder = new BodyBuilder
        {
            TextBody = content.PlainTextBody,
            HtmlBody = content.HtmlBody
        };

        AttachBrandLogo(bodyBuilder);

        var message = new MimeMessage
        {
            Subject = content.Subject,
            Body = bodyBuilder.ToMessageBody()
        };

        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(new MailboxAddress(recipientName ?? string.Empty, recipientEmail));

        return message;
    }

    private static void AttachBrandLogo(BodyBuilder bodyBuilder)
    {
        using Stream? logoStream = typeof(EmailService).Assembly
            .GetManifestResourceStream(BrandLogoResourceName);

        if (logoStream is null)
        {
            return;
        }

        using var memoryStream = new MemoryStream();
        logoStream.CopyTo(memoryStream);

        MimeEntity logoResource = bodyBuilder.LinkedResources.Add(
            "tequioLogoTexto.png",
            memoryStream.ToArray(),
            new ContentType("image", "png"));

        logoResource.ContentId = EmailTemplateProvider.BrandLogoContentId;
        logoResource.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
    }

    private EmailDeliveryException CreateDeliveryException(string technicalMessage, Exception exception)
    {
        _logger.LogError(exception, "{TechnicalMessage}", technicalMessage);
        return new EmailDeliveryException(DeliveryErrorMessage, exception);
    }
}
