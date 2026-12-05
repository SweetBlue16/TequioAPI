using System.Globalization;
using Tequio.Domain.Constants;

namespace Tequio.Api.Validators
{
    /// <summary>
    /// Validates pagination index and page size arguments.
    /// </summary>
    public static class PageValidator
    {
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;
        private const int MaxIndex = (int.MaxValue / MaxPageSize) - MaxPageSize;

        /// <summary>
        /// Validates that page index and page size fall within allowed bounds.
        /// </summary>
        public static void ValidatePageArguments(int pageIndex, int pageSize)
        {
            var errors = new List<string>();

            if ((pageIndex - 1) < 0)
            {
                errors.Add(ErrorMessages.NegativePageNumber);
            }

            if (pageIndex > MaxIndex)
            {
                errors.Add(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        ErrorMessages.PageIndexExceededFormat,
                        MaxIndex));
            }

            if (pageSize < MinPageSize)
            {
                errors.Add(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        ErrorMessages.PageSizeBelowMinimumFormat,
                        MinPageSize));
            }

            if (pageSize > MaxPageSize)
            {
                errors.Add(
                    string.Format(
                        CultureInfo.InvariantCulture,
                        ErrorMessages.PageSizeAboveMaximumFormat,
                        MaxPageSize));
            }

            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(Environment.NewLine, errors));
            }
        }
    }
}