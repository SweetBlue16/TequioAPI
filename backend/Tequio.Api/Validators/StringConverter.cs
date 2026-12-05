using System.Globalization;
using Tequio.Domain.Constants;

namespace Tequio.Api.Validators
{
    /// <summary>
    /// Safely attempts conversions and raises ArgumentExceptions if the conversion fails.
    /// </summary>
    public static class StringConverter
    {
        /// <summary>
        /// Parses a numeric string into an integer or throws an ArgumentException.
        /// </summary>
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