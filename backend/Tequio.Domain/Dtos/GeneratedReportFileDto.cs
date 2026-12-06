namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Encapsulates a generated binary report file ready to be streamed by an HTTP download endpoint.
    /// </summary>
    public class GeneratedReportFileDto
    {
        /// <summary>
        /// Gets or sets the raw binary payload of the generated Excel or PDF report.
        /// </summary>
        public byte[] Content { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Gets or sets the MIME media type assigned to the HTTP file response
        /// (for example, <c>application/pdf</c> or
        /// <c>application/vnd.openxmlformats-officedocument.spreadsheetml.sheet</c>).
        /// </summary>
        public string ContentType { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the suggested download file name sent in the <c>Content-Disposition</c> header.
        /// </summary>
        public string FileName { get; set; } = string.Empty;
    }
}