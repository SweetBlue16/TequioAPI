using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Moq;
using System.Net;
using System.Net.Sockets;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Tequio.Infrastructure.Email;
using Xunit;

namespace Tequio.Tests.Email;

/// <summary>
/// Verifies SMTP email composition, validation, and error handling without a network connection.
/// </summary>
public sealed class EmailServiceTest
{
    /// <summary>
    /// Verifies authenticated STARTTLS delivery and multipart message composition.
    /// </summary>
    [Fact]
    public async Task TestSendSecurityCodeWithValidDataShouldSendMultipartEmailUsingStartTls()
    {
        MimeMessage? sentMessage = null;
        CancellationToken cancellationToken = new CancellationTokenSource().Token;
        Mock<ISmtpClient> smtpClient = CreateSuccessfulSmtpClient(message => sentMessage = message);
        EmailService service = CreateService(smtpClient.Object);
        SecurityCodeEmailRequest request = CreateRequest();

        await service.SendSecurityCodeAsync(request, cancellationToken);

        smtpClient.Verify(
            client => client.ConnectAsync(
                "smtp.gmail.com",
                587,
                SecureSocketOptions.StartTls,
                cancellationToken),
            Times.Once);
        smtpClient.Verify(
            client => client.AuthenticateAsync(
                "sender@example.com",
                "non-secret-test-value",
                cancellationToken),
            Times.Once);
        smtpClient.Verify(client => client.DisconnectAsync(true, cancellationToken), Times.Once);

        Assert.NotNull(sentMessage);
        Assert.Equal("sender@example.com", sentMessage.From.Mailboxes.Single().Address);
        Assert.Equal("recipient@example.com", sentMessage.To.Mailboxes.Single().Address);
        Assert.Contains("123456", sentMessage.TextBody);
        Assert.Contains("123456", sentMessage.HtmlBody);
    }

    /// <summary>
    /// Verifies that codes outside the six-digit format are rejected before SMTP is used.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("12345A")]
    [InlineData("1234567")]
    public async Task TestSendSecurityCodeWithInvalidCodeShouldRejectRequest(string verificationCode)
    {
        var smtpClientFactory = new Mock<ISmtpClientFactory>();
        EmailService service = CreateService(smtpClientFactory.Object);
        SecurityCodeEmailRequest request = CreateRequest(verificationCode);

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
            () => service.SendSecurityCodeAsync(request, CancellationToken.None));

