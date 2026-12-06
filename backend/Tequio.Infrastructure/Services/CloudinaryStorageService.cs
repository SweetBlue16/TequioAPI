using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Tequio.Domain.Services;

namespace Tequio.Infrastructure.Services
{
    /// <summary>
    /// Cloudinary implementation of <see cref="IStorageService"/> that uploads validated images
    /// into the <c>tequio-profiles</c> folder and returns secure HTTPS URLs.
    /// </summary>
    public class CloudinaryStorageService : IStorageService
    {
        private readonly Cloudinary _cloudinary;
        private readonly ILogger<CloudinaryStorageService> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="CloudinaryStorageService"/> class using
        /// credentials loaded from the <c>Cloudinary</c> configuration section.
        /// </summary>
        /// <param name="configuration">
        /// Application configuration providing <c>Cloudinary:CloudName</c>, <c>Cloudinary:ApiKey</c>,
        /// and <c>Cloudinary:ApiSecret</c>.
        /// </param>
        /// <param name="logger">Structured logger for cloud upload operations.</param>
        public CloudinaryStorageService(IConfiguration configuration, ILogger<CloudinaryStorageService> logger)
        {
            _logger = logger;
            var account = new Account(
                configuration["Cloudinary:CloudName"],
                configuration["Cloudinary:ApiKey"],
                configuration["Cloudinary:ApiSecret"]
            );

            _cloudinary = new Cloudinary(account);
            _cloudinary.Api.Secure = true;
        }

        /// <inheritdoc />
        /// <exception cref="InvalidOperationException">
        /// Thrown when the Cloudinary API returns an upload error response.
        /// </exception>
        public async Task<string> UploadFileAsync(Stream fileStream, string fileName)
        {
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Iniciando conexión con Cloudinary para subir el archivo: {FileName}", fileName);
            }
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(fileName, fileStream),
                Folder = "tequio-profiles",
                UseFilename = true,
                UniqueFilename = true,
                Overwrite = false
            };

            var uploadResult = await _cloudinary.UploadAsync(uploadParams);

            if (uploadResult.Error != null)
            {
                throw new InvalidOperationException(uploadResult.Error.Message);
            }

            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Archivo {FileName} almacenado exitosamente en Cloudinary. URL generada.", fileName);
            }
            return uploadResult.SecureUrl.ToString();
        }
    }
}