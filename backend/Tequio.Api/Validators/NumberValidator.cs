using System.Globalization;
using Tequio.Domain.Constants;

namespace Tequio.Api.Validators
{
    /// <summary>
    /// Provides numeric range validation helpers for API parameters.
    /// </summary>
    public static class NumberValidator
    {
        /// <summary>
        /// Validates that a number is greater than or equal to zero.
        /// </summary>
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
        /// Validates that a number is greater than or equal to one.
        /// </summary>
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