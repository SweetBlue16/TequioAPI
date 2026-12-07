using System.Net;
using Tequio.Domain.Dtos;
using Tequio.Domain.Email;
using Xunit;

namespace Tequio.Tests.Email
{
    /// <summary>
    /// Verifies localized security code email content and branded HTML order receipt templates.
    /// </summary>
    public sealed class EmailTemplateProviderTest
    {
        private readonly EmailTemplateProvider _templateProvider = new();

        /// <summary>
        /// Verifies that Spanish security code emails include natural wording, brand logo, and design tokens.
        /// </summary>
        [Fact]
        public void TestCreateSecurityCodeEmailWithSpanishLanguageShouldCreateNaturalSpanishContent()
        {
            SecurityCodeEmailRequest request = CreateRequest(SecurityCodeEmailType.AccountVerification, "es");

            EmailContent content = _templateProvider.CreateSecurityCodeEmail(request);

            Assert.Equal("Tu código de verificación de Tequio", content.Subject);
            Assert.Contains("Hola, Rodrigo:", content.PlainTextBody);
            Assert.Contains("123456", content.PlainTextBody);
            Assert.Contains("15 minutos", content.PlainTextBody);
            Assert.Contains("puedes ignorar este correo", content.PlainTextBody);

            AssertBrandDesignTokens(content.HtmlBody);
            Assert.Contains("123456", content.HtmlBody);
        }

        /// <summary>
        /// Verifies that English content is selected for a regional English language code.
        /// </summary>
        [Fact]
        public void TestCreateSecurityCodeEmailWithEnglishLanguageShouldCreateNaturalEnglishContent()
        {
            SecurityCodeEmailRequest request = CreateRequest(SecurityCodeEmailType.PasswordRecovery, "en-US");

            EmailContent content = _templateProvider.CreateSecurityCodeEmail(request);

            Assert.Equal("Your code to recover your Tequio account", content.Subject);
            Assert.Contains("Hello, Rodrigo:", content.PlainTextBody);
            Assert.Contains("account recovery code", content.PlainTextBody);
            Assert.Contains("15 minutes", content.PlainTextBody);
            Assert.Contains("lang=\"en\"", content.HtmlBody);
            AssertBrandDesignTokens(content.HtmlBody);
        }

        /// <summary>
        /// Verifies that unsupported languages fall back to Spanish.
        /// </summary>
        [Fact]
        public void TestCreateSecurityCodeEmailWithUnsupportedLanguageShouldFallBackToSpanish()
        {
            SecurityCodeEmailRequest request = CreateRequest(SecurityCodeEmailType.TwoFactorAuthentication, "fr");

            EmailContent content = _templateProvider.CreateSecurityCodeEmail(request);

            Assert.Equal("Tu código de seguridad de Tequio", content.Subject);
            Assert.Contains("Este código estará disponible", content.PlainTextBody);
        }

        /// <summary>
        /// Verifies that dynamic names cannot inject HTML into a security code email.
        /// </summary>
        [Fact]
        public void TestCreateSecurityCodeEmailWithUnsafeNameShouldEncodeHtmlContent()
        {
            var request = new SecurityCodeEmailRequest
            {
                RecipientEmail = "recipient@example.com",
                RecipientName = "<Rodrigo>",
                VerificationCode = "123456",
                Type = SecurityCodeEmailType.AdminAuthorization
            };

            EmailContent content = _templateProvider.CreateSecurityCodeEmail(request);

            Assert.Contains("&lt;Rodrigo&gt;", content.HtmlBody);
            Assert.DoesNotContain("<Rodrigo>", content.HtmlBody);
        }

        /// <summary>
        /// Verifies that each supported purpose receives purpose-specific wording.
        /// </summary>
        [Theory]
        [InlineData(SecurityCodeEmailType.AccountVerification, "código de verificación")]
        [InlineData(SecurityCodeEmailType.PasswordRecovery, "código para recuperar tu cuenta")]
        [InlineData(SecurityCodeEmailType.AdminAuthorization, "código de autorización")]
        [InlineData(SecurityCodeEmailType.TwoFactorAuthentication, "código de seguridad")]
        public void TestCreateSecurityCodeEmailWithSupportedTypeShouldCreatePurposeSpecificContent(
            SecurityCodeEmailType type,
            string expectedDescription)
        {
            SecurityCodeEmailRequest request = CreateRequest(type, "es");

            EmailContent content = _templateProvider.CreateSecurityCodeEmail(request);

            Assert.Contains(expectedDescription, content.PlainTextBody);
        }

