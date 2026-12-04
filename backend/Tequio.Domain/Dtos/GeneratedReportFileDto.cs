namespace Tequio.Domain.Dtos
{
    /// <summary>
    /// Encapsulates a generated binary report file ready to be streamed by an HTTP endpoint.
    /// </summary>
    public class GeneratedReportFileDto
    {
        public byte[] Content { get; set; } = Array.Empty<byte>();
        public string ContentType { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
    }
}