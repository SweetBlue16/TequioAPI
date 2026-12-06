namespace Tequio.Domain.Services
{
    /// <summary>
    /// Contract for cloud file storage operations, keeping the domain layer agnostic of the underlying provider.
    /// </summary>
    public interface IStorageService
    {
        /// <summary>
        /// Uploads a validated binary file stream to the configured cloud storage provider.
        /// </summary>
        /// <param name="fileStream">Readable stream positioned at the beginning of the file content.</param>
        /// <param name="fileName">Sanitized file name used to identify the asset in cloud storage.</param>
        /// <returns>Public HTTPS URL pointing to the uploaded resource.</returns>
        Task<string> UploadFileAsync(Stream fileStream, string fileName);
    }
}