        Assert.Contains("6 dígitos", exception.Message);
        smtpClientFactory.Verify(factory => factory.Create(), Times.Never);
    }

    /// <summary>
    /// Verifies that invalid recipient addresses are rejected before SMTP is used.
    /// </summary>
    [Fact]
    public async Task TestSendSecurityCodeWithInvalidEmailShouldRejectRequest()
    {
        var smtpClientFactory = new Mock<ISmtpClientFactory>();
        EmailService service = CreateService(smtpClientFactory.Object);
        var request = new SecurityCodeEmailRequest
        {
            RecipientEmail = "invalid-email",
            VerificationCode = "123456",
            Type = SecurityCodeEmailType.AccountVerification
        };

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
            () => service.SendSecurityCodeAsync(request, CancellationToken.None));

        Assert.Contains("correo electrónico", exception.Message);
        smtpClientFactory.Verify(factory => factory.Create(), Times.Never);
    }

    /// <summary>
    /// Verifies that provider connection details are not exposed after a network failure.
    /// </summary>
    [Fact]
    public async Task TestSendSecurityCodeWithNetworkFailureShouldReturnSafeDeliveryError()
    {
        var smtpClient = new Mock<ISmtpClient>();
        smtpClient
            .Setup(client => client.ConnectAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<SecureSocketOptions>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SocketException());
        EmailService service = CreateService(smtpClient.Object);

        EmailDeliveryException exception = await Assert.ThrowsAsync<EmailDeliveryException>(
            () => service.SendSecurityCodeAsync(
                CreateRequest(),
                CancellationToken.None));

        Assert.Equal("No fue posible enviar el correo en este momento.", exception.Message);
        Assert.IsType<SocketException>(exception.InnerException);
        Assert.DoesNotContain("smtp.gmail.com", exception.Message);
    }

    /// <summary>
    /// Verifies HTML order receipt composition using the official Tequio palette and STARTTLS delivery.
    /// </summary>
    [Fact]
    public async Task TestSendOrderReceiptEmailWithValidDataShouldSendHtmlReceiptUsingStartTls()
    {
        MimeMessage? sentMessage = null;
        CancellationToken cancellationToken = new CancellationTokenSource().Token;
        Mock<ISmtpClient> smtpClient = CreateSuccessfulSmtpClient(message => sentMessage = message);
        EmailService service = CreateService(smtpClient.Object);
        OrderReceiptEmailDto receipt = CreateReceiptRequest();

        await service.SendOrderReceiptEmailAsync(receipt, cancellationToken);

        smtpClient.Verify(
            client => client.ConnectAsync(
                "smtp.gmail.com",
                587,
                SecureSocketOptions.StartTls,
                cancellationToken),
            Times.Once);
        smtpClient.Verify(client => client.DisconnectAsync(true, cancellationToken), Times.Once);

        Assert.NotNull(sentMessage);
        Assert.Equal("comprador@tequio.mx", sentMessage.To.Mailboxes.Single().Address);
        Assert.Contains("TQ-000099", sentMessage.Subject);
        Assert.Contains("Bolsa de Café 1kg", sentMessage.TextBody);
        Assert.Contains("Sábados de 09:00 a 14:00", sentMessage.TextBody);
        Assert.Contains("TQ-000099", sentMessage.HtmlBody);
        Assert.Contains(WebUtility.HtmlEncode("Bolsa de Café 1kg"), sentMessage.HtmlBody);
        Assert.Contains("TQ-A1B2C3D4E5F6", sentMessage.HtmlBody);
        Assert.Contains(WebUtility.HtmlEncode("Sábados de 09:00 a 14:00"), sentMessage.HtmlBody);
        Assert.Contains("#FFFDF9", sentMessage.HtmlBody);
        Assert.Contains("#FFFFFF", sentMessage.HtmlBody);
        Assert.Contains("#18110A", sentMessage.HtmlBody);
        Assert.Contains("#D9481E", sentMessage.HtmlBody);
        Assert.Contains("#1E6F43", sentMessage.HtmlBody);
        Assert.Contains("3 de diciembre de 2026", sentMessage.TextBody);
        Assert.Contains("Don José Hernández", sentMessage.TextBody);
        Assert.Contains(
            sentMessage.BodyParts,
            part => part.ContentId == EmailTemplateProvider.BrandLogoContentId);
    }

    /// <summary>
    /// Verifies that SMTP protocol errors during receipt delivery are wrapped safely.
    /// </summary>
    [Fact]
    public async Task TestSendOrderReceiptEmailWithSmtpProtocolErrorShouldThrowSafeEmailDeliveryException()
    {
        var smtpClient = new Mock<ISmtpClient>();
        smtpClient
            .Setup(client => client.ConnectAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<SecureSocketOptions>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        smtpClient
            .Setup(client => client.AuthenticateAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        smtpClient
            .Setup(client => client.SendAsync(
                It.IsAny<MimeMessage>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<ITransferProgress>()))
            .ThrowsAsync(new SmtpProtocolException("Unexpected SMTP server response."));

        EmailService service = CreateService(smtpClient.Object);

        EmailDeliveryException exception = await Assert.ThrowsAsync<EmailDeliveryException>(
            () => service.SendOrderReceiptEmailAsync(
                CreateReceiptRequest(),
                CancellationToken.None));

        Assert.Equal("No fue posible enviar el correo en este momento.", exception.Message);
        Assert.IsType<SmtpProtocolException>(exception.InnerException);
    }

    private static EmailService CreateService(ISmtpClient smtpClient)
    {
        var smtpClientFactory = new Mock<ISmtpClientFactory>();
        smtpClientFactory.Setup(factory => factory.Create()).Returns(smtpClient);

        return CreateService(smtpClientFactory.Object);
    }

    private static EmailService CreateService(ISmtpClientFactory smtpClientFactory)
    {
        IOptions<EmailOptions> options = Options.Create(new EmailOptions
        {
            Host = "smtp.gmail.com",
            Port = 587,
            Username = "sender@example.com",
            Password = "non-secret-test-value",
            FromAddress = "sender@example.com",
            FromName = "Tequio",
            UseStartTls = true
        });

        return new EmailService(
            options,
            new EmailTemplateProvider(),
            smtpClientFactory,
            Mock.Of<ILogger<EmailService>>(log => log.IsEnabled(LogLevel.Information)));
    }

    private static Mock<ISmtpClient> CreateSuccessfulSmtpClient(Action<MimeMessage> captureMessage)
    {
        var smtpClient = new Mock<ISmtpClient>();
        smtpClient
            .Setup(client => client.ConnectAsync(
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<SecureSocketOptions>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        smtpClient
            .Setup(client => client.AuthenticateAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        smtpClient
            .Setup(client => client.SendAsync(
                It.IsAny<MimeMessage>(),
                It.IsAny<CancellationToken>(),
                It.IsAny<ITransferProgress>()))
            .Callback<MimeMessage, CancellationToken, ITransferProgress>(
                (message, _, _) => captureMessage(message))
            .ReturnsAsync("accepted");
        smtpClient
            .Setup(client => client.DisconnectAsync(
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        return smtpClient;
    }

    [Theory]
    [InlineData("folio")]
    [InlineData("code")]
    [InlineData("items")]
    [InlineData("total")]
    public async Task TestSendReceiptWithIncompleteOrderShouldRejectBeforeConnecting(string missing)
    {
        var client = new Mock<ISmtpClient>(MockBehavior.Strict);
        var service = CreateService(client.Object);
        var receipt = CreateReceiptRequest();
        switch (missing)
        {
            case "folio": receipt.OrderFolio = " "; break;
            case "code": receipt.DeliveryCode = ""; break;
            case "items": receipt.Packages.Clear(); break;
            case "total": receipt.TotalAmount = 0; break;
        }

        await Assert.ThrowsAsync<ArgumentException>(() => service.SendOrderReceiptEmailAsync(receipt, CancellationToken.None));
        client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData((SecurityCodeEmailType)99, 15)]
    [InlineData(SecurityCodeEmailType.AccountVerification, 0)]
    public async Task TestSendCodeWithInvalidPurposeOrDurationShouldRejectBeforeConnecting(SecurityCodeEmailType type, int minutes)
    {
        var client = new Mock<ISmtpClient>(MockBehavior.Strict);
        var request = new SecurityCodeEmailRequest
        {
            RecipientEmail = "ana@example.test", VerificationCode = "123456", Type = type, ExpirationMinutes = minutes
        };

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService(client.Object).SendSecurityCodeAsync(request, CancellationToken.None));
        client.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("auth")]
    [InlineData("tls")]
    [InlineData("command")]
    [InlineData("io")]
    public async Task TestSendCodeWithTransportFailureShouldHideProviderDetails(string kind)
    {
        Exception failure = kind switch
        {
            "auth" => new MailKit.Security.AuthenticationException("internal"),
            "tls" => new System.Security.Authentication.AuthenticationException("internal"),
            "command" => new SmtpCommandException(SmtpErrorCode.UnexpectedStatusCode, SmtpStatusCode.ServiceNotAvailable, "internal"),
            _ => new IOException("internal")
        };
        var client = new Mock<ISmtpClient>();
        client.Setup(smtp => smtp.ConnectAsync(It.IsAny<string>(), It.IsAny<int>(),
            It.IsAny<SecureSocketOptions>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        var error = await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            CreateService(client.Object).SendSecurityCodeAsync(CreateRequest(), CancellationToken.None));

        Assert.Same(failure, error.InnerException);
        Assert.DoesNotContain("internal", error.Message);
    }

    private static SecurityCodeEmailRequest CreateRequest(string verificationCode = "123456")
    {
        return new SecurityCodeEmailRequest
        {
            RecipientEmail = "recipient@example.com",
            RecipientName = "Rodrigo",
            VerificationCode = verificationCode,
            Type = SecurityCodeEmailType.AccountVerification
        };
    }

    private static OrderReceiptEmailDto CreateReceiptRequest()
    {
        return new OrderReceiptEmailDto
        {
            BuyerEmail = "comprador@tequio.mx",
            BuyerName = "María López",
            OrderFolio = "TQ-000099",
            Packages = new List<OrderReceiptPackageItemDto>
                {
                    new()
                    {
                        PackageName = "Bolsa de Café 1kg",
                        Quantity = 2,
                        Subtotal = 240.00m
                    }
                },
            TotalAmount = 240.00m,
            DeliveryPointName = "Mercado Jáuregui",
            DeliveryPointAddress = "Revolución 120, Centro, Xalapa, 91000",
            DeliveryPointBusinessHours = "Sábados de 09:00 a 14:00",
            DeliveryCode = "TQ-A1B2C3D4E5F6",
            ProducerName = "Don José Hernández",
            PurchaseDate = new DateTime(2026, 12, 3, 18, 0, 0, DateTimeKind.Utc)
        };
    }
}
