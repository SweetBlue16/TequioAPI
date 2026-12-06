using System.Globalization;
using Tequio.Domain.Constants;

namespace Tequio.Api.Validators
{
    /// <summary>
    /// Provides lower-bound validation helpers for numeric route and query parameters in API controllers.
    /// </summary>
    public static class NumberValidator
    {
        /// <summary>
        /// Ensures that a numeric parameter is greater than or equal to zero.
        /// </summary>
        /// <param name="number">Integer value to validate.</param>
        /// <param name="argumentDescriptor">Parameter name included in the localized validation message.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="number"/> is less than 0.</exception>
        public static void ValidateGreaterOrEqualToZero(int number, string argumentDescriptor)
        {
            if (number < 0)
            {
                throw new ArgumentException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        ErrorMessages.NumberMustBeGreaterOrEqualToZeroFormat,
                        argumentDescriptor));
            }
        }

        /// <summary>
        /// Ensures that a numeric parameter is greater than or equal to one.
        /// </summary>
        /// <param name="number">Integer value to validate.</param>
        /// <param name="argumentDescriptor">Parameter name included in the localized validation message.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="number"/> is less than 1.</exception>
        public static void ValidateGreaterOrEqualToOne(int number, string argumentDescriptor)
        {
            if (number < 1)
            {
                throw new ArgumentException(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        ErrorMessages.NumberMustBeGreaterOrEqualToOneFormat,
                        argumentDescriptor));
            }
        }
    }
}