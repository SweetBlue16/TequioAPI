using System.Globalization;
using Tequio.Domain.Constants;

namespace Tequio.Api.Validators
{
    /// <summary>
    /// Validates one-based pagination index and page size bounds to prevent invalid queries and offset overflows.
    /// </summary>
    public static class PageValidator
    {
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;
        private const int MaxIndex = (int.MaxValue / MaxPageSize) - MaxPageSize;

        /// <summary>
        /// Validates that <paramref name="pageIndex"/> is at least 1 (within safe integer offset limits)
        /// and <paramref name="pageSize"/> is between 10 and 100 inclusive.
        /// </summary>
        /// <param name="pageIndex">One-based page number requested by the client.</param>
        /// <param name="pageSize">Maximum number of records requested per page.</param>
        /// <exception cref="ArgumentException">
        /// Thrown with all accumulated localized validation errors when either argument falls outside allowed bounds.
        /// </exception>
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