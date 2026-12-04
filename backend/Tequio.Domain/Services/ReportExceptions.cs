namespace Tequio.Domain.Services
{
    /// <summary>
    /// Exception thrown when a user attempts to export a report for a resource they do not own.
    /// </summary>
    public class ReportAccessForbiddenException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ReportAccessForbiddenException"/> class.
        /// </summary>
        /// <param name="message">User-facing Spanish error message.</param>
        public ReportAccessForbiddenException(string message)
            : base(message)
        {
        }
    }
}