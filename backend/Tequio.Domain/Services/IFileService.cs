using Microsoft.Extensions.Logging;
using Tequio.Domain.Constants;

namespace Tequio.Domain.Services
{
    /// <summary>
    /// Contract for image validation and cloud storage upload workflows.
    /// </summary>
    public interface IFileService
    {
        /// <summary>
        /// Validates that an uploaded image does not exceed 5 MB and matches JPG, PNG, or WebP
        /// binary signatures before delegating storage to the cloud provider.
        /// </summary>
        /// <param name="imageStream">Readable, seekable stream containing the raw image bytes.</param>
        /// <param name="fileName">Original uploaded file name used to verify the extension.</param>
        /// <returns>Public HTTPS URL of the stored image returned by the storage provider.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the stream exceeds 5 MB, the file name is empty, or the extension and binary header
        /// do not match a supported image format (JPG, PNG, or WebP).
        /// </exception>
        Task<string> UploadImageAsync(Stream imageStream, string fileName);
    }

    /// <summary>
    /// Validates image size limits (5 MB maximum) and file header magic bytes (JPG, PNG, WebP)
    /// before uploading images through <see cref="IStorageService"/>.
    /// </summary>
    public class FileService : IFileService
    {
        private const long MaxFileSize = 5 * 1024 * 1024;
        private const int ImageHeaderSize = 12;
        private static ReadOnlySpan<byte> JpegSignature => [0xff, 0xd8, 0xff];
        private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];

        private readonly IStorageService _storageService;
        private readonly ILogger<FileService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="FileService"/> class.
        /// </summary>
        /// <param name="storageService">Cloud storage provider responsible for persisting validated files.</param>
        /// <param name="logger">Structured logger for image validation events.</param>
        public FileService(IStorageService storageService, ILogger<FileService> logger)
        {
            _storageService = storageService;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<string> UploadImageAsync(Stream imageStream, string fileName)
        {
            if (imageStream.Length > MaxFileSize)
            {
                throw new ArgumentException(ErrorMessages.FileTooLarge);
            }

            string normalizedName = Path.GetFileName(fileName.Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(normalizedName))
            {
                throw new ArgumentException(ErrorMessages.UnsupportedImageFormat, nameof(fileName));
            }

            var header = new byte[ImageHeaderSize];
            long position = imageStream.Position;
            int bytesRead = await imageStream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
            imageStream.Position = position;

            if (!IsSupportedImage(header.AsSpan(0, bytesRead), Path.GetExtension(normalizedName)))
            {
                throw new ArgumentException(ErrorMessages.UnsupportedImageFormat, nameof(fileName));
            }

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation(
                    "Imagen aprobada para almacenamiento. Tamaño: {Size} bytes.",
                    imageStream.Length);
            }

            return await _storageService.UploadFileAsync(imageStream, normalizedName);
        }

        private static bool IsSupportedImage(ReadOnlySpan<byte> header, string extension)
        {
            bool hasAllowedExtension = extension.ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp";
            if (!hasAllowedExtension)
            {
                return false;
            }

            bool isJpeg = header.StartsWith(JpegSignature);
            bool isPng = header.StartsWith(PngSignature);
            bool isWebp = header.Length >= ImageHeaderSize
                && header.StartsWith("RIFF"u8)
                && header[8..].StartsWith("WEBP"u8);

            return isJpeg || isPng || isWebp;
        }
    }
}