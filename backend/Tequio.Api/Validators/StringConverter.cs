using System.Globalization;
using Tequio.Domain.Constants;

namespace Tequio.Api.Validators
{
    /// <summary>
    /// Converts raw string route and query parameters into strongly typed values with localized error reporting.
    /// </summary>
    public static class StringConverter
    {
        /// <summary>
        /// Parses a numeric string into a 32-bit signed integer.
        /// </summary>
        /// <param name="number">Raw string representation of the numeric parameter.</param>
        /// <param name="argumentDescriptor">Parameter name included in the localized validation message on failure.</param>
        /// <returns>Parsed integer value.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="number"/> is not a valid 32-bit integer.</exception>
        public static int ToInt(string number, string argumentDescriptor)
        {
            if (int.TryParse(number, out int value))
            {
                return value;
            }

            throw new ArgumentException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    ErrorMessages.InvalidNumericValueFormat,
                    argumentDescriptor));
        }
    }
}