        /// <summary>
        /// Verifies that an order receipt includes logo, producer name, readable date, and Tierra Viva theme.
        /// </summary>
        [Fact]
        public void TestCreateOrderReceiptEmailWithValidDataShouldIncludeReceiptDetailsAndBrandPalette()
        {
            OrderReceiptEmailDto receipt = CreateReceipt();

            EmailContent content = _templateProvider.CreateOrderReceiptEmail(receipt);

            Assert.Equal("Tu comprobante de compra en Tequio (TQ-000099)", content.Subject);
            Assert.Contains("Hola, María López:", content.PlainTextBody);
            Assert.Contains("TQ-000099", content.PlainTextBody);
            Assert.Contains("Fecha de compra: 3 de diciembre de 2026", content.PlainTextBody);
            Assert.Contains("Productor: Don José Hernández", content.PlainTextBody);
            Assert.Contains("Bolsa de Café 1kg (x2)", content.PlainTextBody);
            Assert.Contains("Miel Artesanal 500g (x1)", content.PlainTextBody);
            Assert.Contains("Mercado Jáuregui — Revolución 120, Centro, Xalapa, 91000", content.PlainTextBody);
            Assert.Contains("Sábados de 09:00 a 14:00", content.PlainTextBody);
            Assert.Contains("TQ-A1B2C3D4E5F6", content.PlainTextBody);

            Assert.Contains("TQ-000099", content.HtmlBody);
            Assert.Contains("3 de diciembre de 2026", content.HtmlBody);
            Assert.Contains(WebUtility.HtmlEncode("Don José Hernández"), content.HtmlBody);
            Assert.Contains("TQ-A1B2C3D4E5F6", content.HtmlBody);
            Assert.Contains(WebUtility.HtmlEncode("Bolsa de Café 1kg"), content.HtmlBody);
            Assert.Contains(WebUtility.HtmlEncode("Sábados de 09:00 a 14:00"), content.HtmlBody);
            AssertBrandDesignTokens(content.HtmlBody);
        }

        /// <summary>
        /// Verifies that dynamic receipt fields are HTML-encoded to prevent markup injection.
        /// </summary>
        [Fact]
        public void TestCreateOrderReceiptEmailWithUnsafeInputShouldEncodeHtmlContent()
        {
            OrderReceiptEmailDto receipt = CreateReceipt();
            receipt.BuyerName = "<script>alert('x')</script>";
            receipt.ProducerName = "<b>Productor</b>";
            receipt.Packages[0].PackageName = "<b>Café</b>";
            receipt.DeliveryPointName = "<Mercado>";

            EmailContent content = _templateProvider.CreateOrderReceiptEmail(receipt);

            Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt;", content.HtmlBody);
            Assert.DoesNotContain("<script>alert('x')</script>", content.HtmlBody);
            Assert.Contains("&lt;b&gt;Productor&lt;/b&gt;", content.HtmlBody);
            Assert.DoesNotContain("<b>Productor</b>", content.HtmlBody);
            Assert.Contains(WebUtility.HtmlEncode("<b>Café</b>"), content.HtmlBody);
            Assert.DoesNotContain("<b>Café</b>", content.HtmlBody);
            Assert.Contains("&lt;Mercado&gt;", content.HtmlBody);
            Assert.DoesNotContain("<Mercado>", content.HtmlBody);
        }

        /// <summary>
        /// Verifies that missing optional buyer, producer, or delivery point metadata falls back to Spanish text.
        /// </summary>
        [Fact]
        public void TestCreateOrderReceiptEmailWithMissingOptionalFieldsShouldUseFallbackSpanishMessages()
        {
            OrderReceiptEmailDto receipt = CreateReceipt();
            receipt.BuyerName = "   ";
            receipt.ProducerName = "   ";
            receipt.DeliveryPointName = string.Empty;
            receipt.DeliveryPointAddress = string.Empty;
            receipt.DeliveryPointBusinessHours = string.Empty;

            EmailContent content = _templateProvider.CreateOrderReceiptEmail(receipt);

            Assert.Contains("Hola:", content.PlainTextBody);
            Assert.Contains("Productor: Productor local de Tequio", content.PlainTextBody);
            Assert.Contains("Consulta la dirección en tu historial de compras.", content.PlainTextBody);
            Assert.Contains("Consulta el horario directamente en tu historial de compras.", content.PlainTextBody);
        }

