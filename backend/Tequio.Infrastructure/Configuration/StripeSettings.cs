namespace Tequio.Infrastructure.Configuration
{
    /// <summary>
    /// Strongly typed configuration options for the Stripe payment gateway integration.
    /// </summary>
    public class StripeSettings
    {
        /// <summary>
        /// Configuration section name used in appsettings and environment variables.
        /// </summary>
        public const string SectionName = "Stripe";

        /// <summary>
        /// Secret API key provided by Stripe Sandbox. Must be loaded from User Secrets or environment variables.
        /// </summary>
        public string SecretKey { get; set; } = string.Empty;

        /// <summary>
        /// Default ISO currency code for payment intents.
        /// </summary>
        public string Currency { get; set; } = "mxn";
    }
}