        /// <summary>
        /// Verifies that a null receipt payload throws <see cref="ArgumentNullException"/>.
        /// </summary>
        [Fact]
        public void TestCreateOrderReceiptEmailWithNullReceiptShouldThrowArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => _templateProvider.CreateOrderReceiptEmail(null!));
        }

        [Theory]
        [InlineData(SecurityCodeEmailType.AccountVerification, "verification")]
        [InlineData(SecurityCodeEmailType.AdminAuthorization, "authorization")]
        [InlineData(SecurityCodeEmailType.TwoFactorAuthentication, "security")]
        public void TestComposeWithEnglishPurposeShouldIdentifyChallengeWithoutExposingCodeInSubject(
            SecurityCodeEmailType purpose, string expected)
        {
            var content = _templateProvider.CreateSecurityCodeEmail(CreateRequest(purpose, "en"));

            Assert.Contains(expected, content.Subject);
            Assert.DoesNotContain("123456", content.Subject);
            Assert.Contains("123456", content.PlainTextBody);
        }

        [Theory]
        [InlineData("en")]
        [InlineData("es")]
        public void TestComposeWithUnknownPurposeShouldRejectAmbiguousCode(string language)
        {
            var request = CreateRequest((SecurityCodeEmailType)99, language);
            Assert.Throws<ArgumentOutOfRangeException>(() => _templateProvider.CreateSecurityCodeEmail(request));
        }

        private static void AssertBrandDesignTokens(string htmlBody)
        {
            Assert.Contains($"src=\"cid:{EmailTemplateProvider.BrandLogoContentId}\"", htmlBody);
            Assert.Contains("alt=\"Tequio\"", htmlBody);
            Assert.Contains("Plus Jakarta Sans", htmlBody);
            Assert.Contains("font-size: 16px", htmlBody);
            Assert.Contains("border-radius: 18px", htmlBody);
            Assert.Contains("#FFFDF9", htmlBody);
            Assert.Contains("#FFFFFF", htmlBody);
            Assert.Contains("#18110A", htmlBody);
            Assert.Contains("#63584F", htmlBody);
            Assert.Contains("#D9481E", htmlBody);
            Assert.Contains("#1E6F43", htmlBody);
            Assert.Contains("#FFB703", htmlBody);
            Assert.Contains("#F0ECE4", htmlBody);
            Assert.Contains("#D81B60", htmlBody);
            Assert.Contains("#00BFA5", htmlBody);
            Assert.Contains("#FF6D00", htmlBody);
            Assert.Contains("content=\"light only\"", htmlBody);
            Assert.Contains("background-image: linear-gradient(#FFFFFF, #FFFFFF)", htmlBody);
            Assert.Contains("white-space: nowrap;", htmlBody);
        }

        private static SecurityCodeEmailRequest CreateRequest(SecurityCodeEmailType type, string languageCode)
        {
            return new SecurityCodeEmailRequest
            {
                RecipientEmail = "recipient@example.com",
                RecipientName = "Rodrigo",
                VerificationCode = "123456",
                Type = type,
                LanguageCode = languageCode
            };
        }

        private static OrderReceiptEmailDto CreateReceipt()
        {
            return new OrderReceiptEmailDto
            {
                BuyerEmail = "comprador@tequio.mx",
                BuyerName = "María López",
                OrderFolio = "TQ-000099",
                ProducerName = "Don José Hernández",
                PurchaseDate = new DateTime(2026, 12, 3, 18, 0, 0, DateTimeKind.Utc),
                Packages = new List<OrderReceiptPackageItemDto>
                {
                    new()
                    {
                        PackageName = "Bolsa de Café 1kg",
                        Quantity = 2,
                        Subtotal = 240.00m
                    },
                    new()
                    {
                        PackageName = "Miel Artesanal 500g",
                        Quantity = 1,
                        Subtotal = 110.00m
                    }
                },
                TotalAmount = 350.00m,
                DeliveryPointName = "Mercado Jáuregui",
                DeliveryPointAddress = "Revolución 120, Centro, Xalapa, 91000",
                DeliveryPointBusinessHours = "Sábados de 09:00 a 14:00",
                DeliveryCode = "TQ-A1B2C3D4E5F6"
            };
        }
    }
}
